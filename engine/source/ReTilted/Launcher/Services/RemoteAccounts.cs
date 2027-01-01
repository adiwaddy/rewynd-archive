using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using ReTilted.Hosting.Backend;

namespace ReTilted.Launcher.Services;

public static class RemoteAccounts
{
	private sealed class QuotaHandler : DelegatingHandler
	{
		private long _until;

		public QuotaHandler(HttpMessageHandler inner)
			: base(inner)
		{
		}

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
		{
			bool value;
			switch (request.RequestUri?.AbsolutePath)
			{
			case "/presence":
			case "/friends":
			case "/profiles":
			case "/career":
				value = true;
				break;
			default:
				value = false;
				break;
			}
			if (value && !request.Options.TryGetValue(PlayCheck, out value) && Environment.TickCount64 < Interlocked.Read(in _until))
			{
				throw new HttpRequestException("Account sync paused during Cloudflare quota outage.");
			}
			HttpResponseMessage response = await base.SendAsync(request, cancel);
			if (response.IsSuccessStatusCode)
			{
				Interlocked.Exchange(ref _until, 0L);
			}
			else if (response.Content.Headers.ContentType?.MediaType == "text/html")
			{
				string text;
				try
				{
					text = await response.Content.ReadAsStringAsync(cancel);
				}
				catch
				{
					response.Dispose();
					throw;
				}
				if (text.Contains("1027") && text.Contains("Cloudflare", StringComparison.OrdinalIgnoreCase))
				{
					long num = (long)Math.Clamp((DateTime.UtcNow.Date.AddDays(1.0) - DateTime.UtcNow).TotalMilliseconds, 1000.0, 600000.0) + Random.Shared.Next(30000);
					Interlocked.Exchange(ref _until, Environment.TickCount64 + num);
					Log.Write($"Cloudflare 1027. Pausing background sync for {num / 1000}s.");
				}
			}
			return response;
		}
	}

	public sealed class RemoteRole
	{
		public string Key { get; set; } = "";

		public string Label { get; set; } = "";
	}

	public sealed class RemoteAccount
	{
		public string Id { get; set; } = "";

		public string? Email { get; set; }

		public string DisplayName { get; set; } = "";

		public string Provider { get; set; } = "local";

		public string Entitlement { get; set; } = "public";

		public string EntitlementLabel { get; set; } = "Public Release";

		public bool IsTester { get; set; }

		public bool Banned { get; set; }

		public string? StarterPackId { get; set; }

		public List<RemoteRole> Roles { get; set; } = new List<RemoteRole>();

		public string? DiscordId { get; set; }

		public string? DiscordName { get; set; }

		public List<string> DiscordRoles { get; set; } = new List<string>();

		public string? RoleSyncError { get; set; }

		public string? BanReason { get; set; }

		public long? BanUntil { get; set; }

		public Warning? Warning { get; set; }

		public LauncherRoles? Access { get; set; }

		public string? TesterColor { get; set; }

		public string? Invite { get; set; }
	}

	public sealed class LauncherRoles
	{
		public bool Owner { get; set; }

		public bool Dev { get; set; }

		public bool Tester { get; set; }

		public bool Admin { get; set; }

		public bool Zapatron { get; set; }
	}

	public sealed class Warning
	{
		public string Message { get; set; } = "";

		public long? At { get; set; }
	}

	public sealed class DevUser
	{
		public string Id { get; set; } = "";

		public string DisplayName { get; set; } = "";

		public string? Email { get; set; }

		public bool PcOnRecord { get; set; }

		public bool HardwareBanned { get; set; }

		public bool SameDiscordAsMe { get; set; }

		public string Provider { get; set; } = "local";

		public string? DiscordId { get; set; }

		public string? DiscordName { get; set; }

		public string Entitlement { get; set; } = "public";

		public string EntitlementLabel { get; set; } = "Public Release";

		public List<string> DiscordRoles { get; set; } = new List<string>();

		public bool Banned { get; set; }

		public bool HasStarterPack { get; set; }

		public long? CreatedAt { get; set; }

		public long? LastSeen { get; set; }

		public string? BanReason { get; set; }

		public long? BanUntil { get; set; }

		public string? Warning { get; set; }

		public bool WarningSeen { get; set; }
	}

