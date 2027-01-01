using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ReTilted.Hosting.Builds;

namespace ReTilted.Launcher.Services;

public static class BuildDetector
{
	public static readonly SeasonInfo[] SeasonList = new SeasonInfo[15]
	{
		new SeasonInfo(0, "PRE-SEASON", "Chapter 1 · Pre-Season", "keyart-s0.jpg"),
		new SeasonInfo(1, "SEASON 1", "Chapter 1 · Season 1", "keyart-s1.jpg"),
		new SeasonInfo(2, "SEASON 2", "Chapter 1 · Season 2", "keyart-s2.jpg"),
		new SeasonInfo(3, "SEASON 3", "Chapter 1 · Season 3", "keyart-s3.jpg"),
		new SeasonInfo(4, "SEASON 4", "Chapter 1 · Season 4", "keyart-s4.jpg"),
		new SeasonInfo(5, "SEASON 5", "Chapter 1 · Season 5", "keyart-s5.jpg"),
		new SeasonInfo(6, "SEASON 6", "Chapter 1 · Season 6", "keyart-s6.jpg"),
		new SeasonInfo(7, "SEASON 7", "Chapter 1 · Season 7", "keyart-s7.jpg"),
		new SeasonInfo(8, "SEASON 8", "Chapter 1 · Season 8", "keyart-s8.jpg"),
		new SeasonInfo(9, "SEASON 9", "Chapter 1 · Season 9", "keyart-s9.jpg"),
		new SeasonInfo(10, "SEASON X", "Chapter 1 · Season X", "keyart-s10.jpg"),
		new SeasonInfo(11, "CH2 SEASON 1", "Chapter 2 · Season 1", "keyart-s11.jpg"),
		new SeasonInfo(12, "CH2 SEASON 2", "Chapter 2 · Season 2", "keyart-s12.jpg"),
		new SeasonInfo(13, "CH2 SEASON 3", "Chapter 2 · Season 3", "keyart-s13.jpg"),
		new SeasonInfo(14, "CH2 SEASON 4", "Chapter 2 · Season 4", "keyart-s14.jpg")
	};

	public static readonly KnownBuild[] Catalog = KnownBuilds.FullBuilds.Select(((int Changelist, string Version) b) => new KnownBuild(b.Changelist, b.Version, "", GuessSeason(b.Version)?.Number ?? 0)).ToArray();

	public static readonly SeasonProfile[] Seasons = Catalog.Select((KnownBuild b) =>
	{
		SeasonInfo seasonInfo = SeasonOf(b.Season);
		return new SeasonProfile(b.Changelist, b.Version, Math.Max(1, seasonInfo.Number), seasonInfo.TemplateId, seasonInfo.Short, seasonInfo.Display, seasonInfo.KeyArt);
	}).ToArray();

	private const string ExeRelative = "FortniteGame\\Binaries\\Win64\\FortniteClient-Win64-Shipping.exe";

	private const string LegacyExe = "FortniteGame\\Binaries\\Win32\\FortniteClient-Win32-Shipping.exe";

	private static readonly Regex BuildString = new Regex("\\+\\+Fortnite\\+(?<branch>[A-Za-z0-9.\\-]+?)-CL-(?<cl>\\d{7,8})", RegexOptions.Compiled);

	private static readonly Regex BranchVersion = new Regex("Release-(?<ver>\\d+\\.\\d+(?:\\.\\d+)?)", RegexOptions.Compiled);

	public static IEnumerable<KnownBuild> Listed => Catalog;

	public static bool HasMatchServer(int changelist)
	{
		return Catalog.Any((KnownBuild b) => b.Changelist == changelist);
	}

	public static bool IsRemoved(int changelist)
	{
		return (object)Lookup(changelist) == null;
	}

	public static SeasonProfile? Match(int changelist)
	{
		return Seasons.FirstOrDefault((SeasonProfile s) => s.Changelist == changelist);
	}

	public static SeasonProfile? PlayProfileFor(int changelist, string version)
	{
		return Match(changelist);
	}

	public static KnownBuild? Lookup(int changelist)
	{
		return Listed.FirstOrDefault((KnownBuild b) => b.Changelist == changelist);
	}

	public static SeasonInfo SeasonOf(int number)
	{
		return SeasonList.FirstOrDefault((SeasonInfo s) => s.Number == number) ?? SeasonList[^1];
	}

