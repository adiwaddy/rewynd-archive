using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Resources;

namespace ReTilted.Launcher.Services;

public static class Paths
{
	public static readonly string Data;

	public static readonly string Logs;

	public static readonly string SettingsFile;

	public static readonly string BackendData;

	public static readonly string ServerReady;

	public static readonly string UserIcons;

	public static readonly string Install;

	private static string? _extractedIcons;

	public static string Backend => Path.Combine(Install, "backend");

	public static string InstallIcons
	{
		get
		{
			if (!Directory.Exists(Path.Combine(Install, "icons")) || !Directory.EnumerateFiles(Path.Combine(Install, "icons"), "*.png").Any())
			{
				return ExtractedIcons();
			}
			return Path.Combine(Install, "icons");
		}
	}

	public static string Dlls => FirstExisting(Path.Combine(Install, "dlls"), Path.Combine(Install, "game", "build", "Release"));

	private static string ExtractedIcons()
	{
		if (_extractedIcons != null)
		{
			return _extractedIcons;
		}
		string text = Path.Combine(Data, "headshots");
		try
		{
			Directory.CreateDirectory(text);
			foreach (string item in (from i in Enumerable.Range(1, 999)
				select $"p{i:00}.png").Prepend("names.txt"))
			{
				string path = Path.Combine(text, item);
				if (item != "names.txt" && File.Exists(path))
				{
					continue;
				}
				StreamResourceInfo streamResourceInfo;
				try
				{
					streamResourceInfo = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/icons/" + item));
				}
				catch (IOException)
				{
					streamResourceInfo = null;
				}
				if (streamResourceInfo == null)
				{
					if (item == "names.txt")
					{
						continue;
					}
					break;
				}
				using Stream stream = streamResourceInfo.Stream;
				using FileStream destination = File.Create(path);
				stream.CopyTo(destination);
			}
		}
		catch (Exception ex2) when ((ex2 is IOException || ex2 is UnauthorizedAccessException) ? true : false)
		{
		}
		return _extractedIcons = text;
	}

	private static string FirstExisting(params string[] dirs)
	{
		return dirs.FirstOrDefault(Directory.Exists) ?? dirs[0];
	}

	static Paths()
	{
		Data = (AppContext.GetData("RewyndHQ.TestData") as string) ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RewyndFN");
		Logs = Path.Combine(Data, "Logs");
		SettingsFile = Path.Combine(Data, "settings.json");
		BackendData = Path.Combine(Data, "BackendData");
		ServerReady = Path.Combine(Data, "server-ready");
		UserIcons = Path.Combine(Data, "icons");
		Install = AppContext.BaseDirectory;
		Directory.CreateDirectory(Data);
		Directory.CreateDirectory(Logs);
		Directory.CreateDirectory(UserIcons);
	}
}
