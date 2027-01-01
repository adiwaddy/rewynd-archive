using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ReTilted.Launcher.Services;

public static class NameFilter
{
	private static readonly string[] Anywhere = new string[47]
	{
		"avttre", "avttn", "avtte", "avtt", "snttbg", "sntbg", "snttvg", "ergneq", "genaal", "genaavr",
		"jrgonpx", "ornare", "enturnq", "gbjryurnq", "fnaqavttre", "puvatpubat", "juvgrcbjre", "fvrturvy", "uvgyre", "xxx",
		"phag", "shpx", "shx", "spx", "cuhpx", "zbgureshpxre", "fuvg", "ovgpu", "nffubyr", "onfgneq",
		"juber", "chffl", "cravf", "intvan", "cbea", "wvmm", "zbyrfg", "crqbcuvyr", "cnrqbcuvyr", "encvfg",
		"xvyylbhefrys", "xlfabj", "qvyqb", "oybjwbo", "unaqwbo", "phzfubg", "anmv"
	}.Select(Rot13).ToArray();

	private static readonly HashSet<string> Token = new string[26]
	{
		"snt", "sntf", "puvax", "fcvp", "fcvpx", "xvxr", "xlxr", "tbbx", "pbba", "qlxr",
		"urvy", "xlf", "crqb", "fyhg", "pbpx", "qvpx", "encr", "encrq", "phz", "frk",
		"nany", "gvg", "gvgf", "gjng", "jnax", "abapr"
	}.Select(Rot13).ToHashSet();

	private static readonly string[] Allow = new string[38]
	{
		"scunthorpe", "nazir", "nazira", "cockpit", "peacock", "hancock", "woodcock", "dickens", "dickson", "raccoon",
		"cocoon", "tycoon", "grape", "drape", "scrape", "therapist", "therape", "trapez", "parapet", "skyscraper",
		"document", "accumul", "circumst", "cumul", "cucumber", "sussex", "essex", "sextant", "sexton", "shitake",
		"shiitake", "analys", "canal", "penistone", "titan", "constitut", "snigger", "niggle"
	};

	private static readonly string[] AnywhereForms = Anywhere.SelectMany((string w) => (Squeeze(w) != w && Squeeze(w).Length >= 4) ? new string[2]
	{
		w,
		Squeeze(w)
	} : new string[1] { w }).ToArray();

	private static readonly Dictionary<string, string> Leet = new Dictionary<string, string>
	{
		["0"] = "o",
		["1"] = "i",
		["2"] = "z",
		["3"] = "e",
		["4"] = "a",
		["5"] = "s",
		["6"] = "g",
		["7"] = "t",
		["8"] = "b",
		["9"] = "g",
		["@"] = "a",
		["$"] = "s",
		["!"] = "i",
		["|"] = "l",
		["€"] = "e",
		["£"] = "l",
		["+"] = "t"
	};

	private static readonly Dictionary<string, string> Lookalike = new Dictionary<string, string>
	{
		["а"] = "a",
		["е"] = "e",
		["о"] = "o",
		["р"] = "p",
		["с"] = "c",
		["у"] = "y",
		["х"] = "x",
		["і"] = "i",
		["ј"] = "j",
		["ѕ"] = "s",
		["к"] = "k",
		["м"] = "m",
		["т"] = "t",
		["в"] = "b",
		["н"] = "h",
		["ɡ"] = "g",
		["ı"] = "i",
		["α"] = "a",
		["ο"] = "o",
		["ν"] = "v",
		["κ"] = "k",
		["ρ"] = "p",
		["τ"] = "t",
		["ι"] = "i",
		["υ"] = "u",
		["ß"] = "ss"
	};

	private static string Rot13(string s)
	{
		return new string(s.Select((char c) => (c < 'a' || c > 'z') ? c : ((char)(97 + (c - 97 + 13) % 26))).ToArray());
	}

