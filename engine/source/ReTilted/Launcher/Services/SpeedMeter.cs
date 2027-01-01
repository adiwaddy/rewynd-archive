using System;
using System.Collections.Generic;

namespace ReTilted.Launcher.Services;

public sealed class SpeedMeter
{
	private readonly Queue<(TimeSpan At, long Bytes)> _samples = new Queue<(TimeSpan, long)>();

	private long _pending;

	private long _bytes;

	private TimeSpan _last;

	public double BytesPerSecond { get; private set; }

	public bool Add(long bytes, TimeSpan at)
	{
		_pending += bytes;
		if (at - _last < TimeSpan.FromMilliseconds(250L))
		{
			return false;
		}
		_samples.Enqueue((at, _pending));
		_bytes += _pending;
		_pending = 0L;
		_last = at;
		while (_samples.Count > 2 && at - _samples.Peek().At > TimeSpan.FromSeconds(5L))
		{
			_bytes -= _samples.Dequeue().Bytes;
		}
		double totalSeconds = (at - _samples.Peek().At).TotalSeconds;
		BytesPerSecond = ((totalSeconds > 0.2) ? ((double)(_bytes - _samples.Peek().Bytes) / totalSeconds) : 0.0);
		return true;
	}
}
