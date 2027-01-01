namespace ReTilted.Launcher.Services;

public sealed record BuildInfo(string Root, string Exe, string Version, int Changelist, string Branch = "")
{
	public SeasonProfile? Profile => BuildDetector.Match(Changelist);

	public SeasonProfile? PlayProfile => BuildDetector.PlayProfileFor(Changelist, Version);

	public bool CanLaunch => PlayProfile != null;

	public KnownBuild? Known => BuildDetector.Lookup(Changelist);

	public bool IsSupported => BuildDetector.HasMatchServer(Changelist);

	public bool IsRecognized => Known != null;

	public SeasonInfo? Season => Known?.SeasonInfo ?? BuildDetector.GuessSeason(Version);

	public string Label => $"{Version} · CL-{Changelist}";
}
