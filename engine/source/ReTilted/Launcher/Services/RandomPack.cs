using System.Linq;

namespace ReTilted.Launcher.Services;

public sealed record RandomPack(string Id, string Name, string Blurb, PoolItem[] Items)
{
	public string Key => string.Join(",", Items.Select((PoolItem x) => x.t));
}
