using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using ReTilted.Hosting.Logging;

namespace ReTilted.Launcher.Services;

public static class Log
{
	private static readonly object Gate = new object();

	private static string _file = Path.Combine(Paths.Logs, "launcher.log");

	private static readonly string? Mirror = MirrorFolder();

	public static void Init()
	{
		try
		{
			if (File.Exists(_file))
			{
				File.Copy(_file, Path.Combine(Paths.Logs, "launcher.previous.log"), overwrite: true);
			}
			if (Mirror != null)
			{
				try
				{
					File.WriteAllText(Path.Combine(Mirror, "launcher.log"), "");
				}
				catch
				{
				}
			}
			File.WriteAllText(_file, $"RewyndFN launcher {typeof(Log).Assembly.GetName().Version} started {DateTime.Now:yyyy-MM-dd HH:mm:ss}{Environment.NewLine}");
		}
		catch
		{
		}
	}

	private static string? MirrorFolder()
	{
		try
		{
			string text = FirstRun.FindRepository();
			if (text == null)
			{
				return null;
			}
			string text2 = Path.Combine(text, "dev", "tmp", "logs");
			Directory.CreateDirectory(text2);
			return text2;
		}
		catch
		{
			return null;
		}
	}

	public static void Write(string line)
	{
		lock (Gate)
		{
			string value = LogChannel.Redact(line);
			string contents = $"[{DateTime.Now:HH:mm:ss.fff}] {value}{Environment.NewLine}";
			try
			{
				File.AppendAllText(_file, contents);
			}
			catch
			{
			}
			if (Mirror != null)
			{
				try
				{
					File.AppendAllText(Path.Combine(Mirror, "launcher.log"), contents);
					return;
				}
				catch
				{
					return;
				}
			}
		}
	}

	public static void MirrorEngineLogs(string? buildRoot = null)
	{
		if (Mirror == null)
		{
			return;
		}
		try
		{
			foreach (string item in Directory.EnumerateFiles(HostRuntime.Host.Paths.Logs, "*.log"))
			{
				using FileStream fileStream = new FileStream(item, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
				using FileStream destination = File.Create(Path.Combine(Mirror, "engine-" + Path.GetFileName(item)));
				fileStream.CopyTo(destination);
			}
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(buildRoot))
		{
			return;
		}
		try
		{
			string text = Path.Combine(buildRoot, "FortniteGame", "Binaries", "Win64");
			if (!Directory.Exists(text))
			{
				File.AppendAllText(Path.Combine(Mirror, "game-mirror.txt"), "no folder " + text + "\n");
				return;
			}
			File.WriteAllText(Path.Combine(Mirror, "game-mirror.txt"), text + "\n" + string.Join("\n", Directory.EnumerateFiles(text).Select(Path.GetFileName)));
			foreach (IGrouping<string, string> item2 in from f in Directory.EnumerateFiles(text, "*_log_*.txt")
				group f by Path.GetFileName(f).Split("_log_")[0])
			{
				foreach (string item3 in item2.OrderByDescending(File.GetLastWriteTimeUtc).Take(3))
				{
					using FileStream fileStream2 = new FileStream(item3, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
					using FileStream destination2 = File.Create(Path.Combine(Mirror, "game-" + Path.GetFileName(item3)));
					fileStream2.CopyTo(destination2);
				}
			}
			InlineArray5<string> buffer = default;
			buffer[0] = buildRoot;
			buffer[1] = "FortniteGame";
			buffer[2] = "Saved";
			buffer[3] = "Logs";
			buffer[4] = "FortniteGame.log";
			string path = Path.Combine(buffer);
			if (!File.Exists(path))
			{
				return;
			}
			using FileStream fileStream3 = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			using FileStream destination3 = File.Create(Path.Combine(Mirror, "game-FortniteGame.log"));
			fileStream3.CopyTo(destination3);
		}
		catch
		{
		}
	}
}
