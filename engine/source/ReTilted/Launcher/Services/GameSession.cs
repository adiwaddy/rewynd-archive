using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using ReTilted.Hosting;
using ReTilted.Hosting.Backend;
using ReTilted.Hosting.Builds;
using ReTilted.Hosting.Settings;

namespace ReTilted.Launcher.Services;

public sealed class GameSession
{
	private readonly string _login;

	public string Role => "client";

	public Process Process { get; }

	public event Action<GameSession>? Exited;

	private GameSession(string login, Process process)
	{
		_login = login;
		Process = process;
	}

	public static void SelectBuild(BuildInfo build)
	{
		LauncherHost host = HostRuntime.Host;
		LauncherSettings launcherSettings = SettingsStore.Clone(host.Settings);
		if (Select(launcherSettings, build))
		{
			host.SaveSettings(launcherSettings);
			Log.Write($"build: the engine's selected build is now {launcherSettings.SelectedBuild} ({build.Root})");
		}
	}

	private static bool Select(LauncherSettings updated, BuildInfo build)
	{
		bool flag = updated.Builds.RemoveAll((BuildSettings b) => !string.Equals(b.Path, build.Root, StringComparison.OrdinalIgnoreCase) && !File.Exists(b.ExecutablePath)) > 0;
		flag |= updated.Builds.RemoveAll((BuildSettings b) => string.Equals(b.Path, build.Root, StringComparison.OrdinalIgnoreCase) && b.Changelist != build.Changelist) > 0;
		BuildSettings entry = updated.Builds.FirstOrDefault((BuildSettings b) => string.Equals(b.Path, build.Root, StringComparison.OrdinalIgnoreCase));
		if (entry == null)
		{
			DetectedBuild detectedBuild = ReTilted.Hosting.Builds.BuildDetector.Detect(build.Root) ?? throw new InvalidOperationException("RewyndFN's files can't be read in that folder.");
			entry = KnownBuilds.Create(detectedBuild.Folder, detectedBuild.Version, allowUnsupported: false);
			updated.Builds.Add(entry);
			flag = true;
		}
		string name = entry.Name;
		int num = 2;
		while (updated.Builds.Any((BuildSettings other) => other != entry && string.Equals(other.Name, entry.Name, StringComparison.OrdinalIgnoreCase)))
		{
			entry.Name = $"{name} ({num})";
			flag = true;
			num++;
		}
		if (!string.Equals(updated.SelectedBuild, entry.Name, StringComparison.Ordinal))
		{
			updated.SelectedBuild = entry.Name;
			flag = true;
		}
		return flag;
	}

	public static async Task<GameSession> StartClientAsync(BuildInfo build, Settings settings)
	{
		LauncherHost host = HostRuntime.Host;
		LauncherSettings launcherSettings = SettingsStore.Clone(host.Settings);
		Select(launcherSettings, build);
		launcherSettings.PlayerName = settings.PlayerName;
		launcherSettings.Password = "";
		launcherSettings.ShowEacSplash = false;
		host.SaveSettings(launcherSettings);
		ApplyWindowMode(settings.Windowed);
		string text = GameMods.BrokenWindowSize();
		if (text != null)
		{
			Log.Write("window size: the game had saved " + text + ", the screen's own is written back");
		}
		if (settings.AspectRatio != "native" || settings.StretchedApplied || text != null)
		{
			try
			{
				var (screenWidth, screenHeight) = GameMods.ScreenPixels();
				if (GameMods.WriteAspectRatio(settings.AspectRatio, screenWidth, screenHeight, settings.Windowed))
				{
					settings.StretchedApplied = settings.AspectRatio != "native";
					settings.Save();
				}
			}
			catch (Exception ex)
			{
				Log.Write("aspect ratio: " + ex.Message);
			}
		}
		if (settings.FrameRateLimit >= 0)
		{
			try
			{
				GameMods.WriteFrameRateLimit(settings.FrameRateLimit);
			}
			catch (Exception ex2)
			{
				Log.Write("FPS cap: " + ex2.Message);
			}
		}
		try
		{
			GameMods.MarkDpiAware(build.Exe);
		}
		catch (Exception ex3)
		{
			Log.Write("display scaling: " + ex3.Message);
		}
		try
		{
			GameMods.WriteMouseFix();
		}
		catch (Exception ex4)
		{
			Log.Write("mouse fix: " + ex4.Message);
		}
		ModPaks.RetireBubble(build.Root);
		await host.PlayAsync(settings.PlayerName);
		ClientSession clientSession = host.ClientFor(settings.PlayerName) ?? throw new InvalidOperationException("RewyndFN didn't start.");
		GameSession session = new GameSession(settings.PlayerName, System.Diagnostics.Process.GetProcessById(clientSession.Game.Id));
		clientSession.Game.Exited.ContinueWith((Task<uint> _) =>
		{
			session.Exited?.Invoke(session);
		}, TaskScheduler.Default);
		return session;
	}

	public void Stop()
	{
		HostRuntime.Host.StopClient(_login);
	}

	public static void StopAll()
	{
		foreach (ClientSession client in HostRuntime.Host.Clients)
		{
			client.Game.Terminate();
		}
	}

	public static int KillStrays(BuildInfo build)
	{
		return 0;
	}

	private static void ApplyWindowMode(bool windowed)
	{
		try
		{
			InlineArray6<string> buffer = default;
			buffer[0] = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			buffer[1] = "FortniteGame";
			buffer[2] = "Saved";
			buffer[3] = "Config";
			buffer[4] = "WindowsClient";
			buffer[5] = "GameUserSettings.ini";
			string path = Path.Combine(buffer);
			if (!File.Exists(path))
			{
				return;
			}
			string[] array = File.ReadAllLines(path);
			string text = (windowed ? "2" : "1");
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].StartsWith("PreferredFullscreenMode=") || array[i].StartsWith("LastConfirmedFullscreenMode="))
				{
					array[i] = array[i].Split('=')[0] + "=" + text;
				}
			}
			File.WriteAllLines(path, array);
		}
		catch (Exception ex)
		{
			Log.Write("window mode: " + ex.Message);
		}
	}
}
