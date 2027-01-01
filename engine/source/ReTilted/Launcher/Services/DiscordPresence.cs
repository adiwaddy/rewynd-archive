using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using ReTilted.Hosting.Discord;

namespace ReTilted.Launcher.Services;

public static class DiscordPresence
{
	public const string ApplicationId = "1574212856029646909";

	private static readonly object Sync = new object();

	private static IDiscordConnection? _pipe;

	private static Timer? _retry;

	private static Task? _pump;

	private static long _revision;

	private static long _since = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

	private static (string details, string state, string small, int size, int max) _last = (details: "In the launcher", state: "", small: "", size: 0, max: 0);

	private static bool _stopped;

	public static void SetEnabled(bool enabled)
	{
		lock (Sync)
		{
			if (!_stopped && enabled != (_retry != null))
			{
				if (enabled)
				{
					_retry = new Timer(Tick, null, TimeSpan.FromSeconds(15L), TimeSpan.FromSeconds(15L));
				}
				else
				{
					_retry?.Dispose();
					_retry = null;
				}
				QueueLocked();
			}
		}
	}

	public static Task StopAsync()
	{
		lock (Sync)
		{
			_stopped = true;
			_retry?.Dispose();
			_retry = null;
			QueueLocked();
			return _pump;
		}
	}

	private static void Tick(object? _)
	{
		lock (Sync)
		{
			if (_retry != null && _pump == null)
			{
				IDiscordConnection pipe = _pipe;
				if (pipe == null || !pipe.Connected)
				{
					QueueLocked();
				}
			}
		}
	}

	public static void Update(string details, string state, string small = "", int partySize = 0, int partyMax = 0)
	{
		lock (Sync)
		{
			if (_stopped)
			{
				return;
			}
			(string, string, string, int, int) last = _last;
			if (!(last.Item1 == details) || !(last.Item2 == state) || !(last.Item3 == small) || last.Item4 != partySize || last.Item5 != partyMax)
			{
				if (_last.details != details)
				{
					_since = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
				}
				_last = (details: details, state: state, small: small, size: partySize, max: partyMax);
				if (_retry != null)
				{
					QueueLocked();
				}
			}
		}
	}

	private static void QueueLocked()
	{
		_revision++;
		if (_pump == null)
		{
			_pump = Task.Run((Func<Task?>)PumpAsync);
		}
	}

	private static async Task PumpAsync()
	{
		while (true)
		{
			long revision;
			bool enabled;
			lock (Sync)
			{
				revision = _revision;
				enabled = _retry != null;
			}
			try
			{
				using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6L));
				IDiscordConnection pipe = _pipe;
				if (pipe != null && !pipe.Connected)
				{
					await DropAsync();
				}
				if (enabled && _pipe == null)
				{
					_pipe = await DiscordPipe.OpenAsync("1574212856029646909", Log.Write, timeout.Token);
				}
				if (_pipe != null)
				{
					string json;
					lock (Sync)
					{
						revision = _revision;
						enabled = _retry != null;
						json = Payload(enabled);
					}
					await _pipe.SendAsync(DiscordOpcode.Frame, json, timeout.Token);
					if (!enabled)
					{
						await DropAsync();
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("discord: " + ex.Message);
				await DropAsync();
			}
			lock (Sync)
			{
				if (revision != _revision)
				{
					continue;
				}
				_pump = null;
				break;
			}
		}
	}

	private static string Payload(bool enabled)
	{
		object activity = (enabled ? new
		{
			details = _last.details,
			state = (string.IsNullOrWhiteSpace(_last.state) ? null : _last.state),
			timestamps = new
			{
				start = _since
			},
			party = ((_last.size > 0 && _last.max >= _last.size) ? new
			{
				id = $"rewyndhq-{Environment.ProcessId}",
				size = new int[2] { _last.size, _last.max }
			} : null),
			assets = new
			{
				large_image = "rewyndhq",
				large_text = "RewyndFN - Chapters 1 & 2",
				small_image = "seasonx",
				small_text = (string.IsNullOrWhiteSpace(_last.small) ? "Chapter 1 Season 1 to Chapter 2 Season 2" : _last.small)
			},
			buttons = new[]
			{
				new
				{
					label = "Join RewyndFN",
					url = "https://adiwaddy.github.io/rewyndfn/"
				}
			},
			instance = false
		} : null);
		return JsonSerializer.Serialize(new
		{
			cmd = "SET_ACTIVITY",
			args = new
			{
				pid = Environment.ProcessId,
				activity = activity
			},
			nonce = Guid.NewGuid().ToString()
		}, enabled ? new JsonSerializerOptions
		{
			DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
		} : null);
	}

	private static async Task DropAsync()
	{
		IDiscordConnection pipe = _pipe;
		_pipe = null;
		if (pipe != null)
		{
			try
			{
				await pipe.DisposeAsync();
			}
			catch (Exception ex)
			{
				Log.Write("discord close: " + ex.Message);
			}
		}
	}
}
