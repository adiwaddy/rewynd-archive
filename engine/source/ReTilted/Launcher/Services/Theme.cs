namespace ReTilted.Launcher.Services;

public sealed class Theme
{
	public string Accent { get; set; } = "#7FE3C4";

	public string Background { get; set; } = "#10151F";

	public double ArtBrightness { get; set; } = 1.0;

	public double PanelOpacity { get; set; } = 0.8;

	public string Preset { get; set; } = "classic";

	public bool Effects { get; set; } = true;

	public string Look { get; set; } = "harbor";
}
