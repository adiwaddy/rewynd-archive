namespace ReTilted.Launcher.Services;

public sealed class LibraryBuild
{
	public string Root { get; set; } = "";

	public string Version { get; set; } = "";

	public int Changelist { get; set; }

	public string Branch { get; set; } = "";

	public long ExeStamp { get; set; }
}
