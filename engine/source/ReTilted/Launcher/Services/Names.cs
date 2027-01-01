namespace ReTilted.Launcher.Services;

public static class Names
{
	public static bool IsValid(string? name)
	{
		return NameFilter.IsValid(name);
	}
}
