using System;

namespace ReTilted.Launcher.Services;

public sealed class ShopException : Exception
{
	public ShopException(string message)
		: base(message)
	{
	}
}
