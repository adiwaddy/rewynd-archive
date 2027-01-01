using System;
using System.Threading;
using System.Threading.Tasks;
using ReTilted.Hosting.Backend;

namespace ReTilted.Launcher.Services;

public static class BackendService
{
	public enum State
	{
		Stopped,
		Starting,
		Ready,
		Failed
	}

	private static bool _hooked;

	public static bool UnlockAll { get; private set; }

	private static BackendHost Backend => HostRuntime.Host.Backend;

	public static State Current
	{
		get
		{
			switch (Backend.State)
			{
			case BackendState.Ready:
				return State.Ready;
			case BackendState.Starting:
			case BackendState.Restarting:
				return State.Starting;
			case BackendState.Unreachable:
			case BackendState.Failed:
				return State.Failed;
			default:
				return State.Stopped;
			}
		}
	}

	public static string Detail => Current switch
	{
		State.Ready => "Backend online", 
		State.Starting => "Starting the backend", 
		State.Failed => Backend.Error ?? "The backend didn't start", 
		_ => "", 
	};

	public static Problem? Problem
	{
		get
		{
			if (Current != State.Failed)
			{
				return null;
			}
			return ReTilted.Launcher.Services.Problem.BackendWontStart(Backend.Error);
		}
	}

	public static string BaseUrl => Backend.Endpoint?.Url ?? $"http://127.0.0.1:{HostRuntime.Host.Settings.Backend.Port}";

	public static int Port => Backend.Port ?? HostRuntime.Host.Settings.Backend.Port;

	public static bool KeepLevel { get; set; }

	public static event Action? Changed;

	public static void Configure(bool unlockAll, bool keepLevel)
	{
		bool unlockAll2 = unlockAll;
		bool keepLevel2 = keepLevel;
		UnlockAll = unlockAll2;
		KeepLevel = keepLevel2;
	}

	public static Task StartAsync(int port, Settings? settings = null)
	{
		if (!_hooked)
		{
			_hooked = true;
			HostRuntime.Host.Changed += () =>
			{
				Changed?.Invoke();
			};
		}
		HostRuntime.Start(settings ?? Settings.Load());
		Task.Run(async () =>
		{
			if (!(await WaitUntilReadyAsync(TimeSpan.FromMinutes(2L))) || HostRuntime.Host.UsingRemote)
			{
				return;
			}
			try
			{
				await GameMods.EnforceRulesAsync(Port, CancellationToken.None);
			}
			catch (Exception ex)
			{
				Log.Write("rules: " + ex.Message);
			}
		});
		return Task.CompletedTask;
	}

	public static async Task<bool> WaitUntilReadyAsync(TimeSpan timeout)
	{
		DateTime until = DateTime.UtcNow + timeout;
		while (DateTime.UtcNow < until)
		{
			if (Current == State.Ready)
			{
				return true;
			}
			await Task.Delay(250);
		}
		return Current == State.Ready;
	}

	public static void UseSeason(SeasonProfile? season)
	{
	}

	public static async void SetUnlockAll(bool on, string name)
	{
		UnlockAll = on;
		await ApplyUnlockAllAsync(name);
	}

	public static async Task ApplyUnlockAllAsync(string name)
	{
		bool flag = name.Length == 0;
		if (!flag)
		{
			flag = !(await WaitUntilReadyAsync(TimeSpan.FromSeconds(30L)));
		}
		if (flag)
		{
			return;
		}
		try
		{
			await PlayerApi.SetFullLockerAsync(name, UnlockAll, KeepLevel);
		}
		catch (Exception ex)
		{
			Log.Write("full locker: " + ex.Message);
		}
	}

	public static Task StopAsync()
	{
		return HostRuntime.StopAsync();
	}

	public static Task PauseAsync()
	{
		return Backend.StopAsync();
	}

	public static void Resume()
	{
		State current = Current;
		if ((uint)(current - 1) > 1u)
		{
			Backend.RestartAsync();
		}
	}
}
