using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ReTilted.Hosting.Backend;
using ReTilted.Launcher.Services;
using ReTilted.Launcher.Views;

namespace ReTilted.Launcher;

public partial class App : Application
{
	private static bool _tooltipsDisabled;

	private static HostPlayRequest? _hostPlay;

	public static LauncherAccess.Grant? TesterGrant { get; set; }

	protected override async void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);
		HostPlayRequest? hostPlay = _hostPlay = HostPlayRequest.FromArgs(e.Args);
		if (Updates.TryApply(e.Args))
		{
			Shutdown();
			return;
		}
		if (MachineIdentity.UnderWine)
		{
			RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
		}
		if (!SingleInstance.TryClaim(e.Args.Contains("--restarted")))
		{
			if (hostPlay != null)
			{
				HostPlay.ReportFailure(hostPlay, "Another Rewynd Engine instance is already open. Close it before starting the combined handoff.");
			}
			Shutdown();
			return;
		}
		Log.Init();
		DispatcherUnhandledException += OnUnhandled;
		try
		{
			Assembly.Load("Accessibility, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
		}
		catch (FileNotFoundException ex) when (MissingBridge(ex))
		{
			DisableBrokenTooltips();
		}
		OldCopies.ImportBeforeStart();
		Settings settings = Settings.Load();
		if (hostPlay?.Error != null)
		{
			HostPlay.ReportFailure(hostPlay, hostPlay.Error);
			Shutdown(2);
			return;
		}
		settings.ResumeLocalPlayer = false;
		if (AccountService.SignedIn)
		{
			Account current = AccountService.Current;
			if (current != null)
			{
				settings.SelectPlayer(current);
			}
		}
		if (!e.Args.Contains("--restarted") && settings.FriendAddress.Length > 0)
		{
			Log.Write("friends: back to your own RewyndFN (a friend's lasts until RewyndFN closes; press Join to play there again)");
			settings.FriendAddress = "";
			settings.FriendName = "";
			settings.Save();
		}
		Looks.Load(settings.Theme);
		ThemeService.Apply(settings.Theme);
		DiscordPresence.SetEnabled(settings.DiscordStatus);
		BackendService.Configure(settings.UnlockAll, settings.FullLockerKeepLevel);
		BackendService.StartAsync(settings.BackendPort, settings);
		SplashWindow splash = null;
		try
		{
			if (hostPlay == null)
			{
				splash = new SplashWindow();
				splash.Show();
			}
		}
		catch (Exception ex2)
		{
			Log.Write("splash failed: " + ex2.Message);
		}
		bool validated = false;
		if (AccountService.ServerConfigured && AccountService.SignedIn)
		{
			if (splash != null)
			{
				splash.Status = "Checking your account";
			}
			try
			{
				validated = await Task.Run((Func<bool>)AccountService.ValidateBlocking);
			}
			catch (Exception ex3)
			{
				Log.Write("session validate failed: " + ex3.Message);
			}
		}
		bool num = !validated && AccountService.CanPlayLocally && AccountService.LocalName(settings).Length > 0 && AccountService.OpenLocalPlayer(settings) == null;
		if (num)
		{
			Log.Write("account: the accounts server can't be reached, playing offline as the player saved on this PC");
		}
		if (splash != null)
		{
			splash.Status = "Opening the launcher";
		}
		if (!num && (!validated || !AccountService.AccountVerified || AccountService.NeedsStarterPack))
		{
			if (hostPlay != null)
			{
				HostPlay.ReportFailure(hostPlay, "The combined UI needs a saved local player or a verified account before starting this build.");
				splash?.Close();
				Shutdown(2);
				return;
			}
			try
			{
				SignInWindow signInWindow = (SignInWindow)(MainWindow = new SignInWindow(settings));
				CloseSplash(signInWindow);
				signInWindow.Show();
				return;
			}
			catch (Exception value)
			{
				Log.Write($"sign-in UI failed: {value}");
				MessageBox.Show("RewyndFN could not open sign-in. Restart the launcher.", "RewyndFN");
				Shutdown();
				return;
			}
		}
		if (splash != null && LauncherAccess.IsTesterLauncher)
		{
			splash.Status = "Checking your Tester access";
		}
		if (!(await PassesAccessGateAsync(hostPlay)))
		{
			try
			{
				splash?.Close();
				if (hostPlay != null)
				{
					Shutdown(2);
				}
				return;
			}
			catch
			{
				return;
			}
		}
		if (hostPlay != null)
		{
			await HostPlay.RunAsync(settings, hostPlay);
			return;
		}
		MainWindow mainWindow = (MainWindow)(MainWindow = new MainWindow(settings, e.Args.FirstOrDefault((string arg) => arg.StartsWith("--page=", StringComparison.Ordinal))?.Substring(7)));
		CloseSplash(mainWindow);
		mainWindow.Show();
		void CloseSplash(Window shown)
		{
			if (splash != null)
			{
				shown.ContentRendered += (object? _, EventArgs _) =>
				{
					try
					{
						splash.Close();
					}
					catch
					{
					}
					splash = null;
				};
			}
		}
	}

	public static async Task<bool> PassesAccessGateAsync(HostPlayRequest? hostPlay = null)
	{
		if (!LauncherAccess.IsTesterLauncher)
		{
			return true;
		}
		var (grant, denial) = await LauncherAccess.RequestAsync();
		if (grant != null)
		{
			TesterGrant = grant;
			return true;
		}
		if (hostPlay != null)
		{
			HostPlay.ReportFailure(hostPlay, denial?.Message ?? "This RewyndFN build's access could not be verified.");
			return false;
		}
		AccessDeniedWindow accessDeniedWindow = new AccessDeniedWindow(denial);
		Application.Current.MainWindow = accessDeniedWindow;
		accessDeniedWindow.Show();
		return false;
	}

	private static bool MissingBridge(FileNotFoundException ex)
	{
		return ex.FileName?.StartsWith("Accessibility,", StringComparison.OrdinalIgnoreCase) ?? false;
	}

	private static void DisableBrokenTooltips()
	{
		if (!_tooltipsDisabled)
		{
			_tooltipsDisabled = true;
			Log.Write("WPF Accessibility assembly unavailable. Skipping tooltips for this session.");
			EventManager.RegisterClassHandler(typeof(FrameworkElement), ToolTipService.ToolTipOpeningEvent, (ToolTipEventHandler)((object _, ToolTipEventArgs args) =>
			{
				args.Handled = true;
			}));
		}
	}

	private static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
	{
		if (e.Exception is FileNotFoundException ex && MissingBridge(ex))
		{
			string? stackTrace = ex.StackTrace;
			if (stackTrace != null && stackTrace.Contains("ForceMsaaToUiaBridge") && ex.StackTrace.Contains("ShowToolTip"))
			{
				DisableBrokenTooltips();
				e.Handled = true;
				return;
			}
		}
		Log.Write($"Unhandled: {e.Exception}");
		Log.MirrorEngineLogs();
		if (_hostPlay != null)
		{
			HostPlay.ReportFailure(_hostPlay, e.Exception.Message);
			e.Handled = true;
			Current.Shutdown(2);
			return;
		}
		string text = string.Join("\n", from l in (e.Exception.StackTrace ?? "").Split('\n').Take(4)
			select l.Trim());
		MessageBox.Show(e.Exception.Message + "\n\n" + text, "RewyndFN", MessageBoxButton.OK, MessageBoxImage.Hand);
		e.Handled = true;
	}

	protected override void OnExit(ExitEventArgs e)
	{
		try
		{
			InlineArray3<Task> buffer = default;
			buffer[0] = DiscordPresence.StopAsync();
			buffer[1] = Task.Run((Func<Task?>)BackendService.StopAsync);
			buffer[2] = Task.Run(() =>
			{
				FriendsPlay.ClosePortsOnExit(BackendService.Port);
			});
			if (!Task.WhenAll(buffer).Wait(TimeSpan.FromSeconds(8L)))
			{
				Log.Write("exit: timed out waiting for owned processes");
			}
		}
		catch (Exception ex)
		{
			Log.Write("exit: " + ex.GetBaseException().Message);
		}
		try
		{
			SingleInstance.Release();
		}
		catch
		{
		}
		base.OnExit(e);
		Environment.Exit(e.ApplicationExitCode);
	}
}
