using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;

namespace ReTilted.Launcher.Services;

public sealed class Settings
{
	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private static readonly object SaveLock = new object();

	// Keep the host's legacy Builds/SelectedBuild records (and other forward-
	// compatible fields) when the launcher saves its Library/BuildPath view.
	[JsonExtensionData]
	public Dictionary<string, JsonElement>? LegacyData { get; set; }

	public int DownloadLimit { get; set; }

	public string PlayerName { get; set; } = "";

	public string BuildPath { get; set; } = "";

	public List<LibraryBuild> Library { get; set; } = new List<LibraryBuild>();

	public bool CheckoutAsked { get; set; }

	public List<string> UnlinkedBuilds { get; set; } = new List<string>();

	public string BuildsFolder { get; set; } = "";

	public Dictionary<int, string> DownloadRoots { get; set; } = new Dictionary<int, string>();

	public bool ReducedMotion { get; set; }

	public List<string> WheelPrizes { get; set; } = new List<string>();

	public bool GambleSound { get; set; } = true;

	public bool HostServer { get; set; } = true;

	public int BotCount { get; set; } = 50;

	public bool FastRequeue { get; set; }

	public bool FastRequeueDecided { get; set; }

	public bool FastRequeueOptIn { get; set; }

	public List<string> Mods { get; set; } = new List<string>();

	public bool ShowServerWindow { get; set; }

	public bool Windowed { get; set; }

	public string Playlist { get; set; } = "Playlist_DefaultSolo";

	public int BackendPort { get; set; } = 8640;

	public string ExtraClientArgs { get; set; } = "";

	public bool DiscordStatus { get; set; } = true;

	public bool HostForFriends { get; set; }

	public int HostAgreement { get; set; }

	public int JoinAgreement { get; set; }

	public List<string> TrustedExes { get; set; } = new List<string>();

	public DateTime TesterNamesAt { get; set; }

	public string PurchaseSoundFile { get; set; } = "";

	public bool StwHeroesInLocker { get; set; }

	public bool BothAgentStyles { get; set; }

	public List<string> TesterFounders { get; set; } = new List<string>();

	public string FriendName { get; set; } = "";

	public string AccountName { get; set; } = "";

	public bool ResumeLocalPlayer { get; set; }

	public string ActiveUserId { get; set; } = "";

	public Dictionary<string, string> PlayerNames { get; set; } = new Dictionary<string, string>();

	public Dictionary<string, string> LocalAccountIds { get; set; } = new Dictionary<string, string>();

	public Dictionary<string, long> PlaySeconds { get; set; } = new Dictionary<string, long>();

	public Dictionary<string, int> CloudRevision { get; set; } = new Dictionary<string, int>();

	public Dictionary<string, string> SelectedSlots { get; set; } = new Dictionary<string, string>();

	public Dictionary<string, ProfilePrefs> ProfilePrefs { get; set; } = new Dictionary<string, ProfilePrefs>();

	public string PrefsOf { get; set; } = "";

	public List<string> DeletedSlots { get; set; } = new List<string>();

	[JsonIgnore]
	public string ProfileKey => SelectedSlots.GetValueOrDefault(ActiveUserId, ActiveUserId);

	public string FriendAddress { get; set; } = "";

	public bool FriendsFullLocker { get; set; } = true;

	public bool PartyPrivate { get; set; }

	public string? CardColor { get; set; }

	public string? CardBanner { get; set; }

	public string? SocialYoutube { get; set; }

	public string? SocialTiktok { get; set; }

	public string? SocialTwitch { get; set; }

	public bool DefaultSkins { get; set; }

	public bool UnlockAll { get; set; }

	public bool FullLockerKeepLevel { get; set; }

	public bool CrosshairEnabled { get; set; }

	public string CrosshairColor { get; set; } = "#4BE38A";

	public int CrosshairSize { get; set; } = 10;

	public int CrosshairGap { get; set; } = 4;

	public bool CrosshairDot { get; set; } = true;

	public int FrameRateLimit { get; set; } = 60;

	public int Fov { get; set; }

	public int PotatoGraphics { get; set; }

	public bool BubbleBuilds { get; set; }

	public bool BusPaint { get; set; }

	public string BusColor { get; set; } = "FF3D8B";

	public BusDesign? Bus { get; set; }

	public bool BusPaintSpecial { get; set; }

	public Dictionary<string, string> BusKnown { get; set; } = new Dictionary<string, string>();

	public bool VoiceOrders { get; set; }

	public string AspectRatio { get; set; } = "native";

	public bool StretchedApplied { get; set; }

	public bool AutoRun { get; set; }

	public string AutoRunKey { get; set; } = "OemPlus";

