using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace ReTilted.Launcher.Services;

public static class LauncherAccess
{
	public sealed record Grant(string Token, DateTimeOffset Expires, RemoteAccounts.LauncherRoles Access, string? BuildVersion);

	public sealed record Denial(string Reason, string Message, string? Invite);

	public sealed record TesterBuild(string Id, string Channel, string Version, string Sha256, string? Note, long CreatedAt, long? RevokedAt, string? CreatedByName);

	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(15L)
	};

	private static string? _exeSha;

	public static bool IsGatedLauncher => false;

	public static bool IsTesterLauncher => false;

	public static string Channel => "public";

	public static string LauncherName => "Public Release";

	public static string ExeSha256()
	{
		if (_exeSha != null)
		{
			return _exeSha;
		}
		using FileStream source = File.OpenRead(Environment.ProcessPath ?? throw new InvalidOperationException("No exe path."));
		return _exeSha = Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant();
	}

	public static async Task<(Grant? Grant, Denial? Denial)> RequestAsync(CancellationToken cancellation = default(CancellationToken))
	{
		Account account = AccountService.Current;
		if (account == null || string.IsNullOrEmpty(account.SessionToken))
		{
			return (Grant: null, Denial: new Denial("expired", "Sign in to continue.", null));
		}
		int status;
		string json;
		try
		{
			using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "https://retilted-accounts.yadielnegron250.workers.dev/access/token");
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", account.SessionToken);
			request.Headers.TryAddWithoutValidation("x-rewyndhq-device", RemoteAccounts.DeviceId);
			JsonObject jsonObject = new JsonObject { ["channel"] = Channel };
			if (IsGatedLauncher)
			{
				jsonObject["exeSha256"] = ExeSha256();
			}
			request.Content = new StringContent(jsonObject.ToJsonString(), Encoding.UTF8, "application/json");
			using HttpResponseMessage response = await Http.SendAsync(request, cancellation);
			status = (int)response.StatusCode;
			json = await response.Content.ReadAsStringAsync(cancellation);
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException) ? true : false)
		{
			Log.Write("access: the accounts server didn't answer");
			return (Grant: null, Denial: new Denial("unverifiable", "RewyndFN's accounts server couldn't be reached, so your access couldn't be checked. Check your internet connection and try again.", account.Invite));
		}
		JsonNode jsonNode;
		try
		{
			jsonNode = JsonNode.Parse(json);
		}
		catch
		{
			jsonNode = null;
		}
		if (status != 200 || jsonNode?["token"] == null)
		{
			string text = jsonNode?["reason"]?.GetValue<string>() ?? ((status == 401) ? "expired" : "unverifiable");
			string message = jsonNode?["error"]?.GetValue<string>() ?? "Your access couldn't be checked.";
			Log.Write($"access: {Channel} refused ({text})");
			return (Grant: null, Denial: new Denial(text, message, jsonNode?["invite"]?.GetValue<string>() ?? account.Invite));
		}
		string value = jsonNode["token"].GetValue<string>();
		string text2 = Check(value, account);
		if (text2 != null)
		{
			Log.Write("access: the token didn't check out (" + text2 + ")");
			return (Grant: null, Denial: new Denial("invalid_token", "The access answer couldn't be verified, so the " + LauncherName + " stays locked.", account.Invite));
		}
		JsonNode? jsonNode2 = jsonNode["access"];
		RemoteAccounts.LauncherRoles access = ((jsonNode2 != null) ? jsonNode2.Deserialize<RemoteAccounts.LauncherRoles>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) : null) ?? new RemoteAccounts.LauncherRoles();
		DateTimeOffset expires = DateTimeOffset.FromUnixTimeMilliseconds(jsonNode["expiresAt"]?.GetValue<long>() ?? 0);
		Log.Write($"access: {Channel} granted until {expires.ToLocalTime():HH:mm}");
		return (Grant: new Grant(value, expires, access, jsonNode["build"]?["version"]?.GetValue<string>()), Denial: null);
	}

	private static string? Check(string token, Account account)
	{
		string[] array = token.Split('.');
		if (array.Length != 3)
		{
			return "shape";
		}
		ECDsa eCDsa = PublicKey();
		if (eCDsa == null)
		{
			if (!IsGatedLauncher)
			{
				return null;
			}
			return "no public key in this build";
		}
		using (eCDsa)
		{
			byte[] bytes = Encoding.ASCII.GetBytes(array[0] + "." + array[1]);
			if (!eCDsa.VerifyData(bytes, FromB64Url(array[2]), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
			{
				return "signature";
			}
		}
		JsonNode jsonNode;
		try
		{
			jsonNode = JsonNode.Parse(FromB64Url(array[1]));
		}
		catch
		{
			return "payload";
		}
		if (jsonNode?["iss"]?.GetValue<string>() != "rewyndhq-accounts")
		{
			return "issuer";
		}
		if (jsonNode["aud"]?.GetValue<string>() != "rewyndhq-launcher/" + Channel)
		{
			return "audience";
		}
		if (DateTimeOffset.FromUnixTimeSeconds(jsonNode["exp"]?.GetValue<long>() ?? 0) <= DateTimeOffset.UtcNow)
		{
			return "expired";
		}
		if (jsonNode["sub"]?.GetValue<string>() != account.Id)
		{
			return "account";
		}
		string text = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(RemoteAccounts.DeviceId))).ToLowerInvariant().Substring(0, 32);
		string text2 = jsonNode["dev"]?.GetValue<string>();
		if (text2 != null && text2 != text)
		{
			return "device";
		}
		if (IsGatedLauncher)
		{
			if (jsonNode["build"]?.GetValue<string>() != ExeSha256())
			{
				return "build";
			}
			JsonNode? jsonNode2 = jsonNode["scope"];
			if (jsonNode2 == null || !jsonNode2.AsArray().Any((JsonNode x) => x?.GetValue<string>() == Channel))
			{
				return "scope";
			}
		}
		return null;
	}

	private static ECDsa? PublicKey()
	{
		try
		{
			using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("access-key.json");
			if (stream == null)
			{
				return null;
			}
			JsonNode jsonNode = JsonNode.Parse(stream);
			return ECDsa.Create(new ECParameters
			{
				Curve = ECCurve.NamedCurves.nistP256,
				Q = new ECPoint
				{
					X = FromB64Url(jsonNode["x"].GetValue<string>()),
					Y = FromB64Url(jsonNode["y"].GetValue<string>())
				}
			});
		}
		catch
		{
			return null;
		}
	}

	private static byte[] FromB64Url(string text)
	{
		string text2 = text.Replace('-', '+').Replace('_', '/');
		return Convert.FromBase64String(text2 + new string('=', (4 - text2.Length % 4) % 4));
	}

	public static async Task<string> SkinLinkAsync(CancellationToken cancellation)
	{
		if (AccountService.PlayingLocally || !AccountService.SignedIn)
		{
			throw new IOException("Sign in to RewyndFN to download the skins.");
		}
		int attempt = 1;
		while (true)
		{
			try
			{
				var (num, jsonNode) = await CallAsync(HttpMethod.Get, "/skins/8.51");
				cancellation.ThrowIfCancellationRequested();
				if (num == 200)
				{
					string text = jsonNode?["url"]?.GetValue<string>();
					if (text != null && text.Length > 0)
					{
						return text;
					}
				}
				Log.Write($"custom skins: the accounts server gave no link ({num})");
				throw new IOException(num switch
				{
					401 => "Your sign-in has expired. Sign out and in again, then try once more.", 
					429 => "Too many tries. Wait a minute, then switch it on again.", 
					_ => "The skin pack isn't up for download right now. Try again later.", 
				});
			}
			catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException) ? true : false) && !cancellation.IsCancellationRequested)
			{
				if (attempt >= 4)
				{
					throw new IOException("RewyndFN's server couldn't be reached. Check your internet connection, then switch it on again.");
				}
				await Task.Delay(TimeSpan.FromSeconds(4 * attempt), cancellation);
			}
			attempt++;
		}
	}

	private static async Task<(int Status, JsonNode? Body)> CallAsync(HttpMethod method, string path, JsonObject? body = null)
	{
		Account current = AccountService.Current;
		using HttpRequestMessage request = new HttpRequestMessage(method, "https://retilted-accounts.yadielnegron250.workers.dev" + path);
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", current?.SessionToken ?? "");
		request.Headers.TryAddWithoutValidation("x-rewyndhq-device", RemoteAccounts.DeviceId);
		if (body != null)
		{
			request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
		}
		using HttpResponseMessage response = await Http.SendAsync(request);
		string json = await response.Content.ReadAsStringAsync();
		JsonNode item;
		try
		{
			item = JsonNode.Parse(json);
		}
		catch
		{
			item = null;
		}
		return (Status: (int)response.StatusCode, Body: item);
	}

	public static async Task<(List<TesterBuild> Builds, string? Error)> BuildsAsync()
	{
		try
		{
			var (num, jsonNode) = await CallAsync(HttpMethod.Get, "/builds");
			if (num != 200)
			{
				return (Builds: new List<TesterBuild>(), Error: jsonNode?["error"]?.GetValue<string>() ?? $"The accounts server answered {num}.");
			}
			object obj;
			if (jsonNode == null)
			{
				obj = null;
			}
			else
			{
				JsonNode? jsonNode2 = jsonNode["builds"];
				obj = ((jsonNode2 != null) ? jsonNode2.Deserialize<List<TesterBuild>>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
				{
					PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
				}) : null);
			}
			if (obj == null)
			{
				obj = new List<TesterBuild>();
			}
			List<TesterBuild> item = (List<TesterBuild>)obj;
			return (Builds: item, Error: null);
		}
		catch (Exception ex)
		{
			return (Builds: new List<TesterBuild>(), Error: ex.Message);
		}
	}

	public static async Task<string?> RegisterBuildAsync(string exePath, string version, string note, string channel = "tester")
	{
		_ = 2;
		try
		{
			long size;
			string sha;
			await using (FileStream stream = File.OpenRead(exePath))
			{
				size = stream.Length;
				sha = Convert.ToHexString(await SHA256.HashDataAsync(stream)).ToLowerInvariant();
			}
			var (num, jsonNode) = await CallAsync(HttpMethod.Post, "/builds/register", new JsonObject
			{
				["channel"] = channel,
				["version"] = version,
				["sha256"] = sha,
				["size"] = size,
				["note"] = note
			});
			return (num == 200) ? null : (jsonNode?["error"]?.GetValue<string>() ?? $"The accounts server answered {num}.");
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	public static Task<string?> RevokeBuildAsync(string id)
	{
		return BuildActionAsync("revoke", id);
	}

	public static Task<string?> RestoreBuildAsync(string id)
	{
		return BuildActionAsync("restore", id);
	}

	public static Task<string?> DeleteBuildAsync(string id)
	{
		return BuildActionAsync("delete", id);
	}

	private static async Task<string?> BuildActionAsync(string action, string id)
	{
		try
		{
			var (num, jsonNode) = await CallAsync(HttpMethod.Post, "/builds/" + action, new JsonObject { ["id"] = id });
			return (num == 200) ? null : (jsonNode?["error"]?.GetValue<string>() ?? $"The accounts server answered {num}.");
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	public static bool ScheduleCleanup()
	{
		string text = Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? "";
		if (!IsGatedLauncher || text.Length < 4 || !Updates.HasInstallMarker(text))
		{
			return false;
		}
		string text2 = Path.Combine(Path.GetTempPath(), $"rewyndhq-tester-cleanup-{Environment.ProcessId}.cmd");
		File.WriteAllText(text2, "@echo off\r\ntimeout /t 3 /nobreak >nul\r\n" + $"if exist \"{Path.Combine(text, LaunchChannel.InstallMarker)}\" rmdir /s /q \"{text}\"\r\n" + "rmdir /s /q \"" + Paths.Data + "\"\r\ndel \"%~f0\"\r\n");
		Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + text2 + "\"")
		{
			CreateNoWindow = true,
			UseShellExecute = false
		});
		Log.Write("access: Tester Launcher cleanup scheduled");
		return true;
	}
}