	public static SeasonInfo? GuessSeason(string version)
	{
		string[] array = version.Split('.');
		if (array.Length < 2 || !int.TryParse(array[0], out var result) || !int.TryParse(array[1], out var result2))
		{
			return null;
		}
		int num = ((result != 1) ? result : ((result2 >= 8) ? ((result2 <= 10) ? 1 : 2) : 0));
		if (num < 0 || num > 14)
		{
			return null;
		}
		return SeasonOf(num);
	}

	public static string ClientPath(string root)
	{
		string text = Path.Combine(root, "FortniteGame\\Binaries\\Win64\\FortniteClient-Win64-Shipping.exe");
		if (File.Exists(text))
		{
			return text;
		}
		string text2 = Path.Combine(root, "FortniteGame\\Binaries\\Win32\\FortniteClient-Win32-Shipping.exe");
		if (!File.Exists(text2))
		{
			return text;
		}
		return text2;
	}

	public static string? FindRoot(string picked)
	{
		DirectoryInfo directoryInfo = new DirectoryInfo(picked);
		for (DirectoryInfo directoryInfo2 = directoryInfo; directoryInfo2 != null; directoryInfo2 = directoryInfo2.Parent)
		{
			if (File.Exists(ClientPath(directoryInfo2.FullName)))
			{
				return directoryInfo2.FullName;
			}
		}
		if (!directoryInfo.Exists)
		{
			return null;
		}
		Queue<(DirectoryInfo, int)> queue = new Queue<(DirectoryInfo, int)>();
		queue.Enqueue((directoryInfo, 0));
		int num = 0;
		while (queue.Count > 0 && num < 2000)
		{
			var (directoryInfo3, num2) = queue.Dequeue();
			IEnumerable<DirectoryInfo> enumerable;
			try
			{
				enumerable = directoryInfo3.EnumerateDirectories().ToList();
			}
			catch (Exception ex) when ((ex is UnauthorizedAccessException || ex is IOException) ? true : false)
			{
				continue;
			}
			foreach (DirectoryInfo item in enumerable)
			{
				num++;
				if (File.Exists(ClientPath(item.FullName)))
				{
					return item.FullName;
				}
				if (num2 + 1 < 4 && !item.Name.Equals("FortniteGame", StringComparison.OrdinalIgnoreCase))
				{
					queue.Enqueue((item, num2 + 1));
				}
			}
		}
		return null;
	}

	public static string VersionFor(string branch, int changelist)
	{
		KnownBuild knownBuild = Lookup(changelist);
		if (knownBuild != null)
		{
			return knownBuild.Version;
		}
		Match match = BranchVersion.Match(branch);
		if (!match.Success)
		{
			return branch;
		}
		return match.Groups["ver"].Value;
	}

	public static async Task<BuildInfo?> DetectAsync(string picked, CancellationToken ct = default(CancellationToken))
	{
		string root = await Task.Run(() => FindRoot(picked), ct);
		if (root == null)
		{
			return null;
		}
		string exe = ClientPath(root);
		if (exe.EndsWith("FortniteGame\\Binaries\\Win32\\FortniteClient-Win32-Shipping.exe", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		return await Task.Run(() =>
		{
			byte[] array = new byte[4194560];
			using FileStream fileStream = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, FileOptions.SequentialScan);
			int num = 0;
			while (true)
			{
				ct.ThrowIfCancellationRequested();
				int num2 = fileStream.Read(array, num, 4194304);
				if (num2 <= 0)
				{
					break;
				}
				int num3 = num + num2;
				string[] array2 = new string[2]
				{
					Encoding.Unicode.GetString(array, 0, num3 & -2),
					Encoding.ASCII.GetString(array, 0, num3)
				};
				foreach (string input in array2)
				{
					Match match = BuildString.Match(input);
					if (match.Success)
					{
						string value = match.Groups["branch"].Value;
						int changelist = int.Parse(match.Groups["cl"].Value);
						return new BuildInfo(root, exe, VersionFor(value, changelist), changelist, value);
					}
				}
				num = Math.Min(256, num3);
				Buffer.BlockCopy(array, num3 - num, array, 0, num);
			}
			return new BuildInfo(root, exe, "unknown", 0);
		}, ct);
	}
}
