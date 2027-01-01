using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using ReTilted.Hosting;
using ReTilted.Hosting.Backend;
using ReTilted.Hosting.Builds;
using ReTilted.Hosting.Settings;

namespace ReTilted.Launcher.Services;

public static class PlayerApi
{
	public sealed record BoardRow(int Rank, string Name, int Points, bool You);

	public sealed record StaffLevels(int Season, int Level, int MaxLevel, int Tier, int MaxTier, int Stw, int MaxStw);

	private static readonly HttpClient Http = BackendHost.LocalClient(30);

	public static ShopClient? For(string login, string? seasonVersion = null, int? seasonBuild = null)
	{
		LauncherHost host = HostRuntime.Host;
		BackendEndpoint endpoint = host.Backend.Endpoint;
		if ((object)endpoint == null || login.Length == 0)
		{
			return null;
		}
		BuildSettings buildSettings = host.Settings.FindSelectedBuild();
		BuildVersion buildVersion = ((buildSettings == null) ? null : BuildVersion.Read(buildSettings.Path));
		return new ShopClient(endpoint, login, (seasonVersion != null) ? ("Release-" + seasonVersion) : (buildVersion?.BranchName ?? ""), seasonBuild ?? buildSettings?.Changelist ?? 0);
	}

	public static async Task<(int Level, int Vbucks)?> CardAsync(string login)
	{
		ShopClient shopClient = For(login);
		if (shopClient == null)
		{
			return null;
		}
		return await shopClient.CardAsync(CancellationToken.None);
	}

	public static async Task<bool> SetStwLockerAsync(string login, bool on)
	{
		ShopClient shopClient = For(login);
		if (shopClient == null)
		{
			return false;
		}
		string value = await shopClient.AccountIdAsync(CancellationToken.None);
		string requestUri = $"http://127.0.0.1:{BackendService.Port}/admin/api/accounts/{value}/locker/{(on ? "stw-heroes" : "stw-heroes-off")}";
		using HttpResponseMessage httpResponseMessage = await Http.PostAsync(requestUri, new StringContent("{}", Encoding.UTF8, "application/json"));
		Log.Write($"Save the World heroes in the locker {(on ? "on" : "off")} for {login}: {(int)httpResponseMessage.StatusCode}");
		return httpResponseMessage.IsSuccessStatusCode;
	}

	public static async Task<(string Title, List<BoardRow> Rows, BoardRow? You)> BoardAsync(string kind, string name)
	{
		string requestUri = $"http://127.0.0.1:{BackendService.Port}/rewyndhq/api/boards?kind={kind}&name={Uri.EscapeDataString(name)}";
		using JsonDocument jsonDocument = JsonDocument.Parse(await Http.GetStringAsync(requestUri));
		List<BoardRow> list = (from row in jsonDocument.RootElement.GetProperty("rows").EnumerateArray()
			select new BoardRow(row.GetProperty("rank").GetInt32(), row.GetProperty("name").GetString() ?? "", (int)row.GetProperty("points").GetDouble(), row.GetProperty("you").GetBoolean())).ToList();
		return (Title: jsonDocument.RootElement.GetProperty("title").GetString() ?? "", Rows: list, You: list.FirstOrDefault((BoardRow row) => row.You));
	}

	public static async Task<string> ChosenStwHeroAsync(string name)
	{
		try
		{
			string requestUri = $"http://127.0.0.1:{BackendService.Port}/rewyndhq/api/stw-hero/player?name={Uri.EscapeDataString(name)}";
			using JsonDocument jsonDocument = JsonDocument.Parse(await Http.GetStringAsync(requestUri));
			JsonElement value;
			return jsonDocument.RootElement.TryGetProperty("hero", out value) ? (value.GetString() ?? "") : "";
		}
		catch (Exception)
		{
			return "";
		}
	}

