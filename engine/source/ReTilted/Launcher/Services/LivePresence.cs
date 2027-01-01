using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace ReTilted.Launcher.Services;

public static class LivePresence
{
	public sealed record Text(string Details, string State, string Small, int PartySize = 0, int PartyMax = 0);

	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(4L)
	};

	public static async Task<Text?> ReadAsync(int port, string playerName, string season)
	{
		try
		{
			JsonNode jsonNode = JsonNode.Parse(await Http.GetStringAsync($"http://127.0.0.1:{port}/rewyndhq/api/discord-presence?name={Uri.EscapeDataString(playerName)}"));
			if (jsonNode == null)
			{
				return null;
			}
			int? level = jsonNode["battleRoyaleLevel"]?.GetValue<int?>();
			int? tier = jsonNode["battlePassTier"]?.GetValue<int?>();
			int? num = jsonNode["saveTheWorldLevel"]?.GetValue<int?>();
			JsonNode jsonNode2 = jsonNode["match"];
			int num2 = jsonNode["partySize"]?.GetValue<int?>() ?? 1;
			int partyMax = jsonNode["partyMax"]?.GetValue<int?>() ?? 4;
			if (jsonNode2 == null)
			{
				return new Text("Battle Royale - In Lobby", (num2 > 1) ? "In a Party" : "Solo Party", Badge(level, tier), num2, partyMax);
			}
			if (jsonNode2["mode"]?.GetValue<string>() == "stw")
			{
				string text = ZoneName(jsonNode2["zone"]?.GetValue<string>() ?? "");
				string details = "Save the World - " + text;
				string state;
				if (num.HasValue)
				{
					int valueOrDefault = num.GetValueOrDefault();
					state = $"Commander Level {valueOrDefault}";
				}
				else
				{
					state = season;
				}
				string small;
				if (num.HasValue)
				{
					int valueOrDefault2 = num.GetValueOrDefault();
					small = $"Commander Level {valueOrDefault2}";
				}
				else
				{
					small = season;
				}
				return new Text(details, state, small);
			}
			int? num3 = jsonNode2["playersLeft"]?.GetValue<int?>();
			int valueOrDefault3 = (jsonNode2["botsLeft"]?.GetValue<int?>()).GetValueOrDefault();
			string text2 = PlaylistName(jsonNode2["playlistId"]?.GetValue<int?>());
			object obj;
			if (num3.HasValue)
			{
				int valueOrDefault4 = num3.GetValueOrDefault();
				obj = ((valueOrDefault3 > 0) ? $"{valueOrDefault4} Remaining · {valueOrDefault3} bots" : $"{valueOrDefault4} Remaining");
			}
			else
			{
				obj = "In a match";
			}
			string state2 = (string)obj;
			return new Text("Battle Royale - " + text2, state2, Badge(level, tier), num2, partyMax);
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static string Badge(int? level, int? tier)
	{
		if (level.HasValue)
		{
			int valueOrDefault = level.GetValueOrDefault();
			if (tier.HasValue)
			{
				int valueOrDefault2 = tier.GetValueOrDefault();
				return $"Level {valueOrDefault} · Tier {valueOrDefault2}";
			}
			int value = valueOrDefault;
			return $"Level {value}";
		}
		if (tier.HasValue)
		{
			int valueOrDefault2 = tier.GetValueOrDefault();
			int value2 = valueOrDefault2;
			return $"Tier {value2}";
		}
		return "";
	}

	private static string PlaylistName(int? id)
	{
		return id switch
		{
			2 => "Solo", 
			10 => "Duos", 
			9 => "Squads", 
			11 => "50v50", 
			_ => "Limited Time Mode", 
		};
	}

	private static string ZoneName(string map)
	{
		if (map.Contains("Onboarding", StringComparison.OrdinalIgnoreCase))
		{
			return "Tutorial";
		}
		if (map.Contains("Outpost", StringComparison.OrdinalIgnoreCase))
		{
			return "Storm Shield";
		}
		string[] array = map.Replace("Zone_", "", StringComparison.OrdinalIgnoreCase).Split('_', StringSplitOptions.RemoveEmptyEntries);
		if (array.Length != 0)
		{
			return string.Join(' ', array.Take(3));
		}
		return "In a mission";
	}
}
