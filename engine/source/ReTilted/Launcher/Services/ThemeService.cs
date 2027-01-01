using System;
using System.Windows;
using System.Windows.Media;

namespace ReTilted.Launcher.Services;

public static class ThemeService
{
	public static readonly string[] Accents = new string[6] { "#FFC93C", "#FF5A5F", "#4BE38A", "#3DB7FF", "#B98CFF", "#F5F5F2" };

	public static readonly (string Name, string Hex)[] Backgrounds = new (string, string)[5]
	{
		("Ink", "#09090B"),
		("Midnight", "#070B16"),
		("Plum", "#0E0814"),
		("Forest", "#06100B"),
		("Charcoal", "#141416")
	};

	public static bool FortniteActive { get; private set; }

	public static Color WindowColor(Color standard)
	{
		if (!FortniteActive)
		{
			return standard;
		}
		return Color.FromRgb(24, 45, 84);
	}

	public static Color WindowEdge(Color standard)
	{
		if (!FortniteActive)
		{
			return standard;
		}
		return Color.FromRgb(111, 164, 223);
	}

	public static CornerRadius WindowCorner(double standard)
	{
		return new CornerRadius(FortniteActive ? 3.0 : standard);
	}

	public static Color Parse(string hex, Color fallback)
	{
		try
		{
			return (Color)ColorConverter.ConvertFromString(hex);
		}
		catch
		{
			return fallback;
		}
	}

	private static Color Lift(Color c, int by)
	{
		return Color.FromRgb((byte)Math.Min(255, c.R + by), (byte)Math.Min(255, c.G + by), (byte)Math.Min(255, c.B + by));
	}

	private static Color WithAlpha(Color c, double a)
	{
		return Color.FromArgb((byte)Math.Round(Math.Clamp(a, 0.0, 1.0) * 255.0), c.R, c.G, c.B);
	}

	public static void ShowAccent(Color accent, Color second)
	{
		ResourceDictionary resources = Application.Current.Resources;
		double num = 0.2126 * (double)(int)accent.R + 0.7152 * (double)(int)accent.G + 0.0722 * (double)(int)accent.B;
		resources["AccentBrush"] = new SolidColorBrush(accent);
		resources["AccentRaw"] = accent;
		resources["AccentInkBrush"] = new SolidColorBrush((num > 120.0) ? Color.FromRgb(9, 9, 11) : Color.FromRgb(245, 245, 242));
		resources["Accent2Brush"] = new SolidColorBrush(second);
		resources["Accent2Raw"] = second;
		resources["AccentGradientBrush"] = new LinearGradientBrush(accent, second, 0.0);
	}

