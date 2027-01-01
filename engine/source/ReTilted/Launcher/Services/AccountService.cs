using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace ReTilted.Launcher.Services;

public static class AccountService
{
	public sealed record Result(bool Ok, string? Error = null);

	public const string WorkerBaseUrl = "https://retilted-accounts.yadielnegron250.workers.dev";

	public const string DiscordClientId = "1574212856029646909";

	public const string DiscordGuildId = "1553570901356707951";

	public const string RoleTesterId = "1561525871511081121";

	public const string RoleSupporterId = "1566970717570998282";

	public const string RoleStaffId = "";

	public const string RoleAdminId = "";

	public const string RoleDevId = "";

	private static readonly string File_ = Path.Combine(Paths.Data, "account.json");

	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private static Account? _current;

	private static Account? _localPlayer;

	private static Account? _outageAccount;

	private static Account? _verified;

	public static readonly StarterPack[] Packs = new StarterPack[3]
	{
		new StarterPack("wave", "Wave Pack", "Cool-blue starter: an outfit, a pickaxe and back bling.", new StarterItem[3]
		{
			new StarterItem("Tidewalker", "Outfit", "Rare"),
			new StarterItem("Swell Strike", "Pickaxe", "Rare"),
			new StarterItem("Cryo Cell", "Back Bling", "Rare")
		}),
		new StarterPack("nova", "Nova Pack", "A legendary outfit with a matching pickaxe and glider.", new StarterItem[3]
		{
			new StarterItem("Nova", "Outfit", "Legendary"),
			new StarterItem("Resonator", "Pickaxe", "Epic"),
			new StarterItem("Aurora", "Glider", "Epic")
		}),
		new StarterPack("party", "Party Pack", "Two loud outfits and a bright pickaxe.", new StarterItem[3]
		{
			new StarterItem("Peekaboo", "Outfit", "Epic"),
			new StarterItem("Night Light", "Outfit", "Epic"),
			new StarterItem("Balloon Axe", "Pickaxe", "Rare")
		})
	};

	private static Account? _startupChecked;

	public static bool ServerConfigured => !string.IsNullOrWhiteSpace("https://retilted-accounts.yadielnegron250.workers.dev");

	public static bool PlayingLocally => _localPlayer != null;

	public static Account? Current => _localPlayer ?? _current ?? (_current = Load());

	public static bool ServiceUnavailable
	{
		get
		{
			if (_outageAccount != null)
			{
				return Current == _outageAccount;
			}
			return false;
		}
	}

	public static bool OnlineVerified
	{
		get
		{
			if (SignedIn)
			{
				return Current == _verified;
			}
			return false;
		}
	}

	public static bool DiscordVerified
	{
		get
		{
			if (OnlineVerified)
			{
				return !string.IsNullOrWhiteSpace(Current?.DiscordId);
			}
			return false;
		}
	}

	public static bool AccountVerified
	{
		get
		{
			if (!DiscordVerified)
			{
				if (OnlineVerified)
				{
					return Current?.Provider == "local";
				}
				return false;
			}
			return true;
		}
	}

	public static bool CanPlayLocally
	{
		get
		{
			if (ServiceUnavailable && SignedIn)
			{
				Account current = Current;
				if (current != null)
				{
					string localReceipt = current.LocalReceipt;
					if (localReceipt != null && localReceipt.Length > 0)
					{
						string id = current.Id;
						if (id != null && id.Length > 0 && (!string.IsNullOrEmpty(current.DiscordId) || !(current.Provider != "local")))
						{
							try
							{
								return CryptographicOperations.FixedTimeEquals(Binding(current), ProtectedData.Unprotect(Convert.FromBase64String(localReceipt), null, DataProtectionScope.CurrentUser));
							}
							catch (Exception ex) when ((ex is CryptographicException || ex is FormatException) ? true : false)
							{
								return false;
							}
						}
					}
				}
			}
			return false;
		}
	}

	public static bool NeedsStarterPack
	{
		get
		{
			if (!PlayingLocally)
			{
				Account current = Current;
				if (current != null)
				{
					return current.StarterPackId == null;
				}
				return false;
			}
			return false;
		}
	}

	public static bool SignedIn
	{
		get
		{
			Account current = Current;
			if (current != null)
			{
				string sessionToken = current.SessionToken;
				if (sessionToken != null && sessionToken.Length > 0)
				{
					return !current.Banned;
				}
			}
			return false;
		}
	}

