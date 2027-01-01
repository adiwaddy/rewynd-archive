using System;

namespace ReTilted.Launcher.Services;

public sealed record DownloadProgress(DownloadStage Stage, long Done, long Total, double Speed, string Detail)
{
	public double Percent
	{
		get
		{
			if (Total <= 0)
			{
				return 0.0;
			}
			return Math.Clamp((double)Done * 100.0 / (double)Total, 0.0, 100.0);
		}
	}

	public string TimeLeft
	{
		get
		{
			if (Stage != DownloadStage.Starting && !(Speed <= 1.0) && Total > Done)
			{
				return Sizes.TimeLeft(TimeSpan.FromSeconds((double)(Total - Done) / Speed));
			}
			return "";
		}
	}
}
