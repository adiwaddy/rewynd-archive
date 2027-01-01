using System;

namespace ReTilted.Launcher.Services;

public static class Sizes
{
	public static string Text(double bytes)
	{
		if (!(bytes >= 1073741824.0))
		{
			if (!(bytes >= 1048576.0))
			{
				if (bytes >= 1024.0)
				{
					return $"{bytes / 1024.0:0} KiB";
				}
				return $"{bytes:0} B";
			}
			return $"{bytes / 1048576.0:0.0} MiB";
		}
		return $"{bytes / 1073741824.0:0.00} GiB";
	}

	public static string TimeLeft(TimeSpan left)
	{
		double totalSeconds = left.TotalSeconds;
		if (!(totalSeconds < 60.0))
		{
			if (totalSeconds < 3600.0)
			{
				return $"{Math.Ceiling(left.TotalMinutes):0} min left";
			}
			return $"{(int)left.TotalHours} h {left.Minutes:00} min left";
		}
		return "Less than a minute left";
	}
}
