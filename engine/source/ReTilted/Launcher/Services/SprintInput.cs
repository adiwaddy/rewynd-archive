using System;

namespace ReTilted.Launcher.Services;

internal sealed class SprintInput
{
	private int? _sent;

	internal void Update(int key, bool wanted, Func<int, bool> held, Action<int, bool> send)
	{
		int? sent = _sent;
		if (sent.HasValue)
		{
			int valueOrDefault = sent.GetValueOrDefault();
			if (held(valueOrDefault))
			{
				_sent = null;
			}
			else if (!wanted || valueOrDefault != key)
			{
				_sent = null;
				send(valueOrDefault, arg2: false);
			}
		}
		if (wanted && key > 0 && !_sent.HasValue && !held(key))
		{
			send(key, arg2: true);
			_sent = key;
		}
	}
}