	public static void Apply(Theme theme)
	{
		ResourceDictionary resources = Application.Current.Resources;
		Color color = Parse(theme.Accent, Color.FromRgb(byte.MaxValue, 201, 60));
		Color ink = Parse(theme.Background, Color.FromRgb(9, 9, 11));
		Color color2 = Lift(ink, 3);
		Color color3 = Lift(ink, 9);
		Color color4 = Lift(ink, 18);
		Color color5 = Lift(ink, 16);
		Color color6 = Lift(ink, 30);
		resources["AccentBrush"] = new SolidColorBrush(color);
		resources["AccentRaw"] = color;
		double num = 0.2126 * (double)(int)color.R + 0.7152 * (double)(int)color.G + 0.0722 * (double)(int)color.B;
		resources["AccentInkBrush"] = new SolidColorBrush((num > 140.0) ? Color.FromRgb(9, 9, 11) : Color.FromRgb(245, 245, 242));
		resources["InkBrush"] = new SolidColorBrush(ink);
		resources["PanelBrush"] = new SolidColorBrush(color2);
		resources["RaisedBrush"] = new SolidColorBrush(color3);
		resources["RaisedHoverBrush"] = new SolidColorBrush(color4);
		resources["LineBrush"] = new SolidColorBrush(color5);
		resources["LineHiBrush"] = new SolidColorBrush(color6);
		resources["Ink00"] = WithAlpha(ink, 0.0);
		resources["Ink10"] = WithAlpha(ink, 0.06);
		resources["Ink99"] = WithAlpha(ink, 0.6);
		resources["InkF2"] = WithAlpha(ink, 0.95);
		resources["InkFF"] = WithAlpha(ink, 1.0);
		resources["GlassBrush"] = new SolidColorBrush(WithAlpha(color2, theme.PanelOpacity));
		ThemePreset themePreset = ThemePresets.Active(theme);
		Color color7 = (((object)themePreset != null) ? Parse(themePreset.Accent2, color) : color);
		resources["Accent2Brush"] = new SolidColorBrush(color7);
		resources["Accent2Raw"] = color7;
		resources["AccentGradientBrush"] = new LinearGradientBrush(color, color7, 0.0);
		resources["ArtOpacity"] = Math.Clamp(theme.ArtBrightness, 0.3, 1.0);
		FortniteActive = theme.Preset == "fortnite-classic" && Looks.Active.Length == 0;
		Color paper;
		if (Looks.Active.Length > 0)
		{
			paper = ((Looks.Active == "showcase") ? Color.FromRgb(246, 243, 236) : Color.FromRgb(236, 241, 248));
			resources["PanelBrush"] = new SolidColorBrush(Step(0.035));
			resources["RaisedBrush"] = new SolidColorBrush(Step(0.075));
			resources["RaisedHoverBrush"] = new SolidColorBrush(Step(0.13));
			resources["LineBrush"] = new SolidColorBrush(Step(0.12));
			resources["LineHiBrush"] = new SolidColorBrush(Step(0.26));
			resources["GlassBrush"] = new SolidColorBrush(WithAlpha(Step(0.045), theme.PanelOpacity));
			string[] array = new string[6] { "HeaderFont", "DisplayFont", "TitleSlant", "ControlCorner", "TabCorner", "RowCorner" };
			foreach (string key in array)
			{
				resources.Remove(key);
			}
			object value = (resources["SelectedTabBrush"] = new SolidColorBrush(paper));
			resources["PaperBrush"] = value;
			resources["MutedBrush"] = new SolidColorBrush(Step(0.62));
		}
		else if (FortniteActive)
		{
			object value = (resources["DisplayFont"] = new FontFamily(new Uri("pack://application:,,,/"), "./Assets/Fonts/#Burbank Big Cd Bk"));
			resources["HeaderFont"] = value;
			resources["TitleSlant"] = FontStyles.Normal;
			resources["ControlCorner"] = new CornerRadius(3.0);
			resources["TabCorner"] = new CornerRadius(0.0);
			resources["RowCorner"] = new CornerRadius(2.0);
			resources["PaperBrush"] = Brushes.White;
			resources["MutedBrush"] = new SolidColorBrush(Color.FromRgb(193, 219, 247));
			resources["SelectedTabBrush"] = new SolidColorBrush(color);
			resources["RaisedBrush"] = new SolidColorBrush(Lift(ink, 32));
			resources["RaisedHoverBrush"] = new SolidColorBrush(Lift(ink, 54));
			resources["LineBrush"] = new SolidColorBrush(WithAlpha(Color.FromRgb(146, 196, 249), 0.44));
			resources["LineHiBrush"] = new SolidColorBrush(color);
		}
		else
		{
			string[] array = new string[9] { "HeaderFont", "DisplayFont", "TitleSlant", "ControlCorner", "TabCorner", "RowCorner", "PaperBrush", "MutedBrush", "SelectedTabBrush" };
			foreach (string key2 in array)
			{
				resources.Remove(key2);
			}
		}
		Color Step(double by)
		{
			return Color.FromRgb((byte)((double)(int)ink.R + (double)(paper.R - ink.R) * by), (byte)((double)(int)ink.G + (double)(paper.G - ink.G) * by), (byte)((double)(int)ink.B + (double)(paper.B - ink.B) * by));
		}
	}
}
