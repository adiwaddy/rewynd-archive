using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace ReTilted.Launcher.Services;

public static class BrowserFiles
{
	private static readonly string[] Needed = new string[5]
	{
		"cef.pak",
		"cef_100_percent.pak",
		"cef_200_percent.pak",
		"cef_extensions.pak",
		Path.Combine("locales", "en-US.pak")
	};

	private static string Folder(string root)
	{
		InlineArray6<string> buffer = default;
		buffer[0] = root;
		buffer[1] = "Engine";
		buffer[2] = "Binaries";
		buffer[3] = "ThirdParty";
		buffer[4] = "CEF3";
		buffer[5] = "Win64";
		return Path.Combine(buffer);
	}

	public static bool Missing(string root)
	{
		try
		{
			string path = Path.Combine(Folder(root), "Resources");
			return File.Exists(Path.Combine(Folder(root), "libcef.dll")) && !File.Exists(Path.Combine(path, "resources.pak")) && !File.Exists(Path.Combine(path, "chrome_100_percent.pak")) && !Whole(root);
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			return false;
		}
	}

	private static bool Whole(string root)
	{
		return Needed.All((string name) => File.Exists(Path.Combine(Folder(root), "Resources", name)));
	}

	public static bool Repair(string root, IEnumerable<string> others)
	{
		if (!Missing(root))
		{
			return true;
		}
		try
		{
			string one = Path.Combine(Folder(root), "libcef.dll");
			string path = Path.Combine(Folder(root), "Resources");
			foreach (string other in others)
			{
				string text = Path.Combine(Folder(other), "Resources");
				if (string.Equals(Path.GetFullPath(other), Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase) || !File.Exists(Path.Combine(Folder(other), "libcef.dll")) || !Whole(other) || !Same(one, Path.Combine(Folder(other), "libcef.dll")))
				{
					continue;
				}
				int num = 0;
				foreach (string item in Directory.EnumerateFiles(text, "*.pak", SearchOption.AllDirectories))
				{
					string text2 = Path.Combine(path, Path.GetRelativePath(text, item));
					if (!File.Exists(text2))
					{
						Directory.CreateDirectory(Path.GetDirectoryName(text2));
						File.Copy(item, text2 + ".partial", overwrite: true);
						File.Move(text2 + ".partial", text2);
						num++;
					}
				}
				Log.Write($"game browser: {num} missing file(s) put back in {root}, from {other}");
				return Whole(root);
			}
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			Log.Write("game browser: couldn't repair " + root + ": " + ex.Message);
		}
		return false;
	}

	private static bool Same(string one, string two)
	{
		if (new FileInfo(one).Length != new FileInfo(two).Length)
		{
			return false;
		}
		using FileStream source = File.OpenRead(one);
		using FileStream source2 = File.OpenRead(two);
		return ((ReadOnlySpan<byte>)SHA256.HashData(source).AsSpan()).SequenceEqual((ReadOnlySpan<byte>)SHA256.HashData(source2));
	}
}
