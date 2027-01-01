using System;
using System.Collections.Generic;
using System.Linq;

namespace ReTilted.Launcher.Services;

internal static class RouletteTable
{
	public static readonly int[] Wheel = new int[37]
	{
		0, 32, 15, 19, 4, 21, 2, 25, 17, 34,
		6, 27, 13, 36, 11, 30, 8, 23, 10, 5,
		24, 16, 33, 1, 20, 14, 31, 9, 22, 18,
		29, 7, 28, 12, 35, 3, 26
	};

	private static readonly HashSet<int> Reds = new HashSet<int>
	{
		1, 3, 5, 7, 9, 12, 14, 16, 18, 19,
		21, 23, 25, 27, 30, 32, 34, 36
	};

	public static readonly string[] Dozens = new string[3] { "dozen1", "dozen2", "dozen3" };

	public static readonly string[] Evens = new string[6] { "low", "even", "red", "black", "odd", "high" };

	public const double Cell = 62.0;

	public const double Row = 54.0;

	public const double Outside = 46.0;

	public const double Edge = 12.0;

	public const double Width = 868.0;

	public const double Height = 254.0;

	private static IEnumerable<int> All => Enumerable.Range(1, 36);

	public static bool IsRed(int number)
	{
		return Reds.Contains(number);
	}

	public static int NumberAt(int column, int row)
	{
		return column * 3 + 3 - row;
	}

	public static int[] Covers(string key)
	{
		switch (key)
		{
		case "red":
			return Reds.Order().ToArray();
		case "black":
			return All.Where((int n) => !Reds.Contains(n)).ToArray();
		case "even":
			return All.Where((int n) => n % 2 == 0).ToArray();
		case "odd":
			return All.Where((int n) => n % 2 == 1).ToArray();
		case "low":
			return All.Where((int n) => n <= 18).ToArray();
		case "high":
			return All.Where((int n) => n > 18).ToArray();
		case "dozen1":
		case "dozen2":
		case "dozen3":
			return All.Where((int n) =>
			{
				int num = (n - 1) / 12;
				string text = key;
				return num == text[text.Length - 1] - 49;
			}).ToArray();
		case "column1":
		case "column2":
		case "column3":
			return All.Where((int n) =>
			{
				int num = (n - 1) % 3;
				string text = key;
				return num == text[text.Length - 1] - 49;
			}).ToArray();
		default:
			return key.Split('-').Select(int.Parse).ToArray();
		}
	}

	public static int PaysTo1(string key)
	{
		return 36 / Covers(key).Length - 1;
	}

	public static string NameOf(string key)
	{
		return key switch
		{
			"red" => "Red", 
			"black" => "Black", 
			"even" => "Even", 
			"odd" => "Odd", 
			"low" => "1 to 18", 
			"high" => "19 to 36", 
			"dozen1" => "First 12", 
			"dozen2" => "Second 12", 
			"dozen3" => "Third 12", 
			"column1" => "Bottom column", 
			"column2" => "Middle column", 
			"column3" => "Top column", 
			_ => Covers(key).Length switch
			{
				1 => "Number " + key, 
				2 => "Split " + key, 
				3 => "Street " + key, 
				4 => "Corner " + key, 
				_ => "Six line " + key, 
			}, 
		};
	}

	private static string Key(params int[] numbers)
	{
		return string.Join('-', numbers.Order());
	}

	public static string? BetAt(double x, double y)
	{
		if (x < 0.0 || y < 0.0 || x >= 868.0 || y >= 254.0)
		{
			return null;
		}
		if (y >= 162.0)
		{
			if (x < 62.0 || x >= 806.0)
			{
				return null;
			}
			if (!(y < 208.0))
			{
				return Evens[(int)((x - 62.0) / 124.0)];
			}
			return Dozens[(int)((x - 62.0) / 248.0)];
		}
		int num = Math.Min(2, (int)(y / 54.0));
		double num2 = y - (double)num * 54.0;
		int num3 = ((num2 < 12.0 && num > 0) ? (-1) : ((num2 > 42.0) ? 1 : 0));
		if (x >= 806.0)
		{
			return $"column{3 - num}";
		}
		if (x < 50.0)
		{
			return "0";
		}
		int num4 = Math.Max(0, (int)((x - 62.0) / 62.0));
		double num5 = x - 62.0 - (double)num4 * 62.0;
		if (x < 74.0)
		{
			if (num3 == 1 && num == 2)
			{
				return "0-1-2-3";
			}
			if (num3 != 0)
			{
				return Key(0, NumberAt(0, num), NumberAt(0, num + num3));
			}
			return Key(0, NumberAt(0, num));
		}
		int beside = ((num5 < 12.0 && num4 > 0) ? (-1) : ((num5 > 50.0 && num4 < 11) ? 1 : 0));
		if (num3 == 1 && num == 2)
		{
			int[] array = new int[3]
			{
				NumberAt(num4, 0),
				NumberAt(num4, 1),
				NumberAt(num4, 2)
			};
			if (beside != 0)
			{
				List<int> list = new List<int>();
				list.AddRange(array);
				list.AddRange(array.Select((int n) => n + 3 * beside));
				return Key(list.ToArray());
			}
			return Key(array);
		}
		int num6 = NumberAt(num4, num);
		if (num3 == 0)
		{
			if (beside != 0)
			{
				return Key(num6, num6 + 3 * beside);
			}
			return Key(num6);
		}
		int num7 = NumberAt(num4, num + num3);
		if (beside != 0)
		{
			return Key(num6, num7, num6 + 3 * beside, num7 + 3 * beside);
		}
		return Key(num6, num7);
	}

	public static (double X, double Y) SpotOf(string key)
	{
		int num = Array.IndexOf(Dozens, key);
		if (num >= 0)
		{
			return (X: 62.0 + 248.0 * ((double)num + 0.5) + 49.6, Y: 185.0);
		}
		int num2 = Array.IndexOf(Evens, key);
		if (num2 >= 0)
		{
			return (X: 62.0 + 124.0 * ((double)num2 + 0.5) + 40.92, Y: 231.0);
		}
		if (key.StartsWith("column", StringComparison.Ordinal))
		{
			return (X: 837.0, Y: 54.0 * ((double)(3 - (key[key.Length - 1] - 48)) + 0.5));
		}
		int[] array = Covers(key);
		if (key == "0")
		{
			return (X: 31.0, Y: 81.0);
		}
		if (key == "0-1-2-3")
		{
			return (X: 62.0, Y: 162.0);
		}
		List<(double, double)> source = (from n in array
			where n > 0
			select (X: 62.0 + 62.0 * ((double)((n - 1) / 3) + 0.5), Y: 54.0 * ((double)(2 - (n - 1) % 3) + 0.5))).ToList();
		double item = ((array[0] == 0) ? 62.0 : source.Average(((double X, double Y) s) => s.X));
		bool flag = array[0] != 0;
		if (flag)
		{
			int num3 = array.Length;
			bool flag2 = ((num3 == 3 || num3 == 6) ? true : false);
			flag = flag2;
		}
		bool flag3 = flag;
		return (X: item, Y: flag3 ? 162.0 : source.Average(((double X, double Y) s) => s.Y));
	}
}
