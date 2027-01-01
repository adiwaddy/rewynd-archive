namespace ReTilted.Launcher.Services;

public sealed class PoolItem
{
	public string t { get; set; } = "";

	public string n { get; set; } = "";

	public string r { get; set; } = "rare";

	public string k { get; set; } = "Outfit";

	public string i { get; set; } = "";

	public string Rarity
	{
		get
		{
			if (r.Length != 0)
			{
				return char.ToUpperInvariant(r[0]) + r.Substring(1);
			}
			return "Rare";
		}
	}
}