	private static byte[] Binding(Account a)
	{
		return SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new string[4] { "RewyndHQ.Local.v1", a.Id, a.DiscordId, a.SessionToken })));
	}

	private static void SaveVerified(Account a)
	{
		_outageAccount = null;
		_verified = a;
		a.LocalReceipt = null;
		if (!a.Banned && a.Id.Length > 0 && a.SessionToken.Length > 0 && (!string.IsNullOrWhiteSpace(a.DiscordId) || a.Provider == "local"))
		{
			try
			{
				a.LocalReceipt = Convert.ToBase64String(ProtectedData.Protect(Binding(a), null, DataProtectionScope.CurrentUser));
			}
			catch (CryptographicException)
			{
				Log.Write("Could not protect local play verification.");
			}
		}
		Save(a);
	}

	public static string LocalName(Settings settings)
	{
		string valueOrDefault = settings.PlayerNames.GetValueOrDefault(settings.ProfileKey);
		if (Names.IsValid(valueOrDefault ?? ""))
		{
			return valueOrDefault;
		}
		if (Names.IsValid(settings.PlayerName))
		{
			return settings.PlayerName;
		}
		if (Names.IsValid(settings.AccountName))
		{
			return settings.AccountName;
		}
		Account current = Current;
		if (current == null || !(current.Id == settings.ActiveUserId) || !Names.IsValid(current.DisplayName))
		{
			return "";
		}
		return current.DisplayName;
	}

	public static string? OpenLocalPlayer(Settings settings, string? requested = null)
	{
		if (!CanPlayLocally || Current?.Id != settings.ActiveUserId || settings.FriendAddress.Length > 0)
		{
			return "Local play is unavailable for this launcher or account.";
		}
		string name = LocalName(settings);
		if (name.Length == 0)
		{
			name = requested?.Trim() ?? "";
		}
		string text = NameFilter.Problem(name);
		if (text != null)
		{
			return text;
		}
		if (settings.PlayerNames.Any((KeyValuePair<string, string> p) => p.Key != settings.ProfileKey && string.Equals(p.Value, name, StringComparison.OrdinalIgnoreCase)))
		{
			return "That name belongs to a different player on this PC.";
		}
		string activeUserId = settings.ActiveUserId;
		_localPlayer = new Account
		{
			Id = activeUserId,
			DisplayName = name,
			Provider = "windows"
		};
		settings.ResumeLocalPlayer = false;
		settings.ActiveUserId = activeUserId;
		settings.SelectPlayer(_localPlayer);
		return null;
	}

	public static void LeaveLocalPlayer(Settings settings)
	{
		settings.ResumeLocalPlayer = false;
		settings.Save();
		_localPlayer = null;
	}

	public static StarterPack? PackById(string? id)
	{
		return Packs.FirstOrDefault((StarterPack p) => p.Id == id);
	}

	private static Account? Load()
	{
		try
		{
			if (File.Exists(File_))
			{
				Account account = JsonSerializer.Deserialize<Account>(File.ReadAllText(File_));
				string text = account?.SessionToken;
				if (text != null && text.Length > 0)
				{
					if (text.StartsWith("dpapi:", StringComparison.Ordinal))
					{
						account.SessionToken = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(text.Substring(6)), null, DataProtectionScope.CurrentUser));
					}
					else
					{
						Save(account);
					}
				}
				return account;
			}
		}
		catch (Exception ex)
		{
			Log.Write("account.json unreadable: " + ex.Message);
		}
		return null;
	}

	private static void Save(Account a)
	{
		_current = a;
		try
		{
			string text = File_ + ".tmp";
			JsonObject jsonObject = JsonSerializer.SerializeToNode(a).AsObject();
			if (a.SessionToken.Length > 0)
			{
				jsonObject["SessionToken"] = "dpapi:" + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(a.SessionToken), null, DataProtectionScope.CurrentUser));
			}
			File.WriteAllText(text, jsonObject.ToJsonString(Json));
			File.Move(text, File_, overwrite: true);
		}
		catch (Exception ex)
		{
			Log.Write("account save failed: " + ex.Message);
		}
	}

	private static (string hash, string salt) Hash(string password)
	{
		byte[] bytes = RandomNumberGenerator.GetBytes(16);
		return (hash: Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password, bytes, 120000, HashAlgorithmName.SHA256, 32)), salt: Convert.ToBase64String(bytes));
	}

	private static bool Verify(string password, string hash, string salt)
	{
		try
		{
			return CryptographicOperations.FixedTimeEquals(Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(salt), 120000, HashAlgorithmName.SHA256, 32), Convert.FromBase64String(hash));
		}
		catch
		{
			return false;
		}
	}

	private static Account FromRemote(string token, RemoteAccounts.RemoteAccount r)
	{
		return new Account
		{
			Id = r.Id,
			Email = (r.Email ?? ""),
			DisplayName = r.DisplayName,
			Provider = r.Provider,
			SessionToken = token,
			Entitlement = r.Entitlement,
			EntitlementLabel = r.EntitlementLabel,
			IsTester = r.IsTester,
			Banned = r.Banned,
			StarterPackId = r.StarterPackId,
			Roles = (r.Roles ?? new List<RemoteAccounts.RemoteRole>()).Select((RemoteAccounts.RemoteRole x) => new AccountRole
			{
				Key = x.Key,
				Label = x.Label
			}).ToList(),
			DiscordId = r.DiscordId,
			DiscordName = r.DiscordName,
			DiscordRoles = (r.DiscordRoles ?? new List<string>()),
			RoleSyncError = r.RoleSyncError,
			BanReason = r.BanReason,
			BanUntil = r.BanUntil,
			PendingWarning = r.Warning?.Message,
			Access = r.Access,
			TesterColor = r.TesterColor,
			Invite = r.Invite
		};
	}

	public static async Task<Result> LinkDiscordAsync(CancellationToken cancel = default(CancellationToken))
	{
		Account a = Current;
		if (!ServerConfigured || a == null || string.IsNullOrEmpty(a.SessionToken))
		{
			return new Result(Ok: false, "Sign in first.");
		}
		string text = await RemoteAccounts.LinkNonce(a.SessionToken);
		if (text == null)
		{
			return new Result(Ok: false, "Couldn't start linking. Try again.");
		}
		RemoteAccounts.Outcome outcome = await RemoteAccounts.ProviderLoopback("discord", text, cancel);
		if (!outcome.Ok || outcome.Account == null || outcome.Token == null)
		{
			return new Result(Ok: false, outcome.Error ?? "Discord linking failed.");
		}
		if (outcome.Account.Id != a.Id || string.IsNullOrWhiteSpace(outcome.Account.DiscordId))
		{
			return new Result(Ok: false, "Discord linking failed.");
		}
		SaveVerified(FromRemote(outcome.Token, outcome.Account));
		return new Result(Ok: true);
	}

	public static async Task<Result> CreateWithEmailAsync(string email, string password, string displayName)
	{
		email = (email ?? "").Trim();
		displayName = (displayName ?? "").Trim();
		if (!email.Contains('@'))
		{
			return new Result(Ok: false, "Enter a valid email.");
		}
		if (password == null || password.Length < 8)
		{
			return new Result(Ok: false, "Use at least 8 characters for the password.");
		}
		string text = NameFilter.Problem(displayName);
		if (text != null)
		{
			return new Result(Ok: false, text);
		}
		if (ServerConfigured)
		{
			RemoteAccounts.Outcome outcome = await RemoteAccounts.EmailSignup(email, password, displayName);
			if (outcome.Error == "The accounts server took too long to answer. Try again.")
			{
				outcome = await RemoteAccounts.EmailSignin(email, password);
				if (!outcome.Ok && outcome.Error != "The accounts server took too long to answer. Try again.")
				{
					outcome = await RemoteAccounts.EmailSignup(email, password, displayName);
				}
			}
			if (!outcome.Ok || outcome.Account == null || outcome.Token == null)
			{
				return new Result(Ok: false, outcome.Error ?? "Sign-up failed.");
			}
			SaveVerified(FromRemote(outcome.Token, outcome.Account));
			return new Result(Ok: true);
		}
		var (pwHash, pwSalt) = Hash(password);
		Save(new Account
		{
			DisplayName = displayName,
			Email = email,
			Provider = "local",
			SessionToken = Guid.NewGuid().ToString("N"),
			PwHash = pwHash,
			PwSalt = pwSalt
		});
		return new Result(Ok: true);
	}

	public static async Task<Result> SignInWithEmailAsync(string email, string password)
	{
		email = (email ?? "").Trim();
		if (ServerConfigured)
		{
			RemoteAccounts.Outcome outcome = await RemoteAccounts.EmailSignin(email, password ?? "");
			if (!outcome.Ok || outcome.Account == null || outcome.Token == null)
			{
				return new Result(Ok: false, outcome.Error ?? "Sign-in failed.");
			}
			SaveVerified(FromRemote(outcome.Token, outcome.Account));
			return new Result(Ok: true);
		}
		Account current = Current;
		if (current == null || current.Provider != "local" || !string.Equals(current.Email, email, StringComparison.OrdinalIgnoreCase))
		{
			return new Result(Ok: false, "No account for that email on this PC yet. Create one.");
		}
		if (!Verify(password ?? "", current.PwHash, current.PwSalt))
		{
			return new Result(Ok: false, "Wrong password.");
		}
		current.SessionToken = Guid.NewGuid().ToString("N");
		Save(current);
		return new Result(Ok: true);
	}

	public static async Task<Result> SignInWithProviderAsync(string provider, CancellationToken cancel = default(CancellationToken))
	{
		if (!ServerConfigured)
		{
			return new Result(Ok: false, provider + " sign-in needs the accounts server. Use email for now.");
		}
		string text = provider.ToLowerInvariant();
		if (text != "discord")
		{
			return new Result(Ok: false, "Use Discord or email to sign in.");
		}
		RemoteAccounts.Outcome outcome = await RemoteAccounts.ProviderLoopback(text, null, cancel);
		if (!outcome.Ok || outcome.Account == null || outcome.Token == null)
		{
			return new Result(Ok: false, outcome.Error ?? (provider + " sign-in failed."));
		}
		SaveVerified(FromRemote(outcome.Token, outcome.Account));
		return new Result(Ok: true);
	}

	public static bool ConsumeStartupCheck()
	{
		Account startupChecked = _startupChecked;
		_startupChecked = null;
		if (startupChecked != null && startupChecked == Current)
		{
			return SignedIn;
		}
		return false;
	}

	public static async Task<bool> ValidateAsync()
	{
		Account a = Current;
		if (PlayingLocally)
		{
			return false;
		}
		if (a == null || string.IsNullOrEmpty(a.SessionToken))
		{
			return false;
		}
		if (!ServerConfigured)
		{
			return a.SessionToken.Length > 0 && !a.Banned;
		}
		RemoteAccounts.Outcome o = await RemoteAccounts.Validate(a.SessionToken);
		if (Current != a || string.IsNullOrEmpty(a.SessionToken))
		{
			return SignedIn;
		}
		return ApplyValidation(a, o);
	}

	private static bool ApplyValidation(Account a, RemoteAccounts.Outcome o)
	{
		_outageAccount = null;
		_verified = null;
		if (o.Error == "banned")
		{
			a.LocalReceipt = null;
			a.Banned = true;
			Save(a);
			return false;
		}
		if (o.Ok && o.Account != null)
		{
			SaveVerified(FromRemote(a.SessionToken, o.Account));
			return !o.Account.Banned;
		}
		if (o.Error == "offline")
		{
			_outageAccount = a;
			return false;
		}
		if (o.Error != "invalid")
		{
			return false;
		}
		a.SessionToken = "";
		a.LocalReceipt = null;
		_outageAccount = null;
		Save(a);
		return false;
	}

	public static bool ValidateBlocking()
	{
		try
		{
			bool result = Task.Run((Func<Task<bool>?>)ValidateAsync).GetAwaiter().GetResult();
			if (result)
			{
				_startupChecked = Current;
			}
			return result;
		}
		catch
		{
			return false;
		}
	}

	public static async Task SetStarterPackAsync(string packId)
	{
		Account current = Current;
		if (current != null)
		{
			current.StarterPackId = packId;
			Save(current);
			if (ServerConfigured && !string.IsNullOrEmpty(current.SessionToken))
			{
				await RemoteAccounts.SetStarterPack(current.SessionToken, packId);
			}
		}
	}

	public static void SignOut()
	{
		if (PlayingLocally)
		{
			return;
		}
		Account current = Current;
		if (current != null)
		{
			string sessionToken = current.SessionToken;
			current.SessionToken = "";
			current.LocalReceipt = null;
			_outageAccount = null;
			Save(current);
			if (ServerConfigured && !string.IsNullOrEmpty(sessionToken))
			{
				RemoteAccounts.Signout(sessionToken);
			}
		}
	}
}
