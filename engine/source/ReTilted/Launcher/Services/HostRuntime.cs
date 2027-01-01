using System;
using System.Threading.Tasks;
using ReTilted.Hosting;

namespace ReTilted.Launcher.Services;

public static class HostRuntime
{
	private static LauncherHost? _host;

	private static bool _started;

	public static LauncherHost Host => _host ?? (_host = new LauncherHost(LauncherPaths.Default));

	public static void Start(Settings settings)
	{
		if (!_started)
		{
			_started = true;
			FirstRun.Configure(Host, settings);
			Host.Start();
		}
	}

	public static async Task StopAsync()
	{
		LauncherHost host = _host;
		if (host == null)
		{
			return;
		}
		foreach (ClientSession client in host.Clients)
		{
			try
			{
				client.Game.Terminate();
			}
			catch (Exception ex)
			{
				Log.Write("stopping client: " + ex.Message);
			}
		}
		await host.DisposeAsync().ConfigureAwait(continueOnCapturedContext: false);
	}
}
