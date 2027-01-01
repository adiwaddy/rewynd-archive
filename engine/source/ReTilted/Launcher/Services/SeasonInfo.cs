using System;

namespace ReTilted.Launcher.Services;

public sealed record SeasonInfo(int Number, string Short, string Display, string KeyArt)
{
	public string TemplateId => $"AthenaSeason:athenaseason{Math.Max(1, Number)}";
}
