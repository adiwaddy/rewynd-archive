using System;
using System.CodeDom.Compiler;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;
using System.Threading;
using System.Threading.Tasks;
using ReTilted.Hosting.Backend;

namespace ReTilted.Launcher.Services;

public sealed class ShopClient
{
	public sealed record Prize(string Key, string Name, string Type, string Rarity, int Price, int Chance, string[] Items);

	public sealed record GameState(int Vbucks, int[] Stakes, int[] BallCounts, Dictionary<string, double[]> PegPays, int SpinCost, int MaxPrizes, int[] RouletteChips, int RouletteMost, Prize[] Prizes);

	public sealed record RouletteWin(string On, int Pays);

	public sealed record RouletteResult(int Number, RouletteWin[] Won, int Stake, int Pays, int Vbucks);

	public sealed record PegBall(int[] Path, int Slot, double Multiplier, int Pays);

	public sealed record PegResult(PegBall[] Balls, int Stake, int Pays, int Vbucks);

	public sealed record SpinResult(string? Won, string? Name, int Stake, int Vbucks);

	public sealed record KillEffect(int Id, string Name, string Rarity, string About, int Price, bool Owned);

	public sealed record EffectState(int Vbucks, int On, KillEffect[] Effects);

	public sealed record LockerItem(string Id, string Name, string Type, string Rarity, bool Hidden);

	private sealed record LockerState(LockerItem[] Items);

