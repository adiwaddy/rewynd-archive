using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using ReTilted.Hosting.Backend;

namespace ReTilted.Launcher.Services;

public static class GameMods
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct DEVMODE
	{
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string dmDeviceName;

		public short dmSpecVersion;

		public short dmDriverVersion;

		public short dmSize;

		public short dmDriverExtra;

		public int dmFields;

		public int dmPositionX;

		public int dmPositionY;

		public int dmDisplayOrientation;

		public int dmDisplayFixedOutput;

		public short dmColor;

		public short dmDuplex;

		public short dmYResolution;

		public short dmTTOption;

		public short dmCollate;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string dmFormName;

		public short dmLogPixels;

		public int dmBitsPerPel;

		public int dmPelsWidth;

		public int dmPelsHeight;

		public int dmDisplayFlags;

		public int dmDisplayFrequency;

		public int dmICMMethod;

		public int dmICMIntent;

		public int dmMediaType;

		public int dmDitherType;

		public int dmReserved1;

		public int dmReserved2;

		public int dmPanningWidth;

		public int dmPanningHeight;
	}

	private static readonly HttpClient Http = BackendHost.LocalClient(10);

	private const string Section = "[/Script/FortniteGame.FortGameUserSettings]";

	private const string FrameRateKey = "FrameRateLimit";

	public static readonly (string Id, string Label, double Ratio)[] AspectRatios = new (string, string, double)[5]
	{
		("native", "Native (your screen)", 0.0),
		("16:10", "16:10", 1.6),
		("4:3", "4:3 stretched", 1.3333333333333333),
		("5:4", "5:4 stretched", 1.25),
		("1:1", "1:1 stretched", 1.0)
	};

	public static bool VerifiedTester
	{
		get
		{
			if (AccountService.DiscordVerified)
			{
				Account current = AccountService.Current;
				if (current != null)
				{
					RemoteAccounts.LauncherRoles? access = current.Access;
					if (access == null)
					{
						if (current.IsTester)
						{
							return current.Entitlement == "tester";
						}
						return false;
					}
					return access.Tester;
				}
			}
			return false;
		}
	}

	public static bool MenuAllowed
	{
		get
		{
			if (!LauncherAccess.IsGatedLauncher)
			{
				Account current = AccountService.Current;
				if (current != null)
				{
					if (!current.IsDev && !VerifiedTester)
					{
						RemoteAccounts.LauncherRoles? access = current.Access;
						if (access == null || !access.Admin)
						{
							return current.Access?.Owner ?? false;
						}
					}
					return true;
				}
				return false;
			}
			LauncherAccess.Grant testerGrant = App.TesterGrant;
			if ((object)testerGrant != null)
			{
				return testerGrant.Expires > DateTimeOffset.UtcNow;
			}
			return false;
		}
	}

	public static string GameUserSettings
	{
		get
		{
			InlineArray6<string> buffer = default;
			buffer[0] = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			buffer[1] = "FortniteGame";
			buffer[2] = "Saved";
			buffer[3] = "Config";
			buffer[4] = "WindowsClient";
			buffer[5] = "GameUserSettings.ini";
			return Path.Combine(buffer);
		}
	}

	public static string InputIni => Path.Combine(Path.GetDirectoryName(GameUserSettings), "Input.ini");

	private static string SettingsUrl(int port)
	{
		return $"http://127.0.0.1:{port}/admin/api/settings";
	}

	public static async Task<MatchMods> ReadAsync(int port, CancellationToken cancellation)
	{
		JsonNode jsonNode = JsonNode.Parse(await Http.GetStringAsync(SettingsUrl(port), cancellation));
		JsonNode jsonNode2 = jsonNode["bots"];
		bool bots = (jsonNode2["forcePlayerAIs"]?.GetValue<bool>() ?? false) && (jsonNode2["count"]?.GetValue<int>() ?? 0) > 0;
		int botCount = Math.Max(1, jsonNode2["count"]?.GetValue<int>() ?? 0);
		int botSkill = jsonNode2["level"]?.GetValue<int>() ?? 5;
		bool fillTeams = jsonNode2["fillPlayerTeams"]?.GetValue<bool>() ?? false;
		bool cheats = jsonNode["cheats"]?.GetValue<string>() == "admins";
		bool lateJoin = jsonNode["lateJoin"]?.GetValue<bool>() ?? false;
		int warmupSeconds = jsonNode["warmupSeconds"]?.GetValue<int?>() ?? 120;
		bool matchVbucks = jsonNode["battleRoyaleVbucks"]?.GetValue<bool>() ?? false;
		string profile = ((jsonNode2["profile"] is JsonValue jsonValue && jsonValue.TryGetValue<string>(out string value)) ? value : null);
		JsonNode? jsonNode3 = jsonNode["matchMods"];
		bool siphon = jsonNode3 != null && jsonNode3["siphon"]?.GetValue<bool>() == true;
		JsonNode? jsonNode4 = jsonNode["matchMods"];
		bool highTick = jsonNode4 != null && jsonNode4["highTick"]?.GetValue<bool>() == true;
		JsonNode? jsonNode5 = jsonNode["matchMods"];
		bool stormRecovery = jsonNode5 == null || jsonNode5["stormRecovery"]?.GetValue<bool>() != false;
		double xpRate = jsonNode["matchMods"]?["xpRate"]?.GetValue<double>() ?? 1.0;
		int botMats = jsonNode["matchMods"]?["botMats"]?.GetValue<int>() ?? (-1);
		int valueOrDefault = (jsonNode["matchMods"]?["botShield"]?.GetValue<int>()).GetValueOrDefault();
		int valueOrDefault2 = (jsonNode["matchMods"]?["botPassive"]?.GetValue<int>()).GetValueOrDefault();
		JsonNode? jsonNode6 = jsonNode["matchMods"];
		bool respawn = jsonNode6 != null && jsonNode6["respawn"]?.GetValue<bool>() == true;
		int bloom = jsonNode["matchMods"]?["bloom"]?.GetValue<int>() ?? 100;
		JsonNode? jsonNode7 = jsonNode["matchMods"];
		bool quietSpots = jsonNode7 != null && jsonNode7["quietSpots"]?.GetValue<bool>() == true;
		string hotDrops = jsonNode["matchMods"]?["hotDrops"]?.GetValue<string>() ?? "";
		int hotShare = jsonNode["matchMods"]?["hotShare"]?.GetValue<int>() ?? 45;
		JsonNode? jsonNode8 = jsonNode["matchMods"];
		bool arenaSkill = jsonNode8 == null || jsonNode8["arenaSkill"]?.GetValue<bool>() != false;
		int valueOrDefault3 = (jsonNode["matchMods"]?["lateBots"]?.GetValue<int>()).GetValueOrDefault();
		int lateBotsAfter = jsonNode["matchMods"]?["lateBotsAfter"]?.GetValue<int>() ?? 25;
		JsonNode? jsonNode9 = jsonNode["matchMods"];
		bool smartMates = jsonNode9 == null || jsonNode9["smartMates"]?.GetValue<bool>() != false;
		JsonNode? jsonNode10 = jsonNode["matchMods"];
		bool stwMates = jsonNode10 != null && jsonNode10["stwMates"]?.GetValue<bool>() == true;
		int valueOrDefault4 = (jsonNode["matchMods"]?["killAmmo"]?.GetValue<int>()).GetValueOrDefault();
		int valueOrDefault5 = (jsonNode["matchMods"]?["killMats"]?.GetValue<int>()).GetValueOrDefault();
		int killVbucks = jsonNode["matchMods"]?["killVbucks"]?.GetValue<int>() ?? 50;
		int winVbucks = jsonNode["matchMods"]?["winVbucks"]?.GetValue<int>() ?? 250;
		string slots = jsonNode["matchMods"]?["slots"]?.GetValue<string>() ?? "00000";
		int valueOrDefault6 = (jsonNode["matchMods"]?["chest"]?.GetValue<int>()).GetValueOrDefault();
		int valueOrDefault7 = (jsonNode["matchMods"]?["drop"]?.GetValue<int>()).GetValueOrDefault();
		JsonNode? jsonNode11 = jsonNode["matchMods"];
		bool hunt = jsonNode11 != null && jsonNode11["hunt"]?.GetValue<bool>() == true;
		JsonNode? jsonNode12 = jsonNode["matchMods"];
		bool lateGame = jsonNode12 != null && jsonNode12["lateGame"]?.GetValue<bool>() == true;
		JsonNode? jsonNode13 = jsonNode["matchMods"];
		bool gliderRedeploy = jsonNode13 != null && jsonNode13["gliderRedeploy"]?.GetValue<bool>() == true;
		JsonNode? jsonNode14 = jsonNode["matchMods"];
		return new MatchMods(DoublePump: jsonNode14 != null && jsonNode14["doublePump"]?.GetValue<bool>() == true, Bots: bots, BotCount: botCount, BotSkill: botSkill, FillTeams: fillTeams, Cheats: cheats, LateJoin: lateJoin, WarmupSeconds: warmupSeconds, MatchVbucks: matchVbucks, Profile: profile, Siphon: siphon, HighTick: highTick, StormRecovery: stormRecovery, LateGame: lateGame, SnowMap: jsonNode["events"]?["iceKingSnow"]?.GetValue<string>() ?? "event", Hunt: hunt, Chest: valueOrDefault6, Drop: valueOrDefault7, Slots: slots, BotMats: botMats, XpRate: xpRate, GliderRedeploy: gliderRedeploy, KillAmmo: valueOrDefault4, KillMats: valueOrDefault5, LateBots: valueOrDefault3, LateBotsAfter: lateBotsAfter, SmartMates: smartMates, StwMates: stwMates, BotShield: valueOrDefault, Bloom: bloom, QuietSpots: quietSpots, HotDrops: hotDrops, HotShare: hotShare, ArenaSkill: arenaSkill, BotPassive: valueOrDefault2, Respawn: respawn, KillVbucks: killVbucks, WinVbucks: winVbucks);
	}

	public static async Task<bool> SetBothAgentStylesAsync(int port, bool on)
	{
		try
		{
			using HttpResponseMessage httpResponseMessage = await Http.PostAsync(SettingsUrl(port), new StringContent(new JsonObject { ["bothAgentStyles"] = on }.ToJsonString(), Encoding.UTF8, "application/json"));
			return httpResponseMessage.IsSuccessStatusCode;
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException) ? true : false)
		{
			return false;
		}
	}

	public static async Task WriteAsync(int port, MatchMods mods, CancellationToken cancellation)
	{
		JsonObject jsonObject = new JsonObject();
		JsonObject jsonObject2 = new JsonObject
		{
			["forcePlayerAIs"] = mods.Bots,
			["count"] = (mods.Bots ? Math.Clamp(mods.BotCount, 1, 99) : 0),
			["level"] = Math.Clamp(mods.BotSkill, 1, 10),
			["fillPlayerTeams"] = mods.FillTeams
		};
		string profile = mods.Profile;
		jsonObject2["profile"] = ((profile != null) ? JsonValue.Create(profile) : null);
		jsonObject["bots"] = jsonObject2;
		jsonObject["lateJoin"] = mods.LateJoin;
		jsonObject["warmupSeconds"] = Math.Clamp(mods.WarmupSeconds, 30, 300);
		jsonObject["battleRoyaleVbucks"] = mods.MatchVbucks;
		jsonObject["matchMods"] = new JsonObject
		{
			["gliderRedeploy"] = mods.GliderRedeploy,
			["doublePump"] = mods.DoublePump,
			["siphon"] = mods.Siphon,
			["highTick"] = mods.HighTick,
			["stormRecovery"] = mods.StormRecovery,
			["lateGame"] = mods.LateGame,
			["hunt"] = mods.Hunt,
			["chest"] = mods.Chest,
			["drop"] = mods.Drop,
			["slots"] = mods.Slots,
			["xpRate"] = mods.XpRate,
			["botMats"] = mods.BotMats,
			["botShield"] = mods.BotShield,
			["botPassive"] = mods.BotPassive,
			["respawn"] = mods.Respawn,
			["bloom"] = mods.Bloom,
			["quietSpots"] = mods.QuietSpots,
			["hotDrops"] = mods.HotDrops,
			["hotShare"] = mods.HotShare,
			["arenaSkill"] = mods.ArenaSkill,
			["killAmmo"] = mods.KillAmmo,
			["killMats"] = mods.KillMats,
			["killVbucks"] = mods.KillVbucks,
			["winVbucks"] = mods.WinVbucks,
			["lateBots"] = mods.LateBots,
			["lateBotsAfter"] = mods.LateBotsAfter,
			["smartMates"] = mods.SmartMates,
			["stwMates"] = mods.StwMates
		};
		JsonObject jsonObject3 = jsonObject;
		string snowMap = mods.SnowMap;
		if ((snowMap == "event" || snowMap == "full") ? true : false)
		{
			jsonObject3["snowMap"] = mods.SnowMap;
		}
		CheatPolicy(jsonObject3, mods.Cheats || (MenuAllowed && Settings.Load().TiltedMenuOn));
		jsonObject3["battleRoyaleRewards"] = JsonNode.Parse("{\"solo\":{\"perKill\":50,\"perWin\":250,\"placements\":[]},\r\n \"duos\":{\"perKill\":50,\"perWin\":250,\"placements\":[]},\r\n \"squads\":{\"perKill\":50,\"perWin\":250,\"placements\":[]},\r\n \"fiftyFifty\":{\"perKill\":50,\"perWin\":250,\"placements\":[]}}");
		using HttpResponseMessage response = await Http.PostAsync(SettingsUrl(port), new StringContent(jsonObject3.ToJsonString(), Encoding.UTF8, "application/json"), cancellation);
		if (!response.IsSuccessStatusCode)
		{
			string json = await response.Content.ReadAsStringAsync(cancellation);
			string text = null;
			try
			{
				text = JsonNode.Parse(json)?["errorMessage"]?.GetValue<string>();
			}
			catch (JsonException)
			{
			}
			throw new InvalidOperationException(text ?? $"The backend refused the change ({(int)response.StatusCode}).");
		}
	}

	public static async Task EnforceRulesAsync(int port, CancellationToken cancellation, bool? cheatsWanted = null)
	{
		JsonObject body = new JsonObject { ["vbuckPacks"] = false };
		bool? flag = cheatsWanted ?? ((MenuAllowed && Settings.Load().TiltedMenuOn) ? new bool?(true) : ((bool?)null));
		if (!flag.HasValue)
		{
			try
			{
				flag = (await ReadAsync(port, cancellation)).Cheats;
			}
			catch (Exception)
			{
				flag = false;
			}
		}
		CheatPolicy(body, flag.Value);
		using HttpResponseMessage httpResponseMessage = await Http.PostAsync(SettingsUrl(port), new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"), cancellation);
		if (!httpResponseMessage.IsSuccessStatusCode)
		{
			Log.Write($"rules: the backend answered {(int)httpResponseMessage.StatusCode}");
		}
	}

	private static void CheatPolicy(JsonObject body, bool wanted)
	{
		string playerName = Settings.Load().PlayerName;
		bool flag = wanted && !string.IsNullOrWhiteSpace(playerName);
		body["cheats"] = (flag ? "admins" : "off");
		body["cheatAccounts"] = (flag ? new JsonArray((JsonNode?)playerName) : new JsonArray());
	}

	public static int ReadFrameRateLimit()
	{
		try
		{
			if (!File.Exists(GameUserSettings))
			{
				return 0;
			}
			bool flag = false;
			foreach (string item in File.ReadLines(GameUserSettings))
			{
				string text = item.Trim();
				double result;
				if (text.StartsWith('['))
				{
					flag = text.Equals("[/Script/FortniteGame.FortGameUserSettings]", StringComparison.OrdinalIgnoreCase);
				}
				else if (flag && text.StartsWith("FrameRateLimit=", StringComparison.OrdinalIgnoreCase) && double.TryParse(text.Substring("FrameRateLimit".Length + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out result))
				{
					return (int)result;
				}
			}
		}
		catch (IOException)
		{
		}
		return 0;
	}

	public static void WriteFrameRateLimit(int fps)
	{
		string text = $"{"FrameRateLimit"}={fps:0}.000000";
		List<string> list = (File.Exists(GameUserSettings) ? File.ReadAllLines(GameUserSettings).ToList() : new List<string>());
		int num = list.FindIndex((string line) => line.Trim().Equals("[/Script/FortniteGame.FortGameUserSettings]", StringComparison.OrdinalIgnoreCase));
		if (num < 0)
		{
			if (list.Count > 0)
			{
				if (list[list.Count - 1].Length > 0)
				{
					list.Add("");
				}
			}
			list.Add("[/Script/FortniteGame.FortGameUserSettings]");
			list.Add(text);
		}
		else
		{
			int num2 = list.FindIndex(num + 1, (string line) => line.TrimStart().StartsWith('['));
			num2 = ((num2 < 0) ? list.Count : num2);
			int num3 = list.FindIndex(num + 1, num2 - num - 1, (string line) => line.Trim().StartsWith("FrameRateLimit=", StringComparison.OrdinalIgnoreCase));
			if (num3 >= 0)
			{
				list[num3] = text;
			}
			else
			{
				list.Insert(num + 1, text);
			}
		}
		Directory.CreateDirectory(Path.GetDirectoryName(GameUserSettings));
		File.WriteAllLines(GameUserSettings, list);
	}

	public static void MarkDpiAware(string exe)
	{
		if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
		{
			return;
		}
		using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows NT\\CurrentVersion\\AppCompatFlags\\Layers");
		if (registryKey != null)
		{
			List<string> list = (from f in ((registryKey.GetValue(exe) as string) ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
				where f != "~"
				select f).ToList();
			if (!list.Contains("HIGHDPIAWARE", StringComparer.OrdinalIgnoreCase))
			{
				list.Remove("DPIUNAWARE");
				list.Remove("GDIDPISCALING");
				list.Add("HIGHDPIAWARE");
				registryKey.SetValue(exe, "~ " + string.Join(' ', list));
				Log.Write("display scaling: " + exe + " handles it itself now (HIGHDPIAWARE)");
			}
		}
	}

	public static void WriteMouseFix()
	{
		SetIniValue(InputIni, "[/Script/Engine.InputSettings]", "bEnableMouseSmoothing", "False");
		SetIniValue(InputIni, "[/Script/Engine.InputSettings]", "bViewAccelerationEnabled", "False");
		SetIniValue(GameUserSettings, "[/Script/FortniteGame.FortGameUserSettings]", "bDisableMouseAcceleration", "True");
	}

	private static void SetIniValue(string file, string section, string key, string val)
	{
		List<string> list = (File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>());
		string text = key + "=" + val;
		int num = list.FindIndex((string line) => line.Trim().Equals(section, StringComparison.OrdinalIgnoreCase));
		if (num < 0)
		{
			if (list.Count > 0)
			{
				if (list[list.Count - 1].Length > 0)
				{
					list.Add("");
				}
			}
			list.Add(section);
			list.Add(text);
		}
		else
		{
			int num2 = list.FindIndex(num + 1, (string line) => line.TrimStart().StartsWith('['));
			num2 = ((num2 < 0) ? list.Count : num2);
			int num3 = list.FindIndex(num + 1, num2 - num - 1, (string line) => line.Trim().StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
			if (num3 >= 0)
			{
				list[num3] = text;
			}
			else
			{
				list.Insert(num + 1, text);
			}
		}
		Directory.CreateDirectory(Path.GetDirectoryName(file));
		File.WriteAllLines(file, list);
	}

	public static bool WriteAspectRatio(string id, int screenWidth, int screenHeight, bool windowed)
	{
		(string, string, double) tuple = AspectRatios.FirstOrDefault(((string Id, string Label, double Ratio) a) => a.Id == id);
		if (tuple.Item1 == null || screenWidth <= 0 || screenHeight <= 0)
		{
			return false;
		}
		bool flag = tuple.Item3 == 0.0;
		int num = (flag ? screenWidth : ((int)Math.Round((double)screenHeight * tuple.Item3 / 2.0) * 2));
		int num2 = screenHeight;
		string value;
		if (flag)
		{
			value = (windowed ? "2" : "1");
		}
		else
		{
			value = "0";
		}
		Dictionary<string, string> dictionary = new Dictionary<string, string>
		{
			["ResolutionSizeX"] = num.ToString(),
			["ResolutionSizeY"] = num2.ToString(),
			["LastUserConfirmedResolutionSizeX"] = num.ToString(),
			["LastUserConfirmedResolutionSizeY"] = num2.ToString(),
			["DesiredScreenWidth"] = num.ToString(),
			["DesiredScreenHeight"] = num2.ToString(),
			["LastUserConfirmedDesiredScreenWidth"] = num.ToString(),
			["LastUserConfirmedDesiredScreenHeight"] = num2.ToString(),
			["FullscreenMode"] = value,
			["LastConfirmedFullscreenMode"] = value,
			["PreferredFullscreenMode"] = value,
			["bShouldLetterbox"] = "False",
			["LastUserConfirmedbShouldLetterbox"] = "False"
		};
		List<string> list = (File.Exists(GameUserSettings) ? File.ReadAllLines(GameUserSettings).ToList() : new List<string>());
		int num3 = list.FindIndex((string line) => line.Trim().Equals("[/Script/FortniteGame.FortGameUserSettings]", StringComparison.OrdinalIgnoreCase));
		if (num3 < 0)
		{
			list.Add("[/Script/FortniteGame.FortGameUserSettings]");
			num3 = list.Count - 1;
		}
		int num4 = list.FindIndex(num3 + 1, (string line) => line.TrimStart().StartsWith('['));
		num4 = ((num4 < 0) ? list.Count : num4);
		foreach (KeyValuePair<string, string> item in dictionary)
		{
			var (key, text3) = item;
			int num5 = list.FindIndex(num3 + 1, num4 - num3 - 1, (string line) => line.Trim().StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
			if (num5 >= 0)
			{
				list[num5] = key + "=" + text3;
				continue;
			}
			list.Insert(num4, key + "=" + text3);
			num4++;
		}
		Directory.CreateDirectory(Path.GetDirectoryName(GameUserSettings));
		File.WriteAllLines(GameUserSettings, list);
		return true;
	}

	public static string? BrokenWindowSize()
	{
		if (!File.Exists(GameUserSettings))
		{
			return null;
		}
		return BrokenWindowSize(File.ReadAllLines(GameUserSettings));
	}

	public static string? BrokenWindowSize(IEnumerable<string> lines)
	{
		int num = 0;
		int num2 = 0;
		foreach (string line in lines)
		{
			int num3 = line.IndexOf('=');
			if (num3 < 0 || !int.TryParse(line.Substring(num3 + 1).Trim(), out var result))
			{
				continue;
			}
			string text = line.Substring(0, num3).Trim();
			if (!(text == "ResolutionSizeX"))
			{
				if (text == "ResolutionSizeY")
				{
					num2 = result;
				}
			}
			else
			{
				num = result;
			}
		}
		if (num > 0 && num2 > 0 && (num < 640 || num2 < 360 || num < num2 / 2))
		{
			return $"{num}x{num2}";
		}
		return null;
	}

	public static (int Width, int Height) ScreenPixels()
	{
		DEVMODE mode = new DEVMODE
		{
			dmSize = (short)Marshal.SizeOf<DEVMODE>()
		};
		if (!EnumDisplaySettings(null, -1, ref mode))
		{
			return (Width: 0, Height: 0);
		}
		return (Width: mode.dmPelsWidth, Height: mode.dmPelsHeight);
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DEVMODE mode);
}