	private sealed class DevUsersResponse
	{
		public List<DevUser>? Users { get; set; }

		public string? Next { get; set; }

		public string? Error { get; set; }
	}

	private sealed class NonceResponse
	{
		public string? Nonce { get; set; }

		public string? Error { get; set; }
	}

	private sealed class UnbanAllResponse
	{
		public bool Ok { get; set; }

		public int Accounts { get; set; }

		public int Identifiers { get; set; }

		public string? Error { get; set; }
	}

	public sealed class Friend
	{
		public string Id { get; set; } = "";

		public string DisplayName { get; set; } = "";

		public string Party { get; set; } = "public";

		public string? Icon { get; set; }

		public string? DiscordName { get; set; }

		public string? Role { get; set; }

		public bool Banned { get; set; }

		public long? PlaySeconds { get; set; }

		public Dictionary<string, int>? Stats { get; set; }

		public string Relation { get; set; } = "none";

		public CardInfo? Card { get; set; }

		public SocialLinks? Socials { get; set; }

		public int OddScores { get; set; }
	}

	public sealed class SocialLinks
	{
		public string? Youtube { get; set; }

		public string? Tiktok { get; set; }

		public string? Twitch { get; set; }
	}

	public sealed record SocialsResult(bool Ok, SocialLinks? Socials, string? Error);

	public sealed class CardInfo
	{
		public string? Color { get; set; }

		public string? Banner { get; set; }
	}

	public sealed record CareerPage(List<Friend> Players, bool More);

	private sealed class TesterNamesResponse
	{
		public List<string> Names { get; set; } = new List<string>();
	}

	private sealed class SearchResponse
	{
		public List<Friend> Players { get; set; } = new List<Friend>();
	}

	public sealed class FriendsState
	{
		public Friend? Me { get; set; }

		public List<Friend> Friends { get; set; } = new List<Friend>();

		public List<Friend> Incoming { get; set; } = new List<Friend>();

		public List<Friend> Outgoing { get; set; } = new List<Friend>();

		public List<Friend> Blocked { get; set; } = new List<Friend>();
	}

	private sealed class OkResponse
	{
		public bool Ok { get; set; }

		public string? Result { get; set; }

		public string? Error { get; set; }
	}

	public sealed record CheckedStats(Dictionary<string, int> Stats, long PlaySeconds);

	private sealed class AuthResponse
	{
		public string? Token { get; set; }

		public RemoteAccount? Account { get; set; }

		public string? Error { get; set; }
	}

	public sealed record Outcome(bool Ok, string? Error, string? Token, RemoteAccount? Account);

	private static readonly HttpClient Http = MakeClient();

	public static readonly string DeviceId = ComputeDeviceId();

	private static readonly HttpRequestOptionsKey<bool> PlayCheck = new HttpRequestOptionsKey<bool>("PlayCheck");

	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	public const string TookTooLong = "The accounts server took too long to answer. Try again.";

	private static string Base => "https://retilted-accounts.yadielnegron250.workers.dev".TrimEnd('/');

	public static string? FriendsProblem { get; private set; }

	public static CheckedStats? LastChecked { get; private set; }

