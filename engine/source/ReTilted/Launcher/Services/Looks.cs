using System;
using System.Windows;
using System.Windows.Media;

namespace ReTilted.Launcher.Services;

public static class Looks
{
	public const string Original = "classic-layout";

	public const string Showcase = "showcase";

	public const string Harbor = "harbor";

	public static readonly Look[] All = new Look[3]
	{
		new Look("harbor", "Mac", "A slim dock, soft cards and a calm one-page home", "#7FE3C4", "#10151F"),
		new Look("showcase", "Showcase", "Your season fills the screen, your builds sit below it", "#FFC93C", "#0D0E12"),
		new Look("classic-layout", "Classic", "The original RewyndFN sidebar", "#FFC93C", "#111114")
	};

	public static string Active { get; private set; } = "";

	public static void Load(Theme theme)
	{
		string look = theme.Look ?? "";
		Active = ((look == "showcase" || look == "harbor") ? look : ((look == "classic-layout") ? "" : "harbor"));
		theme.Look = ((Active.Length == 0) ? "classic-layout" : Active);
		if (Active.Length == 0)
		{
			return;
		}
		if (look.Length == 0)
		{
			if (theme.Accent == "#FFC93C")
			{
				theme.Accent = "#7FE3C4";
			}
			if (theme.Background == "#111114")
			{
				theme.Background = "#10151F";
			}
		}
		try
		{
			Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary
			{
				Source = new Uri("pack://application:,,,/Looks/" + ((Active == "showcase") ? "Showcase" : "Harbor") + ".xaml")
			});
		}
		catch (Exception ex)
		{
			Log.Write("look " + Active + ": " + ex.Message);
			Active = "";
		}
	}

	public static (Color Accent, Color Second) SeasonColors(int season)
	{
		string id = season switch
		{
			10 => "seasonx", 
			11 => "ch2s1", 
			12 => "ch2s2", 
			_ => $"s{season}", 
		};
		switch (season)
		{
		case 13:
			return (Accent: Color.FromRgb(92, 200, byte.MaxValue), Second: Color.FromRgb(byte.MaxValue, 217, 122));
		case 14:
			return (Accent: Color.FromRgb(244, 107, 94), Second: Color.FromRgb(156, 140, byte.MaxValue));
		default:
		{
			ThemePreset themePreset = ThemePresets.Find(id) ?? ThemePresets.Find("s1");
			return (Accent: ThemeService.Parse(themePreset.Accent, Colors.Gold), Second: ThemeService.Parse(themePreset.Accent2, Colors.Gold));
		}
		}
	}

	public static string SeasonName(int season)
	{
		return season switch
		{
			0 => "Before the seasons", 
			1 => "First steps", 
			2 => "The first Battle Pass", 
			3 => "Meteor watch", 
			4 => "Superheroes", 
			5 => "Worlds Collide", 
			6 => "Darkness Rises", 
			7 => "Frozen Island", 
			8 => "Pirates and Ninjas", 
			9 => "Neo Tilted", 
			10 => "Out of time", 
			11 => "A new island", 
			12 => "Top Secret", 
			13 => "Splash Down", 
			14 => "Nexus War", 
			_ => "", 
		};
	}
}
