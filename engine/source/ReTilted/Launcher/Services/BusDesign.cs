using System;

namespace ReTilted.Launcher.Services;

public sealed class BusDesign
{
	public const int Balloon = 0;

	public const int Body = 1;

	public const int Frame = 2;

	public const int Gadgets = 3;

	public const int Count = 4;

	public static readonly string[] Patterns = new string[7] { "Plain", "Stripes", "Checks", "Dots", "Camo", "Stars", "Zigzag" };

	public BusPart[] Parts { get; set; } = Array.Empty<BusPart>();

	public static BusDesign Default(string color)
	{
		BusDesign busDesign = new BusDesign();
		busDesign.Parts = new BusPart[4]
		{
			new BusPart
			{
				Main = color
			},
			new BusPart
			{
				Main = color
			},
			new BusPart(),
			new BusPart()
		};
		return busDesign;
	}

	public BusDesign Checked(string color)
	{
		BusDesign busDesign = Default(color);
		for (int i = 0; i < 4 && i < (Parts?.Length ?? 0); i++)
		{
			if (Parts[i] != null)
			{
				busDesign.Parts[i] = Parts[i];
			}
		}
		BusPart[] parts = busDesign.Parts;
		for (int j = 0; j < parts.Length; j++)
		{
			BusPart busPart2;
			BusPart busPart = (busPart2 = parts[j]);
			if (busPart2.Main == null)
			{
				string text = (busPart2.Main = "");
			}
			busPart2 = busPart;
			if (busPart2.Second == null)
			{
				string text = (busPart2.Second = "");
			}
			busPart.Marks = Math.Clamp(busPart.Marks / 2 * 2, 2, 24);
			busPart.Kind = Math.Clamp(busPart.Kind, 0, Patterns.Length - 1);
		}
		return busDesign;
	}
}
