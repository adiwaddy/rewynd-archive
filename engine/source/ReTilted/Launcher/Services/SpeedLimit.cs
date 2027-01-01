using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace ReTilted.Launcher.Services;

public static class SpeedLimit
{
	private static readonly object Gate = new object();

	private static double _allowed;

	private static long _last = Stopwatch.GetTimestamp();

	public static int Megabytes { get; set; }

	public static async Task TakeAsync(int bytes, CancellationToken cancellation)
	{
		TimeSpan delay;
		lock (Gate)
		{
			long timestamp = Stopwatch.GetTimestamp();
			double totalSeconds = Stopwatch.GetElapsedTime(_last, timestamp).TotalSeconds;
			_last = timestamp;
			if (Megabytes <= 0)
			{
				_allowed = 0.0;
				return;
			}
			double num = (double)Megabytes * 1048576.0;
			_allowed = Math.Min(_allowed + totalSeconds * num, num / 4.0) - (double)bytes;
			if (_allowed >= 0.0)
			{
				return;
			}
			delay = TimeSpan.FromSeconds(Math.Min((0.0 - _allowed) / num, 10.0));
		}
		await Task.Delay(delay, cancellation);
	}
}
