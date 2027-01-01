using System.Text.Json;

namespace ReTilted.Launcher.Services;

public sealed class ProfilePrefs
{
	public string AvatarBadge { get; set; } = "initials";

	public string AvatarColor { get; set; } = "#FFC93C";

	public string AvatarIcon { get; set; } = "p01.png";

	public Theme Theme { get; set; } = new Theme();

	public bool UnlockAll { get; set; }

	public bool FullLockerKeepLevel { get; set; }

	public bool DefaultSkins { get; set; }

	public string Playlist { get; set; } = "Playlist_DefaultSolo";

	public bool CrosshairEnabled { get; set; }

	public string CrosshairColor { get; set; } = "#4BE38A";

	public int CrosshairSize { get; set; } = 10;

	public int CrosshairGap { get; set; } = 4;

	public bool CrosshairDot { get; set; } = true;

	public static ProfilePrefs From(Settings s)
	{
		return new ProfilePrefs
		{
			AvatarBadge = s.AvatarBadge,
			AvatarColor = s.AvatarColor,
			AvatarIcon = s.AvatarIcon,
			Theme = (JsonSerializer.Deserialize<Theme>(JsonSerializer.Serialize(s.Theme)) ?? new Theme()),
			UnlockAll = s.UnlockAll,
			FullLockerKeepLevel = s.FullLockerKeepLevel,
			DefaultSkins = s.DefaultSkins,
			Playlist = s.Playlist,
			CrosshairEnabled = s.CrosshairEnabled,
			CrosshairColor = s.CrosshairColor,
			CrosshairSize = s.CrosshairSize,
			CrosshairGap = s.CrosshairGap,
			CrosshairDot = s.CrosshairDot
		};
	}

	public void ApplyTo(Settings s)
	{
		s.AvatarBadge = AvatarBadge ?? "initials";
		s.AvatarColor = AvatarColor ?? "#FFC93C";
		s.AvatarIcon = AvatarIcon ?? "";
		s.Theme = JsonSerializer.Deserialize<Theme>(JsonSerializer.Serialize(Theme ?? new Theme())) ?? new Theme();
		s.UnlockAll = UnlockAll;
		s.FullLockerKeepLevel = FullLockerKeepLevel;
		s.DefaultSkins = DefaultSkins;
		s.Playlist = (string.IsNullOrEmpty(Playlist) ? "Playlist_DefaultSolo" : Playlist);
		s.CrosshairEnabled = CrosshairEnabled;
		s.CrosshairColor = CrosshairColor ?? "#4BE38A";
		s.CrosshairSize = CrosshairSize;
		s.CrosshairGap = CrosshairGap;
		s.CrosshairDot = CrosshairDot;
	}
}
