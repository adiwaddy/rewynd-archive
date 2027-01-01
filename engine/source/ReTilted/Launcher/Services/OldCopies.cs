using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualBasic.FileIO;

namespace ReTilted.Launcher.Services;

public static class OldCopies
{
	private static readonly string[] Markers = new string[4] { LaunchChannel.InstallMarker, LaunchChannel.LegacyInstallMarker, "rewyndhq-tester.install", "rewyndhq-admin.install" };

	private static readonly string[] SourceFolders = new string[5] { ".git", "launcher", "game", "worker", "dev" };

	private static readonly string[] OwnNames = new string[6] { "dlls", "backend", "gamedata", "PLAY-RETILTED.txt", "integrity.json", "integrity.json.sig" };

	private static bool TakesAll => true;

	private static bool IsLauncherExe(string name)
	{
		string value = (TakesAll ? "RewyndFN" : "ReTilted-Public");
		if (!name.StartsWith(value, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		string text = name.Split('.')[0];
		if (TakesAll && !text.Equals("RewyndFN", StringComparison.OrdinalIgnoreCase) && !text.Equals("ReTilted-Public", StringComparison.OrdinalIgnoreCase) && !text.Equals("RewyndFN-Tester", StringComparison.OrdinalIgnoreCase) && !text.Equals("RewyndFN-Admin", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".exe.old", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".exe.new", StringComparison.OrdinalIgnoreCase))
		{
			return name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static bool IsMarker(string name)
	{
		if (!TakesAll)
		{
			return name.Equals("rewyndhq.install", StringComparison.OrdinalIgnoreCase);
		}
		return Markers.Contains(name, StringComparer.OrdinalIgnoreCase);
	}

	private static bool IsOwn(string name)
	{
		if (!OwnNames.Contains(name, StringComparer.OrdinalIgnoreCase) && !IsMarker(name))
		{
			return IsLauncherExe(name);
		}
		return true;
	}

	private static bool IsSourceCheckout(string dir)
	{
		return SourceFolders.Any((string name) => Directory.Exists(Path.Combine(dir, name)));
	}

	private static bool IsOldCopy(string dir)
	{
		if (IsSourceCheckout(dir))
		{
			return false;
		}
		string[] source;
		try
		{
			source = Directory.GetFiles(dir).Select(Path.GetFileName).OfType<string>()
				.ToArray();
		}
		catch (Exception)
		{
			return false;
		}
		if (source.Any(IsMarker))
		{
			return true;
		}
		if (TakesAll && source.Any((string f) => IsLauncherExe(f) && f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) && Directory.Exists(Path.Combine(dir, "dlls")))
		{
			return Directory.Exists(Path.Combine(dir, "backend"));
		}
		return false;
	}

	public static void MigrateOnce()
	{
		string installFolder = Updates.InstallFolder;
		if (installFolder == null)
		{
			return;
		}
		string path = Path.Combine(Paths.Data, "old-copies-migrated.txt");
		if (File.Exists(path))
		{
			return;
		}
		try
		{
			int num = 0;
			foreach (string item in Find(installFolder))
			{
				if (Recycle(item))
				{
					num++;
				}
			}
			RemoveShortcuts(installFolder);
			File.WriteAllText(path, $"{DateTimeOffset.Now:o} {num} old cop{((num == 1) ? "y" : "ies")} moved to the Recycle Bin");
			Log.Write($"old copies: {num} old {"Public"} launcher folder(s) moved to the Recycle Bin");
		}
		catch (Exception ex)
		{
			Log.Write("old copies: " + ex.Message);
		}
	}

	private static IEnumerable<string> Roots()
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		List<string> list = new List<string>
		{
			Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
			Environment.GetFolderPath(Environment.SpecialFolder.Personal),
			Path.Combine(folderPath, "Downloads"),
			Path.Combine(folderPath, "Desktop"),
			Path.Combine(folderPath, "Documents")
		};
		string[] array = new string[2]
		{
			Environment.GetEnvironmentVariable("OneDrive"),
			Environment.GetEnvironmentVariable("OneDriveConsumer")
		};
		foreach (string text in array)
		{
			if (!string.IsNullOrEmpty(text))
			{
				list.Add(Path.Combine(text, "Desktop"));
				list.Add(Path.Combine(text, "Documents"));
			}
		}
		return (from p in list.Where(Directory.Exists)
			select Path.GetFullPath(p).TrimEnd('\\')).Distinct(StringComparer.OrdinalIgnoreCase);
	}

	public static string? NewestOldBackendData()
	{
		string installFolder = Updates.InstallFolder;
		if (installFolder == null || !TakesAll)
		{
			return null;
		}
		try
		{
			return (from dir in (from dir in Find(installFolder)
					select Path.Combine(dir, "backend", "data")).Where(Directory.Exists)
				where Directory.EnumerateFiles(dir, "*", System.IO.SearchOption.AllDirectories).Any()
				orderby Directory.EnumerateFiles(dir, "*", System.IO.SearchOption.AllDirectories).Max((Func<string, DateTime>)File.GetLastWriteTimeUtc) descending
				select dir).FirstOrDefault();
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static IEnumerable<string> Find(string install)
	{
		string self = Path.GetFullPath(install).TrimEnd('\\');
		HashSet<string> found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string item in Roots())
		{
			Walk(item, 0);
		}
		return found;
		void Walk(string dir, int depth)
		{
			if (!string.Equals(dir.TrimEnd('\\'), self, StringComparison.OrdinalIgnoreCase))
			{
				if (IsOldCopy(dir))
				{
					found.Add(dir);
				}
				else if (!IsSourceCheckout(dir) && depth < 3)
				{
					string[] directories;
					try
					{
						directories = Directory.GetDirectories(dir);
					}
					catch (Exception)
					{
						return;
					}
					string[] array = directories;
					foreach (string text in array)
					{
						string fileName = Path.GetFileName(text);
						if (!fileName.StartsWith('.') && !fileName.Equals("node_modules", StringComparison.OrdinalIgnoreCase) && (new DirectoryInfo(text).Attributes & FileAttributes.ReparsePoint) == 0)
						{
							Walk(text, depth + 1);
						}
					}
				}
			}
		}
	}

	private static bool Recycle(string folder)
	{
		if (Directory.Exists(Path.Combine(folder, "backend", "data", "accounts")))
		{
			return false;
		}
		string[] fileSystemEntries = Directory.GetFileSystemEntries(folder);
		List<string> list = fileSystemEntries.Where((string e) => IsOwn(Path.GetFileName(e))).ToList();
		if (list.Count == 0)
		{
			return false;
		}
		if (list.Count == fileSystemEntries.Length)
		{
			FileSystem.DeleteDirectory(folder, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
			Log.Write("old copies: " + folder + " moved to the Recycle Bin");
			return true;
		}
		foreach (string item in list)
		{
			if (Directory.Exists(item))
			{
				FileSystem.DeleteDirectory(item, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
			}
			else
			{
				FileSystem.DeleteFile(item, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
			}
		}
		Log.Write($"old copies: RewyndFN's files in {folder} moved to the Recycle Bin; {fileSystemEntries.Length - list.Count} other item(s) there kept");
		return true;
	}

	private static void RemoveShortcuts(string install)
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
		if (!Directory.Exists(folderPath))
		{
			return;
		}
		Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
		if (typeFromProgID == null)
		{
			return;
		}
		dynamic val = null;
		try
		{
			val = Activator.CreateInstance(typeFromProgID);
			string[] files = Directory.GetFiles(folderPath, "*.lnk");
			foreach (string text in files)
			{
				string text2;
				try
				{
					text2 = (string)val.CreateShortcut(text).TargetPath;
				}
				catch (Exception)
				{
					continue;
				}
				if (text2.Length != 0 && IsLauncherExe(Path.GetFileName(text2)) && text2.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !Path.GetDirectoryName(text2).TrimEnd('\\').Equals(install.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) && !File.Exists(text2))
				{
					FileSystem.DeleteFile(text, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
					Log.Write("old copies: shortcut " + Path.GetFileName(text) + " to an old copy removed");
				}
			}
		}
		catch (Exception ex2)
		{
			Log.Write("old copies: shortcuts: " + ex2.Message);
		}
		finally
		{
			if (val != null)
			{
				Marshal.FinalReleaseComObject(val);
			}
		}
	}

	public static void ImportBeforeStart()
	{
		if (!TakesAll || Updates.InstallFolder == null)
		{
			return;
		}
		try
		{
			ImportChannelData();
		}
		catch (Exception ex)
		{
			Log.Write("old copies: bringing a Tester's or Admin's data over: " + ex.Message);
		}
	}

	private static void ImportChannelData()
	{
		if (File.Exists(Paths.SettingsFile) || Directory.Exists(Path.Combine(Paths.BackendData, "accounts")))
		{
			return;
		}
		string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		string text = (from name in new string[2] { "RewyndFN Tester", "RewyndFN Admin" }
			select Path.Combine(local, name) into dir
			where File.Exists(Path.Combine(dir, "settings.json"))
			orderby File.GetLastWriteTimeUtc(Path.Combine(dir, "settings.json")) descending
			select dir).FirstOrDefault();
		if (text == null)
		{
			return;
		}
		int num = 0;
		foreach (string item in Directory.EnumerateFiles(text, "*", System.IO.SearchOption.AllDirectories))
		{
			string relativePath = Path.GetRelativePath(text, item);
			if (!relativePath.StartsWith("Logs" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
			{
				string text2 = Path.Combine(Paths.Data, relativePath);
				if (!File.Exists(text2))
				{
					Directory.CreateDirectory(Path.GetDirectoryName(text2));
					File.Copy(item, text2);
					num++;
				}
			}
		}
		try
		{
			if (JsonNode.Parse(File.ReadAllText(Paths.SettingsFile)) is JsonObject jsonObject)
			{
				jsonObject["BackendPort"] = 8640;
				File.WriteAllText(Paths.SettingsFile, jsonObject.ToJsonString(new JsonSerializerOptions
				{
					WriteIndented = true
				}));
			}
		}
		catch (Exception)
		{
		}
		Log.Write($"old copies: {num} file(s) of {Path.GetFileName(text)}'s data copied to the Public Release (the original is kept)");
	}
}