	public bool PadFallback { get; set; }

	public bool SprintByDefault { get; set; }

	public bool FirstPerson { get; set; }

	public bool StwVoiceLines { get; set; }

	public string SprintKey { get; set; } = "LeftShift";

	public bool ConfirmRelease { get; set; }

	public string ConfirmKey { get; set; } = "G";

	public bool ResetRelease { get; set; }

	public string ResetKey { get; set; } = "RightMouse";

	public int PadConfirmButton { get; set; }

	public int PadResetButton { get; set; } = 4;

	public bool TurboBuild { get; set; }

	public int TurboBuildMs { get; set; } = 45;

	public bool NoPreEdit { get; set; }

	public string WheelUp { get; set; } = "";

	public string WheelDown { get; set; } = "";

	public string SlotOrder { get; set; } = "00000";

	public string MenuKey { get; set; } = "Insert";

	public bool TiltedMenuOn { get; set; }

	public string EventMenu { get; set; } = "events";

	public string EventMenuKey { get; set; } = "F2";

	public int MatchHour { get; set; } = -1;

	public string AvatarBadge { get; set; } = "initials";

	public string AvatarColor { get; set; } = "#FFC93C";

	public string AvatarIcon { get; set; } = "p01.png";

	public Theme Theme { get; set; } = new Theme();

	public static bool SameRoot(string left, string right)
	{
		return string.Equals(left?.TrimEnd(new char[2] { '\\', '/' }), right?.TrimEnd(new char[2] { '\\', '/' }), StringComparison.OrdinalIgnoreCase);
	}

	public bool IsUnlinked(string path)
	{
		return UnlinkedBuilds.Any((string p) => SameRoot(p, path));
	}

	public void Unlink(LibraryBuild entry, bool deleted = false)
	{
		(List<LibraryBuild>, string, List<string>) tuple = (Library, BuildPath, UnlinkedBuilds);
		Library = Library.Where((LibraryBuild item) => !SameRoot(item.Root, entry.Root)).ToList();
		if (SameRoot(BuildPath, entry.Root))
		{
			BuildPath = "";
		}
		if (deleted)
		{
			UnlinkedBuilds = UnlinkedBuilds.Where((string x) => !SameRoot(x, entry.Root)).ToList();
		}
		else if (!IsUnlinked(entry.Root))
		{
			List<string> unlinkedBuilds = UnlinkedBuilds;
			int num = 1 + unlinkedBuilds.Count;
			List<string> list = new List<string>(num);
			CollectionsMarshal.SetCount(list, num);
			Span<string> span = CollectionsMarshal.AsSpan(list);
			int num2 = 0;
			Span<string> span2 = CollectionsMarshal.AsSpan(unlinkedBuilds);
			span2.CopyTo(span.Slice(num2, span2.Length));
			num2 += span2.Length;
			span[num2] = entry.Root;
			UnlinkedBuilds = list;
		}
		try
		{
			Save();
		}
		catch
		{
			(Library, BuildPath, UnlinkedBuilds) = tuple;
			throw;
		}
	}

	public void UsePrefsOf(string slot)
	{
		if (!(PrefsOf == slot))
		{
			if (PrefsOf.Length > 0 && !DeletedSlots.Contains(PrefsOf))
			{
				ProfilePrefs[PrefsOf] = ReTilted.Launcher.Services.ProfilePrefs.From(this);
			}
			if (ProfilePrefs.Remove(slot, out ProfilePrefs value))
			{
				value?.ApplyTo(this);
			}
			PrefsOf = slot;
		}
	}

	public IEnumerable<string> MyProfiles()
	{
		return PlayerNames.Keys.Where((string k) => k == ActiveUserId || k.StartsWith(ActiveUserId + ":", StringComparison.Ordinal));
	}

	public void SelectPlayer(Account account)
	{
		string slot = SelectedSlots.GetValueOrDefault(account.Id, account.Id);
		if (!slot.StartsWith(account.Id + ":", StringComparison.Ordinal) || !PlayerNames.ContainsKey(slot))
		{
			SelectedSlots[account.Id] = (slot = account.Id);
		}
		string name = PlayerNames.GetValueOrDefault(slot);
		if (name == null && ActiveUserId.Length == 0 && AccountService.SignedIn)
		{
			name = (Names.IsValid(AccountName) ? AccountName : PlayerName);
		}
		if (!Names.IsValid(name))
		{
			name = account.DisplayName;
		}
		if (!Names.IsValid(name) || name.Contains('@') || PlayerNames.Any((KeyValuePair<string, string> p) => p.Key != slot && string.Equals(p.Value, name, StringComparison.OrdinalIgnoreCase)))
		{
			name = "";
		}
		ActiveUserId = account.Id;
		string playerName = (AccountName = name);
		PlayerName = playerName;
		PlayerNames[slot] = name;
		UsePrefsOf(slot);
		Save();
	}

