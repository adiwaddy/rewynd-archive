using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using ReTilted.Hosting.Backend;
using ReTilted.Hosting.Components;

namespace ReTilted.Launcher.Services;

public sealed class Updates
{
	public sealed record Notes(string[] Fixed, string[] Added);

	public sealed record Package(string File, string Sha256, long Size);

	public sealed record Manifest(string Version, string Date, Notes Notes, Dictionary<string, Package> Packages);

	public sealed record Available(Manifest Manifest, Version Version, Package Package, ReleaseAsset Asset);

	public const string Repository = "adiwaddy/rewyndfn";

	public const string ManifestAsset = "update.json";

	public const string SignatureAsset = "update.json.sig";

	private readonly GitHubClient _github;

	private const string ApplySwitch = "--apply-update";

	public static Version Running => LauncherUpdater.RunningVersion;

	public static string? Channel
	{
		get
		{
			if ("rewyndhq.install".Length <= 0)
			{
				return null;
			}
			return "Public";
		}
	}

	public static string? InstallFolder
	{
		get
		{
			string baseDirectory = AppContext.BaseDirectory;
			if (!HasInstallMarker(baseDirectory))
			{
				return null;
			}
			return baseDirectory;
		}
	}

	internal static bool HasInstallMarker(string folder)
	{
		return File.Exists(Path.Combine(folder, LaunchChannel.InstallMarker)) || File.Exists(Path.Combine(folder, LaunchChannel.LegacyInstallMarker));
	}

	public Manifest? Latest { get; private set; }

	private static string ResultFile => Path.Combine(Paths.Data, "update-result.txt");

	public Updates()
		: this(GitHubClient.CreateHttpClient())
	{
	}

	internal Updates(HttpClient http)
	{
		_github = new GitHubClient(http);
	}

	public async Task<Available?> CheckAsync(CancellationToken cancellation, bool repair = false)
	{
		string channel = Channel ?? "Public";
		if (!UpdateKey.IsSet)
		{
			Log.Write("updates: no update key is built in, so updates are off");
			throw new InvalidDataException("No verified update manifest available.");
		}
		Release release = await _github.LatestReleaseAsync(Repository, cancellation);
		ReleaseAsset releaseAsset = release?.Asset("update.json");
		if ((object)releaseAsset != null)
		{
			ReleaseAsset signatureAsset = release.Asset("update.json.sig");
			if ((object)signatureAsset != null)
			{
				bool flag = !Trusted(releaseAsset) || !Trusted(signatureAsset);
				if (!flag)
				{
					long size = releaseAsset.Size;
					bool flag2 = ((size <= 0 || size > 1048576) ? true : false);
					flag = flag2;
				}
				bool flag3 = flag;
				if (!flag3)
				{
					long size = signatureAsset.Size;
					bool flag2 = ((size <= 0 || size > 1024) ? true : false);
					flag3 = flag2;
				}
				if (flag3)
				{
					throw new InvalidDataException("Unexpected manifest source or size.");
				}
				byte[] manifestBytes = await _github.Http.GetByteArrayAsync(releaseAsset.DownloadUrl, cancellation);
				Encoding aSCII = Encoding.ASCII;
				string signatureBase = aSCII.GetString(await _github.Http.GetByteArrayAsync(signatureAsset.DownloadUrl, cancellation)).Trim();
				if (!VerifySignature(manifestBytes, signatureBase))
				{
					Log.Write("updates: release " + release.Tag + "'s update.json is not signed with RewyndFN's key; ignored");
					throw new InvalidDataException("No verified update manifest available.");
				}
				Manifest manifest = JsonSerializer.Deserialize<Manifest>(manifestBytes, new JsonSerializerOptions
				{
					PropertyNameCaseInsensitive = true
				});
				if ((object)manifest != null)
				{
					Version version = LauncherUpdater.ParseVersion(manifest.Version);
					if ((object)version != null)
					{
						Latest = manifest;
						if (repair ? (version < Running) : (version <= Running))
						{
							return null;
						}
						if (manifest.Packages != null && manifest.Packages.TryGetValue(channel, out Package value))
						{
							ReleaseAsset releaseAsset2 = release.Asset(value.File);
							if ((object)releaseAsset2 != null)
							{
								if (value.Size <= 0 || value.Size != releaseAsset2.Size || !ValidHash(value.Sha256) || !Trusted(releaseAsset2))
								{
									throw new InvalidDataException("The release asset does not match the signed package.");
								}
								Log.Write($"updates: RewyndFN {manifest.Version} is available (running {Running.ToString(3)})");
								return new Available(manifest, version, value, releaseAsset2);
							}
						}
						throw new InvalidDataException($"Release {manifest.Version} has no {channel} package.");
					}
				}
				throw new InvalidDataException("No verified update manifest available.");
			}
		}
		throw new InvalidDataException("No verified update manifest available.");
	}

