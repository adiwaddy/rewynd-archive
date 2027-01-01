using System;

namespace ReTilted.Launcher.Services;

public sealed class SiteBlockedException : Exception
{
	public SiteBlockedException(string message, Exception? inner = null)
		: base(message, inner)
	{
	}
}
