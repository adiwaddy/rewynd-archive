using System;
using System.Threading;

namespace ReTilted.Launcher.Services;

public static class SingleInstance
{
	private static Mutex? _mutex;

	public static bool TryClaim(bool restarted = false)
	{
		_mutex = new Mutex(initiallyOwned: true, "Local\\RewyndHQLauncher", out var createdNew);
		if (createdNew || !restarted)
		{
			return createdNew;
		}
		try
		{
			return _mutex.WaitOne(TimeSpan.FromSeconds(30L));
		}
		catch (AbandonedMutexException)
		{
			return true;
		}
	}

	public static void Release()
	{
		try
		{
			_mutex?.ReleaseMutex();
		}
		catch
		{
		}
		try
		{
			_mutex?.Dispose();
		}
		catch
		{
		}
		_mutex = null;
	}
}