	private static bool Trusted(ReleaseAsset asset)
	{
		if (Uri.TryCreate(asset.DownloadUrl, UriKind.Absolute, out Uri result) && result.Scheme == Uri.UriSchemeHttps && result.Host == "github.com" && result.IsDefaultPort)
		{
			return result.AbsolutePath.StartsWith("/adiwaddy/rewyndfn/releases/download/", StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private static bool ValidHash(string hash)
	{
		if (hash != null && hash.Length == 64)
		{
			return hash.All(Uri.IsHexDigit);
		}
		return false;
	}

	internal async Task DownloadAsync(Available update, string destination, IProgress<string>? progress, CancellationToken cancellation)
	{
		string partial = Path.Combine(Paths.Data, "updates", update.Package.Sha256 + ".partial");
		try
		{
			await Downloads.VerifiedAsync(_github.Http, update.Asset.DownloadUrl, partial, update.Package.File, update.Package.Size, update.Package.Sha256.ToLowerInvariant(), progress, cancellation, new DownloadOptions
			{
				Resume = true,
				Attempts = 3,
				StallTimeout = TimeSpan.FromSeconds(45L),
				RetryDelay = (int n) => TimeSpan.FromSeconds(1 << n),
				Retrying = (int n, Exception _) =>
				{
					progress?.Report($"Interrupted · retry {n} of 2");
				}
			});
			File.Move(partial, destination, overwrite: true);
		}
		catch (InvalidDataException)
		{
			File.Delete(partial);
			throw;
		}
	}

	private async Task<(string Updates, string Stamp, string Work, string Root)> FetchAsync(Available update, string install, string exe, IProgress<string>? progress, CancellationToken cancellation)
	{
		FileRepair.NeedSpace(Path.GetTempPath(), update.Package.Size * 5);
		FileRepair.NeedSpace(Paths.Data, update.Package.Size + 50000000);
		FileRepair.NeedSpace(install, update.Package.Size * 3);
		string updates = Path.Combine(Path.GetTempPath(), "RewyndHQUpdate");
		Directory.CreateDirectory(updates);
		ClearOldAttempts(updates);
		string stamp = $"{update.Manifest.Version}-{DateTime.UtcNow:yyyyMMddHHmmss}-{Environment.ProcessId}";
		string work = Path.Combine(updates, stamp);
		Directory.CreateDirectory(work);
		string zip = Path.Combine(work, "package.zip");
		progress?.Report("Downloading the update");
		await DownloadAsync(update, zip, progress, cancellation);
		progress?.Report("Checking the download");
		string hash;
		await using (FileStream stream = File.OpenRead(zip))
		{
			hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellation));
		}
		if (!hash.Equals(update.Package.Sha256, StringComparison.OrdinalIgnoreCase))
		{
			File.Delete(zip);
			throw new InvalidDataException("The downloaded update doesn't match the signed release (SHA-256 differs), so it wasn't installed.");
		}
		progress?.Report("Unpacking");
		string text = Path.Combine(work, "files");
		ZipFile.ExtractToDirectory(zip, text);
		string root = (File.Exists(Path.Combine(text, Path.GetFileName(exe))) ? text : Directory.GetDirectories(text).FirstOrDefault((string dir) => File.Exists(Path.Combine(dir, Path.GetFileName(exe)))));
		if (root == null)
		{
			throw new InvalidDataException("The update has no " + Path.GetFileName(exe) + ", so it wasn't installed.");
		}
		progress?.Report("Verifying the installed file list");
		TamperWatch.FileCheck fileCheck = await Task.Run(() => TamperWatch.VerifyPackage(root), cancellation);
		if (fileCheck.BlocksPlay)
		{
			throw new InvalidDataException("Incomplete update (" + fileCheck.Changed[0].File + "). Your current installation was kept.");
		}
		string[] array = new string[1] { Path.Combine(root, "backend", "data") };
		foreach (string path in array)
		{
			if (Directory.Exists(path))
			{
				Directory.Delete(path, recursive: true);
			}
		}
		return (Updates: updates, Stamp: stamp, Work: work, Root: root);
	}

	public async Task<(int Files, bool Restart)> RepairAsync(Available update, Func<Task> stopBackend, IProgress<string>? progress, CancellationToken cancellation)
	{
		string install = InstallFolder ?? throw new InvalidOperationException("This launcher isn't in a verified install folder, so it can't repair itself.");
		string exe = Environment.ProcessPath ?? throw new InvalidOperationException("The launcher's own file wasn't found.");
		(string, string, string, string) tuple = await FetchAsync(update, install, exe, progress, cancellation);
		string work = tuple.Item3;
		string root = tuple.Item4;
		try
		{
			progress?.Report("Comparing the files");
			List<string> different = await Task.Run(() => FileRepair.Different(root, install), cancellation);
			Log.Write($"repair: {different.Count} file(s) to put back: {string.Join(", ", different.Take(12))}");
			if (different.Count > 0)
			{
				await stopBackend();
				progress?.Report((different.Count == 1) ? "Putting 1 file back" : $"Putting {different.Count} files back");
				await Task.Run(() =>
				{
					FileRepair.Replace(root, install, different);
				}, cancellation);
			}
			TamperWatch.FileCheck fileCheck = await Task.Run(() => TamperWatch.VerifyPackage(install), cancellation);
			if (fileCheck.BlocksPlay)
			{
				throw new IOException(fileCheck.Changed[0].File + " is " + fileCheck.Changed[0].Kind + " again right after it was put back. Antivirus on this PC is most likely removing it: allow RewyndFN there, then repair again.");
			}
			return (Files: different.Count, Restart: different.Any((string file) =>
			{
				bool flag = !file.Contains(Path.DirectorySeparatorChar);
				if (flag)
				{
					string text = Path.GetExtension(file).ToLowerInvariant();
					bool flag2 = ((text == ".exe" || text == ".dll") ? true : false);
					flag = flag2;
				}
				return flag;
			}));
		}
		finally
		{
			try
			{
				Directory.Delete(work, recursive: true);
			}
			catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
			{
			}
		}
	}

	public async Task InstallAsync(Available update, IProgress<string>? progress, CancellationToken cancellation)
	{
		string install = InstallFolder ?? throw new InvalidOperationException("This launcher isn't in its own install folder, so it can't update itself. Download the new version instead.");
		string exe = Environment.ProcessPath ?? throw new InvalidOperationException("The launcher's own file wasn't found.");
		(string, string, string, string) tuple = await FetchAsync(update, install, exe, progress, cancellation);
		string updates = tuple.Item1;
		string stamp = tuple.Item2;
		string work = tuple.Item3;
		string root = tuple.Item4;
		string backup = Path.Combine(work, "rollback");
		progress?.Report("Backing up installed files");
		await Task.Run(() =>
		{
			BackupReplacedFiles(root, install, backup, cancellation);
		}, cancellation);
		File.WriteAllText(Path.Combine(Paths.Data, "pending-patch-notes.json"), JsonSerializer.Serialize(update.Manifest));
		File.Delete(ResultFile);
		if (MachineIdentity.UnderWine)
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(Path.Combine(root, Path.GetFileName(exe)))
			{
				UseShellExecute = false,
				WorkingDirectory = install
			};
			string[] array = new string[6]
			{
				"--apply-update",
				root,
				install,
				backup,
				Environment.ProcessId.ToString(),
				update.Manifest.Version
			};
			foreach (string item in array)
			{
				processStartInfo.ArgumentList.Add(item);
			}
			Process.Start(processStartInfo);
			Log.Write("updates: " + update.Manifest.Version + " is checked and unpacked; the new launcher puts it in once this one closes (Wine)");
			return;
		}
		string value = Environment.ProcessId.ToString();
		string text = Path.Combine(updates, "apply-" + stamp + ".cmd");
		_003C_003Ey__InlineArray22<string> buffer = default;
		buffer[0] = "@echo off";
		buffer[1] = "chcp 65001 >nul";
		buffer[2] = "cd /d \"" + Cmd(install) + "\"";
		buffer[3] = ":wait";
		buffer[4] = $"tasklist /fi \"PID eq {value}\" | find \"{value}\" >nul && (ping -n 2 127.0.0.1 >nul & goto wait)";
		buffer[5] = "set tries=0";
		buffer[6] = ":copy";
		buffer[7] = $"robocopy \"{Cmd(root)}\" \"{Cmd(install)}\" /E /IS /IT /R:2 /W:1 /NFL /NDL /NJH /NJS /NP >nul";
		buffer[8] = "set rc=%errorlevel%";
		buffer[9] = "if %rc% LSS 8 goto copied";
		buffer[10] = "set /a tries+=1";
		buffer[11] = "if %tries% LSS 30 (ping -n 3 127.0.0.1 >nul & goto copy)";
		buffer[12] = $"robocopy \"{Cmd(backup)}\" \"{Cmd(install)}\" /E /IS /IT /R:2 /W:2 /NP >nul";
		buffer[13] = "> \"" + Cmd(ResultFile) + "\" echo failed %rc%";
		buffer[14] = "goto launch";
		buffer[15] = ":copied";
		buffer[16] = "> \"" + Cmd(ResultFile) + "\" echo ok " + update.Manifest.Version;
		buffer[17] = "rd /s /q \"" + Cmd(work) + "\"";
		buffer[18] = ":launch";
		buffer[19] = $"start \"\" /d \"{Cmd(install)}\" \"{Cmd(exe)}\"";
		buffer[20] = "(goto) 2>nul & del \"%~f0\"";
		buffer[21] = "";
		File.WriteAllText(text, string.Join("\r\n", (ReadOnlySpan<string?>)buffer), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + text + "\"")
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			WorkingDirectory = install
		});
		Log.Write("updates: " + update.Manifest.Version + " is checked and unpacked; it goes in once the launcher closes");
		static string Cmd(string path)
		{
			return path.TrimEnd('\\').Replace("%", "%%");
		}
	}

	public static bool TryApply(string[] args)
	{
		if (args.Length != 6 || args[0] != "--apply-update")
		{
			return false;
		}
		string obj = args[1];
		string obj2 = args[2];
		string obj3 = args[3];
		string text = args[5];
		string text2 = obj3;
		string text3 = obj2;
		string text4 = obj;
		string path = Path.Combine(Path.GetTempPath(), "RewyndHQUpdate");
		if (!string.Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), Path.TrimEndingDirectorySeparator(text4), StringComparison.OrdinalIgnoreCase) || !Path.GetFullPath(text4).StartsWith(Path.GetFullPath(path) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !HasInstallMarker(text3))
		{
			return true;
		}
		try
		{
			if (int.TryParse(args[4], out var result))
			{
				Process.GetProcessById(result).WaitForExit(120000);
			}
		}
		catch (ArgumentException)
		{
		}
		string contents = "ok " + text;
		try
		{
			CopyOver(text4, text3);
		}
		catch (Exception ex2) when ((ex2 is IOException || ex2 is UnauthorizedAccessException) ? true : false)
		{
			contents = "failed 8";
			try
			{
				CopyOver(text2, text3);
			}
			catch (Exception ex3) when ((ex3 is IOException || ex3 is UnauthorizedAccessException) ? true : false)
			{
			}
			try
			{
				File.WriteAllText(Path.Combine(Paths.Data, "update-error.txt"), ex2.Message);
			}
			catch (IOException)
			{
			}
		}
		try
		{
			File.WriteAllText(ResultFile, contents);
		}
		catch (IOException)
		{
		}
		Process.Start(new ProcessStartInfo(Path.Combine(text3, Path.GetFileName(Environment.ProcessPath)))
		{
			UseShellExecute = false,
			WorkingDirectory = text3
		});
		return true;
	}

	internal static void CopyOver(string from, string to)
	{
		bool flag = default;
		foreach (string item in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
		{
			string text = Path.Combine(to, Path.GetRelativePath(from, item));
			Directory.CreateDirectory(Path.GetDirectoryName(text));
			int num = 1;
			while (true)
			{
				try
				{
					File.Copy(item, text, overwrite: true);
				}
				catch (Exception ex) when (((Func<bool>)delegate
				{
					// Could not convert BlockContainer to single expression
					flag = num < 30;
					if (flag)
					{
						flag = ((ex is IOException || ex is UnauthorizedAccessException) ? true : false);
					}
					return flag;
				}).Invoke())
				{
					Thread.Sleep(1000);
					goto IL_008d;
				}
				break;
				IL_008d:
				num++;
			}
		}
	}

	private static void ClearOldAttempts(string updates)
	{
		string[] directories = Directory.GetDirectories(updates);
		foreach (string path in directories)
		{
			try
			{
				Directory.Delete(path, recursive: true);
			}
			catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
			{
				Log.Write("updates: left " + Path.GetFileName(path) + " (in use): " + ex.Message);
			}
		}
		directories = Directory.GetFiles(updates, "apply*.cmd");
		foreach (string path2 in directories)
		{
			try
			{
				File.Delete(path2);
			}
			catch (Exception ex2) when ((ex2 is IOException || ex2 is UnauthorizedAccessException) ? true : false)
			{
			}
		}
	}

	public static int? TakeFailedInstall()
	{
		try
		{
			if (!File.Exists(ResultFile))
			{
				return null;
			}
			string text = File.ReadAllText(ResultFile).Trim();
			File.Delete(ResultFile);
			if (!text.StartsWith("failed", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			int result;
			return int.TryParse(text.Substring("failed".Length).Trim(), out result) ? result : (-1);
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			return null;
		}
	}

	internal static void BackupReplacedFiles(string root, string install, string backup, CancellationToken cancellation)
	{
		Directory.CreateDirectory(backup);
		foreach (string item in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
		{
			cancellation.ThrowIfCancellationRequested();
			string relativePath = Path.GetRelativePath(root, item);
			string text = Path.Combine(install, relativePath);
			if (File.Exists(text))
			{
				string text2 = Path.Combine(backup, relativePath);
				Directory.CreateDirectory(Path.GetDirectoryName(text2));
				File.Copy(text, text2);
			}
		}
	}

	private static void SyncInstalledVersion()
	{
		string channel = Channel;
		if (channel == null)
		{
			return;
		}
		string installFolder = InstallFolder;
		if (installFolder == null)
		{
			return;
		}
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser;
			using RegistryKey registryKey2 = registryKey.OpenSubKey("Software\\RewyndFN\\" + channel);
			if (!(registryKey2?.GetValue("InstallFolder") is string path) || !string.Equals(Path.TrimEndingDirectorySeparator(installFolder), Path.TrimEndingDirectorySeparator(path), StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
			using RegistryKey registryKey3 = registryKey.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall");
			if (registryKey3 == null)
			{
				return;
			}
			string text = ((channel == "Public") ? "RewyndFN" : ("RewyndFN " + channel + " Launcher"));
			string[] subKeyNames = registryKey3.GetSubKeyNames();
			foreach (string text2 in subKeyNames)
			{
				if (!Guid.TryParse(text2, out var _))
				{
					continue;
				}
				using RegistryKey registryKey4 = registryKey3.OpenSubKey(text2);
				if (registryKey4?.GetValue("DisplayName") as string != text || registryKey4.GetValue("Publisher") as string != "RewyndFN")
				{
					continue;
				}
				object value = registryKey4.GetValue("WindowsInstaller");
				if (value is int && (int)value == 1 && Version.TryParse(registryKey4.GetValue("DisplayVersion") as string, out Version result2) && !(result2 >= Running))
				{
					using RegistryKey registryKey5 = registryKey3.OpenSubKey(text2, writable: true);
					registryKey5?.SetValue("DisplayVersion", Running.ToString(3));
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("Installed version sync: " + ex.Message);
		}
	}

	public static Manifest? TakeInstalledNotes()
	{
		SyncInstalledVersion();
		string path = Path.Combine(Paths.Data, "pending-patch-notes.json");
		if (!File.Exists(path))
		{
			return null;
		}
		try
		{
			Manifest manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(path), new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			});
			if ((object)manifest != null)
			{
				Version version = LauncherUpdater.ParseVersion(manifest.Version);
				if ((object)version != null && !(version > Running))
				{
					File.Delete(path);
					return manifest;
				}
			}
			return null;
		}
		catch (Exception ex)
		{
			Log.Write("updates: patch notes unreadable: " + ex.Message);
			try
			{
				File.Delete(path);
			}
			catch (IOException)
			{
			}
			return null;
		}
	}

	public static string Describe(Manifest manifest)
	{
		StringBuilder stringBuilder = new StringBuilder();
		string[] array = manifest.Notes?.Fixed;
		if (array != null && array.Length > 0)
		{
			stringBuilder.AppendLine("FIXED");
			string[] array2 = array;
			foreach (string text in array2)
			{
				stringBuilder.AppendLine("•  " + text);
			}
		}
		string[] array3 = manifest.Notes?.Added;
		if (array3 != null && array3.Length > 0)
		{
			if (stringBuilder.Length > 0)
			{
				stringBuilder.AppendLine();
			}
			stringBuilder.AppendLine("ADDED");
			string[] array2 = array3;
			foreach (string text2 in array2)
			{
				stringBuilder.AppendLine("•  " + text2);
			}
		}
		if (stringBuilder.Length <= 0)
		{
			return "No notes for this version.";
		}
		return stringBuilder.ToString().TrimEnd();
	}

	public static bool VerifySignature(byte[] data, string signatureBase64)
	{
		try
		{
			byte[] array = Convert.FromBase64String("MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE/4RUaf18XmFmst4JSPPv7syT7KuBnzWCSSuTbOTzRD+zZiH/QH4qo1c30oCCm4Vj+g661Fizaa80hwfxSiQm9g==");
			byte[] signature = Convert.FromBase64String(signatureBase64);
			try
			{
				using ECDsa eCDsa = ECDsa.Create();
				eCDsa.ImportSubjectPublicKeyInfo(array, out var _);
				if (eCDsa.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
				{
					return true;
				}
			}
			catch (Exception ex) when ((ex is CryptographicException || ex is PlatformNotSupportedException) ? true : false)
			{
			}
			return P256.Verify(array, data, signature);
		}
		catch (FormatException)
		{
			return false;
		}
	}
}