	public static async Task<byte[]?> GameSettingsAsync(string login)
	{
		try
		{
			ShopClient shopClient = For(login);
			return (shopClient == null) ? null : (await shopClient.GameSettingsAsync(CancellationToken.None));
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException || ex is ShopException || ex is InvalidOperationException) ? true : false)
		{
			return null;
		}
	}

	public static async Task<(List<string> Items, string? Outfit)?> OwnedSkinsAsync(string login)
	{
		for (int attempt = 0; attempt < 3; attempt++)
		{
			if (attempt > 0)
			{
				await Task.Delay(400 * attempt);
			}
			try
			{
				ShopClient shopClient = For(login);
				if (shopClient == null)
				{
					continue;
				}
				using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5L));
				string value = await shopClient.AccountIdAsync(timeout.Token);
				using HttpResponseMessage response = await Http.GetAsync($"http://127.0.0.1:{BackendService.Port}/admin/api/accounts/{value}/locker/owned", timeout.Token);
				response.EnsureSuccessStatusCode();
				JsonNode jsonNode = JsonNode.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
				if (!(jsonNode?["skins"] is JsonArray source))
				{
					continue;
				}
				return ((from n in source
					select n?.GetValue<string>() ?? "" into s
					where s.Length > 0
					select s).ToList(), jsonNode["outfit"]?.GetValue<string>());
			}
			catch (Exception ex) when ((ex is HttpRequestException || ex is OperationCanceledException || ex is JsonException || ex is InvalidOperationException) ? true : false)
			{
				Log.Write($"friends: locker read attempt {attempt + 1} failed ({ex.GetType().Name})");
			}
		}
		return null;
	}

	public static async Task SetDefaultSkinsAsync(string login, bool on)
	{
		string value = await (For(login) ?? throw new InvalidOperationException("No local profile available.")).AccountIdAsync(CancellationToken.None);
		string requestUri = $"http://127.0.0.1:{BackendService.Port}/admin/api/accounts/{value}/locker/defaults-{(on ? "on" : "off")}";
		using HttpResponseMessage httpResponseMessage = await Http.PostAsync(requestUri, new StringContent("{}", Encoding.UTF8, "application/json"));
		httpResponseMessage.EnsureSuccessStatusCode();
	}

	public static async Task SetFullLockerAsync(string login, bool on, bool keepLevel = false)
	{
		ShopClient shopClient = For(login);
		if (shopClient == null)
		{
			return;
		}
		string value = await shopClient.AccountIdAsync(CancellationToken.None);
		string requestUri = $"http://127.0.0.1:{BackendService.Port}/admin/api/accounts/{value}/locker/{(on ? "grant-all" : "remove-granted")}";
		using HttpResponseMessage httpResponseMessage = await Http.PostAsync(requestUri, new StringContent((on & keepLevel) ? "{\"keepLevel\":true}" : "{}", Encoding.UTF8, "application/json"));
		Log.Write($"full locker {((!on) ? "off" : (keepLevel ? "on, own level" : "on"))} for {login}: {(int)httpResponseMessage.StatusCode}");
		httpResponseMessage.EnsureSuccessStatusCode();
	}

	public static async Task SetCustomPakAsync(string login, string pack, bool on, string devGrant)
	{
		string value = await (For(login) ?? throw new InvalidOperationException("No local profile available.")).AccountIdAsync(CancellationToken.None);
		string requestUri = $"http://127.0.0.1:{BackendService.Port}/admin/api/accounts/{value}/locker/{(on ? ("custom/" + pack) : "custom-off")}";
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, requestUri)
		{
			Content = new StringContent("{}", Encoding.UTF8, "application/json")
		};
		request.Headers.Add("x-rewyndhq-grant", devGrant);
		using HttpResponseMessage httpResponseMessage = await Http.SendAsync(request);
		Log.Write($"custom pak {pack} {(on ? "on" : "off")} for {login}: {(int)httpResponseMessage.StatusCode}");
		httpResponseMessage.EnsureSuccessStatusCode();
	}

	public static async Task SetSkinPackAsync(string login, string pack, bool on)
	{
		string value = await (For(login) ?? throw new InvalidOperationException("No local profile available.")).AccountIdAsync(CancellationToken.None);
		string requestUri = $"http://127.0.0.1:{BackendService.Port}/admin/api/accounts/{value}/locker/pack/{pack}{(on ? "" : "/off")}";
		using HttpResponseMessage httpResponseMessage = await Http.PostAsync(requestUri, new StringContent("{}", Encoding.UTF8, "application/json"));
		Log.Write($"skin pack {pack} {(on ? "on" : "off")}: {(int)httpResponseMessage.StatusCode}");
		httpResponseMessage.EnsureSuccessStatusCode();
	}

	public static async Task<int> GiveTesterFoundersAsync(string login, string testerGrant)
	{
		string value = await (For(login) ?? throw new InvalidOperationException("No local profile available.")).AccountIdAsync(CancellationToken.None);
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{BackendService.Port}/admin/api/accounts/{value}/founders/tester")
		{
			Content = new StringContent("{}", Encoding.UTF8, "application/json")
		};
		request.Headers.Add("x-rewyndhq-grant", testerGrant);
		using HttpResponseMessage response = await Http.SendAsync(request);
		Log.Write($"tester founders for {login}: {(int)response.StatusCode}");
		response.EnsureSuccessStatusCode();
		using JsonDocument jsonDocument = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
		return jsonDocument.RootElement.GetProperty("testerFounders").GetProperty("added").GetInt32();
	}

	private static Task<HttpResponseMessage> StaffVbucksAsync(string login, string what, string body, string grant)
	{
		return StaffAsync(login, "vbucks/" + what, body, grant);
	}

	private static async Task<HttpResponseMessage> StaffAsync(string login, string what, string body, string grant)
	{
		string value = await (For(login) ?? throw new InvalidOperationException("No local profile available.")).AccountIdAsync(CancellationToken.None);
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{BackendService.Port}/admin/api/accounts/{value}/{what}")
		{
			Content = new StringContent(body, Encoding.UTF8, "application/json")
		};
		request.Headers.Add("x-rewyndhq-grant", grant);
		return await Http.SendAsync(request);
	}

	public static async Task<(int Held, string? Error)> GiveVbucksAsync(string login, int amount, string grant)
	{
		using HttpResponseMessage response = await StaffVbucksAsync(login, "give", $"{{\"amount\":{amount}}}", grant);
		Log.Write($"free V-Bucks for {login}: {(int)response.StatusCode}");
		JsonNode answer = null;
		try
		{
			answer = JsonNode.Parse(await response.Content.ReadAsStringAsync());
		}
		catch (JsonException)
		{
		}
		if (response.IsSuccessStatusCode)
		{
			return (Held: (answer?["vbucks"]?.GetValue<int>()).GetValueOrDefault(), Error: null);
		}
		return (Held: 0, Error: (response.StatusCode == HttpStatusCode.NotFound) ? "This launcher couldn't confirm who you are. If you built it yourself, build it again while online." : (answer?["errorMessage"]?.GetValue<string>() ?? answer?["error"]?.GetValue<string>() ?? "They couldn't be added. Try again."));
	}

	public static async Task<(StaffLevels? Levels, string? Error)> LevelsAsync(string login, string? kind, int level, string grant)
	{
		using HttpResponseMessage response = await StaffAsync(login, (kind == null) ? "levels/own" : "levels/give", (kind == null) ? "{}" : JsonSerializer.Serialize(new { kind, level }), grant);
		if (kind != null)
		{
			Log.Write($"levels for {login}: {kind} {level}: {(int)response.StatusCode}");
		}
		JsonNode answer = null;
		try
		{
			answer = JsonNode.Parse(await response.Content.ReadAsStringAsync());
		}
		catch (JsonException)
		{
		}
		JsonNode own;
		if (response.IsSuccessStatusCode)
		{
			own = answer?["levels"];
			if (own != null)
			{
				return (Levels: new StaffLevels(Number("season"), Number("level"), Number("maxLevel"), Number("tier"), Number("maxTier"), Number("stw"), Number("maxStw")), Error: null);
			}
		}
		return (Levels: null, Error: (response.StatusCode == HttpStatusCode.NotFound) ? "This launcher couldn't confirm your role. If you built it yourself, build it again while online." : (answer?["errorMessage"]?.GetValue<string>() ?? answer?["error"]?.GetValue<string>() ?? "It couldn't be changed. Try again."));
		int Number(string key)
		{
			return own[key]?.GetValue<int>() ?? 0;
		}
	}

	public static async Task OpenFreeStoreAsync(string login, string grant)
	{
		using HttpResponseMessage httpResponseMessage = await StaffVbucksAsync(login, "store", "{}", grant);
		Log.Write($"free V-Bucks in the Store tab for {login}: {(int)httpResponseMessage.StatusCode}");
	}

	public static async Task GrantAsync(string login, IEnumerable<string> templateIds)
	{
		string[] ids = templateIds.Where((string id) => id.Contains(':')).ToArray();
		if (ids.Length == 0)
		{
			return;
		}
		ShopClient shopClient = For(login);
		if (shopClient == null)
		{
			return;
		}
		string value = await shopClient.AccountIdAsync(CancellationToken.None);
		string url = $"http://127.0.0.1:{BackendService.Port}/admin/api/accounts/{value}/cosmetics/grant";
		string content = JsonSerializer.Serialize(new
		{
			build = "8723043",
			templateIds = ids
		});
		using HttpResponseMessage response = await Http.PostAsync(url, new StringContent(content, Encoding.UTF8, "application/json"));
		if (!response.IsSuccessStatusCode)
		{
			string[] array = ids;
			foreach (string text in array)
			{
				string content2 = JsonSerializer.Serialize(new
				{
					build = "8723043",
					templateIds = new string[1] { text }
				});
				using (await Http.PostAsync(url, new StringContent(content2, Encoding.UTF8, "application/json")))
				{
				}
			}
		}
		Log.Write($"starter pack granted to {login}: {ids.Length} item(s)");
	}
}