	private static string Letters(string s, bool alt)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (Rune item in s.Normalize(NormalizationForm.FormKD).ToLowerInvariant().EnumerateRunes())
		{
			UnicodeCategory unicodeCategory = Rune.GetUnicodeCategory(item);
			if ((uint)(unicodeCategory - 5) > 2u)
			{
				string text = item.ToString();
				string text2;
				if (alt && text == "1")
				{
					text2 = "l";
				}
				else
				{
					text2 = ((alt && text == "|") ? "i" : (Leet.GetValueOrDefault(text) ?? Lookalike.GetValueOrDefault(text) ?? text));
				}
				stringBuilder.Append(text2.All((char x) => x >= 'a' && x <= 'z') ? text2 : " ");
			}
		}
		return stringBuilder.ToString();
	}

	private static string Squeeze(string s)
	{
		return Regex.Replace(s, "(.)\\1+", "$1");
	}

	private static string StripAllowed(string s)
	{
		string[] allow = Allow;
		foreach (string oldValue in allow)
		{
			s = s.Replace(oldValue, " ");
		}
		return s;
	}

	public static bool IsOffensive(string? name)
	{
		if (name == null)
		{
			return false;
		}
		string s = Regex.Replace(name, "(\\p{Ll})(\\p{Lu})", "$1 $2");
		string[] array = new string[2]
		{
			Letters(s, alt: false),
			Letters(s, alt: true)
		};
		foreach (string text in array)
		{
			string text2 = text.Replace(" ", "");
			string[] array2 = new string[2]
			{
				text2,
				Squeeze(text2)
			};
			for (int j = 0; j < array2.Length; j++)
			{
				string text3 = StripAllowed(array2[j]);
				if (AnywhereForms.Any(text3.Contains))
				{
					return true;
				}
			}
			if (text.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany((string t) => new string[3]
			{
				t,
				Squeeze(t),
				t.Trim('x')
			}).Any((string t) =>
			{
				bool flag = Token.Contains(t);
				if (!flag)
				{
					bool flag2 = t.Length > 1;
					if (flag2)
					{
						char c = t[t.Length - 1];
						bool flag3 = ((c == 's' || c == 'z') ? true : false);
						flag2 = flag3;
					}
					int num;
					if (flag2)
					{
						num = (Token.Contains(t.Substring(0, t.Length - 1)) ? 1 : 0);
					}
					else
					{
						num = 0;
					}
					flag = (byte)num != 0;
				}
				return flag;
			}))
			{
				return true;
			}
		}
		return false;
	}

	public static string? Problem(string? name)
	{
		if (name == null)
		{
			return "Pick a name.";
		}
		string text = name.Normalize(NormalizationForm.FormC);
		if (text != text.Trim() || Regex.IsMatch(text, "\\s{2,}"))
		{
			return "No spaces at the start or end, or two in a row.";
		}
		int lengthInTextElements = new StringInfo(text).LengthInTextElements;
		if (lengthInTextElements < 3 || lengthInTextElements > 24)
		{
			return "Names are 3 to 24 characters.";
		}
		foreach (Rune item in text.EnumerateRunes())
		{
			UnicodeCategory unicodeCategory = Rune.GetUnicodeCategory(item);
			bool flag = (((uint)(unicodeCategory - 12) <= 5u || unicodeCategory == UnicodeCategory.OtherNotAssigned) ? true : false);
			bool flag2 = flag;
			if (!flag2)
			{
				int value = item.Value;
				bool flag3 = ((value == 34 || value == 64 || value == 92) ? true : false);
				flag2 = flag3;
			}
			if (flag2 || (Rune.IsWhiteSpace(item) && item.Value != 32))
			{
				return "That name has a character that can't be used (\" \\ @ or an invisible one).";
			}
		}
		if (IsOffensive(text))
		{
			return "That name isn't allowed. Pick something else.";
		}
		return null;
	}

	public static bool IsValid(string? name)
	{
		return Problem(name) == null;
	}
}
