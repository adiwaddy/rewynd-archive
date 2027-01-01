using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace ReTilted.Launcher.Services;

public static class TamperWatch
{
	public sealed record FileCheck(bool Checked, IReadOnlyList<(string File, string Kind)> Changed, bool BlocksPlay);

	public static FileCheck CheckProgramFiles()
	{
		if (Updates.HasInstallMarker(AppContext.BaseDirectory))
		{
			return VerifyPackage(AppContext.BaseDirectory);
		}
		return new FileCheck(Checked: false, Array.Empty<(string, string)>(), BlocksPlay: false);
	}

	public static FileCheck VerifyPackage(string folder)
	{
		if (!UpdateKey.IsSet)
		{
			return Failed("launcher", "missing release verification key");
		}
		string text = Path.Combine(folder, "integrity.json");
		if (!File.Exists(text))
		{
			return Failed("integrity.json", "missing from installation");
		}
		if (!File.Exists(text + ".sig"))
		{
			return Failed("integrity.json.sig", "missing from installation");
		}
		try
		{
			return CheckSignedFiles(folder, text);
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException || ex is JsonException || ex is CryptographicException) ? true : false)
		{
			Log.Write("integrity: " + ex.GetType().Name + " while verifying package");
			return Failed("installation", "unreadable or damaged, close other instances and retry");
		}
		static FileCheck Failed(string file, string reason)
		{
			return new FileCheck(Checked: true, new (string, string)[1] { (file, reason) }, BlocksPlay: true);
		}
	}

	private static FileCheck CheckSignedFiles(string folder, string list)
	{
		List<(string, string)> list2 = new List<(string, string)>();
		byte[] array = File.ReadAllBytes(list);
		if (!Updates.VerifySignature(array, File.ReadAllText(list + ".sig").Trim()))
		{
			list2.Add(("integrity.json", "the signed file list itself was changed"));
			return new FileCheck(Checked: true, list2, BlocksPlay: true);
		}
		Dictionary<string, string> dictionary = JsonSerializer.Deserialize<Dictionary<string, string>>(array) ?? new Dictionary<string, string>();
		string[] array2 = new string[5] { "ReTilted-Public.exe", "RewyndEngine.exe", "dlls/RewyndHQServer.dll", "dlls/RewyndHQClient.dll", "dlls/RewyndHQRedirect.dll" };
		foreach (string text in array2)
		{
			if (!dictionary.ContainsKey(text))
			{
				list2.Add((text, "not listed for this release"));
			}
		}
		bool blocksPlay = list2.Count > 0;
		foreach (var (text4, value) in dictionary)
		{
			string path = Path.Combine(folder, text4.Replace('/', Path.DirectorySeparatorChar));
			string item;
			if (!File.Exists(path))
			{
				item = "missing";
				goto IL_014d;
			}
			using (FileStream source = File.OpenRead(path))
			{
				if (Convert.ToHexString(SHA256.HashData(source)).Equals(value, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				item = "changed";
				goto IL_014d;
			}
			IL_014d:
			list2.Add((text4, item));
			string text5 = text4.ToLowerInvariant();
			if (text5.EndsWith(".exe") || text5.StartsWith("dlls/") || text5.StartsWith("backend/src/") || text5.StartsWith("backend/node_modules/") || text5 == "backend/package.json")
			{
				blocksPlay = true;
			}
		}
		if (list2.Count > 0)
		{
			Log.Write($"integrity: {list2.Count} RewyndFN file(s) differ from the signed list: {string.Join(", ", list2.Take(8).Select(((string File, string Kind) c) => c.File))}");
		}
		return new FileCheck(Checked: true, list2, blocksPlay);
	}
}
