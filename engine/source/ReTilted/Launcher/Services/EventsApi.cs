using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using ReTilted.Hosting.Backend;

namespace ReTilted.Launcher.Services;

public static class EventsApi
{
	public sealed record GameEvent(string Id, string Kind, string Name, string About, string Mode, IReadOnlyList<(string Id, string Label)> Modes, bool Now, bool Span, DateTime? StartAt, DateTime? EndAt, string Tone, string Text);

	public sealed record ShopDay(string Date, IReadOnlyList<string> Featured);

	public sealed record BuildEvents(int Build, bool EventsOn, IReadOnlyList<GameEvent> Events, int ShopSeason, string? PickedDay, IReadOnlyList<ShopDay> ShopDays);

	public sealed record HostControls(bool StormPaused, bool BotsPeaceful, int? Hour, double? Speed);

	private static readonly HttpClient Http = BackendHost.LocalClient(30);

	public static async Task<BuildEvents> ReadAsync(int build)
	{
		return Read(JsonNode.Parse(await Http.GetStringAsync($"http://127.0.0.1:{BackendService.Port}/admin/api/launcher/events?build={build}")));
	}

	public static Task<BuildEvents> SetAsync(int build, string id, string mode, DateTime? start = null, DateTime? end = null)
	{
		JsonObject jsonObject = new JsonObject
		{
			["build"] = build,
			["event"] = id,
			["mode"] = mode
		};
		if (start.HasValue)
		{
			jsonObject["startAt"] = start.GetValueOrDefault().ToUniversalTime().ToString("O");
		}
		if (end.HasValue)
		{
			jsonObject["endAt"] = end.GetValueOrDefault().ToUniversalTime().ToString("O");
		}
		return PostAsync("events", jsonObject);
	}

	public static Task<BuildEvents> SwitchAsync(int build, bool on)
	{
		return PostAsync("events", new JsonObject
		{
			["build"] = build,
			["on"] = on
		});
	}

	public static async Task<HostControls> SetHostControlsAsync(JsonObject change)
	{
		using HttpResponseMessage response = await Http.PostAsync($"http://127.0.0.1:{BackendService.Port}/admin/api/launcher/host-controls", new StringContent(change.ToJsonString(), Encoding.UTF8, "application/json"));
		response.EnsureSuccessStatusCode();
		JsonNode jsonNode = JsonNode.Parse(await response.Content.ReadAsStringAsync());
		return new HostControls(jsonNode["stormPaused"]?.GetValue<bool>() ?? false, jsonNode["botsPeaceful"]?.GetValue<bool>() ?? false, jsonNode["hour"]?.GetValue<int>(), jsonNode["speed"]?.GetValue<double>());
	}

	public static Task<BuildEvents> PickShopDayAsync(int build, string? date)
	{
		return PostAsync("shop-day", new JsonObject
		{
			["build"] = build,
			["date"] = date
		});
	}

	private static async Task<BuildEvents> PostAsync(string where, JsonObject body)
	{
		using HttpResponseMessage response = await Http.PostAsync($"http://127.0.0.1:{BackendService.Port}/admin/api/launcher/{where}", new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
		string json = await response.Content.ReadAsStringAsync();
		if (!response.IsSuccessStatusCode)
		{
			string text = null;
			try
			{
				text = JsonNode.Parse(json)?["errorMessage"]?.GetValue<string>();
			}
			catch (JsonException)
			{
			}
			throw new InvalidOperationException(text ?? $"the backend answered {(int)response.StatusCode}");
		}
		return Read(JsonNode.Parse(json));
	}

	private static BuildEvents Read(JsonNode node)
	{
		List<GameEvent> list = new List<GameEvent>();
		foreach (JsonNode e in node["events"]?.AsArray() ?? new JsonArray())
		{
			if (e != null)
			{
				List<(string, string)> modes = (e["modes"]?.AsArray() ?? new JsonArray()).Select((JsonNode m) => Text(m)).Select((string m) =>
				{
					string text2 = Text(e["labels"]?[m]);
					return (m: m, (text2 != null && text2.Length > 0) ? text2 : m);
				}).ToList();
				list.Add(new GameEvent(Text(e["id"]), Text(e["kind"]), Text(e["name"]), Text(e["about"]), Text(e["mode"]), modes, e["now"]?.GetValue<bool>() ?? false, e["span"]?.GetValue<bool>() ?? false, When(e["startAt"]), When(e["endAt"]), Text(e["tone"]), Text(e["text"])));
			}
		}
		JsonNode jsonNode = node["shop"];
		List<ShopDay> shopDays = (jsonNode?["days"]?.AsArray() ?? new JsonArray()).Select((JsonNode d) => new ShopDay(Text(d?["date"]), (d?["featured"]?.AsArray() ?? new JsonArray()).Select((JsonNode n) => Text(n)).ToList())).ToList();
		int build = node["build"]?.GetValue<int>() ?? 0;
		bool eventsOn = node["eventsOn"]?.GetValue<bool>() ?? false;
		int valueOrDefault = (jsonNode?["season"]?.GetValue<int>()).GetValueOrDefault();
		string text = Text(jsonNode?["picked"]);
		return new BuildEvents(build, eventsOn, list, valueOrDefault, (text != null && text.Length > 0) ? text : null, shopDays);
		static string Text(JsonNode? n)
		{
			if (n == null || n.GetValueKind() != JsonValueKind.String)
			{
				return "";
			}
			return n.GetValue<string>();
		}
		static DateTime? When(JsonNode? n)
		{
			if (!DateTime.TryParse(Text(n), null, DateTimeStyles.RoundtripKind, out var result))
			{
				return null;
			}
			return result.ToLocalTime();
		}
	}
}
