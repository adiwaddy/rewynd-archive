namespace ReTilted.Launcher.Services;

public static class LaunchChannel
{
	public const bool IsGated = false;

	public const string Id = "public";

	public const string Name = "Public Release";

	public const string Short = "Public";

	public const string AccentHex = "#FFC93C";

	public const string DataSuffix = "";

	public const string MutexName = "Local\\RewyndHQLauncher";

	public const int BackendPort = 8640;

	public const string InstallMarker = "rewynd.install";

	public const string LegacyInstallMarker = "rewyndhq.install";
}
