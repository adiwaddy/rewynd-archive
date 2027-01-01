using System;
using System.Linq;

namespace ReTilted.Launcher.Services;

public static class ThemePresets
{
	public const string Classic = "classic";

	public const string Fortnite = "fortnite-classic";

	public const string Auto = "auto";

	public static readonly ThemePreset[] All = new ThemePreset[21]
	{
		new ThemePreset("classic", "RewyndFN", "#FFC93C", "#FF7A1A", "#09090B", ThemeEffect.None, ""),
		new ThemePreset("fortnite-classic", "RewyndFN Classic", "#FFF522", "#FFCA29", "#102246", ThemeEffect.None, "", "Classic/StW07_Subgameselect_Frostnite_Environment.jpg"),
		new ThemePreset("winterfest", "Winterfest", "#93D6F5", "#BADDEB", "#101B28", ThemeEffect.Snow, "Happy Winterfest!", "keyart-s7.jpg"),
		new ThemePreset("newyear", "New Year 2027", "#E7C382", "#AFA3CC", "#07061A", ThemeEffect.Fireworks, "Happy New Year 2027!", "keyart-s9.jpg"),
		new ThemePreset("fortnitemares", "RewyndFrights", "#E79857", "#A290BF", "#0C0710", ThemeEffect.Embers, "Happy RewyndFrights!", "keyart-s6.jpg"),
		new ThemePreset("valentines", "Valentine's", "#E690A7", "#EAC3CB", "#12070D", ThemeEffect.Hearts, "Happy Valentine's Day!", "keyart-s3.jpg"),
		new ThemePreset("lunar", "Lunar New Year", "#F16F62", "#E7BC74", "#140606", ThemeEffect.Lanterns, "Happy Lunar New Year!", "keyart-s8.jpg"),
		new ThemePreset("summer", "Summer Splash", "#69D4C0", "#D7CAA1", "#041216", ThemeEffect.Bubbles, "Summer Splash!", "keyart-s5.jpg"),
		new ThemePreset("galaxy", "Galaxy", "#A398F1", "#799FC8", "#05050F", ThemeEffect.Stars, "", "keyart-astronaut.jpg"),
		new ThemePreset("seasonx", "Season X", "#67C7EC", "#B792D9", "#06060C", ThemeEffect.Stars, "", "keyart-s10.jpg"),
		new ThemePreset("s1", "Season 1", "#7FC8F8", "#F2D16B", "#070B12", ThemeEffect.None, "", "keyart-s1.jpg"),
		new ThemePreset("s2", "Battle Royale", "#F0A23B", "#7C5CC4", "#0A0710", ThemeEffect.None, "", "keyart-s2.jpg"),
		new ThemePreset("s3", "Rocket Launch", "#5AB4FF", "#FF5D73", "#050A16", ThemeEffect.Stars, "", "keyart-s3.jpg"),
		new ThemePreset("s4", "Superheroes", "#FF4D6D", "#FFD447", "#12050A", ThemeEffect.Embers, "", "keyart-s4.jpg"),
		new ThemePreset("s5", "Worlds Collide", "#C88BFF", "#5CE1E6", "#0A0614", ThemeEffect.Stars, "", "keyart-s5.jpg"),
		new ThemePreset("s6", "Darkness Rises", "#9D7BFF", "#E25C8A", "#08060F", ThemeEffect.Embers, "", "keyart-s6.jpg"),
		new ThemePreset("s7", "Frozen Island", "#8FD8FF", "#E6F4FF", "#081420", ThemeEffect.Snow, "", "keyart-s7.jpg"),
		new ThemePreset("s8", "Pirates and Ninjas", "#FF8A3D", "#3FD0B6", "#140904", ThemeEffect.Embers, "", "keyart-s8.jpg"),
		new ThemePreset("s9", "Neo Tilted", "#36E2F2", "#FF4FC1", "#03080F", ThemeEffect.Stars, "", "keyart-s9.jpg"),
		new ThemePreset("ch2s1", "Chapter 2", "#5CD38B", "#F4E06B", "#04110A", ThemeEffect.Bubbles, "", "keyart-s11.jpg"),
		new ThemePreset("ch2s2", "Top Secret", "#E6C15A", "#C0392B", "#0D0A04", ThemeEffect.None, "", "keyart-s12.jpg")
	};

	public static ThemePreset? Find(string? id)
	{
		return All.FirstOrDefault((ThemePreset p) => p.Id == id);
	}

	public static ThemePreset ForDate(DateTime date)
	{
		int month = date.Month;
		int day = date.Day;
		int num = month;
		string id;
		switch (num)
		{
		case 11:
			if (day <= 2)
			{
				goto case 10;
			}
			goto default;
		case 12:
			if (day > 26)
			{
				goto IL_007c;
			}
			id = "winterfest";
			break;
		case 1:
			if (day <= 10)
			{
				goto IL_007c;
			}
			goto default;
		case 2:
			if (day > 15)
			{
				goto default;
			}
			id = "valentines";
			break;
		case 6:
			if (day >= 15)
			{
				goto case 7;
			}
			goto default;
		case 10:
			id = "fortnitemares";
			break;
		case 7:
		case 8:
			id = "summer";
			break;
		default:
			{
				id = "classic";
				break;
			}
			IL_007c:
			id = "newyear";
			break;
		}
		ThemePreset themePreset = Find(id);
		if (themePreset.Id == "newyear")
		{
			int value = ((num == 12) ? (date.Year + 1) : date.Year);
			themePreset = themePreset with
			{
				Name = $"New Year {value}",
				Greeting = $"Happy New Year {value}!"
			};
		}
		return themePreset;
	}

	public static ThemePreset? Active(Theme theme)
	{
		if (!(theme.Preset == "auto"))
		{
			return Find(theme.Preset);
		}
		return ForDate(DateTime.Now);
	}
}