	private sealed record CosmeticInfo(string Name, string Type, string Rarity, string Image);

	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(20L)
	};

	private static readonly ConcurrentDictionary<string, CosmeticInfo> Cosmetics = new ConcurrentDictionary<string, CosmeticInfo>(StringComparer.OrdinalIgnoreCase);

	private readonly BackendEndpoint _backend;

	private readonly string _login;

	private readonly string _userAgent;

	private string? _token;

	private string _currencyProfile = "common_core";

	private string? _accountId;

	private static readonly JsonSerializerOptions GameJson = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	private const string Games = "/rewyndhq/api/minigames";

	public ShopClient(BackendEndpoint backend, string login, string branch, int changelist)
	{
		_backend = backend;
		_login = login;
		branch = branch.Replace("++Fortnite+", "", StringComparison.OrdinalIgnoreCase);
		_userAgent = $"Fortnite/++Fortnite+{((branch.Length > 0) ? branch : "Release-Cert")}-CL-{changelist} Windows/10.0.19045.1.256.64bit";
	}

	public async Task<ShopState> LoadAsync(CancellationToken cancellation)
	{
		await SignInAsync(cancellation);
		using JsonDocument catalogDocument = JsonDocument.Parse(await SendAsync(HttpMethod.Get, "/fortnite/api/storefront/v2/catalog", null, cancellation));
		HashSet<string> owned = await OwnedAsync(cancellation);
		int vbucks = await VbucksAsync(cancellation);
		List<(string OfferId, string Section, string TemplateId, int Price, string? PackTitle, string[] Grants)> offers = new List<(string, string, string, int, string, string[])>();
		List<VbucksPack> packs = new List<VbucksPack>();
		foreach (JsonElement item in catalogDocument.RootElement.GetProperty("storefronts").EnumerateArray())
		{
			string text = (item.GetProperty("name").GetString() ?? "") switch
			{
				"BRWeeklyStorefront" => "Featured", 
				"BRDailyStorefront" => "Daily", 
				"BRStarterKits" => "Packs", 
				"CurrencyStorefront" => "V-Bucks", 
				_ => null, 
			};
			if (text == null)
			{
				continue;
			}
			foreach (JsonElement item2 in item.GetProperty("catalogEntries").EnumerateArray())
			{
				string text2 = item2.GetProperty("offerId").GetString() ?? "";
				if (text == "V-Bucks")
				{
					Match match = MtxAmount().Match(text2);
					if (match != null && match.Success && item2.TryGetProperty("appStoreId", out var value) && value.GetArrayLength() > 1)
					{
						packs.Add(new VbucksPack(text2, item2.TryGetProperty("title", out var value2) ? (value2.GetString() ?? "") : "", int.Parse(match.Groups[1].Value), value[1].GetString() ?? ""));
					}
					continue;
				}
				JsonElement jsonElement = item2.GetProperty("itemGrants").EnumerateArray().FirstOrDefault();
				JsonElement jsonElement2 = item2.GetProperty("prices").EnumerateArray().FirstOrDefault();
				if (jsonElement.ValueKind == JsonValueKind.Object && jsonElement2.ValueKind == JsonValueKind.Object && !(jsonElement2.GetProperty("currencyType").GetString() != "MtxCurrency"))
				{
					bool flag = text2.StartsWith("rewyndfn_starter_br_", StringComparison.Ordinal) || text2.StartsWith("rewyndfn_bundle_br_", StringComparison.Ordinal);
					string[] array = (from g in item2.GetProperty("itemGrants").EnumerateArray()
						select g.GetProperty("templateId").GetString() ?? "").ToArray();
					offers.Add((text2, flag ? "Packs" : text, array[0], jsonElement2.GetProperty("finalPrice").GetInt32(), (flag && item2.TryGetProperty("title", out var value3)) ? value3.GetString() : null, array));
				}
			}
		}
		CosmeticInfo[] infos = await Task.WhenAll(offers.Select(((string OfferId, string Section, string TemplateId, int Price, string PackTitle, string[] Grants) offer) => CosmeticAsync(offer.TemplateId, cancellation)));
		JsonElement value4;
		DateTimeOffset value5;
		return new ShopState(offers.Select(((string OfferId, string Section, string TemplateId, int Price, string PackTitle, string[] Grants) offer, int index) => new ShopItem(offer.OfferId, offer.Section, offer.TemplateId, offer.Price, offer.PackTitle ?? infos[index].Name, (offer.PackTitle == null) ? infos[index].Type : $"{offer.Grants.Length} cosmetics", infos[index].Rarity, infos[index].Image, (offer.PackTitle == null) ? owned.Contains(offer.TemplateId) : offer.Grants.Any(owned.Contains))).ToList(), Refreshes: (catalogDocument.RootElement.TryGetProperty("expiration", out value4) && value4.TryGetDateTimeOffset(out value5)) ? new DateTimeOffset?(value5) : ((DateTimeOffset?)null), Packs: packs.OrderBy((VbucksPack pack) => pack.Amount).ToList(), Vbucks: vbucks);
	}

	public async Task<string?> BuyAsync(ShopItem item, CancellationToken cancellation)
	{
		await SignInAsync(cancellation);
		string json = JsonSerializer.Serialize(new
		{
			offerId = item.OfferId,
			purchaseQuantity = 1,
			currency = "MtxCurrency",
			currencySubType = "",
			expectedTotalPrice = item.Price,
			gameContext = ""
		});
		try
		{
			await SendAsync(HttpMethod.Post, $"/fortnite/api/game/v2/profile/{_accountId}/client/PurchaseCatalogEntry?profileId={_currencyProfile}&rvn=-1", json, cancellation);
			return null;
		}
		catch (ShopException ex)
		{
			return ex.Message;
		}
	}

	public async Task<string> AccountIdAsync(CancellationToken cancellation)
	{
		await SignInAsync(cancellation);
		return _accountId;
	}

	public async Task<byte[]?> GameSettingsAsync(CancellationToken cancellation)
	{
		await SignInAsync(cancellation);
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, _backend.Url + "/fortnite/api/cloudstorage/user/" + _accountId + "/ClientSettings.Sav");
		request.Headers.Authorization = new AuthenticationHeaderValue("bearer", _token);
		request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
		using HttpResponseMessage response = await Http.SendAsync(request, cancellation);
		if (!response.IsSuccessStatusCode)
		{
			return null;
		}
		byte[] array = await response.Content.ReadAsByteArrayAsync(cancellation);
		int num = array.Length;
		return (num > 0 && num <= 524288) ? array : null;
	}

	public async Task<GameState> GamesAsync()
	{
		return await GameAsync<GameState>(HttpMethod.Get, "", null);
	}

	public async Task<PegResult> PegAsync(int stake, string risk, int balls)
	{
		return await GameAsync<PegResult>(HttpMethod.Post, "/peg", new { stake, risk, balls });
	}

	public async Task<SpinResult> SpinAsync(IEnumerable<string> prizes)
	{
		return await GameAsync<SpinResult>(HttpMethod.Post, "/wheel", new { prizes });
	}

	public async Task<RouletteResult> RouletteAsync(IEnumerable<(string On, int Amount)> bets)
	{
		return await GameAsync<RouletteResult>(HttpMethod.Post, "/roulette", new
		{
			bets = bets.Select(((string On, int Amount) bet) => new
			{
				on = bet.On,
				amount = bet.Amount
			})
		});
	}

	private Task<T> GameAsync<T>(HttpMethod method, string path, object? body)
	{
		return AskAsync<T>(method, "/rewyndhq/api/minigames" + path, body);
	}

	private async Task<T> AskAsync<T>(HttpMethod method, string path, object? body)
	{
		await SignInAsync(CancellationToken.None);
		T val = JsonSerializer.Deserialize<T>(await SendAsync(method, path, (body == null) ? null : JsonSerializer.Serialize(body), CancellationToken.None), GameJson);
		if (val == null)
		{
			throw new ShopException("The backend's answer couldn't be read.");
		}
		return val;
	}

	public async Task<EffectState> EffectsAsync()
	{
		return await AskAsync<EffectState>(HttpMethod.Get, "/rewyndhq/api/killeffects", null);
	}

	public async Task<EffectState> BuyEffectAsync(int id)
	{
		return await AskAsync<EffectState>(HttpMethod.Post, "/rewyndhq/api/killeffects/buy", new { id });
	}

	public async Task<EffectState> WearEffectAsync(int id)
	{
		return await AskAsync<EffectState>(HttpMethod.Post, "/rewyndhq/api/killeffects/wear", new { id });
	}

	public async Task<LockerItem[]> LockerAsync()
	{
		return (await AskAsync<LockerState>(HttpMethod.Get, "/rewyndhq/api/mylocker", null)).Items;
	}

	public async Task HideAsync(string[] ids, bool hidden)
	{
		await AskAsync<LockerState>(HttpMethod.Post, "/rewyndhq/api/mylocker", new { ids, hidden });
	}

	public static async Task<string> PictureAsync(string templateId)
	{
		return (await CosmeticAsync(templateId, CancellationToken.None)).Image;
	}

	public async Task<(int Level, int Vbucks)> CardAsync(CancellationToken cancellation)
	{
		await SignInAsync(cancellation);
		using JsonDocument document = JsonDocument.Parse(await SendAsync(HttpMethod.Post, "/fortnite/api/game/v2/profile/" + _accountId + "/client/QueryProfile?profileId=athena&rvn=-1", "{}", cancellation));
		int num = 1;
		foreach (JsonElement item2 in document.RootElement.GetProperty("profileChanges").EnumerateArray())
		{
			if (item2.TryGetProperty("profile", out var value) && value.TryGetProperty("stats", out var value2) && value2.TryGetProperty("attributes", out var value3) && value3.TryGetProperty("level", out var value4) && value4.TryGetInt32(out var value5))
			{
				num = Math.Max(1, value5);
			}
		}
		int item = num;
		return (Level: item, Vbucks: await VbucksAsync(cancellation));
	}

	private async Task SignInAsync(CancellationToken cancellation)
	{
		if (_token != null)
		{
			return;
		}
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, _backend.Url + "/account/api/oauth/token")
		{
			Content = new FormUrlEncodedContent(new Dictionary<string, string>
			{
				["grant_type"] = "password",
				["username"] = _login,
				["password"] = "RewyndFN"
			})
		};
		request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("ec684b8caddf4013849166972d1ca549:e1f31c211f28413186262d37a13fc1d0")));
		request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
		string current = HardwareId.Current;
		if (current != null)
		{
			request.Headers.TryAddWithoutValidation("X-RewyndHQ-Hardware-Id", current);
		}
		using HttpResponseMessage response = await Http.SendAsync(request, cancellation);
		string text = await response.Content.ReadAsStringAsync(cancellation);
		if (!response.IsSuccessStatusCode)
		{
			throw new ShopException(ErrorMessage(text) ?? $"The backend refused the sign-in ({(int)response.StatusCode}).");
		}
		using JsonDocument jsonDocument = JsonDocument.Parse(text);
		_token = jsonDocument.RootElement.GetProperty("access_token").GetString();
		_accountId = jsonDocument.RootElement.GetProperty("account_id").GetString();
	}

	private async Task<HashSet<string>> OwnedAsync(CancellationToken cancellation)
	{
		using JsonDocument document = JsonDocument.Parse(await SendAsync(HttpMethod.Post, "/fortnite/api/game/v2/profile/" + _accountId + "/client/QueryProfile?profileId=athena&rvn=-1", "{}", cancellation));
		HashSet<string> hashSet = new HashSet<string>();
		foreach (string item in from item in Items(document)
			select item.TemplateId)
		{
			hashSet.Add(item);
		}
		return hashSet;
	}

	private async Task<int> VbucksAsync(CancellationToken cancellation)
	{
		string text;
		try
		{
			text = await SendAsync(HttpMethod.Post, $"/fortnite/api/game/v2/profile/{_accountId}/client/QueryProfile?profileId={_currencyProfile}&rvn=-1", "{}", cancellation);
		}
		catch (ShopException) when (_currencyProfile == "common_core")
		{
			_currencyProfile = "profile0";
			text = await SendAsync(HttpMethod.Post, "/fortnite/api/game/v2/profile/" + _accountId + "/client/QueryProfile?profileId=profile0&rvn=-1", "{}", cancellation);
		}
		using JsonDocument document = JsonDocument.Parse(text);
		return (from item in Items(document)
			where item.TemplateId.StartsWith("Currency:Mtx", StringComparison.OrdinalIgnoreCase)
			select item).Sum(((string TemplateId, int Quantity) item) => item.Quantity);
	}

	private static IEnumerable<(string TemplateId, int Quantity)> Items(JsonDocument document)
	{
		foreach (JsonElement item3 in document.RootElement.GetProperty("profileChanges").EnumerateArray())
		{
			if (!item3.TryGetProperty("profile", out var value))
			{
				continue;
			}
			foreach (JsonProperty item4 in value.GetProperty("items").EnumerateObject())
			{
				string item = (item4.Value.TryGetProperty("templateId", out var value2) ? (value2.GetString() ?? "") : "");
				int item2 = ((!item4.Value.TryGetProperty("quantity", out var value3) || value3.ValueKind != JsonValueKind.Number) ? 1 : value3.GetInt32());
				yield return (TemplateId: item, Quantity: item2);
			}
		}
	}

	private async Task<string> SendAsync(HttpMethod method, string path, string? json, CancellationToken cancellation, bool again = false)
	{
		using HttpRequestMessage request = new HttpRequestMessage(method, _backend.Url + path);
		request.Headers.Authorization = new AuthenticationHeaderValue("bearer", _token);
		request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
		if (json != null)
		{
			request.Content = new StringContent(json, Encoding.UTF8, "application/json");
		}
		using HttpResponseMessage response = await Http.SendAsync(request, cancellation);
		string text = await response.Content.ReadAsStringAsync(cancellation);
		if (response.StatusCode == HttpStatusCode.Unauthorized && !again)
		{
			_token = null;
			await SignInAsync(cancellation);
			return await SendAsync(method, path, json, cancellation, again: true);
		}
		if (!response.IsSuccessStatusCode)
		{
			throw new ShopException(ErrorMessage(text) ?? $"The backend answered {(int)response.StatusCode}.");
		}
		return text;
	}

	private static string? ErrorMessage(string text)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(text);
			JsonElement value;
			return jsonDocument.RootElement.TryGetProperty("errorMessage", out value) ? value.GetString() : null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static async Task<CosmeticInfo> CosmeticAsync(string templateId, CancellationToken cancellation)
	{
		string id = (templateId.Contains(':') ? templateId.Substring(templateId.IndexOf(':') + 1) : templateId);
		if (Cosmetics.TryGetValue(id, out CosmeticInfo value))
		{
			return value;
		}
		CosmeticInfo fallback = new CosmeticInfo(Readable(id), TypeOf(templateId), "common", "https://fortnite-api.com/images/cosmetics/br/" + id.ToLowerInvariant() + "/icon.png");
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(await Http.GetStringAsync("https://fortnite-api.com/v2/cosmetics/br/" + Uri.EscapeDataString(id), cancellation));
			JsonElement property = jsonDocument.RootElement.GetProperty("data");
			string image = ((property.GetProperty("images").TryGetProperty("icon", out var value2) && value2.ValueKind == JsonValueKind.String) ? value2.GetString() : fallback.Image);
			CosmeticInfo cosmeticInfo = new CosmeticInfo(property.GetProperty("name").GetString() ?? fallback.Name, property.GetProperty("type").GetProperty("displayValue").GetString() ?? fallback.Type, property.GetProperty("rarity").GetProperty("value").GetString() ?? "common", image);
			Cosmetics[id] = cosmeticInfo;
			return cosmeticInfo;
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException) ? true : false)
		{
			return fallback;
		}
	}

	private static string TypeOf(string templateId)
	{
		return templateId.Split(':')[0] switch
		{
			"AthenaCharacter" => "Outfit", 
			"AthenaBackpack" => "Back Bling", 
			"AthenaPickaxe" => "Pickaxe", 
			"AthenaGlider" => "Glider", 
			"AthenaDance" => "Emote", 
			"AthenaSkyDiveContrail" => "Contrail", 
			"AthenaItemWrap" => "Wrap", 
			"AthenaMusicPack" => "Music", 
			"AthenaLoadingScreen" => "Loading Screen", 
			_ => "Item", 
		};
	}

	private static string Readable(string id)
	{
		return string.Join(' ', from word in id.Split('_').Skip((!id.StartsWith("CID", StringComparison.OrdinalIgnoreCase)) ? 1 : 4)
			select (word.Length <= 0) ? word : (char.ToUpperInvariant(word[0]) + word.Substring(1)));
	}

	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex PurchaseId()
	{
		return _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__PurchaseId_0.Instance;
	}

	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
	private static Regex MtxAmount()
	{
		return _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__MtxAmount_1.Instance;
	}
}
