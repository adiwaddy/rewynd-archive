using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ReTilted.Launcher.Services;

public static class CustomPaks
{
	public sealed record Pack(string Id, string Title, int Changelist, string[] Paks);

	public static readonly Pack Omen = new Pack("omen", "Omen custom skins", 4019403, new string[2] { "pakchunk2000-WindowsClient", "pakchunk2001-WindowsClient" });

	private static string OwnName(Pack pack, string pak, string ext)
	{
		return $"pakchunkRewyndHQ{char.ToUpperInvariant(pack.Id[0])}{pack.Id.Substring(1)}{pak.Replace("pakchunk", "").Replace("-WindowsClient", "")}-WindowsClient_P{ext}";
	}

	private static string PaksFolder(string buildRoot)
	{
		return Path.Combine(buildRoot, "FortniteGame", "Content", "Paks");
	}

	public static List<string> Missing(Pack pack, string source)
	{
		return (from f in pack.Paks.SelectMany((string p) => new string[2]
			{
				p + ".pak",
				p + ".sig"
			})
			where !File.Exists(Path.Combine(source, f))
			select f).ToList();
	}

	public static bool IsInstalled(Pack pack, string buildRoot)
	{
		return pack.Paks.All((string p) => File.Exists(Path.Combine(PaksFolder(buildRoot), OwnName(pack, p, ".pak"))));
	}

	public static async Task InstallAsync(Pack pack, string source, string buildRoot, IProgress<double>? progress, CancellationToken token)
	{
		string target = PaksFolder(buildRoot);
		if (!Directory.Exists(target))
		{
			throw new DirectoryNotFoundException("The build has no FortniteGame\\Content\\Paks folder.");
		}
		List<(string, string)> list = pack.Paks.SelectMany((string p) => new (string, string)[2]
		{
			(p + ".pak", OwnName(pack, p, ".pak")),
			(p + ".sig", OwnName(pack, p, ".sig"))
		}).ToList();
		long total = list.Sum(((string, string) f) => new FileInfo(Path.Combine(source, f.Item1)).Length);
		long done = 0L;
		foreach (var item3 in list)
		{
			string item = item3.Item1;
			string item2 = item3.Item2;
			string final = Path.Combine(target, item2);
			string temp = final + ".partial";
			await using (FileStream input = new FileStream(Path.Combine(source, item), FileMode.Open, FileAccess.Read, FileShare.Read, 1048576, useAsync: true))
			{
				await using FileStream output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1048576, useAsync: true);
				byte[] buffer = new byte[1048576];
				while (true)
				{
					int num;
					int read = (num = await input.ReadAsync(buffer, token));
					if (num <= 0)
					{
						break;
					}
					await output.WriteAsync(buffer.AsMemory(0, read), token);
					done += read;
					progress?.Report((total == 0L) ? 1.0 : ((double)done / (double)total));
				}
			}
			File.Move(temp, final, overwrite: true);
		}
		Log.Write("custom paks: " + pack.Id + " installed in " + target);
	}

	public static int Remove(Pack pack, string buildRoot)
	{
		string text = PaksFolder(buildRoot);
		int num = 0;
		string[] paks = pack.Paks;
		foreach (string pak in paks)
		{
			string[] array = new string[4] { ".pak", ".sig", ".pak.partial", ".sig.partial" };
			foreach (string ext in array)
			{
				string text2 = Path.Combine(text, OwnName(pack, pak, ext));
				if (File.Exists(text2))
				{
					try
					{
						File.Delete(text2);
						num++;
					}
					catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
					{
						Log.Write("custom paks: couldn't remove " + text2 + ": " + ex.Message);
					}
				}
			}
		}
		Log.Write($"custom paks: {pack.Id} removed from {text} ({num} files)");
		return num;
	}
}