	private static Settings? ReadSettings(string file)
	{
		int num = 1;
		string text;
		while (true)
		{
			try
			{
				if (!File.Exists(file))
				{
					return null;
				}
				text = File.ReadAllText(file);
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? true : false) && num < 8)
			{
				Thread.Sleep(75 * num);
				goto IL_0083;
			}
			catch (Exception ex2)
			{
				Log.Write("Settings unavailable (" + Path.GetFileName(file) + "): " + ex2.Message);
				return null;
			}
			break;
			IL_0083:
			num++;
		}
		try
		{
			return Tidy(Parse(text, file));
		}
		catch (Exception ex3)
		{
			Log.Write("Settings unavailable (" + Path.GetFileName(file) + "): " + ex3.Message);
			return null;
		}
	}

	internal static Settings? Parse(string text, string file = "settings.json")
	{
		try
		{
			Settings? settings = JsonSerializer.Deserialize<Settings>(text);
			if (settings != null && JsonNode.Parse(text) is JsonObject legacy)
			{
				MigrateLegacyBuilds(legacy, settings);
			}
			return settings;
		}
		catch (JsonException)
		{
			if (!(JsonNode.Parse(text) is JsonObject jsonObject))
			{
				throw;
			}
			string[] array = jsonObject.Select((KeyValuePair<string, JsonNode> p) => p.Key).ToArray();
			foreach (string text2 in array)
			{
				try
				{
					JsonSerializer.Deserialize<Settings>(new JsonObject { [text2] = jsonObject[text2]?.DeepClone() }.ToJsonString());
				}
				catch (JsonException ex2)
				{
					Log.Write($"Settings: {text2} in {Path.GetFileName(file)} couldn't be read and is back at its default ({ex2.Message})");
					jsonObject.Remove(text2);
				}
			}
			Settings? settings = JsonSerializer.Deserialize<Settings>(jsonObject.ToJsonString());
			if (settings != null)
			{
				MigrateLegacyBuilds(jsonObject, settings);
			}
			return settings;
		}
	}

	private static void MigrateLegacyBuilds(JsonObject legacy, Settings settings)
	{
		if (!(legacy["Builds"] is JsonArray builds))
		{
			return;
		}
		settings.Library ??= new List<LibraryBuild>();
		string selected = Text(legacy["SelectedBuild"]);
		foreach (JsonNode? node in builds)
		{
			if (node is not JsonObject build)
			{
				continue;
			}
			string root = Text(build["Path"]);
			if (root.Length == 0)
			{
				root = Text(build["ExecutablePath"]);
			}
			root = LegacyRoot(root);
			if (root.Length == 0)
			{
				continue;
			}
			JsonObject? version = build["Version"] as JsonObject;
			int changelist = Number(build["Changelist"] ?? version?["Changelist"]);
			string versionName = Text(build["Version"] ?? version?["Version"]);
			if (versionName.Length == 0)
			{
				versionName = Text(build["Name"]);
			}
			string branch = Text(build["Branch"] ?? version?["Branch"]);
			LibraryBuild? entry = settings.Library.FirstOrDefault((LibraryBuild b) => b != null && SameRoot(b.Root, root));
			if (entry == null)
			{
				settings.Library.Add(entry = new LibraryBuild { Root = root });
			}
			if (entry.Changelist <= 0)
			{
				entry.Changelist = changelist;
			}
			if (entry.Version.Length == 0)
			{
				entry.Version = versionName;
			}
			if (entry.Branch.Length == 0)
			{
				entry.Branch = branch;
			}
			if (settings.BuildPath.Length == 0 && selected.Length > 0 && string.Equals(selected, Text(build["Name"]), StringComparison.OrdinalIgnoreCase))
			{
				settings.BuildPath = entry.Root;
			}
		}
		static string Text(JsonNode? node)
		{
			if (node == null)
			{
				return "";
			}
			try
			{
				return node.GetValue<string>() ?? "";
			}
			catch
			{
				return "";
			}
		}
		static int Number(JsonNode? node)
		{
			try
			{
				return node?.GetValue<int>() ?? 0;
			}
			catch
			{
				return 0;
			}
		}
	}

	private static string LegacyRoot(string path)
	{
		string value = path.Replace('/', '\\');
		int marker = value.IndexOf("\\FortniteGame\\", StringComparison.OrdinalIgnoreCase);
		return marker > 0 ? value.Substring(0, marker) : value;
	}

	private static Settings? Tidy(Settings? value)
	{
		if (value == null)
		{
			return null;
		}
		Settings settings = value;
		if (settings.PlayerNames == null)
		{
			Dictionary<string, string> dictionary = (settings.PlayerNames = new Dictionary<string, string>());
		}
		settings = value;
		if (settings.LocalAccountIds == null)
		{
			Dictionary<string, string> dictionary = (settings.LocalAccountIds = new Dictionary<string, string>());
		}
		settings = value;
		if (settings.Library == null)
		{
			List<LibraryBuild> list = (settings.Library = new List<LibraryBuild>());
		}
		settings = value;
		if (settings.UnlinkedBuilds == null)
		{
			List<string> list3 = (settings.UnlinkedBuilds = new List<string>());
		}
		value.Library.RemoveAll((LibraryBuild b) => b == null);
		settings = value;
		if (settings.SelectedSlots == null)
		{
			Dictionary<string, string> dictionary = (settings.SelectedSlots = new Dictionary<string, string>());
		}
		settings = value;
		if (settings.ProfilePrefs == null)
		{
			Dictionary<string, ProfilePrefs> dictionary5 = (settings.ProfilePrefs = new Dictionary<string, ProfilePrefs>());
		}
		settings = value;
		if (settings.DeletedSlots == null)
		{
			List<string> list3 = (settings.DeletedSlots = new List<string>());
		}
		settings = value;
		if (settings.PlaySeconds == null)
		{
			Dictionary<string, long> dictionary7 = (settings.PlaySeconds = new Dictionary<string, long>());
		}
		settings = value;
		if (settings.CloudRevision == null)
		{
			Dictionary<string, int> dictionary9 = (settings.CloudRevision = new Dictionary<string, int>());
		}
		settings = value;
		if (settings.Mods == null)
		{
			List<string> list3 = (settings.Mods = new List<string>());
		}
		value.Mods.RemoveAll((string id) => id == "bubble");
		settings = value;
		if (settings.TrustedExes == null)
		{
			List<string> list3 = (settings.TrustedExes = new List<string>());
		}
		settings = value;
		if (settings.TesterFounders == null)
		{
			List<string> list3 = (settings.TesterFounders = new List<string>());
		}
		settings = value;
		if (settings.Theme == null)
		{
			Theme theme = (settings.Theme = new Theme());
		}
		settings = value;
		if (settings.PrefsOf == null)
		{
			string text = (settings.PrefsOf = "");
		}
		settings = value;
		if (settings.ActiveUserId == null)
		{
			string text = (settings.ActiveUserId = "");
		}
		settings = value;
		if (settings.FriendAddress == null)
		{
			string text = (settings.FriendAddress = "");
		}
		settings = value;
		if (settings.PlayerName == null)
		{
			string text = (settings.PlayerName = "");
		}
		settings = value;
		if (settings.AccountName == null)
		{
			string text = (settings.AccountName = "");
		}
		value.MatchHour = Math.Clamp(value.MatchHour, -1, 23);
		return value;
	}

	public static Settings Load()
	{
		lock (SaveLock)
		{
			string settingsFile = Paths.SettingsFile;
			Settings settings = ReadSettings(settingsFile);
			if (settings == null && (File.Exists(settingsFile) || File.Exists(settingsFile + ".bak")))
			{
				try
				{
					if (File.Exists(settingsFile))
					{
						File.Copy(settingsFile, settingsFile + ".damaged", overwrite: true);
					}
				}
				catch (Exception ex)
				{
					Log.Write("Settings: " + ex.Message);
				}
				settings = ReadSettings(settingsFile + ".tmp") ?? ReadSettings(settingsFile + ".bak");
				Log.Write((settings != null) ? "Settings: the last good copy is back in use" : "Settings: no good copy was found, starting from the defaults");
			}
			if (settings == null)
			{
				settings = new Settings();
			}
			settings.FastRequeueDecided = true;
			if (!settings.FastRequeueOptIn)
			{
				settings.FastRequeue = false;
			}
			return settings;
		}
	}

	public void Save()
	{
		lock (SaveLock)
		{
			string settingsFile = Paths.SettingsFile;
			string text = settingsFile + ".tmp";
			Directory.CreateDirectory(Paths.Data);
			string contents = JsonSerializer.Serialize(this, Json);
			int num = 1;
			while (true)
			{
				try
				{
					File.WriteAllText(text, contents);
					if (ReadSettings(settingsFile) != null)
					{
						File.Replace(text, settingsFile, settingsFile + ".bak");
					}
					else
					{
						File.Move(text, settingsFile, overwrite: true);
					}
					break;
				}
				catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? true : false) && num < 6)
				{
					Thread.Sleep(60 * num);
				}
				num++;
			}
		}
	}
}
