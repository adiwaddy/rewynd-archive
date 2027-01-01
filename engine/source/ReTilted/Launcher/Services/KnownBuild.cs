namespace ReTilted.Launcher.Services;

public sealed record KnownBuild(int Changelist, string Version, string Branch, int Season)
{
	public SeasonInfo SeasonInfo => BuildDetector.SeasonOf(Season);

	public bool Playable => BuildDetector.HasMatchServer(Changelist);
}