	private static HttpClientHandler MakeHandler()
	{
		bool flag = new string[2] { "HTTPS_PROXY", "ALL_PROXY" }.Any((string name) => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name)));
		if (!MachineIdentity.UnderWine || flag)
		{
			return new HttpClientHandler();
		}
		return new HttpClientHandler
		{
			UseProxy = false
		};
	}

	private static HttpClient MakeClient()
	{
		HttpClient httpClient = new HttpClient(new QuotaHandler(MakeHandler()));
		httpClient.Timeout = TimeSpan.FromSeconds(20L);
		httpClient.DefaultRequestHeaders.TryAddWithoutValidation("X-ReTilted-Device", ComputeDeviceId());
		return httpClient;
	}

	private static string ComputeDeviceId()
	{
		try
		{
			string text = MachineIdentity.Read() ?? Environment.MachineName;
			return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("rewyndfn:" + text))).ToLowerInvariant();
		}
		catch
		{
			return "";
		}
	}

	public static async Task<(List<DevUser>? Users, string? Error)> DevUsers(string token, Action<int>? progress = null)
	{
		Dictionary<string, DevUser> all = new Dictionary<string, DevUser>();
		try
		{
			string text = "";
			while (text != null)
			{
				using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, Base + "/dev/users?after=" + Uri.EscapeDataString(text));
				req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
				using HttpResponseMessage resp = await Http.SendAsync(req);
				DevUsersResponse devUsersResponse = JsonSerializer.Deserialize<DevUsersResponse>(await resp.Content.ReadAsStringAsync(), Json);
				if (!resp.IsSuccessStatusCode || devUsersResponse?.Users == null)
				{
					return (Users: null, Error: devUsersResponse?.Error ?? $"Server error ({(int)resp.StatusCode}).");
				}
				int count = all.Count;
				foreach (DevUser user in devUsersResponse.Users)
				{
					all[user.Id] = user;
				}
				progress?.Invoke(all.Count);
				text = ((all.Count > count) ? devUsersResponse.Next : null);
			}
			return (Users: all.Values.ToList(), Error: null);
		}
		catch (Exception ex)
		{
			Log.Write("dev users failed: " + ex.Message);
			return (Users: null, Error: "Can't reach the accounts server.");
		}
	}

	public static async Task<(bool Ok, string? Error)> Moderate(string token, string id, string action, string? message, int days, string[]? only = null)
	{
		_ = 1;
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Base + "/dev/moderate")
			{
				Content = new StringContent(JsonSerializer.Serialize(new { id, action, message, days, only }, Json), Encoding.UTF8, "application/json")
			};
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
			HttpResponseMessage resp = await Http.SendAsync(req);
			OkResponse okResponse = JsonSerializer.Deserialize<OkResponse>(await resp.Content.ReadAsStringAsync(), Json);
			return resp.IsSuccessStatusCode ? (Ok: true, Error: null) : (Ok: false, Error: okResponse?.Error ?? $"Server error ({(int)resp.StatusCode}).");
		}
		catch (Exception ex)
		{
			Log.Write("moderate " + action + " failed: " + ex.Message);
			return (Ok: false, Error: "Can't reach the accounts server.");
		}
	}

	public static async Task<(bool Ok, int Accounts, int Identifiers, string? Error)> UnbanAll(string token)
	{
		_ = 1;
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Base + "/dev/unban-all")
			{
				Content = new StringContent("{}", Encoding.UTF8, "application/json")
			};
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
			HttpResponseMessage resp = await Http.SendAsync(req);
			UnbanAllResponse unbanAllResponse = JsonSerializer.Deserialize<UnbanAllResponse>(await resp.Content.ReadAsStringAsync(), Json);
			return (resp.IsSuccessStatusCode && unbanAllResponse != null) ? (Ok: true, Accounts: unbanAllResponse.Accounts, Identifiers: unbanAllResponse.Identifiers, Error: null) : (Ok: false, Accounts: 0, Identifiers: 0, Error: unbanAllResponse?.Error ?? $"Server error ({(int)resp.StatusCode}).");
		}
		catch (Exception ex)
		{
			Log.Write("unban all failed: " + ex.Message);
			return (Ok: false, Accounts: 0, Identifiers: 0, Error: "Can't reach the accounts server.");
		}
	}

	public static async Task AckWarning(string token)
	{
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Base + "/session/ack-warning")
			{
				Content = new StringContent("{}", Encoding.UTF8, "application/json")
			};
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
			using (await Http.SendAsync(req))
			{
			}
		}
		catch (Exception ex)
		{
			Log.Write("ack warning failed: " + ex.Message);
		}
	}

	public static async Task<JsonObject> ProfileRequest(string token, object data)
	{
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Base + "/profiles")
		{
			Content = new StringContent(JsonSerializer.Serialize(data, Json), Encoding.UTF8, "application/json")
		};
		req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
		using HttpResponseMessage response = await Http.SendAsync(req);
		response.EnsureSuccessStatusCode();
		return JsonNode.Parse(await response.Content.ReadAsStringAsync()).AsObject();
	}

	public static async Task<SocialsResult> SaveSocials(string token, string youtube, string tiktok, string twitch)
	{
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Base + "/socials")
		{
			Content = new StringContent(JsonSerializer.Serialize(new { youtube, tiktok, twitch }), Encoding.UTF8, "application/json")
		};
		req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
		using HttpResponseMessage response = await Http.SendAsync(req);
		string text = await response.Content.ReadAsStringAsync();
		using JsonDocument jsonDocument = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
		JsonElement value;
		if (!response.IsSuccessStatusCode)
		{
			return new SocialsResult(Ok: false, null, jsonDocument.RootElement.TryGetProperty("error", out value) ? value.GetString() : "The account service didn't save your links.");
		}
		SocialLinks socials = (jsonDocument.RootElement.TryGetProperty("socials", out var value2) ? JsonSerializer.Deserialize<SocialLinks>(value2.GetRawText(), Json) : null);
		return new SocialsResult(Ok: true, socials, null);
	}

	public static async Task<CareerPage> GetCareer(string token, string query = "", int offset = 0, string sort = "wins", string id = "")
	{
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, Base + "/career?q=" + Uri.EscapeDataString(query) + "&offset=" + offset + "&sort=" + sort + "&id=" + Uri.EscapeDataString(id));
		req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
		using HttpResponseMessage response = await Http.SendAsync(req);
		response.EnsureSuccessStatusCode();
		return JsonSerializer.Deserialize<CareerPage>(await response.Content.ReadAsStringAsync(), Json) ?? throw new InvalidOperationException("Career unavailable");
	}

	public static async Task<List<string>> TesterNames(string token)
	{
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, Base + "/testers");
		req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
		using HttpResponseMessage response = await Http.SendAsync(req);
		response.EnsureSuccessStatusCode();
		return JsonSerializer.Deserialize<TesterNamesResponse>(await response.Content.ReadAsStringAsync(), Json)?.Names ?? new List<string>();
	}

	public static async Task<(List<Friend>? Players, string? Error)> Search(string token, string query, CancellationToken cancel)
	{
		_ = 1;
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, Base + "/players/search?q=" + Uri.EscapeDataString(query));
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
			HttpResponseMessage resp = await Http.SendAsync(req, cancel);
			string text = await resp.Content.ReadAsStringAsync(cancel);
			if (resp.StatusCode == HttpStatusCode.NotFound)
			{
				return (Players: null, Error: "Player search isn't switched on yet on the accounts server. Run DEPLOY-WORKER.cmd in the RewyndFN folder.");
			}
			if (!resp.IsSuccessStatusCode)
			{
				Log.Write($"search: HTTP {(int)resp.StatusCode} {text.Substring(0, Math.Min(text.Length, 160))}");
				return (Players: null, Error: "Search didn't work. Try again in a moment.");
			}
			return (Players: JsonSerializer.Deserialize<SearchResponse>(text, Json)?.Players ?? new List<Friend>(), Error: null);
		}
		catch (OperationCanceledException) when (cancel.IsCancellationRequested)
		{
			return (Players: null, Error: null);
		}
		catch (Exception ex2)
		{
			Log.Write("search failed: " + ex2.Message);
			return (Players: null, Error: "Can't reach the accounts server.");
		}
	}

	public static async Task<FriendsState?> Friends(string token)
	{
		_ = 2;
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, Base + "/friends");
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
			HttpResponseMessage resp = await Http.SendAsync(req);
			if (!resp.IsSuccessStatusCode)
			{
				string text = await resp.Content.ReadAsStringAsync();
				Log.Write($"friends: HTTP {(int)resp.StatusCode} {text.Substring(0, Math.Min(text.Length, 160))}");
				FriendsProblem = ((resp.StatusCode == HttpStatusCode.NotFound) ? "Friends aren't switched on yet on the accounts server. Run DEPLOY-WORKER.cmd in the RewyndFN folder." : $"The accounts server answered {(int)resp.StatusCode}. Try again in a minute.");
				return null;
			}
			FriendsProblem = null;
			return JsonSerializer.Deserialize<FriendsState>(await resp.Content.ReadAsStringAsync(), Json);
		}
		catch (Exception ex)
		{
			Log.Write("friends failed: " + ex.Message);
			FriendsProblem = "Can't reach the accounts server.";
			return null;
		}
	}

	public static async Task<(bool Ok, string? Message)> FriendAction(string token, string action, object payload)
	{
		_ = 1;
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Base + "/friends/" + action)
			{
				Content = new StringContent(JsonSerializer.Serialize(payload, Json), Encoding.UTF8, "application/json")
			};
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
			HttpResponseMessage resp = await Http.SendAsync(req);
			OkResponse okResponse = JsonSerializer.Deserialize<OkResponse>(await resp.Content.ReadAsStringAsync(), Json);
			return resp.IsSuccessStatusCode ? (Ok: true, Message: okResponse?.Result) : (Ok: false, Message: okResponse?.Error ?? $"Server error ({(int)resp.StatusCode}).");
		}
		catch (Exception ex)
		{
			Log.Write("friend " + action + " failed: " + ex.Message);
			return (Ok: false, Message: "Can't reach the accounts server.");
		}
	}

	public static async Task<bool?> SyncPlayer(string token, string party, string icon, string playerName, long playSeconds, Dictionary<string, int>? stats, bool playCheck, string? cardColor = null, string? cardBanner = null)
	{
		_ = 2;
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Base + "/presence")
			{
				Content = new StringContent(JsonSerializer.Serialize(new
				{
					checkOnly = playCheck,
					party = party,
					icon = icon,
					playerName = playerName,
					playSeconds = playSeconds,
					stats = stats,
					cardColor = (cardColor ?? ""),
					cardBanner = (cardBanner ?? "")
				}, Json), Encoding.UTF8, "application/json")
			};
			if (playCheck)
			{
				req.Options.Set(PlayCheck, value: true);
			}
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
			using HttpResponseMessage response = await Http.SendAsync(req);
			HttpStatusCode statusCode = response.StatusCode;
			if ((statusCode == HttpStatusCode.Unauthorized || statusCode == HttpStatusCode.Forbidden) ? true : false)
			{
				return (Deserialize(await response.Content.ReadAsStringAsync())?.Error != null) ? new bool?(false) : ((bool?)null);
			}
			if (!response.IsSuccessStatusCode)
			{
				return null;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
			if (!jsonDocument.RootElement.TryGetProperty("ok", out var value) || value.ValueKind != JsonValueKind.True)
			{
				return null;
			}
			if (stats != null)
			{
				LastChecked = ((jsonDocument.RootElement.TryGetProperty("stats", out var value2) && value2.ValueKind == JsonValueKind.Object && jsonDocument.RootElement.TryGetProperty("playSeconds", out var value3)) ? new CheckedStats(value2.Deserialize<Dictionary<string, int>>() ?? new Dictionary<string, int>(), value3.GetInt64()) : null);
			}
			return true;
		}
		catch (Exception ex)
		{
			Log.Write("presence failed: " + ex.Message);
			return null;
		}
	}

	public static async Task<string?> LinkNonce(string token)
	{
		_ = 1;
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Base + "/link/nonce")
			{
				Content = new StringContent("{}", Encoding.UTF8, "application/json")
			};
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
			HttpResponseMessage resp = await Http.SendAsync(req);
			NonceResponse nonceResponse = JsonSerializer.Deserialize<NonceResponse>(await resp.Content.ReadAsStringAsync(), Json);
			return (!resp.IsSuccessStatusCode) ? null : nonceResponse?.Nonce;
		}
		catch (Exception ex)
		{
			Log.Write("link nonce failed: " + ex.Message);
			return null;
		}
	}

	public static Task<Outcome> EmailSignup(string email, string pw, string name)
	{
		return Post("/auth/email/signup", new
		{
			email = email,
			password = pw,
			displayName = name
		});
	}

	public static Task<Outcome> EmailSignin(string email, string pw)
	{
		return Post("/auth/email/signin", new
		{
			email = email,
			password = pw
		});
	}

	private static string Unreachable(string what, Exception ex)
	{
		List<string> list = new List<string>();
		for (Exception ex2 = ex; ex2 != null; ex2 = ex2.InnerException)
		{
			list.Add(ex2.GetType().Name + ": " + ex2.Message);
		}
		Log.Write("accounts " + what + " failed: " + string.Join(" <- ", list));
		for (Exception ex3 = ex; ex3 != null; ex3 = ex3.InnerException)
		{
			if (ex3 is AuthenticationException)
			{
				if (!MachineIdentity.UnderWine)
				{
					return "Couldn't make a secure connection. Check your PC's date and time.";
				}
				return "Wine couldn't make a secure connection. Install GnuTLS (32 and 64 bit) or use a newer Wine or Proton runner.";
			}
			if (ex3 is TaskCanceledException)
			{
				return "The accounts server took too long to answer. Try again.";
			}
		}
		return "Can't reach the accounts server. Check your connection.";
	}

	private static string AccountError(HttpResponseMessage response, string text)
	{
		Log.Write($"Account request returned {(int)response.StatusCode}");
		if (text.Contains("1027") && text.Contains("Cloudflare", StringComparison.OrdinalIgnoreCase))
		{
			return "The accounts service reached its daily limit. Updates are still available.";
		}
		string text2 = Deserialize(text)?.Error;
		if (text2 == null)
		{
			if (response.StatusCode != HttpStatusCode.TooManyRequests)
			{
				return "Accounts temporarily unavailable. Try again later.";
			}
			text2 = "Too many requests. Wait a minute before trying again.";
		}
		return text2;
	}

	private static async Task<Outcome> Post(string path, object payload)
	{
		_ = 1;
		try
		{
			StringContent content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
			using HttpResponseMessage resp = await Http.PostAsync(Base + path, content);
			string text = await resp.Content.ReadAsStringAsync();
			if (!resp.IsSuccessStatusCode)
			{
				return new Outcome(Ok: false, AccountError(resp, text), null, null);
			}
			AuthResponse authResponse = Deserialize(text);
			if (!resp.IsSuccessStatusCode || authResponse?.Token == null || authResponse.Account == null)
			{
				return new Outcome(Ok: false, authResponse?.Error ?? $"Server error ({(int)resp.StatusCode}).", null, null);
			}
			return new Outcome(Ok: true, null, authResponse.Token, authResponse.Account);
		}
		catch (Exception ex)
		{
			return new Outcome(Ok: false, Unreachable(path, ex), null, null);
		}
	}

	public static Task<Outcome> Validate(string token)
	{
		return ValidateWith(Http, token);
	}

	private static async Task<Outcome> ValidateWith(HttpClient client, string token)
	{
		_ = 2;
		try
		{
			int attempt = 0;
			while (true)
			{
				using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, Base + "/session/validate"))
				{
					req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
					using HttpResponseMessage resp = await client.SendAsync(req);
					string text = await resp.Content.ReadAsStringAsync();
					AuthResponse authResponse = Deserialize(text);
					if (resp.IsSuccessStatusCode && authResponse?.Account != null)
					{
						return new Outcome(Ok: true, null, token, authResponse.Account);
					}
					if (authResponse == null && text.Contains("1027") && text.Contains("Cloudflare", StringComparison.OrdinalIgnoreCase) && !resp.IsSuccessStatusCode && resp.StatusCode != HttpStatusCode.Unauthorized)
					{
						return new Outcome(Ok: false, "offline", null, null);
					}
					if (resp.StatusCode == HttpStatusCode.Forbidden)
					{
						return new Outcome(Ok: false, "banned", null, authResponse?.Account);
					}
					if (resp.StatusCode == HttpStatusCode.Unauthorized)
					{
						return new Outcome(Ok: false, "invalid", null, null);
					}
					if (resp.StatusCode < HttpStatusCode.InternalServerError && resp.StatusCode != HttpStatusCode.RequestTimeout)
					{
						return new Outcome(Ok: false, "unverified", null, null);
					}
					Log.Write($"Session validation HTTP {(int)resp.StatusCode}, attempt {attempt + 1}");
					bool flag = attempt >= 2;
					if (!flag)
					{
						int statusCode = (int)resp.StatusCode;
						bool flag2 = (uint)(statusCode - 502) <= 2u;
						flag = !flag2;
					}
					if (flag || resp.Headers.RetryAfter != null || text.Contains("1027"))
					{
						return new Outcome(Ok: false, "offline", null, null);
					}
					await Task.Delay((400 << attempt) + Random.Shared.Next(200));
				}
				attempt++;
			}
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is OperationCanceledException || ex is IOException) ? true : false)
		{
			return new Outcome(Ok: false, "offline", null, null);
		}
	}

	public static async Task SetStarterPack(string token, string packId)
	{
		try
		{
			StringContent content = new StringContent(JsonSerializer.Serialize(new { packId }), Encoding.UTF8, "application/json");
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Base + "/starter-pack")
			{
				Content = content
			};
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
			await Http.SendAsync(req);
		}
		catch (Exception ex)
		{
			Log.Write("starter-pack save failed: " + ex.Message);
		}
	}

	public static async Task Signout(string token)
	{
		try
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, Base + "/session/signout");
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
			await Http.SendAsync(req);
		}
		catch
		{
		}
	}

	public static async Task<Outcome> ProviderLoopback(string provider, string? linkNonce = null, CancellationToken cancel = default(CancellationToken))
	{
		if (provider != "discord")
		{
			return new Outcome(Ok: false, "Use Discord or email.", null, null);
		}
		HttpListener listener = null;
		try
		{
			int value = FreeLoopbackPort();
			listener = new HttpListener();
			listener.Prefixes.Add($"http://127.0.0.1:{value}/");
			listener.Start();
			string nonce = Guid.NewGuid().ToString("N");
			Process.Start(new ProcessStartInfo($"{Base}/auth/{provider}/start?port={value}&state={Uri.EscapeDataString(nonce)}" + ((linkNonce != null) ? ("&link=" + Uri.EscapeDataString(linkNonce)) : "") + ((DeviceId.Length > 0) ? ("&device=" + DeviceId) : ""))
			{
				UseShellExecute = true
			});
			using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancel);
			cts.CancelAfter(TimeSpan.FromMinutes(3L));
			Task<HttpListenerContext> ctxTask = listener.GetContextAsync();
			Task task = await Task.WhenAny(ctxTask, Task.Delay(-1, cts.Token));
			if (cancel.IsCancellationRequested)
			{
				return new Outcome(Ok: false, "Sign-in cancelled.", null, null);
			}
			if (task != ctxTask)
			{
				return new Outcome(Ok: false, provider + " sign-in timed out.", null, null);
			}
			HttpListenerContext httpListenerContext = await ctxTask;
			string token = httpListenerContext.Request.QueryString["token"];
			string? text = httpListenerContext.Request.QueryString["state"];
			WriteClose(httpListenerContext.Response);
			if (text != nonce)
			{
				return new Outcome(Ok: false, "Sign-in could not be verified.", null, null);
			}
			if (string.IsNullOrEmpty(token))
			{
				return new Outcome(Ok: false, provider + " sign-in was cancelled.", null, null);
			}
			Outcome outcome = await Validate(token);
			if (!outcome.Ok || outcome.Account == null)
			{
				return new Outcome(Ok: false, (outcome.Error == "banned") ? "This account is banned." : (provider + " sign-in failed."), null, null);
			}
			return new Outcome(Ok: true, null, token, outcome.Account);
		}
		catch (Exception ex)
		{
			Log.Write(provider + " loopback failed: " + ex.Message);
			return new Outcome(Ok: false, provider + " sign-in failed.", null, null);
		}
		finally
		{
			try
			{
				listener?.Stop();
			}
			catch
			{
			}
		}
	}

	private static void WriteClose(HttpListenerResponse resp)
	{
		try
		{
			byte[] bytes = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>RewyndFN</title><body style='background:#0B0B0D;color:#eee;font-family:system-ui;display:grid;place-items:center;height:100vh;margin:0'><div style='text-align:center'><h2 style='font-weight:600'>Signed in</h2><p>You can close this window and return to RewyndFN.</p></div>");
			resp.ContentType = "text/html; charset=utf-8";
			resp.OutputStream.Write(bytes, 0, bytes.Length);
			resp.OutputStream.Close();
		}
		catch
		{
		}
	}

	private static int FreeLoopbackPort()
	{
		TcpListener tcpListener = new TcpListener(IPAddress.Loopback, 0);
		tcpListener.Start();
		int port = ((IPEndPoint)tcpListener.LocalEndpoint).Port;
		tcpListener.Stop();
		return port;
	}

	private static AuthResponse? Deserialize(string text)
	{
		try
		{
			return JsonSerializer.Deserialize<AuthResponse>(text, Json);
		}
		catch
		{
			return null;
		}
	}
}
