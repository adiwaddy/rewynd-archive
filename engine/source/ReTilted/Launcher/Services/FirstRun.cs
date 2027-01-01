using System;
using System.IO;
using System.Linq;
using ReTilted.Hosting;
using ReTilted.Hosting.Builds;
using ReTilted.Hosting.Logging;
using ReTilted.Hosting.Settings;

namespace ReTilted.Launcher.Services;

public static class FirstRun
{
	public static void Configure(LauncherHost host, Settings launcher)
	{
		LauncherSettings launcherSettings = SettingsStore.Clone(host.Settings);
		string text = FindRepository();
		string text2 = ((text == null) ? null : Path.Combine(text, "backend"));
		bool flag = text2 != null && File.Exists(Path.Combine(text2, "src", "main.js"));
		bool flag2 = launcher.FriendAddress.Length > 0;
		if (flag2)
		{
			LogChannel.Hide(launcher.FriendAddress);
			LogChannel.Hide(launcher.FriendAddress.Split(':')[0]);
		}
		launcherSettings.Backend.UseRemote = flag2;
		if (flag2)
		{
			launcherSettings.Backend.Remote = new RemoteBackend
			{
				Name = ((launcher.FriendName.Length > 0) ? launcher.FriendName : "Friend"),
				Address = launcher.FriendAddress
			};
		}
		launcherSettings.Backend.Source = (flag ? BackendSource.Folder : BackendSource.Managed);
		launcherSettings.Backend.Folder = (flag ? text2 : "");
		launcherSettings.Backend.Node = "node";
		string text3 = Path.Combine(AppContext.BaseDirectory, "dlls");
		string text4;
		if ("rewyndhq.install".Length > 0 || (Directory.Exists(text3) && File.Exists(Path.Combine(text3, "RewyndHQClient.dll"))))
		{
			text4 = text3;
		}
		else
		{
			text4 = ((text == null) ? null : Path.Combine(text, "game", "x64", "Release"));
		}
		launcherSettings.Dlls.Source = DllSource.Local;
		launcherSettings.Dlls.LocalFolder = text4 ?? "";
		if (flag && "rewyndhq.install".Length == 0 && text != null && File.Exists(Path.Combine(text, "game", "RewyndHQ.sln")))
		{
			launcherSettings.Backend.DataFolder = Path.Combine(text2, "data");
		}
		else if (flag && text4 == text3)
		{
			Directory.CreateDirectory(Paths.BackendData);
			BringOldBackendData(Path.Combine(text2, "data"), Paths.BackendData);
			string text5 = OldCopies.NewestOldBackendData();
			if (text5 != null)
			{
				BringOldBackendData(text5, Paths.BackendData);
			}
			launcherSettings.Backend.DataFolder = Paths.BackendData;
		}
		if (!launcherSettings.SetupComplete)
		{
			launcherSettings.DecryptPackedBuilds = true;
			launcherSettings.DiscordRichPresence = false;
			launcherSettings.SetupComplete = true;
		}
		launcherSettings.Servers.Enabled = launcher.HostServer && !flag2;
		launcherSettings.Servers.Instances = 0;
		launcherSettings.Servers.BattleRoyaleInstances = ((launcher.FastRequeue && launcher.FastRequeueOptIn) ? 2 : 1);
		launcherSettings.Servers.SwitchIdleServers = true;
		launcherSettings.Servers.Login = "RewyndHQServer{n}";
		foreach (LibraryBuild item in launcher.Library)
		{
			AddIfPlayable(launcherSettings, item.Root, item.Changelist);
		}
		launcherSettings.Builds.RemoveAll((BuildSettings build) => KnownBuilds.SupportOf(build.Changelist) != BuildSupport.Full);
		launcherSettings.SelectedBuild = launcherSettings.Builds.FirstOrDefault((BuildSettings build) => string.Equals(build.Path, launcher.BuildPath, StringComparison.OrdinalIgnoreCase))?.Name ?? launcherSettings.FindSelectedBuild()?.Name ?? launcherSettings.Builds.FirstOrDefault()?.Name ?? "";
		launcherSettings.PlayerName = launcher.PlayerName;
		launcherSettings.Password = "";
		host.SaveSettings(launcherSettings);
	}

	private static void BringOldBackendData(string oldFolder, string newFolder)
	{
		try
		{
			if (!Directory.Exists(oldFolder) || Directory.EnumerateFileSystemEntries(newFolder).Any())
			{
				return;
			}
			foreach (string item in Directory.EnumerateFiles(oldFolder, "*", SearchOption.AllDirectories))
			{
				string text = Path.Combine(newFolder, Path.GetRelativePath(oldFolder, item));
				Directory.CreateDirectory(Path.GetDirectoryName(text));
				if (!File.Exists(text))
				{
					File.Copy(item, text);
				}
			}
			Log.Write($"backend data: copied from {oldFolder} to {newFolder} (the original is kept)");
		}
		catch (Exception ex)
		{
			Log.Write("backend data: couldn't copy " + oldFolder + ": " + ex.Message);
		}
	}

	private static void AddIfPlayable(LauncherSettings settings, string folder, int changelist)
	{
		if (KnownBuilds.SupportOf(changelist) == BuildSupport.Full && !settings.Builds.Any((BuildSettings build) => string.Equals(build.Path, folder, StringComparison.OrdinalIgnoreCase)))
		{
			DetectedBuild detectedBuild = ReTilted.Hosting.Builds.BuildDetector.Detect(folder);
			if ((object)detectedBuild != null && KnownBuilds.SupportOf(detectedBuild.Version.Changelist) == BuildSupport.Full)
			{
				settings.Builds.Add(KnownBuilds.Create(detectedBuild.Folder, detectedBuild.Version, allowUnsupported: false));
			}
		}
	}

	public static string? FindRepository()
	{
		for (DirectoryInfo directoryInfo = new DirectoryInfo(AppContext.BaseDirectory); directoryInfo != null; directoryInfo = directoryInfo.Parent)
		{
			if (File.Exists(Path.Combine(directoryInfo.FullName, "backend", "src", "main.js")) || File.Exists(Path.Combine(directoryInfo.FullName, "game", "RewyndHQ.sln")))
			{
				return directoryInfo.FullName;
			}
		}
		return null;
	}
}
