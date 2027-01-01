using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using ReTilted.Hosting;
using ReTilted.Hosting.Backend;
using ReTilted.Hosting.Builds;
using ReTilted.Hosting.Dlls;
using ReTilted.Hosting.Logging;
using ReTilted.Hosting.Processes;
using ReTilted.Hosting.Servers;
using ReTilted.Launcher.Services;
using ReTilted.Launcher.Views;

namespace ReTilted.Launcher;

public partial class MainWindow : Window, IComponentConnector
{
	private sealed record BotSlider(string Key, string Name, string Group, string Help);

	private sealed record ContentCreator(string Name, string DiscordId, string YouTube, string Picture, Color Accent, Color Second, bool Orbiters);

	private enum JobState
	{
		Running,
		Paused,
		Failed,
		Finished
	}

	private sealed class BuildJob
	{
		public UIElement? Card;

		public required KnownBuild Build;

		public required BuildManifest Manifest;

		public bool Verify;

		public string Root = "";

		public JobState State;

		public CancellationTokenSource Cancel = new CancellationTokenSource();

		public bool Discard;

		public DownloadProgress Last = new DownloadProgress(DownloadStage.Starting, 0L, 0L, 0.0, "");

		public string Message = "";

		public IReadOnlyList<BadFile> Bad = Array.Empty<BadFile>();

		public readonly List<double> Speeds = new List<double>();

		public DateTime Sampled;

		public Action? Changed;
	}

	private sealed record HostIssue(string Title, string[] Fix, string? Button = null, Action? Do = null);

	private sealed record ModCard(string Category, string Title, string Line, string Art, Func<IEnumerable<FrameworkElement?>> Rows, Func<CheckBox?>? Switch = null, Func<string?>? State = null, string? About = null)
	{
		public Border? View;

		public bool IsLine;

		public CheckBox? Toggle;

		public Border? Pill;

		public TextBlock? PillText;

		public Action<StackPanel>? Extra;

		public bool Wide;

		public bool IsOn
		{
			get
			{
				if (State == null)
				{
					Func<CheckBox?>? func = Switch;
					if (func == null)
					{
						return false;
					}
					return func()?.IsChecked == true;
				}
				return State() != null;
			}
		}
	}

	private sealed record PatchSection(string Heading, string[] Lines);

	private sealed record PatchRelease(string Version, string When, string Title, string Art, bool Upcoming, PatchSection[] Sections);

	private sealed record ResetSkins(int Total, int Outfits, int BackBlings, int Pickaxes, int Gliders, int Emotes, int Wraps);

	private sealed record ResetSeason(int Season, int Level, int Tier, bool Bought);

	private sealed record ResetStw(int Level, int Heroes, int Schematics, int Survivors);

	private sealed record ResetStats(int Matches, int Wins, int Kills);

	private sealed record ResetPreview(ResetSkins Skins, ResetSeason[] Seasons, long Vbucks, ResetStw Stw, ResetStats Stats, bool Creative);

	private sealed record ResetPart(string Id, string Title, string Icon, string[] Goes, string[] Stays);

	private sealed record SocialKind(string Key, string Label, string Asset, string Color, Regex Name, Func<string, string> Url, string Hint);

	private static class NameRule
	{
		public static bool IsMatch(string? name)
		{
			return NameFilter.IsValid(name);
		}
	}

	private struct NativeRect
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private struct MonitorInfo
	{
		public int Size;

		public NativeRect Monitor;

		public NativeRect Work;

		public uint Flags;
	}

	private bool _accountHooked;

	private bool _preparingOffline;

	private bool? _lastMenuAccess;

	private string? _chipChannel;

	private bool _devLoading;

	private List<RemoteAccounts.DevUser> _devUsers = new List<RemoteAccounts.DevUser>();

	private StackPanel? _devRows;

	private TextBox? _devSearch;

	private TextBlock? _devStatus;

	private string _devStatusText = "";

	private string _devFilter = "all";

	private const int DevPage = 100;

	private int _devShown = 100;

	private string? _customPakSource;

	private bool _warningShown;

	private GameLink? _link;

	private InputMods? _inputMods;

	private DispatcherTimer? _linkTimer;

	private VoiceOrders? _voice;

	private bool _waitingForKey;

	private DateTime _lastHeroCheck = DateTime.MinValue;

	private const int MaxBotFriends = 25;

	private static readonly string[] BotFriendIdeas = new string[20]
	{
		"LootLakeLarry", "TiltedTony", "RampRushRae", "ChugJugJules", "PumpPete", "SneakySalty", "BushCampBea", "DustyDan", "GreasyGus", "RetailRita",
		"CraneCrafty", "WailingWes", "FatalFinn", "MoistyMaya", "PleasantPia", "ShiftySam", "LonelyLogan", "JunkJunkie", "HauntedHal", "SnobbySue"
	};

	private readonly List<string> _botFriends = new List<string>();

	private const int MaxOwnBotNames = 200;

	private readonly List<string> _ownBotNames = new List<string>();

	private readonly List<string> _testerBotNames = new List<string>();

	private static string[]? _coreBotNames;

	private string _botNameTab = "";

	private static readonly BotSlider[] BotSliders = new BotSlider[20]
	{
		new BotSlider("aimAccuracy", "Aim accuracy", "Aim", "Less added aiming error. The weapon's own spread still applies."),
		new BotSlider("aimTracking", "Aim tracking", "Aim", "How quickly bots turn their aim onto an enemy."),
		new BotSlider("reactionSpeed", "Reaction speed", "Aim", "How soon bots react after spotting an enemy or taking fire."),
		new BotSlider("firingFrequency", "Firing frequency", "Aim", "How much of a fight bots spend shooting rather than pausing."),
		new BotSlider("aggression", "Aggression", "Fighting", "How readily bots push and close the gap, ramp rushes included."),
		new BotSlider("pursuit", "Pursuit persistence", "Fighting", "How long bots chase where they last saw you."),
		new BotSlider("buildFrequency", "Build frequency", "Building", "How often bots ramp-rush and build in fights."),
		new BotSlider("buildSpeed", "Build speed", "Building", "How fast bots place pieces one after another."),
		new BotSlider("heightSeeking", "High ground priority", "Building", "How often bots climb to take height from someone above them."),
		new BotSlider("defensiveBuilding", "Defensive building", "Building", "How often bots wall up when shot in the open."),
		new BotSlider("editFrequency", "Window edit frequency", "Building", "How often bots try a window edit."),
		new BotSlider("editSpeed", "Edit speed", "Building", "How quickly bots recover between edits."),
		new BotSlider("strafing", "Strafing", "Fighting", "Side-to-side movement in close fights."),
		new BotSlider("jumping", "Combat jumping", "Fighting", "How often bots jump in close fights."),
		new BotSlider("awareness", "Awareness", "Fighting", "How far bots look, and how they react to sounds."),
		new BotSlider("prediction", "Movement prediction", "Aim", "How much bots lead their shots on a moving target."),
		new BotSlider("looting", "Looting pace", "Survival", "How often bots look for better loot nearby."),
		new BotSlider("harvesting", "Material gathering", "Survival", "How many materials bots gather before moving on."),
		new BotSlider("healing", "Healing priority", "Survival", "How early bots stop to heal and shield."),
		new BotSlider("rotation", "Early rotation", "Survival", "How early bots head for the next circle.")
	};

	private static readonly (string Tag, string Label, int Value)[] BotPresets = new (string, string, int)[8]
	{
		("level", "Skill level only", -1),
		("bot", "Bot", 5),
		("easy", "Easy", 25),
		("medium", "Medium", 50),
		("hard", "Hard", 75),
		("sweat", "Sweat", 100),
		("mixed", "Variety (mixed)", -1),
		("custom", "Custom", -1)
	};

	private readonly int[] _botValues = Enumerable.Repeat(50, 20).ToArray();

	private string? _botProfile;

	private bool _buildingBotProfile;

	private ComboBox? _botPresetPicker;

	private readonly List<(Slider Slider, TextBlock Value)> _botSliderControls = new List<(Slider, TextBlock)>();

	private const int BusWheelSize = 200;

	private static readonly string[] BusColors = new string[9] { "FF3D8B", "E53935", "FF8A1F", "FFD23A", "3FD47A", "18C8C8", "7A4DFF", "F2F2F2", "23262E" };

	private static readonly string[] BusPartNames = new string[4] { "Balloon", "Bus", "Frame", "Gadgets" };

	private int _busPart;

	private bool _busSecond;

	private static readonly Dictionary<string, (string Name, string Item)> SpecialBuses = new Dictionary<string, (string, string)>
	{
		["winter"] = ("Christmas", "BBID_WinterBus"),
		["holiday"] = ("Christmas", "BBID_WinterBus"),
		["halloween"] = ("Halloween", "BBID_HalloweenBus"),
		["birthday"] = ("1st Birthday", "BBID_BirthdayBus"),
		["birthday2nd"] = ("2nd Birthday", "BBID_BirthdayBus2nd"),
		["birthday3rd"] = ("3rd Birthday", "BBID_BirthdayBus3rd"),
		["worldCup"] = ("World Cup", "BBID_WorldCupBus"),
		["stark"] = ("Stark", ""),
		["stark2"] = ("Stark, stage 2", ""),
		["stark3"] = ("Stark, stage 3", "")
	};

	private RemoteAccounts.Friend? _careerPlayer;

	private int _boardRequest;

	private int _playerRequest;

	private int _careerOffset;

	private int _careerTab;

	private static readonly string[] CareerTabNames = new string[4] { "Wins", "Eliminations", "Arena Hype", "Tournament" };

	private Dictionary<string, int>? _ownStats;

	private static readonly int[] CareerSteps = new int[27]
	{
		1, 5, 10, 25, 50, 100, 150, 200, 300, 400,
		500, 750, 1000, 1500, 2000, 2500, 3000, 4000, 5000, 7500,
		10000, 15000, 20000, 30000, 50000, 75000, 100000
	};

	private static readonly (string Key, string Head)[] BoardColumns = new (string, string)[3]
	{
		("matches", "Matches"),
		("kills", "Elims"),
		("wins", "Wins")
	};

	private const int BoardColumnWidth = 72;

	private static readonly string[] CardColors = new string[8] { "#FF3B5C", "#FF9F1C", "#FFD23F", "#3DDC84", "#22C7E8", "#4D7CFF", "#9B6BFF", "#FF5FD2" };

	private static readonly Dictionary<string, string> CardBanners = new Dictionary<string, string>
	{
		["bolt"] = "M13,1 L4,14 H11 L9,23 L20,9 H13 Z",
		["crown"] = "M2,7 L7,12 L12,4 L17,12 L22,7 L20,19 H4 Z",
		["flame"] = "M12,1 C14,6 19,8 19,14 C19,19 15.5,23 12,23 C8.5,23 5,19.5 5,15 C5,11 8,9 9,6 C10,9 11,10 12,10 C12,7 11,4 12,1 Z",
		["star"] = "M12,1.5 L15,8.5 L22.5,9.2 L16.8,14.2 L18.5,21.6 L12,17.7 L5.5,21.6 L7.2,14.2 L1.5,9.2 L9,8.5 Z",
		["skull"] = "F0 M12,2 C6.5,2 3,5.8 3,10.5 C3,13.5 4.5,15.5 6.5,16.5 V20 H9 V18 H11 V20 H13 V18 H15 V20 H17.5 V16.5 C19.5,15.5 21,13.5 21,10.5 C21,5.8 17.5,2 12,2 Z M8.5,8.5 A2,2 0 1 0 8.51,8.5 Z M15.5,8.5 A2,2 0 1 0 15.51,8.5 Z",
		["diamond"] = "M6,3 H18 L22,9 L12,22 L2,9 Z",
		["shield"] = "M12,1.5 L21,5 V11 C21,16.5 17.2,21 12,22.5 C6.8,21 3,16.5 3,11 V5 Z",
		["target"] = "F0 M12,1 A11,11 0 1 0 12.01,1 Z M12,5 A7,7 0 1 1 11.99,5 Z M12,8.5 A3.5,3.5 0 1 0 12.01,8.5 Z"
	};

	private StackPanel? _checkoutHost;

	private bool _settingCheckout;

	private bool _classicAvailable;

	private bool _classicOptions;

	private static readonly SolidColorBrush ReadyGreen = new SolidColorBrush(Color.FromRgb(99, byte.MaxValue, 164));

	private const string OwnerDiscordId = "815797413418893324";

	private bool _creditsLooping;

	private static readonly ContentCreator[] ContentCreators = new ContentCreator[2]
	{
		new ContentCreator("randome", "372391412911833090", "https://www.youtube.com/@Randomee/featured", "creator-randome.png", Color.FromRgb(byte.MaxValue, 60, 200), Color.FromRgb(138, 92, byte.MaxValue), Orbiters: false),
		new ContentCreator("rac248", "667458883937239042", "https://www.youtube.com/@rac248/featured", "creator-rac248.png", Color.FromRgb(byte.MaxValue, 201, 60), Color.FromRgb(60, 180, byte.MaxValue), Orbiters: true)
	};

	private readonly List<(Border Card, TranslateTransform Shift)> _creatorCards = new List<(Border, TranslateTransform)>();

	private bool _creatorLoops;

	private readonly List<Action> _creatorLoopStarts = new List<Action>();

	private string? _skinsBusy;

	private readonly List<ContentControl> _skinSpots = new List<ContentControl>();

	private string? _skinSpotsFor;

	private CancellationTokenSource? _skinsDownload;

	private readonly SimulatedMembers _demo = new SimulatedMembers(DateTime.Now);

	private readonly DispatcherTimer _demoTimer = new DispatcherTimer();

	private IReadOnlyDictionary<int, BuildManifest>? _manifests;

	private bool _manifestsLoading;

	private readonly Dictionary<int, BuildJob> _jobs = new Dictionary<int, BuildJob>();

	private const int GraphSamples = 120;

	private static readonly int[] SpeedLimits = new int[10] { 0, 1, 2, 3, 5, 10, 15, 25, 50, 100 };

	private DispatcherTimer? _eventMenuTimer;

	private EventsApi.BuildEvents? _menuEvents;

	private EventsApi.HostControls _hostControls = new EventsApi.HostControls(StormPaused: false, BotsPeaceful: false, null, null);

	private bool _eventMenuBusy;

	private bool _hostControlsReset;

	private DateTime _menuEventsAt = DateTime.MinValue;

	private EventsApi.BuildEvents? _events;

	private bool _eventsLoading;

	private string? _eventsProblem;

	private static readonly (Regex What, string Art)[] EventArt = new (string, string)[27]
	{
		("fourteenDaysSummer|summer", "ev_summer"),
		("fourteenDays|winter|holiday|frostnite|christmas|jolly|hauntings|misfit", "ev_christmas"),
		("astronomical|travis", "ev_travis"),
		("festivus|showtime|marshmello", "ev_dance"),
		("partyRoyale", "ev_music"),
		("cube|butterfly|corrupt", "ev_cube"),
		("stormKing|hexsylvania|dungeon|darkness", "ev_king"),
		("fortnitemares|curse|spook", "ev_halloween"),
		("unvault", "ev_vault"),
		("iceStorm|iceKing|distantFog|snow", "ev_ice"),
		("rocket|season4|blockbuster|theater", "ev_rocket"),
		("tomato|oddit|rift", "ev_road"),
		("oro|goldLodge", "ev_oro"),
		("spyGames|agency|season12|noDancing|knox", "ev_spy"),
		("horde", "ev_horde"),
		("highStakes|heist", "ev_heist"),
		("wick", "ev_wick"),
		("endgame", "ev_endgame"),
		("block\\d|block$", "ev_block"),
		("deadpool|donut", "ev_deadpool"),
		("battleBus", "ev_bus"),
		("pandora|mystery|seasonX", "ev_pandora"),
		("finalShowdown|earthquake|heat|map930|urgent", "ev_floor"),
		("birthday", "ev_gift"),
		("theDevice", "ev_agency"),
		("contentUpdates|harpoon|siphon", "ev_loot"),
		("mutant|alert|wargames|cram|tales|horizon|hitTheRoad|yarrr|ventures|longRoad|timeless|spring|storm|survive|roadTrip|save the world", "ev_stw")
	}.Select(((string, string) pair) => (new Regex(pair.Item1, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), pair.Item2)).ToArray();

	private const int MostFreeVbucks = 999999;

	private static readonly int[] FreePacks = new int[4] { 1000, 2800, 7500, 13500 };

	private DispatcherTimer? _freeStoreTimer;

	private bool _givingVbucks;

	private bool _openingStore;

	private TextBlock? _freeMoney;

	private TextBlock? _freeSay;

	private StackPanel? _freePage;

	private Grid? _freeHalves;

	private bool _freeFits;

	private StackPanel? _levelsHost;

	private bool _settingLevel;

	private DispatcherTimer? _counting;

	private const string FreeStrip = "GET IT FREE";

	private RemoteAccounts.FriendsState? _friends;

	private string _friendsTab = "friends";

	private bool _friendsFirstLoad = true;

	private bool _sessionEnded;

	private string _addQuery = "";

	private CancellationTokenSource? _searchCancel;

	private StackPanel? _searchResults;

	private const double WheelSize = 440.0;

	private const double PegWidth = 560.0;

	private const double PegHeight = 520.0;

	private ShopClient? _games;

	private ShopClient.GameState? _gameState;

	private readonly List<ShopClient.Prize> _wheel = new List<ShopClient.Prize>();

	private bool _gambleBusy;

	private bool _pegOpen;

	private bool _pickingPrizes;

	private int _gambleAsked;

	private int _gambleVbucks;

	private int _pegStake = 100;

	private int _pegBalls = 1;

	private int _pegsFalling;

	private int _pegsOwed;

	private bool _pegAsking;

	private const int MostPegsFalling = 30;

	private string _pegRisk = "medium";

	private string _prizeKind = "All";

	private Canvas? _wheelFace;

	private Canvas? _pegBoard;

	private readonly RotateTransform _wheelTurn = new RotateTransform();

	private TextBlock? _gambleMoney;

	private TextBlock? _gambleSay;

	private Button? _gambleGo;

	private readonly List<Border> _pegSlots = new List<Border>();

	private const string V = "◈";

	private static readonly BitmapImage Coin = new BitmapImage(new Uri("pack://application:,,,/Assets/vbucks.png"));

	private StackPanel? _gamblePage;

	private Action<double, double>? _gambleFit;

	private bool _gambleFits;

	private const int PegRows = 12;

	private const double PegStep = 43.07692307692308;

	private const double PegTop = 46.0;

	private const double PegDrop = 33.0;

	private string? _homeShopFor;

	private bool _homeShopLoading;

	private bool _bannerDrifting;

	private bool _hostChangedBuild;

	private static readonly Color HostGreen = Color.FromRgb(47, 208, 122);

	private static readonly Color HostPurple = Color.FromRgb(124, 77, byte.MaxValue);

	private static readonly Color HostBlue = Color.FromRgb(47, 139, byte.MaxValue);

	private static readonly Color HostRed = Color.FromRgb(byte.MaxValue, 77, 94);

	private static readonly Color HostGold = Color.FromRgb(byte.MaxValue, 176, 32);

	private static readonly Color HostGrey = Color.FromRgb(91, 96, 112);

	private string? _hostProblem;

	private string? _hostRoute;

	private List<FriendsPlay.HostedFriend> _hostFriends = new List<FriendsPlay.HostedFriend>();

	private FriendsPlay.Picked? _hostPicked;

	private List<FriendsPlay.Picked> _hostOthers = new List<FriendsPlay.Picked>();

	private int _hostMisses;

	private bool _hostAsking;

	private string _hostShown = "";

	private Color _hostNavColor;

	private DispatcherTimer? _friendStatusTimer;

	private bool _libraryBusy;

	private string _libraryShownFor = "";

	private int _librarySeason = int.MinValue;

	private static readonly (string Name, string Art, string Note)[] ComingGames = new (string, string, string)[0];

	private bool _deletingBuild;

	private bool _pauseForDeletion;

	private bool _scanning;

	private int _scanId;

	private int _selectionId;

	private FrameworkElement? _seasonDetail;

	private static readonly Dictionary<string, BitmapImage> ArtCache = new Dictionary<string, BitmapImage>();

	private bool _lookReady;

	private readonly List<(RadioButton Nav, Button Tab)> _lookTabs = new List<(RadioButton, Button)>();

	private Panel? _lookBuilds;

	private string _lookBuildsKey = "";

	private TextBlock? _lookChapter;

	private TextBlock? _lookTitle;

	private TextBlock? _lookMeta;

	private Image? _heroArt;

	private ScrollViewer? _lookStrip;

	private Action _refreshMode = () =>
	{
	};

	private Action _refreshVersion = () =>
	{
	};

	private static readonly Geometry MoreDots = Geometry.Parse("M3,10 H7 V14 H3 Z M10,10 H14 V14 H10 Z M17,10 H21 V14 H17 Z");

	private const double HarborCardWidth = 199.0;

	private TextBlock? _greeting;

	private bool _loadingMods;

	private static readonly string[] SkillNames = new string[10] { "Beginner", "Casual", "Relaxed", "Normal", "Average", "Skilled", "Tough", "Sweaty", "Pro", "Elite" };

	private bool _snowLoaded;

	private CancellationTokenSource? _modsSave;

	private int _modsRequest;

	private bool _savingMods;

	private bool _lateGame;

	private bool _doublePump;

	private int _bloom = 100;

	private int _confirmedMode;

	private bool _closingAfterSave;

	private const string CatPopular = "Popular";

	private const string CatOn = "Turned on";

	private const string CatAll = "All";

	private const string CatEvents = "Events";

	private const string CatMatch = "Match";

	private const string CatBots = "Bots";

	private const string CatBuild = "Building & moving";

	private const string CatLooks = "Looks & sound";

	private const string CatLocker = "Locker";

	private const string CatStw = "Save the World";

	private static readonly string[] ModCategories = new string[10] { "Popular", "Turned on", "Bots", "Match", "Building & moving", "Looks & sound", "Locker", "Save the World", "Events", "All" };

	private static readonly string[] PopularMods = new string[9] { "Bots", "Bot teammates", "Game mode", "Double Pump", "Siphon", "Confirm edit on release", "Turbo Building", "Field of view", "Full locker" };

	private static readonly Dictionary<string, (string Heading, string[] Mods)[]> ModGroups = new Dictionary<string, (string, string[])[]>
	{
		["Bots"] = new (string, string[])[3]
		{
			("Your team", new string[4] { "Bot teammates", "Smarter teammates", "Talk to your bots", "Bot friends" }),
			("Who you fight", new string[7] { "Bots", "Bots that join later", "Arena by skill", "Bot passiveness", "Bot starting shield", "Bot material drops", "Bot names" }),
			("Where they land", new string[2] { "Hot drops", "Bots at quiet places" })
		},
		["Match"] = new (string, string[])[4]
		{
			("How you start", new string[6] { "Game mode", "Starting loadout", "Chest weapon", "Inventory order", "Warmup length", "Join during the warmup" }),
			("Fighting", new string[4] { "Double Pump", "Gun bloom", "Respawn Again", "Glider redeploy" }),
			("Rewards", new string[7] { "Siphon", "Kill reward: materials", "Kill reward: ammo", "XP multiplier", "Earn V-Bucks in matches", "V-Bucks per elimination", "V-Bucks per win" }),
			("Island and server", new string[4] { "Event Menu", "Full snow map", "High-tick server", "Unseen storm recovery" })
		}
	};

	private List<ModCard> _modCards = new List<ModCard>();

	private string _modCategory = "Popular";

	private StackPanel? _modStore;

	private StackPanel? _modList;

	private TextBlock? _modCount;

	private TextBox? _modSearch;

	private WrapPanel? _modChips;

	private Grid? _modDrawerLayer;

	private Border? _modDrawer;

	private StackPanel? _modDrawerBody;

	private ScrollViewer? _modScroll;

	private readonly List<(FrameworkElement Row, Panel Home, int Index)> _modBorrowed = new List<(FrameworkElement, Panel, int)>();

	private ModCard? _modOpen;

	private static readonly PatchRelease[] PatchReleases = new PatchRelease[5]
	{
		new PatchRelease("0.3.4", "December 29, 2026", "First person and The End", "keyart-s10.jpg", Upcoming: false, new PatchSection[6]
		{
			new PatchSection("Mods", new string[11]
			{
				"Late Game plays like a competitive endgame: the last circles move across the map, Storm Surge strikes the players who dealt the least damage from Season 9 on, and bots tunnel and box up instead of running in the open.", "Bot passiveness: a slider for how often bots leave you alone and back out of a fight.", "Respawn Again: drop back in 3 seconds after you're eliminated, with everything you had, in every version from 7.00 on. Bots stay out. These matches pay no V-Bucks and don't count for your career.", "First Person: play Battle Royale through your own eyes. New and still being tried out: a season that doesn't take it keeps the usual camera.", "The End, Season X's finale, plays on 10.40 when you start it from the Event Menu. Everyone goes back to the lobby afterwards.", "Hamachi works for playing with friends, the same way as Radmin VPN. Use either one, or both at once: friends on your network show up by themselves.", "Pick your own V-Bucks: up to 5,000 for every bot you eliminate and up to 5,000 for a win. It counts for you alone. Friends in your match earn the usual amount.", "Bots peek over a wall cut on the slant, and rotate along the storm's edge in the last circles.", "Bot starting shield: choose how much shield, up to 100, every bot has in the air and lands with, in every mode, respawns included. Bots still find shields and heal up as usual.", "Bots that join later arrive with full shield and a random loadout, each at a place of its own, in every mode. In Late Game they dive to the emptiest part of the circle and box up.",
				"Mods have their own page in the sidebar: the most used ones first as pictures, everything else in short lists under clear headings, and one search for all of them."
			}),
			new PatchSection("Locker", new string[22]
			{
				"Custom skins for 8.51: a switch next to the build adds Project Retrac's 41 outfits, 90 emotes and more to your locker. RewyndFN downloads the pack for you (862 MB) and goes on by itself if the connection drops. It shows every file it adds, and switching it off puts the build back as it was. Playing with friends? Everyone needs it on, or everyone off.", "Host with Friends explains UPnP before it opens anything: what it is, which ports, the risks and how to stay safe. Read it to the end and hold the button for 3 seconds. Joining a friend has its own.", "The ports opened for your friends are closed again when you close RewyndFN, not only when you stop hosting.", "Season X: bots that went into the low gravity at the Zero Point keep fighting instead of walking up to you without a shot.", "Kill Effects: a new board in the Shop. Buy one of ten animated 3D effects with V-Bucks, from Uncommon to Legendary, and it plays where everyone you eliminate goes down, in every season. Walls and players in front of it hide it.", "My Locker in the Shop: take cosmetics out of your locker in RewyndFN and put them back whenever you like. You keep owning them.", "A tidier sidebar: six pages, with patch notes, logs, credits and reset under More. The Item Shop, Kill Effects, My Locker and Gamble share one row of tabs.", "Bots no longer build towers to the sky or stack one on another, stop at deadly edges, ramp down from high up, and may catch a deadly fall with a floor.", "Sprint By Default keeps you sprinting while you build, swing your pickaxe or hold a mouse button, in the older seasons too.", "Bots land on the island and stay on it instead of following you into the sea.",
				"Season X bots no longer turn into props in Moisty Palms.", "Bot friends are back in every season, Save the World teammates no longer crash 8.00 and later, and resetting a Battle Pass takes its rewards back.", "1.7.2's default outfit changes daily and is the same in the lobby and the match. Season 9's campfire challenge counts.", "Item returns never run out.", "Save the World heroes in Battle Royale wear the back bling you picked.", "The Battle Bundle is back beside the Battle Pass for players who had reset their pass.", "Ghoul Trooper's pink style goes to everyone who bought her in Season 1.", "Maya keeps the colour you picked in later seasons.", "Players on the Arena and cup leaderboards have names like real players do.", "Save the World heroes in your Battle Royale locker: the game only showed 28 of them whatever the season. Now every hero your build has shows up, over 200 in Chapter 2 Season 4, with the Xbox heroes added.",
				"New Item Shop bundles for exclusive skins, each in the builds that have it: iKONIK with Scenario, Prodigy, Carbon Commando, Stealth Reflex, Trilogy, Wildcat, Double Agent, Skull Squad, The Last Laugh and more.", "Career leaderboard: scores are now checked by the account server. Edited files no longer count, and impossible scores are removed. Your own Career page shows the checked numbers too."
			}),
			new PatchSection("Bots", new string[20]
			{
				"Sky bases, like the early seasons: up to four bots a match go to the edge of the next circle, build a base high in the sky and shoot down from it until the storm moves on.", "New bot building: full, diagonal and snake tarps, waterfalls down from height, side jumps to take height back, floors edited open on the way up, a floor under the cone on their box, and right-hand peeks. They also break a wall of your box, put their own there and come at you through it.", "Bots drop 30 of each material when they are eliminated, unless you set the slider yourself.", "Bot starting shield works in every season. In some the game took it away as the bots landed.", "Bots get siphon for henchmen and bosses too.", "Joining a friend no longer says that content is not installed, and the launcher tries again when the host's PC is slow to answer.", "Bots fight henchmen, guards and bosses, go after bosses on their own once they have the guns for it, and pick up what they drop, mythics first.", "Quick chat works with bots: call out that you need meds, shields, ammo, materials or a weapon, and the teammate who can spare it brings it. Ammo is for the gun in your hands.", "In 50v50 and Team Rumble, bots loot until the storm starts to move and pick up anyone on their side who is down close by.", "Bots follow you over a launch pad, yours or one that was already there, and use pads near them to get to the circle.",
				"A bot alone against several with nothing to build with crouches and waits until one shows, then comes up fighting.", "Bots caught by a boogie bomb strafe and jump while they dance.", "Bots no longer revive through a wall. They go round it, edit it open or break it, and no longer build one between you and them.", "Play with no internet: sign in once while online, and from then on the launcher opens straight into your player when there is no connection. Matches with bots work and your progress stays on your PC.", "If your internet drops while the launcher is open, Play carries on instead of sending you back to the sign-in.", "Get ready for offline, in Settings under Launcher, downloads what your installed builds still need.", "New Gamble page: put up to 8 skins or bundles you don't own on a prize wheel and spin for them, or drop up to 10 balls at once through the pegs to multiply your V-Bucks or lose them. Or play roulette on a full European table: chips on numbers, lines, corners, dozens or colours, at the real odds. It uses V-Bucks you earned, never real money, and the real odds are on the page.", "Free V-Bucks for everyone: take as many as you like in the Shop, or from the V-Bucks packs in RewyndFN's Store tab. They're only ever for your own profile.", "A new checkout for the V-Bucks packs in RewyndFN's Store tab: it fills the window, shows your pack, and counts up your new balance. Still free, and it never asks for a card.", "Cheat commands for everyone: switch them on in Mods, press F8 in a match you host and type cheat rewyndfncheats to see them all. A match you use them in doesn't count toward your Career, and they never run against real players."
			}),
			new PatchSection("Arena and tournaments", new string[2] { "The Compete tab: every tournament of your season is live all the time.", "Compete against bot rivals on the game's Arena and tournament leaderboards. Their scores change as they play. The launcher's Career page shows real players only." }),
			new PatchSection("Graphics and sound", new string[11]
			{
				"RewyndFN's own Visualize Sound Effects setting no longer takes your sound away. Turn it on in the game's settings and you see the signs and hear everything.", "Matches run smoother. The Tilted Menu, Bubble Builds, kill effects and the bus paint take far less of each frame, and the short freezes every few seconds are gone.", "Battle Bus customizer: see your bus in 3D and make it yours. Color its balloon, body, frame and gadgets, and add patterns or a rainbow. On versions that have them, fly the Christmas, Halloween, birthday or World Cup bus with its own music. It changes while you play, and only you see it.", "Bubble Builds: everything players build gets fat, simple shapes, in every version. Built pieces cast no shadow and the costly screen effects turn off for more FPS. The map keeps its shapes.", "Bots stop freezing behind their own walls and ramps. When they lose sight of you they open a window, step round, jump over the ramp, push you or search where you were.", "Bots spot a head over cover, fight the enemies they can see, and get their gun out right away.", "Gamble, Kill Effects and Free V-Bucks fill the whole screen, and roulette has a wide table layout.", "The Battle Bus customizer asks you to open RewyndFN first, then opens by itself when the game is up.", "The Shop's pages and your kill effect no longer fail to load with \"Invalid or expired access token\".", "100 more skins to pick as your profile icon, 175 in all.",
				"Custom bot sliders no longer mix with the Skill slider. Each slider sets its own skill, and Skill only counts on \"Skill level only\"."
			}),
			new PatchSection("Launcher and repair", new string[1] { "Set a download speed limit in the Library. It counts at once, also for a download that is running." })
		}),
		new PatchRelease("0.3.3", "December 26, 2026", "Your mods, your bots", "keyart-s8.jpg", Upcoming: false, new PatchSection[11]
		{
			new PatchSection("Mods", new string[20]
			{
				"Event Menu: press F2 in a match you host and a menu opens over the game. Start your version's live event now or in five minutes, hold the storm, tell the bots not to fight, and set the time of day. It is there by itself in versions with a live event; the Mods page can give you it in every version, on any key. A match whose bots were told not to fight pays no V-Bucks.", "The Library marks every version that has a live event, from the rocket launch to Galactus, and the launcher says so again when you press Play.", "Hot drops: name the places most bots land at, and how many of them go there.", "Bots at quiet places: some land at lone houses and spots without a name.", "Arena by skill: the higher your division, the better the bots you meet in Arena. Turn it off on the Mods page to keep your own bot skill.", "Every key in the launcher is a box now: click it and press any key or mouse button. Controller buttons work the same way: click, then press the button on your controller.", "Controllers: the right stick scrolls, and Start presses Play from any page.", "Two new looks for the whole launcher in Settings, Appearance. Showcase fills the window with your season's art and lines your builds up below it. Harbor has a slim rail, soft rounded cards and Play, builds and shop on one page. Every page and setting is in all three looks.", "Showcase takes on the colours of the season you pick.", "RewyndFN 14.10, 14.20, 14.30, 14.40, 14.50 and 14.60 are supported, with their shop, Battle Pass, challenges and events.",
				"Bots run from a grenade that lands beside them, and the winner dances.", "Gun bloom: a slider from no spread at all to twice the season's own, for every gun you hold in Battle Royale. It works mid-match, and friends in your match get the same.", "The Career page is rebuilt: your numbers in one row, the leaderboard right below, and beside it your next goals and your Arena and tournament rank. Click a player to see them next to you.", "Bots rush with more than one ramp: two or three side by side, ramps with floors under them, or ramps alone at a full sprint.", "The Events page of Mods lists the events your season had, such as 14 Days of RewyndFN, RewyndFrights and Birthday challenges. Turn each one on, off or give it dates.", "Pick any day of the season for your Item Shop, including the days of a big event.", "Inventory order: choose what each of the five slots is for, and what you pick up goes there.", "The scroll wheel can reset edits, edit, jump or place in every season, also the ones that can't bind it.", "No pre-edits: your edit key only edits a piece you look at.", "Edit on release, reset on release, Turbo Building and Sprint By Default now run inside the game instead of from the launcher, so they answer on the same frame. Click the key next to each to use your own bind."
			}),
			new PatchSection("Locker", new string[2] { "Full locker has a new option, Keep my own level: every cosmetic, with your own season level and pass to play for.", "Both Ghost and Shadow styles: finish an agent's mission for one side in Chapter 2 Season 2 and get the other side's style too." }),
			new PatchSection("Save the World", new string[10] { "Try bot teammates on the Mods page. This early feature is off by default. Turn it on before your next mission to fill empty spots with up to three heroes.", "Heroes join one at a time. If a friend joins, a bot steps out to keep the squad at four.", "Each hero takes a separate position behind you so you can see where you're aiming. Teammates regroup if a cliff or sealed base cuts them off.", "Teammates fight with a weapon similar to your best gun. Their eliminations count toward your challenges.", "Heroes use their own abilities when husks get close. If one ability can't start, they try another before going back to their gun.", "Teammates can place traps like yours on nearby walls and floors you built. They leave occupied and edited pieces alone.", "Downed bot heroes return to your side after a short wait. You don't need to stop defending the objective to revive them.", "Teammates' shots are now visible, with tracers, muzzle flash and reloads, and they use their abilities more often.", "Teammates sprint to keep up, repair damaged walls for free and edit through a wall that is in their way, then close it.", "Teammates turn smoothly to face a husk before shooting." }),
			new PatchSection("Host with Friends", new string[4] { "Bring your Save the World progress and Arena Hype to a friend's game, then bring your latest progress home when you leave. Both players should use the same RewyndFN version.", "The launcher saves a local copy of your co-op progress every minute. If the host goes offline, it can use the last saved copy.", "If the host can't accept your progress, you can cancel or join with the save already on that host.", "V-Bucks stay on each host. Bringing progress home won't pay out the same V-Bucks quest twice." }),
			new PatchSection("Bots", new string[33]
			{
				"Bots pick you up first. They no longer leave you down because an enemy is far away or because you are outside the next circle, as long as the storm leaves them the time, and they come from up to 150 m.", "Bots revive in Loot Lake: they wade to you instead of building a bridge over you.", "Lying down in water hides you from everyone who isn't close.", "Bots no longer break walls out of their pickaxe's reach.", "Your bot teammates stay closer and come back to you from anywhere on the map. One that is stuck far behind, where nobody sees it, catches up.", "Bots held up by a wall look for the door or the gap beside it and go through, and break the wall only when there is no way round.", "Bots find their way properly on 4.4 and 4.5, where they walked straight at everything.", "All of Chapter 2 Season 4, 14.10 to 14.60, downloads in the Library.", "Bots stuck on a mountain or in a building on their way to the circle get out sooner.", "Bots loot until they have something to fight with: two guns, a heal and a few chests, and they go farther for it.",
				"A hurt bot no longer runs across a field at you. With heals it backs off and heals, without any it breaks away behind cover or builds and fights on.", "The best builders crank sprint 90s and rush with four ramps side by side.", "Bots who are still in the air see where you land and drop on the chests and guns around you. Expect a race for the loot, and a pickaxe if you are slow.", "A bot on a roof walks to right above the chest and breaks down to it.", "Unarmed bots go for a gun nearby before anything else.", "RewyndFN 2.5 and the other builds before 4.0 no longer close seconds after the start on PCs with NVIDIA's app.", "Bots' ramp rushes no longer stop after the first ramp on flat ground.", "Bots hold their arms right while they build, and their blueprint shows the piece.", "Whoever finishes a bot gets the elimination, not the last one to land a first hit.", "Bots keep one building blueprint in hand instead of taking out a new one for every build.",
				"A server asset that fails to update keeps the files that were installed.", "Bots harvest with one smooth swing after another, jump fences at a run and keep moving in their box.", "Hard bots no longer beam you from across the map. Far shots with anything but a sniper miss more; up close they fight as hard as before.", "Choose how many extra Battle Royale bots glide in as players are eliminated and when they arrive.", "Enable voice orders to tell bot teammates to push, stay, revive you, bring heals or take high ground. Speech recognition runs on your PC and starts off.", "Smarter Teammates spaces out jumps and landing spots so squadmates can loot separate buildings.", "In Disco Domination, bots choose an active dance floor, stick with it and dance to capture it for their team.", "In Food Fight, bots defend their own mascot and keep firing at the opposing mascot when they reach it.", "Bot friends appear in the lobby with their outfits and stay on your team when the match starts.", "Bots jump from the ground once per jump and no longer build spiral staircases.",
				"Bot pickaxes deal 10 damage at close range. Thrown grenades now travel visibly and deal damage.", "Respawning or rebooting a bot no longer creates repeated drops of the same gun.", "Fixed a match server crash on 11.20 when loading a bot's outfit."
			}),
			new PatchSection("Arena and tournaments", new string[3] { "Arena and tournaments now count bot friends toward the required party size in Duos, Trios and Squads.", "Arena now records your points when you leave while bot teammates are still playing.", "The Career leaderboard arrows work again, and the Tournament board shows the cup for your selected season." }),
			new PatchSection("Graphics and sound", new string[2] { "Adjust Potato Graphics from 0 to 10 while playing. Higher settings soften textures, and 0 turns the effect off.", "Older builds can use their bundled audio runtime when Windows is missing it. This addresses missing sound on affected PCs, including in Season 8." }),
			new PatchSection("Testers", new string[3] { "The Tilted Menu now opens in DirectX 12 as well as DirectX 11.", "The Items page shows the current season's drops with in-game icons. Give an item to yourself or a bot, or place it on the ground.", "The Items page hides unnamed entries and groups Chug Splash and Floppers under Heals." }),
			new PatchSection("Match performance", new string[4] { "Adjusted how the game and local server share CPU time to reduce freezes and rubber-banding, especially on PCs with four to eight CPU threads.", "On 4.4.1, the match server allows more startup time on slower PCs before giving up.", "Turning off Late Game during warmup restores the normal Battle Bus route.", "RewyndFN 1.1 can now start a Save the World server." }),
			new PatchSection("Item Shop", new string[1] { "The Item Shop now rotates every three hours." }),
			new PatchSection("Launcher and repair", new string[10] { "The launcher no longer shows \"Cannot locate resource 'assets/hero-s14.jpg'\".", "Hosting for friends no longer fails with \"An error occurred while sending the request\" while the backend restarts.", "If Windows cannot load the accessibility component for tooltips, the launcher skips them for that session instead of repeatedly showing an error.", "Repair Files can run while the launcher stays open and your game downloads continue.", "Repair checks replacement files before installing them and only replaces missing or damaged files.", "If repair runs out of space, the launcher tells you which drive is full.", "Try Again now restarts a stopped local backend.", "Completed builds no longer appear paused in Downloads. The launcher also clears leftover download archives.", "Email sign-up no longer asks for a verification code.", "RewyndFN tries to recover a damaged profile from its backup. On 5.41, if both copies are unreadable, the affected profile starts fresh so you can sign in again." })
		}),
		new PatchRelease("0.3.2", "December 24, 2026", "Host with Friends and bots that listen", "keyart-s8.jpg", Upcoming: false, new PatchSection[14]
		{
			new PatchSection("Host with Friends", new string[5] { "A new page right under Home: start hosting, copy your code and see each step tick itself off", "See which friends are connected, the season they picked, their skins and their V-Bucks", "If something is wrong it says what, and how to fix it: your router, another version, a host that's away", "Joining a friend no longer shows \"refused this PC's servers (403)\": there is nothing to set up, the host's PC runs the match", "Friends in your matches get every skin (there's a switch, and they keep their own locker at home)" }),
			new PatchSection("Bots", new string[12]
			{
				"Talk to your bots: whisper a bot friend, or write in party chat. Follow me, stay, push, box me up, heal, drop a gun, heals or mats, loot, go to a place", "Bot friends accept your party invites and are on your team in Duos and Squads", "Many more edits: every window, half wall, door, arch, cone, stair and floor edit the build has, and not the same one twice in a row", "Bots re-edit quickly, close the wall behind them, and look through floors at whoever is above or below", "Siphon works for bots too: they get health and shield for eliminations", "Bots land at a chest of their own, near and far, and open it first; three or four hot zones every match", "A gun comes first, then shields: they look for potions, carry them and drink them. From Season 9 on they never did before", "The Floor is Lava: bots build up and across to stay over the lava instead of hopping on it", "Settings > Game shows every name bots play under, and you can add up to 200 of your own that turn up in your matches", "Bots go out of their way for better guns, swap out grey pistols and keep a rifle, shotgun or SMG in hand instead",
				"Bots build bigger boxes and move about in them, grow their towers with rooms and extra stories, and tarp in zigzags, long tunnels or on the cheap", "Land next to a bot with no gun and it races you for the loot, or comes at you with its pickaxe"
			}),
			new PatchSection("New bot options", new string[8] { "Bots that join later: extra bots glide into a new spot in groups as others go out. You pick how many and when", "Smarter teammates: they jump one by one, take their own buildings and keep apart instead of standing on you", "Talk to your bots out loud: say push, stay here, follow me, revive me, give me meds, high ground or go to a place. It runs on your PC only and is off until you turn it on", "Bot friends stand in your lobby as they should, and fill your party in Arena and tournament duos, trios and squads", "Disco Domination: bots go for the dance floors, dance and take them for their team. Food Fight: they guard their mascot and shoot the other one", "A bot's pickaxe does 10 damage and only from arm's length", "Grenades bots throw can be seen, and hurt", "Bots no longer jump twice in the air or float up over their own ramps, and the odd spiral stairs are gone" }),
			new PatchSection("Leaderboards, shop and looks", new string[4] { "Arena Hype and tournament leaderboards are full of bot players to climb past, in the game and on the Career page", "The Item Shop changes every 3 hours", "Potato Graphics: a slider from 0 to 10 that blurs every texture, live while you play", "Bubble Builds: puffy, simple builds, live while you play" }),
			new PatchSection("Tilted Menu (Testers)", new string[2] { "Items: every gun, heal, trap and item your season drops, with the game's own icons. Give them to yourself, your teammates, one bot or all of them", "The menu also shows when the game runs on DirectX 12" }),
			new PatchSection("Late Game and your game window", new string[3] { "Switching from Late Game back to Battle Royale while a match is starting no longer leaves the bus standing still over the map", "Late Game's bus starts right over the middle of the zone and its doors open at once, in the oldest seasons too", "RewyndFN no longer opens as a thin strip: a broken window size is repaired before it starts, and while you play" }),
			new PatchSection("Settings and missing files", new string[5] { "Your settings stay how you left them: changing one while the launcher was still opening no longer puts others back", "Each profile and Discord account keeps its own look and options, and a new profile starts with the ones you have", "The number of bots is remembered when you turn bots off, and a change made right before closing is saved", "If antivirus removes or blocks RewyndFN's files, Home says which one, how to allow it, and has a Repair files button", "Slow PCs get as long as they need: a match server that is still loading is no longer stopped halfway" }),
			new PatchSection("Signing in and finding a match", new string[6] { "Sign up and sign in with just your email and a password: no code to wait for", "No sound on PCs without the old DirectX runtime, like in Season 8: RewyndFN uses the build's own files", "5.41 and others: a profile file damaged on disk no longer keeps the lobby from loading. It is repaired from your cloud save by itself", "Signing in takes a fraction of the time and memory it did. That wait was behind many \"connection to the server failed\" messages, 9.10's too", "A backend that freezes is noticed and started again by itself", "If the backend is busy when a match starts, your last bots and settings are used instead of a match with nobody in it" }),
			new PatchSection("Real progression", new string[5] { "Full locker is off for new players, so your level, Battle Pass and challenges are yours to earn from the first match", "Turning Full locker off brings back your own level, pass and rewards instead of leaving you stuck at 100", "Accounts already stuck at 100 with Full locker off start that season fresh, unless you bought its Battle Pass", "Reset Progression, the red button under Patch Notes: start over your skins, levels and passes (all seasons or the ones you pick), V-Bucks, Save the World, career stats, all of Battle Royale, or everything", "It shows what you have, what goes and what stays, and only does it once you hold the button for 7 seconds" }),
			new PatchSection("Matches", new string[12]
			{
				"11.20 and 11.21: matches work again. The server crashed as the first bot spawned, which left you frozen on the spawn island", "1.1: the match server starts", "A download that finished no longer comes back as \"Paused 100%\", which could install the build twice", "Switching weapons and moving items in your inventory answers right away, also in a full lobby", "Spawn island: moving and jumping no longer rubber-bands while the bots come in, and the freeze just after you land there is gone", "A match is always found: if match hosting was switched off, Play turns it back on", "Save the World finds a server much faster and no longer gives up on \"Finding empty server\"", "Next matches start sooner on PCs with 24 GB of memory or more: Fast requeue is on by itself", "Season 1 builds before 1.10 host matches again", "8.00 no longer closes by itself after a few minutes",
				"The game no longer closes by itself now and then while it looks for a controller at the start", "A slow graphics card no longer closes the game with \"Application Hang Detected\""
			}),
			new PatchSection("Save the World", new string[1] { "The menu tabs are open from the start: the tutorial counts as done" }),
			new PatchSection("Locker and challenges", new string[5] { "The Item Shop's Featured Items are never empty, and their timer is right", "Exclusive outfits bought before the bundles get the rest of their set: back bling, pickaxe and glider", "Season 4: chests in Risky Reels, the Carbide and Omega posters, and the middle of named locations count", "Overtime: dancing inside the holographic Durrr Burger head counts", "\"With friends\" challenges count your bot squadmates as friends" }),
			new PatchSection("Mac and controllers", new string[3] { "RewyndFN for Mac: one small download to open once, updates come by themselves after that", "On Mac, a launcher that closes by itself says so and saves its logs for you to send", "PS4 and PS5 controllers, also through DS4Windows, are found when they connect late or sit on another slot" }),
			new PatchSection("Help", new string[2] { "Updates show their notes in a clean window that scrolls", "Logs you send now say why a match or a game crashed, with every address hidden" })
		}),
		new PatchRelease("0.3.1", "December 22, 2026", "Bots that build like players", "keyart-s10.jpg", Upcoming: false, new PatchSection[6]
		{
			new PatchSection("Bots", new string[21]
			{
				"Bots look up and down at what they shoot, swing at and build, and turn their bodies to it", "Bots push you when you're low or healing, with ramps, and go through your box to get to you", "Bots shoot out the floors and walls you stand on when you're above them", "Bots throw grenades they find, and use grenade and rocket launchers they pick up", "Bots hold high ground: they shoot down from towers, build out from the top, and some camp there", "Bots aim down sights with rifles and stop reloading to shoot you", "Bots crank real 90s, up to five stories, and take walls back", "Wall, cone and stair edits, now on 1.7.2 too: they peek from their own walls instead of breaking them", "Bots box up and edit a window to shoot from", "Bots pick up traps and launch pads, box you in with a trap, and fly to the circle on a pad",
				"Bots drive to the circle in ATKs, carts and Quadcrashers", "Bots pick up their team's Reboot Cards, take them to the van, and drop cards of their own", "Bots cross Loot Lake on floors and cones laid on the run, and ramp up the banks", "Bots build paths up mountains and cliffs, even with the storm coming, and run back down on ramps", "Bots swim and ramp out of deep water in Chapter 2", "Bots work loose when they're stuck: under stairs, in basements, against walls and at the map's edge", "Bots brake at cliffs and stop falling off them", "Every bot drops and glides its own way, and reaches out to open chests, ammo boxes and doors", "Bots always have shields and drink up to full", "Fill teammates do their own thing after landing and come back when you're hurt",
				"New hot zones and a new plan every match, with 150 more bot names"
			}),
			new PatchSection("New", new string[9] { "RewyndFN 10.40 is back, with no black hole, plus new builds: 12.40, 12.41, 12.50, 12.60 and 12.61", "Download builds in the Library, with live speed, time left, pause and resume", "Verify files checks every file of a build and repairs only the broken ones", "RewyndFN for Mac: a free installer, and updates install themselves on Mac and Linux", "Double Pump mod: swap between two shotguns and fire right away, in every season", "Henchmen and bosses are back in Chapter 2 Season 2", "Starter packs and exclusive sets rotate through the Item Shop as bundles", "Each profile keeps its own icon and settings, and extra profiles can be deleted", "Mac, Linux and PS4 icons on Home, and Sact's YouTube channel in Credits" }),
			new PatchSection("Testers", new string[7] { "Testers tab in Settings, with every tester feature in one place", "Tilted Menu: strong controller-style aim assist for mouse and keyboard, with a strength slider (bots only)", "Tilted Menu: Go to turns you to the bot, and the bot list holds still while you pick", "Tilted Menu: your switches come back after a respawn and in the next match, and work with friends on your team", "Save the World menu: pick any number of weapons, traps and resources, with their real pictures, and get them in one go", "The Ultimate Edition founder's pack in Save the World", "Your names come first when bots pick theirs" }),
			new PatchSection("Fixes", new string[14]
			{
				"The launcher opens again (0.3.0 could crash at start-up)", "Builds that showed \"in game\" but never opened start properly", "A game that is only slow is no longer closed with \"Application Hang Detected\"", "7.00 no longer sends you to an Epic Games sign-in", "No more \"Network failure when attempting to check platform restrictions\"", "Late Game bots have their shield while they glide in", "Bots no longer drop with an invisible glider", "Bots no longer start spectating you over and over", "Gold Agent styles show their gold in the locker, the lobby and in matches", "A download that can't start says why instead of sitting at 0%",
				"Turning Full locker off keeps the Battle Pass rewards you reached", "The Item Shop no longer shows up tiny in a smaller window", "Solo queues always fill to 1 against 99", "The leaderboard loads faster and puts far less load on the account server"
			}),
			new PatchSection("New, tell us how it goes", new string[7] { "Turbo Building down to 4 pieces a second, Confirm edit on release and Reset on release, on a controller too", "Bot friends: put bots in your in-game friends list and meet them in your matches", "Season 4 and 5 challenges that never moved: hoops, golf, the dance-off, the disco ball, the ATK and structure damage", "Builds you place are no longer lost now and then in a ramp rush", "Chapter 2's black hole intro is skipped", "\"Port 5595 is already in use\": the backend takes another port by itself", "Linux: sign-in connects past the proxy search, and says what's wrong when it can't" }),
			new PatchSection("Still coming", new string[2] { "Bot inventories you can see when you spectate them", "More of the launcher in the Aero style" })
		}),
		new PatchRelease("0.3.0", "December 20, 2026", "Smarter bots, any controller, exclusive skins", "keyart-s9.jpg", Upcoming: false, new PatchSection[7]
		{
			new PatchSection("New", new string[10] { "Patch Notes tab (you're reading it)", "11 new season themes, every theme card shows its season's key art", "Discord: a Join RewyndFN button on your activity card", "Kill rewards match mod: ammo and materials for each bot you eliminate", "All game modes and the original limited-time mode dates are on by default", "50 new legendary profile icons", "Career leaderboard: medals for the top three, glowing ranks for the top five and animated role badges", "Testers, Admins and Devs pick a colour for their leaderboard row", "Friends: animated role badges, and launcher friends are already friends in game when you play together", "Social links: add your YouTube, TikTok and Twitch in Account; they show on your career profile" }),
			new PatchSection("Item Shop", new string[4] { "Rebuilt 1:1 in the Aero style, fits any window and never shows empty grey tiles", "Exclusive skins: two platform and promo outfits in the daily items every day", "Season 1 builds show Season 2's shop instead of an empty page", "A new buy sound and a purchase screen in the shop's style" }),
			new PatchSection("Controllers", new string[5] { "Any controller works in game, wired or Bluetooth, with no DS4Windows needed", "No more inputs doubled, dropped or turned into mouse and keys", "PlayStation pads: L2 aims and R2 shoots, fully analog and never stuck half held", "No keyboard prompts mid-match when you play on a pad", "Tilted Menu opens with View + Menu on a pad" }),
			new PatchSection("Bots", new string[6] { "Bots sprint at real sprint speed and build as soon as a fight starts", "They box up to heal with the healing animation, and box in weak enemies", "Doors, windows and archways: they edit their own walls to peek and escape", "They crouch under low builds and deal with enemies hiding behind walls", "Tunnels into the circle, floor bridges over water, ramps down cliffs", "Epic's bots build again, and bots go for the Infinity Gauntlet" }),
			new PatchSection("Late Game", new string[3] { "No more landing bloodbath: bots spread over the whole circle", "The bus flies over the circle, and the loadout comes in a fixed order", "Bots rotate earlier and keep their tunnel while they move" }),
			new PatchSection("Tilted Menu", new string[4] { "The game no longer reacts to clicks and keys while the menu is open", "Drag the radar anywhere on the screen", "Works on DirectX 12 builds; aim never tilts the screen", "Options that didn't work are gone" }),
			new PatchSection("Fixes", new string[8] { "Fewer ping spikes: weapons load during the warmup, not mid-fight", "No more negative shield", "Sensitivity no longer changes with your frame rate", "6.20 server crash at match start and 6.x sign-in fixed", "Crash on newer CPUs fixed, and a reviving bot no longer ends the match", "Challenge, Fortbyte, punch card and limited-time mode fixes across seasons", "Dark tooltips in the launcher instead of the white box", "A red Close RewyndFN button on Home and in the sidebar while you play" })
		})
	};

	private bool _patchNotesBuilt;

	private const string SlotCodes = "0123456789ABCDEF";

	private string _starterSlots = "00000";

	private static readonly string[] ItemLabels = new string[16]
	{
		"Empty", "Assault rifle", "Pump shotgun", "SMG", "Tactical shotgun", "Pistol", "Minis x3", "Medkit", "Shield", "Sniper",
		"Rocket launcher", "Grenade launcher", "Burst rifle", "Epic assault rifle", "Scoped rifle", "Minigun"
	};

	private static readonly Dictionary<int, ImageSource> ItemImages = new Dictionary<int, ImageSource>();

	private string? _inviteCode;

	private bool _friendsBusy;

	private DispatcherTimer? _progressTimer;

	private readonly HashSet<string> _askedAbout = new HashSet<string>();

	private DispatcherTimer? _waitingTimer;

	private readonly HashSet<string> _radminFriended = new HashSet<string>();

	private bool _filesMissing;

	private DllTrouble? _checkedTrouble;

	private bool _repairing;

	private static Dictionary<string, string>? _iconNames;

	private readonly Stopwatch _playing = new Stopwatch();

	private bool _loadingTheme;

	private static readonly HttpClient ProfileHost = BackendHost.LocalClient(15);

	private bool _uploading;

	private readonly Dictionary<string, string> _backedUp = new Dictionary<string, string>();

	private Grid? _purchaseOverlay;

	private bool _purchaseBusy;

	private static readonly TimeSpan ResetHold = TimeSpan.FromSeconds(7L);

	private static readonly Color ResetRed = Color.FromRgb(byte.MaxValue, 31, 45);

	private static readonly Color ResetDark = Color.FromRgb(142, 6, 18);

	private static readonly ResetPart[] ResetParts = new ResetPart[5]
	{
		new ResetPart("skins", "Skins and locker", "IconShop", new string[3] { "Every outfit, back bling, pickaxe, glider, emote, wrap and loading screen you bought, were given or unlocked", "Full locker, Default Skins and Save the World skins are switched off", "Item Shop purchases can't be returned for V-Bucks afterwards" }, new string[3] { "The default look every player starts with", "Rewards of levels and Battle Passes you keep. Tick Levels too for an empty locker", "Your V-Bucks: skins are not refunded" }),
		new ResetPart("levels", "Levels and Battle Passes", "IconCredits", new string[4] { "Season level and XP back to level 1, Battle Pass back to tier 1 and not bought", "The rewards those levels and tiers gave", "That season's challenges and their progress", "Full locker is switched off" }, new string[3] { "Skins you bought in the Item Shop", "Seasons you don't pick", "V-Bucks you paid for a Battle Pass come back, less what its tiers paid you" }),
		new ResetPart("vbucks", "V-Bucks", "IconGrid", new string[2] { "Your whole V-Bucks balance, down to 0", "Returns for past purchases: nothing can be refunded for V-Bucks" }, new string[2] { "Everything you already bought", "You earn new V-Bucks by playing, as always" }),
		new ResetPart("stw", "Save the World", "IconHome", new string[3] { "Commander level, skill tree and research", "Heroes, survivors, defenders, schematics, llamas and resources", "Quests, storm shields, backpack, storage and the collection book" }, new string[3] { "Your founder's pack", "V-Bucks, banner and everything in Battle Royale", "Daily login days: today's reward can't be claimed twice" }),
		new ResetPart("stats", "Career stats", "IconCareer", new string[3] { "Matches, wins, eliminations and rating in every mode and season", "Your numbers on the leaderboard, the next time your profile syncs", "Victory umbrellas, if you also reset Skins" }, new string[2] { "Your skins, levels and V-Bucks", "Your playtime" })
	};

	private readonly HashSet<string> _resetPicked = new HashSet<string>();

	private readonly HashSet<int> _resetSeasons = new HashSet<int>();

	private readonly Dictionary<string, Action> _resetCards = new Dictionary<string, Action>();

	private ResetPreview? _resetPreview;

	private bool _resetEverything;

	private bool _resetRunning;

	private int _resetAsked;

	private Grid? _resetOverlay;

	private TextBlock? _resetSummary;

	private Border? _resetContinue;

	private WrapPanel? _resetPresets;

	private const double RouletteSize = 330.0;

	private const double BallTrack = 150.0;

	private const double BallPocket = 93.0;

	private const double BallDrops = 3.55;

	private const double BallRests = 4.85;

	private static readonly Color RouletteRed = Color.FromRgb(201, 53, 65);

	private static readonly Color RouletteBlack = Color.FromRgb(32, 34, 44);

	private static readonly Color RouletteGreen = Color.FromRgb(28, 143, 92);

	private bool _rouletteOpen;

	private int _chip = 100;

	private readonly List<(string On, int Amount)> _rouletteBets = new List<(string, int)>();

	private List<(string On, int Amount)> _rouletteLast = new List<(string, int)>();

	private readonly List<int> _rouletteNumbers = new List<int>();

	private int? _rouletteHit;

	private bool _rouletteSaidOld;

	private readonly RotateTransform _rouletteTurn = new RotateTransform();

	private readonly RotateTransform _ballTurn = new RotateTransform();

	private readonly TranslateTransform _ballOut = new TranslateTransform(0.0, -93.0);

	private Canvas? _rouletteWheel;

	private Canvas? _rouletteFelt;

	private Canvas? _rouletteChips;

	private readonly Dictionary<int, Border> _rouletteCells = new Dictionary<int, Border>();

	private WrapPanel? _chipRow;

	private WrapPanel? _rouletteTools;

	private WrapPanel? _rouletteRecent;

	private TextBlock? _rouletteHint;

	private Canvas? _rouletteBall;

	private static readonly Dictionary<string, (string Title, string Body)> SectionHelp = new Dictionary<string, (string, string)>
	{
		["SettingsProfileTab"] = ("General", "Your name, profile icon and how the launcher behaves. Point at a setting to see what it does."),
		["SettingsThemeTab"] = ("Appearance", "Colours and how much of the key art shows through. Changes apply right away."),
		["SettingsGameTab"] = ("Game", "The match server on this PC, performance, your screen and your controller. Mods have a page of their own."),
		["SettingsTesterTab"] = ("Testers", "Everything your Tester role gives you. Only Testers see this tab."),
		["SettingsLauncherTab"] = ("Account", "Who you're signed in as, your linked Discord and the roles it gives you.")
	};

	private bool _settingsUiHooked;

	private readonly List<RadioButton> _back = new List<RadioButton>();

	private readonly List<RadioButton> _forward = new List<RadioButton>();

	private RadioButton? _currentNav;

	private bool _historyMove;

	private bool _settingPlayLabel;

	private string _firstMatchKey = "";

	private ShopClient? _shop;

	private int _shopVbucks;

	private bool _shopLoading;

	private static readonly (string Version, int Build)[] Shops = new (string, int)[25]
	{
		("2.5", 3889387),
		("3.6", 4019403),
		("4.5", 4159770),
		("5.30", 4305896),
		("6.31", 4573279),
		("7.40", 5046157),
		("8.51", 6165369),
		("9.41", 7609292),
		("10.31", 8723043),
		("11.31", 10800459),
		("12.00", 11556442),
		("12.10", 11883027),
		("12.21", 12353830),
		("12.30", 12624643),
		("12.41", 12905909),
		("12.50", 13137020),
		("12.61", 13498980),
		("13.00", 13649278),
		("13.20", 13777676),
		("13.30", 13884634),
		("13.40", 14113327),
		("14.00", 14211474),
		("14.20", 14354056),
		("14.40", 14550713),
		("14.60", 14786821)
	};

	private DateTime _shopDue = DateTime.MaxValue;

	private DateTimeOffset? _shopRefreshes;

	private DispatcherTimer? _shopClock;

	private const double ShopSmallest = 0.7;

	private static readonly Dictionary<string, string[]> TileRarity = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
	{
		["Common"] = new string[5] { "#D9D9D9", "#B7BFC5", "#747A80", "#40464D", "#272834" },
		["Uncommon"] = new string[5] { "#A1FE00", "#61BF00", "#008005", "#024F03", "#023302" },
		["Rare"] = new string[5] { "#00FFFB", "#00AFFF", "#0058BF", "#00458A", "#1A2A39" },
		["Epic"] = new string[5] { "#EC26FF", "#CE59FF", "#762CD3", "#4C197B", "#2D2039" },
		["Legendary"] = new string[5] { "#FBC363", "#FF8B19", "#BF4F00", "#8A3C1D", "#381C17" },
		["Mythic"] = new string[5] { "#FFF0A6", "#E5C74F", "#BF9323", "#7C5D26", "#392C1A" },
		["Series"] = new string[5] { "#FF7B7B", "#E85A5A", "#B0303C", "#6F1E2F", "#2E1418" }
	};

	private static readonly Dictionary<string, (Brush Back, Brush Border, Brush Title)> TileBrushes = new Dictionary<string, (Brush, Brush, Brush)>(StringComparer.OrdinalIgnoreCase);

	private static readonly Brush TileBand = Frozen(new LinearGradientBrush(Color.FromArgb(112, 14, 32, 68), Color.FromArgb(143, 8, 20, 47), 90.0));

	private int _killEffect;

	private int _sideAsked;

	private string _sideShown = "";

	private string _lockerKind = "Outfit";

	private bool _sideBusy;

	private ShopClient? _side;

	private readonly DispatcherTimer _effectClock = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(36L)
	};

	private readonly List<(ImageBrush Brush, int Frame)> _effectFilms = new List<(ImageBrush, int)>();

	private const int FilmColumns = 8;

	private const int FilmRows = 8;

	private Action? _effectFit;

	private bool _effectFits;

	private static readonly (string Kind, string Name)[] LockerKinds = new (string, string)[9]
	{
		("Outfit", "Outfits"),
		("Back Bling", "Back Blings"),
		("Harvesting Tool", "Pickaxes"),
		("Glider", "Gliders"),
		("Contrail", "Contrails"),
		("Emote", "Emotes"),
		("Wrap", "Wraps"),
		("Loading Screen", "Loading Screens"),
		("Music", "Music")
	};

	private static readonly SocialKind[] SocialKinds = new SocialKind[3]
	{
		new SocialKind("youtube", "YouTube", "social-youtube.png", "#FF4E45", new Regex("^(@[A-Za-z0-9._-]{3,30}|UC[A-Za-z0-9_-]{22})$"), (string name) => (!name.StartsWith('@')) ? ("https://www.youtube.com/channel/" + name) : ("https://www.youtube.com/" + name), "youtube.com/@yourchannel"),
		new SocialKind("tiktok", "TikTok", "social-tiktok.png", "#FF5FA8", new Regex("^@[A-Za-z0-9._]{2,24}$"), (string name) => "https://www.tiktok.com/" + name, "tiktok.com/@yourname"),
		new SocialKind("twitch", "Twitch", "social-twitch.png", "#B07CFF", new Regex("^[a-z0-9_]{4,25}$"), (string name) => "https://www.twitch.tv/" + name, "twitch.tv/yourname")
	};

	private bool _loadingStwHeroes;

	private bool _givingFounders;

	private string? _seasonAppliedFor;

	private readonly Updates _updates = new Updates();

	private bool _updateOffered;

	private bool _checkingUpdates;

	private readonly Settings _settings;
	private readonly string _startupPage;

	private BuildInfo? _build;

	private GameSession? _client;

	private readonly DispatcherTimer _statusTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(2L)
	};

	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(2L)
	};

	private bool _loadingSettings = true;

	private Problem? _buildProblem;

	private Problem? _startProblem;

	private bool _renaming;

	private bool _playStarting;

	private string _serverState = "";

	private string _lastServerNotes = "";

	private readonly Dictionary<int, (int Restarts, int Players, int Pid)> _slotSeen = new Dictionary<int, (int, int, int)>();

	private LivePresence.Text? _livePresence;

	private DispatcherTimer? _presenceTimer;

	private CrosshairWindow? _crosshair;

	private static readonly string[] FeedSources = new string[4] { "LAUNCHER", "ENGINE", "BACKEND", "REWYNDFN" };

	private const int TailLines = 160;

	private string _lastLogText = "";

	private readonly DispatcherTimer _logTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(2L)
	};

	private static readonly Regex Addresses = new Regex("(?<![\\d.])(?!127\\.|0\\.)(?:25[0-5]|2[0-4]\\d|1?\\d?\\d)(?:\\.(?:25[0-5]|2[0-4]\\d|1?\\d?\\d)){3}(?![\\d.])", RegexOptions.Compiled);

	private bool _fullScreen;

	private bool _startupFitted;

	private Rect _restoreBounds;

	private WindowState _restoreState;

	private DispatcherTimer? _toastTimer;

	private static readonly string[] WhatsNew = new string[3] { "Two new launcher looks: Showcase and Harbor.", "RewyndFN 14.10 to 14.60, all of Chapter 2 Season 4.", "Mods and events have their own page." };

	private bool _glowing;

	private static bool MenuAllowed => GameMods.MenuAllowed;

	private static string[] CoreBotNames
	{
		get
		{
			if (_coreBotNames != null)
			{
				return _coreBotNames;
			}
			using Stream stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/bot-names.txt")).Stream;
			using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
			return _coreBotNames = streamReader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct()
				.OrderBy((string n) => n, StringComparer.OrdinalIgnoreCase)
				.ToArray();
		}
	}

	private BusDesign Bus
	{
		get
		{
			BusDesign bus = _settings.Bus;
			if (bus != null)
			{
				BusPart[] parts = bus.Parts;
				if (parts != null && parts.Length == 4)
				{
					return bus;
				}
			}
			return _settings.Bus = (_settings.Bus ?? BusDesign.Default(_settings.BusColor)).Checked(_settings.BusColor);
		}
	}

	private EventsApi.GameEvent? BusEvent
	{
		get
		{
			if (_settings.FriendAddress.Length <= 0)
			{
				EventsApi.BuildEvents events = _events;
				if ((object)events != null && events.Build == _build?.Changelist)
				{
					return events.Events.FirstOrDefault((EventsApi.GameEvent e) => e.Id.StartsWith("battleBus", StringComparison.Ordinal));
				}
			}
			return null;
		}
	}

	private bool UsesClassic
	{
		get
		{
			if (_settings.Theme.Preset == "fortnite-classic")
			{
				return Looks.Active.Length == 0;
			}
			return false;
		}
	}

	private bool? MyCustomSkins
	{
		get
		{
			BuildInfo build = _build;
			if ((object)build == null || build.Changelist != 6165369)
			{
				return null;
			}
			return RetracSkins.IsOn(build.Root);
		}
	}

	private bool EventMenuWanted
	{
		get
		{
			bool flag = _settings.FriendAddress.Length == 0;
			if (flag)
			{
				string eventMenu = _settings.EventMenu;
				bool flag2;
				if (!(eventMenu == "always"))
				{
					if (eventMenu == "off")
					{
						flag2 = false;
					}
					else
					{
						BuildInfo build = _build;
						flag2 = (object)build != null && LiveEvents.Of(build.Changelist).Count > 0;
					}
				}
				else
				{
					flag2 = true;
				}
				flag = flag2;
			}
			return flag;
		}
	}

	private string EventMenuKeyLabel => BindKeys.Label(_settings.EventMenuKey);

	private static bool VbucksAllowed
	{
		get
		{
			if (AccountService.SignedIn)
			{
				return !AccountService.PlayingLocally;
			}
			return false;
		}
	}

	private static string? Token
	{
		get
		{
			if (!AccountService.SignedIn)
			{
				return null;
			}
			return AccountService.Current?.SessionToken;
		}
	}

	private bool HostingAny => HostRuntime.Host.Servers.Slots.Any((ServerSlotView slot) => slot.ProcessId.HasValue);

	private bool GameRunning
	{
		get
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null)
				{
					return !process.HasExited;
				}
			}
			return false;
		}
	}

	private int OpenSeason
	{
		get
		{
			if (_librarySeason == int.MinValue)
			{
				return _build?.Season?.Number ?? 10;
			}
			return _librarySeason;
		}
	}

	private FontFamily Burbank => (FontFamily)PageShop.Resources["ShopBurbank"];

	private DllTrouble? DllTroubleNow
	{
		get
		{
			if (_settings.FriendAddress.Length > 0)
			{
				DllTrouble dllTrouble = HostRuntime.Host.DllTrouble;
				if ((object)dllTrouble != null && dllTrouble.Server)
				{
					return null;
				}
			}
			return HostRuntime.Host.DllTrouble;
		}
	}

	private bool BuildsBusy => _jobs.Values.Any((BuildJob job) => job.State == JobState.Running);

	private static string ResetUrl => $"http://127.0.0.1:{BackendService.Port}/rewyndhq/api/account/wipe";

	private int RouletteTotal => _rouletteBets.Sum(((string On, int Amount) bet) => bet.Amount);

	private bool InStore
	{
		get
		{
			if (NavGamble.IsChecked != true)
			{
				return NavVbucks.IsChecked == true;
			}
			return true;
		}
	}

	private string TesterFoundersMark => AccountService.Current?.Id + "/" + _settings.PlayerName;

	private bool HasTesterFounders => _settings.TesterFounders.Contains(TesterFoundersMark);

	private event Action? CustomSkinsChanged;

	private void HookAccountShell()
	{
		if (_accountHooked)
		{
			return;
		}
		_accountHooked = true;
		SettingsLauncherTab.Checked += (object _, RoutedEventArgs _) =>
		{
			BuildAccountPanel();
			Account? current2 = AccountService.Current;
			if (current2 != null && current2.IsDev)
			{
				LoadDevUsersAsync();
			}
		};
		UpdateDevBadge();
		BuildAccountPanel();
		if (!LauncherAccess.IsGatedLauncher && AccountService.ServerConfigured && AccountService.SignedIn)
		{
			DispatcherTimer dispatcherTimer = new DispatcherTimer();
			Account? current = AccountService.Current;
			dispatcherTimer.Interval = TimeSpan.FromMinutes((current != null && current.IsTester) ? 10 : 45);
			DispatcherTimer roles = dispatcherTimer;
			roles.Tick += async (object? _, EventArgs _) =>
			{
				await RefreshAccountAsync();
			};
			Closed += (object? _, EventArgs _) =>
			{
				roles.Stop();
			};
			roles.Start();
		}
		RefreshAccountAsync();
		if (AccountService.PlayingLocally)
		{
			Loaded += (object _, RoutedEventArgs _) =>
			{
				ShowToast("You're offline. Matches with bots work, and your progress stays on this PC.");
			};
		}
	}

	private bool GoOffline()
	{
		if (AccountService.LocalName(_settings).Length == 0 || AccountService.OpenLocalPlayer(_settings) != null)
		{
			return false;
		}
		Log.Write("account: the accounts server can't be reached, carrying on offline");
		FriendsButton.Visibility = Visibility.Collapsed;
		HideOnlineCount();
		UpdateDevBadge();
		BuildAccountPanel();
		ShowToast("You're offline. Matches with bots work, and your progress stays on this PC.");
		return true;
	}

	private async Task GoOnlineAsync()
	{
		GameSession client = _client;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null && !process.HasExited)
			{
				goto IL_003b;
			}
		}
		if (!_playStarting)
		{
			AccountService.LeaveLocalPlayer(_settings);
			bool flag = await AccountService.ValidateAsync();
			if (!flag && GoOffline())
			{
				ShowToast("Still no connection. You can keep playing offline.");
				return;
			}
			if (!flag || !AccountService.AccountVerified || AccountService.NeedsStarterPack)
			{
				ReturnToSignIn();
				return;
			}
			UpdatePlaytime(finish: true);
			_sessionEnded = true;
			MainWindow mainWindow = new MainWindow(_settings);
			Application.Current.MainWindow = mainWindow;
			mainWindow.Show();
			Close();
			return;
		}
		goto IL_003b;
		IL_003b:
		ShowToast("Close RewyndFN first.");
	}

	private async Task PrepareOfflineAsync(Button button)
	{
		if (_preparingOffline)
		{
			return;
		}
		GameSession client = _client;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null && !process.HasExited)
			{
				ShowToast("Close RewyndFN first.");
				return;
			}
		}
		_preparingOffline = true;
		button.IsEnabled = false;
		object label = button.Content;
		try
		{
			List<LibraryBuild> builds = _settings.Library.Where((LibraryBuild b) => Directory.Exists(b.Root)).DistinctBy((LibraryBuild b) => b.Root, StringComparer.OrdinalIgnoreCase).ToList();
			if (builds.Count == 0)
			{
				ShowToast("Add a build in the Library first.");
				return;
			}
			LauncherHost host = HostRuntime.Host;
			List<string> missed = new List<string>();
			for (int i = 0; i < builds.Count; i++)
			{
				button.Content = $"Getting {builds[i].Version} ready ({i + 1} of {builds.Count})";
				LibraryBuild build = builds[i];
				if ((await Task.Run(() => host.ServerAssets.EnsureAsync(build.Root, build.Changelist, host.Settings.Servers.DownloadServerAssets, CancellationToken.None))).StartsWith("skipped", StringComparison.Ordinal))
				{
					missed.Add(build.Version);
				}
			}
			ShowToast((missed.Count == 0) ? $"Ready for offline: {builds.Count} build{((builds.Count == 1) ? "" : "s")}." : $"{builds.Count - missed.Count} of {builds.Count} builds are ready. Not finished: {string.Join(", ", missed.Take(5))}. Check your internet and try again.");
		}
		catch (Exception ex)
		{
			Log.Write("offline: " + ex.Message);
			ShowToast("Couldn't finish. Try again.");
		}
		finally
		{
			_preparingOffline = false;
			button.Content = label;
			button.IsEnabled = true;
		}
	}

	private async Task RefreshAccountAsync()
	{
		try
		{
			if (AccountService.ServerConfigured && AccountService.SignedIn)
			{
				bool flag = AccountService.ConsumeStartupCheck();
				if (!flag)
				{
					flag = await AccountService.ValidateAsync();
				}
				if (!flag && !AccountService.SignedIn)
				{
					SignOutToGate();
					return;
				}
				UpdateDevBadge();
				BuildAccountPanel();
				ShowPendingWarning();
			}
		}
		catch (Exception ex)
		{
			Log.Write("account refresh failed: " + ex.Message);
		}
	}

	private void UpdateDevBadge()
	{
		Account current = AccountService.Current;
		DevBadge.Visibility = ((current == null || !current.IsDev) ? Visibility.Collapsed : Visibility.Visible);
		string text;
		if (current != null && current.IsDev)
		{
			text = null;
		}
		else if (LauncherAccess.IsGatedLauncher)
		{
			text = "public";
		}
		else if ((current != null && current.Access?.Admin == true) || (current != null && current.Access?.Owner == true))
		{
			text = "admin";
		}
		else
		{
			text = (GameMods.VerifiedTester ? "tester" : null);
		}
		if (_lastMenuAccess != MenuAllowed && AdvancedRows != null)
		{
			bool num = _lastMenuAccess == false && MenuAllowed;
			_lastMenuAccess = MenuAllowed;
			UpdateTesterTab();
			if (num)
			{
				GiveTesterFoundersAsync();
			}
		}
		_chipChannel = text;
		UpdateFreeVbucks();
		TesterChip.Visibility = ((text == null) ? Visibility.Collapsed : Visibility.Visible);
		if (text != null)
		{
			bool flag = text == "admin";
			TextBlock testerChipText = TesterChipText;
			string text2;
			if (flag)
			{
				text2 = "ADMIN LAUNCHER";
			}
			else
			{
				text2 = (LauncherAccess.IsGatedLauncher ? "TESTER LAUNCHER" : "TESTER TOOLS");
			}
			testerChipText.Text = text2;
			Color color = (Color)ColorConverter.ConvertFromString(flag ? "#4CAD34" : "#FDD0E5");
			TesterChip.Background = new SolidColorBrush(color);
			TesterChipText.Foreground = new SolidColorBrush(flag ? Color.FromRgb(10, 36, 8) : Color.FromRgb(58, 20, 40));
			string text3 = (flag ? "Admin Launcher" : "Tester Launcher");
			Button testerChip = TesterChip;
			object toolTip;
			if (LauncherAccess.IsGatedLauncher)
			{
				toolTip = "You're in the " + text3;
			}
			else
			{
				toolTip = (flag ? "Open the Admin Launcher" : "Open tester settings here");
			}
			testerChip.ToolTip = toolTip;
		}
	}

	private void OnTesterChip(object sender, RoutedEventArgs e)
	{
		if (LauncherAccess.IsGatedLauncher)
		{
			return;
		}
		if (_chipChannel == "tester")
		{
			if (!GameMods.VerifiedTester)
			{
				UpdateDevBadge();
			}
			else
			{
				OpenTesterTab();
			}
		}
		else
		{
			if (_chipChannel != "admin")
			{
				return;
			}
			string text = GatedLauncherPath("Admin");
			if (text != null)
			{
				try
				{
					Process.Start(new ProcessStartInfo(text)
					{
						UseShellExecute = true
					});
					return;
				}
				catch (Exception ex)
				{
					ShowToast("Couldn't open the Admin Launcher: " + ex.Message);
					return;
				}
			}
			LauncherDialog.Show(this, "Admin Launcher", "The Admin Launcher isn't installed on this PC.", Color.FromRgb(76, 173, 52), 0, "Got it");
		}
	}

	private static string? GatedLauncherPath(string channel)
	{
		string text = "RewyndFN-" + channel + ".exe";
		return new string[3]
		{
			System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "RewyndFN " + channel, text),
			System.IO.Path.Combine(AppContext.BaseDirectory, "RewyndFN-" + channel, text),
			System.IO.Path.Combine(AppContext.BaseDirectory, text)
		}.FirstOrDefault(File.Exists);
	}

	private static string ProviderLabel(string p)
	{
		if (p == "discord")
		{
			return "Discord";
		}
		return "Email";
	}

	private static string TierUnlocks(string tier)
	{
		return tier switch
		{
			"dev" => "Everything, plus the player list below and developer tools.", 
			"admin" => "Everything, plus the player list below.", 
			"staff" => "Tester and staff tools.", 
			"paid" => "Tester tools, supporter cosmetics and the Founders badge.", 
			"tester" => "Tester tools are included here. Choose Tester Tools at the top of the launcher.", 
			_ => "The public release. Link Discord to pick up tester or supporter roles from our server.", 
		};
	}

	private void BuildAccountPanel()
	{
		AccountPanel.Children.Clear();
		Account current = AccountService.Current;
		if (AccountService.PlayingLocally)
		{
			DevPanel.Visibility = Visibility.Collapsed;
			AccountPanel.Children.Add(Muted("Local player · " + _settings.PlayerName + " · Saved on this PC"));
			AccountPanel.Children.Add(Muted("Friends, role tools, downloads and updates come back when you're online."));
			Button online = MakeButton("Go online", null);
			online.Click += async (object _, RoutedEventArgs _) =>
			{
				online.IsEnabled = false;
				try
				{
					await GoOnlineAsync();
				}
				finally
				{
					online.IsEnabled = true;
				}
			};
			AccountPanel.Children.Add(online);
			return;
		}
		if (current == null || !AccountService.SignedIn)
		{
			AccountPanel.Children.Add(Muted("You're not signed in."));
			AccountPanel.Children.Add(MakeButton("Sign in", (object _, RoutedEventArgs _) =>
			{
				SignOutToGate();
			}));
			return;
		}
		Border border = new Border
		{
			Background = (Brush)FindResource("PanelBrush"),
			BorderBrush = (Brush)FindResource("LineBrush"),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(14.0),
			Padding = new Thickness(20.0),
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		};
		StackPanel stackPanel = (StackPanel)(border.Child = new StackPanel());
		DockPanel dockPanel = new DockPanel();
		Button button = MakeButton("Sign out", (object _, RoutedEventArgs _) =>
		{
			SignOutToGate();
		});
		DockPanel.SetDock(button, Dock.Right);
		button.VerticalAlignment = VerticalAlignment.Center;
		dockPanel.Children.Add(button);
		if (current.IsDev)
		{
			Button button2 = MakeButton("Open Dev Console", async (object _, RoutedEventArgs _) =>
			{
				await OpenDeveloperConsoleAsync();
			});
			button2.Margin = new Thickness(8.0, 0.0, 10.0, 0.0);
			button2.VerticalAlignment = VerticalAlignment.Center;
			DockPanel.SetDock(button2, Dock.Right);
			dockPanel.Children.Add(button2);
		}
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(new TextBlock
		{
			Text = current.DisplayName,
			FontSize = 20.0,
			FontWeight = FontWeights.Bold
		});
		stackPanel2.Children.Add(Muted("Signed in with " + ProviderLabel(current.Provider)));
		dockPanel.Children.Add(stackPanel2);
		stackPanel.Children.Add(dockPanel);
		if (!string.IsNullOrEmpty(current.DiscordId))
		{
			stackPanel.Children.Add(Row("Discord", new TextBlock
			{
				Text = (string.IsNullOrEmpty(current.DiscordName) ? "Linked" : ("@" + current.DiscordName)),
				FontSize = 14.0,
				FontWeight = FontWeights.SemiBold,
				VerticalAlignment = VerticalAlignment.Center
			}));
		}
		else
		{
			Button link = MakeButton("Link Discord", null);
			link.Click += async (object _, RoutedEventArgs _) =>
			{
				link.IsEnabled = false;
				link.Content = "Finish in your browser…";
				AccountService.Result result = await AccountService.LinkDiscordAsync();
				if (!result.Ok)
				{
					ShowToast(result.Error ?? "Discord linking failed.");
				}
				else
				{
					ShowToast("Discord linked.");
				}
				UpdateDevBadge();
				BuildAccountPanel();
			};
			link.HorizontalAlignment = HorizontalAlignment.Left;
			stackPanel.Children.Add(Row("Discord", link));
		}
		Button prepare = MakeButton("Get ready for offline", null);
		prepare.ToolTip = "Downloads what matches on your installed builds still need, so they work without internet.";
		prepare.Click += async (object _, RoutedEventArgs _) =>
		{
			await PrepareOfflineAsync(prepare);
		};
		prepare.HorizontalAlignment = HorizontalAlignment.Left;
		stackPanel.Children.Add(Row("Offline play", prepare));
		stackPanel.Children.Add(SocialLinksSection());
		AccountPanel.Children.Add(border);
		DevPanel.Visibility = ((!current.IsDev) ? Visibility.Collapsed : Visibility.Visible);
	}

	private void SignOutToGate()
	{
		GameSession client = _client;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null && !process.HasExited)
			{
				goto IL_0024;
			}
		}
		if (_playStarting)
		{
			goto IL_0024;
		}
		goto IL_0029;
		IL_0024:
		GameSession.StopAll();
		goto IL_0029;
		IL_0029:
		UpdatePlaytime(finish: true);
		if (AccountService.PlayingLocally)
		{
			AccountService.LeaveLocalPlayer(_settings);
		}
		else
		{
			AccountService.SignOut();
		}
		ReturnToSignIn();
	}

	private void ReturnToSignIn()
	{
		try
		{
			SignInWindow signInWindow = new SignInWindow(_settings);
			Application.Current.MainWindow = signInWindow;
			signInWindow.Show();
			Close();
		}
		catch (Exception value)
		{
			Log.Write($"sign-out to gate failed: {value}");
		}
	}

	private async Task OpenDeveloperConsoleAsync()
	{
		string url = HostRuntime.Host.Backend.AdminPanelUrl;
		if (url == null)
		{
			ShowToast("Start the local backend first.");
			return;
		}
		try
		{
			LauncherAccess.Grant item = (await LauncherAccess.RequestAsync()).Item1;
			if ((object)item == null || !item.Access.Dev)
			{
				ShowToast("A verified Dev session is required.");
				return;
			}
			using HttpClient client = BackendHost.LocalClient(8);
			client.DefaultRequestHeaders.Add("x-rewyndhq-grant", item.Token);
			using HttpResponseMessage reply = await client.PostAsync(url + "/launch", null);
			reply.EnsureSuccessStatusCode();
			using JsonDocument jsonDocument = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
			string stringToEscape = jsonDocument.RootElement.GetProperty("ticket").GetString();
			string text = url + "?open=" + Uri.EscapeDataString(stringToEscape);
			string text2 = new Environment.SpecialFolder[2]
			{
				Environment.SpecialFolder.ProgramFilesX86,
				Environment.SpecialFolder.ProgramFiles
			}.Select((Environment.SpecialFolder folder) => System.IO.Path.Combine(Environment.GetFolderPath(folder), "Microsoft\\Edge\\Application\\msedge.exe")).FirstOrDefault(File.Exists);
			if (text2 == null)
			{
				Process.Start(new ProcessStartInfo(text)
				{
					UseShellExecute = true
				});
			}
			else
			{
				Process.Start(new ProcessStartInfo(text2)
				{
					ArgumentList = 
					{
						"--app=" + text,
						"--window-size=1260,820"
					}
				});
			}
		}
		catch
		{
			ShowToast("Could not verify the developer console. Check your session and local backend.");
		}
	}

	private async Task LoadDevUsersAsync()
	{
		if (_devLoading)
		{
			return;
		}
		Account a = AccountService.Current;
		if (a == null || !a.IsDev)
		{
			return;
		}
		_devLoading = true;
		DevPanel.Children.Clear();
		if (a.IsDev)
		{
			AddCustomPaksSection();
		}
		AddTesterBuildsSection();
		if (!a.IsOwner)
		{
			_devLoading = false;
			return;
		}
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 30.0, 0.0, 0.0)
		};
		Button button = MakeButton("Refresh", (object _, RoutedEventArgs _) =>
		{
			LoadDevUsersAsync();
		});
		DockPanel.SetDock(button, Dock.Right);
		button.VerticalAlignment = VerticalAlignment.Center;
		dockPanel.Children.Add(button);
		if (a.IsOwner)
		{
			Button button2 = MakeButton("Unban everyone", async (object _, RoutedEventArgs _) =>
			{
				if (LauncherDialog.Ask(this, "Unban everyone?", "Every banned and hardware-banned player can sign in and play again, and their PCs, Discord and emails are taken off the blocklist. You can ban anyone again afterwards.", "Unban everyone", "Cancel", LauncherDialog.Red))
				{
					string text3 = AccountService.Current?.SessionToken;
					if (text3 != null)
					{
						var (flag, num2, num3, text4) = await RemoteAccounts.UnbanAll(text3);
						ShowToast(flag ? $"Unbanned {num2} account{((num2 == 1) ? "" : "s")} and cleared {num3} blocked identifier{((num3 == 1) ? "" : "s")}." : (text4 ?? "Couldn't unban."));
						if (flag)
						{
							LoadDevUsersAsync();
						}
					}
				}
			});
			DockPanel.SetDock(button2, Dock.Right);
			button2.VerticalAlignment = VerticalAlignment.Center;
			button2.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			dockPanel.Children.Add(button2);
		}
		TextBlock textBlock = new TextBlock
		{
			Text = "PLAYERS",
			Margin = new Thickness(0.0)
		};
		textBlock.SetResourceReference(FrameworkElement.StyleProperty, "SectionTitle");
		dockPanel.Children.Add(textBlock);
		DevPanel.Children.Add(dockPanel);
		TextBlock status = Muted("Loading…");
		DevPanel.Children.Add(status);
		TextBox search = new TextBox
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			FontSize = 13.0
		};
		search.SetResourceReference(Control.ForegroundProperty, "PaperBrush");
		search.SetResourceReference(TextBoxBase.CaretBrushProperty, "PaperBrush");
		search.SetResourceReference(Control.BackgroundProperty, "InkBrush");
		search.SetResourceReference(Control.BorderBrushProperty, "LineBrush");
		search.Tag = "Search players by name or Discord ID";
		DevPanel.Children.Add(WithPlaceholder(search, "Search players by name or Discord ID…"));
		WrapPanel tabs = new WrapPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		DevPanel.Children.Add(tabs);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
		};
		DevPanel.Children.Add(stackPanel);
		_devSearch = search;
		_devRows = stackPanel;
		_devFilter = "all";
		try
		{
			var (list, text) = await RemoteAccounts.DevUsers(a.SessionToken, (int count) =>
			{
				status.Text = $"Loading… {count:N0} accounts so far";
			});
			if (list == null)
			{
				status.Text = text ?? "Couldn't load players.";
				return;
			}
			_devUsers = list;
			_devStatusText = $"{list.Count:N0} accounts / {Enumerable.Count(list, (RemoteAccounts.DevUser u) => u.DiscordId != null):N0} with Discord linked";
			status.Text = _devStatusText;
			_devStatus = status;
			List<(string, string)> list2 = new List<(string, string)>
			{
				("all", "All"),
				("dev", "Dev"),
				("admin", "Admin"),
				("tester", "Tester"),
				("public", "Public")
			};
			if (a.IsDev)
			{
				list2.Add(("banned", "Banned"));
			}
			foreach (var item2 in list2)
			{
				string id = item2.Item1;
				string item = item2.Item2;
				string text2 = id;
				int num;
				if (text2 == "all")
				{
					num = Enumerable.Count(list, (RemoteAccounts.DevUser u) => !IsBannedUser(u));
				}
				else
				{
					num = ((!(text2 == "banned")) ? Enumerable.Count(list, (RemoteAccounts.DevUser u) => !IsBannedUser(u) && LauncherFor(u) == id) : Enumerable.Count(list, IsBannedUser));
				}
				int value = num;
				Button button3 = MakeButton($"{item} ({value})", null);
				button3.Padding = new Thickness(12.0, 4.0, 12.0, 4.0);
				button3.FontSize = 12.0;
				button3.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
				button3.Tag = id;
				string tabId = id;
				button3.Click += (object _, RoutedEventArgs _) =>
				{
					_devFilter = tabId;
					_devShown = 100;
					MarkDevTab(tabs);
					RenderDevUsers();
				};
				tabs.Children.Add(button3);
			}
			MarkDevTab(tabs);
			DispatcherTimer delay = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(180L)
			};
			delay.Tick += (object? _, EventArgs _) =>
			{
				delay.Stop();
				_devShown = 100;
				if (search.IsLoaded)
				{
					RenderDevUsers();
				}
			};
			search.TextChanged += (object _, TextChangedEventArgs _) =>
			{
				delay.Stop();
				delay.Start();
			};
			RenderDevUsers();
		}
		catch (Exception ex)
		{
			status.Text = "Couldn't load players.";
			Log.Write("dev list failed: " + ex.Message);
		}
		finally
		{
			_devLoading = false;
		}
	}

	private void MarkDevTab(Panel tabs)
	{
		foreach (Button item in tabs.Children.OfType<Button>())
		{
			bool flag = object.Equals(item.Tag, _devFilter);
			if (flag)
			{
				item.SetResourceReference(Control.BorderBrushProperty, "AccentBrush");
			}
			else
			{
				item.ClearValue(Control.BorderBrushProperty);
			}
			if (flag)
			{
				item.SetResourceReference(Control.ForegroundProperty, "AccentBrush");
			}
			else
			{
				item.ClearValue(Control.ForegroundProperty);
			}
			item.FontWeight = (flag ? FontWeights.Bold : FontWeights.Normal);
		}
	}

	private static string LauncherFor(RemoteAccounts.DevUser u)
	{
		string entitlement = u.Entitlement;
		if ((entitlement == "owner" || entitlement == "dev") ? true : false)
		{
			return "dev";
		}
		if (u.Entitlement == "admin")
		{
			return "admin";
		}
		bool flag;
		switch (u.Entitlement)
		{
		case "tester":
		case "paid":
		case "staff":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return "tester";
		}
		return "public";
	}

	private void RenderDevUsers()
	{
		if (_devRows == null)
		{
			return;
		}
		_devRows.Children.Clear();
		string q = (_devSearch?.Text ?? "").Trim().ToLowerInvariant();
		List<RemoteAccounts.DevUser> list = (from u in _devUsers.Where((RemoteAccounts.DevUser u) =>
			{
				bool num;
				if (!(_devFilter == "banned"))
				{
					if (IsBannedUser(u))
					{
						goto IL_0064;
					}
					if (_devFilter == "all")
					{
						goto IL_005c;
					}
					num = LauncherFor(u) == _devFilter;
				}
				else
				{
					num = IsBannedUser(u);
				}
				if (num)
				{
					goto IL_005c;
				}
				goto IL_0064;
				IL_0064:
				return false;
				IL_005c:
				return Match(u);
			})
			orderby u.LastSeen ?? u.CreatedAt.GetValueOrDefault() descending
			select u).ToList();
		foreach (RemoteAccounts.DevUser item in list.Take(_devShown))
		{
			_devRows.Children.Add(DevRow(item));
		}
		if (list.Count > _devShown)
		{
			Button button = MakeButton($"Show 100 more ({list.Count - _devShown:N0} left)", (object _, RoutedEventArgs _) =>
			{
				_devShown += 100;
				RenderDevUsers();
			});
			button.HorizontalAlignment = HorizontalAlignment.Center;
			button.Margin = new Thickness(0.0, 14.0, 0.0, 0.0);
			_devRows.Children.Add(button);
		}
		if (_devStatus != null)
		{
			_devStatus.Text = ((list.Count == _devUsers.Count) ? _devStatusText : $"{list.Count:N0} of {_devUsers.Count:N0} accounts match");
		}
		bool Match(RemoteAccounts.DevUser u)
		{
			if (q.Length != 0 && !u.DisplayName.ToLowerInvariant().Contains(q))
			{
				string? discordName = u.DiscordName;
				if (discordName == null || !discordName.ToLowerInvariant().Contains(q))
				{
					string? discordId = u.DiscordId;
					if (discordId == null || !discordId.Contains(q))
					{
						return u.Id.ToLowerInvariant().Contains(q);
					}
				}
			}
			return true;
		}
	}

	private static bool IsBannedUser(RemoteAccounts.DevUser u)
	{
		if (!u.Banned)
		{
			return u.HardwareBanned;
		}
		return true;
	}

	private static Grid WithPlaceholder(TextBox box, string placeholder)
	{
		Grid grid = new Grid();
		TextBlock hint = new TextBlock
		{
			Text = placeholder,
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false,
			FontSize = 13.0,
			Opacity = 0.5
		};
		hint.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		box.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			Sync();
		};
		grid.Children.Add(box);
		grid.Children.Add(hint);
		return grid;
		void Sync()
		{
			hint.Visibility = ((!string.IsNullOrEmpty(box.Text)) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private void AddCustomPaksSection()
	{
		CustomPaks.Pack pack = CustomPaks.Omen;
		TextBlock textBlock = new TextBlock
		{
			Text = "CUSTOM PAK SKINS (3.6, DEV ONLY)",
			Margin = new Thickness(0.0, 30.0, 0.0, 0.0)
		};
		textBlock.SetResourceReference(FrameworkElement.StyleProperty, "SectionTitle");
		DevPanel.Children.Add(textBlock);
		DevPanel.Children.Add(Muted("Copies Omen's skin paks (pakchunk2000 and 2001) into your 3.6 build and gives your account its custom skins. Only your locker gets them, only 3.6 shows them, and the shop never sells them. Remove deletes only the copies RewyndFN made."));
		if (_customPakSource == null)
		{
			_customPakSource = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "OmenPaks");
		}
		TextBlock source = Muted("Paks folder: " + _customPakSource);
		TextBlock status = Muted("");
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		Button element = MakeButton("Choose folder…", (object _, RoutedEventArgs _) =>
		{
			OpenFolderDialog openFolderDialog = new OpenFolderDialog
			{
				Title = "The folder with pakchunk2000 and pakchunk2001"
			};
			if (openFolderDialog.ShowDialog(this) == true)
			{
				_customPakSource = openFolderDialog.FolderName;
				source.Text = "Paks folder: " + _customPakSource;
			}
		});
		Button install = null;
		Button remove = null;
		install = MakeButton("Install + give skins", async (object _, RoutedEventArgs _) =>
		{
			LibraryBuild build = Build();
			if (build == null)
			{
				ShowToast("Add 3.6 (CL-4019403) to your Library first.");
			}
			else
			{
				List<string> list = CustomPaks.Missing(pack, _customPakSource);
				if (list.Count > 0)
				{
					ShowToast("Missing in that folder: " + string.Join(", ", list));
				}
				else
				{
					string grant = await DevGrant();
					if (grant != null)
					{
						Button button = install;
						bool isEnabled = (remove.IsEnabled = false);
						button.IsEnabled = isEnabled;
						try
						{
							Progress<double> progress = new Progress<double>((double f) =>
							{
								status.Text = $"Copying… {f:P0}";
							});
							await Task.Run(() => CustomPaks.InstallAsync(pack, _customPakSource, build.Root, progress, CancellationToken.None));
							await PlayerApi.SetCustomPakAsync(_settings.PlayerName, pack.Id, on: true, grant);
							ShowToast("Custom skins installed for 3.6. Restart 3.6 to see them in your locker.");
							return;
						}
						catch (Exception ex)
						{
							Log.Write($"custom paks install failed: {ex}");
							ShowToast("Couldn't install the custom skins: " + ex.Message);
							return;
						}
						finally
						{
							Button button2 = install;
							isEnabled = (remove.IsEnabled = true);
							button2.IsEnabled = isEnabled;
							Refresh();
						}
					}
					ShowToast("A verified Dev session is required.");
				}
			}
		});
		install.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		remove = MakeButton("Remove", async (object _, RoutedEventArgs _) =>
		{
			string text = await DevGrant();
			if (text == null)
			{
				ShowToast("A verified Dev session is required.");
				return;
			}
			Button button = install;
			bool isEnabled = (remove.IsEnabled = false);
			button.IsEnabled = isEnabled;
			try
			{
				LibraryBuild libraryBuild = Build();
				if (libraryBuild != null)
				{
					CustomPaks.Remove(pack, libraryBuild.Root);
				}
				await PlayerApi.SetCustomPakAsync(_settings.PlayerName, pack.Id, on: false, text);
				ShowToast("Custom skins removed.");
			}
			catch (Exception ex)
			{
				Log.Write($"custom paks remove failed: {ex}");
				ShowToast("Couldn't remove the custom skins: " + ex.Message);
			}
			finally
			{
				Button button2 = install;
				isEnabled = (remove.IsEnabled = true);
				button2.IsEnabled = isEnabled;
				Refresh();
			}
		});
		remove.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(install);
		stackPanel.Children.Add(remove);
		DevPanel.Children.Add(source);
		DevPanel.Children.Add(stackPanel);
		DevPanel.Children.Add(status);
		Refresh();
		LibraryBuild? Build()
		{
			return _settings.Library.FirstOrDefault((LibraryBuild l) => l.Changelist == pack.Changelist && Directory.Exists(l.Root));
		}
		static async Task<string?> DevGrant()
		{
			LauncherAccess.Grant item = (await LauncherAccess.RequestAsync()).Item1;
			return ((object)item != null && item.Access.Dev) ? item.Token : null;
		}
		void Refresh()
		{
			LibraryBuild libraryBuild = Build();
			TextBlock textBlock2 = status;
			string text;
			if (libraryBuild == null)
			{
				text = "3.6 (CL-4019403) isn't in your Library.";
			}
			else
			{
				text = (CustomPaks.IsInstalled(pack, libraryBuild.Root) ? ("Installed in " + libraryBuild.Root) : "Not installed.");
			}
			textBlock2.Text = text;
		}
	}

	private void AddTesterBuildsSection()
	{
		TextBlock textBlock = new TextBlock
		{
			Text = "TESTER & ADMIN LAUNCHER BUILDS",
			Margin = new Thickness(0.0, 30.0, 0.0, 0.0)
		};
		textBlock.SetResourceReference(FrameworkElement.StyleProperty, "SectionTitle");
		DevPanel.Children.Add(textBlock);
		DevPanel.Children.Add(Muted("Build one with BUILD-TESTER.cmd or BUILD-ADMIN.cmd, then register it here so that launcher opens for players with the matching Discord role. Only registered builds open."));
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		TextBlock textBlock2 = Muted("Loading…");
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		stackPanel2.Children.Add(MakeRegisterButton("tester", "Tester", "RewyndFN-Tester", stackPanel, textBlock2));
		Button button = MakeRegisterButton("admin", "Admin", "RewyndFN-Admin", stackPanel, textBlock2);
		button.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		stackPanel2.Children.Add(button);
		DevPanel.Children.Add(stackPanel2);
		DevPanel.Children.Add(textBlock2);
		DevPanel.Children.Add(stackPanel);
		FillTesterBuildsAsync(stackPanel, textBlock2);
	}

	private Button MakeRegisterButton(string channel, string label, string exeName, StackPanel list, TextBlock status)
	{
		Button register = MakeButton("Register a " + label + " build…", null);
		register.Click += async (object _, RoutedEventArgs _) =>
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = $"Pick the {label} Launcher exe ({exeName}.exe)",
				Filter = label + " Launcher|" + exeName + ".exe|Programs|*.exe"
			};
			string text = System.IO.Path.Combine(AppContext.BaseDirectory, exeName);
			if (Directory.Exists(text))
			{
				openFileDialog.InitialDirectory = text;
			}
			if (openFileDialog.ShowDialog(this) == true)
			{
				string version = FileVersionInfo.GetVersionInfo(openFileDialog.FileName).ProductVersion ?? "";
				string value = ((channel == "admin") ? "admin" : "test");
				version = $"{version.Split('+')[0]}-{value}{DateTime.Now:MMddHHmm}";
				register.IsEnabled = false;
				string text2 = await LauncherAccess.RegisterBuildAsync(openFileDialog.FileName, version, "registered from " + Environment.MachineName, channel);
				register.IsEnabled = true;
				ShowToast(text2 ?? $"{label} build {version} registered. Players with the {label} role can open it now.");
				await FillTesterBuildsAsync(list, status);
			}
		};
		return register;
	}

	private async Task FillTesterBuildsAsync(StackPanel list, TextBlock status)
	{
		var (list2, text) = await LauncherAccess.BuildsAsync();
		list.Children.Clear();
		if (text != null)
		{
			status.Text = text;
			return;
		}
		status.Text = ((list2.Count == 0) ? "No Tester builds yet." : $"{Enumerable.Count(list2, (LauncherAccess.TesterBuild b) => !b.RevokedAt.HasValue)} active, {Enumerable.Count(list2, (LauncherAccess.TesterBuild b) => b.RevokedAt.HasValue)} withdrawn.");
		foreach (LauncherAccess.TesterBuild build in list2)
		{
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
			};
			if (build.RevokedAt.HasValue)
			{
				Button button = MakeButton("Delete", null);
				button.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
				button.Click += async (object _, RoutedEventArgs _) =>
				{
					if (LauncherDialog.Ask(this, "Delete this build?", "Tester build " + build.Version + " leaves the list for good. Registering the same exe again later still works.", "Delete", "Cancel", LauncherDialog.Red))
					{
						string text2 = await LauncherAccess.DeleteBuildAsync(build.Id);
						ShowToast(text2 ?? ("Build " + build.Version + " deleted."));
						await FillTesterBuildsAsync(list, status);
					}
				};
				DockPanel.SetDock(button, Dock.Right);
				dockPanel.Children.Add(button);
				Button button2 = MakeButton("Restore", null);
				button2.Click += async (object _, RoutedEventArgs _) =>
				{
					string text2 = await LauncherAccess.RestoreBuildAsync(build.Id);
					ShowToast(text2 ?? ("Build " + build.Version + " opens for testers again."));
					await FillTesterBuildsAsync(list, status);
				};
				DockPanel.SetDock(button2, Dock.Right);
				dockPanel.Children.Add(button2);
			}
			if (!build.RevokedAt.HasValue)
			{
				Button button3 = MakeButton("Withdraw", null);
				button3.Click += async (object _, RoutedEventArgs _) =>
				{
					if (LauncherDialog.Ask(this, "Withdraw this build?", "Tester build " + build.Version + ": every copy of it stops opening within 10 minutes.", "Withdraw", "Cancel", LauncherDialog.Red))
					{
						string text2 = await LauncherAccess.RevokeBuildAsync(build.Id);
						ShowToast(text2 ?? ("Build " + build.Version + " withdrawn."));
						await FillTesterBuildsAsync(list, status);
					}
				};
				DockPanel.SetDock(button3, Dock.Right);
				dockPanel.Children.Add(button3);
			}
			TextBlock element = new TextBlock
			{
				Text = $"[{(string.IsNullOrEmpty(build.Channel) ? "tester" : build.Channel).ToUpperInvariant()}] {build.Version} · {build.Sha256.Substring(0, 12)}… · by {build.CreatedByName ?? "?"} · {Ago(build.CreatedAt)}{(build.RevokedAt.HasValue ? " · withdrawn" : "")}",
				FontSize = 13.0,
				VerticalAlignment = VerticalAlignment.Center,
				Opacity = (build.RevokedAt.HasValue ? 0.5 : 1.0)
			};
			dockPanel.Children.Add(element);
			list.Children.Add(dockPanel);
		}
	}

	private static Border RoleChip(string text, Color bg, Color ink)
	{
		return new Border
		{
			Margin = new Thickness(0.0, 2.0, 6.0, 2.0),
			Padding = new Thickness(7.0, 2.0, 7.0, 2.0),
			CornerRadius = new CornerRadius(5.0),
			Background = new SolidColorBrush(bg),
			Child = new TextBlock
			{
				Text = text,
				FontSize = 11.0,
				FontWeight = FontWeights.SemiBold,
				Foreground = new SolidColorBrush(ink)
			}
		};
	}

	private static long Ms(long t)
	{
		if (t >= 100000000000L)
		{
			return t;
		}
		return t * 1000;
	}

	private static string Ago(long? t)
	{
		if (t.HasValue)
		{
			long valueOrDefault = t.GetValueOrDefault();
			TimeSpan timeSpan = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds(Ms(valueOrDefault));
			if (timeSpan.TotalMinutes < 2.0)
			{
				return "now";
			}
			if (!(timeSpan.TotalHours < 1.0))
			{
				if (!(timeSpan.TotalDays < 1.0))
				{
					return $"{(int)timeSpan.TotalDays} d ago";
				}
				return $"{(int)timeSpan.TotalHours} h ago";
			}
			return $"{(int)timeSpan.TotalMinutes} min ago";
		}
		return "never";
	}

	private Border DevRow(RemoteAccounts.DevUser u)
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(2.2, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.6, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(2.6, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(138.0)
		});
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = u.DisplayName + (u.Banned ? "  (banned)" : ""),
			FontSize = 14.0,
			FontWeight = FontWeights.SemiBold,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		stackPanel.Children.Add(Muted(ProviderLabel(u.Provider)));
		grid.Children.Add(stackPanel);
		StackPanel stackPanel2 = new StackPanel
		{
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0)
		};
		stackPanel2.Children.Add(new TextBlock
		{
			Text = ((u.DiscordName != null) ? ("@" + u.DiscordName) : ((u.DiscordId != null) ? "Discord linked" : "Discord not linked")),
			FontSize = 13.0,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		WrapPanel copy = new WrapPanel();
		CopyField("Copy name", u.DiscordName);
		CopyField("Copy ID", u.DiscordId);
		stackPanel2.Children.Add(copy);
		stackPanel2.Children.Add(Muted(u.HasStarterPack ? "Starter pack picked" : "No starter pack yet"));
		Grid.SetColumn(stackPanel2, 1);
		grid.Children.Add(stackPanel2);
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid.SetColumn(wrapPanel, 2);
		grid.Children.Add(wrapPanel);
		var (text, bg, ink) = LauncherFor(u) switch
		{
			"dev" => ("Dev", Color.FromRgb(byte.MaxValue, 201, 60), Colors.Black), 
			"admin" => ("Admin", Color.FromRgb(76, 173, 52), Color.FromRgb(10, 36, 8)), 
			"tester" => ("Tester", Color.FromRgb(253, 208, 229), Color.FromRgb(58, 20, 40)), 
			_ => ("Public", Color.FromRgb(58, 63, 85), Colors.White), 
		};
		wrapPanel.Children.Add(RoleChip(text + " launcher", bg, ink));
		foreach (string item in u.DiscordRoles.Take(4))
		{
			wrapPanel.Children.Add(RoleChip(item, Color.FromRgb(36, 40, 52), Color.FromRgb(200, 204, 216)));
		}
		long? lastSeen = u.LastSeen;
		string text2;
		if (lastSeen.HasValue)
		{
			long valueOrDefault = lastSeen.GetValueOrDefault();
			text2 = "Login " + DateTimeOffset.FromUnixTimeMilliseconds(Ms(valueOrDefault)).ToLocalTime().ToString("MMM d, HH:mm");
		}
		else
		{
			text2 = "No login recorded";
		}
		TextBlock textBlock = Muted(text2);
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		textBlock.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
		Grid.SetColumn(textBlock, 3);
		grid.Children.Add(textBlock);
		StackPanel stackPanel3 = new StackPanel();
		stackPanel3.Children.Add(grid);
		Account current2 = AccountService.Current;
		if (IsBannedUser(u) || u.Warning != null)
		{
			string text3;
			if (!u.HardwareBanned)
			{
				if (!u.Banned)
				{
					text3 = "Warning " + (u.WarningSeen ? "seen" : "sent, not seen yet") + " · " + u.Warning;
				}
				else
				{
					lastSeen = u.BanUntil;
					string text4;
					if (lastSeen.HasValue)
					{
						long valueOrDefault2 = lastSeen.GetValueOrDefault();
						text4 = " until " + DateTimeOffset.FromUnixTimeMilliseconds(valueOrDefault2).LocalDateTime.ToString("MMM d, h:mm tt");
					}
					else
					{
						text4 = " permanently";
					}
					text3 = "Banned" + text4 + ((u.BanReason != null) ? (" · " + u.BanReason) : "");
				}
			}
			else
			{
				text3 = "Hardware ban active on this PC" + ((u.BanReason != null) ? (" · " + u.BanReason) : "");
			}
			string text5 = text3;
			TextBlock textBlock2 = Muted(text5, new Thickness(0.0, 8.0, 0.0, 0.0));
			textBlock2.SetResourceReference(TextBlock.ForegroundProperty, u.Banned ? "DangerBrush" : "AccentBrush");
			stackPanel3.Children.Add(textBlock2);
		}
		if (!string.IsNullOrWhiteSpace(u.DiscordId) && u.Id != current2?.Id)
		{
			Button sync = MakeButton("Refresh Discord roles", null);
			sync.FontSize = 12.0;
			sync.Padding = new Thickness(8.0, 3.0, 8.0, 3.0);
			sync.HorizontalAlignment = HorizontalAlignment.Left;
			sync.Click += async (object _, RoutedEventArgs _) =>
			{
				string token = Token;
				if (token != null)
				{
					sync.IsEnabled = false;
					var (flag, text6) = await RemoteAccounts.Moderate(token, u.Id, "syncroles", null, 0);
					sync.IsEnabled = true;
					if (!flag)
					{
						ShowToast(text6 ?? "Discord unavailable.");
					}
					else
					{
						await LoadDevUsersAsync();
					}
				}
			};
			stackPanel3.Children.Add(sync);
		}
		if (u.SameDiscordAsMe)
		{
			Button del = MakeButton("Delete this account (it's yours)", null);
			del.Padding = new Thickness(10.0, 4.0, 10.0, 4.0);
			del.FontSize = 12.0;
			del.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			del.Click += async (object _, RoutedEventArgs _) =>
			{
				await DeleteAccountAsync(u, del);
			};
			stackPanel3.Children.Add(del);
		}
		else if (current2 != null && u.Id != current2.Id && u.Entitlement != "dev")
		{
			StackPanel panel = ModerationPanel(u);
			panel.Visibility = Visibility.Collapsed;
			Button button = MakeButton("Moderate", null);
			button.Padding = new Thickness(10.0, 4.0, 10.0, 4.0);
			button.FontSize = 12.0;
			button.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			button.Click += (object _, RoutedEventArgs _) =>
			{
				panel.Visibility = ((panel.Visibility == Visibility.Visible) ? Visibility.Collapsed : Visibility.Visible);
			};
			stackPanel3.Children.Add(button);
			stackPanel3.Children.Add(panel);
		}
		return new Border
		{
			Child = stackPanel3,
			Padding = new Thickness(14.0, 10.0, 14.0, 10.0),
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
			CornerRadius = new CornerRadius(10.0),
			Background = (Brush)FindResource("PanelBrush"),
			BorderBrush = (Brush)FindResource("LineBrush"),
			BorderThickness = new Thickness(1.0)
		};
		void CopyField(string label, string? value)
		{
			if (!string.IsNullOrWhiteSpace(value))
			{
				Button button2 = MakeButton(label, (object _, RoutedEventArgs _) =>
				{
					try
					{
						Clipboard.SetText(value);
						ShowToast("Copied " + value);
					}
					catch
					{
						ShowToast("Clipboard busy. Try again.");
					}
				});
				button2.ToolTip = value;
				button2.Padding = new Thickness(6.0, 2.0, 6.0, 2.0);
				button2.FontSize = 11.0;
				copy.Children.Add(button2);
			}
		}
	}

	private StackPanel ModerationPanel(RemoteAccounts.DevUser u)
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		(string Label, string Action, int Days)[] actions = new (string, string, int)[10]
		{
			("Send a warning", "warn", 0),
			("Ban for 1 day", "ban", 1),
			("Ban for 7 days", "ban", 7),
			("Ban for 30 days", "ban", 30),
			("Ban permanently", "ban", 0),
			("Hardware ban (this PC, forever)", "hwban", 0),
			("Unban", "unban", 0),
			("Clear warning", "clearwarn", 0),
			("Reset career stats", "clearscore", 0),
			("Delete account", "delete", 0)
		};
		ComboBox pick = new ComboBox
		{
			Width = 200.0,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		(string, string, int)[] array = actions;
		foreach ((string, string, int) tuple in array)
		{
			ItemCollection items = pick.Items;
			ComboBoxItem comboBoxItem = new ComboBoxItem();
			(comboBoxItem.Content, _, _) = tuple;
			items.Add(comboBoxItem);
		}
		pick.SelectedIndex = (IsBannedUser(u) ? 6 : 0);
		TextBox message = new TextBox
		{
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			MaxLength = 500,
			TextWrapping = TextWrapping.Wrap,
			AcceptsReturn = false,
			ToolTip = "Message or reason the player sees"
		};
		TextBlock element = Muted("Message / reason the player sees", new Thickness(0.0, 8.0, 0.0, 0.0));
		Button apply = MakeButton("Apply", null);
		apply.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		apply.SetResourceReference(Control.BackgroundProperty, "DangerBrush");
		apply.Foreground = Brushes.White;
		apply.Click += async (object _, RoutedEventArgs _) =>
		{
			(string Label, string Action, int Days) a = actions[Math.Max(0, pick.SelectedIndex)];
			if (a.Action == "warn" && message.Text.Trim().Length == 0)
			{
				ShowToast("Write the warning first.");
			}
			else
			{
				string item = a.Action;
				bool flag = ((item == "hwban" || item == "delete") ? true : false);
				if (!flag || LauncherDialog.Ask(this, (a.Action == "hwban") ? ("Hardware ban " + u.DisplayName + "?") : ("Delete " + u.DisplayName + "'s account?"), (a.Action == "hwban") ? "Their PC is blocked for good: no account, old or new, can sign in on it. Only the PC's ID is used, never an IP address. Unban lifts it." : "Their friends, sessions and settings are removed. This can't be undone.", (a.Action == "hwban") ? "Ban this PC" : "Delete", "Cancel", LauncherDialog.Red))
				{
					string token = AccountService.Current?.SessionToken;
					if (token != null)
					{
						apply.IsEnabled = false;
						var (flag2, text) = await RemoteAccounts.Moderate(token, u.Id, a.Action, message.Text.Trim(), a.Days);
						if (!flag2 && a.Action == "unban" && text != null && text.StartsWith("Account cleared. This PC") && LauncherDialog.Ask(this, "Lift the shared PC ban?", "Another account placed a ban on this PC. Removing the device block lets other unbanned accounts on this PC sign in. Separate account bans remain active.", "Lift PC ban", "Keep blocked", LauncherDialog.Red))
						{
							(flag2, text) = await RemoteAccounts.Moderate(token, u.Id, "unbanpc", null, 0);
						}
						apply.IsEnabled = true;
						ShowToast(flag2 ? (a.Label + " · " + u.DisplayName) : (text ?? "That didn't work."));
						if (flag2 || a.Action == "unban")
						{
							await LoadDevUsersAsync();
						}
					}
				}
			}
		};
		stackPanel.Children.Add(pick);
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(message);
		stackPanel.Children.Add(apply);
		return stackPanel;
	}

	private async Task DeleteAccountAsync(RemoteAccounts.DevUser u, Button button)
	{
		if (!LauncherDialog.Ask(this, "Delete \"" + u.DisplayName + "\"?", "The " + ((u.Email != null) ? "email sign-in" : "Discord") + " account is removed. You stay signed in with this one. This can't be undone.", "Delete", "Cancel", LauncherDialog.Red))
		{
			return;
		}
		string text = AccountService.Current?.SessionToken;
		if (text != null)
		{
			button.IsEnabled = false;
			var (flag, text2) = await RemoteAccounts.Moderate(text, u.Id, "delete", null, 0);
			ShowToast(flag ? ("Deleted " + u.DisplayName) : (text2 ?? "That didn't work."));
			if (flag)
			{
				await LoadDevUsersAsync();
			}
			else
			{
				button.IsEnabled = true;
			}
		}
	}

	private void ShowPendingWarning()
	{
		Account a = AccountService.Current;
		if (_warningShown)
		{
			return;
		}
		string text = a?.PendingWarning;
		if (text != null && text.Length != 0)
		{
			_warningShown = true;
			Border border = new Border
			{
				Width = 440.0,
				Padding = new Thickness(26.0),
				CornerRadius = new CornerRadius(16.0),
				BorderThickness = new Thickness(1.0),
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			border.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
			border.SetResourceReference(Border.BorderBrushProperty, "DangerBrush");
			StackPanel stackPanel = new StackPanel();
			TextBlock textBlock = new TextBlock
			{
				Text = "WARNING FROM THE REWYND TEAM",
				FontSize = 13.0,
				FontWeight = FontWeights.ExtraBold
			};
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
			stackPanel.Children.Add(textBlock);
			stackPanel.Children.Add(new TextBlock
			{
				Text = text,
				FontSize = 15.0,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
			});
			Button button = MakeButton("I understand", null);
			button.Margin = new Thickness(0.0, 20.0, 0.0, 0.0);
			stackPanel.Children.Add(button);
			border.Child = stackPanel;
			Grid veil = new Grid
			{
				Background = new SolidColorBrush(Color.FromArgb(204, 0, 0, 0))
			};
			Grid.SetRowSpan(veil, 2);
			Panel.SetZIndex(veil, 20);
			veil.Children.Add(border);
			Root.Children.Add(veil);
			button.Click += async (object _, RoutedEventArgs _) =>
			{
				Root.Children.Remove(veil);
				a.PendingWarning = null;
				await RemoteAccounts.AckWarning(a.SessionToken);
			};
		}
	}

	private TextBlock Muted(string text, Thickness? margin = null)
	{
		TextBlock textBlock = new TextBlock();
		textBlock.Text = text;
		textBlock.TextWrapping = TextWrapping.Wrap;
		textBlock.Margin = margin ?? new Thickness(0.0, 2.0, 0.0, 0.0);
		textBlock.SetResourceReference(FrameworkElement.StyleProperty, "Muted");
		return textBlock;
	}

	private Button MakeButton(string text, RoutedEventHandler? onClick)
	{
		Button button = new Button
		{
			Content = text,
			Margin = new Thickness(0.0, 0.0, 0.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Left
		};
		button.SetResourceReference(FrameworkElement.StyleProperty, "GhostButton");
		if (onClick != null)
		{
			button.Click += onClick;
		}
		return button;
	}

	private Grid Row(string label, UIElement value)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(128.0)
				},
				new ColumnDefinition()
			}
		};
		TextBlock textBlock = Muted(label.ToUpperInvariant(), new Thickness(0.0));
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		textBlock.FontWeight = FontWeights.Bold;
		grid.Children.Add(textBlock);
		if (value is FrameworkElement element)
		{
			Grid.SetColumn(element, 1);
		}
		grid.Children.Add(value);
		return grid;
	}

	private Border Chip(string text, bool dev)
	{
		TextBlock textBlock = new TextBlock
		{
			Text = text,
			FontSize = 12.0,
			FontWeight = FontWeights.Bold
		};
		Border border = new Border
		{
			Child = textBlock,
			CornerRadius = new CornerRadius(999.0),
			Padding = new Thickness(10.0, 3.0, 10.0, 3.0),
			Margin = new Thickness(0.0, 0.0, 6.0, 6.0),
			HorizontalAlignment = HorizontalAlignment.Left
		};
		if (dev)
		{
			border.Background = new LinearGradientBrush(Color.FromRgb(byte.MaxValue, 210, 63), Color.FromRgb(byte.MaxValue, 122, 26), 0.0);
			textBlock.Foreground = new SolidColorBrush(Color.FromRgb(28, 16, 2));
		}
		else
		{
			border.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
			border.SetResourceReference(Border.BorderBrushProperty, "LineHiBrush");
			border.BorderThickness = new Thickness(1.0);
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		}
		return border;
	}

	private Border Row(string name, string help, UIElement right, string title, string? note = null)
	{
		Border border = new Border();
		border.SetResourceReference(FrameworkElement.StyleProperty, "SettingRow");
		AutomationProperties.SetName(border, name);
		AutomationProperties.SetHelpText(border, help);
		DockPanel dockPanel = new DockPanel();
		DockPanel.SetDock(right, Dock.Right);
		if (right is FrameworkElement frameworkElement)
		{
			frameworkElement.VerticalAlignment = VerticalAlignment.Center;
		}
		dockPanel.Children.Add(right);
		StackPanel stackPanel = new StackPanel();
		TextBlock textBlock = new TextBlock
		{
			Text = title
		};
		textBlock.SetResourceReference(FrameworkElement.StyleProperty, "RowTitle");
		stackPanel.Children.Add(textBlock);
		if (note != null)
		{
			TextBlock textBlock2 = Muted(note, new Thickness(0.0, 2.0, 12.0, 0.0));
			textBlock2.FontSize = 12.5;
			stackPanel.Children.Add(textBlock2);
		}
		dockPanel.Children.Add(stackPanel);
		border.Child = dockPanel;
		return border;
	}

	private ComboBox Picker(IEnumerable<(string Tag, string Label)> items, string selected, Action<string> changed)
	{
		ComboBox box = new ComboBox();
		box.SetResourceReference(FrameworkElement.StyleProperty, "StepperCombo");
		HookStepper(box);
		foreach (var (tag, content) in items)
		{
			box.Items.Add(new ComboBoxItem
			{
				Content = content,
				Tag = tag
			});
		}
		box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault((ComboBoxItem i) => (string)i.Tag == selected) ?? box.Items[0];
		box.SelectionChanged += (object _, SelectionChangedEventArgs _) =>
		{
			if (box.SelectedItem is ComboBoxItem comboBoxItem)
			{
				changed((string)comboBoxItem.Tag);
			}
		};
		return box;
	}

	private void SaveSettingsQuietly()
	{
		try
		{
			_settings.Save();
		}
		catch (Exception ex)
		{
			Log.Write("settings: " + ex.Message);
		}
	}

	private void BuildAdvancedRows()
	{
		AdvancedRows.Children.Clear();
		GraphicsModRows.Children.Clear();
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		TextBlock fovText = new TextBlock
		{
			Width = 96.0,
			VerticalAlignment = VerticalAlignment.Center,
			TextAlignment = TextAlignment.Right,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
		};
		Slider fov = new Slider
		{
			Width = 220.0,
			Minimum = 59.0,
			Maximum = 130.0,
			IsSnapToTickEnabled = true,
			TickFrequency = 1.0,
			IsMoveToPointEnabled = true,
			VerticalAlignment = VerticalAlignment.Center
		};
		fov.Value = ((_settings.Fov <= 0) ? 59 : _settings.Fov);
		ShowFov();
		fov.ValueChanged += (object _, RoutedPropertyChangedEventArgs<double> _) =>
		{
			ShowFov();
			_settings.Fov = ((!(fov.Value <= 59.0)) ? ((int)fov.Value) : 0);
			_link?.SetFov(_settings.Fov);
			if (_inputMods != null)
			{
				_inputMods.CustomFov = _settings.Fov > 0;
				_inputMods.Refresh();
			}
		};
		fov.LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			SaveSettingsQuietly();
		};
		fov.KeyUp += (object _, KeyEventArgs _) =>
		{
			SaveSettingsQuietly();
		};
		stackPanel.Children.Add(fovText);
		stackPanel.Children.Add(fov);
		GraphicsModRows.Children.Add(Row("Field of view", "How wide you see in the game. Changes right away while the game runs: slide it with the game open and watch. All the way left keeps the game's own.", stackPanel, "Field of view", "Changes live while you play."));
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		TextBlock potatoText = new TextBlock
		{
			Width = 60.0,
			VerticalAlignment = VerticalAlignment.Center,
			TextAlignment = TextAlignment.Right,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
		};
		Slider potato = new Slider
		{
			Width = 220.0,
			Minimum = 0.0,
			Maximum = 10.0,
			IsSnapToTickEnabled = true,
			TickFrequency = 1.0,
			IsMoveToPointEnabled = true,
			VerticalAlignment = VerticalAlignment.Center
		};
		potato.Value = Math.Clamp(_settings.PotatoGraphics, 0, 10);
		ShowPotato();
		potato.ValueChanged += (object _, RoutedPropertyChangedEventArgs<double> _) =>
		{
			ShowPotato();
			_settings.PotatoGraphics = (int)potato.Value;
			_link?.SetGraphics(_settings.PotatoGraphics, _settings.BubbleBuilds);
		};
		potato.LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			SaveSettingsQuietly();
		};
		potato.KeyUp += (object _, KeyEventArgs _) =>
		{
			SaveSettingsQuietly();
		};
		stackPanel2.Children.Add(potatoText);
		stackPanel2.Children.Add(potato);
		GraphicsModRows.Children.Add(Row("Potato Graphics", "Blurs every texture, more the higher you go. Changes right away while the game runs.", stackPanel2, "Potato Graphics", "Smooth, blurry textures. Changes live while you play."));
		CheckBox bubble = new CheckBox
		{
			IsChecked = _settings.BubbleBuilds
		};
		bubble.Click += (object _, RoutedEventArgs _) =>
		{
			_settings.BubbleBuilds = bubble.IsChecked == true;
			SaveSettingsQuietly();
			_link?.SetGraphics(_settings.PotatoGraphics, _settings.BubbleBuilds);
		};
		GraphicsModRows.Children.Add(Row("Bubble Builds", "Everything players build gets the fat, simple shapes and casts no shadow, and the costliest screen effects (reflections, far shadows, blur) go off for more FPS. Trees and the map keep their shapes. Changes right away while the game runs.", bubble, "Bubble Builds", "Puffy, simple builds and more FPS. Changes live while you play."));
		CheckBox bus = new CheckBox
		{
			IsChecked = _settings.BusPaint
		};
		bus.Click += (object _, RoutedEventArgs _) =>
		{
			int num;
			if (!_settings.BusPaint)
			{
				GameSession client = _client;
				if (client != null)
				{
					Process process = client.Process;
					if (process != null && !process.HasExited && !_settings.TiltedMenuOn)
					{
						num = ((_killEffect == 0) ? 1 : 0);
						goto IL_0056;
					}
				}
			}
			num = 0;
			goto IL_0056;
			IL_0056:
			_settings.BusPaint = bus.IsChecked == true;
			SaveSettingsQuietly();
			SendBusColor();
			if (num != 0 && _settings.BusPaint)
			{
				ShowToast("Restart RewyndFN once if your bus keeps its own color.");
			}
		};
		GraphicsModRows.Children.Add(Row("Battle Bus customizer", "", bus, "Battle Bus customizer", "Your own Battle Bus. Only you see it. RewyndFN starts in DirectX 11 while this is on."));
		CheckBox firstPerson = new CheckBox
		{
			IsChecked = _settings.FirstPerson
		};
		firstPerson.Click += (object _, RoutedEventArgs _) =>
		{
			_settings.FirstPerson = firstPerson.IsChecked == true;
			SaveSettingsQuietly();
		};
		GraphicsModRows.Children.Add(Row("First Person", "See the match through your own eyes, with the first person camera Save the World has. It switches in a running match. Dropping in, gliding and spectating keep the usual camera. New: if a season doesn't take it, your view stays as it was.", firstPerson, "First Person", "Off by default."));
		ComboBox right = Picker(GameMods.AspectRatios.Select(((string Id, string Label, double Ratio) a) => (Id: a.Id, Label: a.Label)), _settings.AspectRatio, (string id) =>
		{
			_settings.AspectRatio = id;
			SaveSettingsQuietly();
			ShowToast((id == "native") ? "Aspect ratio back to your screen's. Applies from the next game you start." : (id + " stretched. Applies from the next game you start (in fullscreen)."));
		});
		AdvancedRows.Children.Add(Row("Aspect ratio", "Stretched resolutions like 4:3 make everything wider. They need real fullscreen, so RewyndFN sets that too; the custom crosshair and the overlays can't draw over real fullscreen. Native gives your screen's resolution back.", right, "Aspect ratio", "Stretched ratios start the game in fullscreen."));
		TextBlock controllerNote = Muted("", new Thickness(0.0, 2.0, 12.0, 0.0));
		controllerNote.FontSize = 12.5;
		Button button = MakeButton("Check again", null);
		ShowControllers();
		button.Click += (object _, RoutedEventArgs _) =>
		{
			ShowControllers();
		};
		Border border = Row("Controller", "Launcher controls • D-pad or left stick to move, A / Cross to select, B / Circle to go back, and bumpers to switch pages. Use left and right to adjust options.", button, "Controller support");
		((StackPanel)((DockPanel)border.Child).Children[1]).Children.Add(controllerNote);
		AdvancedRows.Children.Add(border);
		void ShowControllers()
		{
			Controllers.Status status = Controllers.Detect();
			TextBlock textBlock = controllerNote;
			if ((object)status == null)
			{
				goto IL_0080;
			}
			string text;
			if (status.XInput <= 0)
			{
				if (status.OtherJoysticks <= 0)
				{
					goto IL_0080;
				}
				text = "Controller detected. PlayStation pads can navigate the launcher directly. Enable Controller fallback below if the game ignores your PlayStation pad.";
			}
			else
			{
				text = $"{status.XInput} Xbox-style controller{((status.XInput == 1) ? "" : "s")} connected: works in every season. Plug it in before you start the game.";
			}
			goto IL_0086;
			IL_0086:
			textBlock.Text = text;
			return;
			IL_0080:
			text = "No controller found. Xbox controllers (and most PC ones) work in every season: plug one in and press Check again.";
			goto IL_0086;
		}
		void ShowFov()
		{
			fovText.Text = ((fov.Value <= 59.0) ? "Game's own" : $"{(int)fov.Value}°");
		}
		void ShowPotato()
		{
			potatoText.Text = ((potato.Value <= 0.0) ? "Off" : $"{(int)potato.Value}");
		}
	}

	private void BuildInputModRows()
	{
		InputModRows.Children.Clear();
		InputModRows.Children.Add(EventMenuRow());
		InputModRows.Children.Add(MatchTimeRow());
		InputModRows.Children.Add(Row("Confirm edit on release", "Let go of the left mouse button, RT or R2 and the edit is confirmed on that very frame, also while you still hold your edit key. Click the key and press the one you edit with in the game; on a controller, set the button that confirms an edit below.", Beside(new UIElement[2]
		{
			BindButton(_settings.ConfirmKey, (string key) =>
			{
				_settings.ConfirmKey = key;
				SaveSettingsQuietly();
				ApplyInputMods();
			}),
			Toggle(_settings.ConfirmRelease, (bool on) =>
			{
				_settings.ConfirmRelease = on;
			})
		}), "Confirm edit on release", "Click the key to set your in-game edit key."));
		InputModRows.Children.Add(Row("Reset on release", "While you edit, press reset and let go: the piece is back to normal, confirmed by itself. Click the key and press the one that resets an edit in the game.", Beside(new UIElement[2]
		{
			BindButton(_settings.ResetKey, (string key) =>
			{
				_settings.ResetKey = key;
				SaveSettingsQuietly();
				ApplyInputMods();
			}),
			Toggle(_settings.ResetRelease, (bool on) =>
			{
				_settings.ResetRelease = on;
			})
		}), "Reset on release", "Click the key to set your in-game reset key."));
		StackPanel stackPanel = new StackPanel();
		(string, bool)[] array = new (string, bool)[2]
		{
			("Scroll up", true),
			("Scroll down", false)
		};
		for (int num = 0; num < array.Length; num++)
		{
			(string, bool) tuple = array[num];
			string item = tuple.Item1;
			bool up = tuple.Item2;
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				HorizontalAlignment = HorizontalAlignment.Right,
				Margin = new Thickness(0.0, (!up) ? 8 : 0, 0.0, 0.0)
			};
			stackPanel2.Children.Add(new TextBlock
			{
				Text = item,
				Width = 86.0,
				VerticalAlignment = VerticalAlignment.Center
			});
			stackPanel2.Children.Add(BindButton(up ? _settings.WheelUp : _settings.WheelDown, (string name) =>
			{
				string text = ((name == _settings.ResetKey) ? "reset" : ((name == _settings.ConfirmKey) ? "edit" : name));
				if (up)
				{
					_settings.WheelUp = text;
				}
				else
				{
					_settings.WheelDown = text;
				}
				SaveSettingsQuietly();
				ApplyInputMods();
				return text;
			}, Say, clears: true));
			stackPanel.Children.Add(stackPanel2);
		}
		InputModRows.Children.Add(Row("Scroll wheel", "Use the wheel as a key in a match, in every season, also where RewyndFN can't bind it. Click a box and press the key the wheel should press: your edit or reset key does that, Backspace gives the wheel back to the game. Reset edit only takes the wheel while you edit: the rest of the time it switches weapons as always. Menus, the map and the inventory keep the wheel too.", stackPanel, "Scroll wheel binds", "Scroll to reset, edit, jump or place."));
		InputModRows.Children.Add(Row("No pre-edits", "With a building piece in your hands, your edit key only edits a piece you look at. It never changes the shape of the next piece you place.", Toggle(_settings.NoPreEdit, (bool on) =>
		{
			_settings.NoPreEdit = on;
		}), "No pre-edits", "Your edit key never reshapes the next piece."));
		InputModRows.Children.Add(Row("Controller confirm button", "The button that confirms an edit in your controller layout. Click the box, then press the button on your controller. Confirm on release presses it for you.", PadBindButton(() => _settings.PadConfirmButton, (int id) =>
		{
			_settings.PadConfirmButton = id;
		}), "Controller confirm button", "Match it to your in-game layout."));
		InputModRows.Children.Add(Row("Controller reset button", "The button that resets an edit in your controller layout, for Reset on release. Click the box, then press the button on your controller.", PadBindButton(() => _settings.PadResetButton, (int id) =>
		{
			_settings.PadResetButton = id;
		}), "Controller reset button", "Match it to your in-game layout."));
		StackPanel stackPanel3 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel3.Children.Add(BindButton(_settings.AutoRunKey, (string key) =>
		{
			_settings.AutoRunKey = key;
			SaveSettingsQuietly();
			ApplyInputMods();
		}));
		CheckBox checkBox = Toggle(_settings.AutoRun, (bool on) =>
		{
			_settings.AutoRun = on;
		});
		checkBox.Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
		stackPanel3.Children.Add(checkBox);
		InputModRows.Children.Add(Row("Auto Run", "Click the key and press the one you want. In a match, press it once and you keep running forward. Press it again, or press forward or back, to stop.", stackPanel3, "Auto Run", "Press the key to run, again to stop."));
		InputModRows.Children.Add(Row("Sprint By Default", "You sprint whenever you move, and again by itself after you shoot, aim or jump. Hold your sprint key to walk. Click the key and press the one you sprint with in the game.", Beside(new UIElement[2]
		{
			BindButton(_settings.SprintKey, (string key) =>
			{
				_settings.SprintKey = key;
				SaveSettingsQuietly();
				ApplyInputMods();
			}),
			Toggle(_settings.SprintByDefault, (bool on) =>
			{
				_settings.SprintByDefault = on;
			})
		}), "Sprint By Default", "Move to sprint, hold sprint to walk."));
		StackPanel stackPanel4 = new StackPanel
		{
			Width = 268.0
		};
		for (int num2 = 0; num2 < 5; num2++)
		{
			int slot = num2;
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, (num2 != 0) ? 6 : 0, 0.0, 0.0)
			};
			TextBlock element = new TextBlock
			{
				Text = $"Slot {num2 + 1}",
				Width = 46.0,
				VerticalAlignment = VerticalAlignment.Center,
				Style = (Style)FindResource("Muted")
			};
			DockPanel.SetDock(element, Dock.Left);
			dockPanel.Children.Add(element);
			dockPanel.Children.Add(Picker(new _003C_003Ez__ReadOnlyArray<(string, string)>(new (string, string)[8]
			{
				("0", "Anything"),
				("1", "Assault rifle"),
				("2", "Shotgun"),
				("3", "SMG or pistol"),
				("4", "Sniper or bow"),
				("5", "Explosive"),
				("6", "Healing"),
				("7", "Other")
			}), _settings.SlotOrder.PadRight(5, '0')[num2].ToString(), (string id) =>
			{
				char[] array2 = _settings.SlotOrder.PadRight(5, '0').ToCharArray();
				array2[slot] = id[0];
				_settings.SlotOrder = new string(array2, 0, 5);
				_settings.Save();
				SendKeyMods();
			}));
			stackPanel4.Children.Add(dockPanel);
		}
		InputModRows.Children.Add(Row("Inventory order", "What you pick up goes to the slot you chose for it, the moment you carry something new. You can still drag things around yourself.", stackPanel4, "Inventory order", "Your shotgun always in the same slot."));
		CheckBox right = Toggle(_settings.StwVoiceLines, (bool on) =>
		{
			_settings.StwVoiceLines = on;
		});
		InputModRows.Children.Add(Row("Save the World voice lines", "Your Save the World hero's voice lines in Battle Royale matches. Off: the heroes stay quiet.", right, "STW voice lines", "Off by default."));
		CheckBox voiceOrders = new CheckBox
		{
			IsChecked = _settings.VoiceOrders
		};
		voiceOrders.Click += (object _, RoutedEventArgs _) =>
		{
			_settings.VoiceOrders = voiceOrders.IsChecked == true;
			SaveSettingsQuietly();
			UpdateVoiceOrders();
		};
		InputModRows.Children.Add(Row("Talk to your bots", "Say it into your microphone and your bot teammates do it: push, stay here, follow me, revive me, give me meds, give me a gun, box up, high ground, go to Tilted. Windows listens on this PC only, while the game is open. Nothing is recorded or sent anywhere.", voiceOrders, "Talk to your bots", "Say \"push\", \"revive me\", \"give me meds\"… Stays on your PC, never recorded."));
		StackPanel stackPanel5 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		TextBlock speedText = new TextBlock
		{
			Width = 70.0,
			VerticalAlignment = VerticalAlignment.Center,
			TextAlignment = TextAlignment.Right,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
		};
		Slider speed = new Slider
		{
			Width = 140.0,
			Minimum = 4.0,
			Maximum = 60.0,
			IsSnapToTickEnabled = true,
			TickFrequency = 1.0,
			VerticalAlignment = VerticalAlignment.Center
		};
		speed.Value = Math.Clamp(1000.0 / (double)Math.Max(16, _settings.TurboBuildMs), 4.0, 60.0);
		ShowSpeed();
		speed.ValueChanged += (object _, RoutedPropertyChangedEventArgs<double> _) =>
		{
			ShowSpeed();
			_settings.TurboBuildMs = (int)Math.Round(1000.0 / speed.Value);
			ApplyInputMods();
		};
		speed.LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			SaveSettingsQuietly();
		};
		stackPanel5.Children.Add(speedText);
		stackPanel5.Children.Add(speed);
		CheckBox checkBox2 = Toggle(_settings.TurboBuild, (bool on) =>
		{
			_settings.TurboBuild = on;
		});
		checkBox2.Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
		stackPanel5.Children.Add(checkBox2);
		InputModRows.Children.Add(Row("Turbo Building", "Hold the left mouse button (or RT / R2) with the building tool and pieces keep going down at the speed you pick, on an even beat and in every season (1.1 included). It can't go faster than your FPS. Only with the building tool in your hands.", stackPanel5, "Turbo Building", "Hold to keep placing, at your speed."));
		static StackPanel Beside(params UIElement[] parts)
		{
			StackPanel stackPanel6 = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			foreach (FrameworkElement item2 in parts.OfType<FrameworkElement>())
			{
				item2.VerticalAlignment = VerticalAlignment.Center;
				if (stackPanel6.Children.Count > 0)
				{
					item2.Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
				}
				stackPanel6.Children.Add(item2);
			}
			return stackPanel6;
		}
		string Say(string action)
		{
			if (action != null && action.Length == 0)
			{
				return "Game's own";
			}
			if (action == "edit")
			{
				return "Edit (" + BindKeys.Label(_settings.ConfirmKey) + ")";
			}
			if (action == "reset")
			{
				return "Reset edit (" + BindKeys.Label(_settings.ResetKey) + ")";
			}
			return BindKeys.Label(action);
		}
		void ShowSpeed()
		{
			speedText.Text = $"{(int)speed.Value}/s";
		}
		CheckBox Toggle(bool on, Action<bool> changed)
		{
			CheckBox box = new CheckBox
			{
				IsChecked = on
			};
			box.Click += (object _, RoutedEventArgs _) =>
			{
				changed(box.IsChecked == true);
				SaveSettingsQuietly();
				ApplyInputMods();
			};
			return box;
		}
	}

	private void ApplyInputMods()
	{
		if (_inputMods != null)
		{
			_inputMods.PadFallback = _settings.PadFallback;
			_inputMods.CustomFov = _settings.Fov > 0;
			_inputMods.AutoRun = _settings.AutoRun;
			InputMods? inputMods = _inputMods;
			uint num = BindKeys.Code(_settings.AutoRunKey);
			inputMods.AutoRunKey = (int)((num != 0) ? num : 187);
			_inputMods.SprintByDefault = _settings.SprintByDefault;
			_inputMods.SprintKey = (Enum.TryParse<Key>(_settings.SprintKey, out var result) ? result : Key.LeftShift);
			_inputMods.QuadDrive = Version.TryParse(_build?.Version, out Version result2) && result2.Major == 7 && result2.Minor == 40;
			_inputMods.ClientSprints = _link?.HasKeyMods ?? false;
			_inputMods.Refresh();
			SendKeyMods();
		}
	}

	private void SendKeyMods()
	{
		GameLink link = _link;
		if (link != null && link.HasKeyMods)
		{
			GameLink.KeyFlags flags = (GameLink.KeyFlags)((_settings.ConfirmRelease ? 1 : 0) | (_settings.ResetRelease ? 2 : 0) | (_settings.TurboBuild ? 4 : 0) | (_settings.NoPreEdit ? 8 : 0) | (_settings.SprintByDefault ? 16 : 0));
			link.SetKeyMods(flags, BindKeys.Code(_settings.ConfirmKey), BindKeys.Code(_settings.ResetKey), BindKeys.Code(_settings.SprintKey), _settings.TurboBuildMs, Wheel(_settings.WheelUp), Wheel(_settings.WheelDown), _settings.SlotOrder, _killEffect);
		}
		static uint Wheel(string action)
		{
			if (action != null && action.Length == 0)
			{
				return 0u;
			}
			if (action == "edit")
			{
				return 4096u;
			}
			if (action == "reset")
			{
				return 4097u;
			}
			return BindKeys.Code(action);
		}
	}

	private Button BindButton(string current, Action<string> changed)
	{
		return BindButton(current, (string name) =>
		{
			changed(name);
			return name;
		}, BindKeys.Label);
	}

	private Button BindButton(string current, Func<string, string> changed, Func<string, string> label, bool clears = false)
	{
		Button button = MakeButton(label(current), null);
		button.MinWidth = 104.0;
		button.ToolTip = (clears ? "Click, then press any key or mouse button. Backspace empties it, Esc leaves it" : "Click, then press any key or mouse button. Esc leaves it");
		bool waiting = false;
		button.Click += (object _, RoutedEventArgs _) =>
		{
			waiting = (_waitingForKey = true);
			button.Content = "Press a key…";
			button.Focus();
		};
		button.PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (waiting)
			{
				e.Handled = true;
				Key key = ((e.Key == Key.System) ? e.SystemKey : e.Key);
				string name;
				if (key == Key.Escape)
				{
					name = null;
				}
				else
				{
					bool flag = clears;
					if (flag)
					{
						bool flag2 = ((key == Key.Back || key == Key.Delete) ? true : false);
						flag = flag2;
					}
					name = (flag ? "" : key.ToString());
				}
				Done(name);
			}
		};
		button.PreviewMouseDown += (object _, MouseButtonEventArgs e) =>
		{
			if (waiting)
			{
				string text = BindKeys.Of(e.ChangedButton);
				if (text != null)
				{
					e.Handled = true;
					Done(text);
				}
			}
		};
		button.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			Done(null);
		};
		return button;
		void Done(string? name)
		{
			if (waiting)
			{
				waiting = (_waitingForKey = false);
				if (name != null)
				{
					current = changed(name);
				}
				button.Content = label(current);
			}
		}
	}

	private Button PadBindButton(Func<int> current, Action<int> changed)
	{
		Button button = MakeButton(Label(), null);
		button.MinWidth = 104.0;
		button.ToolTip = "Click, then press the button on your controller. Esc leaves it";
		DispatcherTimer timer = null;
		button.Click += (object _, RoutedEventArgs _) =>
		{
			if (timer == null)
			{
				if (!Controllers.HasAnyPad())
				{
					ShowToast("Plug your controller in first, then click the box again.");
				}
				else
				{
					PadNavigation.Resting = true;
					button.Content = "Press a button…";
					button.Focus();
					bool released = false;
					DateTime until = DateTime.UtcNow.AddSeconds(10.0);
					timer = new DispatcherTimer(DispatcherPriority.Input)
					{
						Interval = TimeSpan.FromMilliseconds(25L)
					};
					timer.Tick += (object? obj, EventArgs e) =>
					{
						if (DateTime.UtcNow > until || !IsActive)
						{
							Done(null);
						}
						else
						{
							int? picked = Controllers.PressedButton();
							if (!picked.HasValue)
							{
								released = true;
							}
							else if (released)
							{
								Done(picked);
							}
						}
					};
					timer.Start();
				}
			}
		};
		button.PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (timer != null)
			{
				e.Handled = true;
				Done(null);
			}
		};
		button.Unloaded += (object _, RoutedEventArgs _) =>
		{
			Done(null);
		};
		return button;
		void Done(int? picked)
		{
			if (timer != null)
			{
				timer.Stop();
				timer = null;
				PadNavigation.Resting = false;
				if (picked.HasValue)
				{
					int valueOrDefault = picked.GetValueOrDefault();
					changed(valueOrDefault);
					SaveSettingsQuietly();
					ApplyInputMods();
				}
				button.Content = Label();
			}
		}
		string Label()
		{
			return GameLink.PadButtons.FirstOrDefault(((string Id, string Label) b) => b.Id == current().ToString()).Label ?? "?";
		}
	}

	private void StartGameExtras()
	{
		StopGameExtras();
		_bannerDrifting = false;
		BannerZoom.BeginAnimation(ScaleTransform.ScaleXProperty, null);
		BannerZoom.BeginAnimation(ScaleTransform.ScaleYProperty, null);
		BannerZoom.ScaleX = 1.0;
		BannerZoom.ScaleY = 1.0;
		PlayGlow.BeginAnimation(UIElement.OpacityProperty, null);
		PlayGlow.Opacity = 0.0;
		SeasonFx.Show(ThemeEffect.None, Colors.Black, Colors.Black, still: true);
		_inputMods = new InputMods(() => _client?.Process.Id, () => _link, Dispatcher);
		ApplyInputMods();
		_linkTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(700L)
		};
		_linkTimer.Tick += (object? _, EventArgs _) =>
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					if (_link == null && (_link = GameLink.TryOpen(client.Process.Id)) != null)
					{
						Log.Write("game link: connected");
						_link.SetFov(_settings.Fov);
						_link.SetGraphics(_settings.PotatoGraphics, _settings.BubbleBuilds);
						SendBusColor();
						ApplyInputMods();
					}
					_link?.SetMenu(MenuAllowed && _settings.TiltedMenuOn, MenuVirtualKey(), _inputMods?.WantsNativeSprint ?? false, !_settings.StwVoiceLines, _settings.FriendAddress.Length > 0, _doublePump, GameLink.PadMods(_settings.ConfirmRelease, _settings.TurboBuild, _settings.TurboBuildMs, _settings.PadConfirmButton, _settings.ResetRelease, _settings.PadResetButton), (_settings.FriendAddress.Length <= 0) ? _bloom : (_hostPicked?.Bloom ?? 100), _settings.FirstPerson);
					if (_link != null && _settings.StwHeroesInLocker && (DateTime.UtcNow - _lastHeroCheck).TotalSeconds >= 4.0)
					{
						_lastHeroCheck = DateTime.UtcNow;
						GameLink link = _link;
						Task.Run(async () =>
						{
							string hero = await PlayerApi.ChosenStwHeroAsync(_settings.PlayerName);
							Dispatcher.BeginInvoke((Action)(() =>
							{
								if (_link == link)
								{
									link.SetStwHero(hero);
								}
							}));
						});
					}
					return;
				}
			}
			StopGameExtras();
		};
		_linkTimer.Start();
		StartEventMenu();
		UpdateVoiceOrders();
	}

	private void UpdateVoiceOrders()
	{
		if (_settings.VoiceOrders)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					if (_voice != null)
					{
						return;
					}
					_voice = VoiceOrders.Start(_settings.PlayerName, (string said) =>
					{
						Dispatcher.BeginInvoke((Action)(() =>
						{
							ShowToast("Bots heard: " + said);
						}));
					}, out string problem);
					if (problem != null)
					{
						ShowToast(problem);
					}
					return;
				}
			}
		}
		_voice?.Dispose();
		_voice = null;
	}

	private int MenuVirtualKey()
	{
		uint num = BindKeys.Code(_settings.MenuKey);
		if (num == 0 || num >= 255)
		{
			return 45;
		}
		return (int)num;
	}

	private void StopGameExtras()
	{
		_voice?.Dispose();
		_voice = null;
		StopEventMenu();
		_linkTimer?.Stop();
		_linkTimer = null;
		_inputMods?.Dispose();
		_inputMods = null;
		_link?.Dispose();
		_link = null;
		if (_client == null && IsLoaded)
		{
			RefreshSeason();
		}
	}

	private async Task LoadBotFriendsAsync()
	{
		try
		{
			using HttpClient http = BackendHost.LocalClient(8);
			JsonNode jsonNode = JsonNode.Parse(await http.GetStringAsync(BackendService.BaseUrl + "/admin/api/settings"));
			_botFriends.Clear();
			List<string> botFriends = _botFriends;
			JsonArray obj = jsonNode?["botFriends"] as JsonArray;
			botFriends.AddRange(((obj != null) ? (from n in obj
				select n?.GetValue<string>() ?? "" into n
				where n.Length > 0
				select n) : null) ?? Array.Empty<string>());
			ReadBotNames(jsonNode);
		}
		catch (Exception ex)
		{
			Log.Write("bot friends: " + ex.Message);
		}
		BuildBotFriends();
		BuildBotNames();
	}

	private void BuildBotFriends()
	{
		BotFriendsPanel.Children.Clear();
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		TextBox name = new TextBox
		{
			Width = 200.0,
			MaxLength = 16,
			VerticalContentAlignment = VerticalAlignment.Center
		};
		AutomationProperties.SetName(name, "Bot friend's name");
		Button button = MakeButton("Add", null);
		button.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		Button button2 = MakeButton("Add 5 for me", null);
		button2.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		button.Click += (object _, RoutedEventArgs _) =>
		{
			AddTyped();
		};
		name.KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				AddTyped();
			}
		};
		button2.Click += (object _, RoutedEventArgs _) =>
		{
			ChangeBotFriendsAsync(_botFriends.Concat((from text in BotFriendIdeas
				where !_botFriends.Contains(text, StringComparer.OrdinalIgnoreCase)
				orderby Random.Shared.Next()
				select text).Take(5)));
		};
		stackPanel.Children.Add(name);
		stackPanel.Children.Add(button);
		stackPanel.Children.Add(button2);
		BotFriendsPanel.Children.Add(stackPanel);
		if (_botFriends.Count == 0)
		{
			return;
		}
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		string[] array = _botFriends.ToArray();
		foreach (string friend in array)
		{
			Button button3 = MakeButton(friend + "   ✕", null);
			button3.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
			button3.ToolTip = "Remove " + friend;
			AutomationProperties.SetName(button3, "Remove " + friend);
			button3.Click += (object _, RoutedEventArgs _) =>
			{
				ChangeBotFriendsAsync(_botFriends.Where((string n) => n != friend));
			};
			wrapPanel.Children.Add(button3);
		}
		BotFriendsPanel.Children.Add(wrapPanel);
		void AddTyped()
		{
			string text = name.Text.Trim();
			if (!Regex.IsMatch(text, "^[A-Za-z0-9._\\- ]{3,16}$"))
			{
				ShowToast("3 to 16 letters, numbers, spaces, dots or dashes.");
			}
			else
			{
				ChangeBotFriendsAsync(_botFriends.Append(text));
			}
		}
	}

	private async Task ChangeBotFriendsAsync(IEnumerable<string> wanted)
	{
		string[] names = wanted.Distinct(StringComparer.OrdinalIgnoreCase).Take(25).ToArray();
		try
		{
			JsonObject jsonObject = new JsonObject { ["botFriends"] = new JsonArray(((IEnumerable<string>)names).Select((Func<string, JsonNode>)((string n) => n)).ToArray()) };
			using HttpClient http = BackendHost.LocalClient(8);
			using HttpResponseMessage httpResponseMessage = await http.PostAsync(BackendService.BaseUrl + "/admin/api/settings", new StringContent(jsonObject.ToJsonString(), Encoding.UTF8, "application/json"));
			if (!httpResponseMessage.IsSuccessStatusCode)
			{
				ShowToast("The bot friends couldn't be saved. Try again.");
				return;
			}
			_botFriends.Clear();
			_botFriends.AddRange(names);
			BuildBotFriends();
		}
		catch (Exception ex)
		{
			Log.Write("bot friends: " + ex.Message);
			ShowToast("The bot friends couldn't be saved. Is the backend running?");
		}
	}

	private void ReadBotNames(JsonNode? settings)
	{
		_ownBotNames.Clear();
		_ownBotNames.AddRange(Names(settings?["customBotNames"]));
		_testerBotNames.Clear();
		_testerBotNames.AddRange(Names(settings?["testerBotNames"]).OrderBy((string n) => n, StringComparer.OrdinalIgnoreCase));
		static IEnumerable<string> Names(JsonNode? list)
		{
			JsonArray obj = list as JsonArray;
			return ((obj != null) ? (from n in obj
				select n?.GetValue<string>() ?? "" into n
				where n.Length > 0
				select n) : null) ?? Array.Empty<string>();
		}
	}

	private void BuildBotNames()
	{
		BotNamesPanel.Children.Clear();
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		TextBox box = new TextBox
		{
			Width = 300.0,
			MaxLength = 4000,
			VerticalContentAlignment = VerticalAlignment.Center,
			ToolTip = "One name, or several with commas between them"
		};
		AutomationProperties.SetName(box, "Your bot names");
		Button button = MakeButton("Add", null);
		button.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		button.Click += (object _, RoutedEventArgs _) =>
		{
			AddTyped();
		};
		box.KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				AddTyped();
			}
		};
		DataObject.AddPastingHandler(box, (object _, DataObjectPastingEventArgs e) =>
		{
			if (e.DataObject.GetData(DataFormats.UnicodeText) is string text && text.Contains('\n'))
			{
				e.CancelCommand();
				box.SelectedText = string.Join(", ", text.Split(new char[2] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
			}
		});
		stackPanel.Children.Add(box);
		stackPanel.Children.Add(button);
		BotNamesPanel.Children.Add(stackPanel);
		if (_ownBotNames.Count > 0)
		{
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
			};
			string[] array = _ownBotNames.ToArray();
			foreach (string name in array)
			{
				Button button2 = MakeButton(name + "   ✕", null);
				button2.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
				button2.ToolTip = "Remove " + name;
				AutomationProperties.SetName(button2, "Remove " + name);
				button2.Click += (object _, RoutedEventArgs _) =>
				{
					ChangeBotNamesAsync(_ownBotNames.Where((string n) => n != name), Array.Empty<string>());
				};
				wrapPanel.Children.Add(button2);
			}
			BotNamesPanel.Children.Add(wrapPanel);
		}
		StackPanel tabs = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		if (_testerBotNames.Count > 0)
		{
			Tab("testers", $"Testers' names ({_testerBotNames.Count})");
		}
		Tab("core", $"RewyndFN's names ({CoreBotNames.Length})");
		BotNamesPanel.Children.Add(tabs);
		if (_botNameTab.Length != 0)
		{
			UIElementCollection children = BotNamesPanel.Children;
			TextBox textBox = new TextBox();
			IEnumerable<string> values;
			if (!(_botNameTab == "testers"))
			{
				IEnumerable<string> coreBotNames = CoreBotNames;
				values = coreBotNames;
			}
			else
			{
				IEnumerable<string> coreBotNames = _testerBotNames;
				values = coreBotNames;
			}
			textBox.Text = string.Join("   ·   ", values);
			textBox.IsReadOnly = true;
			textBox.TextWrapping = TextWrapping.Wrap;
			textBox.MaxHeight = 190.0;
			textBox.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			textBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
			textBox.FontSize = 12.5;
			children.Add(textBox);
		}
		void AddTyped()
		{
			string[] array2 = box.Text.Split(new char[4] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if (array2.Length != 0)
			{
				string text = array2.FirstOrDefault((string n) => !Regex.IsMatch(n, "^[A-Za-z0-9._\\- ]{3,16}$"));
				if (text != null)
				{
					ShowToast("\"" + ((text.Length > 20) ? (text.Substring(0, 20) + "…") : text) + "\" can't be a name: 3 to 16 letters, numbers, spaces, dots or dashes.");
				}
				else
				{
					ChangeBotNamesAsync(_ownBotNames.Concat(array2), array2);
				}
			}
		}
		void Tab(string id, string label)
		{
			Button button3 = MakeButton((_botNameTab == id) ? (label + "   ▴") : (label + "   ▾"), null);
			button3.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			button3.Click += (object _, RoutedEventArgs _) =>
			{
				_botNameTab = ((_botNameTab == id) ? "" : id);
				BuildBotNames();
			};
			tabs.Children.Add(button3);
		}
	}

	private async Task ChangeBotNamesAsync(IEnumerable<string> wanted, string[] added)
	{
		string[] source = wanted.Distinct(StringComparer.OrdinalIgnoreCase).Take(200).ToArray();
		try
		{
			JsonObject jsonObject = new JsonObject { ["customBotNames"] = new JsonArray(((IEnumerable<string>)source).Select((Func<string, JsonNode>)((string n) => n)).ToArray()) };
			using HttpClient http = BackendHost.LocalClient(15);
			using HttpResponseMessage response = await http.PostAsync(BackendService.BaseUrl + "/admin/api/settings", new StringContent(jsonObject.ToJsonString(), Encoding.UTF8, "application/json"));
			if (!response.IsSuccessStatusCode)
			{
				ShowToast("The bot names couldn't be saved. Try again.");
				return;
			}
			ReadBotNames(JsonNode.Parse(await http.GetStringAsync(BackendService.BaseUrl + "/admin/api/settings")));
			BuildBotNames();
			int num = added.Count((string n) => !_ownBotNames.Contains(n, StringComparer.OrdinalIgnoreCase));
			if (num > 0)
			{
				MainWindow mainWindow = this;
				string text;
				if (_ownBotNames.Count >= 200)
				{
					text = $"Up to {200} names of your own.";
				}
				else
				{
					text = ((num == 1) ? "One name isn't allowed, so it was left out." : $"{num} names aren't allowed, so they were left out.");
				}
				mainWindow.ShowToast(text);
			}
		}
		catch (Exception ex)
		{
			Log.Write("bot names: " + ex.Message);
			ShowToast("The bot names couldn't be saved. Is the backend running?");
		}
	}

	private void BuildBotProfile(string? profile)
	{
		_botProfile = profile;
		string text = "level";
		int[] values;
		if (profile == "mixed")
		{
			text = "mixed";
		}
		else if (profile != null && TryParseProfile(profile, out values))
		{
			values.CopyTo(_botValues, 0);
			int uniform = ((values.Distinct().Count() == 1) ? values[0] : (-1));
			text = BotPresets.FirstOrDefault(((string Tag, string Label, int Value) p) => p.Value >= 0 && p.Value == uniform).Tag ?? "custom";
		}
		_buildingBotProfile = true;
		BotProfilePanel.Children.Clear();
		_botSliderControls.Clear();
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		_botPresetPicker = Picker(BotPresets.Select(((string Tag, string Label, int Value) p) => (Tag: p.Tag, Label: p.Label)), text, OnBotPresetChosen);
		_botPresetPicker.MinWidth = 170.0;
		DockPanel.SetDock(_botPresetPicker, Dock.Right);
		dockPanel.Children.Add(_botPresetPicker);
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = "Bot profile",
			FontWeight = FontWeights.SemiBold
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = "Shape how bots aim, fight, build and survive. \"Skill level only\" uses the Skill slider above.",
			Style = (Style)FindResource("Muted"),
			FontSize = 12.0,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 2.0, 12.0, 0.0)
		});
		dockPanel.Children.Add(stackPanel);
		BotProfilePanel.Children.Add(dockPanel);
		foreach (IGrouping<string, (BotSlider, int)> item3 in from x in BotSliders.Select((BotSlider s, int i) => (s: s, i: i))
			group x by x.s.Group)
		{
			BotProfilePanel.Children.Add(new TextBlock
			{
				Text = item3.Key.ToUpperInvariant(),
				FontSize = 11.0,
				FontWeight = FontWeights.Bold,
				Margin = new Thickness(0.0, 10.0, 0.0, 4.0),
				Foreground = (Brush)FindResource("AccentBrush")
			});
			foreach (var item4 in item3)
			{
				BotSlider item = item4.Item1;
				int item2 = item4.Item2;
				Grid grid = new Grid
				{
					Margin = new Thickness(0.0, 2.0, 0.0, 2.0),
					ToolTip = item.Help
				};
				grid.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = new GridLength(170.0)
				});
				grid.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				});
				grid.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = new GridLength(44.0)
				});
				TextBlock element = new TextBlock
				{
					Text = item.Name,
					Style = (Style)FindResource("Muted"),
					VerticalAlignment = VerticalAlignment.Center
				};
				Slider slider = new Slider
				{
					Minimum = 0.0,
					Maximum = 100.0,
					Value = _botValues[item2],
					IsSnapToTickEnabled = true,
					TickFrequency = 1.0,
					IsMoveToPointEnabled = true,
					VerticalAlignment = VerticalAlignment.Center
				};
				TextBlock value = new TextBlock
				{
					Text = _botValues[item2].ToString(),
					HorizontalAlignment = HorizontalAlignment.Right,
					VerticalAlignment = VerticalAlignment.Center,
					FontWeight = FontWeights.SemiBold
				};
				Grid.SetColumn(slider, 1);
				Grid.SetColumn(value, 2);
				grid.Children.Add(element);
				grid.Children.Add(slider);
				grid.Children.Add(value);
				int at = item2;
				slider.ValueChanged += (object _, RoutedPropertyChangedEventArgs<double> e) =>
				{
					OnBotSlider(at, (int)Math.Round(e.NewValue), value);
				};
				_botSliderControls.Add((slider, value));
				BotProfilePanel.Children.Add(grid);
			}
		}
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		Button button = new Button
		{
			Content = "Import .fnp",
			Style = (Style)FindResource("GhostButton"),
			Margin = new Thickness(0.0, 0.0, 16.0, 0.0)
		};
		button.Click += (object _, RoutedEventArgs _) =>
		{
			ImportBotPreset();
		};
		Button button2 = new Button
		{
			Content = "Export .fnp",
			Style = (Style)FindResource("GhostButton")
		};
		button2.Click += (object _, RoutedEventArgs _) =>
		{
			ExportBotPreset();
		};
		stackPanel2.Children.Add(button);
		stackPanel2.Children.Add(button2);
		BotProfilePanel.Children.Add(stackPanel2);
		UpdateBotSlidersEnabled(text);
		_buildingBotProfile = false;
	}

	private void UpdateBotSlidersEnabled(string preset)
	{
		bool flag = ((preset == "level" || preset == "mixed") ? true : false);
		bool flag2 = !flag;
		foreach (var botSliderControl in _botSliderControls)
		{
			botSliderControl.Slider.Opacity = (flag2 ? 1.0 : 0.45);
		}
		UpdateModsText();
	}

	private void ShowBotSkillUse()
	{
		BotSkillSlider.IsEnabled = _botProfile == null;
		BotSkillSlider.Opacity = ((_botProfile == null) ? 1.0 : 0.45);
		if (_botProfile != null)
		{
			BotSkillText.Text = "Not used";
			BotSkillHint.Text = ((_botProfile == "mixed") ? "Every bot gets a skill of its own. Pick Skill level only below to use this slider." : "The sliders below decide. Pick Skill level only there to use this one.");
		}
	}

	private void OnBotPresetChosen(string tag)
	{
		if (!_buildingBotProfile)
		{
			(string, string, int) tuple = BotPresets.First(((string Tag, string Label, int Value) p) => p.Tag == tag);
			if (tuple.Item3 >= 0)
			{
				Array.Fill(_botValues, tuple.Item3);
			}
			string text = tag;
			string botProfile;
			if (text == "level")
			{
				botProfile = null;
			}
			else
			{
				botProfile = ((!(text == "mixed")) ? string.Join(",", _botValues) : "mixed");
			}
			_botProfile = botProfile;
			SetBotSliders();
			UpdateBotSlidersEnabled(tag);
			QueueModsSave();
		}
	}

	private void OnBotSlider(int index, int value, TextBlock label)
	{
		label.Text = value.ToString();
		if (_buildingBotProfile)
		{
			return;
		}
		_botValues[index] = value;
		_botProfile = string.Join(",", _botValues);
		_buildingBotProfile = true;
		if (_botPresetPicker != null)
		{
			_botPresetPicker.SelectedItem = _botPresetPicker.Items.OfType<ComboBoxItem>().FirstOrDefault((ComboBoxItem i) => (string)i.Tag == "custom");
		}
		_buildingBotProfile = false;
		UpdateBotSlidersEnabled("custom");
		QueueModsSave();
	}

	private void SetBotSliders()
	{
		_buildingBotProfile = true;
		for (int i = 0; i < _botSliderControls.Count && i < _botValues.Length; i++)
		{
			_botSliderControls[i].Slider.Value = _botValues[i];
			_botSliderControls[i].Value.Text = _botValues[i].ToString();
		}
		_buildingBotProfile = false;
	}

	private static bool TryParseProfile(string text, out int[] values)
	{
		values = Array.Empty<int>();
		string[] array = text.Split(',');
		if (array.Length != BotSliders.Length)
		{
			return false;
		}
		int[] array2 = new int[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			int length = array[i].Length;
			bool flag = ((length < 1 || length > 3) ? true : false);
			if (flag || !array[i].All(char.IsAsciiDigit) || !int.TryParse(array[i], out array2[i]) || array2[i] > 100)
			{
				return false;
			}
		}
		values = array2;
		return true;
	}

	private void ImportBotPreset()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "Import a bot preset",
			Filter = "Bot presets (*.fnp)|*.fnp"
		};
		if (openFileDialog.ShowDialog(this) != true)
		{
			return;
		}
		try
		{
			if (new FileInfo(openFileDialog.FileName).Length > 65536)
			{
				throw new InvalidDataException("That file is too big to be a bot preset.");
			}
			JsonObject jsonObject = (JsonNode.Parse(File.ReadAllText(openFileDialog.FileName)) as JsonObject) ?? throw new InvalidDataException("That isn't a bot preset.");
			string text = jsonObject["Format"]?.GetValue<string>();
			if ((text == "RewyndFN.FNP" || text == "Syndicate.FNP") ? true : false)
			{
				JsonNode? jsonNode = jsonObject["Version"];
				if (jsonNode != null && jsonNode.GetValue<int>() == 1)
				{
					string text2 = jsonObject["Name"]?.GetValue<string>() ?? "";
					int length = text2.Length;
					bool flag = ((length < 1 || length > 60) ? true : false);
					if (flag || text2.Any(char.IsControl))
					{
						throw new InvalidDataException("The preset's name must be 1 to 60 characters.");
					}
					bool flag2 = jsonObject["Mixed"]?.GetValue<bool>() ?? false;
					if (!(jsonObject["Values"] is JsonObject jsonObject2))
					{
						throw new InvalidDataException("The preset has no slider values.");
					}
					int[] array = new int[BotSliders.Length];
					for (int i = 0; i < BotSliders.Length; i++)
					{
						flag = !(jsonObject2[BotSliders[i].Key] is JsonValue jsonValue) || !jsonValue.TryGetValue<int>(out array[i]);
						if (!flag)
						{
							length = array[i];
							bool flag3 = ((length < 0 || length > 100) ? true : false);
							flag = flag3;
						}
						if (flag)
						{
							throw new InvalidDataException("\"" + BotSliders[i].Name + "\" must be a whole number from 0 to 100.");
						}
					}
					if (jsonObject2.Count != BotSliders.Length)
					{
						throw new InvalidDataException("The preset must have exactly the 20 sliders.");
					}
					array.CopyTo(_botValues, 0);
					BuildBotProfile(flag2 ? "mixed" : string.Join(",", _botValues));
					QueueModsSave();
					ShowToast("Imported the bot preset \"" + text2 + "\".");
					return;
				}
			}
			throw new InvalidDataException("This preset's format or version isn't supported.");
		}
		catch (Exception ex) when ((ex is JsonException || ex is InvalidDataException || ex is InvalidOperationException || ex is FormatException || ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			ShowToast("Couldn't import that preset: " + ex.Message);
		}
	}

	private void ExportBotPreset()
	{
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Title = "Export the bot preset",
			Filter = "Bot presets (*.fnp)|*.fnp",
			FileName = "RewyndFN bots.fnp"
		};
		if (saveFileDialog.ShowDialog(this) != true)
		{
			return;
		}
		try
		{
			JsonObject jsonObject = new JsonObject();
			for (int i = 0; i < BotSliders.Length; i++)
			{
				jsonObject[BotSliders[i].Key] = _botValues[i];
			}
			string fileNameWithoutExtension = System.IO.Path.GetFileNameWithoutExtension(saveFileDialog.FileName);
			JsonObject jsonObject2 = new JsonObject
			{
				["Format"] = "RewyndFN.FNP",
				["Version"] = 1,
				["Name"] = ((fileNameWithoutExtension.Length > 60) ? fileNameWithoutExtension.Substring(0, 60) : fileNameWithoutExtension),
				["Mixed"] = _botProfile == "mixed",
				["Values"] = jsonObject
			};
			File.WriteAllText(saveFileDialog.FileName, jsonObject2.ToJsonString(new JsonSerializerOptions
			{
				WriteIndented = true
			}));
			ShowToast("Bot preset exported.");
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			ShowToast("Couldn't export the preset: " + ex.Message);
		}
	}

	[DllImport("user32.dll")]
	private static extern bool IsIconic(nint window);

	private void SendBusColor()
	{
		_link?.SetBus(_settings.BusPaint ? Bus : null, _settings.BusPaintSpecial);
	}

	private static Color BusHsv(double hue, double strength, double bright)
	{
		return Color.FromRgb((byte)Math.Round(Part(5.0) * 255.0), (byte)Math.Round(Part(3.0) * 255.0), (byte)Math.Round(Part(1.0) * 255.0));
		double Part(double n)
		{
			double num = (n + hue / 60.0) % 6.0;
			return bright - bright * strength * Math.Max(0.0, Math.Min(Math.Min(num, 4.0 - num), 1.0));
		}
	}

	private static (double Hue, double Strength, double Bright) ToHsv(Color color)
	{
		double num = (double)(int)color.R / 255.0;
		double num2 = (double)(int)color.G / 255.0;
		double num3 = (double)(int)color.B / 255.0;
		double num4 = Math.Max(num, Math.Max(num2, num3));
		double num5 = num4 - Math.Min(num, Math.Min(num2, num3));
		double num6;
		if (num5 <= 0.0)
		{
			num6 = 0.0;
		}
		else if (num4 == num)
		{
			num6 = 60.0 * ((num2 - num3) / num5 % 6.0);
		}
		else
		{
			num6 = ((num4 == num2) ? (60.0 * ((num3 - num) / num5 + 2.0)) : (60.0 * ((num - num2) / num5 + 4.0)));
		}
		return (Hue: (num6 < 0.0) ? (num6 + 360.0) : num6, Strength: (num4 <= 0.0) ? 0.0 : (num5 / num4), Bright: num4);
	}

	private static Color? ColorOf(string code)
	{
		code = code.Trim().TrimStart('#');
		if (code.Length != 6 || !uint.TryParse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
		{
			return null;
		}
		return Color.FromRgb((byte)(result >> 16), (byte)(result >> 8), (byte)result);
	}

	private static BitmapSource WheelPicture()
	{
		byte[] array = new byte[640000];
		for (int i = 0; i < 400; i++)
		{
			for (int j = 0; j < 400; j++)
			{
				double num = (double)j + 0.5 - 200.0;
				double num2 = (double)i + 0.5 - 200.0;
				double num3 = Math.Sqrt(num * num + num2 * num2);
				double num4 = Math.Clamp(200.0 - num3, 0.0, 1.0);
				if (!(num4 <= 0.0))
				{
					Color color = BusHsv((Math.Atan2(num2, num) * 180.0 / Math.PI + 450.0) % 360.0, Math.Min(1.0, num3 / 198.0), 1.0);
					int num5 = (i * 400 + j) * 4;
					ref byte reference = ref array[num5];
					ref byte reference2 = ref array[num5 + 1];
					ref byte reference3 = ref array[num5 + 2];
					ref byte reference4 = ref array[num5 + 3];
					byte b = (byte)((double)(int)color.B * num4);
					byte b2 = (byte)((double)(int)color.G * num4);
					byte b3 = (byte)((double)(int)color.R * num4);
					byte b4 = (byte)(255.0 * num4);
					reference = b;
					reference2 = b2;
					reference3 = b3;
					reference4 = b4;
				}
			}
		}
		BitmapSource bitmapSource = BitmapSource.Create(400, 400, 192.0, 192.0, PixelFormats.Pbgra32, null, array, 1600);
		bitmapSource.Freeze();
		return bitmapSource;
	}

	private static Color BusOwn(int part, bool second)
	{
		if (second)
		{
			return Color.FromRgb(240, 241, 244);
		}
		bool flag = (uint)(part - 2) <= 1u;
		Color result;
		if (flag)
		{
			result = Color.FromRgb(164, 169, 178);
		}
		else
		{
			result = ((part == 0) ? Color.FromRgb(39, 183, 207) : Color.FromRgb(58, 111, 240));
		}
		return result;
	}

	private Grid BusStudioWithGame()
	{
		Grid host = new Grid();
		if (Open())
		{
			host.Children.Add(BusStudio());
			return host;
		}
		bool calm = _settings.ReducedMotion;
		CubicEase soft = new CubicEase
		{
			EasingMode = EasingMode.EaseOut
		};
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(28.0, 34.0, 28.0, 34.0)
		};
		Grid grid = new Grid
		{
			Width = 116.0,
			Height = 116.0,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		Ellipse ellipse = new Ellipse
		{
			Width = 84.0,
			Height = 84.0,
			StrokeThickness = 2.0,
			Stroke = Brushes.White,
			Opacity = 0.0,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = new ScaleTransform()
		};
		Ellipse ellipse2 = new Ellipse
		{
			Width = 84.0,
			Height = 84.0,
			Fill = new SolidColorBrush(Color.FromArgb(56, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		};
		Ellipse turning = new Ellipse
		{
			Width = 84.0,
			Height = 84.0,
			StrokeThickness = 4.0,
			StrokeDashArray = new DoubleCollection { 14.0, 100.0 },
			StrokeDashCap = PenLineCap.Round,
			Visibility = Visibility.Collapsed,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = new RotateTransform()
		};
		turning.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
		Polygon polygon = new Polygon
		{
			Points = new PointCollection
			{
				new Point(0.0, 0.0),
				new Point(28.0, 17.0),
				new Point(0.0, 34.0)
			},
			Fill = Brushes.White,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			StrokeLineJoin = PenLineJoin.Round,
			Stroke = Brushes.White,
			StrokeThickness = 4.0
		};
		UIElement[] array = new UIElement[4] { ellipse, ellipse2, turning, polygon };
		foreach (UIElement element in array)
		{
			grid.Children.Add(element);
		}
		stackPanel.Children.Add(grid);
		TextBlock head = Line("Open RewyndFN first", 27.0, FontWeights.Bold, byte.MaxValue, new Thickness(0.0, 14.0, 0.0, 0.0));
		TextBlock about = Line("Your real bus comes live from the game. Start RewyndFN, wait for the lobby, and come back here to paint it.", 14.5, FontWeights.Normal, 216, new Thickness(0.0, 8.0, 0.0, 0.0));
		stackPanel.Children.Add(head);
		stackPanel.Children.Add(about);
		WrapPanel wrapPanel = new WrapPanel
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 24.0, 0.0, 0.0)
		};
		Button start = MakeButton("Open RewyndFN", null);
		start.FontSize = 16.0;
		start.Padding = new Thickness(26.0, 12.0, 26.0, 12.0);
		start.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		OnAccent(start, "Open RewyndFN");
		Button button = new Button
		{
			Content = "Pick colors without it",
			Style = (Style)FindResource("GhostButton"),
			Foreground = Brushes.White,
			VerticalAlignment = VerticalAlignment.Center
		};
		wrapPanel.Children.Add(start);
		wrapPanel.Children.Add(button);
		stackPanel.Children.Add(wrapPanel);
		Canvas sky = new Canvas
		{
			ClipToBounds = true,
			IsHitTestVisible = false
		};
		List<(System.Windows.Shapes.Path Cloud, double Top, double Seconds, double Start)> clouds = new List<(System.Windows.Shapes.Path, double, double, double)>();
		Cloud(36.0, 1.1, 26.0, 0.12, 0.16);
		Cloud(250.0, 1.7, 38.0, 0.55, 0.1);
		Cloud(120.0, 0.8, 19.0, 0.8, 0.13);
		Cloud(330.0, 0.9, 23.0, 0.25, 0.14);
		sky.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			foreach (var item4 in clouds)
			{
				System.Windows.Shapes.Path item = item4.Cloud;
				double item2 = item4.Seconds;
				double item3 = item4.Start;
				double num2 = e.NewSize.Width + 260.0;
				if (calm)
				{
					Canvas.SetLeft(item, item3 * num2 - 200.0);
				}
				else
				{
					DoubleAnimation doubleAnimation = new DoubleAnimation(e.NewSize.Width + 10.0, -250.0, TimeSpan.FromSeconds(item2))
					{
						RepeatBehavior = RepeatBehavior.Forever,
						BeginTime = TimeSpan.FromSeconds((0.0 - item3) * item2)
					};
					Timeline.SetDesiredFrameRate(doubleAnimation, 40);
					item.BeginAnimation(Canvas.LeftProperty, doubleAnimation);
				}
			}
		};
		Border note = new Border
		{
			Margin = new Thickness(28.0, 14.0, 28.0, 28.0),
			MinHeight = 430.0,
			CornerRadius = new CornerRadius(18.0),
			RenderTransformOrigin = new Point(0.5, 0.5),
			Background = new LinearGradientBrush
			{
				StartPoint = new Point(0.0, 0.0),
				EndPoint = new Point(0.3, 1.0),
				GradientStops = 
				{
					new GradientStop(Color.FromRgb(79, 147, 218), 0.0),
					new GradientStop(Color.FromRgb(42, 85, 164), 0.6),
					new GradientStop(Color.FromRgb(22, 42, 92), 1.0)
				}
			},
			Child = new Grid
			{
				Children = 
				{
					(UIElement)sky,
					(UIElement)stackPanel
				}
			}
		};
		AutomationProperties.SetName(note, "Open RewyndFN first, then paint your bus");
		host.Children.Add(note);
		if (!calm)
		{
			int num = 0;
			foreach (FrameworkElement child in stackPanel.Children)
			{
				TranslateTransform translateTransform = (TranslateTransform)(child.RenderTransform = new TranslateTransform(0.0, 18.0));
				child.Opacity = 0.0;
				TimeSpan value = TimeSpan.FromMilliseconds(90 + 70 * num++);
				child.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(320L))
				{
					BeginTime = value,
					EasingFunction = soft
				});
				translateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(380L))
				{
					BeginTime = value,
					EasingFunction = soft
				});
			}
			DoubleAnimation animation = new DoubleAnimation(1.0, 1.36, TimeSpan.FromSeconds(1.9))
			{
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = soft
			};
			ScaleTransform scaleTransform = (ScaleTransform)ellipse.RenderTransform;
			scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
			ellipse.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.7, 0.0, TimeSpan.FromSeconds(1.9))
			{
				RepeatBehavior = RepeatBehavior.Forever
			});
		}
		DispatcherTimer watch = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(350L)
		};
		bool gone = false;
		start.Click += (object _, RoutedEventArgs _) =>
		{
			if (!_playStarting)
			{
				OnPlay(start, new RoutedEventArgs());
			}
		};
		button.Click += (object _, RoutedEventArgs _) =>
		{
			Reveal();
		};
		bool said = false;
		watch.Tick += (object? _, EventArgs _) =>
		{
			bool flag = Open();
			if (flag)
			{
				_client.Process.Refresh();
			}
			if (flag && _client.Process.MainWindowHandle != IntPtr.Zero)
			{
				Reveal();
			}
			else
			{
				bool flag2 = _playStarting | flag;
				if (flag2 != said)
				{
					Starting(said = flag2);
				}
			}
		};
		host.Loaded += (object _, RoutedEventArgs _) =>
		{
			if (!gone)
			{
				watch.Start();
			}
		};
		host.Unloaded += (object _, RoutedEventArgs _) =>
		{
			watch.Stop();
		};
		return host;
		void Cloud(double top, double size, double seconds, double begins, double shows)
		{
			System.Windows.Shapes.Path path = new System.Windows.Shapes.Path
			{
				Data = Geometry.Parse("M20,60 A20,20 0 0 1 24,20 A30,30 0 0 1 80,12 A24,24 0 0 1 124,26 A18,18 0 0 1 122,60 Z"),
				Fill = Brushes.White,
				Opacity = shows,
				RenderTransform = new ScaleTransform(size, size)
			};
			Canvas.SetTop(path, top);
			sky.Children.Add(path);
			clouds.Add((path, top, seconds, begins));
		}
		static TextBlock Line(string text, double size, FontWeight weight, byte alpha, Thickness margin)
		{
			return new TextBlock
			{
				Text = text,
				FontSize = size,
				FontWeight = weight,
				Foreground = new SolidColorBrush(Color.FromArgb(alpha, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
				TextAlignment = TextAlignment.Center,
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = 470.0,
				Margin = margin
			};
		}
		bool Open()
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null)
				{
					return !process.HasExited;
				}
			}
			return false;
		}
		void Reveal()
		{
			if (!gone)
			{
				gone = true;
				watch.Stop();
				FrameworkElement studio = BusStudio();
				if (calm)
				{
					host.Children.Clear();
					host.Children.Add(studio);
				}
				else
				{
					ScaleTransform scaleTransform2 = new ScaleTransform();
					note.RenderTransform = scaleTransform2;
					DoubleAnimation animation2 = new DoubleAnimation(0.96, TimeSpan.FromMilliseconds(220L))
					{
						EasingFunction = soft
					};
					scaleTransform2.BeginAnimation(ScaleTransform.ScaleXProperty, animation2);
					scaleTransform2.BeginAnimation(ScaleTransform.ScaleYProperty, animation2);
					DoubleAnimation doubleAnimation = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(220L));
					doubleAnimation.Completed += (object? _, EventArgs _) =>
					{
						host.Children.Clear();
						TranslateTransform translateTransform2 = new TranslateTransform(0.0, 26.0);
						studio.RenderTransform = translateTransform2;
						studio.Opacity = 0.0;
						host.Children.Add(studio);
						studio.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(300L)));
						translateTransform2.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(360L))
						{
							EasingFunction = soft
						});
					};
					note.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
				}
			}
		}
		void Starting(bool on)
		{
			head.Text = (on ? "RewyndFN is starting…" : "Open RewyndFN first");
			about.Text = (on ? "This opens by itself as soon as the game is up." : "Your real bus comes live from the game. Start RewyndFN, wait for the lobby, and come back here to paint it.");
			start.IsEnabled = !on;
			turning.Visibility = ((!on) ? Visibility.Collapsed : Visibility.Visible);
			if (!calm)
			{
				((RotateTransform)turning.RenderTransform).BeginAnimation(RotateTransform.AngleProperty, on ? new DoubleAnimation(0.0, 360.0, TimeSpan.FromSeconds(1.1))
				{
					RepeatBehavior = RepeatBehavior.Forever
				} : null);
			}
		}
	}

	private FrameworkElement BusStudio()
	{
		BusDesign busDesign = (_settings.Bus = Bus.Checked(_settings.BusColor));
		BusDesign bus = busDesign;
		Border element = BusView(out Action<Action<int>> picked);
		StackPanel tools = new StackPanel();
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(-4.0, 0.0, 0.0, 6.0)
		};
		StackPanel below = new StackPanel();
		tools.Children.Add(wrapPanel);
		tools.Children.Add(below);
		List<RadioButton> chips = new List<RadioButton>();
		for (int i = 0; i < BusPartNames.Length; i++)
		{
			int part = i;
			RadioButton radioButton = BusChip(BusPartNames[i], "BusParts", part == _busPart);
			radioButton.Checked += (object _, RoutedEventArgs _) =>
			{
				_busPart = part;
				_busSecond = false;
				Fill();
			};
			chips.Add(radioButton);
			wrapPanel.Children.Add(radioButton);
		}
		picked((int index) =>
		{
			chips[index].IsChecked = true;
		});
		Fill();
		StackPanel left = new StackPanel
		{
			Margin = new Thickness(0.0, 0.0, 24.0, 0.0)
		};
		left.Children.Add(element);
		WrapPanel wrapPanel2 = new WrapPanel
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
		};
		wrapPanel2.Children.Add(Act("Surprise me", "A bus made up at random", () =>
		{
			BusAtRandom(bus);
		}));
		wrapPanel2.Children.Add(Act("Reset", "Back to the game's own bus", () =>
		{
			BusDesign busDesign3 = BusDesign.Default("");
			for (int j = 0; j < 4; j++)
			{
				bus.Parts[j] = busDesign3.Parts[j];
			}
			_settings.BusColor = "";
			_busSecond = false;
			ShowToast("Your bus is back to the game's own look.");
		}));
		left.Children.Add(wrapPanel2);
		Grid both = new Grid
		{
			Margin = new Thickness(28.0, 14.0, 28.0, 28.0)
		};
		both.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		both.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(372.0)
		});
		Grid.SetColumn(tools, 1);
		both.Children.Add(left);
		both.Children.Add(tools);
		both.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			bool flag = e.NewSize.Width < 700.0;
			if (flag != (Grid.GetColumn(tools) == 0))
			{
				if (flag && both.RowDefinitions.Count == 0)
				{
					both.RowDefinitions.Add(new RowDefinition
					{
						Height = GridLength.Auto
					});
					both.RowDefinitions.Add(new RowDefinition
					{
						Height = GridLength.Auto
					});
				}
				Grid.SetColumn(tools, (!flag) ? 1 : 0);
				Grid.SetRow(tools, flag ? 1 : 0);
				both.ColumnDefinitions[1].Width = new GridLength((!flag) ? 372 : 0);
				left.Margin = new Thickness(0.0, 0.0, (!flag) ? 24 : 0, flag ? 22 : 0);
			}
		};
		return new StackPanel
		{
			Children = 
			{
				(UIElement)BusPicker(),
				(UIElement)both
			}
		};
		Button Act(string text, string about, Action act)
		{
			Button button = new Button();
			button.Content = text;
			button.Style = (Style)FindResource("GhostButton");
			button.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
			button.ToolTip = about;
			button.Click += (object _, RoutedEventArgs _) =>
			{
				act();
				SendBusColor();
				SaveSettingsQuietly();
				Fill();
			};
			return button;
		}
		void Fill()
		{
			below.Children.Clear();
			BusTools(below, bus, _busPart, Fill);
		}
	}

	private string SpecialBus()
	{
		EventsApi.GameEvent busEvent = BusEvent;
		if ((object)busEvent == null || !SpecialBuses.TryGetValue(busEvent.Mode, out (string, string) value))
		{
			return "";
		}
		return value.Item2;
	}

	private StackPanel BusPicker()
	{
		StackPanel body = new StackPanel
		{
			Margin = new Thickness(28.0, 6.0, 28.0, 0.0)
		};
		Fill();
		if (BusEvent == null && _settings.FriendAddress.Length == 0)
		{
			DispatcherTimer wait = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(400L)
			};
			wait.Tick += (object? _, EventArgs _) =>
			{
				if (!body.IsLoaded || !_eventsLoading)
				{
					wait.Stop();
				}
				if (!_eventsLoading)
				{
					Fill();
				}
			};
			body.Loaded += (object _, RoutedEventArgs _) =>
			{
				if (_eventsLoading)
				{
					wait.Start();
				}
			};
		}
		return body;
		void Fill()
		{
			body.Children.Clear();
			body.Children.Add(Muted("Bus", new Thickness(0.0, 4.0, 0.0, 6.0)));
			EventsApi.GameEvent item = BusEvent;
			if ((object)item == null)
			{
				UIElementCollection children = body.Children;
				MainWindow mainWindow = this;
				string text;
				if (_eventsLoading)
				{
					text = "Looking for this version's buses…";
				}
				else
				{
					text = ((_settings.FriendAddress.Length > 0) ? "Your friend's match picks the bus." : "This version only has the standard bus. Christmas bus: 1.11, 2.1, 7.00 and 7.10. Halloween bus: 6.20 to 7.40 and 14.20 to 14.60. Birthday buses: 5.10, 9.41 and 14.20 to 14.60.");
				}
				children.Add(mainWindow.Muted(text, new Thickness(0.0)));
			}
			else
			{
				WrapPanel row = new WrapPanel
				{
					Margin = new Thickness(-4.0, 0.0, 0.0, 0.0)
				};
				foreach (var mode2 in item.Modes)
				{
					string mode = mode2.Id;
					object obj;
					if (!(mode == "dates"))
					{
						if (!(mode == "standard"))
						{
							if (SpecialBuses.TryGetValue(mode, out (string, string) value))
							{
								(obj, _) = value;
							}
							else
							{
								obj = null;
							}
						}
						else
						{
							obj = "Standard";
						}
					}
					else
					{
						obj = "As it was that season";
					}
					string name = (string)obj;
					if (name != null)
					{
						RadioButton radioButton = BusChip(name, "BusKind", item.Mode == mode);
						radioButton.Checked += async (object _, RoutedEventArgs _) =>
						{
							BuildInfo build = _build;
							if ((object)build != null)
							{
								row.IsEnabled = false;
								try
								{
									EventsApi.BuildEvents events = await EventsApi.SetAsync(build.Changelist, item.Id, mode);
									_events = events;
									ShowToast((!_events.EventsOn) ? "Turn on Seasonal events (Mods, Events) for this bus to fly." : (name + " bus: it flies in your next match" + (SpecialBuses.ContainsKey(mode) ? ", with its own music" : "") + "."));
								}
								catch (Exception ex)
								{
									Log.Write("bus: " + ex.Message);
									ShowToast("Couldn't change it: " + ex.Message);
								}
								Fill();
							}
						};
						row.Children.Add(radioButton);
					}
				}
				body.Children.Add(row);
				if (SpecialBuses.ContainsKey(item.Mode))
				{
					CheckBox paint = new CheckBox
					{
						Content = "Paint my colors on this bus too",
						IsChecked = _settings.BusPaintSpecial,
						Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
						HorizontalAlignment = HorizontalAlignment.Left
					};
					paint.Click += (object _, RoutedEventArgs _) =>
					{
						_settings.BusPaintSpecial = paint.IsChecked == true;
						SendBusColor();
						SaveSettingsQuietly();
					};
					body.Children.Add(paint);
				}
			}
		}
	}

	private static void BusAtRandom(BusDesign bus)
	{
		Random shared = Random.Shared;
		double hue = shared.NextDouble() * 360.0;
		double[] array = new double[5] { 0.0, 30.0, 150.0, 180.0, 210.0 };
		for (int i = 0; i < 4; i++)
		{
			BusPart obj = bus.Parts[i];
			obj.Main = Any(array[shared.Next(array.Length)], 0.55 + shared.NextDouble() * 0.45, 0.75 + shared.NextDouble() * 0.25);
			obj.Second = ((shared.Next(3) == 0) ? "F2F2F2" : Any(array[shared.Next(array.Length)], 0.4 + shared.NextDouble() * 0.6, 0.5 + shared.NextDouble() * 0.5));
			obj.Rainbow = shared.Next(12) == 0;
			obj.Marks = shared.Next(2, 9) * 2;
			obj.Kind = ((shared.Next(2) != 0) ? shared.Next(BusDesign.Patterns.Length) : 0);
		}
		string Any(double turn, double strength, double bright)
		{
			Color color = BusHsv((hue + turn) % 360.0, strength, bright);
			return $"{color.R:X2}{color.G:X2}{color.B:X2}";
		}
	}

	private RadioButton BusChip(string text, string group, bool on)
	{
		RadioButton radioButton = new RadioButton();
		radioButton.Content = text;
		radioButton.GroupName = group;
		radioButton.IsChecked = on;
		radioButton.SetResourceReference(FrameworkElement.StyleProperty, "Chip");
		AutomationProperties.SetName(radioButton, text);
		return radioButton;
	}

	private StackPanel BusSlider(string name, double from, double to, double value, double step, Func<double, string> says, Action<double> set)
	{
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 16.0, 0.0, 6.0)
		};
		TextBlock number = Muted(says(value), new Thickness(0.0));
		DockPanel.SetDock(number, Dock.Right);
		dockPanel.Children.Add(number);
		dockPanel.Children.Add(Muted(name, new Thickness(0.0)));
		Slider slider = new Slider
		{
			Minimum = from,
			Maximum = to,
			Value = value,
			TickFrequency = step,
			IsSnapToTickEnabled = true,
			IsMoveToPointEnabled = true
		};
		AutomationProperties.SetName(slider, name);
		slider.ValueChanged += (object _, RoutedPropertyChangedEventArgs<double> _) =>
		{
			number.Text = says(slider.Value);
			set(slider.Value);
		};
		slider.LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			SaveSettingsQuietly();
		};
		slider.KeyUp += (object _, KeyEventArgs _) =>
		{
			SaveSettingsQuietly();
		};
		return new StackPanel
		{
			Children = 
			{
				(UIElement)dockPanel,
				(UIElement)slider
			}
		};
	}

	private void BusTools(StackPanel body, BusDesign bus, int at, Action refill)
	{
		BusPart part = bus.Parts[at];
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(-4.0, 4.0, 0.0, 10.0)
		};
		bool[] array = new bool[2] { false, true };
		foreach (bool second in array)
		{
			string text;
			if (second)
			{
				bool flag = (uint)(at - 2) <= 1u;
				if (flag)
				{
					text = "Detail color";
				}
				else
				{
					text = ((part.Kind == 0) ? "Trim color" : "Trim & pattern color");
				}
			}
			else
			{
				text = "Main color";
			}
			RadioButton radioButton = BusChip(text, "BusWhich", _busSecond == second);
			radioButton.Checked += (object _, RoutedEventArgs _) =>
			{
				_busSecond = second;
				refill();
			};
			wrapPanel.Children.Add(radioButton);
		}
		body.Children.Add(wrapPanel);
		bool isSecond = _busSecond;
		Button own = new Button
		{
			Content = "Use the game's color",
			Style = (Style)FindResource("GhostButton")
		};
		Color? color = ColorOf(isSecond ? part.Second : part.Main);
		Own();
		body.Children.Add(BusWheel(color ?? BusOwn(at, isSecond), !color.HasValue, (string code) =>
		{
			if (isSecond)
			{
				part.Second = code;
			}
			else
			{
				part.Main = code;
			}
			Own();
			SendBusColor();
		}));
		WrapPanel wrapPanel2 = new WrapPanel
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		CheckBox rainbow = new CheckBox
		{
			Content = "Rainbow",
			IsChecked = part.Rainbow,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 18.0, 0.0),
			ToolTip = "The main color runs through the rainbow"
		};
		rainbow.Click += (object _, RoutedEventArgs _) =>
		{
			part.Rainbow = rainbow.IsChecked == true;
			Own();
			SendBusColor();
			SaveSettingsQuietly();
		};
		wrapPanel2.Children.Add(rainbow);
		own.Click += (object _, RoutedEventArgs _) =>
		{
			if (isSecond)
			{
				part.Second = "";
			}
			else
			{
				part.Main = "";
				part.Rainbow = false;
			}
			SendBusColor();
			SaveSettingsQuietly();
			refill();
		};
		wrapPanel2.Children.Add(own);
		body.Children.Add(wrapPanel2);
		body.Children.Add(Muted("Pattern", new Thickness(0.0, 16.0, 0.0, 6.0)));
		WrapPanel wrapPanel3 = new WrapPanel
		{
			Margin = new Thickness(-4.0, 0.0, 0.0, 0.0)
		};
		for (int num = 0; num < BusDesign.Patterns.Length; num++)
		{
			int kind = num;
			RadioButton radioButton2 = BusChip(BusDesign.Patterns[num], "BusKinds", part.Kind == kind);
			radioButton2.Checked += (object _, RoutedEventArgs _) =>
			{
				part.Kind = kind;
				SendBusColor();
				SaveSettingsQuietly();
				refill();
			};
			wrapPanel3.Children.Add(radioButton2);
		}
		body.Children.Add(wrapPanel3);
		if (part.Kind != 0)
		{
			body.Children.Add(BusSlider("How many", 2.0, 24.0, part.Marks, 2.0, (double v) => $"{v:0}", (double v) =>
			{
				part.Marks = (int)v;
				SendBusColor();
			}));
		}
		void Own()
		{
			own.IsEnabled = (isSecond ? part.Second : part.Main).Length > 0 || (!isSecond && part.Rainbow);
		}
	}

	private Border BusView(out Action<Action<int>> picked)
	{
		double turn = 0.62;
		double tilt = 0.14;
		double far = 3.3;
		WriteableBitmap picture = new WriteableBitmap(752, 678, 192.0, 192.0, PixelFormats.Pbgra32, null);
		Image image = new Image
		{
			Stretch = Stretch.Uniform,
			IsHitTestVisible = false
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.LowQuality);
		string kept = System.IO.Path.Combine(Paths.Data, "bus-view.png");
		Grid stage = new Grid
		{
			Background = Brushes.Transparent,
			Cursor = Cursors.SizeAll,
			ClipToBounds = true
		};
		image.Width = 501.0;
		image.Height = 452.0;
		image.HorizontalAlignment = HorizontalAlignment.Center;
		stage.Children.Add(image);
		TextBlock hint = Muted("", new Thickness(0.0));
		hint.HorizontalAlignment = HorizontalAlignment.Center;
		hint.VerticalAlignment = VerticalAlignment.Bottom;
		hint.TextAlignment = TextAlignment.Center;
		hint.Foreground = new SolidColorBrush(Color.FromArgb(224, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		hint.IsHitTestVisible = false;
		Border badge = new Border
		{
			Child = hint,
			Background = new SolidColorBrush(Color.FromArgb(112, 8, 16, 36)),
			CornerRadius = new CornerRadius(12.0),
			Padding = new Thickness(12.0, 5.0, 12.0, 6.0),
			Margin = new Thickness(16.0, 0.0, 16.0, 12.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Bottom,
			IsHitTestVisible = false
		};
		stage.Children.Add(badge);
		Border frame = new Border
		{
			Height = 470.0,
			CornerRadius = new CornerRadius(18.0),
			Focusable = true,
			Child = stage,
			Background = new RadialGradientBrush
			{
				GradientOrigin = new Point(0.5, 0.4),
				Center = new Point(0.5, 0.45),
				RadiusX = 0.8,
				RadiusY = 0.8,
				GradientStops = 
				{
					new GradientStop(Color.FromRgb(87, 154, 221), 0.0),
					new GradientStop(Color.FromRgb(36, 75, 146), 0.65),
					new GradientStop(Color.FromRgb(18, 34, 76), 1.0)
				}
			}
		};
		AutomationProperties.SetName(frame, "Your Battle Bus in 3D");
		BusCamera eye = null;
		int eyePid = 0;
		long since = 0L;
		int shots = 0;
		long tried = 0L;
		long kept_ = 0L;
		long last = Environment.TickCount64;
		bool live = false;
		bool still = _settings.ReducedMotion;
		string version = null;
		string told = null;
		Old();
		frame.Loaded += (object _, RoutedEventArgs _) =>
		{
			CompositionTarget.Rendering += Tick;
		};
		frame.Unloaded += (object _, RoutedEventArgs _) =>
		{
			CompositionTarget.Rendering -= Tick;
			Close();
		};
		Action<int> pick = null;
		picked = (Action<int> act) =>
		{
			pick = act;
		};
		Point last_ = default;
		Point first = default;
		stage.MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			frame.Focus();
			still = true;
			last_ = (first = e.GetPosition(stage));
			stage.CaptureMouse();
			e.Handled = true;
		};
		stage.MouseMove += (object _, MouseEventArgs e) =>
		{
			if (stage.IsMouseCaptured)
			{
				Point position = e.GetPosition(stage);
				turn -= (position.X - last_.X) * 0.01;
				tilt = Math.Clamp(tilt + (position.Y - last_.Y) * 0.007, -0.9, 1.35);
				last_ = position;
			}
		};
		stage.MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			if (stage.IsMouseCaptured)
			{
				stage.ReleaseMouseCapture();
				if (live && !((e.GetPosition(stage) - first).Length > 4.0))
				{
					Point position = e.GetPosition(image);
					double num = Math.Cos(tilt);
					double num2 = Math.Tan(Math.PI * 7.0 / 60.0);
					double z = Lift();
					double num3 = (position.X / image.Width * 2.0 - 1.0) * num2;
					double num4 = (1.0 - position.Y / image.Height * 2.0) * num2 * image.Height / image.Width;
					Vector3D vector3D = new Vector3D(Math.Cos(turn) * num, Math.Sin(turn) * num, Math.Sin(tilt));
					Vector3D vector3D2 = new Vector3D(0.0 - Math.Sin(turn), Math.Cos(turn), 0.0);
					Vector3D vector = -vector3D + vector3D2 * num3 + Vector3D.CrossProduct(vector3D, vector3D2) * num4;
					vector.Normalize();
					(float X, float Y, float Z, float Radius) balloon = eye.Balloon;
					float item = balloon.X;
					float item2 = balloon.Y;
					float item3 = balloon.Z;
					float item4 = balloon.Radius;
					Vector3D vector2 = new Point3D(item, 0f - item2, item3) - (new Point3D(0.0, 0.0, z) + vector3D * far);
					pick?.Invoke((!(Vector3D.CrossProduct(vector2, vector).Length < (double)item4 * 1.05)) ? 1 : 0);
				}
			}
		};
		stage.MouseWheel += (object _, MouseWheelEventArgs e) =>
		{
			far = Math.Clamp(far - (double)e.Delta * 0.0014, 1.15, 4.4);
			e.Handled = true;
		};
		frame.KeyDown += (object _, KeyEventArgs e) =>
		{
			Key key = e.Key;
			if ((uint)(key - 23) <= 3u)
			{
				still = true;
				turn += ((e.Key == Key.Left) ? 0.12 : ((e.Key == Key.Right) ? (-0.12) : 0.0));
				tilt = Math.Clamp(tilt + ((e.Key == Key.Up) ? 0.08 : ((e.Key == Key.Down) ? (-0.08) : 0.0)), -0.9, 1.35);
				e.Handled = true;
			}
		};
		return frame;
		void Close()
		{
			if (live)
			{
				try
				{
					PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder
					{
						Frames = { BitmapFrame.Create(new WriteableBitmap(picture)) }
					};
					using FileStream stream = File.Create(kept);
					pngBitmapEncoder.Save(stream);
				}
				catch (Exception ex)
				{
					Log.Write("bus view: " + ex.Message);
				}
			}
			live = false;
			eye?.Dispose();
			eye = null;
		}
		BusCamera.View Here()
		{
			return new BusCamera.View((float)turn, (float)tilt, (float)far, (float)Lift());
		}
		void Keep()
		{
			if (eye != null && version != null)
			{
				string text = SpecialBus();
				if (text != null && text.Length > 0)
				{
					string text2 = eye.SeenSpecial();
					if (text2 != null && text2.Length > 0 && _settings.BusKnown.GetValueOrDefault(version + " " + text) != text2)
					{
						_settings.BusKnown[version + " " + text] = text2;
						SaveSettingsQuietly();
					}
				}
			}
			if (eye != null && version != null)
			{
				string text3 = eye.Seen();
				if (text3 != null && text3.Length > 0 && _settings.BusKnown.GetValueOrDefault(version) != text3)
				{
					_settings.BusKnown[version] = text3;
					SaveSettingsQuietly();
				}
			}
		}
		double Lift()
		{
			return -0.74 * Math.Clamp((3.0 - far) / 1.3, 0.0, 1.0);
		}
		void Old()
		{
			image.Source = null;
			try
			{
				if (File.Exists(kept))
				{
					BitmapImage bitmapImage = new BitmapImage();
					bitmapImage.BeginInit();
					bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
					bitmapImage.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
					bitmapImage.UriSource = new Uri(kept);
					bitmapImage.EndInit();
					image.Source = bitmapImage;
				}
			}
			catch (Exception ex)
			{
				Log.Write("bus view: " + ex.Message);
			}
		}
		void Tick(object? sender, EventArgs e)
		{
			long tickCount = Environment.TickCount64;
			long num = Math.Min(100L, tickCount - last);
			last = tickCount;
			if (!frame.IsVisible)
			{
				return;
			}
			GameSession client = _client;
			int num2;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					num2 = client.Process.Id;
					goto IL_005e;
				}
			}
			num2 = 0;
			goto IL_005e;
			IL_005e:
			int num3 = num2;
			if (eye != null && num3 != eyePid)
			{
				Close();
				Old();
			}
			if (eye == null && num3 != 0 && _settings.BusPaint && tickCount - tried > 700)
			{
				tried = tickCount;
				if ((eye = BusCamera.TryOpen(eyePid = num3)) != null)
				{
					version = _build?.Changelist.ToString();
					told = null;
				}
			}
			if (eye != null)
			{
				string text = SpecialBus();
				object obj;
				if (text.Length <= 0)
				{
					obj = ((version != null) ? (_settings.BusKnown.GetValueOrDefault(version) ?? "") : "");
				}
				else
				{
					string valueOrDefault = _settings.BusKnown.GetValueOrDefault(version + " " + text);
					obj = "E|" + text + ((valueOrDefault != null && valueOrDefault.Length > 0) ? ("|" + valueOrDefault) : "");
				}
				string text2 = (string)obj;
				if (text2 != told)
				{
					eye.Tell(told = text2);
				}
			}
			TextBlock textBlock = hint;
			string text3;
			if (_settings.BusPaint)
			{
				if (num3 != 0)
				{
					if (eye == null)
					{
						text3 = "Waiting for RewyndFN…";
					}
					else if (eye.State == 1)
					{
						text3 = "Ride the bus once on this version, and it shows up here from then on.";
					}
					else if (IsIconic(_client.Process.MainWindowHandle))
					{
						text3 = "RewyndFN is minimized. Bring it back and your bus shows up here.";
					}
					else if (eye.State == 4)
					{
						text3 = "You're in a match: your colors change live on the bus there. The 3D view is back in the lobby.";
					}
					else if (eye.State == 3)
					{
						text3 = "This version's files don't have that bus's model anymore. The standard bus flies.";
					}
					else if (live)
					{
						text3 = (still ? "" : "Drag to turn, scroll to get closer");
					}
					else
					{
						text3 = "Go into the Battle Royale lobby and your bus shows up here.";
					}
				}
				else
				{
					text3 = "Open RewyndFN to see your bus live here.";
				}
			}
			else
			{
				text3 = "Turn the customizer on and open RewyndFN to see your bus here.";
			}
			textBlock.Text = text3;
			badge.Visibility = ((hint.Text.Length <= 0) ? Visibility.Collapsed : Visibility.Visible);
			if (eye != null)
			{
				if (tickCount - kept_ > 2000)
				{
					kept_ = tickCount;
					Keep();
				}
				if (!still)
				{
					turn += (double)num * 0.00022;
				}
				eye.Look(Here());
				if (eye.Take(picture))
				{
					if (++shots == 1)
					{
						since = tickCount;
					}
					else if (tickCount - since > 20000)
					{
						Log.Write($"bus view: {(double)(shots - 1) * 1000.0 / (double)(tickCount - since):0} pictures a second");
						shots = 0;
					}
					if (!live)
					{
						live = true;
						image.Source = picture;
					}
				}
			}
		}
	}

	private StackPanel BusWheel(Color start, bool own, Action<string> set)
	{
		(double, double, double) tuple = ToHsv(start);
		double hue = tuple.Item1;
		double strength = tuple.Item2;
		double bright = tuple.Item3;
		StackPanel stackPanel = new StackPanel();
		Grid wheel = new Grid
		{
			Width = 200.0,
			Height = 200.0,
			Cursor = Cursors.Hand,
			Background = Brushes.Transparent,
			Focusable = true,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		AutomationProperties.SetName(wheel, "Color wheel");
		wheel.ToolTip = "Drag to pick. The arrow keys work too";
		wheel.Children.Add(new Image
		{
			Source = WheelPicture(),
			Width = 200.0,
			Height = 200.0
		});
		Ellipse knob = new Ellipse
		{
			Width = 24.0,
			Height = 24.0,
			Stroke = Brushes.White,
			StrokeThickness = 3.0,
			IsHitTestVisible = false,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			Effect = new DropShadowEffect
			{
				BlurRadius = 6.0,
				ShadowDepth = 0.0,
				Opacity = 0.7
			}
		};
		wheel.Children.Add(knob);
		Border swatch = new Border
		{
			Width = 104.0,
			Height = 78.0,
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(1.0)
		};
		swatch.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		TextBox code = new TextBox
		{
			Width = 104.0,
			Height = 36.0,
			MinHeight = 0.0,
			MaxLength = 7,
			Padding = new Thickness(8.0, 0.0, 4.0, 0.0),
			VerticalContentAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		AutomationProperties.SetName(code, "Color code");
		Slider slider = new Slider
		{
			Minimum = 0.08,
			Maximum = 1.0,
			Value = bright,
			IsMoveToPointEnabled = true,
			Width = 200.0,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		AutomationProperties.SetName(slider, "Brightness");
		bool showing = false;
		wheel.MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			wheel.Focus();
			wheel.CaptureMouse();
			Pick(e.GetPosition(wheel));
			e.Handled = true;
		};
		wheel.MouseMove += (object _, MouseEventArgs e) =>
		{
			if (wheel.IsMouseCaptured)
			{
				Pick(e.GetPosition(wheel));
			}
		};
		wheel.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			if (wheel.IsMouseCaptured)
			{
				wheel.ReleaseMouseCapture();
			}
			SaveSettingsQuietly();
		};
		wheel.KeyDown += (object _, KeyEventArgs e) =>
		{
			Key key = e.Key;
			if ((uint)(key - 23) <= 3u)
			{
				hue = (hue + (double)((e.Key == Key.Right) ? 5 : ((e.Key == Key.Left) ? 355 : 0))) % 360.0;
				strength = Math.Clamp(strength + ((e.Key == Key.Up) ? 0.05 : ((e.Key == Key.Down) ? (-0.05) : 0.0)), 0.0, 1.0);
				Show();
				SaveSettingsQuietly();
				e.Handled = true;
			}
		};
		slider.ValueChanged += (object _, RoutedPropertyChangedEventArgs<double> _) =>
		{
			if (!showing)
			{
				bright = slider.Value;
				Show();
			}
		};
		slider.LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			SaveSettingsQuietly();
		};
		slider.KeyUp += (object _, KeyEventArgs _) =>
		{
			SaveSettingsQuietly();
		};
		code.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			if (!showing)
			{
				Color? color2 = ColorOf(code.Text);
				if (color2.HasValue)
				{
					Color valueOrDefault = color2.GetValueOrDefault();
					(hue, strength, bright) = ToHsv(valueOrDefault);
					Show();
				}
			}
		};
		code.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			Show(send: false);
			SaveSettingsQuietly();
		};
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel2.Children.Add(wheel);
		StackPanel stackPanel3 = new StackPanel
		{
			Margin = new Thickness(24.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel3.Children.Add(swatch);
		stackPanel3.Children.Add(code);
		stackPanel2.Children.Add(stackPanel3);
		stackPanel.Children.Add(stackPanel2);
		stackPanel.Children.Add(Muted("Brightness", new Thickness(0.0, 12.0, 0.0, 6.0)));
		stackPanel.Children.Add(slider);
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(-4.0, 10.0, 0.0, 0.0)
		};
		string[] busColors = BusColors;
		foreach (string text in busColors)
		{
			Color color = ColorOf(text).Value;
			Button button = new Button
			{
				Width = 30.0,
				Height = 30.0,
				Margin = new Thickness(4.0),
				Cursor = Cursors.Hand,
				ToolTip = "#" + text
			};
			FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Ellipse));
			frameworkElementFactory.SetValue(Shape.FillProperty, new SolidColorBrush(color));
			frameworkElementFactory.SetValue(Shape.StrokeProperty, new SolidColorBrush(Color.FromArgb(102, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
			frameworkElementFactory.SetValue(Shape.StrokeThicknessProperty, 1.0);
			button.Template = new ControlTemplate(typeof(Button))
			{
				VisualTree = frameworkElementFactory
			};
			AutomationProperties.SetName(button, "Color #" + text);
			button.Click += (object _, RoutedEventArgs _) =>
			{
				(double, double, double) tuple2 = ToHsv(color);
				hue = tuple2.Item1;
				strength = tuple2.Item2;
				bright = tuple2.Item3;
				Show();
				SaveSettingsQuietly();
			};
			wrapPanel.Children.Add(button);
		}
		stackPanel.Children.Add(wrapPanel);
		Show(send: false);
		return stackPanel;
		void Pick(Point at)
		{
			double num2 = at.X - 100.0;
			double num3 = at.Y - 100.0;
			hue = (Math.Atan2(num3, num2) * 180.0 / Math.PI + 450.0) % 360.0;
			strength = Math.Min(1.0, Math.Sqrt(num2 * num2 + num3 * num3) / 99.0);
			Show();
		}
		void Show(bool send = true)
		{
			showing = true;
			Color color2 = BusHsv(hue, strength, bright);
			double num2 = (hue - 90.0) * Math.PI / 180.0;
			double num3 = strength * 99.0;
			knob.Margin = new Thickness(100.0 + Math.Cos(num2) * num3 - 12.0, 100.0 + Math.Sin(num2) * num3 - 12.0, 0.0, 0.0);
			Ellipse ellipse = knob;
			Brush fill = (swatch.Background = new SolidColorBrush(color2));
			ellipse.Fill = fill;
			string text2 = $"{color2.R:X2}{color2.G:X2}{color2.B:X2}";
			if (send)
			{
				own = false;
			}
			knob.Visibility = (own ? Visibility.Collapsed : Visibility.Visible);
			swatch.Opacity = (own ? 0.35 : 1.0);
			if (!code.IsKeyboardFocused)
			{
				code.Text = (own ? "Game's" : ("#" + text2));
			}
			slider.Value = bright;
			showing = false;
			if (send)
			{
				set(text2);
			}
		}
	}

	private void StopCareer()
	{
		_boardRequest++;
		_playerRequest++;
	}

	private async Task OpenCareerAsync()
	{
		BuildCareerTabs();
		_careerOffset = 0;
		InlineArray2<Task> buffer = default;
		buffer[0] = DisplayPlayerAsync(null);
		buffer[1] = LoadBoardAsync();
		await Task.WhenAll(buffer);
	}

	private void BuildCareerTabs()
	{
		if (CareerTabs.Children.Count > 0)
		{
			return;
		}
		for (int i = 0; i < CareerTabNames.Length; i++)
		{
			int index = i;
			TextBlock content = new TextBlock
			{
				Text = CareerTabNames[i],
				FontSize = 13.0,
				FontWeight = FontWeights.SemiBold,
				HorizontalAlignment = HorizontalAlignment.Center
			};
			Button button = new Button
			{
				Style = (Style)FindResource("GhostButton"),
				Content = content,
				Padding = new Thickness(6.0, 8.0, 6.0, 8.0),
				Margin = new Thickness(3.0, 0.0, 3.0, 0.0)
			};
			AutomationPropertiesName(button, CareerTabNames[i] + " leaderboard");
			button.Click += (object _, RoutedEventArgs _) =>
			{
				if (_careerTab != index)
				{
					_careerTab = index;
					_careerOffset = 0;
					ShowCareerTab();
					LoadBoardAsync();
				}
			};
			CareerTabs.Children.Add(button);
		}
		ShowCareerTab();
	}

	private void ShowCareerTab()
	{
		for (int i = 0; i < CareerTabs.Children.Count; i++)
		{
			Button button = (Button)CareerTabs.Children[i];
			bool flag = i == _careerTab;
			button.SetResourceReference(Control.BackgroundProperty, flag ? "AccentBrush" : "RaisedBrush");
			((TextBlock)button.Content).SetResourceReference(TextBlock.ForegroundProperty, flag ? "AccentInkBrush" : "PaperBrush");
		}
	}

	private static string OddScoreText(RemoteAccounts.Friend player)
	{
		return "Their launcher sent a score that can't have been played " + ((player.OddScores == 1) ? "once" : $"{player.OddScores:N0} times") + ". None of it counted.";
	}

	private void BuildCareerResets()
	{
		if (CareerResets.Children.Count <= 0)
		{
			CareerResets.Children.Add(CareerCardTitle("RESET THEIR STATS"));
			UniformGrid uniformGrid = new UniformGrid
			{
				Columns = 2,
				Margin = new Thickness(-3.0, 0.0, -3.0, 0.0)
			};
			(string, string)[] array = new (string, string)[4]
			{
				("Wins", "wins"),
				("Eliminations", "kills"),
				("Matches", "matches"),
				("Time played", "time")
			};
			for (int i = 0; i < array.Length; i++)
			{
				var (text, text2) = array[i];
				uniformGrid.Children.Add(Reset(text, text.ToLowerInvariant(), new string[1] { text2 }));
			}
			CareerResets.Children.Add(uniformGrid);
			Button button = Reset("Reset everything", "wins, eliminations, matches and time played", null);
			button.SetResourceReference(Control.ForegroundProperty, "DangerBrush");
			button.Margin = new Thickness(0.0, 3.0, 0.0, 0.0);
			CareerResets.Children.Add(button);
		}
		Button Reset(string label, string what, string[]? only)
		{
			Button button2 = MakeButton(label, async (object _, RoutedEventArgs _) =>
			{
				await ResetPlayerAsync(what, only);
			});
			button2.HorizontalAlignment = HorizontalAlignment.Stretch;
			button2.Margin = new Thickness(3.0);
			AutomationPropertiesName(button2, (only == null) ? label : ("Reset their " + what));
			return button2;
		}
	}

	private async Task ResetPlayerAsync(string what, string[]? only)
	{
		RemoteAccounts.Friend player = _careerPlayer;
		if (player == null)
		{
			return;
		}
		string token = Token;
		if (token == null || !LauncherDialog.Ask(this, $"Reset {player.DisplayName}'s {((only == null) ? "stats" : what)}?", $"Their {what} go{((only != null && only.Length == 1 && only[0] == "time") ? "es" : "")} back to zero for everyone{((only == null) ? "" : ", and nothing else changes")}. What they play from now on counts. This can't be undone.", "Reset", "Cancel", LauncherDialog.Red))
		{
			return;
		}
		CareerResets.IsEnabled = false;
		var (flag, text) = await RemoteAccounts.Moderate(token, player.Id, "clearscore", null, 0, only);
		CareerResets.IsEnabled = true;
		ShowToast(flag ? (player.DisplayName + "'s " + ((only == null) ? "stats are" : (what + ((only != null && only.Length == 1 && only[0] == "time") ? " is" : " are"))) + " reset.") : (text ?? "That didn't work."));
		if (flag)
		{
			player.Stats = null;
			if (_careerPlayer == player)
			{
				DisplayPlayerAsync(player);
			}
			LoadBoardAsync();
		}
	}

	private void OnMyCareer(object sender, RoutedEventArgs e)
	{
		DisplayPlayerAsync(null);
	}

	private void OnCareerRefresh(object sender, RoutedEventArgs e)
	{
		DisplayPlayerAsync(_careerPlayer);
		LoadBoardAsync();
	}

	private void OnCareerSearch(object sender, TextChangedEventArgs e)
	{
		if (CareerRows != null && CareerSearch.Text.Trim().Length != 1)
		{
			_careerOffset = 0;
			LoadBoardAsync(600);
		}
	}

	private void OnCareerPage(object sender, RoutedEventArgs e)
	{
		_careerOffset = Math.Max(0, _careerOffset + ((sender == CareerNext) ? 25 : (-25)));
		LoadBoardAsync();
	}

	private async Task DisplayPlayerAsync(RemoteAccounts.Friend? friend)
	{
		_careerPlayer = friend;
		int request = ++_playerRequest;
		PageCareer.ScrollToTop();
		Account current = AccountService.Current;
		string text;
		if (current != null && current.IsDev)
		{
			text = "DEV";
		}
		else if (current != null && current.Access?.Admin == true)
		{
			text = "Admin";
		}
		else
		{
			text = (GameMods.VerifiedTester ? "Tester" : "Public Release");
		}
		CareerName.Text = friend?.DisplayName ?? (string.IsNullOrWhiteSpace(_settings.PlayerName) ? "My career" : _settings.PlayerName);
		ShowCareerRole((friend == null) ? text : friend.Role, friend?.Banned ?? false);
		CareerPicture.Content = ((friend == null) ? MakeAvatar(76.0) : Avatar(friend, 76.0));
		CareerBack.Visibility = ((friend == null) ? Visibility.Collapsed : Visibility.Visible);
		BuildCareerResets();
		CareerResetFrame.Visibility = ((friend == null || current == null || !current.IsOwner || !(friend.Id != _settings.ActiveUserId)) ? Visibility.Collapsed : Visibility.Visible);
		Button careerReset = CareerReset;
		Visibility visibility = (CareerRankCard.Visibility = ((friend != null) ? Visibility.Collapsed : Visibility.Visible));
		careerReset.Visibility = visibility;
		BuildCardEditor((friend == null) ? text : "");
		CareerMetrics.Children.Clear();
		ShowSocials((friend == null) ? MySocials() : friend.Socials);
		CareerDetail.Text = "Reading career...";
		if (friend == null)
		{
			if (CareerName.Text.Length == 0)
			{
				CareerName.Text = "My career";
			}
			Dictionary<string, int> dictionary = await ReadTrackerAsync();
			if (request != _playerRequest)
			{
				return;
			}
			_ownStats = dictionary;
			ShowMetrics(dictionary, _settings.PlaySeconds.GetValueOrDefault(_settings.ProfileKey), banned: false);
			ShowGoals(dictionary);
			bool flag = dictionary != null && Token != null && !AccountService.PlayingLocally && AccountService.ServerConfigured;
			if (flag)
			{
				flag = await SyncPlayerAsync(playCheck: false, saveStats: true);
			}
			if (flag)
			{
				RemoteAccounts.CheckedStats lastChecked = RemoteAccounts.LastChecked;
				if ((object)lastChecked != null && request == _playerRequest)
				{
					_ownStats = lastChecked.Stats;
					ShowMetrics(lastChecked.Stats, lastChecked.PlaySeconds, banned: false);
					ShowGoals(lastChecked.Stats);
				}
			}
			if (request == _playerRequest)
			{
				await ShowRanksAsync(request);
			}
			return;
		}
		string token = Token;
		if (token != null && (friend.Stats == null || friend.Socials == null))
		{
			try
			{
				RemoteAccounts.Friend friend2 = (await RemoteAccounts.GetCareer(token, "", 0, "wins", friend.Id)).Players.FirstOrDefault();
				if (request != _playerRequest)
				{
					return;
				}
				if (friend2 != null)
				{
					friend.Banned = friend2.Banned;
					friend.Role = friend2.Role;
					friend.OddScores = friend2.OddScores;
					friend.Socials = friend2.Socials;
					if (request == _playerRequest)
					{
						ShowSocials(friend.Socials);
					}
					if (friend2.Stats != null)
					{
						if (friend.Stats == null)
						{
							friend.Stats = new Dictionary<string, int>();
						}
						foreach (KeyValuePair<string, int> stat in friend2.Stats)
						{
							friend.Stats[stat.Key] = stat.Value;
						}
						friend.PlaySeconds = friend2.PlaySeconds;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Career lookup: " + ex.Message);
			}
		}
		if (request == _playerRequest)
		{
			ShowCareerRole(friend.Role, friend.Banned);
			ShowMetrics(friend.Stats, friend.PlaySeconds, friend.Banned);
			ShowVersus(friend);
			CareerOdd.Text = ((friend.OddScores > 0) ? OddScoreText(friend) : "");
			CareerOdd.Visibility = ((friend.OddScores <= 0) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private void ShowCareerRole(string? role, bool banned)
	{
		CareerRole.Content = ((banned || IsCardRole(role)) ? RolePill(role, banned) : null);
	}

	private void ShowMetrics(Dictionary<string, int>? data, long? seconds, bool banned)
	{
		CareerMetrics.Children.Clear();
		int num = Of("matches");
		Add("Wins", Count("wins"), strong: true);
		Add("Win rate", (num > 0 && Of("wins") <= num) ? $"{100.0 * (double)Of("wins") / (double)num:0.#}%" : "--");
		Add("Eliminations", Count("kills"));
		Add("Per match", (num > 0 && Of("kills") <= num * 100) ? $"{(double)Of("kills") / (double)num:0.0}" : "--");
		Add("Matches", Count("matches"));
		object value;
		if (seconds.HasValue)
		{
			long valueOrDefault = seconds.GetValueOrDefault();
			value = ((valueOrDefault >= 3600) ? $"{valueOrDefault / 3600:N0}h {valueOrDefault / 60 % 60}m" : $"{valueOrDefault / 60}m");
		}
		else
		{
			value = "--";
		}
		Add("Time played", (string)value);
		TextBlock careerDetail = CareerDetail;
		string text;
		if (banned)
		{
			text = "This account is banned.";
		}
		else if (data == null)
		{
			text = "No career has synced for this player yet.";
		}
		else
		{
			text = ((num == 0) ? "No Battle Royale matches yet. Play one and it shows here." : "Every season together");
		}
		careerDetail.Text = text;
		void Add(string title, string text2, bool strong = false)
		{
			StackPanel stackPanel = new StackPanel();
			TextBlock textBlock = new TextBlock
			{
				Text = title,
				FontSize = 12.0
			};
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
			TextBlock textBlock2 = Words(text2, 24.0, FontWeights.ExtraBold, strong ? "AccentBrush" : "PaperBrush", display: true);
			textBlock2.Margin = new Thickness(0.0, 1.0, 0.0, 0.0);
			stackPanel.Children.Add(textBlock);
			stackPanel.Children.Add(textBlock2);
			CareerMetrics.Children.Add(new Border
			{
				Style = (Style)FindResource("CareerCard"),
				Padding = new Thickness(16.0, 10.0, 12.0, 11.0),
				Margin = new Thickness(5.0, 0.0, 5.0, 0.0),
				Child = stackPanel
			});
		}
		string Count(string key)
		{
			Dictionary<string, int>? dictionary = data;
			if (dictionary == null || !dictionary.ContainsKey(key))
			{
				return "--";
			}
			return Of(key).ToString("N0");
		}
		int Of(string key)
		{
			return data?.GetValueOrDefault(key) ?? 0;
		}
	}

	private TextBlock CareerCardTitle(string text)
	{
		TextBlock textBlock = new TextBlock();
		textBlock.Text = text;
		textBlock.FontSize = 14.0;
		textBlock.FontWeight = FontWeights.ExtraBold;
		textBlock.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
		textBlock.SetResourceReference(TextBlock.FontFamilyProperty, "HeaderFont");
		textBlock.SetResourceReference(TextBlock.FontStyleProperty, "TitleSlant");
		return textBlock;
	}

	private static DockPanel CareerLine(string left, string right, double size = 12.5, string rightBrush = "MutedBrush")
	{
		DockPanel dockPanel = new DockPanel();
		TextBlock element = Words(right, size, FontWeights.SemiBold, rightBrush);
		DockPanel.SetDock(element, Dock.Right);
		dockPanel.Children.Add(element);
		dockPanel.Children.Add(Words(left, size, FontWeights.SemiBold));
		return dockPanel;
	}

	private void ShowGoals(Dictionary<string, int>? data)
	{
		CareerGoals.Children.Clear();
		CareerGoals.Children.Add(CareerCardTitle("NEXT GOALS"));
		(string, string)[] array = new (string, string)[3]
		{
			("wins", "wins"),
			("kills", "eliminations"),
			("matches", "matches")
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, string) tuple = array[i];
			string item = tuple.Item1;
			string item2 = tuple.Item2;
			int have = data?.GetValueOrDefault(item) ?? 0;
			int num = CareerSteps.FirstOrDefault((int step) => step > have);
			if (num == 0)
			{
				num = (have / 100000 + 1) * 100000;
			}
			int num2 = CareerSteps.LastOrDefault((int step) => step <= have);
			CareerGoals.Children.Add(CareerLine($"{num:N0} {item2}", $"{num - have:N0} to go"));
			Grid grid = new Grid();
			double num3 = Math.Clamp((double)(have - num2) / (double)Math.Max(1, num - num2), 0.015, 1.0);
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(num3, GridUnitType.Star)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(1.0 - num3, GridUnitType.Star)
			});
			Border border = new Border
			{
				CornerRadius = new CornerRadius(3.0)
			};
			border.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
			grid.Children.Add(border);
			Border border2 = new Border
			{
				Height = 6.0,
				CornerRadius = new CornerRadius(3.0),
				Margin = new Thickness(0.0, 6.0, 0.0, 12.0),
				Child = grid
			};
			border2.SetResourceReference(Border.BackgroundProperty, "LineBrush");
			CareerGoals.Children.Add(border2);
		}
		UIElementCollection children = CareerGoals.Children;
		((Border)children[children.Count - 1]).Margin = new Thickness(0.0, 6.0, 0.0, 2.0);
	}

	private void ShowVersus(RemoteAccounts.Friend friend)
	{
		CareerGoals.Children.Clear();
		CareerGoals.Children.Add(CareerCardTitle("YOU AND THEM"));
		if (friend.Stats == null || _ownStats == null)
		{
			CareerGoals.Children.Add(new TextBlock
			{
				Text = ((friend.Stats == null) ? "They have no synced matches to compare yet." : "Your own numbers are at home while you play on a friend's RewyndFN."),
				Style = (Style)FindResource("Muted")
			});
			return;
		}
		CareerGoals.Children.Add(Row("", "You", "Them", 0));
		Compare("Wins", _ownStats.GetValueOrDefault("wins"), friend.Stats.GetValueOrDefault("wins"), "N0");
		Compare("Win rate", 100.0 * Per(_ownStats, "wins"), 100.0 * Per(friend.Stats, "wins"), "0.#", "%");
		Compare("Eliminations", _ownStats.GetValueOrDefault("kills"), friend.Stats.GetValueOrDefault("kills"), "N0");
		Compare("Per match", Per(_ownStats, "kills"), Per(friend.Stats, "kills"), "0.0");
		Compare("Matches", _ownStats.GetValueOrDefault("matches"), friend.Stats.GetValueOrDefault("matches"), "N0");
		void Compare(string name, double you, double them, string format, string unit = "")
		{
			CareerGoals.Children.Add(Row(name, you.ToString(format) + unit, them.ToString(format) + unit, them.CompareTo(you)));
		}
		static double Per(Dictionary<string, int> d, string key)
		{
			if (d.GetValueOrDefault("matches") <= 0 || d.GetValueOrDefault(key) > d["matches"] * ((key == "wins") ? 1 : 100))
			{
				return 0.0;
			}
			return (double)d.GetValueOrDefault(key) / (double)d["matches"];
		}
		static Grid Row(string name, string you, string them, int better)
		{
			Grid row = new Grid
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
			};
			row.ColumnDefinitions.Add(new ColumnDefinition());
			row.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(74.0)
			});
			row.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(74.0)
			});
			Put(0, name, "MutedBrush");
			Put(1, you, (better < 0) ? "AccentBrush" : "PaperBrush");
			Put(2, them, (better > 0) ? "AccentBrush" : "PaperBrush");
			return row;
			void Put(int column, string text, string brush)
			{
				TextBlock textBlock = Words(text, (column == 0) ? 12.5 : 14.0, (column == 0) ? FontWeights.Normal : FontWeights.Bold, brush);
				if (column > 0)
				{
					textBlock.HorizontalAlignment = HorizontalAlignment.Right;
				}
				Grid.SetColumn(textBlock, column);
				row.Children.Add(textBlock);
			}
		}
	}

	private async Task ShowRanksAsync(int request)
	{
		CareerRanks.Children.Clear();
		CareerRanks.Children.Add(CareerCardTitle("RANKED"));
		(string, string, string, string)[] array = new (string, string, string, string)[2]
		{
			("arena", "Arena", "Hype", "Play an Arena match to get a rank."),
			("cup", "Tournament", "points", "Join one from the game's Compete tab.")
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, string, string, string) tuple = array[i];
			string kind = tuple.Item1;
			string name = tuple.Item2;
			string unit = tuple.Item3;
			string none = tuple.Item4;
			PlayerApi.BoardRow you = null;
			int of = 0;
			bool reached = true;
			try
			{
				(string, List<PlayerApi.BoardRow>, PlayerApi.BoardRow) tuple2 = await PlayerApi.BoardAsync(kind, _settings.PlayerName);
				you = tuple2.Item3;
				of = tuple2.Item2.Count;
			}
			catch (Exception ex)
			{
				reached = false;
				Log.Write("Career rank: " + ex.Message);
			}
			if (request != _playerRequest)
			{
				break;
			}
			string right;
			if (you == null)
			{
				right = (reached ? "Not ranked" : "--");
			}
			else
			{
				right = $"#{you.Rank:N0} of {of:N0}";
			}
			DockPanel element = CareerLine(name, right, 13.5, (you == null) ? "MutedBrush" : "AccentBrush");
			CareerRanks.Children.Add(element);
			CareerRanks.Children.Add(new TextBlock
			{
				Text = ((you == null) ? (reached ? none : "The backend is still starting.") : $"{you.Points:N0} {unit}"),
				Style = (Style)FindResource("Muted"),
				FontSize = 12.0,
				Margin = new Thickness(0.0, 1.0, 0.0, (kind == "arena") ? 10 : 0)
			});
		}
	}

	private DockPanel BoardHeads()
	{
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(13.0, 0.0, 15.0, 0.0)
		};
		(string, string)[] boardColumns = BoardColumns;
		for (int i = 0; i < boardColumns.Length; i++)
		{
			TextBlock textBlock = Words(boardColumns[i].Item2, 11.5, FontWeights.SemiBold, "MutedBrush");
			textBlock.Width = 72.0;
			textBlock.TextAlignment = TextAlignment.Right;
			DockPanel.SetDock(textBlock, Dock.Right);
			dockPanel.Children.Add(textBlock);
		}
		TextBlock textBlock2 = Words("Player", 11.5, FontWeights.SemiBold, "MutedBrush");
		textBlock2.Margin = new Thickness(49.0, 0.0, 0.0, 0.0);
		dockPanel.Children.Add(textBlock2);
		return dockPanel;
	}

	private async Task LoadBoardAsync(int delay = 0)
	{
		int request = ++_boardRequest;
		CareerNext.IsEnabled = false;
		CareerPrev.IsEnabled = _careerOffset > 0;
		CareerStatus.Text = "Loading player standings...";
		CareerRows.Children.Clear();
		CareerHeads.Children.Clear();
		CareerPager.Visibility = Visibility.Collapsed;
		if (delay > 0)
		{
			await Task.Delay(delay);
		}
		if (request != _boardRequest)
		{
			return;
		}
		if (_careerTab >= 2)
		{
			await LoadRivalBoardAsync(request, (_careerTab == 3) ? "cup" : "arena");
			return;
		}
		string token = Token;
		if (token == null)
		{
			CareerStatus.Text = "Sign in to see community standings.";
			return;
		}
		try
		{
			string query = CareerSearch.Text.Trim();
			RemoteAccounts.CareerPage careerPage = await RemoteAccounts.GetCareer(token, query, _careerOffset, (_careerTab == 1) ? "kills" : "wins");
			if (request != _boardRequest)
			{
				return;
			}
			CareerNext.IsEnabled = careerPage.More;
			CareerStatus.Text = ((careerPage.Players.Count == 0) ? "No matching players." : "Every season together. Click a player to see their career next to yours.");
			CareerPager.Visibility = ((!careerPage.More && _careerOffset <= 0) ? Visibility.Collapsed : Visibility.Visible);
			if (careerPage.Players.Count > 0)
			{
				CareerHeads.Children.Add(BoardHeads());
			}
			int num = _careerOffset;
			int num2 = 0;
			int value = default;
			foreach (RemoteAccounts.Friend f in careerPage.Players)
			{
				num++;
				num2++;
				DockPanel dockPanel = new DockPanel
				{
					LastChildFill = true
				};
				Brush brush = (Brush)FindResource("MutedBrush");
				Brush brush2 = (Brush)FindResource("PaperBrush");
				(string, string)[] boardColumns = BoardColumns;
				for (int i = 0; i < boardColumns.Length; i++)
				{
					string item = boardColumns[i].Item1;
					bool flag = item == ((_careerTab == 1) ? "kills" : "wins");
					TextBlock textBlock = Label((f.Stats?.TryGetValue(item, out value) ?? false) ? value.ToString("N0") : "--", 72, flag ? brush2 : brush);
					textBlock.TextAlignment = TextAlignment.Right;
					textBlock.FontSize = 13.5;
					if (flag)
					{
						textBlock.FontWeight = FontWeights.Bold;
					}
					DockPanel.SetDock(textBlock, Dock.Right);
					dockPanel.Children.Add(textBlock);
				}
				if (f.Banned || IsCardRole(f.Role))
				{
					FrameworkElement element = RolePill(f.Role, f.Banned);
					DockPanel.SetDock(element, Dock.Right);
					dockPanel.Children.Add(element);
				}
				if (f.OddScores > 0)
				{
					TextBlock textBlock2 = Label("CHECK", 52, (Brush)FindResource("DangerBrush"));
					textBlock2.FontWeight = FontWeights.Bold;
					textBlock2.FontSize = 11.0;
					textBlock2.ToolTip = OddScoreText(f);
					DockPanel.SetDock(textBlock2, Dock.Right);
					dockPanel.Children.Add(textBlock2);
				}
				bool flag2 = query.Length == 0 && !f.Banned && f.Stats != null;
				dockPanel.Children.Add(RankBadge(num, flag2, num2));
				dockPanel.Children.Add(Avatar(f, 32.0));
				Grid grid = new Grid
				{
					Margin = new Thickness(10.0, 0.0, 8.0, 0.0),
					VerticalAlignment = VerticalAlignment.Center
				};
				string text = ((f.Id == _settings.ActiveUserId && IsCardRole(f.Role)) ? _settings.CardColor : f.Card?.Color);
				Color? color;
				if (text != null)
				{
					string text2 = text;
					if (Regex.IsMatch(text2, "^#[0-9A-Fa-f]{6}$"))
					{
						color = CardHex(text2);
						goto IL_0627;
					}
				}
				color = null;
				goto IL_0627;
				IL_0627:
				Color? card = color;
				UIElementCollection children = grid.Children;
				TextBlock textBlock3 = new TextBlock
				{
					Text = f.DisplayName,
					FontWeight = ((flag2 && num <= 5) ? FontWeights.Bold : FontWeights.SemiBold),
					FontSize = ((flag2 && num <= 3) ? 14.5 : 13.0)
				};
				object foreground;
				if (card.HasValue)
				{
					Color valueOrDefault = card.GetValueOrDefault();
					foreground = new SolidColorBrush(Lighter(valueOrDefault, 70));
				}
				else
				{
					foreground = brush2;
				}
				textBlock3.Foreground = (Brush)foreground;
				textBlock3.VerticalAlignment = VerticalAlignment.Center;
				textBlock3.TextTrimming = TextTrimming.CharacterEllipsis;
				children.Add(textBlock3);
				dockPanel.Children.Add(grid);
				Grid grid2 = new Grid();
				grid2.Children.Add(RowBackdrop(num, flag2, card));
				dockPanel.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
				grid2.Children.Add(dockPanel);
				Button button = new Button
				{
					Style = (Style)FindResource("GhostButton"),
					Content = grid2,
					Padding = new Thickness(4.0, (flag2 && num <= 3) ? 5 : 4, 14.0, (flag2 && num <= 3) ? 5 : 4),
					Margin = new Thickness(0.0, 0.0, 0.0, 4.0),
					HorizontalContentAlignment = HorizontalAlignment.Stretch
				};
				button.Click += (object _, RoutedEventArgs _) =>
				{
					DisplayPlayerAsync((f.Id == _settings.ActiveUserId) ? null : f);
				};
				CareerRows.Children.Add(button);
			}
		}
		catch (Exception ex)
		{
			if (request == _boardRequest)
			{
				Log.Write("Leaderboard: " + ex.Message);
				CareerStatus.Text = "Leaderboard unavailable. Check the account service and refresh.";
			}
		}
		static TextBlock Label(string text3, int width, Brush foreground2)
		{
			return new TextBlock
			{
				Text = text3,
				Width = width,
				VerticalAlignment = VerticalAlignment.Center,
				Foreground = foreground2,
				TextTrimming = TextTrimming.CharacterEllipsis,
				FontSize = 12.0
			};
		}
	}

	private async Task LoadRivalBoardAsync(int request, string kind)
	{
		try
		{
			(string, List<PlayerApi.BoardRow>, PlayerApi.BoardRow) tuple = await PlayerApi.BoardAsync(kind, _settings.PlayerName);
			if (request != _boardRequest)
			{
				return;
			}
			string search = CareerSearch.Text.Trim();
			List<PlayerApi.BoardRow> list = tuple.Item2.Where((PlayerApi.BoardRow r) => search.Length == 0 || r.Name.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
			CareerNext.IsEnabled = _careerOffset + 25 < list.Count;
			CareerPager.Visibility = ((list.Count <= 25) ? Visibility.Collapsed : Visibility.Visible);
			TextBlock careerStatus = CareerStatus;
			object text;
			if (tuple.Item2.Count == 0)
			{
				text = ((kind == "cup") ? "Nobody has played a tournament here yet. Join one from the game's Compete tab." : "Nobody has Arena Hype here yet. Play an Arena match to be first.");
			}
			else
			{
				PlayerApi.BoardRow item = tuple.Item3;
				text = (((object)item != null) ? $"{tuple.Item1}: you are #{item.Rank:N0} of {tuple.Item2.Count:N0}. Real players only." : (tuple.Item1 + ". Real players only."));
			}
			careerStatus.Text = (string)text;
			Brush muted = (Brush)FindResource("MutedBrush");
			Brush paper = (Brush)FindResource("PaperBrush");
			Brush accent = (Brush)FindResource("AccentBrush");
			int num = 0;
			List<PlayerApi.BoardRow> list2 = list.Skip(_careerOffset).Take(25).ToList();
			if (search.Length == 0)
			{
				PlayerApi.BoardRow item2 = tuple.Item3;
				if ((object)item2 != null && !list2.Any((PlayerApi.BoardRow r) => r.You))
				{
					AddRow(item2, ++num);
				}
			}
			foreach (PlayerApi.BoardRow item3 in list2)
			{
				AddRow(item3, ++num);
			}
			void AddRow(PlayerApi.BoardRow row, int order)
			{
				bool ranked = search.Length == 0;
				DockPanel dockPanel = new DockPanel
				{
					LastChildFill = true,
					Margin = new Thickness(8.0, 0.0, 0.0, 0.0)
				};
				TextBlock element = new TextBlock
				{
					Text = $"{row.Points:N0} {((kind == "cup") ? "points" : "Hype")}",
					Width = 120.0,
					TextAlignment = TextAlignment.Right,
					VerticalAlignment = VerticalAlignment.Center,
					Foreground = paper,
					FontSize = 12.5,
					FontWeight = FontWeights.SemiBold
				};
				DockPanel.SetDock(element, Dock.Right);
				dockPanel.Children.Add(element);
				TextBlock element2 = new TextBlock
				{
					Text = (row.You ? "YOU" : ""),
					Width = 50.0,
					TextAlignment = TextAlignment.Right,
					VerticalAlignment = VerticalAlignment.Center,
					Foreground = (row.You ? accent : muted),
					FontSize = 10.5,
					FontWeight = FontWeights.Bold
				};
				DockPanel.SetDock(element2, Dock.Right);
				dockPanel.Children.Add(element2);
				dockPanel.Children.Add(RankBadge(row.Rank, ranked, order));
				dockPanel.Children.Add(new TextBlock
				{
					Text = row.Name,
					Margin = new Thickness(10.0, 0.0, 8.0, 0.0),
					VerticalAlignment = VerticalAlignment.Center,
					Foreground = (row.You ? accent : paper),
					FontWeight = ((row.You || row.Rank <= 3) ? FontWeights.Bold : FontWeights.SemiBold),
					FontSize = 13.0,
					TextTrimming = TextTrimming.CharacterEllipsis
				});
				Grid child = new Grid
				{
					Children = 
					{
						(UIElement)RowBackdrop(row.Rank, ranked, null),
						(UIElement)dockPanel
					}
				};
				CareerRows.Children.Add(new Border
				{
					Child = child,
					Padding = new Thickness(4.0, 6.0, 8.0, 6.0),
					Margin = new Thickness(0.0, 0.0, 0.0, 5.0)
				});
			}
		}
		catch (Exception ex)
		{
			if (request == _boardRequest)
			{
				Log.Write("Rival board: " + ex.Message);
				CareerStatus.Text = "The leaderboard needs the backend, which is still starting. Press Refresh in a moment.";
			}
		}
	}

	private static Color CardHex(string hex)
	{
		return (Color)ColorConverter.ConvertFromString(hex);
	}

	private static Color Lighter(Color c, int by)
	{
		return Color.FromRgb((byte)Math.Min(255, c.R + by), (byte)Math.Min(255, c.G + by), (byte)Math.Min(255, c.B + by));
	}

	private static Color Darker(Color c, double by)
	{
		return Color.FromRgb((byte)((double)(int)c.R * by), (byte)((double)(int)c.G * by), (byte)((double)(int)c.B * by));
	}

	private static Color RoleColor(string? role)
	{
		return (role ?? "").ToUpperInvariant() switch
		{
			"DEV" => CardHex("#FF3B5C"), 
			"ADMIN" => CardHex("#FF9F1C"), 
			"STAFF" => CardHex("#9B6BFF"), 
			"TESTER" => CardHex("#22C7E8"), 
			_ => CardHex("#6B7487"), 
		};
	}

	private static bool IsCardRole(string? role)
	{
		switch ((role ?? "").ToUpperInvariant())
		{
		case "DEV":
		case "ADMIN":
		case "STAFF":
		case "TESTER":
			return true;
		default:
			return false;
		}
	}

	private static Border Shine(double radius, double period, double delay)
	{
		TranslateTransform translateTransform = new TranslateTransform(-60.0, 0.0);
		Rectangle child = new Rectangle
		{
			Width = 22.0,
			HorizontalAlignment = HorizontalAlignment.Left,
			Opacity = 0.4,
			Fill = new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0),
				new GradientStop(Colors.White, 0.5),
				new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0)
			}, 0.0),
			RenderTransform = new TransformGroup
			{
				Children = 
				{
					(Transform)new SkewTransform(-20.0, 0.0),
					(Transform)translateTransform
				}
			}
		};
		DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
		{
			RepeatBehavior = RepeatBehavior.Forever,
			BeginTime = TimeSpan.FromSeconds(delay)
		};
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(-60.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(260.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.2)), new SineEase()));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(260.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(period))));
		translateTransform.BeginAnimation(TranslateTransform.XProperty, doubleAnimationUsingKeyFrames);
		return new Border
		{
			CornerRadius = new CornerRadius(radius),
			ClipToBounds = true,
			Child = child,
			IsHitTestVisible = false
		};
	}

	private static void Breathe(UIElement target, Color color, double from, double to, double seconds)
	{
		DropShadowEffect dropShadowEffect = (DropShadowEffect)(target.Effect = new DropShadowEffect
		{
			Color = color,
			BlurRadius = 14.0,
			ShadowDepth = 0.0,
			Opacity = from
		});
		dropShadowEffect.BeginAnimation(DropShadowEffect.OpacityProperty, new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds))
		{
			AutoReverse = true,
			RepeatBehavior = RepeatBehavior.Forever,
			EasingFunction = new SineEase
			{
				EasingMode = EasingMode.EaseInOut
			}
		});
	}

	private FrameworkElement RolePill(string? role, bool banned)
	{
		string text = (banned ? "BANNED" : (role ?? "Player").ToUpperInvariant());
		Color color = (banned ? CardHex("#E5484D") : RoleColor(role));
		bool flag = banned || IsCardRole(role);
		TextBlock element = new TextBlock
		{
			Text = text,
			FontSize = 10.5,
			FontWeight = FontWeights.Bold,
			Foreground = (flag ? Brushes.White : new SolidColorBrush(Lighter(color, 60))),
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(11.0, 0.0, 11.0, 0.0)
		};
		Border border = new Border
		{
			CornerRadius = new CornerRadius(11.0),
			Height = 22.0,
			Background = (flag ? ((Brush)new LinearGradientBrush(Lighter(color, 25), Darker(color, 0.78), 90.0)) : ((Brush)new SolidColorBrush(Color.FromArgb(40, color.R, color.G, color.B)))),
			BorderBrush = new SolidColorBrush(flag ? Lighter(color, 70) : Color.FromArgb(90, color.R, color.G, color.B)),
			BorderThickness = new Thickness(1.0)
		};
		Grid grid = new Grid
		{
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Center
		};
		grid.Children.Add(border);
		if (flag)
		{
			if (!banned)
			{
				grid.Children.Add(Shine(11.0, 3.5, new Random(text.GetHashCode()).NextDouble() * 2.0));
			}
			Breathe(border, color, 0.25, 0.8, 1.3);
		}
		grid.Children.Add(element);
		return new Border
		{
			Child = grid,
			VerticalAlignment = VerticalAlignment.Center
		};
	}

	private FrameworkElement RankBadge(int rank, bool ranked, int order)
	{
		Grid grid = new Grid
		{
			Width = 49.0,
			VerticalAlignment = VerticalAlignment.Center
		};
		if (!ranked)
		{
			grid.Children.Add(new TextBlock
			{
				Text = "--",
				FontSize = 12.0,
				Foreground = (Brush)FindResource("MutedBrush"),
				VerticalAlignment = VerticalAlignment.Center
			});
			return grid;
		}
		if (rank > 5)
		{
			grid.Children.Add(new TextBlock
			{
				Text = "#" + rank,
				FontSize = 13.0,
				FontWeight = FontWeights.SemiBold,
				Foreground = (Brush)FindResource("MutedBrush"),
				VerticalAlignment = VerticalAlignment.Center
			});
			return grid;
		}
		FontFamily fontFamily = (FontFamily)PageShop.Resources["ShopBurbank"];
		(Color, Color, Color, Color) tuple = rank switch
		{
			1 => (CardHex("#FFE98A"), CardHex("#E0A100"), CardHex("#FFF4C2"), CardHex("#5A3A00")), 
			2 => (CardHex("#F4F8FC"), CardHex("#93A3B5"), CardHex("#FFFFFF"), CardHex("#2E3946")), 
			3 => (CardHex("#F7B47E"), CardHex("#A8582A"), CardHex("#FFD2AE"), CardHex("#3E1E08")), 
			4 => (CardHex("#9B8CFF"), CardHex("#5A3FD6"), CardHex("#C9C0FF"), Colors.White), 
			_ => (CardHex("#6FD3FF"), CardHex("#2A7FD1"), CardHex("#BFEAFF"), Colors.White), 
		};
		Color item = tuple.Item1;
		Color item2 = tuple.Item2;
		Color item3 = tuple.Item3;
		Color item4 = tuple.Item4;
		double num = ((rank <= 3) ? 38.0 : 32.0);
		Grid grid2 = new Grid
		{
			Width = num,
			Height = num,
			HorizontalAlignment = HorizontalAlignment.Left,
			RenderTransformOrigin = new Point(0.5, 0.5)
		};
		Border border = new Border
		{
			CornerRadius = new CornerRadius((rank <= 3) ? (num / 2.0) : 9.0),
			Background = new LinearGradientBrush(item, item2, 90.0),
			BorderBrush = new SolidColorBrush(item3),
			BorderThickness = new Thickness((rank <= 3) ? 2.0 : 1.5)
		};
		grid2.Children.Add(border);
		if (rank <= 3)
		{
			grid2.Children.Add(new Border
			{
				CornerRadius = new CornerRadius(num / 2.0),
				Margin = new Thickness(4.0),
				BorderBrush = new SolidColorBrush(Color.FromArgb(110, item4.R, item4.G, item4.B)),
				BorderThickness = new Thickness(1.0)
			});
			grid2.Children.Add(Shine(num / 2.0, 2.6 + (double)rank * 0.4, (double)rank * 0.35));
		}
		grid2.Children.Add(new TextBlock
		{
			Text = rank.ToString(),
			FontFamily = fontFamily,
			FontSize = ((rank <= 3) ? 22 : 18),
			Foreground = new SolidColorBrush(item4),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		});
		if (rank == 1)
		{
			grid2.Children.Add(new System.Windows.Shapes.Path
			{
				Data = Geometry.Parse(CardBanners["crown"]),
				Fill = new SolidColorBrush(CardHex("#FFD23F")),
				Width = 14.0,
				Height = 10.0,
				Stretch = Stretch.Fill,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(0.0, -9.0, 0.0, 0.0)
			});
			grid2.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		}
		Breathe(border, item2, (rank <= 3) ? 0.35 : 0.2, (rank <= 3) ? 0.95 : 0.6, (rank == 1) ? 0.9 : 1.3);
		ScaleTransform scaleTransform = (ScaleTransform)(grid2.RenderTransform = new ScaleTransform(0.0, 0.0));
		DoubleAnimation animation = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(520L))
		{
			BeginTime = TimeSpan.FromMilliseconds(90 * order),
			EasingFunction = new BackEase
			{
				Amplitude = 0.55,
				EasingMode = EasingMode.EaseOut
			}
		};
		scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
		scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
		grid.Children.Add(grid2);
		return grid;
	}

	private FrameworkElement RowBackdrop(int rank, bool ranked, Color? card)
	{
		Color? color = ((!ranked || rank > 5) ? ((Color?)null) : new Color?(rank switch
		{
			1 => CardHex("#E0A100"), 
			2 => CardHex("#93A3B5"), 
			3 => CardHex("#C0703A"), 
			4 => CardHex("#6F55F0"), 
			_ => CardHex("#2A9BE8"), 
		}));
		Color? color2 = color;
		Color? color3 = card ?? color2;
		if (color3.HasValue)
		{
			Color valueOrDefault = color3.GetValueOrDefault();
			Grid grid = new Grid
			{
				IsHitTestVisible = false,
				Children = { (UIElement)new Border
				{
					CornerRadius = new CornerRadius(8.0),
					Background = new LinearGradientBrush(new GradientStopCollection
					{
						new GradientStop(Color.FromArgb(70, valueOrDefault.R, valueOrDefault.G, valueOrDefault.B), 0.0),
						new GradientStop(Color.FromArgb(0, valueOrDefault.R, valueOrDefault.G, valueOrDefault.B), 0.6)
					}, 0.0)
				} }
			};
			Border border = new Border
			{
				Width = 3.0,
				CornerRadius = new CornerRadius(2.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				Margin = new Thickness(0.0, 6.0, 0.0, 6.0),
				Background = new SolidColorBrush(valueOrDefault)
			};
			Breathe(border, valueOrDefault, 0.3, 0.9, 1.6);
			grid.Children.Add(border);
			return grid;
		}
		return new Border();
	}

	private void BuildCardEditor(string role)
	{
		CareerCardEditor.Children.Clear();
		CareerCardFrame.Visibility = ((!IsCardRole(role)) ? Visibility.Collapsed : Visibility.Visible);
		if (!IsCardRole(role))
		{
			return;
		}
		Brush brush = (Brush)FindResource("PaperBrush");
		CareerCardEditor.Children.Add(CareerCardTitle("YOUR CARD COLOR"));
		CareerCardEditor.Children.Add(new TextBlock
		{
			Text = "A " + role + " perk: your row's color on the leaderboard. Click it again to clear it.",
			TextWrapping = TextWrapping.Wrap,
			FontSize = 12.0,
			Foreground = (Brush)FindResource("MutedBrush"),
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		});
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		};
		string[] cardColors = CardColors;
		foreach (string hex in cardColors)
		{
			Color color = CardHex(hex);
			bool picked = string.Equals(_settings.CardColor, hex, StringComparison.OrdinalIgnoreCase);
			Border border = new Border
			{
				Width = 26.0,
				Height = 26.0,
				CornerRadius = new CornerRadius(13.0),
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
				Cursor = Cursors.Hand,
				Background = new LinearGradientBrush(Lighter(color, 30), color, 90.0),
				BorderBrush = (picked ? brush : Brushes.Transparent),
				BorderThickness = new Thickness(2.5),
				ToolTip = hex
			};
			if (picked)
			{
				Breathe(border, color, 0.5, 1.0, 0.9);
			}
			border.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
			{
				SetCard(picked ? null : hex, role);
			};
			wrapPanel.Children.Add(border);
		}
		CareerCardEditor.Children.Add(wrapPanel);
	}

	private void SetCard(string? color, string role)
	{
		_settings.CardColor = color;
		_settings.CardBanner = null;
		try
		{
			_settings.Save();
		}
		catch (Exception ex)
		{
			Log.Write("settings: " + ex.Message);
		}
		BuildCardEditor(role);
		SyncAndRefreshCardAsync();
	}

	private async Task SyncAndRefreshCardAsync()
	{
		try
		{
			await SyncPlayerAsync();
		}
		catch (Exception ex)
		{
			Log.Write("card sync: " + ex.Message);
		}
		LoadBoardAsync(200);
	}

	private async Task PushTesterBotNamesAsync()
	{
		_ = 2;
		try
		{
			await Task.Delay(TimeSpan.FromSeconds(8L));
			string token = Token;
			if (token == null || DateTime.UtcNow - _settings.TesterNamesAt < TimeSpan.FromDays(1))
			{
				return;
			}
			List<string> names = await RemoteAccounts.TesterNames(token);
			JsonObject jsonObject = new JsonObject { ["testerBotNames"] = new JsonArray(names.Distinct().Select((Func<string, JsonNode>)((string n) => n)).ToArray()) };
			using HttpClient http = BackendHost.LocalClient(10);
			using HttpResponseMessage httpResponseMessage = await http.PostAsync(BackendService.BaseUrl + "/admin/api/settings", new StringContent(jsonObject.ToJsonString(), Encoding.UTF8, "application/json"));
			if (httpResponseMessage.IsSuccessStatusCode)
			{
				_settings.TesterNamesAt = DateTime.UtcNow;
				_settings.Save();
			}
			Log.Write($"testers as bots: {names.Count} names sent to the backend ({(int)httpResponseMessage.StatusCode})");
		}
		catch (Exception ex)
		{
			Log.Write("testers as bots: " + ex.Message);
		}
	}

	private static async Task<LocalTrustStatus?> CheckoutTrustAsync(BuildInfo? build)
	{
		if (!(build == null))
		{
			BackendEndpoint localEndpoint = HostRuntime.Host.Backend.LocalEndpoint;
			if ((object)localEndpoint != null && !(PurchaseFlowConfig.SignInScheme(localEndpoint, build.Changelist) != "https"))
			{
				try
				{
					(LocalTrustStatus, X509Certificate2) tuple = await HostRuntime.Host.CertificateTrust.CheckAsync(localEndpoint);
					var (result, _) = tuple;
					tuple.Item2?.Dispose();
					return result;
				}
				catch (Exception ex)
				{
					Log.Write("checkout: " + ex.Message);
					return null;
				}
			}
		}
		return null;
	}

	private async Task OfferCheckoutAsync()
	{
		if (!_settings.CheckoutAsked && VbucksAllowed && _settings.FriendAddress.Length <= 0)
		{
			LocalTrustStatus localTrustStatus = await CheckoutTrustAsync(_build);
			if ((object)localTrustStatus != null && localTrustStatus.CanTrust)
			{
				_settings.CheckoutAsked = true;
				_settings.Save();
				await TurnCheckoutOnAsync();
			}
		}
	}

	private async Task TurnCheckoutOnAsync()
	{
		if (_settingCheckout)
		{
			return;
		}
		_settingCheckout = true;
		try
		{
			if (!LauncherDialog.Ask(this, "Turn on the Store's checkout?", "RewyndFN only opens the free V-Bucks checkout if Windows trusts RewyndFN's certificate. It's made on this PC and only works for this PC's own address (127.0.0.1), so it can't be used for any website.\n\nWindows will show its own security warning next. Check that it names \"RewyndFN local backend (127.0.0.1 only)\", then press Yes. You can turn this off again in Shop, Free V-Bucks.", "Continue", "Not now"))
			{
				return;
			}
			bool flag = await HostRuntime.Host.TrustLocalHttpsAsync();
			Log.Write("checkout: " + (flag ? "on" : "not turned on"));
			ShowToast(flag ? "The Store's checkout is on." : "The Store's checkout wasn't turned on. You can still get V-Bucks in the launcher.");
			if (flag)
			{
				OpenFreeStoreAsync();
			}
		}
		catch (Exception ex)
		{
			Log.Write("checkout: " + ex.Message);
			ShowToast("The Store's checkout couldn't be turned on. Try again.");
		}
		finally
		{
			_settingCheckout = false;
		}
		await ShowCheckoutAsync();
	}

	private async Task TurnCheckoutOffAsync()
	{
		if (_settingCheckout)
		{
			return;
		}
		_settingCheckout = true;
		try
		{
			int num = HostRuntime.Host.CertificateTrust.RemoveAll();
			Log.Write($"checkout: off, {num} certificate(s) taken out of Windows");
			if (num > 0)
			{
				ShowToast("The Store's checkout is off, and its certificate is gone from Windows.");
			}
		}
		catch (Exception ex)
		{
			Log.Write("checkout: " + ex.Message);
			ShowToast("The certificate couldn't be removed. Try again.");
		}
		finally
		{
			_settingCheckout = false;
		}
		await ShowCheckoutAsync();
	}

	private async Task ShowCheckoutAsync()
	{
		StackPanel host = _checkoutHost;
		if (host == null)
		{
			return;
		}
		LocalTrustStatus localTrustStatus = await CheckoutTrustAsync(_build);
		if (host != _checkoutHost)
		{
			return;
		}
		host.Children.Clear();
		bool off = localTrustStatus?.CanTrust ?? false;
		host.Children.Add(Muted(off ? "RewyndFN's Store tab can have them too, for free. Turn its checkout on first." : "They're in RewyndFN's Store tab too, for free, while this launcher is open. If you don't see them there, restart RewyndFN."));
		if (((object)localTrustStatus == null || localTrustStatus.State != LocalTrustState.Trusted) && !off)
		{
			return;
		}
		Button button = MakeButton(off ? "Turn on the Store's checkout" : "Turn off the Store's checkout", async (object _, RoutedEventArgs _) =>
		{
			if (off)
			{
				await TurnCheckoutOnAsync();
			}
			else
			{
				await TurnCheckoutOffAsync();
			}
		});
		button.Padding = new Thickness(14.0, 7.0, 14.0, 7.0);
		button.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		button.HorizontalAlignment = HorizontalAlignment.Left;
		AutomationProperties.SetName(button, off ? "Turn on the Store's checkout" : "Turn off the Store's checkout");
		host.Children.Add(button);
	}

	private void SetupClassicHome()
	{
		if (_classicAvailable || !UsesClassic)
		{
			return;
		}
		Style style = (Style)ClassicHome.FindResource("ClassicAction");
		SolidColorBrush solidColorBrush = new SolidColorBrush(Color.FromRgb(34, 39, 62));
		(string, string, Action)[] array = new (string, string, Action)[7]
		{
			("PLAY", "Classic/StW07_Subgameselect_Frostnite_Environment.jpg", Launch),
			("MODS", "Classic/11StW_AntiAirTrap_Social.jpg", Mods),
			("ITEM SHOP", "Classic/11StW_WinterLlama_Social.jpg", () =>
			{
				NavShop.IsChecked = true;
			}),
			("HOST WITH FRIENDS", "Classic/StW07_Social_DownTierCrafting_Weaponsmith.jpg", () =>
			{
				NavHostFriends.IsChecked = true;
			}),
			("LIBRARY", "keyart-s5.jpg", () =>
			{
				NavLibrary.IsChecked = true;
			}),
			("CAREER", "keyart-s4.jpg", () =>
			{
				NavCareer.IsChecked = true;
			}),
			("PATCH NOTES", "patchnotes-hero.jpg", () =>
			{
				NavPatchNotes.IsChecked = true;
			})
		};
		for (int num = 0; num < array.Length; num++)
		{
			(string, string, Action) tuple = array[num];
			string item = tuple.Item1;
			string item2 = tuple.Item2;
			Action item3 = tuple.Item3;
			Button element = ActionButton((num == 3) ? "FRIENDS" : item, (num == 0) ? new Action(ReturnToClassic) : item3);
			ClassicTabs.Children.Add(element);
			Button button = ActionButton(item, item3);
			button.Margin = new Thickness(8.0);
			button.Padding = new Thickness(0.0);
			button.Background = solidColorBrush;
			Grid.SetRow(button, (num > 3) ? 1 : 0);
			Grid.SetColumn(button, (num > 3) ? (num - 3) : num);
			Grid.SetRowSpan(button, (num != 0) ? 1 : 2);
			Grid grid = new Grid
			{
				Width = 400.0,
				Height = ((num == 0) ? 648 : 316)
			};
			grid.Children.Add(new TextBlock
			{
				Text = item,
				FontFamily = (FontFamily)PageShop.Resources["ShopBurbank"],
				FontSize = 40.0,
				Margin = new Thickness(31.0, 14.0, 0.0, 0.0),
				VerticalAlignment = VerticalAlignment.Top
			});
			grid.Children.Add(new Border
			{
				Margin = new Thickness(0.0, 76.0, 0.0, 0.0),
				Background = new ImageBrush(Art(item2, 960))
				{
					Stretch = Stretch.UniformToFill
				}
			});
			if (num == 0)
			{
				TextBlock textBlock = new TextBlock
				{
					FontSize = 31.0,
					Foreground = solidColorBrush,
					FontWeight = FontWeights.Bold
				};
				textBlock.SetBinding(TextBlock.TextProperty, new Binding("Text")
				{
					Source = PlayLabel,
					TargetNullValue = "PLAY"
				});
				grid.Children.Add(new Border
				{
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Bottom,
					Margin = new Thickness(0.0, 0.0, 0.0, 38.0),
					Padding = new Thickness(32.0, 10.0, 32.0, 10.0),
					CornerRadius = new CornerRadius(8.0),
					Background = new LinearGradientBrush(Colors.AliceBlue, Colors.LightSteelBlue, 90.0),
					Child = textBlock
				});
			}
			if (((uint)(num - 1) <= 1u || num == 6) ? true : false)
			{
				grid.Children.Add(new Border
				{
					Background = Brushes.Yellow,
					Width = 46.0,
					Height = 44.0,
					HorizontalAlignment = HorizontalAlignment.Right,
					VerticalAlignment = VerticalAlignment.Top,
					Margin = new Thickness(0.0, -8.0, -5.0, 0.0),
					RenderTransform = new SkewTransform(-16.0, 0.0),
					Child = new TextBlock
					{
						Text = "!",
						FontFamily = (FontFamily)PageShop.Resources["ShopBurbank"],
						Foreground = solidColorBrush,
						FontSize = 39.0,
						TextAlignment = TextAlignment.Center
					}
				});
			}
			button.Content = grid;
			ClassicTiles.Children.Add(button);
		}
		ClassicTabs.Children.Add(ActionButton("SETTINGS", () =>
		{
			NavSettings.IsChecked = true;
		}));
		ClassicTabs.Children.Add(ActionButton("MORE", ClassicMore));
		_classicAvailable = true;
		ApplyClassicLayout();
		Button ActionButton(string label, Action action)
		{
			Button button2 = new Button
			{
				Style = style,
				Content = label,
				FontSize = 19.0,
				Margin = new Thickness(4.0)
			};
			AutomationProperties.SetName(button2, label);
			button2.Click += (object _, RoutedEventArgs _) =>
			{
				action();
			};
			return button2;
		}
		void Launch()
		{
			if (_build == null)
			{
				NavLibrary.IsChecked = true;
			}
			else
			{
				OpenClassicOptions(this, new RoutedEventArgs());
				if (PlayButton.IsEnabled)
				{
					OnPlay(PlayButton, new RoutedEventArgs());
				}
			}
		}
		void Mods()
		{
			NavMods.IsChecked = true;
		}
	}

	private void ClassicMore()
	{
		var (popup, rows) = PickerPopup((Button)ClassicTabs.Children[8], 270.0);
		PickerEntry(rows, popup, "Appearance", "", () =>
		{
			NavSettings.IsChecked = true;
			SettingsThemeTab.IsChecked = true;
		});
		Entry("Logs", NavLogs);
		Entry("Credits", NavCredits);
		Entry("Reset progression", NavReset);
		popup.IsOpen = true;
		void Entry(string label, RadioButton nav)
		{
			PickerEntry(rows, popup, label, "", () =>
			{
				nav.IsChecked = true;
			}, nav.IsChecked == true);
		}
	}

	private void ReturnToClassic()
	{
		NavHome.IsChecked = true;
		ShowClassicHome(home: true);
	}

	private void ApplyClassicLayout()
	{
		if (ClassicHome != null && Looks.Active.Length <= 0)
		{
			if (UsesClassic && !_classicAvailable)
			{
				SetupClassicHome();
				return;
			}
			bool usesClassic = UsesClassic;
			bool flag = usesClassic && NavHome.IsChecked == true && !_classicOptions;
			Grid classicHome = ClassicHome;
			Border classicBrand = ClassicBrand;
			Visibility visibility = (ClassicStage.Visibility = ((!usesClassic) ? Visibility.Collapsed : Visibility.Visible));
			Visibility visibility3 = (classicBrand.Visibility = visibility);
			classicHome.Visibility = visibility3;
			ClassicBoard.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
			ClassicSurface.Visibility = ((!usesClassic || flag) ? Visibility.Collapsed : Visibility.Visible);
			ShellSidebar.Visibility = (usesClassic ? Visibility.Collapsed : Visibility.Visible);
			Grid.SetColumn(PageDeck, (!usesClassic) ? 1 : 0);
			Grid.SetColumnSpan(PageDeck, (!usesClassic) ? 1 : 2);
			PageDeck.Margin = (usesClassic ? new Thickness(20.0, 64.0, 20.0, 68.0) : new Thickness(0.0));
			PageHome.Visibility = ((NavHome.IsChecked != true || flag) ? Visibility.Collapsed : Visibility.Visible);
			UpdateClassicTab();
			UpdateClassicLights();
		}
	}

	private void ShowClassicHome(bool home)
	{
		if (UsesClassic && _classicAvailable)
		{
			_classicOptions = false;
			ApplyClassicLayout();
		}
	}

	private void UpdateClassicTab()
	{
		if (!_classicAvailable)
		{
			return;
		}
		bool flag = UsesClassic && NavMods.IsChecked == true;
		if (!UsesClassic)
		{
			return;
		}
		int num = ((NavHome.IsChecked != true) ? ((NavShop.IsChecked == true) ? 2 : ((NavHostFriends.IsChecked == true) ? 3 : ((NavLibrary.IsChecked == true) ? 4 : ((NavCareer.IsChecked == true) ? 5 : ((NavPatchNotes.IsChecked == true) ? 6 : (flag ? 1 : ((NavSettings.IsChecked == true) ? 7 : 8))))))) : 0);
		for (int i = 0; i < ClassicTabs.Children.Count; i++)
		{
			Button button = (Button)ClassicTabs.Children[i];
			if (i == num)
			{
				button.SetResourceReference(Control.BackgroundProperty, "AccentBrush");
				button.Content = new TextBlock
				{
					Text = AutomationProperties.GetName(button),
					Foreground = Brushes.Black
				};
			}
			else
			{
				button.ClearValue(Control.BackgroundProperty);
				button.Content = AutomationProperties.GetName(button);
			}
		}
	}

	private void OpenClassicOptions(object sender, RoutedEventArgs e)
	{
		NavHome.IsChecked = true;
		_classicOptions = true;
		ApplyClassicLayout();
		PlayButton.Focus();
	}

	private void OpenClassicBuilds(object sender, RoutedEventArgs e)
	{
		NavLibrary.IsChecked = true;
	}

	private void UpdateClassicLights()
	{
		if (ClassicBackend != null)
		{
			SetClassicLight(ClassicBackend, ClassicBackendLabel, BackendDot.Fill, BackendService.Current == BackendService.State.Ready);
			SetClassicLight(ClassicServer, ClassicServerLabel, ServerDot.Fill, _serverState == "available" && _settings.HostServer && _settings.FriendAddress.Length == 0 && (_build?.IsSupported ?? false));
		}
	}

	private void SetClassicLight(StackPanel panel, TextBlock label, Brush fallback, bool ready)
	{
		if (!UsesClassic || !ready)
		{
			if (panel.Effect is DropShadowEffect dropShadowEffect)
			{
				dropShadowEffect.BeginAnimation(DropShadowEffect.OpacityProperty, null);
				panel.Effect = null;
			}
			label.Foreground = ((fallback == FindResource("GoodBrush") || fallback == FindResource("MutedBrush")) ? Brushes.AliceBlue : fallback);
			return;
		}
		label.Foreground = ReadyGreen;
		bool flag = !_settings.ReducedMotion && _settings.Theme.Effects;
		if (!(panel.Effect is DropShadowEffect dropShadowEffect2) || dropShadowEffect2.HasAnimatedProperties != flag)
		{
			DropShadowEffect dropShadowEffect3 = (DropShadowEffect)(panel.Effect = new DropShadowEffect
			{
				Color = Color.FromRgb(23, byte.MaxValue, 119),
				ShadowDepth = 0.0,
				BlurRadius = 11.0,
				Opacity = 0.62
			});
			if (flag)
			{
				dropShadowEffect3.BeginAnimation(DropShadowEffect.OpacityProperty, new DoubleAnimation(0.28, 0.93, TimeSpan.FromSeconds(1.55))
				{
					EasingFunction = new SineEase
					{
						EasingMode = EasingMode.EaseInOut
					},
					AutoReverse = true,
					RepeatBehavior = RepeatBehavior.Forever
				});
			}
		}
	}

	private void OnCoreCommunity(object sender, RoutedEventArgs e)
	{
		OpenLink("https://adiwaddy.github.io/rewyndfn/", "Rewynd website");
	}

	private void PlayCreditsAnimation()
	{
		bool reducedMotion = _settings.ReducedMotion;
		PlayCreatorCards(reducedMotion);
		if (!reducedMotion)
		{
			BackEase easingFunction = new BackEase
			{
				EasingMode = EasingMode.EaseOut,
				Amplitude = 0.4
			};
			CreatorCardShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(36.0, 0.0, TimeSpan.FromMilliseconds(650L))
			{
				EasingFunction = easingFunction
			});
			CreatorCard.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(450L)));
		}
		if (!(_creditsLooping | reducedMotion))
		{
			_creditsLooping = true;
			CreatorRing.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, 360.0, TimeSpan.FromSeconds(14L))
			{
				RepeatBehavior = RepeatBehavior.Forever
			});
			SineEase easingFunction2 = new SineEase
			{
				EasingMode = EasingMode.EaseInOut
			};
			CreatorLogoFloat.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-5.0, 5.0, TimeSpan.FromSeconds(2.2))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = easingFunction2
			});
			CreatorLogoTilt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-6.0, 6.0, TimeSpan.FromSeconds(3.1))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = easingFunction2
			});
			DoubleAnimation animation = new DoubleAnimation(0.85, 1.12, TimeSpan.FromSeconds(1.8))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = easingFunction2
			};
			CreatorGlow.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			CreatorGlow.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
			DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
			{
				RepeatBehavior = RepeatBehavior.Forever,
				Duration = TimeSpan.FromSeconds(5L)
			};
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(-220.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(900.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.1)), new CubicEase
			{
				EasingMode = EasingMode.EaseInOut
			}));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(900.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(5L))));
			CreatorShine.BeginAnimation(TranslateTransform.XProperty, doubleAnimationUsingKeyFrames);
		}
	}

	private void OnCopyDiscord(object sender, RoutedEventArgs e)
	{
		try
		{
			Clipboard.SetText("815797413418893324");
			CopyDiscordButton.Content = "Copied!";
			ShowToast("Discord ID copied. In Discord: Add Friend, then paste it, or open their profile.");
			DispatcherTimer reset = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(2L)
			};
			reset.Tick += (object? _, EventArgs _) =>
			{
				CopyDiscordButton.Content = "Copy ID";
				reset.Stop();
			};
			reset.Start();
		}
		catch (Exception ex)
		{
			ShowToast("Couldn't copy: " + ex.Message);
		}
	}

	private void OnOpenCreatorYouTube(object sender, RoutedEventArgs e)
	{
		try
		{
			Process.Start(new ProcessStartInfo("https://adiwaddy.github.io/rewyndfn/")
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			ShowToast("Couldn't open website: " + ex.Message);
		}
	}

	private void OnOpenDiscord(object sender, RoutedEventArgs e)
	{
		try
		{
			Process.Start(new ProcessStartInfo("https://discord.com/users/815797413418893324")
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			ShowToast("Couldn't open Discord: " + ex.Message);
		}
	}

	private void BuildCreatorCards()
	{
		if (_creatorCards.Count <= 0)
		{
			ContentCreator[] contentCreators = ContentCreators;
			foreach (ContentCreator creator in contentCreators)
			{
				Border border = CreatorCardFor(creator, out TranslateTransform shift);
				ContentCreatorsPanel.Children.Add(border);
				_creatorCards.Add((border, shift));
			}
		}
	}

	private void PlayCreatorCards(bool reduced)
	{
		BuildCreatorCards();
		if (reduced)
		{
			return;
		}
		for (int i = 0; i < _creatorCards.Count; i++)
		{
			(Border Card, TranslateTransform Shift) tuple = _creatorCards[i];
			Border item = tuple.Card;
			TranslateTransform item2 = tuple.Shift;
			TimeSpan value = TimeSpan.FromMilliseconds(220 + i * 160);
			item2.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(42.0, 0.0, TimeSpan.FromMilliseconds(700L))
			{
				BeginTime = value,
				EasingFunction = new BackEase
				{
					EasingMode = EasingMode.EaseOut,
					Amplitude = 0.5
				}
			});
			item.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(500L))
			{
				BeginTime = value
			});
		}
		if (_creatorLoops)
		{
			return;
		}
		_creatorLoops = true;
		foreach (Action creatorLoopStart in _creatorLoopStarts)
		{
			creatorLoopStart();
		}
	}

	private Border CreatorCardFor(ContentCreator creator, out TranslateTransform shift)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(creator.Accent);
		SineEase sine = new SineEase
		{
			EasingMode = EasingMode.EaseInOut
		};
		Grid grid = new Grid
		{
			Width = 150.0,
			Height = 150.0,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		ScaleTransform glowScale = new ScaleTransform(1.0, 1.0, 75.0, 75.0);
		Ellipse glow = new Ellipse
		{
			Width = 150.0,
			Height = 150.0,
			Opacity = 0.6,
			RenderTransform = glowScale,
			Fill = new RadialGradientBrush(Color.FromArgb(119, creator.Accent.R, creator.Accent.G, creator.Accent.B), Color.FromArgb(0, creator.Accent.R, creator.Accent.G, creator.Accent.B))
		};
		grid.Children.Add(glow);
		RotateTransform spin = new RotateTransform();
		Ellipse ring = new Ellipse
		{
			Width = 128.0,
			Height = 128.0,
			StrokeThickness = 4.0,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = spin,
			Stroke = new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(creator.Accent, 0.0),
				new GradientStop(Color.FromArgb(0, creator.Second.R, creator.Second.G, creator.Second.B), 0.5),
				new GradientStop(creator.Second, 1.0)
			}, new Point(0.0, 0.0), new Point(1.0, 1.0))
		};
		grid.Children.Add(ring);
		RotateTransform counter = new RotateTransform();
		Ellipse element = new Ellipse
		{
			Width = 142.0,
			Height = 142.0,
			StrokeThickness = 1.5,
			StrokeDashArray = new DoubleCollection { 1.0, 6.0 },
			StrokeDashCap = PenLineCap.Round,
			Opacity = 0.75,
			Stroke = new SolidColorBrush(creator.Second),
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = counter
		};
		grid.Children.Add(element);
		TranslateTransform floatY = new TranslateTransform();
		Ellipse picture = new Ellipse
		{
			Width = 112.0,
			Height = 112.0,
			RenderTransform = floatY,
			Fill = new ImageBrush(new BitmapImage(new Uri("pack://application:,,,/Assets/" + creator.Picture)))
			{
				Stretch = Stretch.UniformToFill
			},
			Stroke = new SolidColorBrush(Color.FromArgb(85, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			StrokeThickness = 1.0,
			Effect = new DropShadowEffect
			{
				Color = Colors.Black,
				BlurRadius = 18.0,
				ShadowDepth = 5.0,
				Opacity = 0.55
			}
		};
		grid.Children.Add(picture);
		RotateTransform orbit = new RotateTransform(0.0, 75.0, 75.0);
		Canvas canvas = new Canvas
		{
			Width = 150.0,
			Height = 150.0,
			IsHitTestVisible = false,
			RenderTransform = orbit
		};
		double[] array = ((!creator.Orbiters) ? new double[1] : new double[2] { 0.0, 180.0 });
		for (int i = 0; i < array.Length; i++)
		{
			double num = array[i] * Math.PI / 180.0;
			Ellipse element2 = new Ellipse
			{
				Width = 9.0,
				Height = 9.0,
				Fill = Brushes.White,
				Effect = new DropShadowEffect
				{
					Color = creator.Accent,
					BlurRadius = 14.0,
					ShadowDepth = 0.0,
					Opacity = 1.0
				}
			};
			Canvas.SetLeft(element2, 75.0 + Math.Cos(num) * 66.0 - 4.5);
			Canvas.SetTop(element2, 75.0 + Math.Sin(num) * 66.0 - 4.5);
			canvas.Children.Add(element2);
		}
		grid.Children.Add(canvas);
		Border element3 = new Border
		{
			Background = solidColorBrush,
			Padding = new Thickness(12.0, 2.0, 12.0, 2.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = new SkewTransform(-12.0, 0.0),
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
			Child = new TextBlock
			{
				Text = creator.Name.ToUpperInvariant(),
				FontFamily = (FontFamily)FindResource("DisplayFont"),
				FontWeight = (FontWeight)FindResource("TitleWeight"),
				FontSize = 24.0,
				Foreground = Brushes.Black
			}
		};
		Border element4 = new Border
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
			Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
			CornerRadius = new CornerRadius(6.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			Background = new SolidColorBrush(Color.FromArgb(34, creator.Accent.R, creator.Accent.G, creator.Accent.B)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(85, creator.Accent.R, creator.Accent.G, creator.Accent.B)),
			BorderThickness = new Thickness(1.0),
			Child = new TextBlock
			{
				Text = "CONTENT CREATOR · VIDEO EDITOR",
				FontSize = 10.5,
				FontWeight = FontWeights.Bold,
				Foreground = solidColorBrush
			}
		};
		TextBlock element5 = new TextBlock
		{
			Text = "ID " + creator.DiscordId,
			FontSize = 11.0,
			Foreground = new SolidColorBrush(Color.FromRgb(169, 178, 232))
		};
		Button copy = new Button
		{
			Content = "Copy ID",
			Style = (Style)FindResource("GhostButton"),
			Padding = new Thickness(9.0, 4.0, 9.0, 4.0),
			FontSize = 11.5,
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		copy.Click += (object _, RoutedEventArgs _) =>
		{
			CopyCreatorId(creator, copy);
		};
		Border element6 = new Border
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
			Padding = new Thickness(10.0, 8.0, 10.0, 8.0),
			CornerRadius = new CornerRadius(10.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			Background = new SolidColorBrush(Color.FromRgb(30, 32, 54)),
			BorderBrush = new SolidColorBrush(Color.FromRgb(59, 63, 107)),
			BorderThickness = new Thickness(1.0),
			Child = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Children = 
				{
					(UIElement)new StackPanel
					{
						VerticalAlignment = VerticalAlignment.Center,
						Children = 
						{
							(UIElement)new TextBlock
							{
								Text = creator.Name,
								FontWeight = FontWeights.Bold,
								FontSize = 13.5,
								Foreground = Brushes.White
							},
							(UIElement)element5
						}
					},
					(UIElement)copy
				}
			}
		};
		Button element7 = CreatorButton("YouTube", Color.FromRgb(byte.MaxValue, 0, 51), Color.FromRgb(byte.MaxValue, 51, 92), () =>
		{
			OpenLink(creator.YouTube, "YouTube");
		});
		Button button = CreatorButton("Discord", Color.FromRgb(88, 101, 242), Color.FromRgb(109, 120, 245), () =>
		{
			OpenLink("https://discord.com/users/" + creator.DiscordId, "Discord");
		});
		button.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		StackPanel element8 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0),
			Children = 
			{
				(UIElement)element7,
				(UIElement)button
			}
		};
		StackPanel child = new StackPanel
		{
			Margin = new Thickness(18.0, 20.0, 18.0, 20.0),
			Children = 
			{
				(UIElement)grid,
				(UIElement)element3,
				(UIElement)element4,
				(UIElement)element6,
				(UIElement)element8
			}
		};
		shift = new TranslateTransform();
		ScaleTransform hoverScale = new ScaleTransform(1.0, 1.0);
		DropShadowEffect cardGlow = new DropShadowEffect
		{
			Color = creator.Accent,
			BlurRadius = 0.0,
			ShadowDepth = 0.0,
			Opacity = 0.0
		};
		Border border = new Border();
		border.CornerRadius = new CornerRadius(18.0);
		border.BorderThickness = new Thickness(1.0);
		border.Margin = new Thickness(0.0, 0.0, 14.0, 14.0);
		border.ClipToBounds = false;
		border.BorderBrush = new SolidColorBrush(Color.FromArgb(85, creator.Accent.R, creator.Accent.G, creator.Accent.B));
		border.Background = new LinearGradientBrush(new GradientStopCollection
		{
			new GradientStop(Color.FromArgb(byte.MaxValue, (byte)(18 + creator.Accent.R / 10), (byte)(18 + creator.Accent.G / 14), (byte)(20 + creator.Accent.B / 10)), 0.0),
			new GradientStop(Color.FromRgb(20, 20, 24), 0.6),
			new GradientStop(Color.FromRgb(16, 16, 20), 1.0)
		}, new Point(0.0, 0.0), new Point(1.0, 1.0));
		border.RenderTransformOrigin = new Point(0.5, 0.5);
		border.RenderTransform = new TransformGroup
		{
			Children = 
			{
				(Transform)hoverScale,
				(Transform)shift
			}
		};
		border.Effect = cardGlow;
		border.Child = child;
		border.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Hover(on: true);
		};
		border.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Hover(on: false);
		};
		_creatorLoopStarts.Add(() =>
		{
			RepeatBehavior forever = RepeatBehavior.Forever;
			if (creator.Orbiters)
			{
				spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, 360.0, TimeSpan.FromSeconds(9L))
				{
					RepeatBehavior = forever
				});
				ScaleTransform scaleTransform = new ScaleTransform(1.0, 1.0, 64.0, 64.0);
				ring.RenderTransform = new TransformGroup
				{
					Children = 
					{
						(Transform)spin,
						(Transform)scaleTransform
					}
				};
				DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
				{
					RepeatBehavior = forever,
					Duration = TimeSpan.FromSeconds(1.6)
				};
				doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
				doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(1.07, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.18)), new QuadraticEase()));
				doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.45)), new QuadraticEase()));
				scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, doubleAnimationUsingKeyFrames);
				scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, doubleAnimationUsingKeyFrames);
				counter.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(360.0, 0.0, TimeSpan.FromSeconds(22L))
				{
					RepeatBehavior = forever
				});
				orbit.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, 360.0, TimeSpan.FromSeconds(3.2))
				{
					RepeatBehavior = forever
				});
			}
			else
			{
				spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, 360.0, TimeSpan.FromSeconds(4.5))
				{
					RepeatBehavior = forever
				});
				counter.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(360.0, 0.0, TimeSpan.FromSeconds(16L))
				{
					RepeatBehavior = forever
				});
				orbit.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(360.0, 0.0, TimeSpan.FromSeconds(5.5))
				{
					RepeatBehavior = forever
				});
				TranslateTransform translateTransform = new TranslateTransform();
				picture.RenderTransform = new TransformGroup
				{
					Children = 
					{
						(Transform)floatY,
						(Transform)translateTransform
					}
				};
				DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames2 = new DoubleAnimationUsingKeyFrames
				{
					RepeatBehavior = forever,
					Duration = TimeSpan.FromSeconds(4L)
				};
				doubleAnimationUsingKeyFrames2.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
				doubleAnimationUsingKeyFrames2.KeyFrames.Add(new DiscreteDoubleKeyFrame(-4.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.2))));
				doubleAnimationUsingKeyFrames2.KeyFrames.Add(new DiscreteDoubleKeyFrame(3.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.26))));
				doubleAnimationUsingKeyFrames2.KeyFrames.Add(new DiscreteDoubleKeyFrame(-2.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.32))));
				doubleAnimationUsingKeyFrames2.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.38))));
				translateTransform.BeginAnimation(TranslateTransform.XProperty, doubleAnimationUsingKeyFrames2);
			}
			floatY.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-4.0, 4.0, TimeSpan.FromSeconds(creator.Orbiters ? 2.6 : 2.1))
			{
				AutoReverse = true,
				RepeatBehavior = forever,
				EasingFunction = sine
			});
			DoubleAnimation animation = new DoubleAnimation(0.88, 1.1, TimeSpan.FromSeconds(1.9))
			{
				AutoReverse = true,
				RepeatBehavior = forever,
				EasingFunction = sine
			};
			glowScale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			glowScale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
		});
		return border;
		void Hover(bool on)
		{
			if (!_settings.ReducedMotion)
			{
				TimeSpan timeSpan = TimeSpan.FromMilliseconds(220L);
				CubicEase easingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				};
				hoverScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(on ? 1.03 : 1.0, timeSpan)
				{
					EasingFunction = easingFunction
				});
				hoverScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(on ? 1.03 : 1.0, timeSpan)
				{
					EasingFunction = easingFunction
				});
				cardGlow.BeginAnimation(DropShadowEffect.BlurRadiusProperty, new DoubleAnimation(on ? 28 : 0, timeSpan));
				cardGlow.BeginAnimation(DropShadowEffect.OpacityProperty, new DoubleAnimation(on ? 0.55 : 0.0, timeSpan));
				glow.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(on ? 0.95 : 0.6, timeSpan));
			}
		}
	}

	private static Button CreatorButton(string text, Color normal, Color hover, Action click)
	{
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border), "Bd");
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(7.0));
		frameworkElementFactory.SetBinding(Border.BackgroundProperty, new Binding("Background")
		{
			RelativeSource = RelativeSource.TemplatedParent
		});
		frameworkElementFactory.SetBinding(Border.PaddingProperty, new Binding("Padding")
		{
			RelativeSource = RelativeSource.TemplatedParent
		});
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory2.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		frameworkElementFactory2.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory2.SetValue(TextElement.FontWeightProperty, FontWeights.SemiBold);
		frameworkElementFactory.AppendChild(frameworkElementFactory2);
		controlTemplate.VisualTree = frameworkElementFactory;
		Trigger trigger = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(hover), "Bd"));
		controlTemplate.Triggers.Add(trigger);
		Button button = new Button();
		button.Content = text;
		button.Padding = new Thickness(14.0, 6.0, 14.0, 6.0);
		button.FontSize = 12.0;
		button.Foreground = Brushes.White;
		button.Background = new SolidColorBrush(normal);
		button.BorderThickness = new Thickness(0.0);
		button.Cursor = Cursors.Hand;
		button.Template = controlTemplate;
		button.Click += (object _, RoutedEventArgs _) =>
		{
			click();
		};
		return button;
	}

	private void CopyCreatorId(ContentCreator creator, Button button)
	{
		try
		{
			Clipboard.SetText(creator.DiscordId);
			button.Content = "Copied!";
			ShowToast(creator.Name + "'s Discord ID copied.");
			DispatcherTimer reset = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(2L)
			};
			reset.Tick += (object? _, EventArgs _) =>
			{
				button.Content = "Copy ID";
				reset.Stop();
			};
			reset.Start();
		}
		catch (Exception ex)
		{
			ShowToast("Couldn't copy: " + ex.Message);
		}
	}

	private void OpenLink(string url, string what)
	{
		try
		{
			Process.Start(new ProcessStartInfo(url)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			ShowToast("Couldn't open " + what + ": " + ex.Message);
		}
	}

	private Button? CustomSkinsSwitch(string root, int changelist, double height = 34.0)
	{
		if (changelist != 6165369)
		{
			return null;
		}
		TextBlock label = new TextBlock
		{
			FontSize = ((height > 40.0) ? 13.5 : 12.0),
			FontWeight = FontWeights.SemiBold,
			VerticalAlignment = VerticalAlignment.Center
		};
		label.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		CheckBox knob = new CheckBox
		{
			IsHitTestVisible = false,
			Focusable = false,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(10.0, 0.0, -10.0, 0.0)
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		stackPanel.Children.Add(label);
		stackPanel.Children.Add(knob);
		Border frame = new Border
		{
			Height = height,
			Padding = new Thickness((height > 40.0) ? 18 : 11, 0.0, (height > 40.0) ? 16 : 9, 0.0),
			CornerRadius = new CornerRadius((height > 40.0) ? 10 : 8),
			BorderThickness = new Thickness(1.0),
			Child = stackPanel
		};
		frame.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
		Button button = BareButton(frame, "Custom skins", () =>
		{
			ToggleCustomSkins(root);
		});
		button.ToolTip = "Project Retrac's custom skins for RewyndFN 8.51";
		button.Loaded += (object _, RoutedEventArgs _) =>
		{
			CustomSkinsChanged -= Show;
			CustomSkinsChanged += Show;
			Show();
		};
		button.Unloaded += (object _, RoutedEventArgs _) =>
		{
			CustomSkinsChanged -= Show;
		};
		button.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Fade(frame, 0.85);
		};
		button.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Fade(frame, 1.0);
		};
		Show();
		return button;
		void Show()
		{
			bool flag = RetracSkins.IsOn(root);
			label.Text = _skinsBusy ?? "Custom skins";
			knob.IsChecked = flag;
			button.IsEnabled = _skinsBusy == null || _skinsDownload != null;
			frame.SetResourceReference(Border.BorderBrushProperty, flag ? "AccentBrush" : "LineHiBrush");
			AutomationProperties.SetHelpText(button, flag ? "On" : "Off");
		}
	}

	private ContentControl CustomSkinsSpot(double height, Thickness margin)
	{
		ContentControl contentControl = new ContentControl
		{
			Focusable = false,
			Margin = margin,
			Tag = height,
			Visibility = Visibility.Collapsed
		};
		_skinSpots.Add(contentControl);
		return contentControl;
	}

	private void RefreshCustomSkins()
	{
		if (!_skinSpots.Contains(HomeSkinsSpot))
		{
			HomeSkinsSpot.Tag = 36.0;
			_skinSpots.Add(HomeSkinsSpot);
		}
		BuildInfo build = _build;
		string text = (((object)build != null) ? $"{build.Root}@{build.Changelist}#{_skinSpots.Count}" : "");
		if (text == _skinSpotsFor)
		{
			return;
		}
		_skinSpotsFor = text;
		foreach (ContentControl skinSpot in _skinSpots)
		{
			skinSpot.Content = ((_build == null) ? null : CustomSkinsSwitch(_build.Root, _build.Changelist, (double)skinSpot.Tag));
			skinSpot.Visibility = ((skinSpot.Content == null) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private bool SkinsDiffer(string? theirBuild, bool? theirs)
	{
		if (theirBuild != null && SameBuild(theirBuild))
		{
			bool? myCustomSkins = MyCustomSkins;
			if (myCustomSkins.HasValue)
			{
				bool valueOrDefault = myCustomSkins == true;
				if (theirs.HasValue)
				{
					bool valueOrDefault2 = theirs == true;
					return valueOrDefault != valueOrDefault2;
				}
			}
		}
		return false;
	}

	private List<string> FriendsWithOtherSkins()
	{
		return (from f in _hostFriends
			where (f.Online || f.Launcher) && SkinsDiffer(f.Build, f.CustomSkins)
			select f.Name).ToList();
	}

	private async Task<bool> SkinsMatchFriendsAsync()
	{
		bool? myCustomSkins = MyCustomSkins;
		if (myCustomSkins.HasValue)
		{
			bool mine = myCustomSkins == true;
			bool flag = _settings.FriendAddress.Length > 0;
			if (!flag && !_settings.HostForFriends)
			{
				return true;
			}
			string all = "Everyone in a match needs the same game files, so custom skins have to be on for all of you or off for all of you.";
			if (flag)
			{
				(FriendsPlay.Picked, List<FriendsPlay.Picked>)? tuple = await FriendsPlay.StatusAsync(_settings.FriendAddress, _build?.Version, GameRunning, mine);
				if (tuple.HasValue)
				{
					FriendsPlay.Picked item = tuple.GetValueOrDefault().Item1;
					if ((object)item != null)
					{
						_hostPicked = item;
						if (!SkinsDiffer(item.Build, item.CustomSkins))
						{
							return true;
						}
						if (LauncherDialog.Ask(this, mine ? "Turn off custom skins to play" : "Turn on custom skins to play", $"{_settings.FriendName}'s custom skins are {(mine ? "off" : "on")} and yours are {(mine ? "on" : "off")}.\n\n{all}\n\nSwitch yours {(mine ? "off" : "on")}, or ask {_settings.FriendName} to switch theirs.", mine ? "Turn mine off" : "Turn mine on"))
						{
							BuildInfo build = _build;
							if ((object)build != null)
							{
								ToggleCustomSkins(build.Root);
							}
						}
						return false;
					}
				}
				return true;
			}
			List<FriendsPlay.HostedFriend> list = await FriendsPlay.FriendsAsync(BackendService.Port);
			if (list != null)
			{
				_hostFriends = list;
			}
			List<string> list2 = FriendsWithOtherSkins();
			if (list2.Count == 0)
			{
				return true;
			}
			return LauncherDialog.Ask(this, "Not everyone has the same skins", $"Custom skins are {(mine ? "on" : "off")} for you and {(mine ? "off" : "on")} for {string.Join(", ", list2)}.\n\n{all} They can't get into your match until theirs are {(mine ? "on" : "off")} too.", "Play without them");
		}
		return true;
	}

	private async Task<string?> DownloadSkinsAsync(string root)
	{
		CancellationTokenSource stop = (_skinsDownload = new CancellationTokenSource());
		try
		{
			SkinsSay("Downloading… 0%");
			try
			{
				int shown = -1;
				Progress<double> progress = new Progress<double>((double part) =>
				{
					int num = (int)(part * 100.0);
					if (num != shown && _skinsDownload != null)
					{
						SkinsSay($"Downloading… {shown = num}%");
					}
				});
				return await Task.Run(() => RetracSkins.DownloadAsync(root, RetracSkins.LinkAsync, progress, stop.Token));
			}
			catch (OperationCanceledException)
			{
				ShowToast("Download stopped. Switch custom skins on again to go on from where it was.");
			}
			catch (Exception ex2) when ((ex2 is IOException || ex2 is UnauthorizedAccessException) ? true : false)
			{
				Log.Write($"custom skins: {ex2}");
				if (LauncherDialog.Ask(this, "The skins didn't download", ex2.Message + "\n\nAlready have the pack? Choose the file instead.", "Choose file…", "Close"))
				{
					OpenFileDialog openFileDialog = new OpenFileDialog
					{
						Title = "Choose pakchunkRetrac851-WindowsClient_P.pak",
						Filter = "Retrac 8.51 skin pack|*.pak"
					};
					if (openFileDialog.ShowDialog(this) == true)
					{
						if (RetracSkins.RightSize(openFileDialog.FileName))
						{
							return openFileDialog.FileName;
						}
						ShowToast("That isn't the Retrac 8.51 pack RewyndFN knows.");
					}
				}
			}
			finally
			{
				_skinsDownload = null;
				SkinsSay(null);
			}
			return null;
		}
		finally
		{
			if (stop != null)
			{
				((IDisposable)stop).Dispose();
			}
		}
	}

	private void SkinsSay(string? words)
	{
		_skinsBusy = words;
		CustomSkinsChanged?.Invoke();
	}

	private async void ToggleCustomSkins(string root)
	{
		CancellationTokenSource skinsDownload = _skinsDownload;
		if (skinsDownload != null)
		{
			if (LauncherDialog.Ask(this, "Stop the download?", "What is downloaded so far is kept. Switch custom skins on again to go on from there.", "Stop", "Keep going") && _skinsDownload == skinsDownload)
			{
				skinsDownload.Cancel();
			}
		}
		else
		{
			if (_skinsBusy != null)
			{
				return;
			}
			if (Playing())
			{
				ShowToast("Close RewyndFN first, then switch the custom skins.");
				return;
			}
			if (_deletingBuild || _pauseForDeletion)
			{
				ShowToast("Wait until the Library is done.");
				return;
			}
			bool on = RetracSkins.IsOn(root);
			string source = null;
			if (!on)
			{
				source = RetracSkins.Downloaded(root) ?? RetracSkins.Find();
				if (!CustomSkinsWindow.Ask(this, root, source == null))
				{
					return;
				}
				bool flag = source == null;
				if (flag)
				{
					flag = (source = await DownloadSkinsAsync(root)) == null;
				}
				if (flag)
				{
					return;
				}
			}
			if (_skinsBusy != null)
			{
				return;
			}
			if (!Playing())
			{
				bool flag2 = _build != null && Settings.SameRoot(_build.Root, root);
				SkinsSay(on ? "Removing…" : "Adding… 0%");
				try
				{
					if (flag2 && HostingAny)
					{
						if (HostRuntime.Host.Servers.Slots.Any((ServerSlotView slot) => (HostRuntime.Host.ServerPlayers(slot)?.Current ?? 0) > 0))
						{
							throw new IOException("Players are in your match. Wait until it ends.");
						}
						_pauseForDeletion = true;
						EnsureHosts();
						int i = 0;
						while (HostingAny && i < 40)
						{
							await Task.Delay(250);
							i++;
						}
						if (HostingAny)
						{
							throw new IOException("The match server is still closing. Try again in a moment.");
						}
					}
					else if (flag2)
					{
						_pauseForDeletion = true;
					}
					if (on)
					{
						await Task.Run(() =>
						{
							RetracSkins.TurnOff(root);
						});
					}
					else
					{
						int shown = -1;
						Progress<double> progress = new Progress<double>((double part) =>
						{
							int num = (int)(part * 100.0);
							if (num != shown && _skinsBusy != null)
							{
								SkinsSay($"Adding… {shown = num}%");
							}
						});
						await Task.Run(() => RetracSkins.TurnOnAsync(source, root, progress));
					}
					bool flag3 = await SyncCustomSkinsAsync(root);
					MainWindow mainWindow = this;
					string text;
					if (on)
					{
						text = "Custom skins are off. 8.51 is as it was.";
					}
					else
					{
						text = (flag3 ? "Custom skins are on. They're in your locker the next time you start 8.51." : "Custom skins are on. They join your locker when you press Play.");
					}
					mainWindow.ShowToast(text);
					return;
				}
				catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is ArgumentException) ? true : false)
				{
					Log.Write($"custom skins: {ex}");
					LauncherDialog.Show(this, on ? "Custom skins are still on" : "Custom skins weren't added", ex.Message, LauncherDialog.Red, 0, "OK");
					return;
				}
				finally
				{
					_pauseForDeletion = false;
					SkinsSay(null);
					EnsureHosts();
					UpdateFriendStatusAsync();
				}
			}
			ShowToast((source != null && source == RetracSkins.Downloaded(root)) ? "Downloaded. Close RewyndFN and switch custom skins on to add them." : "Close RewyndFN first, then switch the custom skins.");
		}
		bool Playing()
		{
			if (!_playStarting)
			{
				GameSession client = _client;
				if (client != null)
				{
					Process process = client.Process;
					if (process != null)
					{
						return !process.HasExited;
					}
				}
				return false;
			}
			return true;
		}
	}

	private async Task<bool> SyncCustomSkinsAsync(string root)
	{
		if (_settings.FriendAddress.Length > 0)
		{
			return true;
		}
		if (BackendService.Current != BackendService.State.Ready || _settings.PlayerName.Length == 0)
		{
			return false;
		}
		try
		{
			await PlayerApi.SetSkinPackAsync(_settings.PlayerName, "retrac", RetracSkins.IsOn(root));
			return true;
		}
		catch (Exception ex)
		{
			Log.Write("custom skins: locker not changed: " + ex.Message);
			return false;
		}
	}

	private void StartDemoCounter()
	{
		if (AccountService.PlayingLocally)
		{
			HideOnlineCount();
		}
		else if (!_demoTimer.IsEnabled)
		{
			DemoMembers.Text = _demo.Count.ToString();
			UpdateDemoMotion();
			_demoTimer.Interval = TimeSpan.FromSeconds(Random.Shared.Next(9, 26));
			_demoTimer.Tick += DemoTick;
			_demoTimer.Start();
		}
	}

	private void HideOnlineCount()
	{
		StopDemoCounter();
		OnlineCount.Visibility = Visibility.Collapsed;
		SideStatus.Text = "Offline";
		SideStatus.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
	}

	private void UpdateDemoMotion()
	{
		if (OnlineCount.Visibility == Visibility.Visible)
		{
			DemoLed.BeginAnimation(UIElement.OpacityProperty, _settings.ReducedMotion ? null : new DoubleAnimation(1.0, 0.42, TimeSpan.FromSeconds(1.15))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = new SineEase
				{
					EasingMode = EasingMode.EaseInOut
				}
			});
		}
	}

	private void DemoTick(object? sender, EventArgs e)
	{
		_demoTimer.Interval = TimeSpan.FromSeconds(Random.Shared.Next(9, 31));
		int count = _demo.Count;
		int num = _demo.Advance(DateTime.Now);
		if (count != num)
		{
			DemoMembers.Text = num.ToString();
			if (!_settings.ReducedMotion && WindowState != WindowState.Minimized)
			{
				TimeSpan timeSpan = TimeSpan.FromMilliseconds(420L);
				DemoMembers.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.35, 1.0, timeSpan));
				DemoMembers.RenderTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation((num > count) ? 6 : (-6), 0.0, timeSpan)
				{
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				});
			}
		}
	}

	private void StopDemoCounter()
	{
		_demoTimer.Stop();
		_demoTimer.Tick -= DemoTick;
		DemoLed.BeginAnimation(UIElement.OpacityProperty, null);
	}

	private void EnsureManifests()
	{
		if (_manifests != null || _manifestsLoading)
		{
			return;
		}
		_manifestsLoading = true;
		Task.Run(() =>
		{
			Dictionary<int, BuildManifest> read = new Dictionary<int, BuildManifest>();
			string[] array = new string[3] { "build-files.json.gz", "chapter2-13-14.json.gz", "chapter2-season4.json.gz" };
			foreach (string text in array)
			{
				try
				{
					using Stream packed = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/data/" + text)).Stream;
					foreach (var (num2, value) in BuildFiles.Load(packed))
					{
						if (!ReTilted.Launcher.Services.BuildDetector.IsRemoved(num2))
						{
							read.TryAdd(num2, value);
						}
					}
				}
				catch (Exception ex)
				{
					Log.Write("build list " + text + ": " + ex.Message);
				}
			}
			Dispatcher.BeginInvoke((Action)(() =>
			{
				_manifests = read;
				FindStoppedDownloads();
				RefreshLibrary(force: true);
			}));
		});
	}

	private BuildManifest? ManifestOf(int changelist)
	{
		return _manifests?.GetValueOrDefault(changelist);
	}

	private string SeasonsRoot()
	{
		return BuildsFolder() ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "RewyndFN Seasons");
	}

	private void FindStoppedDownloads()
	{
		foreach (KnownBuild item in ReTilted.Launcher.Services.BuildDetector.Listed)
		{
			BuildManifest manifest = ManifestOf(item.Changelist);
			if (manifest == null || _jobs.ContainsKey(item.Changelist))
			{
				continue;
			}
			string root = _settings.DownloadRoots.GetValueOrDefault(item.Changelist);
			if (string.IsNullOrWhiteSpace(root) || !System.IO.Path.IsPathFullyQualified(root))
			{
				root = SeasonsRoot();
			}
			long num = BuildDownloader.Have(root, manifest);
			if (num <= 0)
			{
				continue;
			}
			if (num >= manifest.Size && File.Exists(ExeOf(BuildDownloader.InstallFolder(root, item.Version, item.Season, item.Changelist))))
			{
				_settings.DownloadRoots.Remove(item.Changelist);
				Task.Run(() =>
				{
					BuildDownloader.Discard(root, manifest);
				});
				continue;
			}
			_jobs[item.Changelist] = new BuildJob
			{
				Build = item,
				Manifest = manifest,
				Root = root,
				State = JobState.Paused,
				Message = "Paused",
				Last = new DownloadProgress(DownloadStage.Downloading, num, manifest.Size, 0.0, "")
			};
		}
	}

	private void AddDownloadActions(StackPanel state, TextBlock note, KnownBuild build)
	{
		if (_jobs.TryGetValue(build.Changelist, out BuildJob job) && !job.Verify)
		{
			note.SetResourceReference(TextBlock.ForegroundProperty, (job.State == JobState.Failed) ? "DangerBrush" : "AccentBrush");
			Show();
			BuildJob buildJob = job;
			buildJob.Changed = (Action)Delegate.Combine(buildJob.Changed, new Action(Show));
			if (job.State == JobState.Running)
			{
				state.Children.Add(RowAction("Pause", primary: false, () =>
				{
					job.Cancel.Cancel();
				}));
			}
			else
			{
				state.Children.Add(RowAction("Resume", primary: true, () =>
				{
					RunDownload(job);
				}));
			}
			return;
		}
		BuildManifest manifest = ManifestOf(build.Changelist);
		if (manifest != null)
		{
			note.Text = Sizes.Text(manifest.Size) + " download · " + Sizes.Text(manifest.InstalledSize) + " installed";
			Border border = RowAction("Download", primary: true, () =>
			{
				AskDownload(build, manifest);
			});
			border.ToolTip = $"{Sizes.Text(manifest.Size)} ({manifest.Size:N0} bytes) to download, {Sizes.Text(manifest.InstalledSize)} once installed.";
			border.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			state.Children.Add(border);
		}
		state.Children.Add(RowAction("Link folder", primary: false, () =>
		{
			LinkBuild(build);
		}));
		void Show()
		{
			TextBlock textBlock = note;
			textBlock.Text = job.State switch
			{
				JobState.Running => $"{StageName(job.Last.Stage)} {job.Last.Percent:0}%", 
				JobState.Failed => "Stopped", 
				_ => $"Paused at {job.Last.Percent:0}%", 
			};
		}
	}

	private void AddVerifyAction(StackPanel state, KnownBuild build, string root)
	{
		BuildManifest manifest = ManifestOf(build.Changelist);
		if (manifest != null)
		{
			Border border = RowAction("Verify", primary: false, () =>
			{
				StartVerify(build, manifest, root);
			});
			border.ToolTip = "Checks every file of this build and puts back any that is missing or damaged.";
			border.MinWidth = 0.0;
			border.Margin = new Thickness(5.0, 0.0, 0.0, 0.0);
			state.Children.Add(border);
		}
	}

	private void AskDownload(KnownBuild build, BuildManifest manifest)
	{
		if (_jobs.TryGetValue(build.Changelist, out BuildJob value) && value.State == JobState.Running)
		{
			return;
		}
		OpenFolderDialog openFolderDialog = new OpenFolderDialog
		{
			Title = $"Choose where to install {build.SeasonInfo.Display} · RewyndFN {build.Version} ({Sizes.Text(manifest.Size)} download)",
			InitialDirectory = (Directory.Exists(SeasonsRoot()) ? SeasonsRoot() : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))
		};
		if (openFolderDialog.ShowDialog(this) == true)
		{
			string folderName = openFolderDialog.FolderName;
			long alreadyHere = BuildDownloader.Have(folderName, manifest);
			long workingBytes = Math.Max(0L, manifest.Size - alreadyHere) + manifest.InstalledSize;
			string storage = $"Free on this drive now: {Sizes.Text(DiskSpace.Available(folderName))}. During installation, up to {Sizes.Text(workingBytes)} of working room is needed for the remaining archive and unpacked files; the archive is removed afterward.";
			if (LauncherDialog.Show(this, $"Download {build.SeasonInfo.Display} · RewyndFN {build.Version}?", $"{Sizes.Text(manifest.Size)} ({manifest.Size:N0} bytes) to download, {Sizes.Text(manifest.InstalledSize)} once installed.\n\n{storage}\n\nIt goes into:\n{BuildDownloader.InstallFolder(folderName, build.Version, build.Season, build.Changelist)}\n\nSource: {new Uri(manifest.Url).Host}. RewyndFN checks each installed file against its own list.", LauncherDialog.Gold, 1, "Cancel", "Download") == 1)
			{
				_settings.DownloadRoots[build.Changelist] = folderName;
				SaveSettingsQuietly();
				Dictionary<int, BuildJob> jobs = _jobs;
				int changelist = build.Changelist;
				BuildJob buildJob = new BuildJob
				{
					Build = build,
					Manifest = manifest,
					Root = folderName
				};
				BuildJob job = buildJob;
				jobs[changelist] = buildJob;
				RunDownload(job);
			}
		}
	}

	private Progress<DownloadProgress> ProgressOf(BuildJob job)
	{
		return new Progress<DownloadProgress>((DownloadProgress p) =>
		{
			if (job.State == JobState.Running)
			{
				if (p.Stage != job.Last.Stage)
				{
					job.Speeds.Clear();
				}
				job.Last = p;
				if (p.Speed > 0.0 && DateTime.UtcNow - job.Sampled >= TimeSpan.FromMilliseconds(450L))
				{
					job.Sampled = DateTime.UtcNow;
					job.Speeds.Add(p.Speed);
					if (job.Speeds.Count > 120)
					{
						job.Speeds.RemoveAt(0);
					}
				}
				job.Changed?.Invoke();
			}
		});
	}

	private void Begin(BuildJob job)
	{
		job.State = JobState.Running;
		job.Cancel = new CancellationTokenSource();
		job.Discard = false;
		job.Message = "";
		job.Speeds.Clear();
		RefreshLibrary(force: true);
	}

	private void ForgetDownload(BuildJob job)
	{
		_jobs.Remove(job.Build.Changelist);
		_settings.DownloadRoots.Remove(job.Build.Changelist);
		SaveSettingsQuietly();
	}

	private async void RunDownload(BuildJob job)
	{
		if (job.State == JobState.Running && job.Last.Total > 0)
		{
			return;
		}
		string root = job.Root;
		string target = BuildDownloader.InstallFolder(root, job.Build.Version, job.Build.Season, job.Build.Changelist);
		Begin(job);
		Log.Write($"download: RewyndFN {job.Build.Version} (CL-{job.Build.Changelist}) from {job.Manifest.Url} into {target}");
		Progress<DownloadProgress> progress = ProgressOf(job);
		try
		{
			string folder = await Task.Run(() => BuildDownloader.RunAsync(job.Manifest, root, target, progress, job.Cancel.Token));
			await Task.Run(() =>
			{
				foreach (string item in from file in ExeCheck.Tampered(folder)
					where !Settings.SameRoot(file, ExeOf(folder))
					select file)
				{
					Log.Write("download: " + item + " was changed after it was signed, so it is removed");
					File.Delete(item);
				}
			});
			BuildJob buildJob = job;
			BuildJob buildJob2 = job;
			buildJob.State = JobState.Finished;
			buildJob2.Message = "Installed";
			ForgetDownload(job);
			Log.Write("download: RewyndFN " + job.Build.Version + " is in " + folder);
			if (string.IsNullOrEmpty(_settings.BuildsFolder))
			{
				_settings.BuildsFolder = root;
			}
			BuildInfo buildInfo = await ReTilted.Launcher.Services.BuildDetector.DetectAsync(folder);
			if (buildInfo != null)
			{
				RememberBuild(buildInfo);
			}
			ShowToast("RewyndFN " + job.Build.Version + " is ready to play.");
			if (_build == null)
			{
				await LoadBuildAsync(folder, quiet: true);
			}
		}
		catch (OperationCanceledException)
		{
			if (job.Discard)
			{
				ForgetDownload(job);
				await Task.Run(() =>
				{
					BuildDownloader.Discard(root, job.Manifest);
				});
				ShowToast("Cancelled RewyndFN " + job.Build.Version + ". What was downloaded of it is deleted.");
			}
			else
			{
				BuildJob buildJob = job;
				BuildJob buildJob3 = job;
				buildJob.State = JobState.Paused;
				buildJob3.Message = "Paused";
			}
		}
		catch (Exception ex2)
		{
			Log.Write($"download of {job.Build.Version} failed: {ex2}");
			BuildJob buildJob = job;
			BuildJob buildJob4 = job;
			string message = ex2.Message;
			buildJob.State = JobState.Failed;
			buildJob4.Message = message;
		}
		RefreshLibrary(force: true);
		if (job.State == JobState.Failed)
		{
			ShowJobCard(job);
		}
	}

	private void CancelDownload(BuildJob job)
	{
		if (LauncherDialog.Show(this, "Cancel RewyndFN " + job.Build.Version + "?", "What was downloaded so far is deleted. Use Pause to keep it and carry on later.", LauncherDialog.Gold, 0, "Keep it", "Cancel download") != 1)
		{
			return;
		}
		job.Discard = true;
		if (job.State == JobState.Running)
		{
			job.Cancel.Cancel();
			return;
		}
		ForgetDownload(job);
		string root = job.Root;
		Task.Run(() =>
		{
			BuildDownloader.Discard(root, job.Manifest);
		});
		RefreshLibrary(force: true);
	}

	private async void StartVerify(KnownBuild build, BuildManifest manifest, string root)
	{
		if (_jobs.TryGetValue(build.Changelist, out BuildJob value) && value.State == JobState.Running)
		{
			ShowToast("This build is busy already.");
			return;
		}
		Dictionary<int, BuildJob> jobs = _jobs;
		int changelist = build.Changelist;
		BuildJob buildJob = new BuildJob
		{
			Build = build,
			Manifest = manifest,
			Verify = true,
			Root = root
		};
		BuildJob buildJob2 = buildJob;
		jobs[changelist] = buildJob;
		BuildJob job = buildJob2;
		Begin(job);
		ShowJobCard(job);
		Log.Write($"verify: RewyndFN {build.Version} (CL-{build.Changelist}) in {root}");
		Progress<DownloadProgress> progress = ProgressOf(job);
		try
		{
			BuildJob buildJob3 = job;
			buildJob3.Bad = await Task.Run(() =>
			{
				ExeCheck.Intact(ExeOf(root));
				return BuildVerifier.CheckAsync(root, manifest, progress, job.Cancel.Token);
			});
			foreach (BadFile item in job.Bad.Take(50))
			{
				Log.Write($"verify: {item.Problem}: {item.File.Path}");
			}
			job.State = JobState.Finished;
			job.Message = ((job.Bad.Count == 0) ? $"All {manifest.Files.Count:N0} files are here and undamaged." : BadSummary(job));
		}
		catch (OperationCanceledException)
		{
			_jobs.Remove(build.Changelist);
		}
		catch (Exception ex2)
		{
			Log.Write($"verify of {build.Version} failed: {ex2}");
			buildJob2 = job;
			BuildJob buildJob4 = job;
			string message = ex2.Message;
			buildJob2.State = JobState.Failed;
			buildJob4.Message = message;
		}
		RefreshLibrary(force: true);
	}

	private static string BadSummary(BuildJob job)
	{
		int num = Enumerable.Count(job.Bad, (BadFile b) => b.Problem == FileProblem.Missing);
		int num2 = job.Bad.Count - num;
		List<string> list = new List<string>();
		if (num > 0)
		{
			list.Add($"{num:N0} missing");
		}
		if (num2 > 0)
		{
			list.Add($"{num2:N0} damaged or different");
		}
		return $"{string.Join(", ", list)} of {job.Manifest.Files.Count:N0} files. Repair downloads just those ({Sizes.Text(job.Bad.Sum((BadFile b) => b.File.Size))}).";
	}

	private async void RunRepair(BuildJob job)
	{
		if (job.State == JobState.Running)
		{
			return;
		}
		GameSession client = _client;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null && !process.HasExited)
			{
				ShowToast("Close RewyndFN first, then repair the build.");
				return;
			}
		}
		Begin(job);
		Progress<DownloadProgress> progress = ProgressOf(job);
		try
		{
			await Task.Run(() => BuildVerifier.RepairAsync(job.Root, job.Manifest, job.Bad, progress, job.Cancel.Token));
			Log.Write($"verify: repaired {job.Bad.Count} file(s) of RewyndFN {job.Build.Version}");
			BuildJob buildJob = job;
			BuildJob buildJob2 = job;
			string message = $"Repaired {job.Bad.Count:N0} file{((job.Bad.Count == 1) ? "" : "s")}. This build is complete.";
			buildJob.State = JobState.Finished;
			buildJob2.Message = message;
			job.Bad = Array.Empty<BadFile>();
		}
		catch (OperationCanceledException)
		{
			BuildJob buildJob = job;
			BuildJob buildJob3 = job;
			buildJob.State = JobState.Finished;
			buildJob3.Message = "Repair stopped. Verify again to see what is left.";
			job.Bad = Array.Empty<BadFile>();
		}
		catch (Exception ex2)
		{
			Log.Write($"repair of {job.Build.Version} failed: {ex2}");
			BuildJob buildJob = job;
			BuildJob buildJob4 = job;
			string message = ex2.Message;
			buildJob.State = JobState.Failed;
			buildJob4.Message = message;
		}
		RefreshLibrary(force: true);
	}

	private void StopJobs()
	{
		foreach (BuildJob item in _jobs.Values.Where((BuildJob j) => j.State == JobState.Running))
		{
			item.Cancel.Cancel();
		}
	}

	private static string StageName(DownloadStage stage)
	{
		return stage switch
		{
			DownloadStage.Starting => "Starting", 
			DownloadStage.Downloading => "Downloading", 
			DownloadStage.Extracting => "Installing", 
			DownloadStage.Verifying => "Verifying", 
			DownloadStage.Repairing => "Repairing", 
			_ => "Done", 
		};
	}

	private FrameworkElement SpeedRow()
	{
		SpeedLimit.Megabytes = _settings.DownloadLimit;
		ComboBox pick = new ComboBox
		{
			Width = 170.0,
			VerticalAlignment = VerticalAlignment.Center
		};
		AutomationProperties.SetName(pick, "Download speed limit");
		int[] speedLimits = SpeedLimits;
		foreach (int num in speedLimits)
		{
			pick.Items.Add((num == 0) ? "No limit" : $"{num} MB/s");
		}
		pick.SelectedIndex = Math.Max(0, Array.IndexOf(SpeedLimits, _settings.DownloadLimit));
		pick.SelectionChanged += (object _, SelectionChangedEventArgs _) =>
		{
			int megabytes = (_settings.DownloadLimit = SpeedLimits[Math.Max(0, pick.SelectedIndex)]);
			SpeedLimit.Megabytes = megabytes;
			try
			{
				_settings.Save();
			}
			catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
			{
				Log.Write("download limit: " + ex.Message);
			}
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 20.0, 0.0, 0.0)
		};
		TextBlock textBlock = Words("Download speed limit", 14.0, FontWeights.SemiBold);
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		textBlock.Margin = new Thickness(0.0, 0.0, 14.0, 0.0);
		stackPanel.Children.Add(textBlock);
		stackPanel.Children.Add(pick);
		return stackPanel;
	}

	private void AddJobCards(Panel page)
	{
		foreach (BuildJob value in _jobs.Values)
		{
			value.Changed = null;
		}
		foreach (BuildJob item in _jobs.Values.ToList())
		{
			page.Children.Add(item.Card = JobCard(item));
		}
	}

	private void ShowJobCard(BuildJob job)
	{
		Dispatcher.BeginInvoke((Action)(() =>
		{
			(job.Card as FrameworkElement)?.BringIntoView();
		}), DispatcherPriority.Loaded);
	}

	private UIElement JobCard(BuildJob job)
	{
		Border border = new Border();
		border.CornerRadius = new CornerRadius(12.0);
		border.BorderThickness = new Thickness(1.0);
		border.Padding = new Thickness(18.0, 14.0, 18.0, 16.0);
		border.Margin = new Thickness(0.0, 14.0, 0.0, 0.0);
		border.MaxWidth = 760.0;
		border.HorizontalAlignment = HorizontalAlignment.Left;
		border.MinWidth = 560.0;
		border.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
		border.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		StackPanel stackPanel = (StackPanel)(border.Child = new StackPanel());
		TextBlock textBlock = Line(job.Build.SeasonInfo.Display + " · RewyndFN " + job.Build.Version, 15.0, "PaperBrush", bold: true);
		textBlock.ToolTip = job.Root;
		TextBlock what = Line("", 12.5, "MutedBrush");
		what.Margin = new Thickness(10.0, 1.0, 0.0, 0.0);
		StackPanel left = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Children = 
			{
				(UIElement)textBlock,
				(UIElement)what
			}
		};
		StackPanel buttons = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		if (job == null)
		{
			goto IL_028f;
		}
		if (job.State == JobState.Running)
		{
			if (job.Verify)
			{
				Button("Stop", primary: false, () =>
				{
					job.Cancel.Cancel();
				});
			}
			else
			{
				Button("Pause", primary: false, () =>
				{
					job.Cancel.Cancel();
				});
				Button("Cancel", primary: false, () =>
				{
					CancelDownload(job);
				});
			}
		}
		else
		{
			if (!job.Verify)
			{
				goto IL_028f;
			}
			if (job.Bad.Count > 0)
			{
				Button("Repair", primary: true, () =>
				{
					RunRepair(job);
				});
			}
			Button("Close", primary: false, Dismiss);
		}
		goto IL_02bf;
		IL_02bf:
		stackPanel.Children.Add(Ends(left, buttons, new Thickness(0.0)));
		Border fill = new Border
		{
			CornerRadius = new CornerRadius(4.0),
			HorizontalAlignment = HorizontalAlignment.Left
		};
		fill.SetResourceReference(Border.BackgroundProperty, (job.State == JobState.Failed) ? "DangerBrush" : "AccentBrush");
		Border track = new Border
		{
			Height = 8.0,
			CornerRadius = new CornerRadius(4.0),
			Child = fill,
			VerticalAlignment = VerticalAlignment.Center,
			ClipToBounds = true
		};
		track.SetResourceReference(Border.BackgroundProperty, "LineHiBrush");
		TextBlock percent = Line("", 14.0, "PaperBrush", bold: true);
		percent.MinWidth = 52.0;
		percent.TextAlignment = TextAlignment.Right;
		Grid element = Ends(track, percent, new Thickness(0.0, 12.0, 0.0, 0.0));
		TextBlock amount = Line("", 12.5, "PaperBrush");
		TextBlock left2 = Line("", 12.5, "MutedBrush");
		Grid element2 = Ends(amount, left2, new Thickness(0.0, 8.0, 0.0, 0.0));
		TextBlock speedName = Line("", 12.0, "MutedBrush");
		TextBlock speed = Line("", 13.0, "AccentBrush", bold: true);
		Grid element3 = Ends(speedName, speed, new Thickness(0.0, 12.0, 0.0, 0.0));
		System.Windows.Shapes.Path area = new System.Windows.Shapes.Path
		{
			Opacity = 0.18,
			Stretch = Stretch.None
		};
		area.SetResourceReference(Shape.FillProperty, "AccentBrush");
		System.Windows.Shapes.Path curve = new System.Windows.Shapes.Path
		{
			StrokeThickness = 1.8,
			StrokeLineJoin = PenLineJoin.Round,
			Stretch = Stretch.None
		};
		curve.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
		Border graph = new Border
		{
			Height = 64.0,
			CornerRadius = new CornerRadius(8.0),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
			ClipToBounds = true,
			Child = new Grid
			{
				Children = 
				{
					(UIElement)area,
					(UIElement)curve
				}
			}
		};
		graph.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		TextBlock message = default;
		ref TextBlock reference = ref message;
		string brush;
		if (job.State == JobState.Failed)
		{
			brush = "DangerBrush";
		}
		else if (job.Bad.Count > 0)
		{
			brush = "AccentBrush";
		}
		else
		{
			brush = ((job.State == JobState.Finished) ? "GoodBrush" : "MutedBrush");
		}
		reference = Line("", 12.5, brush);
		message.TextWrapping = TextWrapping.Wrap;
		message.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		bool running = job.State == JobState.Running;
		if (running || !job.Verify)
		{
			stackPanel.Children.Add(element);
			stackPanel.Children.Add(element2);
		}
		if (running)
		{
			stackPanel.Children.Add(element3);
			stackPanel.Children.Add(graph);
		}
		if (!running)
		{
			stackPanel.Children.Add(message);
		}
		track.SizeChanged += (object _, SizeChangedEventArgs _) =>
		{
			Show();
		};
		Show();
		BuildJob buildJob = job;
		buildJob.Changed = (Action)Delegate.Combine(buildJob.Changed, new Action(Show));
		return border;
		IL_028f:
		Button("Resume", primary: true, () =>
		{
			RunDownload(job);
		});
		Button("Cancel", primary: false, () =>
		{
			CancelDownload(job);
		});
		goto IL_02bf;
		void Button(string text, bool primary, Action click)
		{
			Border border2 = RowAction(text, primary, click);
			border2.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
			buttons.Children.Add(border2);
		}
		void Dismiss()
		{
			_jobs.Remove(job.Build.Changelist);
			RefreshLibrary(force: true);
		}
		static Grid Ends(UIElement element4, UIElement right, Thickness margin)
		{
			Grid grid = new Grid
			{
				Margin = margin,
				ColumnDefinitions = 
				{
					new ColumnDefinition
					{
						Width = new GridLength(1.0, GridUnitType.Star)
					},
					new ColumnDefinition
					{
						Width = GridLength.Auto
					}
				}
			};
			Grid.SetColumn(right, 1);
			grid.Children.Add(element4);
			grid.Children.Add(right);
			return grid;
		}
		static TextBlock Line(string text, double size, string name, bool bold = false)
		{
			TextBlock textBlock2 = new TextBlock();
			textBlock2.Text = text;
			textBlock2.FontSize = size;
			textBlock2.FontWeight = (bold ? FontWeights.SemiBold : FontWeights.Normal);
			textBlock2.VerticalAlignment = VerticalAlignment.Center;
			textBlock2.SetResourceReference(TextBlock.ForegroundProperty, name);
			return textBlock2;
		}
		void Show()
		{
			DownloadProgress last = job.Last;
			TextBlock textBlock2 = what;
			string text;
			if (running)
			{
				text = StageName(last.Stage);
			}
			else if (job.Verify)
			{
				text = "Verify files";
			}
			else
			{
				text = ((job.State == JobState.Failed) ? "Stopped" : "Paused");
			}
			textBlock2.Text = text;
			bool flag = last.Stage == DownloadStage.Starting;
			percent.Text = ((flag && last.Total == 0L) ? "" : $"{Math.Floor(last.Percent * 10.0) / 10.0:0.#}%");
			fill.Width = track.ActualWidth * last.Percent / 100.0;
			amount.Text = ((last.Total == 0L) ? "Connecting" : (Sizes.Text(last.Done) + " / " + Sizes.Text(last.Total) + ((last.Detail.Length > 0 && !flag) ? ("  ·  " + last.Detail) : "")));
			left2.Text = (running ? last.TimeLeft : "");
			TextBlock textBlock3 = speedName;
			textBlock3.Text = last.Stage switch
			{
				DownloadStage.Extracting => "Install speed", 
				DownloadStage.Verifying => "Read speed", 
				_ => "Download speed", 
			};
			speed.Text = ((last.Speed > 0.0) ? (Sizes.Text(last.Speed) + "/s") : "");
			message.Text = job.Message;
			DrawSpeeds(job.Speeds, graph.ActualWidth, graph.Height - 2.0, area, curve);
		}
	}

	private static void DrawSpeeds(List<double> speeds, double width, double height, System.Windows.Shapes.Path area, System.Windows.Shapes.Path curve)
	{
		if (speeds.Count < 2 || width < 10.0)
		{
			Geometry data = (curve.Data = null);
			area.Data = data;
			return;
		}
		double top = speeds.Max() * 1.15;
		double step = width / 119.0;
		double start = width - (double)(speeds.Count - 1) * step;
		area.Data = Draw(filled: true);
		curve.Data = Draw(filled: false);
		Point At(int i)
		{
			return new Point(start + (double)i * step, height - 3.0 - speeds[i] / top * (height - 8.0));
		}
		StreamGeometry Draw(bool filled)
		{
			StreamGeometry streamGeometry = new StreamGeometry();
			using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
			{
				streamGeometryContext.BeginFigure(filled ? new Point(start, height) : At(0), filled, filled);
				if (filled)
				{
					streamGeometryContext.LineTo(At(0), isStroked: false, isSmoothJoin: false);
				}
				for (int i = 1; i < speeds.Count; i++)
				{
					streamGeometryContext.LineTo(At(i), !filled, isSmoothJoin: true);
				}
				if (filled)
				{
					streamGeometryContext.LineTo(new Point(width, height), isStroked: false, isSmoothJoin: false);
				}
			}
			streamGeometry.Freeze();
			return streamGeometry;
		}
	}

	private void StartEventMenu()
	{
		StopEventMenu();
		_hostControlsReset = false;
		_menuEvents = null;
		_menuEventsAt = DateTime.MinValue;
		_eventMenuTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(200L)
		};
		_eventMenuTimer.Tick += async (object? _, EventArgs _) =>
		{
			if (!_eventMenuBusy)
			{
				GameLink link = _link;
				if (link != null && link.HasEventMenu)
				{
					_eventMenuBusy = true;
					try
					{
						await TickEventMenuAsync(link);
					}
					catch (Exception ex) when (ex is ObjectDisposedException)
					{
					}
					catch (Exception ex2)
					{
						Log.Write("event menu: " + ex2.Message);
					}
					finally
					{
						_eventMenuBusy = false;
					}
				}
			}
		};
		_eventMenuTimer.Start();
	}

	private void StopEventMenu()
	{
		_eventMenuTimer?.Stop();
		_eventMenuTimer = null;
	}

	private async Task TickEventMenuAsync(GameLink link)
	{
		if (_settings.FriendAddress.Length > 0)
		{
			if (!_hostControlsReset)
			{
				_hostControlsReset = true;
				link.SetEventMenu(on: false, BindKeys.Code(_settings.EventMenuKey), stormHeld: false, peaceful: false, null, 0, "");
			}
			return;
		}
		bool wanted = EventMenuWanted;
		if (!_hostControlsReset)
		{
			_hostControls = await EventsApi.SetHostControlsAsync(new JsonObject
			{
				["reset"] = true,
				["menu"] = wanted
			});
			if (_settings.MatchHour >= 0 && _settings.MatchHour <= 23)
			{
				_hostControls = await EventsApi.SetHostControlsAsync(new JsonObject { ["hour"] = _settings.MatchHour });
			}
			_hostControlsReset = true;
		}
		if (wanted)
		{
			BuildInfo build = _build;
			if ((object)build != null && (DateTime.UtcNow - _menuEventsAt).TotalSeconds > 5.0)
			{
				_menuEventsAt = DateTime.UtcNow;
				_menuEvents = await EventsApi.ReadAsync(build.Changelist);
				_hostControls = await EventsApi.SetHostControlsAsync(new JsonObject { ["menu"] = true });
			}
		}
		if (_link != link)
		{
			return;
		}
		bool flag = wanted;
		uint key = BindKeys.Code(_settings.EventMenuKey);
		bool stormPaused = _hostControls.StormPaused;
		bool botsPeaceful = _hostControls.BotsPeaceful;
		int? hour = _hostControls.Hour;
		double? speed = _hostControls.Speed;
		int pace = (speed.HasValue ? ((speed.GetValueOrDefault() == 0.0) ? 1 : 2) : 0);
		link.SetEventMenu(flag, key, stormPaused, botsPeaceful, hour, pace, wanted ? EventLines() : "");
		if (!wanted)
		{
			return;
		}
		string command = link.TakeEventCommand();
		if (command != null)
		{
			string text;
			try
			{
				text = await RunEventCommandAsync(command);
			}
			catch (Exception ex)
			{
				Log.Write("event menu: " + command + ": " + ex.Message);
				text = "!That didn't work: " + ex.Message;
			}
			if (_link == link)
			{
				link.EventNote(text);
			}
		}
	}

	private string EventLines()
	{
		List<string> list = new List<string>();
		foreach (EventsApi.GameEvent item in _menuEvents?.Events ?? Array.Empty<EventsApi.GameEvent>())
		{
			LiveEvents.LiveEvent liveEvent = LiveEvents.All.FirstOrDefault((LiveEvents.LiveEvent e) => e.Id == item.Id);
			if ((object)liveEvent == null)
			{
				continue;
			}
			BuildInfo build = _build;
			if ((object)build != null && build.Changelist >= liveEvent.From && build.Changelist <= liveEvent.To)
			{
				string text = (_menuEvents.EventsOn ? Friendly(item.Text) : "Seasonal events are switched off. Starting it switches them on.");
				if (text.Length > 150)
				{
					text = text.Substring(0, 147) + "...";
				}
				list.Add($"{liveEvent.Id}|{Plain(liveEvent.Name)}|{Plain(text)}|{(liveEvent.Own ? 1 : 0)}");
			}
		}
		return string.Join('\n', list);
		static string Plain(string text2)
		{
			return text2.Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ');
		}
	}

	private async Task<string> RunEventCommandAsync(string command)
	{
		string[] array = command.Split(' ', 2);
		string text = array[0];
		string text2 = ((array.Length > 1) ? array[1] : "");
		string value = text2;
		string what = text;
		BuildInfo build = _build;
		if ((object)build == null)
		{
			return "!No version is picked.";
		}
		bool flag;
		switch (what)
		{
		case "now":
		case "soon":
		case "back":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			LiveEvents.LiveEvent live = LiveEvents.Of(build.Changelist).FirstOrDefault((LiveEvents.LiveEvent e) => e.Id == value);
			if ((object)live == null)
			{
				return "!This version doesn't have that event.";
			}
			EventsApi.BuildEvents? menuEvents = _menuEvents;
			if ((object)menuEvents != null && !menuEvents.EventsOn && what != "back")
			{
				await EventsApi.SwitchAsync(build.Changelist, on: true);
			}
			EventsApi.BuildEvents? menuEvents2 = _menuEvents;
			object obj;
			if ((object)menuEvents2 == null)
			{
				obj = null;
			}
			else
			{
				EventsApi.GameEvent? gameEvent = menuEvents2.Events.FirstOrDefault((EventsApi.GameEvent e) => e.Id == live.Id);
				obj = (((object)gameEvent != null) ? gameEvent.Modes.Select(((string Id, string Label) m) => m.Id).ToArray() : null);
			}
			if (obj == null)
			{
				obj = Array.Empty<string>();
			}
			string[] array2 = (string[])obj;
			text2 = what;
			EventsApi.BuildEvents menuEvents3;
			if (text2 == "now")
			{
				menuEvents3 = await EventsApi.SetAsync(build.Changelist, live.Id, "now");
			}
			else
			{
				menuEvents3 = ((!(text2 == "soon")) ? (await EventsApi.SetAsync(build.Changelist, live.Id, array2.Contains("before") ? "before" : "off")) : (await EventsApi.SetAsync(build.Changelist, live.Id, "custom", DateTime.Now.AddMinutes(5.0))));
			}
			_menuEvents = menuEvents3;
			_events = _menuEvents;
			_menuEventsAt = DateTime.UtcNow;
			text = what;
			string result;
			if (text == "now")
			{
				result = (live.Own ? (live.Name + " starts in a few minutes. Go back to the lobby and press Play.") : (live.Name + " is starting."));
			}
			else if (text == "soon")
			{
				result = (live.Own ? $"{live.Name} starts at {DateTime.Now.AddMinutes(5.0):h:mm tt}. Go back to the lobby and press Play." : $"{live.Name} starts at {DateTime.Now.AddMinutes(5.0):h:mm tt}.");
			}
			else
			{
				result = live.Name + " is put back. A new match starts without it.";
			}
			return result;
		}
		JsonObject jsonObject = new JsonObject();
		string note;
		switch (what)
		{
		case "storm":
			jsonObject["stormPaused"] = value == "1";
			note = ((value == "1") ? "The storm stays where it is." : "The storm moves again.");
			break;
		case "bots":
			jsonObject["botsPeaceful"] = value == "1";
			note = ((value == "1") ? "Bots don't fight now. This match pays no V-Bucks." : "Bots fight again.");
			break;
		case "hour":
		{
			if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var result2) && result2 >= 0 && result2 <= 23)
			{
				jsonObject["hour"] = result2;
				_settings.MatchHour = result2;
				SaveSettingsQuietly();
				RefreshModCards();
				note = $"It's {result2}:00 on the island.";
				break;
			}
			goto default;
		}
		case "speed":
			switch (value)
			{
			case "0":
			case "1":
			case "2":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				JsonObject jsonObject2 = jsonObject;
				text = value;
				JsonNode value2;
				if (text == "1")
				{
					value2 = 0;
				}
				else
				{
					value2 = ((!(text == "2")) ? null : ((JsonNode)6));
				}
				jsonObject2["speed"] = value2;
				string text3 = value;
				if (text3 == "1")
				{
					text = "The sun stands still.";
				}
				else
				{
					text = ((!(text3 == "2")) ? "The day goes at its own pace." : "The day goes by fast.");
				}
				note = text;
				break;
			}
			goto default;
		default:
			return "";
		}
		_hostControls = await EventsApi.SetHostControlsAsync(jsonObject);
		return note;
	}

	private Border LivePill(string name)
	{
		Border border = new Border();
		border.CornerRadius = new CornerRadius(5.0);
		border.Padding = new Thickness(7.0, 3.0, 7.0, 3.0);
		border.HorizontalAlignment = HorizontalAlignment.Left;
		border.VerticalAlignment = VerticalAlignment.Bottom;
		border.ToolTip = name + ": start it with " + EventMenuKeyLabel + " in your match";
		border.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
		TextBlock textBlock = new TextBlock
		{
			Text = "LIVE EVENT",
			FontSize = 10.0,
			FontWeight = FontWeights.Bold
		};
		textBlock.SetResourceReference(TextBlock.ForegroundProperty, "AccentInkBrush");
		border.Child = textBlock;
		return border;
	}

	private void SayLiveEvent()
	{
		BuildInfo build = _build;
		if ((object)build != null)
		{
			string text = LiveEvents.NameOf(build.Changelist);
			if (text != null)
			{
				ShowToast(EventMenuWanted ? $"This version has a live event: {text}. Press {EventMenuKeyLabel} in your match to start it." : ("This version has a live event: " + text + "."));
			}
		}
	}

	private FrameworkElement EventMenuRow()
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		ComboBox comboBox = Picker(new _003C_003Ez__ReadOnlyArray<(string, string)>(new (string, string)[3]
		{
			("events", "Event versions"),
			("always", "Every version"),
			("off", "Never")
		}), _settings.EventMenu, (string id) =>
		{
			_settings.EventMenu = id;
			SaveSettingsQuietly();
			RefreshModCards();
		});
		comboBox.VerticalAlignment = VerticalAlignment.Center;
		Button button = BindButton(_settings.EventMenuKey, (string name) =>
		{
			_settings.EventMenuKey = name;
			SaveSettingsQuietly();
			ShowToast("Event Menu key: " + BindKeys.Label(name) + ". Works right away, even in a running game.");
		});
		button.Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
		stackPanel.Children.Add(comboBox);
		stackPanel.Children.Add(button);
		return Row("Event Menu", "Press the key in a match you host and the Event Menu opens over the game: start this version's live event now or in 5 minutes, hold the storm, tell the bots not to fight, and set the time of day. Friends in your match see all of it, but only you have the menu. A match whose bots were told not to fight pays no V-Bucks.", stackPanel, "Event Menu", "Start live events from inside your match.");
	}

	private FrameworkElement MatchTimeRow()
	{
		StackPanel choices = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		Add("Auto", -1);
		Add("8 AM", 8);
		Add("Noon", 12);
		Add("6 PM", 18);
		Add("Midnight", 0);
		return Row("Time of day", "One click sets the island's time of day in a match you host. Versions that can refresh it live change right away; others use it in your next match. Storm hold and historical event dates are separate controls.", choices, "Island time", "Real server time of day · no build or clock tricks");
		void Add(string label, int hour)
		{
			Button button = MakeButton(label, null);
			button.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			button.Click += async (object _, RoutedEventArgs _) => await SetMatchHourAsync(hour);
			choices.Children.Add(button);
		}
	}

	private async Task SetMatchHourAsync(int hour)
	{
		if (_settings.FriendAddress.Length > 0)
		{
			ShowToast("Island time can only be set for a match you host. Leave the friend's game first.");
			return;
		}
		if (hour < -1 || hour > 23)
		{
			return;
		}
		_settings.MatchHour = hour;
		SaveSettingsQuietly();
		RefreshModCards();
		try
		{
			JsonObject change = new JsonObject();
			if (hour < 0)
			{
				change["hour"] = null;
			}
			else
			{
				change["hour"] = hour;
			}
			_hostControls = await EventsApi.SetHostControlsAsync(change);
			ShowToast(hour < 0 ? "Island time follows the game again. It applies in your next match." : $"Island time: {hour:00}:00. Live where supported, otherwise in your next match.");
		}
		catch (Exception ex)
		{
			Log.Write("island time: " + ex.Message);
			ShowToast("Saved for your next match, but the running game couldn't be updated: " + ex.Message);
		}
	}

	private string ArtOf(EventsApi.GameEvent item)
	{
		(Regex, string)[] eventArt = EventArt;
		for (int i = 0; i < eventArt.Length; i++)
		{
			var (regex, text) = eventArt[i];
			if (regex.IsMatch(item.Id) || regex.IsMatch(item.Name))
			{
				return "Mods/" + text + ".jpg";
			}
		}
		return "Mods/ev_island.jpg";
	}

	private async Task LoadEventsAsync()
	{
		BuildInfo build = _build;
		if ((object)build == null)
		{
			_events = null;
			ShowModCategory(_modCategory);
			return;
		}
		_eventsLoading = _events?.Build != build.Changelist;
		_eventsProblem = null;
		if (_eventsLoading)
		{
			_events = null;
			ShowModCategory(_modCategory);
		}
		try
		{
			if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(20L))))
			{
				throw new InvalidOperationException("the backend is still starting");
			}
			_events = await EventsApi.ReadAsync(build.Changelist);
		}
		catch (Exception ex)
		{
			Log.Write("events: " + ex.Message);
			_eventsProblem = "Couldn't read the events: " + ex.Message + ". Open this page again to retry.";
		}
		_eventsLoading = false;
		ShowModCategory(_modCategory);
	}

	private int ShowEvents(StackPanel list, bool alone, Func<string, string, bool> matches)
	{
		string text = _build?.Version;
		if (text == null || _events == null)
		{
			if (!alone)
			{
				return 0;
			}
			list.Children.Add(ModTitle("Events"));
			string text2;
			if (text == null)
			{
				text2 = "Pick a RewyndFN version in your Library first. Its events show up here.";
			}
			else
			{
				text2 = (_eventsLoading ? "Reading the events…" : (_eventsProblem ?? "No events for this version."));
			}
			Note(text2);
			return 1;
		}
		List<UIElement> list2 = new List<UIElement>();
		if (_events.ShopDays.Count > 0 && matches("Item shop of any day", "Relive a real shop: pick the day."))
		{
			(Border View, Border Pill, TextBlock PillText) tuple = PictureCard("Item shop of any day", "Relive a real shop: pick the day.", "Mods/ev_shop.jpg", null, OpenShopDays);
			Border item = tuple.View;
			Border item2 = tuple.Pill;
			TextBlock item3 = tuple.PillText;
			string pickedDay = _events.PickedDay;
			if (pickedDay != null)
			{
				item3.Text = Day(pickedDay, "MMM d").ToUpperInvariant();
				item2.Visibility = Visibility.Visible;
				item.SetResourceReference(Border.BorderBrushProperty, "GoodBrush");
			}
			list2.Add(item);
		}
		foreach (EventsApi.GameEvent item4 in from e in _events.Events
			orderby e.Name.Contains("Save the World", StringComparison.Ordinal), e.Modes.Count == 0, e.Id.StartsWith("block", StringComparison.Ordinal)
			select e)
		{
			string text3 = ((item4.About.Length > 0) ? item4.About : item4.Text);
			if (matches(item4.Name, text3))
			{
				var (border, border2, textBlock) = PictureCard(EventTitle(item4.Name), text3, ArtOf(item4), null, () =>
				{
					OpenEvent(item4.Id);
				});
				if (_events.EventsOn && item4.Tone == "on")
				{
					textBlock.Text = "ON NOW";
					border2.Visibility = Visibility.Visible;
					border.SetResourceReference(Border.BorderBrushProperty, "GoodBrush");
				}
				else if (_events.EventsOn && item4.Tone == "scheduled")
				{
					textBlock.Text = "SOON";
					border2.Visibility = Visibility.Visible;
					border2.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
				}
				border.ToolTip = item4.Name;
				list2.Add(border);
			}
		}
		if (list2.Count == 0)
		{
			return 0;
		}
		list.Children.Add(ModTitle("Season time & events of " + text));
		if (alone)
		{
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0),
				LastChildFill = true
			};
			CheckBox all = new CheckBox
			{
				IsChecked = _events.EventsOn,
				VerticalAlignment = VerticalAlignment.Center
			};
			AutomationProperties.SetName(all, "Seasonal events");
			all.Click += (object _, RoutedEventArgs _) =>
			{
				ChangeEvents((int build) => EventsApi.SwitchAsync(build, all.IsChecked == true), (all.IsChecked == true) ? "Seasonal events are on." : "Seasonal events are off in every season.");
			};
			DockPanel.SetDock(all, Dock.Right);
			dockPanel.Children.Add(all);
			dockPanel.Children.Add(Muted("What this version had back then. Start an event now, let its days come one by one, or follow Epic's own dates. Limited-time modes, like the Infinity Gauntlet on 4.1, are in the game's own mode list. Another season's events show up when you pick its version in the Library.", new Thickness(2.0, 0.0, 20.0, 0.0)));
			list.Children.Add(dockPanel);
		}
		bool flag = (_modSearch?.Text.Trim().Length ?? 0) > 0;
		UIElementCollection children = list.Children;
		IEnumerable<UIElement> cards;
		if (!(alone | flag))
		{
			cards = list2.Take(6);
		}
		else
		{
			IEnumerable<UIElement> enumerable = list2;
			cards = enumerable;
		}
		children.Add(CardGrid(cards));
		if (!alone && !flag && list2.Count > 6)
		{
			Button button = MakeButton($"See all {list2.Count} events", null);
			button.HorizontalAlignment = HorizontalAlignment.Left;
			button.Margin = new Thickness(0.0, 6.0, 0.0, 4.0);
			button.Click += (object _, RoutedEventArgs _) =>
			{
				ShowModCategory("Events");
				_modScroll?.ScrollToTop();
			};
			list.Children.Add(button);
		}
		return list2.Count;
		void Note(string text4)
		{
			list.Children.Add(Muted(text4, new Thickness(2.0, 0.0, 0.0, 10.0)));
		}
	}

	private static string EventTitle(string name)
	{
		return Regex.Replace(name, "\\s*\\((?:Battle Royale|Save the World)\\)$", "");
	}

	private static string Day(string date, string format)
	{
		if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
		{
			return date;
		}
		return result.ToString(format, CultureInfo.InvariantCulture);
	}

	private async void ChangeEvents(Func<int, Task<EventsApi.BuildEvents>> change, string done, string? reopen = null)
	{
		BuildInfo build = _build;
		if ((object)build == null)
		{
			return;
		}
		try
		{
			_events = await change(build.Changelist);
			ShowToast(done);
		}
		catch (Exception ex)
		{
			Log.Write("events: " + ex.Message);
			ShowToast("Couldn't change it: " + ex.Message);
		}
		ShowModCategory(_modCategory);
		if (reopen != null)
		{
			Grid? modDrawerLayer = _modDrawerLayer;
			if (modDrawerLayer != null && modDrawerLayer.Visibility == Visibility.Visible)
			{
				OpenEvent(reopen);
			}
		}
	}

	private static string Friendly(string text)
	{
		return Regex.Replace(text, "\\d{4}-\\d{2}-\\d{2}T[\\d:.]+Z", (Match at) => (!DateTime.TryParse(at.Value, null, DateTimeStyles.RoundtripKind, out var result)) ? at.Value : result.ToLocalTime().ToString("MMM d, h:mm tt", CultureInfo.InvariantCulture));
	}

	private void OpenEvent(string id)
	{
		EventsApi.GameEvent item = _events?.Events.FirstOrDefault((EventsApi.GameEvent e) => e.Id == id);
		if ((object)item == null)
		{
			return;
		}
		CloseModDrawer(now: true);
		FillDrawer(item.Name, item.About, ArtOf(item));
		StackPanel modDrawerBody = _modDrawerBody;
		TextBlock textBlock = new TextBlock
		{
			Text = ((!_events.EventsOn) ? "Seasonal events are switched off." : Friendly(item.Text)),
			FontSize = 13.5,
			FontWeight = FontWeights.SemiBold,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(28.0, 0.0, 28.0, 16.0)
		};
		textBlock.SetResourceReference(TextBlock.ForegroundProperty, (item.Tone == "on") ? "GoodBrush" : "MutedBrush");
		modDrawerBody.Children.Add(textBlock);
		StackPanel choices = new StackPanel
		{
			Margin = new Thickness(28.0, 0.0, 28.0, 10.0)
		};
		if (item.Modes.Count == 0)
		{
			modDrawerBody.Children.Add(Muted("This one runs by itself whenever you play this version.", new Thickness(28.0, 0.0, 28.0, 14.0)));
		}
		DateTime? startAt = item.StartAt;
		TimeSpan? timeSpan;
		if (startAt.HasValue)
		{
			DateTime valueOrDefault = startAt.GetValueOrDefault();
			startAt = item.EndAt;
			if (startAt.HasValue)
			{
				DateTime valueOrDefault2 = startAt.GetValueOrDefault();
				if (valueOrDefault2 > valueOrDefault)
				{
					timeSpan = valueOrDefault2 - valueOrDefault;
					goto IL_0229;
				}
			}
		}
		timeSpan = null;
		goto IL_0229;
		IL_0229:
		TimeSpan? length = timeSpan;
		if (item.Now)
		{
			Choice("Start it now", item.Span ? "At Epic's pace: a day is a day, so something new unlocks when it did back then." : "It begins in your next lobby or match.", picked: false, () =>
			{
				ChangeEvents((int build) => EventsApi.SetAsync(build, item.Id, "now"), item.Name + " starts now.", item.Id);
			});
			if (item.Span)
			{
				TimeSpan? timeSpan2 = length;
				TimeSpan timeSpan3 = TimeSpan.FromDays(1.5);
				if (timeSpan2.HasValue && timeSpan2.GetValueOrDefault() > timeSpan3 && item.Mode == "dates")
				{
					Pace("Start it now, a day every hour", "Fourteen days in an evening or two.", 24.0);
					Pace("Start it now, a day every 5 minutes", "The whole event in one sitting.", 288.0);
				}
			}
		}
		foreach (var mode2 in item.Modes)
		{
			var (mode, label) = mode2;
			if (mode == "custom")
			{
				continue;
			}
			string text = mode;
			string text2;
			if (text == "off")
			{
				text2 = "Not in your lobby or your matches.";
			}
			else
			{
				text2 = ((!(text == "dates")) ? "" : "Comes and goes on the days it had in its season, on RewyndFN's replay of it.");
			}
			string note = text2;
			string label2;
			if (mode == "dates")
			{
				label2 = "Epic's dates";
			}
			else
			{
				label2 = ((mode == "off") ? "Off" : label);
			}
			Choice(label2, note, item.Mode == mode, () =>
			{
				ChangeEvents((int build) => EventsApi.SetAsync(build, item.Id, mode), item.Name + ": " + ((mode == "off") ? "off" : label) + ".", item.Id);
			});
		}
		void Choice(string text3, string text4, bool picked, Action pick)
		{
				StackPanel stackPanel = new StackPanel
				{
					Children = { (UIElement)new TextBlock
					{
						Text = text3,
						FontSize = 14.5,
						FontWeight = FontWeights.Bold,
						Foreground = Theme("PaperBrush")
					} }
				};
				if (text4.Length > 0)
				{
					stackPanel.Children.Add(Muted(text4, new Thickness(0.0, 3.0, 0.0, 0.0)));
				}
				Border border = new Border
				{
					Child = stackPanel,
					Padding = new Thickness(16.0, 12.0, 16.0, 13.0),
					Margin = new Thickness(0.0, 0.0, 0.0, 8.0),
					CornerRadius = new CornerRadius(11.0),
					BorderThickness = new Thickness(1.5),
					Cursor = Cursors.Hand,
					Focusable = true,
					Background = Theme("GlassBrush")
				};
				AutomationProperties.SetName(border, text3);
				border.SetResourceReference(Border.BorderBrushProperty, picked ? "AccentBrush" : "LineBrush");
				border.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
				{
					pick();
				};
				border.KeyDown += (object _, KeyEventArgs e) =>
				{
					Key key = e.Key;
					if ((key == Key.Return || key == Key.Space) ? true : false)
					{
						pick();
						e.Handled = true;
					}
				};
			choices.Children.Add(border);
		}
		if (item.Span && item.Mode == "custom")
		{
			choices.Children.Add(Muted("For another pace, pick Epic's dates first.", new Thickness(2.0, 4.0, 0.0, 0.0)));
		}
		modDrawerBody.Children.Add(choices);
		modDrawerBody.Children.Add(Muted("If RewyndFN is open, go back to the lobby or restart it to see the change.", new Thickness(28.0, 6.0, 28.0, 28.0)));
		ShowDrawer();
		void Pace(string label3, string note2, double times)
		{
			if (length.HasValue)
			{
				TimeSpan real = length.GetValueOrDefault();
				Choice(label3, note2, picked: false, () =>
				{
					ChangeEvents((int build) => EventsApi.SetAsync(build, item.Id, "custom", DateTime.Now, DateTime.Now + real / times), item.Name + " starts now.", item.Id);
				});
			}
		}
	}

	private void OpenShopDays()
	{
		EventsApi.BuildEvents events = _events;
		if ((object)events == null)
		{
			return;
		}
		CloseModDrawer(now: true);
		FillDrawer("Item shop of any day", $"The real shops of Season {events.ShopSeason}, day by day. Pick one and your shop stays on it until you let it move on.", "Mods/ev_shop.jpg");
		StackPanel? modDrawerBody = _modDrawerBody;
		Button button = MakeButton((events.PickedDay == null) ? "The shop moves on by itself" : "Let the shop move on by itself", (object _, RoutedEventArgs _) =>
		{
			ChangeEvents((int build) => EventsApi.PickShopDayAsync(build, null), "The shop moves on by itself again.");
			CloseModDrawer();
		});
		button.IsEnabled = events.PickedDay != null;
		button.HorizontalAlignment = HorizontalAlignment.Left;
		button.Margin = new Thickness(28.0, 0.0, 28.0, 14.0);
		modDrawerBody.Children.Add(button);
		TextBox search = new TextBox
		{
			Height = 38.0,
			Margin = new Thickness(28.0, 0.0, 28.0, 12.0),
			Padding = new Thickness(12.0, 0.0, 12.0, 0.0),
			VerticalContentAlignment = VerticalAlignment.Center
		};
		AutomationProperties.SetName(search, "Find a skin or a date");
		modDrawerBody.Children.Add(Muted("Find a skin or a date", new Thickness(28.0, 0.0, 28.0, 5.0)));
		modDrawerBody.Children.Add(search);
		StackPanel list = new StackPanel
		{
			Margin = new Thickness(28.0, 0.0, 28.0, 28.0)
		};
		modDrawerBody.Children.Add(list);
		search.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			Fill();
		};
		Fill();
		ShowDrawer();
		void Fill()
		{
			list.Children.Clear();
			string text = search.Text.Trim();
			foreach (EventsApi.ShopDay day in events.ShopDays)
			{
				string text2 = Day(day.Date, "dddd, MMMM d, yyyy");
				string text3 = string.Join(", ", day.Featured);
				if (text.Length <= 0 || text2.Contains(text, StringComparison.OrdinalIgnoreCase) || text3.Contains(text, StringComparison.OrdinalIgnoreCase))
				{
					StackPanel stackPanel = new StackPanel
					{
						Children = { (UIElement)new TextBlock
						{
							Text = text2,
							FontSize = 14.0,
							FontWeight = FontWeights.Bold,
							Foreground = Theme("PaperBrush")
						} }
					};
					if (text3.Length > 0)
					{
						stackPanel.Children.Add(Muted(text3, new Thickness(0.0, 3.0, 0.0, 0.0)));
					}
					Border border = new Border
					{
						Child = stackPanel,
						Padding = new Thickness(14.0, 10.0, 14.0, 11.0),
						Margin = new Thickness(0.0, 0.0, 0.0, 6.0),
						CornerRadius = new CornerRadius(10.0),
						BorderThickness = new Thickness(1.5),
						Cursor = Cursors.Hand,
						Background = Theme("GlassBrush")
					};
					border.SetResourceReference(Border.BorderBrushProperty, (day.Date == events.PickedDay) ? "AccentBrush" : "LineBrush");
					border.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
					{
						ChangeEvents((int build) => EventsApi.PickShopDayAsync(build, day.Date), "Your item shop is " + Day(day.Date, "MMMM d, yyyy") + "'s. Open the shop again in the game to see it.");
						CloseModDrawer();
					};
					list.Children.Add(border);
				}
			}
			if (list.Children.Count == 0)
			{
				list.Children.Add(Muted("No day has that.", new Thickness(0.0, 6.0, 0.0, 0.0)));
			}
		}
	}

	private void UpdateFreeVbucks()
	{
		bool vbucksAllowed = VbucksAllowed;
		Visibility visibility = ((!vbucksAllowed) ? Visibility.Collapsed : Visibility.Visible);
		if (NavVbucks.Visibility != visibility)
		{
			NavVbucks.Visibility = visibility;
			ShowStoreTabs();
		}
		if (!vbucksAllowed)
		{
			_freeStoreTimer?.Stop();
			if (NavVbucks.IsChecked == true)
			{
				NavHome.IsChecked = true;
			}
			return;
		}
		if (_freeStoreTimer == null)
		{
			_freeStoreTimer = new DispatcherTimer
			{
				Interval = TimeSpan.FromMinutes(10L)
			};
			_freeStoreTimer.Tick += (object? _, EventArgs _) =>
			{
				GameSession client2 = _client;
				if (client2 != null)
				{
					Process process2 = client2.Process;
					if (process2 != null && !process2.HasExited)
					{
						OpenFreeStoreAsync();
					}
				}
			};
			Closed += (object? _, EventArgs _) =>
			{
				_freeStoreTimer.Stop();
			};
		}
		if (_freeStoreTimer.IsEnabled)
		{
			return;
		}
		_freeStoreTimer.Start();
		GameSession client = _client;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null && !process.HasExited)
			{
				OpenFreeStoreAsync();
			}
		}
	}

	private async Task RepairBrowserAsync(string root)
	{
		if (BrowserFiles.Missing(root))
		{
			string[] others = _settings.Library.Select((LibraryBuild entry) => entry.Root).ToArray();
			if (!(await Task.Run(() => BrowserFiles.Repair(root, others))))
			{
				Log.Write("game browser: files are missing in " + root + " and no other build has them");
				ShowToast("This build is missing files for the Store's checkout, so V-Bucks packs won't open in the game. Get V-Bucks in the launcher instead.");
			}
		}
	}

	private async Task OpenFreeStoreAsync()
	{
		BuildInfo build = _build;
		if (((object)build != null && BrowserFiles.Missing(build.Root)) || _openingStore || !VbucksAllowed || _settings.FriendAddress.Length > 0 || _settings.PlayerName.Length == 0)
		{
			return;
		}
		_openingStore = true;
		try
		{
			bool flag = !(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(60L)));
			if (!flag)
			{
				flag = await AccountRename.SyncAsync(_settings, BackendService.Port) != null;
			}
			if (flag)
			{
				return;
			}
			LocalTrustStatus localTrustStatus = await CheckoutTrustAsync(_build);
			if ((object)localTrustStatus == null || localTrustStatus.State == LocalTrustState.Trusted)
			{
				LauncherAccess.Grant item = (await LauncherAccess.RequestAsync()).Item1;
				if ((object)item != null)
				{
					await PlayerApi.OpenFreeStoreAsync(_settings.PlayerName, item.Token);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("free store: " + ex.Message);
		}
		finally
		{
			_openingStore = false;
		}
	}

	private async Task OpenFreeVbucksAsync()
	{
		FreeVbucksHost.Children.Clear();
		if (!VbucksAllowed)
		{
			UpdateFreeVbucks();
			return;
		}
		StackPanel stackPanel = (_freePage = new StackPanel());
		FreeVbucksHost.Children.Add(stackPanel);
		if (!_freeFits)
		{
			_freeFits = true;
			PageVbucks.SizeChanged += (object _, SizeChangedEventArgs _) =>
			{
				FitFreeVbucks();
			};
		}
		_freeHalves = null;
		FitFreeVbucks();
		DockPanel dockPanel = new DockPanel();
		_freeMoney = Words("", 24.0, FontWeights.Bold);
		DockPanel.SetDock(_freeMoney, Dock.Right);
		dockPanel.Children.Add(_freeMoney);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(Words("Free V-Bucks", 22.0, FontWeights.Bold));
		stackPanel2.Children.Add(Muted("They're free, and go to your own profile and nobody else's."));
		dockPanel.Children.Add(stackPanel2);
		stackPanel.Children.Add(dockPanel);
		if (_settings.FriendAddress.Length > 0)
		{
			stackPanel.Children.Add(Muted("You're on a friend's game. Leave theirs on Host with Friends first: these go to your own profile.", new Thickness(0.0, 18.0, 0.0, 0.0)));
			return;
		}
		UniformGrid uniformGrid = new UniformGrid
		{
			Rows = 1,
			Margin = new Thickness(-7.0, 18.0, -7.0, 12.0)
		};
		int[] freePacks = FreePacks;
		foreach (int amount in freePacks)
		{
			Button element = PackCard(amount);
			uniformGrid.Children.Add(element);
		}
		stackPanel.Children.Add(uniformGrid);
		StackPanel stackPanel3 = new StackPanel();
		stackPanel3.Children.Add(Words("Any other amount", 22.0, FontWeights.Bold));
		stackPanel3.Children.Add(Muted("From 1 to " + Bucks(999999) + " at a time.", new Thickness(0.0, 2.0, 0.0, 16.0)));
		DockPanel dockPanel2 = new DockPanel();
		TextBox box = new TextBox
		{
			MaxLength = 9,
			FontSize = 14.0,
			Height = 42.0,
			MinHeight = 0.0,
			Padding = new Thickness(12.0, 0.0, 12.0, 0.0),
			VerticalContentAlignment = VerticalAlignment.Center
		};
		AutomationProperties.SetName(box, "How many V-Bucks");
		Button button = MakeButton("Get V-Bucks", null);
		OnAccent(button, "Get V-Bucks");
		button.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
		button.Click += async (object _, RoutedEventArgs _) =>
		{
			await OwnAsync();
		};
		box.KeyDown += async (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				e.Handled = true;
				await OwnAsync();
			}
		};
		DockPanel.SetDock(button, Dock.Right);
		dockPanel2.Children.Add(button);
		dockPanel2.Children.Add(Hinted(box, "How many"));
		stackPanel3.Children.Add(dockPanel2);
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		freePacks = new int[4] { 25000, 50000, 100000, 999999 };
		for (int num = 0; num < freePacks.Length; num++)
		{
			int amount2 = freePacks[num];
			Button button2 = MakeButton(Bucks(amount2), (object _, RoutedEventArgs _) =>
			{
				box.Text = amount2.ToString("N0", CultureInfo.InvariantCulture);
				box.CaretIndex = box.Text.Length;
				box.Focus();
			});
			button2.Padding = new Thickness(14.0, 7.0, 14.0, 7.0);
			button2.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
			AutomationProperties.SetName(button2, "Put " + Bucks(amount2) + " in the box");
			wrapPanel.Children.Add(button2);
		}
		stackPanel3.Children.Add(wrapPanel);
		_freeSay = Words("", 16.0, FontWeights.Bold);
		_freeSay.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		_freeSay.TextWrapping = TextWrapping.Wrap;
		stackPanel3.Children.Add(_freeSay);
		_checkoutHost = new StackPanel
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		stackPanel3.Children.Add(_checkoutHost);
		ShowCheckoutAsync();
		_levelsHost = (MenuAllowed ? new StackPanel() : null);
		if (_levelsHost == null)
		{
			stackPanel.Children.Add(GamblePanel(stackPanel3));
			await ShowFreeMoneyAsync();
			OpenFreeStoreAsync();
			return;
		}
		_levelsHost.Children.Add(Words("Levels", 22.0, FontWeights.Bold));
		Grid grid = (_freeHalves = new Grid());
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.Children.Add(GamblePanel(stackPanel3));
		grid.Children.Add(GamblePanel(_levelsHost));
		stackPanel.Children.Add(grid);
		FitFreeVbucks();
		await ShowFreeMoneyAsync();
		OpenFreeStoreAsync();
		await LevelsAsync(null, 0);
		async Task OwnAsync()
		{
			if (int.TryParse(box.Text.Replace(",", "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result >= 1 && result <= 999999)
			{
				await GiveFreeVbucksAsync(result);
			}
			else
			{
				SayFree("Type a number from 1 to " + Bucks(999999) + ".", "DangerBrush");
			}
		}
	}

	private void FitFreeVbucks()
	{
		double num = PageVbucks.ActualWidth - 64.0;
		double actualHeight = PageVbucks.ActualHeight;
		StackPanel freePage = _freePage;
		if (freePage == null || num <= 0.0 || actualHeight <= 0.0)
		{
			return;
		}
		double num2 = Math.Round(Math.Clamp(Math.Min(num / 1000.0, (actualHeight - 90.0) / 650.0), 1.0, 1.8), 2);
		freePage.LayoutTransform = ((num2 > 1.0) ? new ScaleTransform(num2, num2) : Transform.Identity);
		Grid freeHalves = _freeHalves;
		if (freeHalves != null)
		{
			UIElementCollection children = freeHalves.Children;
			if (children != null && children.Count == 2)
			{
				bool flag = num / num2 >= 860.0;
				FrameworkElement frameworkElement = (FrameworkElement)freeHalves.Children[0];
				FrameworkElement frameworkElement2 = (FrameworkElement)freeHalves.Children[1];
				Grid.SetColumnSpan(frameworkElement, flag ? 1 : 2);
				Grid.SetColumnSpan(frameworkElement2, flag ? 1 : 2);
				Grid.SetColumn(frameworkElement2, flag ? 1 : 0);
				Grid.SetRow(frameworkElement2, (!flag) ? 1 : 0);
				frameworkElement.Margin = new Thickness(0.0, 0.0, flag ? 6 : 0, 0.0);
				frameworkElement2.Margin = new Thickness(flag ? 6 : 0, (!flag) ? 12 : 0, 0.0, 0.0);
			}
		}
	}

	private async Task LevelsAsync(string? kind, int level)
	{
		if (_settingLevel || _levelsHost == null)
		{
			return;
		}
		_settingLevel = true;
		StackPanel host = _levelsHost;
		PlayerApi.StaffLevels now = null;
		string text;
		string brush;
		try
		{
			if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(30L))))
			{
				text = "The backend is still starting. Open this page again in a moment.";
				brush = "DangerBrush";
			}
			else
			{
				string text2 = await AccountRename.SyncAsync(_settings, BackendService.Port);
				if (text2 != null)
				{
					brush = "DangerBrush";
					text = text2;
				}
				else
				{
					var (grant, denial) = await LauncherAccess.RequestAsync();
					if (grant == null)
					{
						string obj = denial?.Message ?? "Your role couldn't be checked. Try again.";
						brush = "DangerBrush";
						text = obj;
					}
					else
					{
						string text3;
						(now, text3) = await PlayerApi.LevelsAsync(_settings.PlayerName, kind, level, grant.Token);
						if (text3 == null)
						{
							string text4 = ((kind == null) ? "" : "Done. Go back to the lobby to see it.");
							brush = "GoodBrush";
							text = text4;
						}
						else
						{
							brush = "DangerBrush";
							text = text3;
						}
						if (text3 == null && kind != null)
						{
							RefreshPlayerCardAsync();
						}
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("levels: " + ex.Message);
			text = "Your levels couldn't be reached. Try again.";
			brush = "DangerBrush";
		}
		finally
		{
			_settingLevel = false;
		}
		if (host != _levelsHost)
		{
			return;
		}
		if (now != null)
		{
			host.Children.Clear();
			host.Children.Add(Words("Levels", 22.0, FontWeights.Bold));
			host.Children.Add(Muted($"The Battle Royale ones are for the season you played last: Season {now.Season}.", new Thickness(0.0, 2.0, 0.0, 10.0)));
			LevelRow(host, "Season level", $"Level {now.Level} now, up to {now.MaxLevel}", "season", now.MaxLevel);
			if (now.MaxTier > 0)
			{
				LevelRow(host, "Battle Pass", (now.Tier >= now.MaxTier) ? "Finished" : $"Tier {now.Tier} now, up to {now.MaxTier}", "pass", (now.Tier < now.MaxTier) ? now.MaxTier : 0);
			}
			LevelRow(host, "Save the World level", $"Level {now.Stw} now, up to {now.MaxStw}", "stw", now.MaxStw);
		}
		TextBlock textBlock = host.Children.OfType<TextBlock>().FirstOrDefault((TextBlock t) => object.Equals(t.Tag, "say"));
		if (textBlock != null)
		{
			host.Children.Remove(textBlock);
		}
		TextBlock textBlock2 = Words(text, 15.0, FontWeights.Bold, brush);
		textBlock2.Tag = "say";
		textBlock2.TextWrapping = TextWrapping.Wrap;
		textBlock2.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
		host.Children.Add(textBlock2);
	}

	private void LevelRow(Panel host, string title, string detail, string kind, int most)
	{
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 6.0)
		};
		TextBox box;
		if (most > 0)
		{
			StackPanel stackPanel = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center
			};
			box = new TextBox
			{
				Width = 84.0,
				Height = 42.0,
				MinHeight = 0.0,
				Padding = new Thickness(10.0, 0.0, 10.0, 0.0),
				MaxLength = 5,
				FontSize = 15.0,
				VerticalContentAlignment = VerticalAlignment.Center
			};
			AutomationProperties.SetName(box, title);
			box.KeyDown += async (object _, KeyEventArgs e) =>
			{
				if (e.Key == Key.Return)
				{
					e.Handled = true;
					await SetAsync();
				}
			};
			Button button = MakeButton("Set", async (object _, RoutedEventArgs _) =>
			{
				await SetAsync();
			});
			button.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
			button.Height = 42.0;
			AutomationProperties.SetName(button, "Set " + title);
			Button button2 = MakeButton("Max", async (object _, RoutedEventArgs _) =>
			{
				await LevelsAsync(kind, most);
			});
			button2.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
			button2.Height = 42.0;
			AutomationProperties.SetName(button2, title + ": the most there is");
			stackPanel.Children.Add(box);
			stackPanel.Children.Add(button);
			stackPanel.Children.Add(button2);
			DockPanel.SetDock(stackPanel, Dock.Right);
			dockPanel.Children.Add(stackPanel);
		}
		Image image = new Image
		{
			Width = 46.0,
			Height = 46.0,
			Margin = new Thickness(0.0, 0.0, 14.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Source = new BitmapImage(new Uri("pack://application:,,,/Assets/level-" + kind + ".png"))
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		DockPanel.SetDock(image, Dock.Left);
		dockPanel.Children.Add(image);
		StackPanel stackPanel2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel2.Children.Add(Words(title, 16.0, FontWeights.SemiBold));
		stackPanel2.Children.Add(Muted(detail));
		dockPanel.Children.Add(stackPanel2);
		host.Children.Add(dockPanel);
		async Task SetAsync()
		{
			if (int.TryParse(box.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result >= 1 && result <= most)
			{
				await LevelsAsync(kind, result);
			}
			else
			{
				ShowToast($"Type a number from 1 to {most:N0}.");
			}
		}
	}

	private void SayFree(string text, string brush)
	{
		if (_freeSay != null)
		{
			WithBucks(_freeSay, text);
			_freeSay.SetResourceReference(TextBlock.ForegroundProperty, brush);
		}
	}

	private async Task ShowFreeMoneyAsync()
	{
		_ = 1;
		try
		{
			if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(30L))))
			{
				return;
			}
			ShopClient shopClient = PlayerApi.For(_settings.PlayerName);
			if (shopClient != null)
			{
				int item = (await shopClient.CardAsync(CancellationToken.None)).Item2;
				CardVbucks.Text = $"{item:N0}";
				if (_freeMoney != null)
				{
					WithBucks(_freeMoney, "◈" + Bucks(item));
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("free V-Bucks: " + ex.Message);
		}
	}

	private async Task GiveFreeVbucksAsync(int amount, TextBlock? strip = null)
	{
		if (_givingVbucks)
		{
			return;
		}
		_givingVbucks = true;
		SayFree("Adding...", "MutedBrush");
		if (strip != null)
		{
			strip.Text = "ADDING...";
		}
		bool added = false;
		try
		{
			if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(30L))))
			{
				SayFree("The backend is still starting. Try again in a moment.", "DangerBrush");
				return;
			}
			string text = await AccountRename.SyncAsync(_settings, BackendService.Port);
			if (text != null)
			{
				SayFree(text, "DangerBrush");
				return;
			}
			var (grant, denial) = await LauncherAccess.RequestAsync();
			if (grant == null)
			{
				SayFree(denial?.Message ?? "Your sign-in couldn't be checked. Try again.", "DangerBrush");
				return;
			}
			var (num, text2) = await PlayerApi.GiveVbucksAsync(_settings.PlayerName, amount, grant.Token);
			if (text2 != null)
			{
				SayFree(text2, "DangerBrush");
				return;
			}
			SayFree("◈" + Bucks(amount) + " added.", "GoodBrush");
			added = true;
			CountMoney(num - amount, num);
			RefreshPlayerCardAsync();
		}
		catch (Exception ex)
		{
			Log.Write("free V-Bucks: " + ex.Message);
			SayFree("They couldn't be added. Try again.", "DangerBrush");
		}
		finally
		{
			_givingVbucks = false;
			if (strip != null)
			{
				strip.Text = (added ? "ADDED!" : "TRY AGAIN");
			}
		}
		if (strip != null)
		{
			await Task.Delay(1800);
			string text3 = strip.Text;
			if ((text3 == "ADDED!" || text3 == "TRY AGAIN") ? true : false)
			{
				strip.Text = "GET IT FREE";
			}
		}
	}

	private void CountMoney(int from, int to)
	{
		_counting?.Stop();
		TextBlock block = _freeMoney;
		if (block == null)
		{
			return;
		}
		if (_settings.ReducedMotion)
		{
			WithBucks(block, "◈" + Bucks(to));
			return;
		}
		int step = 0;
		DispatcherTimer dispatcherTimer = new DispatcherTimer(DispatcherPriority.Render)
		{
			Interval = TimeSpan.FromMilliseconds(30L)
		};
		DispatcherTimer dispatcherTimer2 = dispatcherTimer;
		_counting = dispatcherTimer;
		DispatcherTimer timer = dispatcherTimer2;
		timer.Tick += (object? _, EventArgs _) =>
		{
			double num = 1.0 - (double)(++step) / 22.0;
			WithBucks(block, "◈" + Bucks((step >= 22) ? to : (to - (int)((double)(to - from) * num * num * num))));
			if (step >= 22)
			{
				timer.Stop();
			}
		};
		timer.Start();
	}

	private Button PackCard(int amount)
	{
		CornerRadius cornerRadius = ((FindResource("RowCorner") is CornerRadius cornerRadius2) ? cornerRadius2 : new CornerRadius(12.0));
		double bottomLeft = Math.Max(0.0, cornerRadius.BottomLeft - 3.0);
		double bottomRight = Math.Max(0.0, cornerRadius.BottomRight - 3.0);
		Grid grid = new Grid();
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(168.0)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		ScaleTransform grow = new ScaleTransform(1.0, 1.0);
		Image image = new Image
		{
			Source = new BitmapImage(new Uri($"pack://application:,,,/Assets/pile-{amount}.png"))
		};
		int num;
		if (amount <= 2800)
		{
			num = ((amount > 1000) ? 118 : 88);
		}
		else
		{
			num = ((amount > 7500) ? 146 : 132);
		}
		image.Height = num;
		image.Margin = new Thickness(10.0, 14.0, 10.0, 0.0);
		image.VerticalAlignment = VerticalAlignment.Center;
		image.RenderTransformOrigin = new Point(0.5, 0.7);
		image.RenderTransform = grow;
		Image image2 = image;
		RenderOptions.SetBitmapScalingMode(image2, BitmapScalingMode.HighQuality);
		grid.Children.Add(image2);
		TextBlock textBlock = Words(Bucks(amount), 38.0, (FontWeight)FindResource("TitleWeight"), null, display: true);
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		textBlock.Margin = new Thickness(0.0, 2.0, 0.0, 12.0);
		textBlock.LayoutTransform = new SkewTransform(-8.0, 0.0);
		textBlock.Effect = new DropShadowEffect
		{
			Color = Color.FromRgb(7, 58, 126),
			BlurRadius = 0.0,
			ShadowDepth = 3.0,
			Direction = 270.0,
			Opacity = 1.0
		};
		Grid.SetRow(textBlock, 1);
		grid.Children.Add(textBlock);
		TextBlock words = Words("GET IT FREE", 17.0, (FontWeight)FindResource("TitleWeight"), null, display: true);
		words.Foreground = Ink(10, 28, 74);
		words.HorizontalAlignment = HorizontalAlignment.Center;
		Border element = new Border
		{
			Child = words,
			Padding = new Thickness(8.0, 10.0, 8.0, 10.0),
			Background = Ink(byte.MaxValue, 238, 42),
			CornerRadius = new CornerRadius(0.0, 0.0, bottomRight, bottomLeft)
		};
		Grid.SetRow(element, 2);
		grid.Children.Add(element);
		RadialGradientBrush radialGradientBrush = new RadialGradientBrush
		{
			Center = new Point(0.5, 0.36),
			GradientOrigin = new Point(0.5, 0.36),
			RadiusX = 0.85,
			RadiusY = 0.75
		};
		radialGradientBrush.GradientStops.Add(new GradientStop(Color.FromRgb(63, 198, byte.MaxValue), 0.0));
		radialGradientBrush.GradientStops.Add(new GradientStop(Color.FromRgb(20, 134, 228), 0.5));
		radialGradientBrush.GradientStops.Add(new GradientStop(Color.FromRgb(11, 79, 174), 1.0));
		radialGradientBrush.Freeze();
		Brush quiet = Ink(47, 169, 242);
		Brush lit = Brushes.White;
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, cornerRadius);
		frameworkElementFactory.SetValue(Border.BorderThicknessProperty, new Thickness(3.0));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
		frameworkElementFactory.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
		controlTemplate.VisualTree = frameworkElementFactory;
		Button card = new Button
		{
			Template = controlTemplate,
			Content = grid,
			Background = radialGradientBrush,
			BorderBrush = quiet,
			Margin = new Thickness(7.0),
			FocusVisualStyle = null,
			HorizontalAlignment = HorizontalAlignment.Stretch,
			Cursor = Cursors.Hand
		};
		card.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Light();
		};
		card.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Light();
		};
		card.IsKeyboardFocusedChanged += (object _, DependencyPropertyChangedEventArgs _) =>
		{
			Light();
		};
		card.Click += async (object _, RoutedEventArgs _) =>
		{
			await GiveFreeVbucksAsync(amount, words);
		};
		AutomationProperties.SetName(card, "Get " + Bucks(amount) + " free V-Bucks");
		return card;
		void Light()
		{
			bool flag = card.IsMouseOver || card.IsKeyboardFocused;
			card.BorderBrush = (flag ? lit : quiet);
			DoubleAnimation animation = new DoubleAnimation((flag && !_settings.ReducedMotion) ? 1.07 : 1.0, TimeSpan.FromMilliseconds((!_settings.ReducedMotion) ? 140 : 0));
			grow.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			grow.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
		}
	}

	private static SolidColorBrush Ink(byte red, byte green, byte blue)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(Color.FromRgb(red, green, blue));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	private void HookFriends()
	{
		if (AccountService.PlayingLocally || !AccountService.ServerConfigured)
		{
			FriendsButton.Visibility = Visibility.Collapsed;
		}
	}

	private async Task<bool> SyncPlayerAsync(bool playCheck = false, bool saveStats = false)
	{
		string t = Token;
		if (t == null || _sessionEnded)
		{
			return false;
		}
		string slot = _settings.ProfileKey;
		Dictionary<string, int> dictionary = ((!saveStats) ? null : (await ReadTrackerAsync()));
		Dictionary<string, int> stats = dictionary;
		if (Token != t || slot != _settings.ProfileKey || _sessionEnded || Application.Current.MainWindow != this)
		{
			return false;
		}
		bool? flag = await RemoteAccounts.SyncPlayer(t, _settings.PartyPrivate ? "private" : "public", string.IsNullOrEmpty(_settings.AvatarIcon) ? "p01.png" : _settings.AvatarIcon, _settings.PlayerName, _settings.PlaySeconds.GetValueOrDefault(slot), stats, playCheck, _settings.CardColor, _settings.CardBanner);
		if (Token != t || _sessionEnded || Application.Current.MainWindow != this)
		{
			return false;
		}
		if (flag == false)
		{
			_sessionEnded = true;
			SignOutToGate();
		}
		return flag == true;
	}

	private async Task RefreshFriendsAsync()
	{
		string t = Token;
		if (t == null)
		{
			return;
		}
		RemoteAccounts.FriendsState friendsState = await RemoteAccounts.Friends(t);
		if (Token != t || _sessionEnded || Application.Current.MainWindow != this)
		{
			return;
		}
		if (friendsState == null)
		{
			if (FriendsPanel.Visibility == Visibility.Visible && _friends == null)
			{
				BuildFriendsPanel();
			}
			return;
		}
		RemoteAccounts.FriendsState prev = _friends;
		_friends = friendsState;
		if (prev != null && !_friendsFirstLoad)
		{
			foreach (RemoteAccounts.Friend item in friendsState.Incoming.Where((RemoteAccounts.Friend n) => prev.Incoming.All((RemoteAccounts.Friend p) => p.Id != n.Id)))
			{
				ShowToast(item.DisplayName + " sent you a friend request");
			}
			foreach (RemoteAccounts.Friend item2 in friendsState.Friends.Where((RemoteAccounts.Friend n) => prev.Outgoing.Any((RemoteAccounts.Friend p) => p.Id == n.Id)))
			{
				ShowToast("FRIEND REQUEST ACCEPTED · " + item2.DisplayName);
			}
		}
		_friendsFirstLoad = false;
		int count = friendsState.Incoming.Count;
		FriendsDot.Visibility = ((count <= 0) ? Visibility.Collapsed : Visibility.Visible);
		FriendsDotText.Text = ((count > 9) ? "9+" : count.ToString());
		if (FriendsPanel.Visibility == Visibility.Visible)
		{
			BuildFriendsPanel();
		}
	}

	private void OnFriendsToggle(object sender, RoutedEventArgs e)
	{
		bool flag = FriendsPanel.Visibility != Visibility.Visible;
		FriendsPanel.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		if (flag)
		{
			BuildFriendsPanel();
			RefreshFriendsAsync();
		}
	}

	private void CloseFriends()
	{
		FriendsPanel.Visibility = Visibility.Collapsed;
	}

	private void BuildFriendsPanel()
	{
		FriendsHeader.Children.Clear();
		FriendsHost.Children.Clear();
		Account current = AccountService.Current;
		if (Token == null || current == null)
		{
			FriendsHeader.Children.Add(PanelTitle("FRIENDS"));
			FriendsHost.Children.Add(Muted("Sign in to add friends."));
			return;
		}
		DockPanel dockPanel = new DockPanel();
		Button button = new Button
		{
			Content = "✕",
			FontSize = 13.0,
			Padding = new Thickness(10.0, 6.0, 10.0, 6.0),
			ToolTip = "Close"
		};
		button.SetResourceReference(FrameworkElement.StyleProperty, "GhostButton");
		button.Click += (object _, RoutedEventArgs _) =>
		{
			CloseFriends();
		};
		DockPanel.SetDock(button, Dock.Right);
		dockPanel.Children.Add(button);
		dockPanel.Children.Add(PanelTitle("FRIENDS"));
		FriendsHeader.Children.Add(dockPanel);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Padding = new Thickness(14.0),
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
			BorderThickness = new Thickness(1.0)
		};
		border.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
		border.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		StackPanel stackPanel = new StackPanel();
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel2.Children.Add(MakeAvatar(38.0));
		StackPanel stackPanel3 = new StackPanel
		{
			Margin = new Thickness(12.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel3.Children.Add(new TextBlock
		{
			Text = current.DisplayName,
			FontSize = 15.0,
			FontWeight = FontWeights.Bold
		});
		TextBlock textBlock = new TextBlock
		{
			FontSize = 12.0,
			Cursor = Cursors.Hand,
			ToolTip = "Click to switch party privacy"
		};
		textBlock.SetResourceReference(TextBlock.ForegroundProperty, "GoodBrush");
		textBlock.Text = "Party: " + (_settings.PartyPrivate ? "Private" : "Public");
		textBlock.Focusable = true;
		textBlock.MouseLeftButtonUp += async (object _, MouseButtonEventArgs _) =>
		{
			_settings.PartyPrivate = !_settings.PartyPrivate;
			_settings.Save();
			BuildFriendsPanel();
			await SyncPlayerAsync();
		};
		stackPanel3.Children.Add(textBlock);
		stackPanel2.Children.Add(stackPanel3);
		stackPanel.Children.Add(stackPanel2);
		border.Child = stackPanel;
		FriendsHeader.Children.Add(border);
		RemoteAccounts.FriendsState friends = _friends;
		WrapPanel tabs = new WrapPanel
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 4.0)
		};
		Tab("friends", (friends == null) ? "Friends" : $"Friends {friends.Friends.Count}");
		Tab("requests", (friends == null || friends.Incoming.Count == 0) ? "Requests" : $"Requests {friends.Incoming.Count}");
		Tab("add", "Add Friend");
		Tab("blocked", "Blocked");
		FriendsHeader.Children.Add(tabs);
		if (friends == null && _friendsTab != "add")
		{
			FriendsHost.Children.Add(Muted(RemoteAccounts.FriendsProblem ?? "Loading…"));
			return;
		}
		switch (_friendsTab)
		{
		case "friends":
			if (friends.Friends.Count == 0)
			{
				FriendsHost.Children.Add(Muted("No friends yet. Add someone by their RewyndFN name."));
			}
			{
				foreach (RemoteAccounts.Friend friend in friends.Friends)
				{
					FriendsHost.Children.Add(FriendRow(friend, ("Remove", "remove"), ("Block", "block")));
				}
				break;
			}
		case "requests":
			FriendsHost.Children.Add(Group("RECEIVED"));
			if (friends.Incoming.Count == 0)
			{
				FriendsHost.Children.Add(Muted("No requests right now."));
			}
			foreach (RemoteAccounts.Friend item in friends.Incoming)
			{
				FriendsHost.Children.Add(FriendRow(item, ("Accept", "accept"), ("Decline", "decline")));
			}
			FriendsHost.Children.Add(Group("SENT"));
			if (friends.Outgoing.Count == 0)
			{
				FriendsHost.Children.Add(Muted("Nothing pending."));
			}
			{
				foreach (RemoteAccounts.Friend item2 in friends.Outgoing)
				{
					FriendsHost.Children.Add(FriendRow(item2, ("Cancel", "cancel")));
				}
				break;
			}
		case "add":
			BuildAddFriend();
			break;
		case "blocked":
			if (friends.Blocked.Count == 0)
			{
				FriendsHost.Children.Add(Muted("You haven't blocked anyone."));
			}
			{
				foreach (RemoteAccounts.Friend item3 in friends.Blocked)
				{
					FriendsHost.Children.Add(FriendRow(item3, ("Unblock", "unblock")));
				}
				break;
			}
		}
		void Tab(string key, string text)
		{
			RadioButton radioButton = new RadioButton
			{
				Content = text,
				GroupName = "FriendsTabs",
				IsChecked = (_friendsTab == key),
				Margin = new Thickness(0.0, 0.0, 6.0, 6.0)
			};
			radioButton.SetResourceReference(FrameworkElement.StyleProperty, "SettingsTab");
			radioButton.Checked += (object _, RoutedEventArgs _) =>
			{
				if (!(_friendsTab == key))
				{
					_friendsTab = key;
					BuildFriendsPanel();
				}
			};
			tabs.Children.Add(radioButton);
		}
	}

	private void BuildAddFriend()
	{
		FriendsHost.Children.Add(Muted("Search by RewyndFN name, Discord username or Discord ID.", new Thickness(0.0, 6.0, 0.0, 10.0)));
		TextBox box = new TextBox
		{
			FontSize = 14.0,
			Padding = new Thickness(10.0, 8.0, 10.0, 8.0),
			BorderThickness = new Thickness(1.0),
			Text = _addQuery
		};
		box.SetResourceReference(Control.BackgroundProperty, "RaisedBrush");
		box.SetResourceReference(Control.ForegroundProperty, "PaperBrush");
		box.SetResourceReference(Control.BorderBrushProperty, "LineBrush");
		box.SetResourceReference(TextBoxBase.CaretBrushProperty, "PaperBrush");
		box.CaretIndex = box.Text.Length;
		_searchResults = new StackPanel
		{
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		box.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			_addQuery = box.Text;
			QueueSearch();
		};
		box.KeyDown += async (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return && box.Text.Trim().Length != 0 && await SendFriendRequestAsync(box.Text.Trim(), fromSearch: false))
			{
				QueueSearch(0);
			}
		};
		FriendsHost.Children.Add(box);
		FriendsHost.Children.Add(_searchResults);
		Dispatcher.BeginInvoke((Func<bool>)(() => box.Focus()), DispatcherPriority.Input);
		QueueSearch(0);
	}

	private void OpenPlayerSearch(string query)
	{
		_addQuery = query;
		_friendsTab = "add";
		FriendsPanel.Visibility = Visibility.Visible;
		BuildFriendsPanel();
	}

	private async void QueueSearch(int delayMs = 300)
	{
		_searchCancel?.Cancel();
		CancellationTokenSource cts = (_searchCancel = new CancellationTokenSource());
		StackPanel host = _searchResults;
		if (host == null)
		{
			return;
		}
		string q = _addQuery.Trim();
		if (q.Length < 2)
		{
			host.Children.Clear();
			if (q.Length == 1)
			{
				host.Children.Add(Muted("Keep typing…"));
			}
			return;
		}
		try
		{
			await Task.Delay(delayMs, cts.Token);
		}
		catch (OperationCanceledException)
		{
			return;
		}
		string token = Token;
		if (token == null)
		{
			return;
		}
		if (host.Children.Count == 0)
		{
			host.Children.Add(Muted("Searching…"));
		}
		var (list, text) = await RemoteAccounts.Search(token, q, cts.Token);
		if (cts.IsCancellationRequested || host != _searchResults)
		{
			return;
		}
		host.Children.Clear();
		if (text != null)
		{
			host.Children.Add(Muted(text));
		}
		else
		{
			if (list == null)
			{
				return;
			}
			if (list.Count != 0)
			{
				foreach (RemoteAccounts.Friend item in list)
				{
					host.Children.Add(SearchRow(item));
				}
				return;
			}
			host.Children.Add(Muted("No players match \"" + q + "\"."));
		}
	}

	private Border SearchRow(RemoteAccounts.Friend p)
	{
		string relation = p.Relation;
		Border border;
		if (relation == "received")
		{
			border = FriendRow(p, ("Accept", "accept"), ("Decline", "decline"));
		}
		else
		{
			border = ((!(relation == "none")) ? FriendRow(p) : FriendRow(p, ("Add", "add")));
		}
		Border border2 = border;
		relation = p.Relation;
		if ((relation == "sent" || relation == "friend") ? true : false)
		{
			TextBlock textBlock = Muted((p.Relation == "sent") ? "Pending" : "Friends");
			textBlock.VerticalAlignment = VerticalAlignment.Center;
			textBlock.Margin = new Thickness(6.0, 0.0, 4.0, 0.0);
			DockPanel dockPanel = (DockPanel)border2.Child;
			DockPanel.SetDock(textBlock, Dock.Right);
			dockPanel.Children.Insert(0, textBlock);
		}
		return border2;
	}

	private async Task<bool> SendFriendRequestAsync(string name, bool fromSearch)
	{
		if (name.Length == 0)
		{
			return false;
		}
		string token = Token;
		if (token == null)
		{
			ShowToast("Sign in to add friends.");
			return false;
		}
		var (flag, text) = await RemoteAccounts.FriendAction(token, "request", new { name });
		if (!flag)
		{
			ShowToast(text ?? "Couldn't send the request.");
			return false;
		}
		ShowToast((text == "friends") ? ("You and " + name + " are now friends") : ("Friend request sent to " + name));
		if (fromSearch)
		{
			SearchBox.Text = "";
			Keyboard.ClearFocus();
		}
		if (_friendsTab == "add")
		{
			QueueSearch(0);
		}
		await RefreshFriendsAsync();
		return true;
	}

	private async Task FriendActionAsync(RemoteAccounts.Friend f, string action)
	{
		string token = Token;
		if (token == null)
		{
			return;
		}
		string text = action;
		if ((text == "remove" || text == "block") ? true : false)
		{
			bool flag = action == "block";
			if (!LauncherDialog.Ask(this, (flag ? "Block" : "Remove") + " " + f.DisplayName + "?", flag ? "They will be removed from your friends and won’t be able to send new requests until you unblock them." : "You’ll need to send another request to become friends again.", flag ? "Block player" : "Remove friend", "Cancel", LauncherDialog.Red))
			{
				return;
			}
		}
		var (flag2, text2) = await RemoteAccounts.FriendAction(token, (action == "add") ? "request" : action, new
		{
			id = f.Id
		});
		if (!flag2)
		{
			ShowToast(text2 ?? "That didn't work. Try again.");
			return;
		}
		ShowToast(action switch
		{
			"add" => (text2 == "friends") ? ("You and " + f.DisplayName + " are now friends") : ("Friend request sent to " + f.DisplayName), 
			"accept" => "You and " + f.DisplayName + " are now friends", 
			"block" => f.DisplayName + " is blocked", 
			"unblock" => f.DisplayName + " is unblocked", 
			"remove" => f.DisplayName + " removed from friends", 
			_ => "Done", 
		});
		await RefreshFriendsAsync();
		BuildFriendsPanel();
		if (_friendsTab == "add")
		{
			QueueSearch(0);
		}
	}

	private Border FriendRow(RemoteAccounts.Friend f, params (string Label, string Action)[] actions)
	{
		DockPanel dockPanel = new DockPanel();
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		for (int i = 0; i < actions.Length; i++)
		{
			(string, string) tuple = actions[i];
			string item = tuple.Item1;
			string action = tuple.Item2;
			Button b = MakeButton(item, null);
			b.Padding = new Thickness(10.0, 5.0, 10.0, 5.0);
			b.FontSize = 12.0;
			b.Margin = new Thickness(6.0, 0.0, 0.0, 0.0);
			if (action == "accept")
			{
				b.SetResourceReference(Control.BackgroundProperty, "AccentBrush");
				b.SetResourceReference(Control.ForegroundProperty, "AccentInkBrush");
			}
			b.Click += async (object _, RoutedEventArgs _) =>
			{
				b.IsEnabled = false;
				try
				{
					await FriendActionAsync(f, action);
				}
				finally
				{
					b.IsEnabled = true;
				}
			};
			stackPanel.Children.Add(b);
		}
		DockPanel.SetDock(stackPanel, Dock.Right);
		dockPanel.Children.Add(stackPanel);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel2.Children.Add(Avatar(f));
		StackPanel stackPanel3 = new StackPanel
		{
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel3.Children.Add(new TextBlock
		{
			Text = f.DisplayName,
			FontSize = 14.0,
			FontWeight = FontWeights.SemiBold,
			TextTrimming = TextTrimming.CharacterEllipsis,
			MaxWidth = 150.0
		});
		FrameworkElement frameworkElement = RolePill(f.Role, f.Banned);
		frameworkElement.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		frameworkElement.Width = double.NaN;
		stackPanel3.Children.Add(frameworkElement);
		stackPanel2.Cursor = Cursors.Hand;
		stackPanel2.ToolTip = "View player tracker";
		stackPanel2.Focusable = true;
		stackPanel2.MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			ShowTracker(f);
		};
		stackPanel2.Children.Add(stackPanel3);
		dockPanel.Children.Add(stackPanel2);
		Border row = new Border
		{
			Child = dockPanel,
			Padding = new Thickness(10.0, 8.0, 10.0, 8.0),
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0),
			CornerRadius = new CornerRadius(10.0),
			Background = Brushes.Transparent
		};
		row.MouseEnter += (object _, MouseEventArgs _) =>
		{
			row.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
		};
		row.MouseLeave += (object _, MouseEventArgs _) =>
		{
			row.Background = Brushes.Transparent;
		};
		TranslateTransform slide = new TranslateTransform(0.0, 12.0);
		row.RenderTransform = slide;
		row.Opacity = 0.0;
		row.Loaded += (object _, RoutedEventArgs _) =>
		{
			TimeSpan value = TimeSpan.FromMilliseconds(Math.Min((row.Parent is Panel panel) ? panel.Children.IndexOf(row) : 0, 12) * 45);
			CubicEase easingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			};
			slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12.0, 0.0, TimeSpan.FromMilliseconds(320L))
			{
				BeginTime = value,
				EasingFunction = easingFunction
			});
			row.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(320L))
			{
				BeginTime = value
			});
		};
		return row;
	}

	private FrameworkElement Avatar(RemoteAccounts.Friend f, double size = 38.0)
	{
		Border border = new Border
		{
			Width = size,
			Height = size,
			CornerRadius = new CornerRadius(size / 2.0),
			ClipToBounds = true
		};
		border.SetResourceReference(Border.BackgroundProperty, "LineHiBrush");
		string icon = f.Icon;
		string text = ((icon != null && icon.Length > 0) ? IconPath(icon) : null);
		if (text != null)
		{
			Image child = LoadImage(text);
			border.Background = new SolidColorBrush(Color.FromRgb(24, 24, 30));
			border.Child = child;
			border.Clip = new EllipseGeometry(new Point(size / 2.0, size / 2.0), size / 2.0, size / 2.0);
		}
		else
		{
			border.Child = new TextBlock
			{
				Text = ((f.DisplayName.Length > 0) ? f.DisplayName.Substring(0, 1).ToUpperInvariant() : "?"),
				FontSize = size * 0.42,
				FontWeight = FontWeights.Bold,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
		}
		return border;
	}

	private TextBlock PanelTitle(string text)
	{
		TextBlock textBlock = new TextBlock();
		textBlock.Text = text;
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		textBlock.Margin = new Thickness(0.0);
		textBlock.SetResourceReference(FrameworkElement.StyleProperty, "PageHeader");
		textBlock.FontSize = 22.0;
		return textBlock;
	}

	private TextBlock Group(string text)
	{
		TextBlock textBlock = Muted(text, new Thickness(0.0, 16.0, 0.0, 2.0));
		textBlock.FontSize = 11.0;
		textBlock.FontWeight = FontWeights.Bold;
		return textBlock;
	}

	private void CloseGamble()
	{
		_gambleAsked++;
		_pickingPrizes = false;
		GambleSounds.StopWheel();
	}

	private async Task OpenGambleAsync()
	{
		int asked = ++_gambleAsked;
		if (_gambleBusy)
		{
			return;
		}
		ShowGambleNote("Setting up the games...");
		try
		{
			if (_settings.FriendAddress.Length > 0)
			{
				ShowGambleNote("You're on a friend's game. These use your own V-Bucks, so leave theirs on Host with Friends first.");
				return;
			}
			if (_build == null)
			{
				ShowGambleNote("Add a build in the Library first. The prizes are the skins that version has.");
				return;
			}
			if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(30L))))
			{
				ShowGambleNote("The backend is still starting. Open this page again in a moment.");
				return;
			}
			string text = await AccountRename.SyncAsync(_settings, BackendService.Port);
			if (text != null)
			{
				ShowGambleNote(text);
				return;
			}
			_games = PlayerApi.For(_settings.PlayerName);
			if (_games == null)
			{
				ShowGambleNote("Sign in to play.");
				return;
			}
			ShopClient.GameState state = await _games.GamesAsync();
			if (asked != _gambleAsked)
			{
				return;
			}
			_gameState = state;
			_gambleVbucks = state.Vbucks;
			GambleSounds.Ready();
			_wheel.Clear();
			_wheel.AddRange(_settings.WheelPrizes.Select((string key) => state.Prizes.FirstOrDefault((ShopClient.Prize p) => p.Key == key)).OfType<ShopClient.Prize>().Take(state.MaxPrizes));
			if (_wheel.Count == 0)
			{
				FillWheel();
			}
			BuildGamble();
		}
		catch (Exception ex) when ((ex is ShopException || ex is HttpRequestException || ex is TaskCanceledException || ex is InvalidOperationException || ex is JsonException) ? true : false)
		{
			Log.Write("gamble: " + ex.Message);
			if (asked == _gambleAsked)
			{
				ShowGambleNote("The games couldn't be loaded. Open this page again to retry.");
			}
		}
	}

	private void ShowGambleNote(string text)
	{
		GambleHost.Children.Clear();
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(Words("Gamble", 30.0, FontWeights.Bold));
		stackPanel.Children.Add(Muted(text, new Thickness(0.0, 8.0, 0.0, 0.0)));
		GambleHost.Children.Add(stackPanel);
	}

	private static string Bucks(int amount)
	{
		return amount.ToString("N0");
	}

	private static string OddsOf(int chance)
	{
		return $"1 in {10000.0 / (double)chance:0.#}";
	}

	private Border GamblePanel(UIElement child, Thickness? margin = null)
	{
		Border border = new Border();
		border.Child = child;
		border.Padding = new Thickness(20.0);
		border.BorderThickness = new Thickness(1.0);
		border.Margin = margin ?? new Thickness(0.0);
		border.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
		border.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		border.SetResourceReference(Border.CornerRadiusProperty, "RowCorner");
		return border;
	}

	private static void OnAccent(Button button, string text)
	{
		TextBlock label = new TextBlock
		{
			FontSize = button.FontSize,
			FontWeight = FontWeights.Bold
		};
		WithBucks(label, text);
		label.SetResourceReference(TextBlock.ForegroundProperty, "AccentInkBrush");
		button.Content = label;
		button.SetResourceReference(Control.BackgroundProperty, "AccentBrush");
		button.MouseEnter += (object _, MouseEventArgs _) =>
		{
			label.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		};
		button.MouseLeave += (object _, MouseEventArgs _) =>
		{
			label.SetResourceReference(TextBlock.ForegroundProperty, "AccentInkBrush");
		};
		AutomationProperties.SetName(button, text.Replace("◈", "V-Bucks "));
	}

	private static void WithBucks(TextBlock block, string text)
	{
		block.Inlines.Clear();
		string[] array = text.Split("◈");
		for (int i = 0; i < array.Length; i++)
		{
			if (i > 0)
			{
				Image image = new Image
				{
					Source = Coin,
					Width = block.FontSize * 1.15,
					Height = block.FontSize * 1.15,
					Margin = new Thickness(0.0, 0.0, 4.0, 0.0)
				};
				RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
				block.Inlines.Add(new InlineUIContainer(image)
				{
					BaselineAlignment = BaselineAlignment.Center
				});
			}
			if (array[i].Length > 0)
			{
				block.Inlines.Add(new Run(array[i])
				{
					BaselineAlignment = BaselineAlignment.Center
				});
			}
		}
		AutomationProperties.SetName(block, text.Replace("◈", "V-Bucks "));
	}

	private Button GambleChoice(string text, bool on, Action pick, double width = double.NaN)
	{
		Button button = MakeButton(text, (object _, RoutedEventArgs _) =>
		{
			if (!_gambleBusy)
			{
				pick();
			}
		});
		button.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
		button.Padding = new Thickness(14.0, 8.0, 14.0, 8.0);
		button.Width = width;
		if (on)
		{
			OnAccent(button, text);
		}
		AutomationProperties.SetName(button, on ? (text + ", selected") : text);
		return button;
	}

	private void BuildGamble()
	{
		ShopClient.GameState gameState = _gameState;
		if ((object)gameState == null)
		{
			return;
		}
		GambleHost.Children.Clear();
		StackPanel stackPanel = (_gamblePage = new StackPanel());
		_gambleFit = null;
		GambleHost.Children.Add(stackPanel);
		DockPanel dockPanel = new DockPanel();
		_gambleMoney = Words("", 20.0, FontWeights.Bold);
		_gambleMoney.TextAlignment = TextAlignment.Right;
		DockPanel.SetDock(_gambleMoney, Dock.Right);
		dockPanel.Children.Add(_gambleMoney);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(Muted("Played with V-Bucks you earned, never real money. Over time these games take more than they give. Set yourself a stop."));
		dockPanel.Children.Add(stackPanel2);
		stackPanel.Children.Add(dockPanel);
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 18.0, 0.0, 6.0)
		};
		wrapPanel.Children.Add(GambleChoice("Prize wheel", !_pegOpen && !_rouletteOpen, () =>
		{
			_pegOpen = (_rouletteOpen = false);
			BuildGamble();
		}, 140.0));
		wrapPanel.Children.Add(GambleChoice("Peg drop", _pegOpen, () =>
		{
			_pegOpen = true;
			_rouletteOpen = (_pickingPrizes = false);
			BuildGamble();
		}, 140.0));
		wrapPanel.Children.Add(GambleChoice("Roulette", _rouletteOpen, () =>
		{
			_rouletteOpen = true;
			_pegOpen = (_pickingPrizes = false);
			BuildGamble();
		}, 140.0));
		wrapPanel.Children.Add(GambleChoice(_settings.GambleSound ? "Sound on" : "Sound off", on: false, () =>
		{
			_settings.GambleSound = !_settings.GambleSound;
			try
			{
				_settings.Save();
			}
			catch (Exception ex)
			{
				Log.Write("settings: " + ex.Message);
			}
			BuildGamble();
		}));
		stackPanel.Children.Add(wrapPanel);
		UIElementCollection children = stackPanel.Children;
		UIElement element;
		if (_rouletteOpen)
		{
			element = RouletteGame(gameState);
		}
		else if (_pegOpen)
		{
			element = PegGame(gameState);
		}
		else
		{
			element = (_pickingPrizes ? PrizePicker(gameState) : WheelGame(gameState));
		}
		children.Add(element);
		ShowGambleMoney();
		if (!_gambleFits)
		{
			_gambleFits = true;
			PageGamble.SizeChanged += (object _, SizeChangedEventArgs _) =>
			{
				FitGamble();
			};
		}
		FitGamble();
	}

	private void FitGamble()
	{
		double num = PageGamble.ActualWidth - 64.0;
		double actualHeight = PageGamble.ActualHeight;
		StackPanel gamblePage = _gamblePage;
		if (gamblePage != null && !(num <= 0.0) && !(actualHeight <= 0.0))
		{
			double num2 = Math.Round(Math.Clamp(Math.Min(num / 1120.0, actualHeight / (double)(_rouletteOpen ? 900 : 780)), 1.0, 1.8), 2);
			gamblePage.LayoutTransform = ((num2 > 1.0) ? new ScaleTransform(num2, num2) : Transform.Identity);
			_gambleFit?.Invoke(num / num2, actualHeight / num2);
		}
	}

	private void ShowGambleMoney()
	{
		int num = _gambleVbucks - _pegsOwed;
		if (_gambleMoney != null)
		{
			WithBucks(_gambleMoney, "◈" + Bucks(num));
		}
		if (_gambleGo != null)
		{
			Button? gambleGo = _gambleGo;
			bool isEnabled;
			if (_rouletteOpen)
			{
				isEnabled = !_gambleBusy && _rouletteBets.Count > 0 && num >= RouletteTotal;
			}
			else
			{
				isEnabled = ((!_pegOpen) ? (!_gambleBusy && num >= _gameState.SpinCost && _wheel.Count > 0) : (!_pegAsking && num >= _pegStake * _pegBalls && _pegsFalling + _pegBalls <= 30));
			}
			gambleGo.IsEnabled = isEnabled;
		}
	}

	private void SayGamble(string text, string brush = "PaperBrush")
	{
		if (_gambleSay != null)
		{
			WithBucks(_gambleSay, text);
			_gambleSay.SetResourceReference(TextBlock.ForegroundProperty, brush);
			if (!_settings.ReducedMotion)
			{
				_gambleSay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.2, 1.0, TimeSpan.FromMilliseconds(260L)));
			}
		}
	}

	private Button GambleButton(string text, Func<Task>? play)
	{
		Button button = MakeButton(text, null);
		button.HorizontalAlignment = HorizontalAlignment.Stretch;
		button.FontSize = 17.0;
		button.FontWeight = FontWeights.Bold;
		button.Padding = new Thickness(18.0, 13.0, 18.0, 13.0);
		OnAccent(button, text);
		if (play != null)
		{
			button.Click += async (object _, RoutedEventArgs _) =>
			{
				if (_gambleBusy || _games == null)
				{
					return;
				}
				_gambleBusy = true;
				ShowGambleMoney();
				try
				{
					await play();
				}
				catch (Exception ex) when ((ex is ShopException || ex is HttpRequestException || ex is TaskCanceledException || ex is InvalidOperationException || ex is JsonException) ? true : false)
				{
					Log.Write("gamble: " + ex.Message);
					SayGamble((ex is ShopException) ? ex.Message : "The backend didn't answer. Open this page again to see your V-Bucks.", "DangerBrush");
				}
				finally
				{
					_gambleBusy = false;
					ShowGambleMoney();
				}
			};
		}
		return button;
	}

	private Grid GambleColumns(FrameworkElement game, UIElement side)
	{
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition(),
				new ColumnDefinition
				{
					MinWidth = 300.0
				}
			}
		};
		Viewbox view = new Viewbox
		{
			Child = game,
			MaxHeight = 520.0,
			Stretch = Stretch.Uniform
		};
		_gambleFit = (double _, double tall) =>
		{
			view.MaxHeight = Math.Clamp(tall - 232.0, 380.0, 760.0);
		};
		Border element = GamblePanel(view, new Thickness(0.0, 0.0, 16.0, 0.0));
		grid.Children.Add(element);
		Border element2 = GamblePanel(side);
		Grid.SetColumn(element2, 1);
		grid.Children.Add(element2);
		return grid;
	}

	private List<(ShopClient.Prize Prize, double From, double Size)> WheelSlices()
	{
		List<(ShopClient.Prize, double, double)> list = new List<(ShopClient.Prize, double, double)>();
		double num = ((_wheel.Count == 0) ? 0.0 : ((360.0 - _wheel.Sum((ShopClient.Prize p) => (double)p.Chance * 0.036)) / (double)_wheel.Count));
		double num2 = num / 2.0;
		foreach (ShopClient.Prize item in _wheel)
		{
			list.Add((item, num2, (double)item.Chance * 0.036));
			num2 += (double)item.Chance * 0.036 + num;
		}
		return list;
	}

	private static Point OnWheel(double degrees, double radius)
	{
		return new Point(220.0 + Math.Sin(degrees * Math.PI / 180.0) * radius, 220.0 - Math.Cos(degrees * Math.PI / 180.0) * radius);
	}

	private static Color PrizeColor(string rarity)
	{
		return rarity switch
		{
			"Legendary" => Color.FromRgb(242, 154, 56), 
			"Epic" => Color.FromRgb(180, 92, 245), 
			"Rare" => Color.FromRgb(63, 169, 245), 
			"Uncommon" => Color.FromRgb(99, 196, 58), 
			"Bundle" => Color.FromRgb(byte.MaxValue, 92, 138), 
			_ => Color.FromRgb(154, 164, 178), 
		};
	}

	private void DrawWheel()
	{
		Canvas wheelFace = _wheelFace;
		if (wheelFace == null)
		{
			return;
		}
		wheelFace.Children.Clear();
		double num = 220.0;
		double num2 = num - 8.0;
		Ellipse ellipse = new Ellipse
		{
			Width = num2 * 2.0,
			Height = num2 * 2.0,
			StrokeThickness = 8.0,
			Fill = new RadialGradientBrush(Color.FromRgb(43, 47, 69), Color.FromRgb(21, 23, 36))
		};
		ellipse.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
		Canvas.SetLeft(ellipse, 8.0);
		Canvas.SetTop(ellipse, 8.0);
		wheelFace.Children.Add(ellipse);
		for (int i = 0; i < 36; i++)
		{
			Point point = OnWheel(i * 10, num2 - 12.0);
			Point point2 = OnWheel(i * 10, num2 - 20.0);
			wheelFace.Children.Add(new Line
			{
				X1 = point.X,
				Y1 = point.Y,
				X2 = point2.X,
				Y2 = point2.Y,
				Stroke = Ink(70, Colors.White),
				StrokeThickness = 2.0
			});
		}
		foreach (var item4 in WheelSlices())
		{
			ShopClient.Prize item = item4.Prize;
			double item2 = item4.From;
			double item3 = item4.Size;
			Color color = PrizeColor(item.Rarity);
			StreamGeometry streamGeometry = new StreamGeometry();
			using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
			{
				streamGeometryContext.BeginFigure(new Point(num, num), isFilled: true, isClosed: true);
				streamGeometryContext.LineTo(OnWheel(item2, num2 - 4.0), isStroked: false, isSmoothJoin: false);
				streamGeometryContext.ArcTo(OnWheel(item2 + item3, num2 - 4.0), new Size(num2 - 4.0, num2 - 4.0), 0.0, isLargeArc: false, SweepDirection.Clockwise, isStroked: false, isSmoothJoin: false);
			}
			streamGeometry.Freeze();
			wheelFace.Children.Add(new System.Windows.Shapes.Path
			{
				Data = streamGeometry,
				Fill = new SolidColorBrush(color)
			});
			Border border = PrizeIcon(item, 62.0);
			Point point3 = OnWheel(item2 + item3 / 2.0, num2 - 66.0);
			border.RenderTransformOrigin = new Point(0.5, 0.5);
			border.RenderTransform = new RotateTransform(item2 + item3 / 2.0);
			Canvas.SetLeft(border, point3.X - 31.0);
			Canvas.SetTop(border, point3.Y - 31.0);
			wheelFace.Children.Add(border);
		}
	}

	private Border PrizeIcon(ShopClient.Prize prize, double size)
	{
		Color color = PrizeColor(prize.Rarity);
		Image image = new Image
		{
			Stretch = Stretch.UniformToFill
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		Border result = new Border
		{
			Width = size,
			Height = size,
			CornerRadius = new CornerRadius(size / 5.0),
			BorderThickness = new Thickness(2.0),
			BorderBrush = new SolidColorBrush(color),
			Background = new LinearGradientBrush(color, Color.FromRgb((byte)(color.R / 3), (byte)(color.G / 3), (byte)(color.B / 3)), 90.0),
			Child = image,
			ToolTip = $"{prize.Name}: {prize.Rarity} {((prize.Type == prize.Rarity) ? "" : prize.Type)}".TrimEnd(),
			Clip = new RectangleGeometry(new Rect(0.0, 0.0, size, size), size / 5.0, size / 5.0)
		};
		LoadPrizeIconAsync(image, prize.Items[0]);
		return result;
	}

	private static async Task LoadPrizeIconAsync(Image target, string templateId)
	{
		BitmapImage bitmapImage = await Task.Run(async () => await IconCache.GetAsync(await ShopClient.PictureAsync(templateId), 160));
		if (bitmapImage != null)
		{
			target.Source = bitmapImage;
		}
	}

	private void FillWheel()
	{
		ShopClient.GameState gameState = _gameState;
		if ((object)gameState == null)
		{
			return;
		}
		_wheel.Clear();
		List<ShopClient.Prize> list = (from _ in gameState.Prizes.Where((ShopClient.Prize p) =>
			{
				string type = p.Type;
				return (type == "Outfit" || type == "Bundle") ? true : false;
			})
			orderby Random.Shared.Next()
			select _).ToList();
		foreach (ShopClient.Prize item in list.DistinctBy((ShopClient.Prize p) => p.Rarity).Concat(list).Concat(gameState.Prizes)
			.Distinct()
			.Take(6))
		{
			_wheel.Add(item);
		}
		SaveWheel();
	}

	private void SaveWheel()
	{
		_settings.WheelPrizes = _wheel.Select((ShopClient.Prize p) => p.Key).ToList();
		try
		{
			_settings.Save();
		}
		catch (Exception ex)
		{
			Log.Write("settings: " + ex.Message);
		}
	}

	private UIElement WheelGame(ShopClient.GameState state)
	{
		Grid grid = new Grid
		{
			Width = 440.0,
			Height = 458.0
		};
		_wheelFace = new Canvas
		{
			Width = 440.0,
			Height = 440.0,
			VerticalAlignment = VerticalAlignment.Bottom,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = _wheelTurn
		};
		grid.Children.Add(_wheelFace);
		Ellipse ellipse = new Ellipse
		{
			Width = 74.0,
			Height = 74.0,
			StrokeThickness = 5.0,
			Margin = new Thickness(0.0, 18.0, 0.0, 0.0)
		};
		ellipse.SetResourceReference(Shape.FillProperty, "InkBrush");
		ellipse.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
		grid.Children.Add(ellipse);
		System.Windows.Shapes.Path path = Glyph("IconCredits", 30.0, "AccentBrush");
		path.VerticalAlignment = VerticalAlignment.Center;
		path.Margin = new Thickness(0.0, 18.0, 0.0, 0.0);
		grid.Children.Add(path);
		Polygon element = new Polygon
		{
			Points = new PointCollection
			{
				new Point(0.0, 0.0),
				new Point(34.0, 0.0),
				new Point(17.0, 38.0)
			},
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top,
			Fill = Brushes.White,
			Effect = new DropShadowEffect
			{
				BlurRadius = 8.0,
				ShadowDepth = 2.0,
				Opacity = 0.6
			}
		};
		grid.Children.Add(element);
		DrawWheel();
		StackPanel stackPanel = new StackPanel();
		_gambleSay = Words((_wheel.Count == 0) ? "Put some prizes on the wheel." : "Spin for one of your prizes.", 17.0, FontWeights.Bold);
		_gambleSay.TextWrapping = TextWrapping.Wrap;
		_gambleSay.MinHeight = 46.0;
		stackPanel.Children.Add(_gambleSay);
		_gambleGo = GambleButton("Spin for ◈" + Bucks(state.SpinCost), SpinAsync);
		stackPanel.Children.Add(_gambleGo);
		int num = _wheel.Sum((ShopClient.Prize p) => p.Chance);
		stackPanel.Children.Add(Muted((num == 0) ? "" : $"Chance to win something: {(double)num / 100.0:0.#}%. The coloured slices are exactly that big. Anything else wins nothing, and the V-Bucks are gone.", new Thickness(0.0, 10.0, 0.0, 14.0)));
		foreach (ShopClient.Prize prize in _wheel.ToList())
		{
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
			};
			Button button = MakeButton("✕", (object _, RoutedEventArgs _) =>
			{
				if (!_gambleBusy)
				{
					_wheel.Remove(prize);
					SaveWheel();
					BuildGamble();
				}
			});
			button.Padding = new Thickness(9.0, 5.0, 9.0, 5.0);
			button.VerticalAlignment = VerticalAlignment.Center;
			AutomationProperties.SetName(button, "Take " + prize.Name + " off the wheel");
			DockPanel.SetDock(button, Dock.Right);
			dockPanel.Children.Add(button);
			TextBlock textBlock = Words(OddsOf(prize.Chance), 13.0, FontWeights.SemiBold);
			textBlock.VerticalAlignment = VerticalAlignment.Center;
			textBlock.Margin = new Thickness(10.0, 0.0, 12.0, 0.0);
			DockPanel.SetDock(textBlock, Dock.Right);
			dockPanel.Children.Add(textBlock);
			dockPanel.Children.Add(PrizeIcon(prize, 38.0));
			StackPanel stackPanel2 = new StackPanel
			{
				Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			TextBlock textBlock2 = Words(prize.Name, 13.5, FontWeights.SemiBold);
			textBlock2.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel2.Children.Add(textBlock2);
			stackPanel2.Children.Add(Muted((prize.Type == "Bundle") ? $"Bundle, {prize.Items.Length} item{((prize.Items.Length == 1) ? "" : "s")}" : $"{prize.Rarity} {prize.Type}, {Bucks(prize.Price)} in the shop", new Thickness(0.0)));
			dockPanel.Children.Add(stackPanel2);
			stackPanel.Children.Add(dockPanel);
		}
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		};
		wrapPanel.Children.Add(GambleChoice($"Choose prizes ({_wheel.Count} of {state.MaxPrizes})", on: false, () =>
		{
			_pickingPrizes = true;
			BuildGamble();
		}));
		wrapPanel.Children.Add(GambleChoice("Surprise me", on: false, () =>
		{
			FillWheel();
			BuildGamble();
		}));
		stackPanel.Children.Add(wrapPanel);
		return GambleColumns(grid, stackPanel);
	}

	private async Task SpinAsync()
	{
		SayGamble("Spinning...", "MutedBrush");
		List<(ShopClient.Prize Prize, double From, double Size)> slices = WheelSlices();
		ShopClient.SpinResult result = await _games.SpinAsync(_wheel.Select((ShopClient.Prize p) => p.Key));
		string key = result.Won;
		double at;
		if (key != null)
		{
			(ShopClient.Prize, double, double) tuple = slices.FirstOrDefault(((ShopClient.Prize Prize, double From, double Size) s) => s.Prize.Key == key);
			if ((object)tuple.Item1 != null)
			{
				at = tuple.Item2 + tuple.Item3 * (0.1 + Random.Shared.NextDouble() * 0.8);
				goto IL_01b7;
			}
		}
		do
		{
			at = Random.Shared.NextDouble() * 360.0;
		}
		while (slices.Any(((ShopClient.Prize Prize, double From, double Size) s) => at >= s.From && at <= s.From + s.Size));
		goto IL_01b7;
		IL_03e0:
		_gambleVbucks = result.Vbucks;
		RefreshPlayerCardAsync();
		if (result.Won == null)
		{
			SayGamble("Nothing this time. ◈" + Bucks(result.Stake) + " gone.");
			return;
		}
		ShowToast("You won " + result.Name + "! It's in your locker the next time RewyndFN starts.");
		_wheel.RemoveAll((ShopClient.Prize p) => p.Key == result.Won);
		SaveWheel();
		try
		{
			_gameState = await _games.GamesAsync();
			_wheel.RemoveAll((ShopClient.Prize p) => _gameState.Prizes.All((ShopClient.Prize q) => q.Key != p.Key));
		}
		catch (Exception ex)
		{
			Log.Write("gamble: " + ex.Message);
		}
		if (PageGamble.IsVisible && !_pegOpen)
		{
			BuildGamble();
			SayGamble("You won " + result.Name + "!", "GoodBrush");
		}
		return;
		IL_01b7:
		double num = _wheelTurn.Angle % 360.0;
		double to = num + 2160.0 + ((360.0 - at - num) % 360.0 + 360.0) % 360.0;
		if (!_settings.ReducedMotion)
		{
			Canvas wheelFace = _wheelFace;
			if (wheelFace != null && wheelFace.IsVisible)
			{
				TaskCompletionSource stopped = new TaskCompletionSource();
				DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames();
				doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(num, TimeSpan.Zero));
				for (int num2 = 0; num2 < GambleSounds.WheelClicks.Length; num2++)
				{
					doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(num + (to - num) * (double)(num2 + 1) / (double)GambleSounds.WheelClicks.Length, TimeSpan.FromSeconds(GambleSounds.WheelClicks[num2])));
				}
				doubleAnimationUsingKeyFrames.Completed += (object? _, EventArgs _) =>
				{
					stopped.TrySetResult();
				};
				if (_settings.GambleSound)
				{
					GambleSounds.Wheel();
				}
				_wheelTurn.BeginAnimation(RotateTransform.AngleProperty, doubleAnimationUsingKeyFrames);
				await Task.WhenAny(stopped.Task, Task.Delay(9500));
				if (result.Won == null)
				{
					GambleSounds.StopWheel();
				}
				_wheelTurn.BeginAnimation(RotateTransform.AngleProperty, null);
				_wheelTurn.Angle = to % 360.0;
				goto IL_03e0;
			}
		}
		_wheelTurn.BeginAnimation(RotateTransform.AngleProperty, null);
		_wheelTurn.Angle = to % 360.0;
		goto IL_03e0;
	}

	private UIElement PrizePicker(ShopClient.GameState state)
	{
		_gambleGo = null;
		_gambleSay = null;
		_wheelFace = null;
		StackPanel stackPanel = new StackPanel();
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
		};
		Button button = MakeButton("Done", (object _, RoutedEventArgs _) =>
		{
			_pickingPrizes = false;
			BuildGamble();
		});
		OnAccent(button, "Done");
		DockPanel.SetDock(button, Dock.Right);
		dockPanel.Children.Add(button);
		TextBlock count = Words("", 17.0, FontWeights.Bold);
		count.VerticalAlignment = VerticalAlignment.Center;
		dockPanel.Children.Add(count);
		stackPanel.Children.Add(dockPanel);
		TextBox search = new TextBox
		{
			Width = 280.0,
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
		};
		AutomationProperties.SetName(search, "Search prizes");
		stackPanel.Children.Add(Muted("Search the skins and bundles you don't own"));
		stackPanel.Children.Add(search);
		WrapPanel kinds = new WrapPanel();
		stackPanel.Children.Add(kinds);
		WrapPanel cards = new WrapPanel();
		stackPanel.Children.Add(cards);
		TextBlock more = Muted("", new Thickness(0.0, 4.0, 0.0, 0.0));
		stackPanel.Children.Add(more);
		if (state.Prizes.All((ShopClient.Prize p) => p.Type != _prizeKind))
		{
			_prizeKind = "All";
		}
		search.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			Show();
		};
		Count();
		Kinds();
		Show();
		return GamblePanel(stackPanel);
		void Count()
		{
			count.Text = $"{_wheel.Count} of {state.MaxPrizes} on your wheel";
		}
		void Kinds()
		{
			kinds.Children.Clear();
			foreach (string kind in state.Prizes.Select((ShopClient.Prize p) => p.Type).Distinct().Prepend("All"))
			{
				kinds.Children.Add(GambleChoice((kind == "All") ? "All" : (kind + "s"), kind == _prizeKind, () =>
				{
					_prizeKind = kind;
					Kinds();
					Show();
				}));
			}
		}
		void Show()
		{
			cards.Children.Clear();
			string words = search.Text.Trim();
			List<ShopClient.Prize> list = (from p in state.Prizes
				where (_prizeKind == "All" || p.Type == _prizeKind) && (words.Length == 0 || p.Name.Contains(words, StringComparison.OrdinalIgnoreCase))
				orderby _wheel.Contains(p) descending
				select p).ToList();
			foreach (ShopClient.Prize item in list.Take(60))
			{
				cards.Children.Add(PrizeCard(item, state.MaxPrizes, Count));
			}
			TextBlock textBlock = more;
			string text;
			if (list.Count != 0)
			{
				text = ((list.Count > 60) ? $"Showing 60 of {list.Count:N0}. Search to find the rest." : "");
			}
			else
			{
				text = "Nothing matches.";
			}
			textBlock.Text = text;
		}
	}

	private Button PrizeCard(ShopClient.Prize prize, int most, Action changed)
	{
		StackPanel stackPanel = new StackPanel
		{
			Width = 118.0
		};
		stackPanel.Children.Add(PrizeIcon(prize, 96.0));
		TextBlock textBlock = Words(prize.Name, 12.5, FontWeights.SemiBold);
		textBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		textBlock.TextAlignment = TextAlignment.Center;
		textBlock.Margin = new Thickness(0.0, 7.0, 0.0, 0.0);
		stackPanel.Children.Add(textBlock);
		TextBlock odds = Muted("", new Thickness(0.0));
		odds.TextAlignment = TextAlignment.Center;
		stackPanel.Children.Add(odds);
		Button card = MakeButton("", null);
		card.Content = stackPanel;
		card.Padding = new Thickness(8.0, 10.0, 8.0, 9.0);
		card.Margin = new Thickness(0.0, 0.0, 10.0, 10.0);
		AutomationProperties.SetName(card, prize.Name);
		card.Click += (object _, RoutedEventArgs _) =>
		{
			if (!_wheel.Remove(prize))
			{
				if (_wheel.Count >= most)
				{
					ShowToast($"The wheel holds {most}. Take one off first.");
					return;
				}
				_wheel.Add(prize);
			}
			SaveWheel();
			Paint();
			changed();
		};
		Paint();
		return card;
		void Paint()
		{
			bool flag = _wheel.Contains(prize);
			odds.Text = (flag ? "On the wheel" : OddsOf(prize.Chance));
			odds.SetResourceReference(TextBlock.ForegroundProperty, flag ? "GoodBrush" : "MutedBrush");
			card.SetResourceReference(Control.BackgroundProperty, flag ? "LineHiBrush" : "RaisedBrush");
		}
	}

	private static Point PegAt(int row, int index)
	{
		return new Point(280.0 + ((double)index - (double)(row + 2) / 2.0) * 43.07692307692308, 46.0 + (double)row * 33.0);
	}

	private static Color PayColor(double pay)
	{
		if (!(pay >= 10.0))
		{
			if (!(pay >= 3.0))
			{
				if (!(pay > 1.0))
				{
					if (pay != 1.0)
					{
						return Color.FromRgb(76, 91, 143);
					}
					return Color.FromRgb(91, 184, 201);
				}
				return Color.FromRgb(byte.MaxValue, 200, 61);
			}
			return Color.FromRgb(byte.MaxValue, 138, 61);
		}
		return Color.FromRgb(byte.MaxValue, 77, 109);
	}

	private UIElement PegGame(ShopClient.GameState state)
	{
		_wheelFace = null;
		double[] array = state.PegPays[_pegRisk];
		_pegBoard = new Canvas
		{
			Width = 560.0,
			Height = 520.0
		};
		for (int i = 0; i < 12; i++)
		{
			for (int j = 0; j <= i + 2; j++)
			{
				Point point = PegAt(i, j);
				Ellipse element = new Ellipse
				{
					Width = 9.0,
					Height = 9.0,
					Fill = Ink(215, Colors.White)
				};
				Canvas.SetLeft(element, point.X - 4.5);
				Canvas.SetTop(element, point.Y - 4.5);
				_pegBoard.Children.Add(element);
			}
		}
		_pegSlots.Clear();
		for (int k = 0; k < array.Length; k++)
		{
			Border border = new Border
			{
				Width = 38.07692307692308,
				Height = 40.0,
				CornerRadius = new CornerRadius(8.0),
				Background = new SolidColorBrush(PayColor(array[k])),
				RenderTransformOrigin = new Point(0.5, 0.5),
				RenderTransform = new ScaleTransform(),
				Child = new TextBlock
				{
					Text = $"{array[k]:0.#}×",
					FontSize = 13.0,
					FontWeight = FontWeights.Bold,
					Foreground = ((array[k] < 1.0) ? Brushes.White : Brushes.Black),
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				}
			};
			Canvas.SetLeft(border, (double)k * 43.07692307692308 + 2.5);
			Canvas.SetTop(border, 456.0);
			_pegBoard.Children.Add(border);
			_pegSlots.Add(border);
		}
		StackPanel stackPanel = new StackPanel();
		_gambleSay = Words("Drop a ball. The edges pay the most.", 17.0, FontWeights.Bold);
		_gambleSay.TextWrapping = TextWrapping.Wrap;
		_gambleSay.MinHeight = 46.0;
		stackPanel.Children.Add(_gambleSay);
		_gambleGo = GambleButton("Drop " + ((_pegBalls == 1) ? "" : $"{_pegBalls} balls for ") + "◈" + Bucks(_pegStake * _pegBalls), null);
		_gambleGo.Click += async (object _, RoutedEventArgs _) =>
		{
			await DropPegsAsync();
		};
		stackPanel.Children.Add(_gambleGo);
		stackPanel.Children.Add(Muted("BALLS", new Thickness(0.0, 18.0, 0.0, 8.0)));
		WrapPanel wrapPanel = new WrapPanel();
		int[] ballCounts = state.BallCounts;
		for (int num = 0; num < ballCounts.Length; num++)
		{
			int count = ballCounts[num];
			wrapPanel.Children.Add(GambleChoice(count.ToString(), count == _pegBalls, () =>
			{
				_pegBalls = count;
				BuildGamble();
			}));
		}
		stackPanel.Children.Add(wrapPanel);
		stackPanel.Children.Add(Muted("V-BUCKS A BALL", new Thickness(0.0, 10.0, 0.0, 8.0)));
		WrapPanel wrapPanel2 = new WrapPanel();
		ballCounts = state.Stakes;
		foreach (int amount in ballCounts)
		{
			wrapPanel2.Children.Add(GambleChoice(Bucks(amount), amount == _pegStake, () =>
			{
				_pegStake = amount;
				BuildGamble();
			}));
		}
		stackPanel.Children.Add(wrapPanel2);
		stackPanel.Children.Add(Muted("RISK", new Thickness(0.0, 10.0, 0.0, 8.0)));
		WrapPanel wrapPanel3 = new WrapPanel();
		string[] array2 = new string[3] { "low", "medium", "high" };
		foreach (string risk in array2)
		{
			wrapPanel3.Children.Add(GambleChoice(char.ToUpperInvariant(risk[0]) + risk.Substring(1), risk == _pegRisk, () =>
			{
				_pegRisk = risk;
				BuildGamble();
			}));
		}
		stackPanel.Children.Add(wrapPanel3);
		double value = array.Select((double pay, int slot) => pay * Lands(slot)).Sum();
		double value2 = array.Select((double pay, int slot) => (!(pay > 1.0)) ? 0.0 : Lands(slot)).Sum();
		stackPanel.Children.Add(Muted($"You get back more than you put in on {value2:P0} of drops. The top slots are 1 in {1.0 / (2.0 * Lands(0)):N0}. On average {value:P0} of what's played comes back.", new Thickness(0.0, 10.0, 0.0, 0.0)));
		return GambleColumns(_pegBoard, stackPanel);
		static double Lands(int slot)
		{
			double num2 = 1.0;
			for (int l = 0; l < slot; l++)
			{
				num2 = num2 * (double)(12 - l) / (double)(l + 1);
			}
			return num2 / Math.Pow(2.0, 12.0);
		}
	}

	private async Task DropPegsAsync()
	{
		if (_pegAsking || _games == null)
		{
			return;
		}
		Canvas board = _pegBoard;
		if (board == null)
		{
			return;
		}
		_pegAsking = (_gambleBusy = true);
		ShowGambleMoney();
		ShopClient.PegResult result;
		try
		{
			result = await _games.PegAsync(_pegStake, _pegRisk, _pegBalls);
		}
		catch (Exception ex) when ((ex is ShopException || ex is HttpRequestException || ex is TaskCanceledException || ex is InvalidOperationException || ex is JsonException) ? true : false)
		{
			Log.Write("gamble: " + ex.Message);
			SayGamble((ex is ShopException) ? ex.Message : "The backend didn't answer. Open this page again to see your V-Bucks.", "DangerBrush");
			_pegAsking = false;
			_gambleBusy = _pegsFalling > 0;
			ShowGambleMoney();
			return;
		}
		_gambleVbucks = result.Vbucks;
		_pegsOwed += result.Pays;
		_pegsFalling += result.Balls.Length;
		_pegAsking = false;
		SayGamble((result.Balls.Length == 1) ? "Dropping..." : $"Dropping {result.Balls.Length} balls...", "MutedBrush");
		ShowGambleMoney();
		await Task.WhenAll(((IEnumerable<ShopClient.PegBall>)result.Balls).Select((Func<ShopClient.PegBall, int, Task>)(async (ShopClient.PegBall ball, int index) =>
		{
			if (board.IsVisible && !_settings.ReducedMotion)
			{
				if (index > 0)
				{
					await Task.Delay(index * 190);
				}
				await FallAsync(board, ball);
			}
			_pegsOwed -= ball.Pays;
			_pegsFalling--;
			ShowGambleMoney();
		})));
		_gambleBusy = _pegsFalling > 0 || _pegAsking;
		ShowGambleMoney();
		int num = result.Pays - result.Stake;
		string value = ((result.Balls.Length == 1) ? $"{result.Balls[0].Multiplier:0.#}×" : $"{result.Balls.Length} balls");
		MainWindow mainWindow = this;
		string text;
		if (num > 0)
		{
			text = $"{value}: you're up {"◈"}{Bucks(num)}.";
		}
		else
		{
			text = ((num == 0) ? $"{value}: your {"◈"}{Bucks(result.Stake)} back." : $"{value}: {"◈"}{Bucks(result.Pays)} back, {"◈"}{Bucks(-num)} lost.");
		}
		mainWindow.SayGamble(text, (num > 0) ? "GoodBrush" : "PaperBrush");
		if (!_gambleBusy)
		{
			RefreshPlayerCardAsync();
		}
	}

	private async Task FallAsync(Canvas board, ShopClient.PegBall drawn)
	{
		Ellipse ball = new Ellipse
		{
			Width = 17.0,
			Height = 17.0,
			Fill = new RadialGradientBrush(Color.FromRgb(byte.MaxValue, 243, 196), Color.FromRgb(byte.MaxValue, 176, 31))
			{
				GradientOrigin = new Point(0.35, 0.3)
			}
		};
		Canvas.SetLeft(ball, 271.5);
		Canvas.SetTop(ball, 0.0);
		board.Children.Add(ball);
		DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames();
		DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames2 = new DoubleAnimationUsingKeyFrames();
		double num = 0.24;
		double num2 = 280.0;
		double num3 = 33.0;
		doubleAnimationUsingKeyFrames2.KeyFrames.Add(new EasingDoubleKeyFrame(num3 - 8.5, TimeSpan.FromSeconds(num), new QuadraticEase
		{
			EasingMode = EasingMode.EaseIn
		}));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(num2 - 8.5, TimeSpan.FromSeconds(num)));
		int[] path = drawn.Path;
		foreach (int num4 in path)
		{
			num2 += ((num4 == 1) ? 0.5 : (-0.5)) * 43.07692307692308;
			num3 += 33.0;
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(num2 - 8.5, TimeSpan.FromSeconds(num + 0.17)));
			doubleAnimationUsingKeyFrames2.KeyFrames.Add(new EasingDoubleKeyFrame(num3 - 33.0 - 15.0, TimeSpan.FromSeconds(num + 0.05), new QuadraticEase
			{
				EasingMode = EasingMode.EaseOut
			}));
			doubleAnimationUsingKeyFrames2.KeyFrames.Add(new EasingDoubleKeyFrame(num3 - 8.5, TimeSpan.FromSeconds(num += 0.17), new QuadraticEase
			{
				EasingMode = EasingMode.EaseIn
			}));
		}
		doubleAnimationUsingKeyFrames2.KeyFrames.Add(new EasingDoubleKeyFrame(num3 + 30.0, TimeSpan.FromSeconds(num + 0.14), new QuadraticEase
		{
			EasingMode = EasingMode.EaseIn
		}));
		TaskCompletionSource landed = new TaskCompletionSource();
		doubleAnimationUsingKeyFrames2.Completed += (object? _, EventArgs _) =>
		{
			landed.TrySetResult();
		};
		int hits = 0;
		Stopwatch fall = Stopwatch.StartNew();
		ball.LayoutUpdated += Hit;
		ball.BeginAnimation(Canvas.LeftProperty, doubleAnimationUsingKeyFrames);
		ball.BeginAnimation(Canvas.TopProperty, doubleAnimationUsingKeyFrames2);
		await Task.WhenAny(landed.Task, Task.Delay(4500));
		ball.LayoutUpdated -= Hit;
		board.Children.Remove(ball);
		if (drawn.Slot < _pegSlots.Count && _pegSlots[drawn.Slot].RenderTransform is ScaleTransform scaleTransform)
		{
			DoubleAnimation animation = new DoubleAnimation(1.22, 1.0, TimeSpan.FromMilliseconds(420L))
			{
				EasingFunction = new BackEase
				{
					EasingMode = EasingMode.EaseOut
				}
			};
			scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
		}
		void Hit(object? sender, EventArgs e)
		{
			if (hits < 12 && !(fall.Elapsed.TotalSeconds < 0.24 + (double)hits * 0.17))
			{
				hits = Math.Min(12, (int)((fall.Elapsed.TotalSeconds - 0.24) / 0.17) + 1);
				if (_settings.GambleSound && board.IsVisible)
				{
					GambleSounds.Peg();
				}
			}
		}
	}

	private void StartBannerDrift()
	{
		if (!_bannerDrifting && !_settings.ReducedMotion && !GameRunning)
		{
			_bannerDrifting = true;
			DoubleAnimation animation = new DoubleAnimation(1.0, 1.07, TimeSpan.FromSeconds(28L))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = new SineEase
				{
					EasingMode = EasingMode.EaseInOut
				}
			};
			BannerZoom.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			BannerZoom.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
		}
	}

	private void MaybeLoadHomeShop(bool force = false)
	{
		StartBannerDrift();
		if (!(_build == null) && BackendService.Current == BackendService.State.Ready)
		{
			string text = $"{_build.Root}|{_settings.PlayerName}|{DateTime.UtcNow:yyyyMMddHH}";
			if (force || (!(text == _homeShopFor) && !_homeShopLoading))
			{
				_homeShopFor = text;
				LoadHomeShopAsync();
			}
		}
	}

	private async Task LoadHomeShopAsync()
	{
		_homeShopLoading = true;
		try
		{
			if (await AccountRename.SyncAsync(_settings, BackendService.Port) != null)
			{
				HomeShopCard.Visibility = Visibility.Collapsed;
				_homeShopFor = null;
				return;
			}
			ShopClient shopClient = PlayerApi.For(_settings.PlayerName);
			if (shopClient == null)
			{
				HomeShopCard.Visibility = Visibility.Collapsed;
				return;
			}
			ShopState shopState = await shopClient.LoadAsync(CancellationToken.None);
			HomeShopVbucks.Text = $"{shopState.Vbucks:N0}";
			CardVbucks.Text = $"{shopState.Vbucks:N0}";
			List<ShopItem> list = (from i in shopState.Items
				orderby i.Section.Contains("feature", StringComparison.OrdinalIgnoreCase) descending, i.Owned, RarityRank(i.Rarity) descending, i.Price descending
				select i).DistinctBy((ShopItem i) => i.Name.Split(" (")[0].Trim().ToLowerInvariant()).Take(4).ToList();
			HomeShopTiles.Children.Clear();
			if (list.Count == 0)
			{
				HomeShopCard.Visibility = Visibility.Collapsed;
				return;
			}
			foreach (ShopItem item in list)
			{
				HomeShopTiles.Children.Add(HomeShopTile(item));
			}
			TextBlock homeShopSub = HomeShopSub;
			DateTimeOffset? refreshes = shopState.Refreshes;
			string text;
			if (refreshes.HasValue)
			{
				DateTimeOffset valueOrDefault = refreshes.GetValueOrDefault();
				text = "Featured today · new items in " + Until(valueOrDefault);
			}
			else
			{
				text = "Featured today";
			}
			homeShopSub.Text = text;
			HomeShopCard.Visibility = Visibility.Visible;
			if (!_settings.ReducedMotion)
			{
				HomeShopCard.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(400L)));
			}
		}
		catch (Exception ex)
		{
			Log.Write("home shop: " + ex.Message);
			HomeShopCard.Visibility = Visibility.Collapsed;
			_homeShopFor = null;
		}
		finally
		{
			_homeShopLoading = false;
		}
	}

	private static int RarityRank(string rarity)
	{
		switch (rarity.ToLowerInvariant())
		{
		case "legendary":
			return 5;
		case "icon":
		case "starwars":
		case "marvel":
		case "dc":
			return 4;
		case "epic":
			return 4;
		case "rare":
			return 3;
		case "uncommon":
			return 2;
		default:
			return 1;
		}
	}

	private FrameworkElement HomeShopTile(ShopItem item)
	{
		(Color Top, Color Bottom) tuple = RarityColors(item.Rarity);
		Color item2 = tuple.Top;
		Color item3 = tuple.Bottom;
		Grid grid = new Grid
		{
			Height = 118.0
		};
		grid.Children.Add(new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Background = new LinearGradientBrush(item2, item3, 90.0)
		});
		Image image = new Image
		{
			Stretch = Stretch.Uniform,
			Margin = new Thickness(4.0, 4.0, 4.0, 0.0),
			Opacity = 0.0
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		grid.Children.Add(image);
		LoadShopImageAsync(item, image);
		Border border = new Border
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			CornerRadius = new CornerRadius(0.0, 0.0, 10.0, 10.0),
			Padding = new Thickness(8.0, 14.0, 8.0, 6.0),
			Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(230, 0, 0, 0), 90.0)
		};
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = item.Name,
			Foreground = Brushes.White,
			FontWeight = FontWeights.Bold,
			FontSize = 12.0,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		};
		if (item.Owned)
		{
			stackPanel2.Children.Add(new TextBlock
			{
				Text = "OWNED",
				FontSize = 10.5,
				FontWeight = FontWeights.Bold,
				Foreground = new SolidColorBrush(Color.FromRgb(75, 227, 138))
			});
		}
		else
		{
			stackPanel2.Children.Add(new Image
			{
				Source = new BitmapImage(new Uri("pack://application:,,,/Assets/vbucks.png")),
				Width = 12.0,
				Height = 12.0
			});
			stackPanel2.Children.Add(new TextBlock
			{
				Text = item.Price.ToString("N0"),
				Foreground = Brushes.White,
				FontSize = 11.0,
				FontWeight = FontWeights.SemiBold,
				Margin = new Thickness(4.0, 0.0, 0.0, 0.0)
			});
		}
		stackPanel.Children.Add(stackPanel2);
		border.Child = stackPanel;
		grid.Children.Add(border);
		Border frame = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			BorderThickness = new Thickness(2.0),
			BorderBrush = Brushes.Transparent,
			Child = grid,
			Margin = new Thickness(0.0, 0.0, 8.0, 8.0),
			Cursor = Cursors.Hand,
			ToolTip = item.Name + " · " + item.Type
		};
		frame.MouseEnter += (object _, MouseEventArgs _) =>
		{
			frame.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
		};
		frame.MouseLeave += (object _, MouseEventArgs _) =>
		{
			frame.BorderBrush = Brushes.Transparent;
		};
		frame.Focusable = true;
		frame.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			NavShop.IsChecked = true;
		};
		HoverLift(frame);
		return frame;
	}

	private void OnHomeOpenShop(object sender, RoutedEventArgs e)
	{
		NavShop.IsChecked = true;
	}

	private void EnsureHosts()
	{
		string why = "";
		bool flag = _settings.FriendAddress.Length > 0;
		bool flag2 = !flag && _settings.HostServer && SelectedBuildHostable(out why);
		if (_settings.HostServer && !flag && !flag2 && HostRuntime.Host.Servers.Enabled)
		{
			Log.Write("servers: not starting match servers in the background: " + why);
		}
		if (HostRuntime.Host.Servers.Enabled != flag2)
		{
			HostRuntime.Host.SetHosting(flag2);
		}
	}

	private bool SelectedBuildHostable(out string why)
	{
		why = "";
		if (_pauseForDeletion)
		{
			why = "removing build";
			return false;
		}
		if (_build == null)
		{
			why = "no build selected";
			return false;
		}
		if (!_build.IsSupported)
		{
			why = "This build is menu only. Select another build for missions.";
			return false;
		}
		if (!File.Exists(_build.Exe))
		{
			why = "RewyndFN " + _build.Version + "'s game file isn't in its folder any more";
			return false;
		}
		if (!_hostChangedBuild && !ExeCheck.Intact(_build.Exe))
		{
			why = "RewyndFN " + _build.Version + "'s game file was changed (reinstall this build)";
			return false;
		}
		return true;
	}

	private void StopHosts()
	{
	}

	internal void BeginWarmWindow()
	{
	}

	internal void EndWarmWindow()
	{
	}

	private string ServerStateNow()
	{
		IReadOnlyList<ServerSlotView> slots = HostRuntime.Host.Servers.Slots;
		if (slots.Any((ServerSlotView slot) => slot.State == ServerState.Ready && (HostRuntime.Host.ServerPlayers(slot)?.Current ?? 0) == 0))
		{
			return "available";
		}
		if (slots.Any((ServerSlotView slot) => slot.State == ServerState.Ready))
		{
			return "inMatch";
		}
		if (slots.Any((ServerSlotView slot) => slot.State == ServerState.Registering && slot.Note.StartsWith("waiting for matchmaking ticket", StringComparison.Ordinal)))
		{
			return "ticket";
		}
		return "";
	}

	private void StartFriendStatus()
	{
		if (_friendStatusTimer == null)
		{
			_friendStatusTimer = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(5L)
			};
			_friendStatusTimer.Tick += async (object? _, EventArgs _) =>
			{
				await UpdateFriendStatusAsync();
			};
			_friendStatusTimer.Start();
			RefreshHostNav();
		}
	}

	private async Task UpdateFriendStatusAsync()
	{
		bool joined = _settings.FriendAddress.Length > 0;
		if (_hostAsking || (!joined && !_settings.HostForFriends))
		{
			return;
		}
		_hostAsking = true;
		try
		{
			(FriendsPlay.Picked, List<FriendsPlay.Picked>)? tuple = await FriendsPlay.StatusAsync(joined ? _settings.FriendAddress : $"127.0.0.1:{BackendService.Port}", _build?.Version, GameRunning, MyCustomSkins);
			if (joined)
			{
				_hostMisses = ((!tuple.HasValue) ? (_hostMisses + 1) : 0);
				if (tuple.HasValue)
				{
					(_hostPicked, _hostOthers) = tuple.GetValueOrDefault();
				}
			}
			else
			{
				List<FriendsPlay.HostedFriend> list = await FriendsPlay.FriendsAsync(BackendService.Port);
				if (list != null)
				{
					_hostFriends = list;
				}
			}
		}
		finally
		{
			_hostAsking = false;
		}
		RefreshHostPage();
	}

	private void OpenHostPage()
	{
		PageHostFriends.ScrollToTop();
		_hostShown = "";
		RefreshFriendsPlay();
		RefreshRadminPeers();
		UpdateFriendStatusAsync();
	}

	private static string SeasonName(string? build)
	{
		if (build != null)
		{
			SeasonInfo seasonInfo = ReTilted.Launcher.Services.BuildDetector.GuessSeason(build);
			if ((object)seasonInfo == null)
			{
				return "";
			}
			return seasonInfo.Display;
		}
		return "";
	}

	private bool SameBuild(string? theirs)
	{
		if (theirs != null && !(_build == null))
		{
			return string.Equals(theirs, _build.Version, StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private HostIssue SkinsIssue(string title, string fix)
	{
		return new HostIssue(title, new string[2] { "Everyone in a match needs the same game files: custom skins on for all of you, or off for all of you.", fix }, (MyCustomSkins == true) ? "Turn mine off" : "Turn mine on", () =>
		{
			BuildInfo build = _build;
			if ((object)build != null)
			{
				ToggleCustomSkins(build.Root);
			}
		});
	}

	private List<HostIssue> HostProblems()
	{
		List<HostIssue> list = new List<HostIssue>();
		if (_settings.FriendAddress.Length > 0)
		{
			if (_hostMisses >= 3)
			{
				list.Add(new HostIssue("Can't reach " + _settings.FriendName + "'s RewyndFN", new string[3]
				{
					"Ask " + _settings.FriendName + " if RewyndFN is open on their PC and Host with Friends says they are hosting.",
					"On Radmin VPN or Hamachi: both of you need the same one on, in the same network.",
					"They restarted hosting or made a new code? Leave, then join with the new one."
				}, "Leave", () =>
				{
					OnJoinFriend(this, new RoutedEventArgs());
				}));
			}
			else
			{
				FriendsPlay.Picked hostPicked = _hostPicked;
				if ((object)hostPicked != null)
				{
					string build = hostPicked.Build;
					if (build != null && !SameBuild(build))
					{
						list.Add(new HostIssue($"{_settings.FriendName} picked RewyndFN {build}, you picked {_build.Version}", new string[1] { $"Friends only find each other on the same version. Pick RewyndFN {build} in your Library, or ask {_settings.FriendName} to pick {_build.Version}." }, "Open Library", () =>
						{
							NavLibrary.IsChecked = true;
						}));
						goto IL_0717;
					}
				}
				if (SkinsDiffer(_hostPicked?.Build, _hostPicked?.CustomSkins))
				{
					list.Add(SkinsIssue($"{_settings.FriendName}'s custom skins are {((MyCustomSkins == true) ? "off" : "on")}, yours are {((MyCustomSkins == true) ? "on" : "off")}", $"Switch yours {((MyCustomSkins == true) ? "off" : "on")}, or ask {_settings.FriendName} to switch theirs."));
				}
			}
		}
		else
		{
			string hostProblem = _hostProblem;
			if (hostProblem != null)
			{
				bool flag = hostProblem.Contains("CGNAT", StringComparison.Ordinal);
				bool flag2 = flag || hostProblem.Contains("UPnP", StringComparison.Ordinal);
				string text;
				if (flag)
				{
					text = "Your internet provider blocks direct hosting";
				}
				else
				{
					text = (flag2 ? "Your router didn't open the way in" : "Hosting didn't start");
				}
				string title = text;
				string[] fix;
				if (flag)
				{
					fix = new string[3] { "Many homes share one connection at your provider, so nobody can reach yours directly.", "Use Radmin VPN or Hamachi (free): install the same one on your PC and your friends', make a network in it, and have everyone join it.", "Then press Start hosting again. Friends on that network don't even need the code." };
				}
				else
				{
					fix = ((!flag2) ? new string[2] { hostProblem, "Wait until Home says \"Backend online\", then press Start hosting again. Still stuck? Open Logs and send them to Sact." } : new string[2] { "Easiest: Radmin VPN or Hamachi (free) on your PC and your friends', everyone in the same network, then Start hosting again. No router settings needed.", "Or turn on UPnP in your router's settings (often under Advanced or NAT), restart RewyndFN and try again." });
				}
				list.Add(new HostIssue(title, fix, flag2 ? "Get Radmin VPN" : "Open Logs", flag2 ? new Action(OpenRadminSite) : ((Action)(() =>
				{
					NavLogs.IsChecked = true;
				}))));
			}
			if (_settings.HostForFriends || _hostProblem != null)
			{
				if (BackendService.Current == BackendService.State.Failed)
				{
					list.Add(new HostIssue("RewyndFN's backend isn't running", new string[1] { "Friends can't join without it. Close RewyndFN and open it again. If it stays red on Home, open Logs and send them to Sact." }, "Open Logs", () =>
					{
						NavLogs.IsChecked = true;
					}));
				}
				string why;
				if (_build == null)
				{
					list.Add(new HostIssue("No RewyndFN version picked", new string[1] { "Pick the season you all want to play in your Library." }, "Open Library", () =>
					{
						NavLibrary.IsChecked = true;
					}));
				}
				else if (!SelectedBuildHostable(out why))
				{
					list.Add(new HostIssue("RewyndFN " + _build.Version + " can't host a match on this PC", new string[2]
					{
						char.ToUpperInvariant(why[0]) + why.Substring(1) + ".",
						"Pick another version, or verify or reinstall this one in your Library."
					}, "Open Library", () =>
					{
						NavLibrary.IsChecked = true;
					}));
				}
				List<FriendsPlay.HostedFriend> list2 = _hostFriends.Where((FriendsPlay.HostedFriend f) => (f.Online || f.Launcher) && !SameBuild(f.Build)).ToList();
				if (list2.Count > 0)
				{
					list.Add(new HostIssue((list2.Count == 1) ? $"{list2[0].Name} picked RewyndFN {list2[0].Build}, you picked {_build.Version}" : $"{list2.Count} friends picked another version than yours ({_build.Version})", new string[1] { "Friends only find each other on the same version. Ask them to pick yours, or change yours in your Library." }, "Open Library", () =>
					{
						NavLibrary.IsChecked = true;
					}));
				}
				List<string> list3 = FriendsWithOtherSkins();
				if (list3.Count > 0)
				{
					list.Add(SkinsIssue($"Custom skins are {((MyCustomSkins == true) ? "on" : "off")} for you and {((MyCustomSkins == true) ? "off" : "on")} for {string.Join(", ", list3)}", $"Ask them to switch theirs {((MyCustomSkins == true) ? "on" : "off")}, or switch yours {((MyCustomSkins == true) ? "off" : "on")}."));
				}
			}
		}
		goto IL_0717;
		IL_0717:
		return list;
	}

	private void RefreshHostPage()
	{
		if (HostHero == null)
		{
			return;
		}
		RefreshHostNav();
		if (PageHostFriends.Visibility != Visibility.Visible)
		{
			return;
		}
		bool flag = _settings.FriendAddress.Length > 0;
		List<HostIssue> list = HostProblems();
		int num = ((!flag) ? Enumerable.Count(_hostFriends, (FriendsPlay.HostedFriend f) => f.Online || f.Launcher) : 0);
		InlineArray15<object> buffer = default;
		buffer[0] = flag;
		buffer[1] = _settings.HostForFriends;
		buffer[2] = _friendsBusy;
		buffer[3] = _inviteCode != null;
		buffer[4] = _hostRoute;
		buffer[5] = _build?.Version;
		buffer[6] = MyCustomSkins;
		buffer[7] = GameRunning;
		buffer[8] = _hostMisses >= 3;
		buffer[9] = _hostPicked;
		buffer[10] = string.Join(",", _hostOthers);
		buffer[11] = string.Join(",", _hostFriends);
		buffer[12] = string.Join(",", list.Select((HostIssue p) => p.Title));
		buffer[13] = BackendService.Current;
		buffer[14] = _settings.FriendName;
		string text = string.Join("|", (ReadOnlySpan<object?>)buffer);
		if (text == _hostShown)
		{
			return;
		}
		_hostShown = text;
		string text2;
		string text3;
		string text4;
		Color color;
		if (!_friendsBusy)
		{
			if (!flag || _hostMisses < 3)
			{
				if (!flag)
				{
					if (_hostProblem == null || _settings.HostForFriends)
					{
						if (!_settings.HostForFriends || num <= 0)
						{
							if (!_settings.HostForFriends)
							{
								Color hostGrey = HostGrey;
								text2 = "START HOSTING";
								text3 = "Your PC runs the match, your friends join with a code. It takes about a minute to set up.";
								text4 = "HOST WITH FRIENDS";
								color = hostGrey;
							}
							else
							{
								Color hostPurple = HostPurple;
								text2 = "STOP HOSTING";
								text3 = "Copy your code and send it to a friend. You get a pop-up to let them in.";
								text4 = "HOSTING, WAITING FOR FRIENDS";
								color = hostPurple;
							}
						}
						else
						{
							Color hostGreen = HostGreen;
							string text5 = ((num == 1) ? "1 FRIEND CONNECTED" : $"{num} FRIENDS CONNECTED");
							string text6 = "You're hosting" + ((_hostRoute != null) ? (" through " + _hostRoute) : "") + ". Press Play when everyone is on the same season.";
							text2 = "STOP HOSTING";
							text3 = text6;
							text4 = text5;
							color = hostGreen;
						}
					}
					else
					{
						Color hostRed = HostRed;
						text2 = "TRY AGAIN";
						text3 = "Something is in the way. Here is what it is and how to fix it.";
						text4 = "NOT HOSTING YET";
						color = hostRed;
					}
				}
				else
				{
					Color hostBlue = HostBlue;
					string text6 = "CONNECTED TO " + _settings.FriendName.ToUpperInvariant();
					string text7 = _hostPicked?.Build;
					string text5 = ((text7 != null) ? (_settings.FriendName + " picked RewyndFN " + text7 + ". Pick the same one, press Play and meet in the lobby.") : "Pick the same RewyndFN version as them, press Play and meet in the lobby.");
					text2 = "LEAVE";
					text3 = text5;
					text4 = text6;
					color = hostBlue;
				}
			}
			else
			{
				Color hostRed2 = HostRed;
				string text5 = _settings.FriendName + "'s RewyndFN doesn't answer right now.";
				text2 = "LEAVE";
				text3 = text5;
				text4 = "NOT CONNECTED";
				color = hostRed2;
			}
		}
		else
		{
			Color hostGold = HostGold;
			string text5 = (flag ? "One moment." : "Opening the way in and making your code. This can take up to half a minute.");
			text2 = "ONE MOMENT";
			text3 = text5;
			text4 = "WORKING ON IT...";
			color = hostGold;
		}
		HostHeadline.Text = text4;
		HostSub.Text = text3;
		HostButtonText.Text = text2;
		HostButton.IsEnabled = !_friendsBusy;
		HostHero.BorderBrush = new LinearGradientBrush(color, Color.FromArgb(64, color.R, color.G, color.B), 0.0);
		HostHero.Background = new LinearGradientBrush(Mix(color, 0.34), Mix(color, 0.1), 0.0);
		HostOrb.Fill = new LinearGradientBrush(Lighter(color), color, 90.0);
		HostPulse.Fill = new RadialGradientBrush(color, Color.FromArgb(0, color.R, color.G, color.B));
		PulseHost(color != HostGrey);
		HostIssues.Children.Clear();
		foreach (HostIssue item in list)
		{
			HostIssues.Children.Add(IssueCard(item));
		}
		HostFriendsList.Children.Clear();
		if (flag)
		{
			HostFriendsTitle.Text = "WHO'S HERE";
			FriendsPlay.Picked hostPicked = _hostPicked;
			if ((object)hostPicked != null)
			{
				UIElementCollection children = HostFriendsList.Children;
				string name = ((hostPicked.Name.Length > 0) ? hostPicked.Name : _settings.FriendName);
				bool connected = _hostMisses < 3;
				string doing;
				if (hostPicked.Playing)
				{
					doing = "In RewyndFN";
				}
				else
				{
					doing = (hostPicked.Connected ? "Launcher open" : "Away");
				}
				children.Add(FriendCard(name, "HOST", connected, doing, hostPicked.Build, null, null, null));
			}
			foreach (FriendsPlay.Picked hostOther in _hostOthers)
			{
				UIElementCollection children2 = HostFriendsList.Children;
				string name2 = hostOther.Name;
				string tag = (hostOther.You ? "YOU" : null);
				bool connected2 = hostOther.Connected;
				string doing2;
				if (hostOther.Playing)
				{
					doing2 = "In RewyndFN";
				}
				else
				{
					doing2 = (hostOther.Connected ? "Launcher open" : "Not connected");
				}
				children2.Add(FriendCard(name2, tag, connected2, doing2, hostOther.Build, null, null, null));
			}
		}
		else
		{
			HostFriendsTitle.Text = "YOUR FRIENDS";
			foreach (FriendsPlay.HostedFriend item2 in _hostFriends.OrderByDescending((FriendsPlay.HostedFriend f) => f.Online || f.Launcher).ThenBy((FriendsPlay.HostedFriend f) => f.Name, StringComparer.OrdinalIgnoreCase))
			{
				UIElementCollection children3 = HostFriendsList.Children;
				string name3 = item2.Name;
				bool connected3 = item2.Online || item2.Launcher;
				string doing3;
				if (item2.InMatch)
				{
					doing3 = "In a match";
				}
				else if (item2.Online)
				{
					doing3 = "In the lobby";
				}
				else
				{
					doing3 = (item2.Launcher ? "Picking a season" : "Not connected");
				}
				children3.Add(FriendCard(name3, null, connected3, doing3, item2.Build, item2.Skins, item2.Vbucks, item2.Id));
			}
		}
		if (HostFriendsList.Children.Count == 0)
		{
			HostFriendsList.Children.Add(EmptyFriends());
		}
		HostFriendsCount.Text = ((flag || _hostFriends.Count == 0) ? "" : $"{num} of {_hostFriends.Count} connected");
		HostFriendsCount.Foreground = new SolidColorBrush((num > 0) ? HostGreen : HostGrey);
		BuildHostSteps(flag, num);
	}

	private void BuildHostSteps(bool joined, int connected)
	{
		HostSteps.Children.Clear();
		bool flag = _build != null;
		string text = _build?.Version ?? "";
		if (joined)
		{
			HostStepsTitle.Text = "HOW TO PLAY TOGETHER";
			HostStepsSub.Text = "You're on " + _settings.FriendName + "'s RewyndFN.";
			string text2 = _hostPicked?.Build;
			bool flag2 = ((text2 != null) & flag) && SameBuild(text2);
			Step(1, done: true, "Joined " + _settings.FriendName, "Their PC runs the match. Your own RewyndFN waits for you, untouched.");
			bool done = flag2;
			string text3 = _hostPicked?.Build;
			Step(2, done, "Pick the same season", (text3 != null) ? $"They picked RewyndFN {text3} ({SeasonName(text3)}). You picked {(flag ? text : "nothing yet")}." : "Ask which RewyndFN version they picked and choose it in your Library.", flag2 ? null : "Open Library", () =>
			{
				NavLibrary.IsChecked = true;
			});
			Step(3, GameRunning, "Press Play on Home", "RewyndFN opens and signs in to their RewyndFN by itself.");
			Step(4, done: false, "Party up", "In the lobby you're already friends. Take their invite, ready up, and you land in the same match.");
			ReadAgain(UpnpAgreementWindow.Role.Join);
			return;
		}
		HostStepsTitle.Text = "HOW TO HOST";
		HostStepsSub.Text = "Each step ticks itself off. Only you do this, your friends just paste the code.";
		List<(FriendsPlay.Vpn, string)> list = FriendsPlay.VpnsOn();
		bool flag3 = list.Count > 0;
		string value = string.Join(" and ", list.Select(((FriendsPlay.Vpn Vpn, string Address) vpn) => vpn.Vpn.Name));
		bool flag4 = _settings.HostForFriends && _inviteCode != null;
		Step(1, flag, "Pick the season you'll play", flag ? $"RewyndFN {text} · {SeasonName(text)}. Everyone needs this same version." : "Choose a RewyndFN version in your Library. Everyone needs the same one.", flag ? "Change" : "Open Library", () =>
		{
			NavLibrary.IsChecked = true;
		});
		bool done2 = flag4 | flag3;
		string text4;
		if (flag3)
		{
			text4 = $"{value} {((list.Count > 1) ? "are" : "is")} on, so RewyndFN uses {((list.Count > 1) ? "both. Friends need to be in the same network on either one." : "it. Friends need to be in the same network.")}";
		}
		else
		{
			text4 = (flag4 ? "Your router let RewyndFN in by itself. Nothing to set up." : "Nothing to do for most people: RewyndFN asks your router by itself (UPnP), after telling you what that means. If that doesn't work, Radmin VPN or Hamachi (free) does: install the same one on every PC and join one network.");
		}
		Step(2, done2, "Choose how friends reach you", text4, (flag3 | flag4) ? null : "Get Radmin VPN", OpenRadminSite);
		Step(3, flag4, "Press Start hosting", "If Windows asks about the firewall for Node or RewyndFN, press Allow. Without it friends can't get in.");
		Step(4, _hostFriends.Count > 0, "Send your code", "Press Copy code and paste it to a friend, on Discord for example. They open Host with Friends, paste it under Join a friend and press Join.", flag4 ? "Copy code" : null, () =>
		{
			OnCopyInvite(this, new RoutedEventArgs());
		});
		Step(5, _hostFriends.Count > 0, "Let them in", "A pop-up asks you about every new friend. Nobody gets in without your yes, not even with the code.");
		Step(6, connected > 0 && _hostFriends.Any((FriendsPlay.HostedFriend f) => f.Online), "Press Play, all of you", "Meet in the lobby (you're already friends in game), invite them to your party, and ready up. Keep RewyndFN open: your PC runs the match.");
		ReadAgain(UpnpAgreementWindow.Role.Host);
		void ReadAgain(UpnpAgreementWindow.Role role)
		{
			Button button = HostSmallButton("What is UPnP? Read the agreement", () =>
			{
				UpnpAgreementWindow.Read(this, role, BackendService.Port);
			});
			button.HorizontalAlignment = HorizontalAlignment.Left;
			button.Margin = new Thickness(46.0, 10.0, 0.0, 0.0);
			HostSteps.Children.Add(button);
		}
		void Step(int number, bool done, string title, string text5, string? button = null, Action? act = null)
		{
			HostSteps.Children.Add(StepRow(number, done, title, text5, button, act));
		}
	}

	private FrameworkElement StepRow(int number, bool done, string title, string text, string? button, Action? act)
	{
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 9.0, 0.0, 9.0)
		};
		Border element = new Border
		{
			Width = 32.0,
			Height = 32.0,
			CornerRadius = new CornerRadius(16.0),
			Margin = new Thickness(0.0, 1.0, 14.0, 0.0),
			VerticalAlignment = VerticalAlignment.Top,
			Background = (done ? new SolidColorBrush(HostGreen) : new SolidColorBrush(Color.FromArgb(48, HostPurple.R, HostPurple.G, HostPurple.B))),
			BorderBrush = new SolidColorBrush(done ? HostGreen : HostPurple),
			BorderThickness = new Thickness(1.5),
			Child = (done ? ((FrameworkElement)new System.Windows.Shapes.Path
			{
				Data = Geometry.Parse("M4,12.5 L9.5,18 L20,6.5"),
				Stroke = new SolidColorBrush(Color.FromRgb(5, 36, 18)),
				StrokeThickness = 3.0,
				StrokeStartLineCap = PenLineCap.Round,
				StrokeEndLineCap = PenLineCap.Round,
				StrokeLineJoin = PenLineJoin.Round,
				Stretch = Stretch.Uniform,
				Margin = new Thickness(8.0)
			}) : ((FrameworkElement)new TextBlock
			{
				Text = number.ToString(),
				FontWeight = FontWeights.Bold,
				FontSize = 14.0,
				Foreground = Brushes.White,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}))
		};
		DockPanel.SetDock(element, Dock.Left);
		dockPanel.Children.Add(element);
		if (button != null && act != null)
		{
			Button element2 = HostSmallButton(button, act);
			DockPanel.SetDock(element2, Dock.Right);
			dockPanel.Children.Add(element2);
		}
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(HostText(title, 15.0, FontWeights.Bold, Brushes.White));
		stackPanel.Children.Add(HostText(text, 13.0, FontWeights.Normal, new SolidColorBrush(Color.FromRgb(185, 189, 202)), new Thickness(0.0, 2.0, 0.0, 0.0)));
		dockPanel.Children.Add(stackPanel);
		return dockPanel;
	}

	private Border IssueCard(HostIssue issue)
	{
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(HostText(issue.Title, 16.5, FontWeights.Bold, Brushes.White));
		string[] fix = issue.Fix;
		foreach (string text in fix)
		{
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 5.0, 0.0, 0.0)
			};
			Ellipse element = new Ellipse
			{
				Width = 6.0,
				Height = 6.0,
				Fill = new SolidColorBrush(HostRed),
				Margin = new Thickness(2.0, 7.0, 11.0, 0.0),
				VerticalAlignment = VerticalAlignment.Top
			};
			DockPanel.SetDock(element, Dock.Left);
			dockPanel.Children.Add(element);
			dockPanel.Children.Add(HostText(text, 13.5, FontWeights.Normal, new SolidColorBrush(Color.FromRgb(243, 214, 218))));
			stackPanel.Children.Add(dockPanel);
		}
		DockPanel dockPanel2 = new DockPanel();
		if ((object)issue != null)
		{
			string button = issue.Button;
			if (button != null)
			{
				Action action = issue.Do;
				if (action != null)
				{
					Button button2 = HostSmallButton(button, action);
					button2.Background = new SolidColorBrush(HostRed);
					button2.Foreground = Brushes.White;
					button2.FontWeight = FontWeights.Bold;
					DockPanel.SetDock(button2, Dock.Right);
					dockPanel2.Children.Add(button2);
				}
			}
		}
		dockPanel2.Children.Add(stackPanel);
		return new Border
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
			Padding = new Thickness(22.0, 16.0, 18.0, 16.0),
			CornerRadius = new CornerRadius(16.0),
			BorderThickness = new Thickness(1.5),
			BorderBrush = new SolidColorBrush(HostRed),
			Background = new LinearGradientBrush(Color.FromRgb(74, 20, 32), Color.FromRgb(36, 16, 24), 0.0),
			Child = dockPanel2
		};
	}

	private Border FriendCard(string name, string? tag, bool connected, string doing, string? build, int? skins, long? vbucks, string? id)
	{
		Color color = (connected ? HostGreen : HostGrey);
		StackPanel stackPanel = new StackPanel();
		SeasonInfo seasonInfo = ((build == null) ? null : ReTilted.Launcher.Services.BuildDetector.GuessSeason(build));
		Grid grid = new Grid
		{
			Height = 84.0
		};
		grid.Children.Add(RoundedArt(Art(seasonInfo?.KeyArt ?? "keyart-astronaut.jpg", 640), new CornerRadius(14.0, 14.0, 0.0, 0.0), connected ? 1.0 : 0.35, AlignmentY.Top));
		grid.Children.Add(new Border
		{
			CornerRadius = new CornerRadius(14.0, 14.0, 0.0, 0.0),
			Background = new LinearGradientBrush(Color.FromArgb(32, 0, 0, 0), Color.FromArgb(216, 12, 14, 22), 90.0)
		});
		StackPanel stackPanel2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(16.0, 0.0, 16.0, 8.0)
		};
		stackPanel2.Children.Add(HostText(seasonInfo?.Short ?? "NO SEASON PICKED YET", 17.0, FontWeights.Bold, Brushes.White));
		if (build != null)
		{
			stackPanel2.Children.Add(HostText("RewyndFN " + build + ((SameBuild(build) || !connected) ? "" : "  ·  not yours"), 12.0, FontWeights.SemiBold, new SolidColorBrush((SameBuild(build) || !connected) ? Color.FromRgb(213, 216, 226) : HostGold)));
		}
		grid.Children.Add(stackPanel2);
		stackPanel.Children.Add(grid);
		StackPanel stackPanel3 = new StackPanel
		{
			Margin = new Thickness(16.0, 12.0, 16.0, 14.0)
		};
		DockPanel dockPanel = new DockPanel();
		Border element = new Border
		{
			CornerRadius = new CornerRadius(9.0),
			Padding = new Thickness(9.0, 3.0, 9.0, 3.0),
			Background = new SolidColorBrush(Color.FromArgb(48, color.R, color.G, color.B)),
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			Child = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Children = 
				{
					(UIElement)new Ellipse
					{
						Width = 7.0,
						Height = 7.0,
						Fill = new SolidColorBrush(color),
						VerticalAlignment = VerticalAlignment.Center,
						Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
					},
					(UIElement)HostText(doing, 11.5, FontWeights.Bold, new SolidColorBrush(connected ? Lighter(color) : Color.FromRgb(169, 174, 188)))
				}
			}
		};
		DockPanel.SetDock(element, Dock.Right);
		dockPanel.Children.Add(element);
		StackPanel stackPanel4 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel4.Children.Add(new TextBlock
		{
			Text = name,
			FontSize = 16.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			TextTrimming = TextTrimming.CharacterEllipsis,
			MaxWidth = 130.0,
			VerticalAlignment = VerticalAlignment.Center,
			ToolTip = name
		});
		if (tag != null)
		{
			stackPanel4.Children.Add(new Border
			{
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(6.0, 1.0, 6.0, 1.0),
				Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
				Background = new SolidColorBrush(HostBlue),
				VerticalAlignment = VerticalAlignment.Center,
				Child = HostText(tag, 10.0, FontWeights.ExtraBold, Brushes.White)
			});
		}
		dockPanel.Children.Add(stackPanel4);
		stackPanel3.Children.Add(dockPanel);
		if (skins.HasValue || vbucks.HasValue || id != null)
		{
			DockPanel dockPanel2 = new DockPanel
			{
				Margin = new Thickness(0.0, 11.0, 0.0, 0.0)
			};
			if (id != null)
			{
				Button button = HostSmallButton("Remove", () =>
				{
					RemoveHostedFriendAsync(id, name);
				});
				button.Padding = new Thickness(10.0, 4.0, 10.0, 4.0);
				button.FontSize = 11.5;
				button.ToolTip = name + " has to ask you again to come back";
				DockPanel.SetDock(button, Dock.Right);
				dockPanel2.Children.Add(button);
			}
			StackPanel stackPanel5 = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			stackPanel5.Children.Add(Number((!skins.HasValue) ? "-" : skins.GetValueOrDefault().ToString("N0"), "skins", null));
			stackPanel5.Children.Add(Number((!vbucks.HasValue) ? "-" : vbucks.GetValueOrDefault().ToString("N0"), "V-Bucks", "vbucks.png"));
			dockPanel2.Children.Add(stackPanel5);
			stackPanel3.Children.Add(dockPanel2);
		}
		stackPanel.Children.Add(stackPanel3);
		return new Border
		{
			Width = 318.0,
			Margin = new Thickness(0.0, 0.0, 12.0, 12.0),
			CornerRadius = new CornerRadius(15.0),
			BorderThickness = new Thickness(1.5),
			Child = stackPanel,
			BorderBrush = new SolidColorBrush(connected ? HostGreen : Color.FromArgb(96, color.R, color.G, color.B)),
			Background = new SolidColorBrush(Color.FromArgb(230, 18, 21, 32))
		};
		static FrameworkElement Number(string value, string what, string? icon)
		{
			StackPanel stackPanel6 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Margin = new Thickness(0.0, 0.0, 16.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			if (icon != null)
			{
				stackPanel6.Children.Add(new Image
				{
					Source = Art(icon, 40),
					Width = 16.0,
					Height = 16.0,
					Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
					VerticalAlignment = VerticalAlignment.Center
				});
			}
			stackPanel6.Children.Add(HostText(value, 14.0, FontWeights.Bold, Brushes.White));
			if (icon == null)
			{
				stackPanel6.Children.Add(HostText(what, 12.5, FontWeights.Normal, new SolidColorBrush(Color.FromRgb(169, 174, 188)), new Thickness(5.0, 1.0, 0.0, 0.0)));
			}
			else
			{
				stackPanel6.ToolTip = what;
			}
			return stackPanel6;
		}
	}

	private Border EmptyFriends()
	{
		return new Border
		{
			CornerRadius = new CornerRadius(15.0),
			BorderThickness = new Thickness(1.5),
			Padding = new Thickness(22.0, 18.0, 22.0, 18.0),
			Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(112, HostPurple.R, HostPurple.G, HostPurple.B)),
			Background = new SolidColorBrush(Color.FromArgb(200, 18, 21, 32)),
			Child = HostText(_settings.HostForFriends ? "Nobody has joined yet. Send your code, and each friend shows up here with the season they picked." : "Start hosting and send your code. Each friend shows up here, with the season they picked, their skins and their V-Bucks.", 13.5, FontWeights.SemiBold, new SolidColorBrush(Color.FromRgb(198, 202, 214)))
		};
	}

	private async Task RemoveHostedFriendAsync(string id, string name)
	{
		if (LauncherDialog.Ask(this, "Remove " + name + "?", name + " can't play on your RewyndFN any more until they ask again with your code and you let them in. What they earned here stays.", "Remove"))
		{
			try
			{
				await FriendsPlay.RemoveFriendAsync(BackendService.Port, id);
				_askedAbout.Remove(id);
				ShowToast(name + " was removed.");
			}
			catch (Exception ex)
			{
				ShowToast("Couldn't remove " + name + ": " + ex.Message);
			}
			await UpdateFriendStatusAsync();
		}
	}

	private void RefreshHostNav()
	{
		if (HostNavGlow == null)
		{
			return;
		}
		bool flag = _settings.FriendAddress.Length > 0;
		int num = ((!flag) ? Enumerable.Count(_hostFriends, (FriendsPlay.HostedFriend f) => f.Online || f.Launcher) : 0);
		HostNavBadge.Visibility = ((num <= 0) ? Visibility.Collapsed : Visibility.Visible);
		HostNavBadgeText.Text = num.ToString();
		Color color;
		if ((_hostProblem != null && !_settings.HostForFriends) || (flag && _hostMisses >= 3))
		{
			color = HostRed;
		}
		else if (num > 0)
		{
			color = HostGreen;
		}
		else
		{
			color = (flag ? HostBlue : HostPurple);
		}
		if (!(color == _hostNavColor))
		{
			_hostNavColor = color;
			Color color2 = ((color == HostPurple) ? HostBlue : Lighter(color));
			HostNavFrom.Color = color;
			HostNavMid.Color = color2;
			HostNavTo.Color = color;
			if (_settings.ReducedMotion)
			{
				HostNavGlow.BeginAnimation(UIElement.OpacityProperty, null);
				HostNavGlow.Opacity = 0.75;
				return;
			}
			HostNavBrush.BeginAnimation(LinearGradientBrush.StartPointProperty, new PointAnimation(new Point(-1.0, 0.0), new Point(1.0, 0.0), TimeSpan.FromSeconds(3.2))
			{
				RepeatBehavior = RepeatBehavior.Forever
			});
			HostNavBrush.BeginAnimation(LinearGradientBrush.EndPointProperty, new PointAnimation(new Point(1.0, 0.0), new Point(3.0, 0.0), TimeSpan.FromSeconds(3.2))
			{
				RepeatBehavior = RepeatBehavior.Forever
			});
			HostNavBrush.SpreadMethod = GradientSpreadMethod.Repeat;
			HostNavGlow.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.55, 1.0, TimeSpan.FromSeconds(1.6))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = new SineEase
				{
					EasingMode = EasingMode.EaseInOut
				}
			});
		}
	}

	private void PulseHost(bool on)
	{
		if (!on || _settings.ReducedMotion)
		{
			HostPulse.BeginAnimation(UIElement.OpacityProperty, null);
			HostPulse.Opacity = (on ? 0.6 : 0.0);
			return;
		}
		CubicEase easingFunction = new CubicEase
		{
			EasingMode = EasingMode.EaseOut
		};
		HostPulse.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.9, 0.0, TimeSpan.FromSeconds(1.8))
		{
			RepeatBehavior = RepeatBehavior.Forever,
			EasingFunction = easingFunction
		});
		DoubleAnimation animation = new DoubleAnimation(0.7, 1.55, TimeSpan.FromSeconds(1.8))
		{
			RepeatBehavior = RepeatBehavior.Forever,
			EasingFunction = easingFunction
		};
		HostPulseScale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
		HostPulseScale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
	}

	private void OnJoinCodeChanged(object sender, RoutedEventArgs e)
	{
		JoinCodeHint.Visibility = ((JoinCodeBox.Password.Length > 0) ? Visibility.Collapsed : Visibility.Visible);
	}

	private void OnJoinCodeKey(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Return)
		{
			OnJoinFriend(sender, e);
		}
	}

	private void OnGetRadmin(object sender, RoutedEventArgs e)
	{
		OpenRadminSite();
	}

	private void OnGetHamachi(object sender, RoutedEventArgs e)
	{
		try
		{
			Process.Start(new ProcessStartInfo(FriendsPlay.Vpns[1].Site)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("hamachi site: " + ex.Message);
		}
	}

	private static void OpenRadminSite()
	{
		try
		{
			Process.Start(new ProcessStartInfo("https://www.radmin-vpn.com/")
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("radmin site: " + ex.Message);
		}
	}

	private Button HostSmallButton(string text, Action act)
	{
		Button button = new Button();
		button.Content = text;
		button.Style = (Style)FindResource("GhostButton");
		button.Padding = new Thickness(14.0, 7.0, 14.0, 7.0);
		button.Margin = new Thickness(14.0, 0.0, 0.0, 0.0);
		button.VerticalAlignment = VerticalAlignment.Center;
		button.Click += (object _, RoutedEventArgs _) =>
		{
			act();
		};
		return button;
	}

	private static TextBlock HostText(string text, double size, FontWeight weight, Brush color, Thickness margin = default(Thickness))
	{
		return new TextBlock
		{
			Text = text,
			FontSize = size,
			FontWeight = weight,
			Foreground = color,
			Margin = margin,
			TextWrapping = TextWrapping.Wrap
		};
	}

	private static Color Lighter(Color c)
	{
		return Color.FromRgb((byte)Math.Min(255, c.R + 70), (byte)Math.Min(255, c.G + 45), (byte)Math.Min(255, c.B + 45));
	}

	private static Color Mix(Color c, double share)
	{
		return Color.FromRgb((byte)(18.0 + (double)(c.R - 18) * share), (byte)(20.0 + (double)(c.G - 20) * share), (byte)(30.0 + (double)(c.B - 30) * share));
	}

	private static long ExeStamp(string exe)
	{
		try
		{
			return File.GetLastWriteTimeUtc(exe).Ticks;
		}
		catch
		{
			return 0L;
		}
	}

	private static bool PlayableFiles(string root)
	{
		if (File.Exists(ExeOf(root)))
		{
			return ReTilted.Hosting.Builds.BuildDetector.HasGameContent(root);
		}
		return false;
	}

	private static string ExeOf(string root)
	{
		return ReTilted.Launcher.Services.BuildDetector.ClientPath(root);
	}

	private void RememberBuild(BuildInfo info)
	{
		if (ReTilted.Launcher.Services.BuildDetector.IsRemoved(info.Changelist))
		{
			return;
		}
		_settings.UnlinkedBuilds.RemoveAll((string root) => Settings.SameRoot(root, info.Root));
		LibraryBuild libraryBuild = _settings.Library.FirstOrDefault((LibraryBuild b) => Settings.SameRoot(b.Root, info.Root));
		if (libraryBuild == null)
		{
			List<LibraryBuild> library = _settings.Library;
			LibraryBuild libraryBuild2 = new LibraryBuild
			{
				Root = info.Root
			};
			libraryBuild = libraryBuild2;
			library.Add(libraryBuild2);
		}
		libraryBuild.Version = info.Version;
		libraryBuild.Changelist = info.Changelist;
		libraryBuild.Branch = info.Branch;
		libraryBuild.ExeStamp = ExeStamp(info.Exe);
		try
		{
			_settings.Save();
		}
		catch (Exception ex)
		{
			Log.Write("library save failed: " + ex.Message);
		}
	}

	private async void ForgetBuild(LibraryBuild entry)
	{
		string root = entry.Root;
		int cl = entry.Changelist;
		string value = ReTilted.Launcher.Services.BuildDetector.Lookup(cl)?.SeasonInfo.Display ?? ReTilted.Launcher.Services.BuildDetector.GuessSeason(entry.Version)?.Display ?? "Unknown season";
		string label = $"{value} · RewyndFN {entry.Version} · CL-{cl}";
		if (_deletingBuild)
		{
			return;
		}
		if (Busy())
		{
			ShowToast("Finish downloads, scans and launches, then close the active game first.");
			return;
		}
		int num = LauncherDialog.Show(this, "Remove RewyndFN " + entry.Version + "?", label + "\n\n" + root + "\n\nUnlink keeps all files and skips this folder in future scans. Delete build checks the size and asks again before permanently removing the folder.", LauncherDialog.Gold, 0, "Cancel", "Unlink", "Delete build…");
		if ((uint)(num - 1) > 1u)
		{
			return;
		}
		if (Busy() || !_settings.Library.Contains(entry) || entry.Root != root || entry.Changelist != cl)
		{
			ShowToast("Library changed. Try again.");
			return;
		}
		bool deleted = false;
		if (num == 2)
		{
			_deletingBuild = true;
			IsEnabled = false;
			try
			{
				ShowToast("Checking build files and size…");
				string[] protectedPaths = ProtectedPaths();
				BuildRemoval plan = await Task.Run(() => BuildRemoval.Inspect(root, protectedPaths));
				BuildInfo buildInfo = await ReTilted.Launcher.Services.BuildDetector.DetectAsync(plan.Root);
				if (buildInfo == null || buildInfo.Changelist != cl || !Settings.SameRoot(buildInfo.Root, plan.Root))
				{
					throw new IOException("The game files do not match this Library entry. Relink the correct build first.");
				}
				IsEnabled = true;
				if (LauncherDialog.Show(this, "Permanently delete this build?", $"{label}\n\n{plan.Size} across {plan.Files:N0} files\n{plan.Root}\n\nEvery file in this folder will be deleted, including mods and saves stored here. This skips the Recycle Bin and cannot be undone.", LauncherDialog.Red, 0, "Cancel", "Delete permanently") != 1)
				{
					return;
				}
				IsEnabled = false;
				if (Busy() || !_settings.Library.Contains(entry) || entry.Root != root || entry.Changelist != cl)
				{
					throw new IOException("The Library changed. Try again.");
				}
				if (Selected())
				{
					if (HostRuntime.Host.Servers.Slots.Any((ServerSlotView slot) => (HostRuntime.Host.ServerPlayers(slot)?.Current ?? 0) > 0))
					{
						throw new IOException("Players are connected. Wait for the match to end.");
					}
					_pauseForDeletion = true;
					EnsureHosts();
					int i = 0;
					while (HostingAny && i < 40)
					{
						await Task.Delay(250);
						i++;
					}
					if (HostingAny)
					{
						throw new IOException("The match server is still running. Try again later.");
					}
				}
				ShowToast("Deleting RewyndFN " + entry.Version + "…");
				protectedPaths = ProtectedPaths();
				await Task.Run(() =>
				{
					plan.Delete(protectedPaths);
				});
				deleted = true;
				if (_jobs.TryGetValue(cl, out BuildJob value2) && value2.Verify && Settings.SameRoot(value2.Root, root))
				{
					_jobs.Remove(cl);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Build removal stopped: " + ex.Message);
				LauncherDialog.Show(this, "Build removal stopped", ex.Message + "\n\nThe Library entry was kept. Check the folder before retrying.", LauncherDialog.Red, 0, "Close");
				return;
			}
			finally
			{
				IsEnabled = true;
				_deletingBuild = false;
				bool num2 = _pauseForDeletion && !deleted;
				_pauseForDeletion = false;
				if (num2)
				{
					EnsureHosts();
				}
			}
		}
		try
		{
			_settings.Unlink(entry, deleted);
		}
		catch (Exception ex2)
		{
			Log.Write("Unlink failed " + ex2.Message);
			if (!deleted)
			{
				ShowToast("Couldn't save the change. Your build is still linked.");
				return;
			}
			ShowToast("Files deleted, but the Library could not be saved. Unlink the missing entry.");
		}
		_selectionId++;
		if (_build != null && Settings.SameRoot(_build.Root, entry.Root))
		{
			StopHosts();
			_build = null;
			_buildProblem = Problem.NoBuild();
		}
		if (!_settings.Library.Contains(entry))
		{
			ShowToast(deleted ? ("Deleted " + label + " from disk.") : ("Removed RewyndFN " + entry.Version + " from the Library. Your game files are untouched."));
		}
		RefreshStatus();
		RefreshLibrary(force: true);
		bool Busy()
		{
			if (!_playStarting && !_libraryBusy && !_scanning)
			{
				if (Selected())
				{
					GameSession client = _client;
					if (client != null)
					{
						Process process = client.Process;
						if (process != null && !process.HasExited)
						{
							goto IL_0085;
						}
					}
				}
				return _jobs.Values.Any((BuildJob job) => job.State == JobState.Running);
			}
			goto IL_0085;
			IL_0085:
			return true;
		}
		string[] ProtectedPaths()
		{
			return (from x in _settings.Library
				where x != entry
				select x.Root).Concat(_settings.DownloadRoots.Values).Append(Paths.Data).Append(SeasonsRoot())
				.Append(Selected() ? "" : (_build?.Root ?? ""))
				.ToArray();
		}
		bool Selected()
		{
			if (_build != null)
			{
				return Settings.SameRoot(_build.Root, root);
			}
			return false;
		}
	}

	private async void SwitchToBuild(LibraryBuild entry)
	{
		if (_playStarting)
		{
			ShowToast("Wait for the game to start.");
			return;
		}
		if (!Directory.Exists(entry.Root))
		{
			ShowToast("That build's folder is gone. Remove it, or add it again from its new place.");
			return;
		}
		if (ReTilted.Launcher.Services.BuildDetector.PlayProfileFor(entry.Changelist, entry.Version) == null)
		{
			ShowToast($"RewyndFN doesn't know which season {entry.Version} (CL-{entry.Changelist}) is, so it can't start it.");
			return;
		}
		GameSession client = _client;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null && !process.HasExited)
			{
				ShowToast("Close the game first, then switch builds.");
				return;
			}
		}
		await LoadBuildAsync(entry.Root, quiet: false);
		if (_build?.Root == entry.Root)
		{
			NavHome.IsChecked = true;
		}
	}

	private string? BuildsFolder()
	{
		if (!string.IsNullOrEmpty(_settings.BuildsFolder))
		{
			if (!Directory.Exists(_settings.BuildsFolder))
			{
				return null;
			}
			return _settings.BuildsFolder;
		}
		string[] array = new string[2]
		{
			Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
			Environment.GetFolderPath(Environment.SpecialFolder.Personal)
		};
		foreach (string text in array)
		{
			string[] array2 = new string[3] { "RewyndFN Seasons", "RewyndFN Builds", "RewyndFN Versions" };
			foreach (string path in array2)
			{
				if (!string.IsNullOrEmpty(text))
				{
					string text2 = System.IO.Path.Combine(text, path);
					if (Directory.Exists(text2))
					{
						return text2;
					}
				}
			}
		}
		return null;
	}

	private static List<string> FindBuildRoots(string folder, int maxDepth = 5)
	{
		List<string> list = new List<string>();
		Queue<(string, int)> queue = new Queue<(string, int)>();
		queue.Enqueue((folder, 0));
		while (queue.Count > 0 && list.Count < 200)
		{
			var (text, num) = queue.Dequeue();
			if (PlayableFiles(text))
			{
				list.Add(text);
			}
			if (num >= maxDepth)
			{
				continue;
			}
			IEnumerable<string> enumerable;
			try
			{
				enumerable = Directory.EnumerateDirectories(text).ToList();
			}
			catch
			{
				continue;
			}
			foreach (string item in enumerable)
			{
				string fileName = System.IO.Path.GetFileName(item);
				if (fileName.Equals("FortniteGame", StringComparison.OrdinalIgnoreCase) || fileName.Equals("Engine", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				try
				{
					if ((File.GetAttributes(item) & FileAttributes.ReparsePoint) != 0 && !IsCloudFolder(item))
					{
						continue;
					}
				}
				catch
				{
					continue;
				}
				queue.Enqueue((item, num + 1));
			}
		}
		return list;
	}

	private static bool IsCloudFolder(string dir)
	{
		return dir.Contains("OneDrive", StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsCloudOnly(string file)
	{
		try
		{
			return (File.GetAttributes(file) & (FileAttributes)0x441000) != 0;
		}
		catch
		{
			return false;
		}
	}

	private async Task ScanBuildsFolderAsync(bool quiet)
	{
		if (_deletingBuild)
		{
			return;
		}
		if (!quiet)
		{
			if (_playStarting)
			{
				goto IL_0071;
			}
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					goto IL_0071;
				}
			}
		}
		int scan = ++_scanId;
		int selection = _selectionId;
		string folder = BuildsFolder();
		if (folder == null)
		{
			if (!quiet)
			{
				ShowToast("Pick your builds folder first.");
			}
			return;
		}
		_scanning = true;
		RefreshLibrary();
		int added = 0;
		int cloud = 0;
		List<string> roots = new List<string>();
		HashSet<string> invalid = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			roots = await Task.Run(() => FindBuildRoots(folder, 9));
			if (scan != _scanId)
			{
				return;
			}
			foreach (string root in roots)
			{
				if (_settings.IsUnlinked(root))
				{
					continue;
				}
				string text = ExeOf(root);
				LibraryBuild known = _settings.Library.FirstOrDefault((LibraryBuild b) => string.Equals(b.Root, root, StringComparison.OrdinalIgnoreCase));
				if (IsCloudOnly(text))
				{
					cloud++;
				}
				else
				{
					if (quiet && known != null && known.ExeStamp == ExeStamp(text))
					{
						continue;
					}
					BuildInfo info = null;
					try
					{
						info = await ReTilted.Launcher.Services.BuildDetector.DetectAsync(root);
					}
					catch (Exception ex)
					{
						Log.Write("scan: " + root + ": " + ex.Message);
					}
					if (scan != _scanId)
					{
						return;
					}
					if (info == null || ReTilted.Launcher.Services.BuildDetector.IsRemoved(info.Changelist))
					{
						invalid.Add(root);
						continue;
					}
					if (known == null)
					{
						added++;
					}
					RememberBuild(info);
					Log.Write("scan: " + info.Label + " at " + root);
				}
			}
		}
		catch (Exception ex2)
		{
			Log.Write("scan failed: " + ex2.Message);
		}
		if (scan != _scanId)
		{
			return;
		}
		_scanning = false;
		if (selection == _selectionId && !_playStarting)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					goto IL_05f9;
				}
			}
			if (_build == null || !PlayableFiles(_build.Root) || !quiet)
			{
				LibraryBuild libraryBuild = (from b in _settings.Library
					where !invalid.Contains(b.Root) && roots.Contains(b.Root, StringComparer.OrdinalIgnoreCase) && !IsCloudOnly(ExeOf(b.Root)) && File.Exists(ExeOf(b.Root)) && ReTilted.Launcher.Services.BuildDetector.PlayProfileFor(b.Changelist, b.Version) != null
					orderby string.Equals(_build?.Root, b.Root, StringComparison.OrdinalIgnoreCase) descending, b.Changelist == _build?.Changelist descending, ReTilted.Launcher.Services.BuildDetector.Match(b.Changelist) != null descending, b.Changelist descending
					select b).FirstOrDefault();
				if (libraryBuild != null)
				{
					await LoadBuildAsync(libraryBuild.Root, quiet: true);
				}
				else if (!quiet)
				{
					ShowToast("No playable local build found here. Selection unchanged.");
					RefreshLibrary(force: true);
					return;
				}
			}
		}
		goto IL_05f9;
		IL_0071:
		ShowToast("Close the game before switching folders.");
		return;
		IL_05f9:
		if (!quiet || added > 0)
		{
			MainWindow mainWindow = this;
			string text2;
			if (added > 0)
			{
				text2 = $"Found {added} new build{((added == 1) ? "" : "s")} in your builds folder.";
			}
			else
			{
				text2 = ((cloud > 0) ? $"No new builds. {cloud} build{((cloud == 1) ? " is" : "s are")} only in OneDrive's cloud: make {((cloud == 1) ? "it" : "them")} available offline first." : "No new builds in your builds folder.");
			}
			mainWindow.ShowToast(text2);
		}
		RefreshLibrary(force: true);
	}

	private void OnPickBuildsFolder()
	{
		if (!_playStarting)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					goto IL_0024;
				}
			}
			OpenFolderDialog openFolderDialog = new OpenFolderDialog
			{
				Title = "Pick the folder you keep your RewyndFN builds in"
			};
			string text = BuildsFolder();
			if (text != null)
			{
				openFolderDialog.InitialDirectory = text;
			}
			if (openFolderDialog.ShowDialog(this) == true)
			{
				_settings.BuildsFolder = openFolderDialog.FolderName;
				try
				{
					_settings.Save();
				}
				catch
				{
				}
				ScanBuildsFolderAsync(quiet: false);
			}
			return;
		}
		goto IL_0024;
		IL_0024:
		ShowToast("Close the game before switching folders.");
	}

	private UIElement FolderBar()
	{
		string text = BuildsFolder();
		Border border = new Border();
		border.CornerRadius = new CornerRadius(12.0);
		border.BorderThickness = new Thickness(1.0);
		border.Padding = new Thickness(16.0, 10.0, 10.0, 10.0);
		border.Margin = new Thickness(0.0, 22.0, 0.0, 0.0);
		border.MaxWidth = 760.0;
		border.HorizontalAlignment = HorizontalAlignment.Left;
		border.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
		border.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		DockPanel dockPanel = new DockPanel
		{
			LastChildFill = true
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(12.0, 0.0, 0.0, 0.0)
		};
		DockPanel.SetDock(stackPanel, Dock.Right);
		Button button = MakeButton((text == null) ? "Pick builds folder" : "Change", (object _, RoutedEventArgs _) =>
		{
			OnPickBuildsFolder();
		});
		button.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		stackPanel.Children.Add(button);
		if (text != null)
		{
			Button button2 = MakeButton(_scanning ? "Scanning..." : "Scan now", (object _, RoutedEventArgs _) =>
			{
				ScanBuildsFolderAsync(quiet: false);
			});
			button2.IsEnabled = !_scanning;
			stackPanel.Children.Add(button2);
		}
		dockPanel.Children.Add(stackPanel);
		StackPanel stackPanel2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock textBlock = new TextBlock
		{
			Text = "BUILDS FOLDER",
			FontSize = 11.0,
			FontWeight = FontWeights.Bold
		};
		textBlock.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
		TextBlock textBlock2 = new TextBlock
		{
			Text = (text ?? "Not set. Pick the folder you keep your builds in and every build inside is added for you."),
			FontSize = 13.0,
			TextTrimming = TextTrimming.CharacterEllipsis,
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0),
			ToolTip = text
		};
		textBlock2.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		stackPanel2.Children.Add(textBlock);
		stackPanel2.Children.Add(textBlock2);
		if (text != null)
		{
			try
			{
				stackPanel2.Children.Add(Muted($"{Sizes.Text(DiskSpace.Available(text))} free on {System.IO.Path.GetPathRoot(System.IO.Path.GetFullPath(text))}. Completed download archives are removed automatically."));
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				Log.Write("disk space: " + ex.Message);
			}
		}
		dockPanel.Children.Add(stackPanel2);
		border.Child = dockPanel;
		return border;
	}

	private void RefreshLibrary(bool force = false)
	{
		if (LibraryHost == null)
		{
			return;
		}
		DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(9, 10);
		defaultInterpolatedStringHandler.AppendFormatted(_build?.Root);
		defaultInterpolatedStringHandler.AppendLiteral("|");
		defaultInterpolatedStringHandler.AppendFormatted(_build?.Changelist);
		defaultInterpolatedStringHandler.AppendLiteral("|");
		defaultInterpolatedStringHandler.AppendFormatted(_libraryBusy);
		defaultInterpolatedStringHandler.AppendLiteral("|");
		defaultInterpolatedStringHandler.AppendFormatted(_librarySeason);
		defaultInterpolatedStringHandler.AppendLiteral("|");
		defaultInterpolatedStringHandler.AppendFormatted(_settings.Library.Count);
		defaultInterpolatedStringHandler.AppendLiteral("|");
		defaultInterpolatedStringHandler.AppendFormatted(_scanning);
		defaultInterpolatedStringHandler.AppendLiteral("|");
		defaultInterpolatedStringHandler.AppendFormatted(_settings.BuildsFolder);
		defaultInterpolatedStringHandler.AppendLiteral("|");
		GameSession client = _client;
		int value;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null)
			{
				value = ((!process.HasExited) ? 1 : 0);
				goto IL_011c;
			}
		}
		value = 0;
		goto IL_011c;
		IL_011c:
		defaultInterpolatedStringHandler.AppendFormatted((byte)value != 0);
		defaultInterpolatedStringHandler.AppendLiteral("|");
		defaultInterpolatedStringHandler.AppendFormatted(_manifests?.Count);
		defaultInterpolatedStringHandler.AppendLiteral("|");
		defaultInterpolatedStringHandler.AppendFormatted(string.Join(",", _jobs.Select((KeyValuePair<int, BuildJob> j) => $"{j.Key}{j.Value.State}")));
		string text = defaultInterpolatedStringHandler.ToStringAndClear();
		if (force || !(text == _libraryShownFor))
		{
			_libraryShownFor = text;
			LibraryHost.Children.Clear();
			LibraryHost.Children.Add(SectionTitle("GAMES", new Thickness(0.0)));
			LibraryHost.Children.Add(GamesRow());
			EnsureManifests();
			AddJobCards(LibraryHost);
			LibraryHost.Children.Add(SpeedRow());
			LibraryHost.Children.Add(SectionTitle("EVERY REWYNDFN BUILD", new Thickness(0.0, 34.0, 0.0, 0.0)));
			LibraryHost.Children.Add(Muted("Pick a season, then download a build or link the folder of one you have. Every build here plays full matches on RewyndFN.", new Thickness(0.0, 6.0, 0.0, 0.0)));
			LibraryHost.Children.Add(SeasonGrid());
			LibraryHost.Children.Add(SeasonDetail());
			LibraryHost.Children.Add(FolderBar());
		}
	}

	private TextBlock SectionTitle(string text, Thickness margin)
	{
		TextBlock textBlock = new TextBlock();
		textBlock.Text = text;
		textBlock.Margin = margin;
		textBlock.SetResourceReference(FrameworkElement.StyleProperty, "SectionTitle");
		return textBlock;
	}

	private UIElement GamesRow()
	{
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
		};
		SeasonInfo seasonInfo = _build?.Season ?? ReTilted.Launcher.Services.BuildDetector.SeasonOf(10);
		string sub;
		if (_build != null)
		{
			sub = seasonInfo.Display + " · " + _build.Version;
		}
		else
		{
			sub = ((_settings.Library.Count > 0) ? "Pick a playable build" : "Add a build to play");
		}
		wrapPanel.Children.Add(GameTile("RewyndFN", seasonInfo.KeyArt, sub, active: true, (_build != null) ? "Installed" : null, () =>
		{
			if (_build != null)
			{
				NavHome.IsChecked = true;
			}
			else
			{
				OnImportBuild(this, new RoutedEventArgs());
			}
		}));
		(string, string, string)[] comingGames = ComingGames;
		for (int num = 0; num < comingGames.Length; num++)
		{
			var (name, art, sub2) = comingGames[num];
			wrapPanel.Children.Add(GameTile(name, art, sub2, active: false, "Coming soon", () =>
			{
				ShowToast(name + " is coming to RewyndFN later, with its own features.");
			}));
		}
		return wrapPanel;
	}

	private FrameworkElement GameTile(string name, string art, string sub, bool active, string? badge, Action onClick)
	{
		Grid grid = new Grid
		{
			Width = 190.0,
			Height = 254.0
		};
		grid.Children.Add(RoundedArt(Art(art, 520), new CornerRadius(12.0), active ? 1.0 : 0.55));
		if (!active)
		{
			grid.Children.Add(new Border
			{
				CornerRadius = new CornerRadius(12.0),
				Background = new SolidColorBrush(Color.FromArgb(85, 0, 0, 0))
			});
		}
		if (badge != null)
		{
			grid.Children.Add(Badge(badge, active ? "accent" : "dark", new Thickness(10.0)));
		}
		Border border = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(2.0),
			Child = grid,
			Cursor = Cursors.Hand
		};
		if (active)
		{
			border.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
		}
		else
		{
			border.BorderBrush = Brushes.Transparent;
		}
		TextBlock textBlock = new TextBlock
		{
			Text = name,
			FontWeight = FontWeights.SemiBold,
			FontSize = 14.0,
			Margin = new Thickness(2.0, 10.0, 0.0, 0.0),
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		textBlock.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		TextBlock textBlock2 = Muted(sub, new Thickness(2.0, 2.0, 0.0, 0.0));
		textBlock2.TextWrapping = TextWrapping.NoWrap;
		textBlock2.TextTrimming = TextTrimming.CharacterEllipsis;
		StackPanel result = new StackPanel
		{
			Width = 194.0,
			Margin = new Thickness(0.0, 0.0, 18.0, 10.0),
			Children = 
			{
				(UIElement)border,
				(UIElement)textBlock,
				(UIElement)textBlock2
			}
		};
		border.Focusable = true;
		border.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			onClick();
		};
		HoverLift(border);
		return result;
	}

	private UIElement BuildsGrid()
	{
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
		};
		string activeRoot = _build?.Root;
		foreach (LibraryBuild item in (from b in _settings.Library
			orderby string.Equals(b.Root, activeRoot, StringComparison.OrdinalIgnoreCase) descending, ReTilted.Launcher.Services.BuildDetector.Match(b.Changelist) != null descending, b.Changelist descending
			select b).ToList())
		{
			wrapPanel.Children.Add(BuildTile(item, string.Equals(item.Root, activeRoot, StringComparison.OrdinalIgnoreCase)));
		}
		wrapPanel.Children.Add(AddBuildTile());
		return wrapPanel;
	}

	private FrameworkElement BuildTile(LibraryBuild entry, bool active)
	{
		KnownBuild knownBuild = ReTilted.Launcher.Services.BuildDetector.Lookup(entry.Changelist);
		SeasonInfo seasonInfo = knownBuild?.SeasonInfo ?? ReTilted.Launcher.Services.BuildDetector.GuessSeason(entry.Version);
		bool flag = ReTilted.Launcher.Services.BuildDetector.Match(entry.Changelist) != null;
		bool flag2 = !PlayableFiles(entry.Root);
		int num;
		if (active)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null)
				{
					num = ((!process.HasExited) ? 1 : 0);
					goto IL_009e;
				}
			}
			num = 0;
		}
		else
		{
			num = 0;
		}
		goto IL_009e;
		IL_009e:
		bool flag3 = (byte)num != 0;
		Grid grid = new Grid
		{
			Width = 300.0,
			Height = 178.0
		};
		grid.Children.Add(RoundedArt(Art(seasonInfo?.KeyArt ?? "keyart-astronaut.jpg", 800), new CornerRadius(13.0), flag2 ? 0.5 : 1.0, AlignmentY.Top));
		grid.Children.Add(new Border
		{
			CornerRadius = new CornerRadius(13.0),
			Background = new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.0),
				new GradientStop(Color.FromArgb(217, 0, 0, 0), 0.5),
				new GradientStop(Color.FromArgb(242, 0, 0, 0), 1.0)
			}, 90.0)
		});
		string text;
		string kind;
		if (!flag2)
		{
			if (!flag3)
			{
				if (!active)
				{
					if (!flag)
					{
						if (!(seasonInfo != null))
						{
							text = "Unknown build";
							kind = "dark";
						}
						else
						{
							text = "Menu only";
							kind = "dark";
						}
					}
					else
					{
						text = "Ready to play";
						kind = "dark";
					}
				}
				else
				{
					text = "Selected";
					kind = "accent";
				}
			}
			else
			{
				text = "Playing now";
				kind = "accent";
			}
		}
		else
		{
			text = "Folder missing";
			kind = "danger";
		}
		grid.Children.Add(Badge(text, kind, new Thickness(12.0)));
		string text2 = LiveEvents.NameOf(entry.Changelist);
		if (text2 != null)
		{
			Border border = LivePill(text2);
			border.VerticalAlignment = VerticalAlignment.Top;
			border.Margin = new Thickness(12.0, 44.0, 0.0, 0.0);
			grid.Children.Add(border);
		}
		Button button = new Button
		{
			Content = "Remove…",
			ToolTip = "Unlink or delete this build from disk",
			Width = 68.0,
			Height = 26.0,
			Padding = new Thickness(0.0),
			FontSize = 11.0,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(10.0)
		};
		button.SetResourceReference(FrameworkElement.StyleProperty, "GhostButton");
		button.Click += (object _, RoutedEventArgs e) =>
		{
			e.Handled = true;
			ForgetBuild(entry);
		};
		grid.Children.Add(button);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(16.0, 0.0, 16.0, 14.0)
		};
		TextBlock textBlock = new TextBlock
		{
			Text = (seasonInfo?.Display ?? "RewyndFN").ToUpperInvariant()
		};
		textBlock.SetResourceReference(FrameworkElement.StyleProperty, "Eyebrow");
		TextBlock textBlock2 = new TextBlock
		{
			Text = "RewyndFN " + entry.Version,
			FontSize = 24.0,
			Foreground = Brushes.White
		};
		textBlock2.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
		textBlock2.SetResourceReference(TextBlock.FontWeightProperty, "TitleWeight");
		TextBlock element = new TextBlock
		{
			Text = $"{((!string.IsNullOrEmpty(entry.Branch)) ? entry.Branch : knownBuild?.Branch)} · CL-{entry.Changelist}",
			FontSize = 11.5,
			Foreground = new SolidColorBrush(Color.FromArgb(204, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		};
		TextBlock element2 = new TextBlock
		{
			Text = entry.Root,
			FontSize = 11.0,
			Foreground = new SolidColorBrush(Color.FromArgb(153, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			TextTrimming = TextTrimming.CharacterEllipsis,
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0),
			ToolTip = entry.Root
		};
		stackPanel.Children.Add(textBlock);
		stackPanel.Children.Add(textBlock2);
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(element2);
		grid.Children.Add(stackPanel);
		if (!flag2)
		{
			Button button2 = CustomSkinsSwitch(entry.Root, entry.Changelist);
			if (button2 != null)
			{
				button2.HorizontalAlignment = HorizontalAlignment.Right;
				button2.VerticalAlignment = VerticalAlignment.Bottom;
				button2.Margin = new Thickness(0.0, 0.0, 12.0, 52.0);
				grid.Children.Add(button2);
			}
		}
		Border border2 = new Border
		{
			CornerRadius = new CornerRadius(15.0),
			BorderThickness = new Thickness(2.0),
			Child = grid,
			Cursor = Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 16.0, 16.0)
		};
		if (active)
		{
			border2.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
		}
		else
		{
			border2.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		}
		string toolTip;
		if (active)
		{
			toolTip = "Active build. Press Play on Home.";
		}
		else if (flag)
		{
			toolTip = "Click to make this the active build";
		}
		else
		{
			toolTip = ((seasonInfo != null) ? "Click to select it. It opens to the main menu until its match server is done." : "RewyndFN can't tell which season this build is");
		}
		border2.ToolTip = toolTip;
		border2.Focusable = true;
		border2.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			SwitchToBuild(entry);
		};
		HoverLift(border2);
		return border2;
	}

	private FrameworkElement AddBuildTile()
	{
		StackPanel stackPanel = new StackPanel
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock textBlock = new TextBlock
		{
			Text = (_libraryBusy ? "…" : "+"),
			FontSize = 34.0,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		textBlock.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
		TextBlock textBlock2 = new TextBlock
		{
			Text = (_libraryBusy ? "Reading build..." : "Add a build"),
			FontWeight = FontWeights.SemiBold,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		textBlock2.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		TextBlock textBlock3 = Muted("Pick the folder with FortniteGame and Engine", new Thickness(0.0, 4.0, 0.0, 0.0));
		textBlock3.HorizontalAlignment = HorizontalAlignment.Center;
		textBlock3.TextAlignment = TextAlignment.Center;
		stackPanel.Children.Add(textBlock);
		stackPanel.Children.Add(textBlock2);
		stackPanel.Children.Add(textBlock3);
		Rectangle rectangle = new Rectangle
		{
			RadiusX = 14.0,
			RadiusY = 14.0,
			StrokeThickness = 1.5,
			StrokeDashArray = new DoubleCollection { 4.0, 3.0 }
		};
		rectangle.SetResourceReference(Shape.StrokeProperty, "LineHiBrush");
		Grid grid = new Grid
		{
			Width = 300.0,
			Height = 178.0
		};
		grid.Children.Add(rectangle);
		grid.Children.Add(stackPanel);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(15.0),
			Child = grid,
			Cursor = Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 16.0, 16.0),
			Padding = new Thickness(2.0)
		};
		border.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
		border.Focusable = true;
		border.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			if (!_libraryBusy)
			{
				OnImportBuild(this, new RoutedEventArgs());
			}
		};
		HoverLift(border);
		return border;
	}

	private UIElement SeasonGrid()
	{
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
		};
		SeasonInfo[] seasonList = ReTilted.Launcher.Services.BuildDetector.SeasonList;
		foreach (SeasonInfo season in seasonList)
		{
			List<KnownBuild> list = ReTilted.Launcher.Services.BuildDetector.Listed.Where((KnownBuild b) => b.Season == season.Number).ToList();
			if (list.Count != 0)
			{
				wrapPanel.Children.Add(SeasonTile(season, list));
			}
		}
		return wrapPanel;
	}

	private FrameworkElement SeasonTile(SeasonInfo season, List<KnownBuild> builds)
	{
		int num = Enumerable.Count(builds, (KnownBuild b) => b.Playable);
		int num2 = Enumerable.Count(builds, (KnownBuild b) => _settings.Library.Any((LibraryBuild l) => l.Changelist == b.Changelist));
		bool flag = OpenSeason == season.Number;
		CornerRadius cornerRadius = new CornerRadius(10.0, 10.0, 0.0, 0.0);
		Grid grid = new Grid
		{
			Height = 92.0
		};
		grid.Children.Add(RoundedArt(Art(season.KeyArt, 520), cornerRadius, (num > 0) ? 1.0 : 0.6));
		grid.Children.Add(new Border
		{
			CornerRadius = cornerRadius,
			Background = new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.3),
				new GradientStop(Color.FromArgb(179, 0, 0, 0), 1.0)
			}, 90.0)
		});
		TextBlock textBlock = new TextBlock
		{
			Text = season.Display,
			FontSize = 15.0,
			Foreground = Brushes.White,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(12.0, 0.0, 0.0, 8.0)
		};
		textBlock.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
		textBlock.SetResourceReference(TextBlock.FontWeightProperty, "TitleWeight");
		grid.Children.Add(textBlock);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(12.0, 9.0, 12.0, 11.0)
		};
		TextBlock textBlock2 = new TextBlock();
		string text;
		if (builds.Count != 1)
		{
			text = builds[0].Version + " – " + builds[builds.Count - 1].Version;
		}
		else
		{
			text = builds[0].Version;
		}
		textBlock2.Text = text;
		textBlock2.FontWeight = FontWeights.SemiBold;
		textBlock2.FontSize = 13.0;
		TextBlock textBlock3 = textBlock2;
		textBlock3.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		stackPanel.Children.Add(textBlock3);
		stackPanel.Children.Add(Muted($"{builds.Count} build{((builds.Count == 1) ? "" : "s")}{((num2 > 0) ? $" · {num2} in your Library" : "")}", new Thickness(0.0, 2.0, 0.0, 0.0)));
		TextBlock textBlock4 = new TextBlock
		{
			Text = ((num > 0) ? $"{num} ready to play" : "Menu only for now"),
			FontSize = 11.5,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		};
		textBlock4.SetResourceReference(TextBlock.ForegroundProperty, (num > 0) ? "GoodBrush" : "MutedBrush");
		stackPanel.Children.Add(textBlock4);
		StackPanel child = new StackPanel
		{
			Children = 
			{
				(UIElement)grid,
				(UIElement)stackPanel
			}
		};
		Border border = new Border
		{
			Width = 214.0,
			CornerRadius = new CornerRadius(12.0),
			BorderThickness = new Thickness(2.0),
			Child = child,
			Cursor = Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 14.0, 14.0)
		};
		border.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
		if (flag)
		{
			border.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
		}
		else
		{
			border.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		}
		border.Focusable = true;
		border.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			_librarySeason = season.Number;
			RefreshLibrary();
			Dispatcher.BeginInvoke((Action)(() =>
			{
				_seasonDetail?.BringIntoView(new Rect(0.0, 0.0, 1.0, 360.0));
			}), DispatcherPriority.Loaded);
		};
		HoverLift(border);
		return border;
	}

	private UIElement SeasonDetail()
	{
		SeasonInfo season = ReTilted.Launcher.Services.BuildDetector.SeasonOf(OpenSeason);
		List<KnownBuild> list = ReTilted.Launcher.Services.BuildDetector.Listed.Where((KnownBuild knownBuild) => knownBuild.Season == season.Number).ToList();
		StackPanel stackPanel = (StackPanel)(_seasonDetail = new StackPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		});
		TextBlock textBlock = new TextBlock
		{
			Text = season.Display,
			FontWeight = FontWeights.Bold,
			FontSize = 15.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		textBlock.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		stackPanel.Children.Add(textBlock);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			BorderThickness = new Thickness(1.0),
			MaxWidth = 760.0,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		border.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
		border.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		StackPanel stackPanel2 = new StackPanel();
		for (int num = 0; num < list.Count; num++)
		{
			KnownBuild b = list[num];
			LibraryBuild have = (from l in _settings.Library
				where l.Changelist == b.Changelist
				orderby PlayableFiles(l.Root) descending, string.Equals(l.Root, _build?.Root, StringComparison.OrdinalIgnoreCase) descending
				select l).FirstOrDefault();
			Grid grid = new Grid
			{
				Margin = new Thickness(14.0, 8.0, 14.0, 8.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(110.0)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(1.0, GridUnitType.Star)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			TextBlock textBlock2 = new TextBlock
			{
				Text = b.Version,
				FontWeight = FontWeights.SemiBold,
				VerticalAlignment = VerticalAlignment.Center
			};
			textBlock2.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(6, 3);
			string text = LiveEvents.NameOf(b.Changelist);
			defaultInterpolatedStringHandler.AppendFormatted(b.SeasonInfo.Display + " · ");
			defaultInterpolatedStringHandler.AppendFormatted((text != null) ? ("Live event: " + text + " · ") : "");
			defaultInterpolatedStringHandler.AppendFormatted(b.Branch);
			defaultInterpolatedStringHandler.AppendLiteral(" · CL-");
			defaultInterpolatedStringHandler.AppendFormatted(b.Changelist);
			TextBlock textBlock3 = Muted(defaultInterpolatedStringHandler.ToStringAndClear(), new Thickness(0.0));
			textBlock3.VerticalAlignment = VerticalAlignment.Center;
			textBlock3.TextWrapping = TextWrapping.NoWrap;
			textBlock3.TextTrimming = TextTrimming.CharacterEllipsis;
			textBlock3.Margin = new Thickness(0.0, 0.0, 16.0, 0.0);
			Grid.SetColumn(textBlock3, 1);
			LibraryBuild libraryBuild = ((have != null && PlayableFiles(have.Root)) ? have : null);
			bool flag = libraryBuild != null && _build != null && string.Equals(_build.Root, libraryBuild.Root, StringComparison.OrdinalIgnoreCase);
			StackPanel stackPanel3 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Right
			};
			TextBlock textBlock4 = new TextBlock
			{
				Text = (flag ? "Selected" : (b.Playable ? "Ready to play" : "Menu only")),
				FontSize = 12.0,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 14.0, 0.0)
			};
			DependencyProperty foregroundProperty = TextBlock.ForegroundProperty;
			string name;
			if (flag)
			{
				name = "AccentBrush";
			}
			else
			{
				name = (b.Playable ? "GoodBrush" : "MutedBrush");
			}
			textBlock4.SetResourceReference(foregroundProperty, name);
			stackPanel3.Children.Add(textBlock4);
			if (libraryBuild == null)
			{
				textBlock4.Text = ((have == null) ? "Not on this PC" : "Files missing");
				textBlock4.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
				AddDownloadActions(stackPanel3, textBlock4, b);
			}
			else if (!ExeCheck.Intact(ExeOf(libraryBuild.Root)))
			{
				textBlock4.Text = "File changed";
				textBlock4.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
				textBlock4.ToolTip = "Its FortniteClient-Win64-Shipping.exe no longer matches Epic's signature, so the game may close a few seconds after it starts.";
				LibraryBuild entry = libraryBuild;
				stackPanel3.Children.Add(RowAction("Try anyway", primary: false, () =>
				{
					PlayNow(entry);
				}));
			}
			else
			{
				LibraryBuild entry2 = libraryBuild;
				if (!flag)
				{
					stackPanel3.Children.Add(RowAction("Select", primary: false, () =>
					{
						SwitchToBuild(entry2);
					}));
				}
				stackPanel3.Children.Add(RowAction(b.Playable ? "Play now" : "Open menu", primary: true, () =>
				{
					PlayNow(entry2);
				}));
			}
			if (libraryBuild != null)
			{
				Button button = CustomSkinsSwitch(libraryBuild.Root, b.Changelist, 30.0);
				if (button != null)
				{
					button.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
					stackPanel3.Children.Insert(1, button);
				}
			}
			if (libraryBuild != null)
			{
				AddVerifyAction(stackPanel3, b, libraryBuild.Root);
			}
			if (have != null)
			{
				Border border2 = RowAction("Remove…", primary: false, () =>
				{
					ForgetBuild(have);
				});
				border2.ToolTip = "Unlink or delete " + have.Root + " from disk";
				border2.Margin = new Thickness(5.0, 0.0, 0.0, 0.0);
				border2.MinWidth = 0.0;
				stackPanel3.Children.Add(border2);
			}
			Grid.SetColumn(stackPanel3, 2);
			grid.Children.Add(textBlock2);
			grid.Children.Add(textBlock3);
			grid.Children.Add(stackPanel3);
			stackPanel2.Children.Add(grid);
			if (num < list.Count - 1)
			{
				Rectangle rectangle = new Rectangle
				{
					Height = 1.0,
					Margin = new Thickness(14.0, 0.0, 14.0, 0.0)
				};
				rectangle.SetResourceReference(Shape.FillProperty, "LineBrush");
				stackPanel2.Children.Add(rectangle);
			}
		}
		border.Child = stackPanel2;
		stackPanel.Children.Add(border);
		return stackPanel;
	}

	private async void LinkBuild(KnownBuild wanted)
	{
		OpenFolderDialog openFolderDialog = new OpenFolderDialog
		{
			Title = $"Pick the folder for {wanted.SeasonInfo.Display} · RewyndFN {wanted.Version} (CL-{wanted.Changelist})"
		};
		string text = BuildsFolder();
		if (text != null)
		{
			openFolderDialog.InitialDirectory = text;
		}
		if (openFolderDialog.ShowDialog(this) != true)
		{
			return;
		}
		BuildInfo info = null;
		try
		{
			info = await ReTilted.Launcher.Services.BuildDetector.DetectAsync(openFolderDialog.FolderName);
		}
		catch (Exception ex)
		{
			Log.Write("link: " + ex.Message);
		}
		if (info == null)
		{
			ShowToast("That folder has no RewyndFN build in it.");
			return;
		}
		if (ReTilted.Launcher.Services.BuildDetector.IsRemoved(info.Changelist))
		{
			ShowToast("This build is not supported.");
			return;
		}
		if (info.Changelist == wanted.Changelist)
		{
			await LoadBuildAsync(info.Root, quiet: false);
		}
		else
		{
			RememberBuild(info);
			ShowToast($"That folder is RewyndFN {info.Version} (CL-{info.Changelist}), not {wanted.Version}. It's linked to {info.Version} instead.");
		}
		RefreshLibrary(force: true);
	}

	private async void PlayNow(LibraryBuild entry)
	{
		GameSession client = _client;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null && !process.HasExited)
			{
				ShowToast("RewyndFN is already running.");
				return;
			}
		}
		if (_build == null || !string.Equals(_build.Root, entry.Root, StringComparison.OrdinalIgnoreCase))
		{
			await LoadBuildAsync(entry.Root, quiet: true);
		}
		if (_build == null || !string.Equals(_build.Root, entry.Root, StringComparison.OrdinalIgnoreCase))
		{
			ShowToast("That build couldn't be selected. Check its folder.");
			return;
		}
		NavHome.IsChecked = true;
		OnPlay(this, new RoutedEventArgs());
	}

	private Border RowAction(string text, bool primary, Action onClick)
	{
		TextBlock textBlock = new TextBlock
		{
			Text = text,
			FontSize = 12.0,
			FontWeight = FontWeights.SemiBold
		};
		Border b = new Border
		{
			Child = textBlock,
			CornerRadius = new CornerRadius(6.0),
			Padding = new Thickness(12.0, 5.0, 12.0, 6.0),
			BorderThickness = new Thickness(1.0),
			Cursor = Cursors.Hand,
			MinWidth = 84.0
		};
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		if (primary)
		{
			b.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
			b.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "AccentInkBrush");
		}
		else
		{
			b.Background = Brushes.Transparent;
			b.SetResourceReference(Border.BorderBrushProperty, "LineHiBrush");
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		}
		b.MouseEnter += (object _, MouseEventArgs _) =>
		{
			b.Opacity = 0.85;
		};
		b.MouseLeave += (object _, MouseEventArgs _) =>
		{
			b.Opacity = 1.0;
		};
		b.Focusable = true;
		b.MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			onClick();
		};
		return b;
	}

	private Border Badge(string text, string kind, Thickness margin)
	{
		TextBlock textBlock = new TextBlock
		{
			Text = text,
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold
		};
		Border border = new Border
		{
			Child = textBlock,
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(8.0, 3.0, 8.0, 4.0),
			Margin = margin,
			BorderThickness = new Thickness(1.0),
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top
		};
		if (!(kind == "accent"))
		{
			if (kind == "danger")
			{
				border.Background = new SolidColorBrush(Color.FromArgb(217, 11, 11, 14));
				border.SetResourceReference(Border.BorderBrushProperty, "DangerBrush");
				textBlock.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
			}
			else
			{
				border.Background = new SolidColorBrush(Color.FromArgb(217, 11, 11, 14));
				border.BorderBrush = new SolidColorBrush(Color.FromArgb(51, byte.MaxValue, byte.MaxValue, byte.MaxValue));
				textBlock.Foreground = new SolidColorBrush(Color.FromArgb(230, byte.MaxValue, byte.MaxValue, byte.MaxValue));
			}
		}
		else
		{
			border.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
			border.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "AccentInkBrush");
		}
		return border;
	}

	private void HoverLift(FrameworkElement el)
	{
		TranslateTransform lift = new TranslateTransform();
		el.RenderTransform = lift;
		DropShadowEffect shadow = new DropShadowEffect
		{
			Color = Colors.Black,
			BlurRadius = 22.0,
			ShadowDepth = 8.0,
			Direction = 270.0,
			Opacity = 0.0
		};
		el.MouseEnter += (object _, MouseEventArgs _) =>
		{
			To(-4.0, 0.55);
		};
		el.MouseLeave += (object _, MouseEventArgs _) =>
		{
			To(0.0, 0.0);
		};
		void To(double y, double glow)
		{
			if (!_settings.ReducedMotion)
			{
				if (glow > 0.0)
				{
					el.Effect = shadow;
				}
				CubicEase easingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				};
				lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, TimeSpan.FromMilliseconds(180L))
				{
					EasingFunction = easingFunction
				});
				DoubleAnimation doubleAnimation = new DoubleAnimation(glow, TimeSpan.FromMilliseconds(180L))
				{
					EasingFunction = easingFunction
				};
				if (glow <= 0.0)
				{
					doubleAnimation.Completed += (object? _, EventArgs _) =>
					{
						if (!el.IsMouseOver)
						{
							el.Effect = null;
						}
					};
				}
				shadow.BeginAnimation(DropShadowEffect.OpacityProperty, doubleAnimation);
			}
		}
	}

	private static Border RoundedArt(ImageSource source, CornerRadius radius, double opacity = 1.0, AlignmentY align = AlignmentY.Center)
	{
		ImageBrush imageBrush = new ImageBrush(source)
		{
			Stretch = Stretch.UniformToFill,
			AlignmentY = align,
			Opacity = opacity
		};
		RenderOptions.SetBitmapScalingMode(imageBrush, BitmapScalingMode.HighQuality);
		return new Border
		{
			CornerRadius = radius,
			Background = imageBrush
		};
	}

	private static BitmapImage Art(string file, int decodeWidth)
	{
		string key = $"{file}@{decodeWidth}";
		if (ArtCache.TryGetValue(key, out BitmapImage value))
		{
			return value;
		}
		try
		{
			using (Application.GetResourceStream(new Uri("pack://application:,,,/Assets/" + file))?.Stream)
			{
			}
		}
		catch (IOException)
		{
			Log.Write("art: no " + file);
			BitmapImage result;
			if (!(file == "hero-s10.jpg"))
			{
				BitmapImage bitmapImage = (ArtCache[key] = Art("hero-s10.jpg", decodeWidth));
				result = bitmapImage;
			}
			else
			{
				result = new BitmapImage();
			}
			return result;
		}
		BitmapImage bitmapImage3 = new BitmapImage();
		bitmapImage3.BeginInit();
		bitmapImage3.UriSource = new Uri("pack://application:,,,/Assets/" + file);
		bitmapImage3.DecodePixelWidth = decodeWidth;
		bitmapImage3.CacheOption = BitmapCacheOption.OnLoad;
		bitmapImage3.EndInit();
		bitmapImage3.Freeze();
		return ArtCache[key] = bitmapImage3;
	}

	private void SetupLook()
	{
		if (!_lookReady && Looks.Active.Length != 0)
		{
			_lookReady = true;
			HomeHero.Visibility = Visibility.Collapsed;
			HomeSide.Visibility = Visibility.Collapsed;
			if (Looks.Active == "showcase")
			{
				SetupShowcase();
			}
			else
			{
				SetupHarbor();
			}
			RefreshLook(running: false, _build?.PlayProfile ?? ReTilted.Launcher.Services.BuildDetector.Seasons[0]);
		}
	}

	private static T Move<T>(T element, Panel to) where T : FrameworkElement
	{
		if (element.Parent is Panel panel)
		{
			panel.Children.Remove(element);
		}
		else if (element.Parent is Decorator decorator)
		{
			decorator.Child = null;
		}
		to.Children.Add(element);
		return element;
	}

	private static TextBlock Words(string text, double size, FontWeight weight, string? brush = "PaperBrush", bool display = false)
	{
		TextBlock textBlock = new TextBlock
		{
			Text = text,
			FontSize = size,
			FontWeight = weight,
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		if (brush != null)
		{
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, brush);
		}
		else
		{
			textBlock.Foreground = Brushes.White;
		}
		if (display)
		{
			textBlock.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
		}
		return textBlock;
	}

	private Button PlayTwin(double width, double height, double size)
	{
		TextBlock label = Words("Play", size, FontWeights.ExtraBold, null, display: true);
		label.SetResourceReference(TextBlock.ForegroundProperty, "AccentInkBrush");
		DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)).AddValueChanged(PlayLabel, (object? _, EventArgs _) =>
		{
			Sync();
		});
		Sync();
		Button button = new Button();
		button.Style = (Style)FindResource("PlayButton");
		button.Width = width;
		button.Height = height;
		button.Content = label;
		button.SetBinding(UIElement.IsEnabledProperty, new Binding("IsEnabled")
		{
			Source = PlayButton
		});
		button.Click += (object _, RoutedEventArgs _) =>
		{
			if (_build == null)
			{
				NavLibrary.IsChecked = true;
			}
			else
			{
				OnPlay(PlayButton, new RoutedEventArgs());
			}
		};
		AutomationProperties.SetName(button, "Play");
		return button;
		void Sync()
		{
			TextBlock textBlock = label;
			string text = PlayLabel.Text;
			string text2;
			switch (text)
			{
			case "PLAY":
			case "LAUNCH":
				text2 = "Play";
				break;
			case "IN GAME":
				text2 = "In game";
				break;
			case "NO BUILD FOUND":
				text2 = "Add a build";
				break;
			default:
				text2 = text;
				break;
			}
			textBlock.Text = text2;
		}
	}

	private Button Chooser(string name, Func<string> value, Action<StackPanel, Popup> fill, out Action refresh)
	{
		TextBlock text = Words("", 13.5, FontWeights.SemiBold);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel.Children.Add(text);
		System.Windows.Shapes.Path path = new System.Windows.Shapes.Path
		{
			Data = (Geometry)FindResource("IconChevronDown"),
			Width = 9.0,
			Height = 9.0,
			Stretch = Stretch.Uniform,
			Margin = new Thickness(9.0, 1.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		path.SetResourceReference(Shape.FillProperty, "MutedBrush");
		stackPanel.Children.Add(path);
		Button button = new Button
		{
			Style = (Style)FindResource("GhostButton"),
			Content = stackPanel,
			ToolTip = name,
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
			Padding = new Thickness(18.0, 0.0, 16.0, 0.0)
		};
		AutomationProperties.SetName(button, name);
		button.Click += (object _, RoutedEventArgs _) =>
		{
			var (popup, arg) = PickerPopup(button, 260.0);
			fill(arg, popup);
			popup.IsOpen = true;
		};
		refresh = () =>
		{
			text.Text = value();
		};
		refresh();
		return button;
	}

	private StackPanel PlayRow(double height, double playWidth, double playSize)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		stackPanel.Children.Add(PlayTwin(playWidth, height, playSize));
		Button button = Chooser("Mode", () =>
		{
			string playlist = _settings.Playlist;
			if (playlist == "Playlist_DefaultDuo")
			{
				return "Duos";
			}
			return (playlist == "Playlist_DefaultSquad") ? "Squads" : "Solo";
		}, (StackPanel rows, Popup popup) =>
		{
			ComboBoxItem[] array = PlaylistPicker.Items.OfType<ComboBoxItem>().ToArray();
			foreach (ComboBoxItem item in array)
			{
				PickerEntry(rows, popup, (string)item.Content, "", () =>
				{
					PlaylistPicker.SelectedItem = item;
					_refreshMode();
				}, _settings.Playlist == (string)item.Tag);
			}
		}, out _refreshMode);
		Button button2 = Chooser("Version", () => (!(_build != null)) ? "No build yet" : ("RewyndFN " + _build.Version), (StackPanel rows, Popup popup) =>
		{
			foreach (LibraryBuild entry in LookLibrary())
			{
				PickerEntry(rows, popup, "RewyndFN " + entry.Version, IsPicked(entry) ? "Current" : ((LiveEvents.NameOf(entry.Changelist) != null) ? "Live event" : ""), () =>
				{
					PickBuild(entry);
				}, IsPicked(entry));
			}
			PickerEntry(rows, popup, "Manage builds", "Library", () =>
			{
				NavLibrary.IsChecked = true;
			});
		}, out _refreshVersion);
		double height2 = (button2.Height = height);
		button.Height = height2;
		stackPanel.Children.Add(button2);
		stackPanel.Children.Add(button);
		stackPanel.Children.Add(CustomSkinsSpot(height, new Thickness(10.0, 0.0, 0.0, 0.0)));
		Move(CloseGameButton, stackPanel);
		CloseGameButton.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
		CloseGameButton.Height = height;
		return stackPanel;
	}

	private StackPanel StatusLine()
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		(Ellipse, TextBlock)[] array = new (Ellipse, TextBlock)[2]
		{
			(BackendDot, BackendText),
			(ServerDot, ServerText)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(Ellipse, TextBlock) tuple = array[i];
			Ellipse item = tuple.Item1;
			TextBlock item2 = tuple.Item2;
			Ellipse ellipse = new Ellipse
			{
				Width = 7.0,
				Height = 7.0,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness((stackPanel.Children.Count != 0) ? 20 : 0, 1.0, 8.0, 0.0)
			};
			ellipse.SetBinding(Shape.FillProperty, new Binding("Fill")
			{
				Source = item
			});
			TextBlock textBlock = Words("", 13.0, FontWeights.Medium);
			textBlock.MaxWidth = 300.0;
			textBlock.SetBinding(TextBlock.TextProperty, new Binding("Text")
			{
				Source = item2
			});
			textBlock.SetBinding(FrameworkElement.ToolTipProperty, new Binding("ToolTip")
			{
				Source = item2
			});
			stackPanel.Children.Add(ellipse);
			stackPanel.Children.Add(textBlock);
		}
		return stackPanel;
	}

	private IEnumerable<LibraryBuild> LookLibrary()
	{
		return from b in _settings.Library
			where ReTilted.Launcher.Services.BuildDetector.Lookup(b.Changelist) != null
			orderby b.Changelist
			select b;
	}

	private bool IsPicked(LibraryBuild entry)
	{
		if (_build != null)
		{
			return Settings.SameRoot(entry.Root, _build.Root);
		}
		return false;
	}

	private void PickBuild(LibraryBuild entry)
	{
		if (IsPicked(entry))
		{
			return;
		}
		if (!_playStarting)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					goto IL_002e;
				}
			}
			if (!Directory.Exists(entry.Root))
			{
				ShowToast("That build's folder is gone. Remove it, or add it again from its new place.");
			}
			else
			{
				LoadBuildAsync(entry.Root, quiet: false);
			}
			return;
		}
		goto IL_002e;
		IL_002e:
		ShowToast("Close the game before switching builds.");
	}

	private void OpenLookMore(FrameworkElement anchor)
	{
		var (popup, rows) = PickerPopup(anchor, 260.0);
		if (Looks.Active != "showcase")
		{
			popup.Placement = PlacementMode.Right;
		}
		PickerEntry(rows, popup, "Patch notes", "", () =>
		{
			NavPatchNotes.IsChecked = true;
		}, NavPatchNotes.IsChecked == true);
		PickerEntry(rows, popup, "Logs", "", () =>
		{
			NavLogs.IsChecked = true;
		}, NavLogs.IsChecked == true);
		PickerEntry(rows, popup, "Credits", "", () =>
		{
			NavCredits.IsChecked = true;
		}, NavCredits.IsChecked == true);
		PickerEntry(rows, popup, "Reset progression", "", () =>
		{
			NavReset.IsChecked = true;
		}, NavReset.IsChecked == true);
		PickerEntry(rows, popup, "Change look", "", () =>
		{
			NavSettings.IsChecked = true;
			SettingsThemeTab.IsChecked = true;
		});
		PickerEntry(rows, popup, "Check for updates", ShellVersion.Text, () =>
		{
			OnCheckUpdates(CheckUpdatesButton, new RoutedEventArgs());
		});
		popup.IsOpen = true;
	}

	private System.Windows.Shapes.Path Glyph(string geometry, double size, string brush = "MutedBrush")
	{
		System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
		path.Data = (Geometry)FindResource(geometry);
		path.Width = size;
		path.Height = size;
		path.Stretch = Stretch.Uniform;
		path.HorizontalAlignment = HorizontalAlignment.Center;
		path.VerticalAlignment = VerticalAlignment.Center;
		path.SetResourceReference(Shape.FillProperty, brush);
		return path;
	}

	private void RefreshLook(bool running, SeasonProfile season)
	{
		if (!_lookReady)
		{
			return;
		}
		int num = _build?.Season?.Number ?? season.SeasonNumber;
		if (_lookTitle != null)
		{
			string[] array = (_build?.Season?.Display ?? season.Display).Split(" · ");
			TextBlock? lookTitle = _lookTitle;
			string text;
			if (_build == null)
			{
				text = "Pick a season";
			}
			else
			{
				text = ((num == 0) ? "OG RewyndFN" : array[^1]);
			}
			lookTitle.Text = text;
			TextBlock? lookChapter = _lookChapter;
			string text2;
			if (_build == null)
			{
				text2 = "RewyndFN plays RewyndFN 1.1 to 14.60";
			}
			else
			{
				text2 = ((array.Length > 1) ? array[0] : "Chapter 1");
			}
			lookChapter.Text = text2;
			_lookMeta.Text = ((_build == null) ? "Add a build in the Library and it shows up here." : Looks.SeasonName(num));
		}
		if (_heroArt != null)
		{
			SetArt(_heroArt, season.KeyArt.Replace("keyart-", "hero-"));
		}
		if (_greeting != null)
		{
			_greeting.Text = LookGreeting();
		}
		_refreshMode();
		_refreshVersion();
		if (Looks.Active == "showcase" && _settings.Theme.Preset == "classic")
		{
			var (color, second) = Looks.SeasonColors(num);
			if (_build != null && ShownAccent() != color)
			{
				ThemeService.ShowAccent(color, second);
			}
		}
		RefreshLookBuilds();
		UpdateLookTabs();
	}

	private static Color ShownAccent()
	{
		object obj = Application.Current.Resources["AccentRaw"];
		if (obj is Color)
		{
			return (Color)obj;
		}
		return Colors.Transparent;
	}

	private void UpdateLookTabs()
	{
		foreach (var lookTab in _lookTabs)
		{
			var (radioButton, _) = lookTab;
			lookTab.Tab.Tag = ((radioButton.IsChecked == true || (radioButton == NavShop && InStore)) ? "open" : null);
		}
	}

	private void RefreshLookBuilds()
	{
		if (_lookBuilds == null)
		{
			return;
		}
		List<LibraryBuild> list = LookLibrary().ToList();
		if (Looks.Active == "harbor")
		{
			list = list.OrderByDescending(IsPicked).ToList();
		}
		string text = string.Join("|", list.Select((LibraryBuild b) => $"{b.Root}@{b.Changelist}")) + "#" + _build?.Root;
		if (text == _lookBuildsKey)
		{
			return;
		}
		_lookBuildsKey = text;
		_lookBuilds.Children.Clear();
		FrameworkElement picked = null;
		foreach (LibraryBuild item in list)
		{
			Button button = ((Looks.Active == "showcase") ? ShowcaseTile(item) : HarborCard(item));
			_lookBuilds.Children.Add(button);
			if (IsPicked(item))
			{
				picked = button;
			}
		}
		_lookBuilds.Children.Add(AddBuildCard());
		if (picked == null)
		{
			return;
		}
		ScrollViewer strip = _lookStrip;
		if (strip == null)
		{
			return;
		}
		Dispatcher.BeginInvoke((Action)(() =>
		{
			if (picked.IsDescendantOf(strip))
			{
				strip.ScrollToHorizontalOffset(strip.HorizontalOffset + picked.TranslatePoint(new Point(picked.ActualWidth / 2.0, 0.0), strip).X - strip.ViewportWidth / 2.0);
			}
		}), DispatcherPriority.Loaded);
	}

	private static ControlTemplate BareTemplate()
	{
		return new ControlTemplate(typeof(Button))
		{
			VisualTree = new FrameworkElementFactory(typeof(ContentPresenter))
		};
	}

	private Button BareButton(FrameworkElement content, string name, Action click)
	{
		Button button = new Button
		{
			Template = BareTemplate(),
			Content = content,
			Cursor = Cursors.Hand,
			FocusVisualStyle = null
		};
		AutomationProperties.SetName(button, name);
		button.Click += (object _, RoutedEventArgs _) =>
		{
			click();
		};
		return button;
	}

	private Border ArtBox(string art, double width, double height, double corner)
	{
		BitmapImage image = Art(art, 480);
		return new Border
		{
			Width = width,
			Height = height,
			CornerRadius = new CornerRadius(corner),
			Background = new ImageBrush(image)
			{
				Stretch = Stretch.UniformToFill,
				AlignmentY = AlignmentY.Center
			}
		};
	}

	private Button AddBuildCard()
	{
		bool flag = Looks.Active == "showcase";
		double height;
		double width;
		if (!flag)
		{
			double num = 112.0;
			height = num;
			width = 199.0;
		}
		else
		{
			double num = 94.0;
			height = num;
			width = 168.0;
		}
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(Words("+", 26.0, FontWeights.Medium));
		((TextBlock)stackPanel.Children[0]).HorizontalAlignment = HorizontalAlignment.Center;
		TextBlock textBlock = Words("Add a build", 13.0, FontWeights.SemiBold);
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		stackPanel.Children.Add(textBlock);
		Border box = new Border
		{
			Width = width,
			Height = height,
			CornerRadius = new CornerRadius(flag ? 5 : 14),
			BorderThickness = new Thickness(1.5),
			Child = stackPanel,
			VerticalAlignment = VerticalAlignment.Top
		};
		box.SetResourceReference(Border.BackgroundProperty, "GlassBrush");
		box.SetResourceReference(Border.BorderBrushProperty, "LineHiBrush");
		Button button = BareButton(box, "Add a build", () =>
		{
			NavLibrary.IsChecked = true;
		});
		button.Margin = (flag ? new Thickness(0.0, 0.0, 12.0, 0.0) : new Thickness(0.0, 0.0, 14.0, 16.0));
		button.VerticalAlignment = VerticalAlignment.Top;
		button.MouseEnter += (object _, MouseEventArgs _) =>
		{
			box.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
		};
		button.MouseLeave += (object _, MouseEventArgs _) =>
		{
			box.SetResourceReference(Border.BorderBrushProperty, "LineHiBrush");
		};
		return button;
	}

	private void SetupShowcase()
	{
		TopRow.Height = new GridLength(64.0);
		RailColumn.Width = new GridLength(0.0);
		ShellSidebar.Visibility = Visibility.Collapsed;
		WindowChrome.SetWindowChrome(this, new WindowChrome
		{
			CaptionHeight = 64.0,
			ResizeBorderThickness = new Thickness(6.0),
			GlassFrameThickness = new Thickness(0.0),
			CornerRadius = new CornerRadius(0.0),
			UseAeroCaptionButtons = false
		});
		Grid.SetRow(KeyArt, 0);
		Grid.SetRowSpan(KeyArt, 2);
		ArtFadeSide.Opacity = 0.42;
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.0),
			EndPoint = new Point(0.0, 1.0)
		};
		(string, double)[] array = new (string, double)[6]
		{
			("Ink99", 0.0),
			("Ink00", 0.17),
			("Ink00", 0.36),
			("Ink99", 0.66),
			("InkF2", 0.86),
			("InkFF", 1.0)
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (resourceKey, offset) = array[i];
			linearGradientBrush.GradientStops.Add(new GradientStop((Color)FindResource(resourceKey), offset));
		}
		ArtFadeFoot.Background = linearGradientBrush;
		PageScrim.Opacity = 0.93;
		TopBar.Background = Brushes.Transparent;
		TopBar.BorderThickness = new Thickness(0.0);
		TopLeft.Margin = new Thickness(34.0, 0.0, 0.0, 0.0);
		Button backButton = BackButton;
		Visibility visibility = (ForwardButton.Visibility = Visibility.Collapsed);
		backButton.Visibility = visibility;
		Image image = new Image
		{
			Source = RailLogo.Source,
			Height = 22.0,
			Margin = new Thickness(0.0, 0.0, 20.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		TopLeft.Children.Insert(0, image);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		WindowChrome.SetIsHitTestVisibleInChrome(stackPanel, hitTestVisible: true);
		(string, RadioButton)[] array2 = new (string, RadioButton)[6]
		{
			("Play", NavHome),
			("Library", NavLibrary),
			("Shop", NavShop),
			("Career", NavCareer),
			("Mods", NavMods),
			("Friends", NavHostFriends)
		};
		for (int i = 0; i < array2.Length; i++)
		{
			(string, RadioButton) tuple2 = array2[i];
			string item = tuple2.Item1;
			RadioButton nav = tuple2.Item2;
			object content = item;
			if (nav == NavHostFriends)
			{
				StackPanel stackPanel2 = new StackPanel
				{
					Orientation = Orientation.Horizontal,
					Children = { (UIElement)new TextBlock
					{
						Text = item
					} }
				};
				Border border = new Border
				{
					CornerRadius = new CornerRadius(8.0),
					MinWidth = 17.0,
					Height = 17.0,
					Padding = new Thickness(5.0, 0.0, 5.0, 0.0),
					Margin = new Thickness(6.0, 1.0, 0.0, 0.0),
					Background = new SolidColorBrush(Color.FromRgb(47, 208, 122))
				};
				TextBlock textBlock = new TextBlock
				{
					FontSize = 11.0,
					FontWeight = FontWeights.Bold,
					Foreground = Brushes.Black,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				};
				textBlock.SetBinding(TextBlock.TextProperty, new Binding("Text")
				{
					Source = HostNavBadgeText
				});
				border.Child = textBlock;
				border.SetBinding(UIElement.VisibilityProperty, new Binding("Visibility")
				{
					Source = HostNavBadge
				});
				stackPanel2.Children.Add(border);
				content = stackPanel2;
			}
			Button button = new Button
			{
				Style = (Style)FindResource("LookTab"),
				Content = content
			};
			AutomationProperties.SetName(button, item);
			button.Click += (object _, RoutedEventArgs _) =>
			{
				nav.IsChecked = true;
			};
			nav.Checked += (object _, RoutedEventArgs _) =>
			{
				UpdateLookTabs();
			};
			_lookTabs.Add((nav, button));
			stackPanel.Children.Add(button);
		}
		RadioButton[] array3 = new RadioButton[7] { NavGamble, NavVbucks, NavPatchNotes, NavLogs, NavCredits, NavReset, NavSettings };
		for (int i = 0; i < array3.Length; i++)
		{
			array3[i].Checked += (object _, RoutedEventArgs _) =>
			{
				UpdateLookTabs();
			};
		}
		TopLeft.Children.Insert(1, stackPanel);
		SearchShell.MaxWidth = 190.0;
		SearchShell.HorizontalAlignment = HorizontalAlignment.Right;
		SearchShell.MinWidth = 120.0;
		Button button2 = new Button
		{
			Style = (Style)FindResource("TopIcon"),
			Tag = FindResource("IconSettings"),
			ToolTip = "Settings"
		};
		AutomationProperties.SetName(button2, "Settings");
		button2.Click += (object _, RoutedEventArgs _) =>
		{
			NavSettings.IsChecked = true;
		};
		Button more = new Button
		{
			Style = (Style)FindResource("TopIcon"),
			Tag = MoreDots,
			ToolTip = "Patch notes, logs, credits, reset, updates"
		};
		AutomationProperties.SetName(more, "More");
		more.Click += (object _, RoutedEventArgs _) =>
		{
			OpenLookMore(more);
		};
		Button[] array4 = new Button[2] { button2, more };
		for (int i = 0; i < array4.Length; i++)
		{
			WindowChrome.SetIsHitTestVisibleInChrome(array4[i], hitTestVisible: true);
		}
		TopRight.Children.Insert(1, button2);
		TopRight.Children.Insert(2, more);
		Grid grid = new Grid
		{
			Margin = new Thickness(56.0, 0.0, 0.0, 26.0)
		};
		Grid.SetColumnSpan(grid, 2);
		grid.RowDefinitions.Add(new RowDefinition());
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		StackPanel stackPanel3 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(0.0, 0.0, 24.0, 28.0)
		};
		Move(NamePanel, stackPanel3);
		_lookChapter = Words("", 16.0, FontWeights.SemiBold, null);
		_lookTitle = Words("", 92.0, FontWeights.ExtraBold, null, display: true);
		_lookTitle.Margin = new Thickness(-4.0, -2.0, 0.0, 0.0);
		_lookTitle.LineHeight = 96.0;
		_lookTitle.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
		_lookMeta = Words("", 18.0, FontWeights.Medium, null);
		_lookMeta.Margin = new Thickness(0.0, 2.0, 0.0, 22.0);
		stackPanel3.Children.Add(_lookChapter);
		stackPanel3.Children.Add(_lookTitle);
		stackPanel3.Children.Add(_lookMeta);
		stackPanel3.Children.Add(PlayRow(60.0, 236.0, 25.0));
		StackPanel stackPanel4 = StatusLine();
		stackPanel4.Margin = new Thickness(0.0, 18.0, 0.0, 0.0);
		stackPanel3.Children.Add(stackPanel4);
		Move(ProblemPanel, stackPanel3);
		grid.Children.Add(stackPanel3);
		StackPanel stackPanel5 = new StackPanel
		{
			Width = 304.0,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(0.0, 0.0, 40.0, 28.0)
		};
		Grid.SetColumn(stackPanel5, 1);
		Move(HomeShopCard, stackPanel5);
		HomeShopCard.Margin = new Thickness(0.0);
		HomeShopCard.CornerRadius = new CornerRadius(6.0);
		HomeShopCard.Padding = new Thickness(16.0, 14.0, 8.0, 8.0);
		grid.Children.Add(stackPanel5);
		StackPanel content2 = (StackPanel)(_lookBuilds = new StackPanel
		{
			Orientation = Orientation.Horizontal
		});
		ScrollViewer strip = new ScrollViewer
		{
			HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
			VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Content = content2,
			Focusable = false
		};
		_lookStrip = strip;
		strip.PreviewMouseWheel += (object _, MouseWheelEventArgs e) =>
		{
			strip.ScrollToHorizontalOffset(strip.HorizontalOffset - (double)e.Delta);
			e.Handled = true;
		};
		Grid.SetRow(strip, 1);
		Grid.SetColumnSpan(strip, 2);
		grid.Children.Add(strip);
		PageHome.Children.Add(grid);
	}

	private Button ShowcaseTile(LibraryBuild entry)
	{
		bool picked = IsPicked(entry);
		SeasonProfile seasonProfile = ReTilted.Launcher.Services.BuildDetector.PlayProfileFor(entry.Changelist, entry.Version) ?? ReTilted.Launcher.Services.BuildDetector.Seasons[0];
		Border border = ArtBox(seasonProfile.KeyArt, 168.0, 94.0, 5.0);
		border.BorderThickness = new Thickness(picked ? 2.5 : 0.0);
		border.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
		string text = LiveEvents.NameOf(entry.Changelist);
		if (text != null)
		{
			border.Child = LivePill(text);
			((Border)border.Child).Margin = new Thickness(6.0);
		}
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(1.0, 8.0, 0.0, 0.0)
		};
		stackPanel.Children.Add(Words(entry.Version, 14.0, FontWeights.Bold));
		TextBlock textBlock = Words(seasonProfile.Display.Split(" · ")[^1], 13.0, FontWeights.Medium, "MutedBrush");
		textBlock.Margin = new Thickness(8.0, 1.0, 0.0, 0.0);
		stackPanel.Children.Add(textBlock);
		StackPanel card = new StackPanel
		{
			Opacity = (picked ? 1.0 : 0.74)
		};
		card.Children.Add(border);
		card.Children.Add(stackPanel);
		Button button = BareButton(card, "RewyndFN " + entry.Version, () =>
		{
			PickBuild(entry);
		});
		button.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		button.MouseDoubleClick += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			PlayNow(entry);
		};
		button.ToolTip = (picked ? null : "Click to choose it, double-click to play it");
		button.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Fade(card, 1.0);
		};
		button.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Fade(card, picked ? 1.0 : 0.74);
		};
		return button;
	}

	private void Fade(UIElement element, double to)
	{
		if (_settings.ReducedMotion)
		{
			element.BeginAnimation(UIElement.OpacityProperty, null);
			element.Opacity = to;
		}
		else
		{
			element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(140L)));
		}
	}

	private string LookGreeting()
	{
		int hour = DateTime.Now.Hour;
		string text;
		if (hour < 5)
		{
			text = "Up late";
		}
		else if (hour < 12)
		{
			text = "Good morning";
		}
		else
		{
			text = ((hour < 18) ? "Good afternoon" : "Good evening");
		}
		if (!NameRule.IsMatch(_settings.PlayerName))
		{
			return text;
		}
		return text + ", " + _settings.PlayerName;
	}

	private StackPanel MacCaptionButtons()
	{
		StackPanel controls = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 14.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		WindowChrome.SetIsHitTestVisibleInChrome(controls, hitTestVisible: true);
		Add(Color.FromRgb(255, 95, 86), "Close", () => OnClose(this, new RoutedEventArgs()));
		Add(Color.FromRgb(255, 189, 46), "Minimize", () => OnMinimize(this, new RoutedEventArgs()));
		Add(Color.FromRgb(40, 201, 55), "Maximize", () => OnMaximize(this, new RoutedEventArgs()));
		return controls;
		void Add(Color color, string name, Action click)
		{
			Button button = new Button
			{
				Style = (Style)FindResource("CaptionButton"),
				Width = 18.0,
				Height = 18.0,
				Margin = new Thickness(0.0, 0.0, 7.0, 0.0),
				ToolTip = name,
				Content = new Border
				{
					Width = 12.0,
					Height = 12.0,
					CornerRadius = new CornerRadius(6.0),
					Background = new SolidColorBrush(color)
				}
			};
			AutomationProperties.SetName(button, name);
			WindowChrome.SetIsHitTestVisibleInChrome(button, hitTestVisible: true);
			button.Click += (object _, RoutedEventArgs _) => click();
			controls.Children.Add(button);
		}
	}

	private void SetupHarbor()
	{
		TopRow.Height = new GridLength(58.0);
		RailColumn.Width = new GridLength(92.0);
		WindowChrome.SetWindowChrome(this, new WindowChrome
		{
			CaptionHeight = 58.0,
			ResizeBorderThickness = new Thickness(6.0),
			GlassFrameThickness = new Thickness(0.0),
			CornerRadius = new CornerRadius(0.0),
			UseAeroCaptionButtons = false
		});
		Border shellSidebar = ShellSidebar;
		Brush background = (TopBar.Background = Brushes.Transparent);
		shellSidebar.Background = background;
		Border shellSidebar2 = ShellSidebar;
		Thickness borderThickness = (TopBar.BorderThickness = new Thickness(0.0));
		shellSidebar2.BorderThickness = borderThickness;
		Border border = new Border
		{
			CornerRadius = new CornerRadius(22.0),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(0.0, 0.0, 12.0, 12.0)
		};
		border.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
		border.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		Grid.SetRow(border, 1);
		Grid.SetColumn(border, 1);
		Root.Children.Insert(0, border);
		Image bannerArt = BannerArt;
		Border artFadeSide = ArtFadeSide;
		Visibility visibility = (ArtFadeFoot.Visibility = Visibility.Collapsed);
		Visibility visibility3 = (artFadeSide.Visibility = visibility);
		bannerArt.Visibility = visibility3;
		PageScrim.Opacity = 0.0;
		FrameworkElement[] array = new FrameworkElement[3] { PageDeck, KeyArt, FriendsPanel };
		foreach (FrameworkElement part in array)
		{
			part.Margin = new Thickness(0.0, 0.0, 12.0, 12.0);
			part.SizeChanged += (object _, SizeChangedEventArgs _) =>
			{
				part.Clip = new RectangleGeometry(new Rect(0.0, 0.0, part.ActualWidth, part.ActualHeight), 22.0, 22.0);
			};
		}
		RailDock.Margin = new Thickness(8.0, 0.0, 8.0, 14.0);
		RailBrand.Height = 58.0;
		RailBrand.Margin = new Thickness(0.0, 0.0, 0.0, 6.0);
		RailBrand.HorizontalAlignment = HorizontalAlignment.Center;
		RailLogo.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/mark.png"));
		RailLogo.Height = 24.0;
		NavHome.Content = "Play";
		NavHostFriends.Content = "Server";
		NavHostFriends.ClearValue(Control.ForegroundProperty);
		if (HostNavGlow.Parent is Grid grid)
		{
			grid.Margin = new Thickness(0.0, 0.0, 0.0, 2.0);
			foreach (UIElement child in grid.Children)
			{
				if (child is Border border2 && border2 != HostNavBadge)
				{
					border2.Visibility = Visibility.Collapsed;
				}
			}
		}
		HostNavBadge.VerticalAlignment = VerticalAlignment.Top;
		HostNavBadge.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
		StackPanel railVersion = RailVersion;
		visibility3 = (SideWords.Visibility = Visibility.Collapsed);
		railVersion.Visibility = visibility3;
		Border[] array2 = (from b in RailFoot.Children.OfType<Border>()
			where b != SideProfile
			select b).ToArray();
		for (int i = 0; i < array2.Length; i++)
		{
			array2[i].Visibility = Visibility.Collapsed;
		}
		SideProfile.Visibility = Visibility.Visible;
		SideProfile.HorizontalAlignment = HorizontalAlignment.Center;
		SideProfile.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		CloseRewyndFNTab.Content = null;
		CloseRewyndFNTab.Padding = new Thickness(0.0);
		CloseRewyndFNTab.Margin = new Thickness(6.0, 8.0, 6.0, 0.0);
		_greeting = Words(LookGreeting(), 19.0, FontWeights.Bold);
		_greeting.Margin = new Thickness(8.0, 0.0, 14.0, 0.0);
		_greeting.VerticalAlignment = VerticalAlignment.Center;
		_greeting.MaxWidth = 340.0;
		TopLeft.Margin = new Thickness(4.0, 0.0, 0.0, 0.0);
		TopLeft.Children.Insert(0, _greeting);
		BackButton.Visibility = Visibility.Collapsed;
		ForwardButton.Visibility = Visibility.Collapsed;
		CaptionControls.Visibility = Visibility.Collapsed;
		TopLeft.Children.Insert(0, MacCaptionButtons());
		Grid grid2 = new Grid
		{
			Margin = new Thickness(26.0, 24.0, 26.0, 10.0),
			MaxWidth = 1240.0
		};
		grid2.ColumnDefinitions.Add(new ColumnDefinition());
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(318.0)
		});
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 0.0, 22.0, 0.0)
		};
		grid2.Children.Add(stackPanel);
		Grid hero = new Grid
		{
			Height = 352.0
		};
		hero.SizeChanged += (object _, SizeChangedEventArgs _) =>
		{
			hero.Clip = new RectangleGeometry(new Rect(0.0, 0.0, hero.ActualWidth, hero.ActualHeight), 20.0, 20.0);
		};
		_heroArt = new Image
		{
			Stretch = Stretch.UniformToFill,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		RenderOptions.SetBitmapScalingMode(_heroArt, BitmapScalingMode.HighQuality);
		hero.Children.Add(_heroArt);
		hero.Children.Add(new Border
		{
			Background = new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(Color.FromArgb(221, 10, 14, 22), 0.0),
				new GradientStop(Color.FromArgb(132, 10, 14, 22), 0.46),
				new GradientStop(Color.FromArgb(0, 10, 14, 22), 0.86)
			}, 0.0)
		});
		StackPanel stackPanel2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(30.0, 0.0, 30.0, 30.0)
		};
		Move(NamePanel, stackPanel2);
		_lookChapter = Words("", 14.5, FontWeights.SemiBold, null);
		_lookTitle = Words("", 52.0, FontWeights.ExtraBold, null, display: true);
		_lookTitle.Margin = new Thickness(-2.0, 0.0, 0.0, 0.0);
		_lookMeta = Words("", 16.0, FontWeights.Medium, null);
		_lookMeta.Margin = new Thickness(0.0, 0.0, 0.0, 20.0);
		stackPanel2.Children.Add(_lookChapter);
		stackPanel2.Children.Add(_lookTitle);
		stackPanel2.Children.Add(_lookMeta);
		stackPanel2.Children.Add(PlayRow(50.0, 172.0, 19.0));
		hero.Children.Add(stackPanel2);
		hero.Children.Add(NewsSlide(hero, stackPanel2));
		stackPanel.Children.Add(hero);
		Move(ProblemPanel, stackPanel);
		ProblemPanel.MaxWidth = double.PositiveInfinity;
		ProblemPanel.HorizontalAlignment = HorizontalAlignment.Stretch;
		ProblemPanel.CornerRadius = new CornerRadius(16.0);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(2.0, 24.0, 0.0, 12.0)
		};
		Button button = new Button
		{
			Style = (Style)FindResource("GhostButton"),
			Content = "Open Library",
			Padding = new Thickness(14.0, 6.0, 14.0, 6.0),
			FontSize = 13.0
		};
		button.Click += (object _, RoutedEventArgs _) =>
		{
			NavLibrary.IsChecked = true;
		};
		DockPanel.SetDock(button, Dock.Right);
		dockPanel.Children.Add(button);
		TextBlock textBlock = Words("Your builds", 19.0, FontWeights.Bold);
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		dockPanel.Children.Add(textBlock);
		stackPanel.Children.Add(dockPanel);
		_lookBuilds = new WrapPanel();
		stackPanel.Children.Add(_lookBuilds);
		StackPanel stackPanel3 = new StackPanel();
		Grid.SetColumn(stackPanel3, 1);
		grid2.Children.Add(stackPanel3);
		StackPanel stackPanel4 = new StackPanel();
		stackPanel4.Children.Add(Words("When you press Play", 16.0, FontWeights.Bold));
		Move(FirstMatchSteps, stackPanel4);
		FirstMatchSteps.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		Border border3 = new Border
		{
			CornerRadius = new CornerRadius(20.0),
			Padding = new Thickness(20.0, 18.0, 20.0, 8.0),
			Child = stackPanel4,
			BorderThickness = new Thickness(1.0)
		};
		border3.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
		border3.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		stackPanel3.Children.Add(border3);
		Move(HomeShopCard, stackPanel3);
		HomeShopCard.Margin = new Thickness(0.0, 18.0, 0.0, 0.0);
		HomeShopCard.CornerRadius = new CornerRadius(20.0);
		HomeShopCard.Padding = new Thickness(18.0, 16.0, 10.0, 10.0);
		HomeShopCard.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
		ScrollViewer element = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Content = grid2,
			Focusable = false
		};
		Grid.SetColumnSpan(element, 2);
		PageHome.Children.Add(element);
	}

	private FrameworkElement NewsSlide(Grid hero, FrameworkElement play)
	{
		Grid slide = new Grid
		{
			Visibility = Visibility.Collapsed
		};
		slide.Children.Add(new Image
		{
			Source = PatchArt("patchnotes-hero.jpg"),
			Stretch = Stretch.UniformToFill,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		});
		slide.Children.Add(new Border
		{
			Background = new LinearGradientBrush(Color.FromArgb(238, 10, 14, 22), Color.FromArgb(48, 10, 14, 22), 0.0)
		});
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(30.0, 0.0, 30.0, 30.0),
			MaxWidth = 520.0,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		TextBlock element = Words("New in " + LauncherVersion(), 34.0, FontWeights.ExtraBold, null, display: true);
		stackPanel.Children.Add(element);
		string[] whatsNew = WhatsNew;
		for (int i = 0; i < whatsNew.Length; i++)
		{
			TextBlock textBlock = Words(whatsNew[i], 15.0, FontWeights.Medium, null);
			textBlock.TextWrapping = TextWrapping.Wrap;
			textBlock.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			stackPanel.Children.Add(textBlock);
		}
		Button button = new Button
		{
			Style = (Style)FindResource("GhostButton"),
			Content = "Read the patch notes",
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(0.0, 18.0, 0.0, 0.0),
			Height = 44.0
		};
		button.Click += (object _, RoutedEventArgs _) =>
		{
			NavPatchNotes.IsChecked = true;
		};
		stackPanel.Children.Add(button);
		slide.Children.Add(stackPanel);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(0.0, 0.0, 22.0, 20.0)
		};
		Panel.SetZIndex(stackPanel2, 2);
		List<Border> marks = new List<Border>();
		(string, int)[] array = new (string, int)[2]
		{
			("Play", 0),
			("What's new", 1)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string, int) tuple = array[i];
			string item = tuple.Item1;
			int index = tuple.Item2;
			Border border = new Border
			{
				Height = 10.0,
				Width = 10.0,
				CornerRadius = new CornerRadius(5.0),
				Background = Brushes.White
			};
			marks.Add(border);
			Border content = new Border
			{
				Padding = new Thickness(5.0, 8.0, 5.0, 8.0),
				Background = Brushes.Transparent,
				Child = border
			};
			stackPanel2.Children.Add(BareButton(content, item, () =>
			{
				Show(index);
			}));
		}
		hero.Children.Add(stackPanel2);
		Show(0);
		return slide;
		void Show(int num)
		{
			slide.Visibility = ((num != 1) ? Visibility.Collapsed : Visibility.Visible);
			play.Visibility = ((num != 0) ? Visibility.Collapsed : Visibility.Visible);
			for (int j = 0; j < marks.Count; j++)
			{
				marks[j].Width = ((j == num) ? 26 : 10);
				marks[j].Opacity = ((j == num) ? 1.0 : 0.55);
			}
			if (num == 1 && !_settings.ReducedMotion)
			{
				slide.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(260L)));
			}
		}
	}

	private Button HarborCard(LibraryBuild entry)
	{
		bool flag = IsPicked(entry);
		SeasonProfile seasonProfile = ReTilted.Launcher.Services.BuildDetector.PlayProfileFor(entry.Changelist, entry.Version) ?? ReTilted.Launcher.Services.BuildDetector.Seasons[0];
		Border border = ArtBox(seasonProfile.KeyArt, 199.0, 112.0, 14.0);
		Grid grid = (Grid)(border.Child = new Grid());
		border.BorderThickness = new Thickness(flag ? 2.5 : 0.0);
		border.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
		string text = LiveEvents.NameOf(entry.Changelist);
		if (text != null)
		{
			Border border2 = LivePill(text);
			border2.Margin = new Thickness(9.0);
			grid.Children.Add(border2);
		}
		Border circle = new Border
		{
			Width = 44.0,
			Height = 44.0,
			CornerRadius = new CornerRadius(22.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(0.0, 0.0, 10.0, 10.0),
			Opacity = 0.0
		};
		circle.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
		System.Windows.Shapes.Path path = new System.Windows.Shapes.Path
		{
			Data = Geometry.Parse("M0,0 L11,6.5 L0,13 Z"),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(3.0, 0.0, 0.0, 0.0)
		};
		path.SetResourceReference(Shape.FillProperty, "AccentInkBrush");
		circle.Child = path;
		Button button = BareButton(circle, "Play RewyndFN " + entry.Version, () =>
		{
			PlayNow(entry);
		});
		button.HorizontalAlignment = HorizontalAlignment.Right;
		button.VerticalAlignment = VerticalAlignment.Bottom;
		button.ToolTip = "Play now";
		grid.Children.Add(button);
		StackPanel dockPanel = new StackPanel
		{
			Margin = new Thickness(3.0, 9.0, 3.0, 0.0)
		};
		dockPanel.Children.Add(Words(seasonProfile.Display, 12.5, FontWeights.SemiBold));
		TextBlock textBlock = Words("RewyndFN " + entry.Version + " · CL-" + entry.Changelist, 11.5, FontWeights.Medium, "MutedBrush");
		textBlock.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
		dockPanel.Children.Add(textBlock);
		StackPanel stackPanel = new StackPanel
		{
			Width = 199.0
		};
		stackPanel.Children.Add(border);
		stackPanel.Children.Add(dockPanel);
		Button button2 = BareButton(stackPanel, "RewyndFN " + entry.Version, () =>
		{
			PickBuild(entry);
		});
		button2.Margin = new Thickness(0.0, 0.0, 14.0, 16.0);
		button2.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Fade(circle, 1.0);
		};
		button2.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Fade(circle, 0.0);
		};
		button.GotKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			Fade(circle, 1.0);
		};
		button.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			Fade(circle, 0.0);
		};
		return button2;
	}

	private void BuildLookPicker()
	{
		LookPicker.Children.Clear();
		Look[] all = Looks.All;
		foreach (Look look in all)
		{
			bool flag = _settings.Theme.Look == look.Id;
			StackPanel stackPanel = new StackPanel
			{
				Width = 208.0
			};
			stackPanel.Children.Add(new Viewbox
			{
				Width = 208.0,
				Child = LookPicture(look)
			});
			StackPanel stackPanel2 = new StackPanel
			{
				Margin = new Thickness(14.0, 10.0, 14.0, 13.0)
			};
			stackPanel2.Children.Add(Words(look.Name, 15.0, FontWeights.Bold));
			TextBlock textBlock = Words((flag && look.Id != Looks.Active) ? "Opens with the next start" : look.About, 12.5, FontWeights.Normal, "MutedBrush");
			textBlock.TextWrapping = TextWrapping.Wrap;
			textBlock.Height = 50.0;
			stackPanel2.Children.Add(textBlock);
			stackPanel.Children.Add(stackPanel2);
			Button button = new Button
			{
				Content = stackPanel,
				Cursor = Cursors.Hand,
				Margin = new Thickness(0.0, 0.0, 12.0, 12.0),
				Template = CardTemplate(),
				Background = (Brush)FindResource("RaisedBrush"),
				BorderBrush = (Brush)FindResource(flag ? "AccentBrush" : "LineBrush"),
				BorderThickness = new Thickness((!flag) ? 1 : 2)
			};
			AutomationProperties.SetName(button, look.Name + " look");
			button.Click += (object _, RoutedEventArgs _) =>
			{
				PickLook(look);
			};
			LookPicker.Children.Add(button);
		}
	}

	private FrameworkElement LookPicture(Look look)
	{
		Color ink = ThemeService.Parse(look.Background, Colors.Black);
		SolidColorBrush solidColorBrush = new SolidColorBrush(ThemeService.Parse(look.Accent, Colors.Gold));
		Brush brush = new SolidColorBrush(Color.FromArgb(92, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		Brush brush2 = new SolidColorBrush(Color.FromArgb(38, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		BitmapImage art = Art((_build?.PlayProfile ?? ReTilted.Launcher.Services.BuildDetector.Seasons[0]).KeyArt, 480);
		Canvas canvas = new Canvas
		{
			Width = 262.0,
			Height = 148.0,
			Background = new SolidColorBrush(ink),
			ClipToBounds = true
		};
		if (look.Id == "showcase")
		{
			Box(0.0, 0.0, 262.0, 148.0, Picture(), 0.0);
			Box(0.0, 0.0, 262.0, 148.0, Fade(90.0), 0.0);
			for (int i = 0; i < 6; i++)
			{
				Box(12 + i * 24, 10.0, 17.0, 3.0, (i == 0) ? Brushes.White : brush);
			}
			Box(12.0, 62.0, 92.0, 15.0, Brushes.White, 3.0);
			Box(12.0, 86.0, 56.0, 14.0, solidColorBrush);
			Box(72.0, 86.0, 34.0, 14.0, brush2);
			for (int j = 0; j < 6; j++)
			{
				Box(12 + j * 45, 114.0, 40.0, 24.0, (j == 1) ? solidColorBrush : brush);
			}
		}
		else if (look.Id == "harbor")
		{
			Box(24.0, 16.0, 232.0, 126.0, brush2, 9.0);
			for (int k = 0; k < 6; k++)
			{
				Box(6.0, 22 + k * 16, 12.0, 9.0, (k == 0) ? solidColorBrush : brush2, 4.5);
			}
			Box(32.0, 24.0, 148.0, 62.0, Picture(), 7.0);
			Box(38.0, 70.0, 32.0, 10.0, solidColorBrush, 5.0);
			for (int l = 0; l < 4; l++)
			{
				Box(32 + l * 38, 95.0, 34.0, 22.0, (l == 0) ? Picture() : brush, 5.0);
			}
			Box(187.0, 24.0, 62.0, 44.0, brush2, 7.0);
			Box(187.0, 74.0, 62.0, 60.0, brush2, 7.0);
		}
		else
		{
			Box(48.0, 0.0, 214.0, 148.0, Picture(), 0.0);
			Box(48.0, 0.0, 214.0, 148.0, Fade(180.0), 0.0);
			Box(0.0, 0.0, 48.0, 148.0, new SolidColorBrush(ink), 0.0);
			for (int m = 0; m < 7; m++)
			{
				Box(8.0, 22 + m * 14, 32.0, 7.0, (m == 0) ? brush : brush2, 3.0);
			}
			Box(60.0, 74.0, 70.0, 13.0, Brushes.White);
			Box(60.0, 98.0, 58.0, 16.0, solidColorBrush, 3.0);
			Box(194.0, 20.0, 58.0, 84.0, brush2, 6.0);
		}
		return canvas;
		void Box(double x, double y, double w, double h, Brush fill, double corner = 2.0)
		{
			Border element = new Border
			{
				Width = w,
				Height = h,
				Background = fill,
				CornerRadius = new CornerRadius(corner)
			};
			Canvas.SetLeft(element, x);
			Canvas.SetTop(element, y);
			canvas.Children.Add(element);
		}
		Brush Fade(double angle)
		{
			return new LinearGradientBrush(Color.FromArgb(16, ink.R, ink.G, ink.B), Color.FromArgb(242, ink.R, ink.G, ink.B), angle);
		}
		Brush Picture()
		{
			return new ImageBrush(art)
			{
				Stretch = Stretch.UniformToFill
			};
		}
	}

	private void PickLook(Look look)
	{
		if (_settings.Theme.Look == look.Id && Looks.Active == look.Id)
		{
			return;
		}
		if (!_playStarting)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					goto IL_0054;
				}
			}
			if (!(look.Id != Looks.Active) || LauncherDialog.Show(this, "Switch to " + look.Name + "?", "RewyndFN restarts to change its look. Your builds, settings and profile stay as they are.", null, 0, "Switch", "Cancel") == 0)
			{
				_settings.Theme.Look = look.Id;
				string preset = _settings.Theme.Preset;
				if ((preset == "classic" || preset == "fortnite-classic") ? true : false)
				{
					_settings.Theme.Preset = "classic";
					_settings.Theme.Accent = look.Accent;
					_settings.Theme.Background = look.Background;
				}
				_settings.Save();
				if (look.Id == Looks.Active)
				{
					ApplyTheme();
					BuildThemeEditor();
				}
				else
				{
					RestartQuietly();
				}
			}
			return;
		}
		goto IL_0054;
		IL_0054:
		ShowToast("Close RewyndFN first, then change the look.");
	}

	private void RestartQuietly()
	{
		try
		{
			string processPath = Environment.ProcessPath;
			if (processPath != null)
			{
				Process.Start(new ProcessStartInfo(processPath, "--restarted")
				{
					UseShellExecute = true
				});
			}
		}
		catch (Exception ex)
		{
			Log.Write("restart: " + ex.Message);
		}
		Application.Current.Shutdown();
	}

	private async Task LoadModsAsync()
	{
		CancellationTokenSource modsSave = _modsSave;
		if (modsSave != null && !modsSave.IsCancellationRequested && _savingMods)
		{
			return;
		}
		int request = ++_modsRequest;
		try
		{
			await PopulateModsAsync(request);
		}
		catch (Exception value)
		{
			Log.Write($"Settings initialization failed: {value}");
			if (request == _modsRequest)
			{
				_loadingMods = false;
				ModsPanel.IsEnabled = false;
				ModsNote.Text = "Game options couldn't load. Reopen Settings to retry. Details are in Logs.";
			}
		}
	}

	private async Task PopulateModsAsync(int request)
	{
		if (_modOpen == null)
		{
			BuildInputModRows();
			BuildAdvancedRows();
		}
		UpdateTesterTab();
		RefreshFriendsPlay();
		LoadStwHeroesAsync();
		_loadingMods = true;
		FpsPicker.SelectedItem = FpsPicker.Items.OfType<ComboBoxItem>().FirstOrDefault((ComboBoxItem i) => (string)i.Tag == _settings.FrameRateLimit.ToString()) ?? FpsPicker.Items[0];
		_loadingMods = false;
		if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(20L))))
		{
			ModsPanel.IsEnabled = false;
			ModsNote.Text = "The backend is starting. The match mods show up once it's ready.";
			return;
		}
		try
		{
			MatchMods matchMods = await GameMods.ReadAsync(BackendService.Port, CancellationToken.None);
			if (request == _modsRequest)
			{
				_loadingMods = true;
				BotsToggle.IsChecked = matchMods.Bots;
				BotCountSlider.Value = (matchMods.Bots ? matchMods.BotCount : Math.Clamp(_settings.BotCount, 1, 99));
				BotSkillSlider.Value = Math.Clamp(matchMods.BotSkill, 1, 10);
				FillTeamToggle.IsChecked = matchMods.FillTeams;
				CheatsToggle.IsChecked = matchMods.Cheats;
				LateJoinToggle.IsChecked = matchMods.LateJoin;
				WarmupSlider.Value = matchMods.WarmupSeconds;
				MatchVbucksToggle.IsChecked = matchMods.MatchVbucks;
				SnowMapRow.Visibility = Visibility.Visible;
				GliderToggle.IsChecked = matchMods.GliderRedeploy;
				DoublePumpToggle.IsChecked = (_doublePump = matchMods.DoublePump);
				SnowMapToggle.IsChecked = (_snowLoaded = matchMods.SnowMap == "full");
				SiphonToggle.IsChecked = matchMods.Siphon;
				HighTickToggle.IsChecked = matchMods.HighTick;
				StormRecoveryToggle.IsChecked = matchMods.StormRecovery;
				ChestPicker.SelectedIndex = matchMods.Chest;
				XpRate.Value = matchMods.XpRate;
				BotMatsSlider.Value = matchMods.BotMats;
				BotShieldSlider.Value = matchMods.BotShield;
				BotPassiveSlider.Value = matchMods.BotPassive;
				RespawnToggle.IsChecked = matchMods.Respawn;
				BloomSlider.Value = (_bloom = matchMods.Bloom);
				QuietSpotsToggle.IsChecked = matchMods.QuietSpots;
				HotDropsBox.Text = matchMods.HotDrops;
				HotShareSlider.Value = matchMods.HotShare;
				ArenaSkillToggle.IsChecked = matchMods.ArenaSkill;
				KillAmmoSlider.Value = matchMods.KillAmmo;
				LateBotsSlider.Value = matchMods.LateBots;
				LateBotsAfterSlider.Value = matchMods.LateBotsAfter;
				SmartMatesToggle.IsChecked = matchMods.SmartMates;
				StwMatesToggle.IsChecked = matchMods.StwMates;
				KillMatsSlider.Value = matchMods.KillMats;
				KillVbucksSlider.Value = matchMods.KillVbucks;
				WinVbucksSlider.Value = matchMods.WinVbucks;
				string loadout = ((!(matchMods.Slots == "00000")) ? matchMods.Slots : (matchMods.Drop switch
				{
					1 => "10000", 
					2 => "02000", 
					3 => "12060", 
					_ => "00000", 
				}));
				SetLoadout(loadout);
				ConfirmMode.IsEnabled = false;
				MainWindow mainWindow = this;
				int confirmedMode = (GameModePicker.SelectedIndex = (matchMods.Hunt ? 2 : (matchMods.LateGame ? 1 : 0)));
				mainWindow._confirmedMode = confirmedMode;
				_lateGame = matchMods.LateGame;
				BuildBotProfile(matchMods.Profile);
				ModsPanel.IsEnabled = true;
				ModsNote.Text = "The game server's options. They apply from your next match.";
				UpdateModsText();
			}
		}
		catch (Exception ex)
		{
			ModsPanel.IsEnabled = false;
			ModsNote.Text = "Couldn't read the match mods: " + ex.Message;
		}
		finally
		{
			if (request == _modsRequest)
			{
				_loadingMods = false;
			}
		}
	}

	private void UpdateModsText()
	{
		BotsOptions.IsEnabled = BotsToggle.IsChecked == true;
		BotsOptions.Visibility = Visibility.Visible;
		BotCountText.Text = $"{(int)BotCountSlider.Value} bots";
		int num = (int)Math.Round(BotSkillSlider.Value);
		BotSkillText.Text = $"{num} · {SkillNames[Math.Clamp(num, 1, 10) - 1]}";
		string text;
		if (BotSkillHint != null)
		{
			TextBlock botSkillHint = BotSkillHint;
			if (num <= 6)
			{
				if (num <= 2)
				{
					text = "Slow to react, slow to shoot, misses a lot. Rarely builds.";
				}
				else
				{
					text = ((num > 4) ? "Hits about a quarter to a third of its shots, like an average player." : "Takes a second to react and misses often. Builds now and then.");
				}
			}
			else
			{
				text = ((num > 8) ? "Reacts in a quarter second, tracks closely, builds fast and often." : "Reacts fast, tracks well and boxes up when shot at.");
			}
			botSkillHint.Text = text;
		}
		ShowBotSkillUse();
		XpRateText.Text = $"{XpRate.Value:0.##}x";
		BotMatsText.Text = ((BotMatsSlider.Value < 0.0) ? "30" : ((int)BotMatsSlider.Value).ToString());
		BotShieldText.Text = ((BotShieldSlider.Value <= 0.0) ? "Off" : ((int)BotShieldSlider.Value).ToString());
		BotPassiveText.Text = ((BotPassiveSlider.Value <= 0.0) ? "Off" : ((int)BotPassiveSlider.Value).ToString());
		TextBlock bloomText = BloomText;
		double value = BloomSlider.Value;
		if (value == 100.0)
		{
			text = "Normal";
		}
		else
		{
			text = ((value != 0.0) ? $"{(int)BloomSlider.Value}%" : "None");
		}
		bloomText.Text = text;
		HotShareText.Text = $"{(int)HotShareSlider.Value}%";
		KillAmmoText.Text = ((KillAmmoSlider.Value <= 0.0) ? "Off" : ((int)KillAmmoSlider.Value).ToString());
		KillMatsText.Text = ((KillMatsSlider.Value <= 0.0) ? "Off" : ((int)KillMatsSlider.Value).ToString());
		KillVbucksText.Text = ((KillVbucksSlider.Value <= 0.0) ? "None" : $"{(int)KillVbucksSlider.Value:N0}");
		WinVbucksText.Text = ((WinVbucksSlider.Value <= 0.0) ? "None" : $"{(int)WinVbucksSlider.Value:N0}");
		LateBotsText.Text = ((LateBotsSlider.Value <= 0.0) ? "Off" : $"{(int)LateBotsSlider.Value} bots");
		LateBotsAfterText.Text = $"{(int)LateBotsAfterSlider.Value} out";
		LateBotsAfterRow.Visibility = ((!(LateBotsSlider.Value > 0.0)) ? Visibility.Collapsed : Visibility.Visible);
		WarmupText.Text = $"{(int)WarmupSlider.Value} s";
	}

	private void OnModsChanged(object sender, RoutedEventArgs e)
	{
		QueueModsSave();
	}

	private void OnPoolChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!_loadingMods)
		{
			QueueModsSave();
		}
	}

	private void OnGameModeChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!_loadingMods && GameModePicker != null)
		{
			ConfirmMode.IsEnabled = GameModePicker.SelectedIndex != _confirmedMode;
		}
	}

	private async void OnConfirmMode(object sender, RoutedEventArgs e)
	{
		if (_loadingMods || !ModsPanel.IsEnabled || GameModePicker.SelectedIndex < 0)
		{
			return;
		}
		_modsSave?.Cancel();
		_modsRequest++;
		CancellationTokenSource cancellationTokenSource = (_modsSave = new CancellationTokenSource());
		_savingMods = true;
		StackPanel matchGroup = MatchGroup;
		bool isEnabled = (ModsPanel.IsEnabled = false);
		matchGroup.IsEnabled = isEnabled;
		try
		{
			await SaveModsAsync(cancellationTokenSource.Token, GameModePicker.SelectedIndex);
		}
		finally
		{
			StackPanel matchGroup2 = MatchGroup;
			isEnabled = (ModsPanel.IsEnabled = true);
			matchGroup2.IsEnabled = isEnabled;
			ConfirmMode.IsEnabled = GameModePicker.SelectedIndex != _confirmedMode;
		}
	}

	private void OnHotDrops(object sender, TextChangedEventArgs e)
	{
		if (!_loadingMods && IsLoaded)
		{
			QueueModsSave();
		}
	}

	private void OnModsSlider(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		QueueModsSave();
	}

	private void OnVbucksSlider(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (IsLoaded && !_loadingMods && MatchVbucksToggle != null)
		{
			MatchVbucksToggle.IsChecked = true;
		}
		QueueModsSave();
	}

	private void QueueModsSave()
	{
		if (!IsLoaded || BotCountText == null || BotSkillText == null || WarmupText == null || WinVbucksText == null || LateBotsAfterRow == null || BotsOptions == null)
		{
			return;
		}
		UpdateModsText();
		if (!_loadingMods)
		{
			_modsSave?.Cancel();
			_modsRequest++;
			_savingMods = true;
			if (_settings.BotCount != (int)BotCountSlider.Value)
			{
				_settings.BotCount = (int)BotCountSlider.Value;
				SaveSettingsQuietly();
			}
			SaveModsAsync((_modsSave = new CancellationTokenSource()).Token);
		}
	}

	protected override async void OnClosing(CancelEventArgs e)
	{
		base.OnClosing(e);
		if (e.Cancel || !_savingMods || _closingAfterSave || _modsSave == null)
		{
			return;
		}
		e.Cancel = (_closingAfterSave = true);
		_modsSave.Cancel();
		using CancellationTokenSource limit = new CancellationTokenSource(TimeSpan.FromSeconds(3L));
		await SaveModsAsync(limit.Token, null, now: true);
		Dispatcher.BeginInvoke(new Action(Close));
	}

	private async Task SaveModsAsync(CancellationToken cancellation, int? requestedMode = null, bool now = false)
	{
		_ = 2;
		try
		{
			if (!requestedMode.HasValue && !now)
			{
				await Task.Delay(500, cancellation);
			}
			int mode = requestedMode ?? _confirmedMode;
			bool snow = SnowMapToggle.IsChecked == true;
			bool changedSnow = SnowMapRow.Visibility == Visibility.Visible && snow != _snowLoaded;
			int port = BackendService.Port;
			bool valueOrDefault = BotsToggle.IsChecked == true;
			int botCount = (int)BotCountSlider.Value;
			int botSkill = (int)Math.Round(BotSkillSlider.Value);
			bool valueOrDefault2 = FillTeamToggle.IsChecked == true;
			bool valueOrDefault3 = CheatsToggle.IsChecked == true;
			bool valueOrDefault4 = LateJoinToggle.IsChecked == true;
			int warmupSeconds = (int)WarmupSlider.Value;
			bool valueOrDefault5 = MatchVbucksToggle.IsChecked == true;
			string? botProfile = _botProfile;
			bool valueOrDefault6 = SiphonToggle.IsChecked == true;
			bool valueOrDefault7 = HighTickToggle.IsChecked == true;
			bool valueOrDefault8 = StormRecoveryToggle.IsChecked == true;
			bool lateGame = mode == 1;
			string? snowMap;
			if (changedSnow)
			{
				snowMap = (snow ? "full" : "event");
			}
			else
			{
				snowMap = null;
			}
			await GameMods.WriteAsync(port, new MatchMods(valueOrDefault, botCount, botSkill, valueOrDefault2, valueOrDefault3, valueOrDefault4, warmupSeconds, valueOrDefault5, botProfile, valueOrDefault6, valueOrDefault7, valueOrDefault8, lateGame, snowMap, mode == 2, ChestPicker.SelectedIndex, 0, _starterSlots, (int)BotMatsSlider.Value, XpRate.Value, GliderToggle.IsChecked == true, (int)KillAmmoSlider.Value, (int)KillMatsSlider.Value, DoublePumpToggle.IsChecked == true, (int)LateBotsSlider.Value, (int)LateBotsAfterSlider.Value, SmartMatesToggle.IsChecked == true, StwMatesToggle.IsChecked == true, (int)BotShieldSlider.Value, (int)BloomSlider.Value, QuietSpotsToggle.IsChecked == true, HotDropsBox.Text.Trim(), (int)HotShareSlider.Value, ArenaSkillToggle.IsChecked == true, (int)BotPassiveSlider.Value, RespawnToggle.IsChecked == true, (int)KillVbucksSlider.Value, (int)WinVbucksSlider.Value), cancellation);
			_doublePump = DoublePumpToggle.IsChecked == true;
			_bloom = (int)BloomSlider.Value;
			if (requestedMode.HasValue)
			{
				MatchMods matchMods = await GameMods.ReadAsync(BackendService.Port, cancellation);
				if (matchMods.Hunt != (mode == 2) || matchMods.LateGame != (mode == 1))
				{
					throw new InvalidOperationException("Game mode could not be confirmed. Try again.");
				}
				_confirmedMode = mode;
				_lateGame = matchMods.LateGame;
				_firstMatchKey = "";
				UpdateFirstMatch(_build != null);
			}
			if (changedSnow)
			{
				_snowLoaded = snow;
			}
			ShowToast(requestedMode.HasValue ? "Game mode confirmed for the next match." : "Match mods saved. They apply from your next match.");
		}
		catch (OperationCanceledException)
		{
			if (!cancellation.IsCancellationRequested)
			{
				ShowToast("Settings timed out. Try again.");
			}
		}
		catch (Exception ex2)
		{
			ShowToast("Couldn't save the match mods: " + ex2.Message);
		}
		finally
		{
			CancellationTokenSource? modsSave = _modsSave;
			if (modsSave != null && modsSave.Token == cancellation)
			{
				_savingMods = false;
			}
		}
	}

	private void OnFpsChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_loadingMods || !(FpsPicker.SelectedItem is ComboBoxItem comboBoxItem))
		{
			return;
		}
		_settings.FrameRateLimit = int.Parse((string)comboBoxItem.Tag);
		try
		{
			_settings.Save();
		}
		catch
		{
		}
		if (_settings.FrameRateLimit < 0)
		{
			return;
		}
		try
		{
			GameMods.WriteFrameRateLimit(_settings.FrameRateLimit);
		}
		catch (Exception ex)
		{
			Log.Write("FPS cap: " + ex.Message);
		}
	}

	private Brush Theme(string key)
	{
		return (Brush)FindResource(key);
	}

	private static FrameworkElement? RowOf(FrameworkElement? control)
	{
		FrameworkElement result = null;
		for (DependencyObject dependencyObject = control; dependencyObject != null; dependencyObject = LogicalTreeHelper.GetParent(dependencyObject))
		{
			if (dependencyObject is Border border && LogicalTreeHelper.GetParent(border) is StackPanel)
			{
				result = border;
			}
		}
		return result;
	}

	private static FrameworkElement? NamedRow(Panel list, string name)
	{
		return list.Children.OfType<FrameworkElement>().FirstOrDefault((FrameworkElement row) => AutomationProperties.GetName(row) == name);
	}

	private FrameworkElement? InputRow(string name)
	{
		return _modBorrowed.Select(((FrameworkElement Row, Panel Home, int Index) b) => b.Row).FirstOrDefault((FrameworkElement r) => AutomationProperties.GetName(r) == name) ?? NamedRow(InputModRows, name) ?? NamedRow(GraphicsModRows, name);
	}

	private CheckBox? InputSwitch(string name)
	{
		FrameworkElement frameworkElement = InputRow(name);
		if (frameworkElement == null)
		{
			return null;
		}
		return Inside<CheckBox>(frameworkElement);
	}

	private static T? Inside<T>(DependencyObject root) where T : DependencyObject
	{
		foreach (DependencyObject item in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
		{
			if (item is T result)
			{
				return result;
			}
			T val = Inside<T>(item);
			if (val != null)
			{
				return val;
			}
		}
		return null;
	}

	private List<ModCard> MakeModCards()
	{
		List<ModCard> list = new List<ModCard>();
		list.Add(Own("Bots", "Bots", "Fill your matches, from beginners to sweats.", "bots", BotsToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Bots", "Bot teammates", "Empty places on your duo or squad get a bot.", "botteam", FillTeamToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Bots", "Smarter teammates", "They split up, loot their own buildings and give you room.", "smartmates", SmartMatesToggle, Array.Empty<FrameworkElement>()));
		list.Add(new ModCard("Bots", "Bot friends", "Bots in your friends list. Invite them, whisper them orders.", "botfriends", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(RowOf(BotFriendsPanel))));
		list.Add(Input("Bots", "Talk to your bots", "Say \"push\" or \"revive me\" and they do it.", "voiceorders", Array.Empty<string>()));
		list.Add(new ModCard("Bots", "Bot names", "Give the bots in your matches your own names.", "botnames", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(RowOf(BotNamesPanel))));
		list.Add(Slide("Bots", "Bots that join later", "New bots glide in as others go out.", "laterbots", LateBotsSlider, () => (LateBotsSlider.Value > 0.0) ? $"{(int)LateBotsSlider.Value} BOTS" : null));
		list.Add(new ModCard("Bots", "Hot drops", "Pick the places the lobby fights over.", "hotdrops", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(RowOf(HotDropsBox)), null, () => (HotDropsBox.Text.Trim().Length <= 0) ? null : "YOURS"));
		list.Add(Own("Bots", "Arena by skill", "The higher your division, the better its bots.", "arenaskill", ArenaSkillToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Bots", "Bots at quiet places", "Some land at lone houses and spots without a name.", "quietspots", QuietSpotsToggle, Array.Empty<FrameworkElement>()));
		list.Add(Slide("Bots", "Bot passiveness", "Fewer fights, and they back off when they can.", "ev_spy", BotPassiveSlider, () => (BotPassiveSlider.Value > 0.0) ? $"{(int)BotPassiveSlider.Value}%" : null));
		list.Add(Slide("Bots", "Bot starting shield", "Bots jump from the bus with the shield you pick.", "botshield", BotShieldSlider, () => (BotShieldSlider.Value > 0.0) ? $"{(int)BotShieldSlider.Value} SHIELD" : null));
		list.Add(Slide("Bots", "Bot material drops", "How much each bot leaves behind.", "botmats", BotMatsSlider, () => (!(BotMatsSlider.Value < 0.0)) ? $"{(int)BotMatsSlider.Value}" : null));
		list.Add(new ModCard("Match", "Game mode", "Battle Royale, Late Game or 1v99.", "mode", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(RowOf(GameModePicker)), null, () => _confirmedMode switch
		{
			1 => "LATE GAME", 
			2 => "1V99", 
			_ => null, 
		}));
		list.Add(new ModCard("Match", "Event Menu", "Start live events from inside your match.", "eventmenu", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(InputRow("Event Menu")), null, () => (!(_settings.EventMenu == "off")) ? EventMenuKeyLabel.ToUpperInvariant() : null));
		list.Add(new ModCard("Match", "Time of day", "One-click morning, noon, sunset or midnight in your hosted match.", "eventmenu", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(InputRow("Time of day")), null, () => (_settings.MatchHour >= 0) ? $"{_settings.MatchHour:00}:00" : null));
		list.Add(new ModCard("Match", "Starting loadout", "Jump from the bus with your own five items.", "loadout", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(RowOf(StarterBar)), null, () => (!_starterSlots.Any((char slot) => slot != '0')) ? null : "SET"));
		list.Add(new ModCard("Match", "Chest weapon", "Every chest has the weapon you pick.", "chest", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(RowOf(ChestPicker)), null, () => (ChestPicker.SelectedIndex <= 0) ? null : "SET"));
		list.Add(new ModCard("Match", "Inventory order", "What you pick up goes to the slot you chose for it.", "order", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(InputRow("Inventory order")), null, () => (!_settings.SlotOrder.Any((char slot) => slot != '0')) ? null : "SET"));
		list.Add(Own("Match", "Double Pump", "Swap between two shotguns and fire right away.", "doublepump", DoublePumpToggle, Array.Empty<FrameworkElement>()));
		list.Add(Slide("Match", "Gun bloom", "From dead straight shots to wild spray.", "bloom", BloomSlider, () =>
		{
			double value = BloomSlider.Value;
			if (value == 100.0)
			{
				return (string?)null;
			}
			return (value != 0.0) ? $"{(int)BloomSlider.Value}%" : "NO BLOOM";
		}));
		list.Add(Own("Match", "Siphon", "Health and shield for every elimination.", "siphon", SiphonToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Match", "Respawn Again", "Eliminated? Drop right back in, like in Creative.", "ev_island", RespawnToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Match", "Glider redeploy", "Open your glider again on any big fall.", "glider", GliderToggle, Array.Empty<FrameworkElement>()));
		list.Add(Slide("Match", "Kill reward: materials", "Wood, stone and metal for every elimination.", "killmats", KillMatsSlider, () => (KillMatsSlider.Value > 0.0) ? $"+{(int)KillMatsSlider.Value}" : null));
		list.Add(Slide("Match", "Kill reward: ammo", "Ammo for the gun in your hands.", "killammo", KillAmmoSlider, () => (KillAmmoSlider.Value > 0.0) ? $"+{(int)KillAmmoSlider.Value}" : null));
		list.Add(Slide("Match", "XP multiplier", "Level up faster, up to double.", "xp", XpRate, () => (XpRate.Value > 1.0) ? $"{XpRate.Value:0.##}X" : null));
		list.Add(Own("Match", "Earn V-Bucks in matches", "For every elimination and Victory Royale.", "vbucks", MatchVbucksToggle, Array.Empty<FrameworkElement>()));
		list.Add(Slide("Match", "V-Bucks per elimination", "Pick what each bot pays you, up to 5,000.", "vbucks", KillVbucksSlider, () => (MatchVbucksToggle.IsChecked == true && KillVbucksSlider.Value != 50.0) ? $"{(int)KillVbucksSlider.Value:N0}" : null));
		list.Add(Slide("Match", "V-Bucks per win", "Pick what a Victory Royale pays you, up to 5,000.", "vbucks", WinVbucksSlider, () => (MatchVbucksToggle.IsChecked == true && WinVbucksSlider.Value != 250.0) ? $"{(int)WinVbucksSlider.Value:N0}" : null));
		list.Add(Own("Match", "Full snow map", "The whole island under snow, on 7.20, 7.30 and 11.31.", "snow", SnowMapToggle, Array.Empty<FrameworkElement>()));
		list.Add(Slide("Match", "Warmup length", "How long you wait before the bus.", "warmup", WarmupSlider, () => $"{(int)WarmupSlider.Value} S"));
		list.Add(Own("Match", "Join during the warmup", "A match takes players until the bus leaves.", "latejoin", LateJoinToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Match", "High-tick server", "Your match server runs twice as often.", "hightick", HighTickToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Match", "Unseen storm recovery", "Bots stuck in the storm come back to the circle.", "recovery", StormRecoveryToggle, Array.Empty<FrameworkElement>()));
		list.Add(Input("Building & moving", "Confirm edit on release", "Let go of the mouse and the edit is done.", "confirm", new string[1] { "Controller confirm button" }));
		list.Add(Input("Building & moving", "Reset on release", "One press puts a piece back to normal.", "reset", new string[1] { "Controller reset button" }));
		list.Add(Input("Building & moving", "Turbo Building", "Hold to keep placing, at your speed.", "turbo", Array.Empty<string>()));
		list.Add(new ModCard("Building & moving", "Scroll wheel binds", "Scroll to reset, edit, jump or place, in every season.", "wheel", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(InputRow("Scroll wheel")), null, Wheel));
		list.Add(Input("Building & moving", "No pre-edits", "Your edit key never reshapes the next piece.", "preedit", Array.Empty<string>()));
		list.Add(Input("Building & moving", "Sprint By Default", "Move to sprint, hold sprint to walk.", "sprint", Array.Empty<string>()));
		list.Add(Input("Building & moving", "Auto Run", "One key and you keep running.", "autorun", Array.Empty<string>()));
		list.Add(new ModCard("Looks & sound", "Field of view", "See more of the island, live while you play.", "fov", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(InputRow("Field of view")), null, () => (_settings.Fov > 0) ? $"{_settings.Fov}°" : null));
		list.Add(Input("Looks & sound", "First Person", "Play Battle Royale through your own eyes.", "firstperson", Array.Empty<string>()));
		list.Add(Own("Looks & sound", "Custom crosshair", "Your own crosshair over the game.", "crosshair", CrosshairToggle, Array.Empty<FrameworkElement>()));
		list.Add(new ModCard("Looks & sound", "Potato Graphics", "Smooth, blurry textures, from a little to a lot.", "potato", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(InputRow("Potato Graphics")), null, () => (_settings.PotatoGraphics > 0) ? $"{_settings.PotatoGraphics}" : null));
		list.Add(Input("Looks & sound", "Bubble Builds", "Puffy, simple builds and more FPS.", "bubble", Array.Empty<string>()));
		list.Add(new ModCard("Looks & sound", "Battle Bus customizer", "Colors and patterns for your own bus.", "ev_bus", () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(InputRow("Battle Bus customizer")), () => InputSwitch("Battle Bus customizer"))
		{
			Extra = (StackPanel body) =>
			{
				body.Children.Add(BusStudioWithGame());
			},
			Wide = true
		});
		list.Add(Own("Locker", "Full locker", "Every cosmetic, with or without the max level.", "locker", UnlockToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Locker", "Save the World heroes", "Wear any Save the World hero in Battle Royale.", "stwheroes", StwHeroesToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Locker", "Both Ghost and Shadow styles", "Finish one side's mission, wear both styles.", "ghostshadow", BothStylesToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Locker", "Default Skins", "The classic default outfits in your locker.", "defaults", DefaultSkinsToggle, Array.Empty<FrameworkElement>()));
		list.Add(Own("Save the World", "Save the World teammates", "Up to three bot heroes fight beside you.", "stwmates", StwMatesToggle, Array.Empty<FrameworkElement>()));
		list.Add(Input("Save the World", "Save the World voice lines", "Your hero talks in Battle Royale too.", "stwvoice", Array.Empty<string>()));
		list.Add(Own("Save the World", "Cheat commands", "Fly, speed, ammo and more from the console.", "cheats", CheatsToggle, Array.Empty<FrameworkElement>()));
		return list;
		ModCard Input(string category, string name, string line, string art, params string[] more)
		{
			return new ModCard(category, name, line, art, () => more.Prepend(name).Select(InputRow), () => InputSwitch(name));
		}
		static ModCard Own(string category, string title, string line, string art, CheckBox toggle, params FrameworkElement[] more)
		{
			return new ModCard(category, title, line, art, () => more.Prepend(toggle).Select(RowOf), () => toggle);
		}
		static ModCard Slide(string category, string title, string line, string art, Slider slider, Func<string?> state)
		{
			return new ModCard(category, title, line, art, () => new _003C_003Ez__ReadOnlySingleElementList<FrameworkElement>(RowOf(slider)), null, state);
		}
		string? Wheel()
		{
			if ((_settings.WheelUp + _settings.WheelDown).Length <= 0)
			{
				return null;
			}
			return "ON";
		}
	}

	private void TakeModsOutOfSettings()
	{
		if (_modStore == null)
		{
			_modStore = new StackPanel
			{
				Visibility = Visibility.Collapsed
			};
			PageMods.Children.Add(_modStore);
			FrameworkElement[] array = new FrameworkElement[8] { GameModePicker, ChestPicker, StarterBar, DefaultSkinsToggle, UnlockToggle, StwHeroesToggle, BothStylesToggle, CrosshairToggle };
			foreach (FrameworkElement control in array)
			{
				Take(RowOf(control));
			}
			array = new FrameworkElement[3] { BotsGroup, InputModRows, GraphicsModRows };
			foreach (FrameworkElement frameworkElement in array)
			{
				Take(frameworkElement);
				frameworkElement.Visibility = Visibility.Visible;
			}
		}
		void Take(FrameworkElement? row)
		{
			if (row?.Parent is Panel panel)
			{
				panel.Children.Remove(row);
				_modStore.Children.Add(row);
			}
		}
	}

	private void BuildModsPage()
	{
		TakeModsOutOfSettings();
		if (_modList != null)
		{
			return;
		}
		_modCards = MakeModCards();
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(48.0, 0.0, 48.0, 56.0)
		};
		_modScroll = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = stackPanel
		};
		stackPanel.Children.Add(ModsHeader());
		_modChips = new WrapPanel
		{
			Margin = new Thickness(0.0, 18.0, 0.0, 6.0)
		};
		stackPanel.Children.Add(_modChips);
		_modList = new StackPanel();
		stackPanel.Children.Add(_modList);
		PageMods.Children.Add(_modScroll);
		_modDrawerLayer = new Grid
		{
			Visibility = Visibility.Collapsed
		};
		Border border = new Border
		{
			Background = new SolidColorBrush(Color.FromArgb(150, 4, 6, 12)),
			Cursor = Cursors.Hand
		};
		border.MouseLeftButtonDown += (object _, MouseButtonEventArgs _) =>
		{
			CloseModDrawer();
		};
		_modDrawerLayer.Children.Add(border);
		_modDrawerBody = new StackPanel();
		_modDrawer = new Border
		{
			Width = 520.0,
			HorizontalAlignment = HorizontalAlignment.Right,
			BorderThickness = new Thickness(1.0, 0.0, 0.0, 0.0),
			Child = new ScrollViewer
			{
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Content = _modDrawerBody
			},
			Effect = new DropShadowEffect
			{
				BlurRadius = 40.0,
				ShadowDepth = 0.0,
				Opacity = 0.6
			}
		};
		_modDrawer.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
		_modDrawer.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		_modDrawerLayer.Children.Add(_modDrawer);
		PageMods.Children.Add(_modDrawerLayer);
		PageMods.PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape && _modOpen != null)
			{
				CloseModDrawer();
				e.Handled = true;
			}
		};
		ShowModCategory(_modCategory);
	}

	private Border ModsHeader()
	{
		Grid head = new Grid
		{
			Height = 150.0,
			ClipToBounds = true
		};
		Image image = new Image
		{
			Source = Art("hero-s5.jpg", 1500),
			Stretch = Stretch.UniformToFill,
			VerticalAlignment = VerticalAlignment.Center
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		head.Children.Add(image);
		head.Children.Add(new Border
		{
			Background = new LinearGradientBrush(Color.FromArgb(235, 8, 10, 18), Color.FromArgb(40, 8, 10, 18), 0.0)
		});
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(34.0, 0.0, 0.0, 0.0),
			MaxWidth = 520.0
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = "MODS",
			FontFamily = Burbank,
			FontSize = 56.0,
			Foreground = Brushes.White,
			LineHeight = 54.0,
			LineStackingStrategy = LineStackingStrategy.BlockLineHeight
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = "Flip a switch to turn one on. Click its name to change it.",
			Foreground = new SolidColorBrush(Color.FromRgb(214, 220, 234)),
			FontSize = 15.0,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
		});
		_modCount = new TextBlock
		{
			FontWeight = FontWeights.Bold,
			FontSize = 13.0,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		_modCount.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
		stackPanel.Children.Add(_modCount);
		head.Children.Add(stackPanel);
		Grid grid = new Grid
		{
			Width = 250.0,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(0.0, 0.0, 24.0, 22.0)
		};
		_modSearch = new TextBox
		{
			Height = 40.0,
			Padding = new Thickness(14.0, 0.0, 14.0, 0.0),
			VerticalContentAlignment = VerticalAlignment.Center,
			FontSize = 14.0
		};
		AutomationProperties.SetName(_modSearch, "Search mods");
		TextBlock hint = new TextBlock
		{
			Text = "Search mods",
			IsHitTestVisible = false,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(17.0, 0.0, 0.0, 0.0)
		};
		hint.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
		_modSearch.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			hint.Visibility = ((_modSearch.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
			ShowModCategory(_modCategory);
		};
		grid.Children.Add(_modSearch);
		grid.Children.Add(hint);
		head.Children.Add(grid);
		Border result = new Border
		{
			CornerRadius = new CornerRadius(18.0),
			Margin = new Thickness(0.0, 26.0, 0.0, 0.0),
			Child = head
		};
		head.SizeChanged += (object _, SizeChangedEventArgs _) =>
		{
			head.Clip = new RectangleGeometry(new Rect(0.0, 0.0, head.ActualWidth, head.ActualHeight), 18.0, 18.0);
		};
		return result;
	}

	private void ShowModCategory(string category)
	{
		if (_modList == null || _modChips == null)
		{
			return;
		}
		_modCategory = category;
		string wanted = _modSearch?.Text.Trim() ?? "";
		_modChips.Children.Clear();
		string[] modCategories = ModCategories;
		foreach (string name in modCategories)
		{
			bool num = name == category && wanted.Length == 0;
			Button button = new Button
			{
				Content = name,
				FontSize = 13.5,
				FontWeight = FontWeights.SemiBold,
				Padding = new Thickness(17.0, 9.0, 17.0, 9.0),
				Margin = new Thickness(0.0, 0.0, 8.0, 8.0),
				Style = (Style)FindResource("GhostButton")
			};
			if (num)
			{
				button.SetResourceReference(Control.BackgroundProperty, "AccentBrush");
				button.SetResourceReference(Control.ForegroundProperty, "InkBrush");
				button.IsHitTestVisible = false;
			}
			button.Click += (object _, RoutedEventArgs _) =>
			{
				TextBox modSearch = _modSearch;
				if (modSearch != null)
				{
					string text2 = modSearch.Text;
					if (text2 != null && text2.Length > 0)
					{
						_modCategory = name;
						modSearch.Text = "";
						goto IL_0060;
					}
				}
				ShowModCategory(name);
				goto IL_0060;
				IL_0060:
				_modScroll?.ScrollToTop();
			};
			_modChips.Children.Add(button);
		}
		_modList.Children.Clear();
		int shown = 0;
		if (wanted.Length > 0)
		{
			Lines("Found", _modCards.Where(Shows));
			shown += ShowEvents(_modList, alone: false, Matches);
		}
		else
		{
			switch (category)
			{
			case "Popular":
			{
				List<ModCard> list = PopularMods.Select((string title) => _modCards.FirstOrDefault((ModCard card) => card.Title == title)).OfType<ModCard>().Where(Shows)
					.ToList();
				shown = list.Count;
				_modList.Children.Add(CardGrid(list.Select((ModCard card) => ViewOf(card, line: false))));
				_modList.Children.Add(Muted("There's more behind the buttons at the top, or type what you're after in the search.", new Thickness(2.0, 16.0, 0.0, 0.0)));
				break;
			}
			case "Turned on":
				Lines("Turned on", _modCards.Where((ModCard card) => Shows(card) && CountsAsOn(card)));
				break;
			case "Events":
				shown = ShowEvents(_modList, alone: true, Matches);
				break;
			default:
				foreach (string name2 in ModCategories.Where((string text2) =>
				{
					bool flag2;
					switch (text2)
					{
					case "Popular":
					case "Turned on":
					case "All":
					case "Events":
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					return !flag2;
				}))
				{
					if (category != "All" && category != name2)
					{
						continue;
					}
					List<ModCard> cards = _modCards.Where((ModCard card) => card.Category == name2 && Shows(card)).ToList();
					if (category == "All" || !ModGroups.TryGetValue(name2, out (string, string[])[] value))
					{
						Lines(name2, cards);
						continue;
					}
					HashSet<string> named = value.SelectMany(((string Heading, string[] Mods) group) => group.Mods).ToHashSet();
					for (int num2 = 0; num2 < value.Length; num2++)
					{
						(string, string[]) tuple = value[num2];
						string item = tuple.Item1;
						string[] item2 = tuple.Item2;
						bool flag = num2 == value.Length - 1;
						IEnumerable<ModCard> first = item2.Select((string title) => cards.FirstOrDefault((ModCard card) => card.Title == title)).OfType<ModCard>();
						IEnumerable<ModCard> second;
						if (!flag)
						{
							IEnumerable<ModCard> enumerable = Array.Empty<ModCard>();
							second = enumerable;
						}
						else
						{
							second = cards.Where((ModCard card) => !named.Contains(card.Title));
						}
						Lines(item, first.Concat(second));
					}
				}
				break;
			}
		}
		void Lines(string heading, IEnumerable<ModCard> all)
		{
			List<ModCard> list2 = all.ToList();
			if (list2.Count != 0)
			{
				shown += list2.Count;
				_modList.Children.Add(ModTitle(heading));
				_modList.Children.Add(LineGrid(list2.Select((ModCard card) => ViewOf(card, line: true))));
			}
		}
		if (shown == 0)
		{
			UIElementCollection children = _modList.Children;
			string text;
			if (wanted.Length > 0)
			{
				text = "No mod matches \"" + wanted + "\".";
			}
			else
			{
				text = ((category == "Turned on") ? "Nothing is on. Pick a category above and flip a switch." : "Nothing here for this version.");
			}
			children.Add(Muted(text, new Thickness(2.0, 26.0, 0.0, 0.0)));
		}
		RefreshModCards();
		bool Matches(string title, string line)
		{
			if (wanted.Length != 0 && !title.Contains(wanted, StringComparison.OrdinalIgnoreCase))
			{
				return line.Contains(wanted, StringComparison.OrdinalIgnoreCase);
			}
			return true;
		}
		bool Shows(ModCard card)
		{
			return Matches(card.Title, card.Line);
		}
	}

	private TextBlock ModTitle(string text)
	{
		return new TextBlock
		{
			Text = text.ToUpperInvariant(),
			FontFamily = Burbank,
			FontSize = 24.0,
			Foreground = Theme("PaperBrush"),
			Margin = new Thickness(2.0, 20.0, 0.0, 8.0)
		};
	}

	private static UniformGrid CardGrid(IEnumerable<UIElement> cards)
	{
		UniformGrid grid = new UniformGrid
		{
			Columns = 3,
			Margin = new Thickness(-8.0, 0.0, -8.0, 0.0),
			VerticalAlignment = VerticalAlignment.Top
		};
		foreach (UIElement card in cards)
		{
			if (card is FrameworkElement { Parent: Panel parent })
			{
				parent.Children.Remove(card);
			}
			grid.Children.Add(card);
		}
		grid.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			if (e.WidthChanged)
			{
				grid.Columns = Math.Clamp((int)(e.NewSize.Width / 268.0), 1, 6);
			}
		};
		return grid;
	}

	private static UniformGrid LineGrid(IEnumerable<UIElement> lines)
	{
		UniformGrid grid = new UniformGrid
		{
			Columns = 2,
			Margin = new Thickness(-5.0, 0.0, -5.0, 0.0),
			VerticalAlignment = VerticalAlignment.Top
		};
		foreach (UIElement line in lines)
		{
			if (line is FrameworkElement { Parent: Panel parent })
			{
				parent.Children.Remove(line);
			}
			grid.Children.Add(line);
		}
		grid.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			if (e.WidthChanged)
			{
				grid.Columns = ((!(e.NewSize.Width >= 820.0)) ? 1 : 2);
			}
		};
		return grid;
	}

	private Border ViewOf(ModCard card, bool line)
	{
		if (card.View != null && card.IsLine == line)
		{
			return card.View;
		}
		card.IsLine = line;
		CheckBox checkBox = (card.Toggle = null);
		if (card.Switch != null)
		{
			ModCard modCard = card;
			CheckBox checkBox2 = new CheckBox
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			CheckBox checkBox3 = checkBox2;
			modCard.Toggle = checkBox2;
			checkBox = checkBox3;
			AutomationProperties.SetName(checkBox, card.Title);
			checkBox.Click += (object _, RoutedEventArgs _) =>
			{
				FlipMod(card);
			};
		}
		string art = "Mods/" + card.Art + ".jpg";
		Border view;
		Border border;
		TextBlock textBlock;
		if (line)
		{
			(view, border, textBlock) = LineCard(card.Title, card.Line, art, checkBox, () =>
			{
				OpenModDrawer(card);
			});
		}
		else
		{
			(view, border, textBlock) = PictureCard(card.Title, card.Line, art, checkBox, () =>
			{
				OpenModDrawer(card);
			});
		}
		ModCard modCard2 = card;
		ModCard modCard3 = card;
		Border pill = border;
		TextBlock pillText = textBlock;
		modCard2.Pill = pill;
		modCard3.PillText = pillText;
		return card.View = view;
	}

	private (Border View, Border Pill, TextBlock PillText) LineCard(string title, string line, string art, CheckBox? toggle, Action open)
	{
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(10.0, 9.0, 14.0, 9.0)
		};
		ImageSource imageSource = null;
		try
		{
			imageSource = Art(art, 160);
		}
		catch (Exception ex)
		{
			Log.Write("mods art " + art + ": " + ex.Message);
		}
		Border border = new Border
		{
			Width = 58.0,
			Height = 44.0,
			CornerRadius = new CornerRadius(8.0),
			Margin = new Thickness(0.0, 0.0, 13.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		if (imageSource != null)
		{
			border.Background = new ImageBrush(imageSource)
			{
				Stretch = Stretch.UniformToFill
			};
		}
		DockPanel.SetDock(border, Dock.Left);
		dockPanel.Children.Add(border);
		TextBlock textBlock = new TextBlock
		{
			FontSize = 11.0,
			FontWeight = FontWeights.ExtraBold,
			Foreground = new SolidColorBrush(Color.FromRgb(6, 33, 15))
		};
		Border border2 = new Border
		{
			CornerRadius = new CornerRadius(9.0),
			Padding = new Thickness(9.0, 3.0, 9.0, 3.0),
			Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = textBlock,
			Visibility = Visibility.Collapsed
		};
		border2.SetResourceReference(Border.BackgroundProperty, "GoodBrush");
		if (toggle != null)
		{
			DockPanel.SetDock(toggle, Dock.Right);
			toggle.Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
			dockPanel.Children.Add(toggle);
		}
		else
		{
			TextBlock element = new TextBlock
			{
				Text = "›",
				FontSize = 22.0,
				Foreground = Theme("MutedBrush"),
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(12.0, -4.0, 4.0, 0.0)
			};
			DockPanel.SetDock(element, Dock.Right);
			dockPanel.Children.Add(element);
			DockPanel.SetDock(border2, Dock.Right);
			dockPanel.Children.Add(border2);
		}
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = title,
			FontSize = 14.5,
			FontWeight = FontWeights.SemiBold,
			Foreground = Theme("PaperBrush"),
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = line,
			FontSize = 12.0,
			Foreground = Theme("MutedBrush"),
			TextTrimming = TextTrimming.CharacterEllipsis,
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		});
		dockPanel.Children.Add(stackPanel);
		Border view = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(5.0, 4.0, 5.0, 4.0),
			Child = dockPanel,
			Cursor = Cursors.Hand,
			Focusable = true,
			ToolTip = line
		};
		AutomationProperties.SetName(view, title);
		view.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
		view.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		view.MouseEnter += (object _, MouseEventArgs _) =>
		{
			view.SetResourceReference(Border.BackgroundProperty, "RaisedHoverBrush");
		};
		view.MouseLeave += (object _, MouseEventArgs _) =>
		{
			view.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
		};
		view.MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			if (!OnToggle(e.OriginalSource))
			{
				open();
			}
		};
		view.KeyDown += (object _, KeyEventArgs e) =>
		{
			Key key = e.Key;
			bool flag = ((key == Key.Return || key == Key.Space) ? true : false);
			if (flag && !OnToggle(e.OriginalSource))
			{
				open();
				e.Handled = true;
			}
		};
		return (View: view, Pill: border2, PillText: textBlock);
		bool OnToggle(object at)
		{
			if (toggle != null && at is DependencyObject dependencyObject)
			{
				if (dependencyObject != toggle)
				{
					return toggle.IsAncestorOf(dependencyObject);
				}
				return true;
			}
			return false;
		}
	}

	private (Border View, Border Pill, TextBlock PillText) PictureCard(string title, string line, string art, CheckBox? toggle, Action open)
	{
		Grid grid = new Grid
		{
			Height = 138.0,
			ClipToBounds = true
		};
		ScaleTransform zoom = new ScaleTransform(1.0, 1.0);
		ImageSource source = null;
		try
		{
			source = Art(art, 460);
		}
		catch (Exception ex)
		{
			Log.Write("mods art " + art + ": " + ex.Message);
		}
		Image image = new Image
		{
			Source = source,
			Stretch = Stretch.UniformToFill,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = zoom,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		grid.Children.Add(image);
		grid.Children.Add(new Border
		{
			Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(120, 0, 0, 0), 90.0)
		});
		TextBlock textBlock = new TextBlock
		{
			FontSize = 11.0,
			FontWeight = FontWeights.ExtraBold,
			Foreground = new SolidColorBrush(Color.FromRgb(6, 33, 15))
		};
		Border pill = new Border
		{
			CornerRadius = new CornerRadius(9.0),
			Padding = new Thickness(9.0, 3.0, 9.0, 3.0),
			Margin = new Thickness(10.0),
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			Child = textBlock,
			Visibility = Visibility.Collapsed
		};
		pill.SetResourceReference(Border.BackgroundProperty, "GoodBrush");
		grid.Children.Add(pill);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(16.0, 13.0, 14.0, 15.0)
		};
		if (toggle != null)
		{
			DockPanel.SetDock(toggle, Dock.Right);
			toggle.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
			dockPanel.Children.Add(toggle);
		}
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = title,
			FontSize = 15.5,
			FontWeight = FontWeights.Bold,
			Foreground = Theme("PaperBrush"),
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = line,
			FontSize = 12.5,
			Foreground = Theme("MutedBrush"),
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0),
			Height = 36.0,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		dockPanel.Children.Add(stackPanel);
		StackPanel inner = new StackPanel();
		inner.Children.Add(grid);
		inner.Children.Add(dockPanel);
		inner.SizeChanged += (object _, SizeChangedEventArgs _) =>
		{
			inner.Clip = new RectangleGeometry(new Rect(0.0, 0.0, inner.ActualWidth, inner.ActualHeight), 13.0, 13.0);
		};
		Border view = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(1.5),
			Margin = new Thickness(8.0),
			Child = inner,
			Cursor = Cursors.Hand,
			Focusable = true,
			VerticalAlignment = VerticalAlignment.Top
		};
		AutomationProperties.SetName(view, title);
		view.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
		view.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
		view.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Lean(1.07);
			view.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
		};
		view.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Lean(1.0);
			view.SetResourceReference(Border.BorderBrushProperty, (pill.Visibility == Visibility.Visible) ? "GoodBrush" : "LineBrush");
		};
		view.MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			if (!OnToggle(e.OriginalSource))
			{
				open();
			}
		};
		view.KeyDown += (object _, KeyEventArgs e) =>
		{
			Key key = e.Key;
			bool flag = ((key == Key.Return || key == Key.Space) ? true : false);
			if (flag && !OnToggle(e.OriginalSource))
			{
				open();
				e.Handled = true;
			}
		};
		return (View: view, Pill: pill, PillText: textBlock);
		void Lean(double to)
		{
			if (!_settings.ReducedMotion)
			{
				DoubleAnimation animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(220L))
				{
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				};
				zoom.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
				zoom.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
			}
		}
		bool OnToggle(object obj)
		{
			if (toggle != null && obj is DependencyObject dependencyObject)
			{
				if (dependencyObject != toggle)
				{
					return toggle.IsAncestorOf(dependencyObject);
				}
				return true;
			}
			return false;
		}
	}

	private void FlipMod(ModCard card)
	{
		CheckBox checkBox = card.Switch?.Invoke();
		if (checkBox == null)
		{
			Log.Write("mods: " + card.Title + " has no control behind it");
			ShowToast(card.Title + " couldn't be switched. Restart the launcher and try again.");
			RefreshModCards();
		}
		else if (!checkBox.IsEnabled || (BotsGroupHolds(checkBox) && !ModsPanel.IsEnabled))
		{
			ShowToast("The backend is still starting. Try again in a moment.");
			RefreshModCards();
		}
		else
		{
			checkBox.IsChecked = card.Toggle?.IsChecked.GetValueOrDefault() ?? false;
			checkBox.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, checkBox));
			RefreshModCards();
		}
	}

	private bool BotsGroupHolds(DependencyObject control)
	{
		for (DependencyObject dependencyObject = control; dependencyObject != null; dependencyObject = LogicalTreeHelper.GetParent(dependencyObject))
		{
			if (dependencyObject == ModsPanel)
			{
				return true;
			}
		}
		return false;
	}

	private static bool CountsAsOn(ModCard card)
	{
		if (card.IsOn)
		{
			return card.Title != "Warmup length";
		}
		return false;
	}

	private void RefreshModCards()
	{
		if (_modCount == null)
		{
			return;
		}
		int num = 0;
		foreach (ModCard modCard in _modCards)
		{
			bool isOn = modCard.IsOn;
			if (CountsAsOn(modCard))
			{
				num++;
			}
			if (modCard.View == null)
			{
				continue;
			}
			if (modCard.Toggle != null)
			{
				modCard.Toggle.IsChecked = isOn;
			}
			if (modCard.Pill != null && modCard.PillText != null)
			{
				modCard.PillText.Text = modCard.State?.Invoke() ?? "ON";
				modCard.Pill.Visibility = ((!isOn) ? Visibility.Collapsed : Visibility.Visible);
				if (!modCard.View.IsMouseOver || modCard.IsLine)
				{
					modCard.View.SetResourceReference(Border.BorderBrushProperty, isOn ? "GoodBrush" : "LineBrush");
				}
			}
		}
		_modCount.Text = num switch
		{
			1 => "1 mod is on", 
			0 => "Nothing is on: pure RewyndFN.", 
			_ => $"{num} mods are on", 
		};
	}

	private void OpenModDrawer(ModCard card)
	{
		CloseModDrawer(now: true);
		_modOpen = card;
		_modDrawer.Width = (card.Wide ? Math.Clamp(PageMods.ActualWidth - 24.0, 520.0, 980.0) : 520.0);
		FillDrawer(card.Title, card.About ?? card.Line, "Mods/" + card.Art + ".jpg");
		foreach (FrameworkElement item in card.Rows())
		{
			if (item?.Parent is Panel panel)
			{
				_modBorrowed.Add((item, panel, panel.Children.IndexOf(item)));
				panel.Children.Remove(item);
				_modDrawerBody.Children.Add(new Border
				{
					Margin = new Thickness(24.0, 0.0, 24.0, 6.0),
					Child = item
				});
				string helpText = AutomationProperties.GetHelpText(item);
				if (helpText != null && helpText.Length > 0)
				{
					_modDrawerBody.Children.Add(Muted(helpText, new Thickness(28.0, 4.0, 28.0, 14.0)));
				}
			}
		}
		if (card.Wide)
		{
			((Grid)_modDrawerBody.Children[0]).Height = 84.0;
			_modDrawerBody.Children[1].Visibility = Visibility.Collapsed;
		}
		card.Extra?.Invoke(_modDrawerBody);
		if (_modBorrowed.Any(((FrameworkElement Row, Panel Home, int Index) b) => BotsGroupHolds(b.Home)))
		{
			_modDrawerBody.Children.Add(Muted(ModsNote.Text, new Thickness(28.0, 0.0, 28.0, 24.0)));
		}
		ShowDrawer();
	}

	private void FillDrawer(string title, string about, string art)
	{
		StackPanel modDrawerBody = _modDrawerBody;
		modDrawerBody.Children.Clear();
		Grid grid = new Grid
		{
			Height = 214.0,
			ClipToBounds = true
		};
		try
		{
			grid.Children.Add(new Image
			{
				Source = Art(art, 640),
				Stretch = Stretch.UniformToFill,
				VerticalAlignment = VerticalAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Center
			});
		}
		catch
		{
		}
		grid.Children.Add(new Border
		{
			Background = new LinearGradientBrush(Color.FromArgb(20, 0, 0, 0), Color.FromArgb(225, 6, 8, 14), 90.0)
		});
		grid.Children.Add(new TextBlock
		{
			Text = title.ToUpperInvariant(),
			FontFamily = Burbank,
			FontSize = 38.0,
			Foreground = Brushes.White,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(28.0, 0.0, 28.0, 14.0),
			TextWrapping = TextWrapping.Wrap
		});
		Button button = new Button
		{
			Content = "✕",
			Width = 36.0,
			Height = 36.0,
			FontSize = 15.0,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 14.0, 14.0, 0.0),
			Padding = new Thickness(0.0),
			Style = (Style)FindResource("GhostButton")
		};
		AutomationProperties.SetName(button, "Close");
		button.Click += (object _, RoutedEventArgs _) =>
		{
			CloseModDrawer();
		};
		grid.Children.Add(button);
		modDrawerBody.Children.Add(grid);
		modDrawerBody.Children.Add(new TextBlock
		{
			Text = about,
			FontSize = 14.5,
			LineHeight = 21.0,
			Foreground = Theme("PaperBrush"),
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(28.0, 18.0, 28.0, 16.0)
		});
	}

	private void ShowDrawer()
	{
		_modDrawerLayer.Visibility = Visibility.Visible;
		((ScrollViewer)_modDrawer.Child).ScrollToTop();
		if (!_settings.ReducedMotion)
		{
			TranslateTransform translateTransform = new TranslateTransform(70.0, 0.0);
			_modDrawer.RenderTransform = translateTransform;
			translateTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(230L))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				}
			});
			_modDrawerLayer.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(150L)));
		}
	}

	private void CloseModDrawer(bool now = false)
	{
		if (_modDrawerLayer == null)
		{
			return;
		}
		foreach (var (frameworkElement, panel, val) in Enumerable.Reverse(_modBorrowed))
		{
			if (frameworkElement.Parent is Border border)
			{
				border.Child = null;
			}
			panel.Children.Insert(Math.Min(val, panel.Children.Count), frameworkElement);
		}
		_modBorrowed.Clear();
		_modDrawerBody.Children.Clear();
		_modOpen = null;
		_modDrawerLayer.Visibility = Visibility.Collapsed;
		if (!now)
		{
			RefreshModCards();
		}
	}

	private async Task OpenModsPageAsync()
	{
		BuildModsPage();
		CloseModDrawer();
		await LoadModsAsync();
		RefreshModCards();
		await LoadEventsAsync();
	}

	private void OpenPatchNotes()
	{
		if (!_patchNotesBuilt)
		{
			BuildPatchNotes();
			_patchNotesBuilt = true;
		}
	}

	private void ClosePatchNotes()
	{
	}

	private static string LauncherVersion()
	{
		string text = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
		int num = text.IndexOf('+');
		if (num <= 0)
		{
			if (text.Length <= 0)
			{
				return "0.3.3";
			}
			return text;
		}
		return text.Substring(0, num);
	}

	private static ImageSource? PatchArt(string file)
	{
		try
		{
			return new BitmapImage(new Uri("pack://application:,,,/Assets/" + file))
			{
				DecodePixelWidth = 1400
			};
		}
		catch (Exception ex)
		{
			Log.Write("patch notes art " + file + ": " + ex.Message);
			return null;
		}
	}

	private void BuildPatchNotes()
	{
		PatchNotesHost.Children.Clear();
		FontFamily fontFamily = (FontFamily)PageShop.Resources["ShopBurbank"];
		Brush paper = (Brush)FindResource("PaperBrush");
		Brush foreground = (Brush)FindResource("MutedBrush");
		string text = LauncherVersion();
		PatchRelease patchRelease = PatchReleases.FirstOrDefault((PatchRelease r) => !r.Upcoming) ?? PatchReleases[^1];
		PatchRelease patchRelease2 = PatchReleases.FirstOrDefault((PatchRelease r) => r.Upcoming);
		Grid grid = new Grid
		{
			Height = 360.0,
			ClipToBounds = true
		};
		Image image = new Image
		{
			Source = PatchArt("patchnotes-hero.jpg"),
			Stretch = Stretch.UniformToFill,
			VerticalAlignment = VerticalAlignment.Top,
			RenderTransformOrigin = new Point(0.3, 0.3)
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		ScaleTransform scaleTransform = (ScaleTransform)(image.RenderTransform = new ScaleTransform(1.0, 1.0));
		DoubleAnimation animation = new DoubleAnimation(1.0, 1.08, TimeSpan.FromSeconds(18L))
		{
			AutoReverse = true,
			RepeatBehavior = RepeatBehavior.Forever,
			EasingFunction = new SineEase
			{
				EasingMode = EasingMode.EaseInOut
			}
		};
		scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
		scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
		grid.Children.Add(image);
		grid.Children.Add(new Border
		{
			Background = new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(Color.FromArgb(0, 8, 10, 18), 0.35),
				new GradientStop(Color.FromArgb(250, 8, 10, 18), 1.0)
			}, 90.0)
		});
		DockPanel dockPanel = new DockPanel
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(36.0, 0.0, 36.0, 26.0)
		};
		Border element = new Border
		{
			Width = 128.0,
			Height = 72.0,
			CornerRadius = new CornerRadius(8.0),
			ClipToBounds = true,
			Margin = new Thickness(0.0, 0.0, 18.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = new Image
			{
				Source = PatchArt("patchnotes-icon.png"),
				Stretch = Stretch.UniformToFill
			}
		};
		DockPanel.SetDock(element, Dock.Left);
		dockPanel.Children.Add(element);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = "v" + text + " PATCH NOTES",
			FontFamily = fontFamily,
			FontSize = 58.0,
			Foreground = Brushes.White,
			Effect = new DropShadowEffect
			{
				BlurRadius = 14.0,
				ShadowDepth = 0.0,
				Opacity = 0.7
			}
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = patchRelease.Title + "  ·  " + patchRelease.When,
			FontSize = 15.0,
			Foreground = new SolidColorBrush(Color.FromArgb(225, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		});
		dockPanel.Children.Add(stackPanel);
		grid.Children.Add(dockPanel);
		TranslateTransform translateTransform = (TranslateTransform)(dockPanel.RenderTransform = new TranslateTransform(0.0, 20.0));
		translateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(20.0, 0.0, TimeSpan.FromMilliseconds(550L))
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		});
		dockPanel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(550L)));
		PatchNotesHost.Children.Add(grid);
		StackPanel stackPanel2 = new StackPanel
		{
			Margin = new Thickness(32.0, 20.0, 32.0, 32.0)
		};
		Grid grid2 = new Grid();
		StackPanel[] array = new StackPanel[2]
		{
			new StackPanel(),
			new StackPanel()
		};
		double[] array2 = new double[2];
		for (int num = 0; num < 2; num++)
		{
			grid2.ColumnDefinitions.Add(new ColumnDefinition());
			Grid.SetColumn(array[num], num);
			grid2.Children.Add(array[num]);
		}
		int num2 = 0;
		PatchSection[] sections = patchRelease.Sections;
		foreach (PatchSection patchSection in sections)
		{
			int num4 = ((array2[1] < array2[0]) ? 1 : 0);
			array[num4].Children.Add(SectionCard(patchSection, fontFamily, paper, num2++));
			array2[num4] += 2.5 + (double)patchSection.Lines.Sum((string line) => 1 + line.Length / 60);
		}
		stackPanel2.Children.Add(grid2);
		if (patchRelease2 != null)
		{
			Border border = SectionCard(new PatchSection("Coming in v" + patchRelease2.Version, patchRelease2.Sections.SelectMany((PatchSection x) => x.Lines).ToArray()), fontFamily, paper, num2++);
			border.Margin = new Thickness(6.0, 10.0, 6.0, 0.0);
			stackPanel2.Children.Add(border);
		}
		stackPanel2.Children.Add(new TextBlock
		{
			Text = "RewyndFN is a fan project. Notes list what changed in the launcher and its servers.",
			FontSize = 12.0,
			Foreground = foreground,
			Margin = new Thickness(8.0, 16.0, 0.0, 0.0)
		});
		PatchNotesHost.Children.Add(stackPanel2);
	}

	private static (Color Color, string Icon) SectionLook(string heading)
	{
		return heading.ToLowerInvariant() switch
		{
			"testers" => (Color: Color.FromRgb(43, 212, 208), Icon: "M12,1.8 L15.1,8.4 L22.3,9.3 L17,14.3 L18.4,21.5 L12,18 L5.6,21.5 L7,14.3 L1.7,9.3 L8.9,8.4 Z"), 
			"new, tell us how it goes" => (Color: Color.FromRgb(byte.MaxValue, 138, 61), Icon: "M3,3 H21 C22.1,3 23,3.9 23,5 V15 C23,16.1 22.1,17 21,17 H12 L6,22 V17 H3 C1.9,17 1,16.1 1,15 V5 C1,3.9 1.9,3 3,3 Z"), 
			"new" => (Color: Color.FromRgb(176, 124, byte.MaxValue), Icon: "M10,3 H14 V10 H21 V14 H14 V21 H10 V14 H3 V10 H10 Z"), 
			"host with friends" => (Color: Color.FromRgb(124, 77, byte.MaxValue), Icon: "M9,3 A4,4 0 1 1 8.99,3 Z M1.5,20 C1.5,15.6 4.8,13 9,13 C13.2,13 16.5,15.6 16.5,20 V21 H1.5 Z M16.5,4 A3.4,3.4 0 1 1 16.49,4 Z M18.4,21 C18.4,17.6 17.3,15 15.6,13.2 C19.6,12.6 22.8,15.2 22.8,19.6 V21 Z"), 
			"controllers" => (Color: Color.FromRgb(61, 139, byte.MaxValue), Icon: "M7,6 H17 C20.5,6 22.5,9 23,13 L23.5,17 C23.8,19.6 21,21 19.3,19.4 L16.5,16.5 H7.5 L4.7,19.4 C3,21 0.2,19.6 0.5,17 L1,13 C1.5,9 3.5,6 7,6 Z M6,9.5 V11 H4.5 V12.8 H6 V14.3 H7.8 V12.8 H9.3 V11 H7.8 V9.5 Z M16.6,9.6 A1.3,1.3 0 1 0 16.61,9.6 Z M19.1,12.1 A1.3,1.3 0 1 0 19.11,12.1 Z"), 
			"bots" => (Color: Color.FromRgb(47, 194, 107), Icon: "M11,1.5 H13 V4 H17 C19.2,4 21,5.8 21,8 V15 C21,17.2 19.2,19 17,19 H7 C4.8,19 3,17.2 3,15 V8 C3,5.8 4.8,4 7,4 H11 Z M8.5,9 A1.8,1.8 0 1 0 8.51,9 Z M15.5,9 A1.8,1.8 0 1 0 15.51,9 Z M8,14 H16 V15.6 H8 Z M1,9 H2.2 V14 H1 Z M21.8,9 H23 V14 H21.8 Z M7,20 H17 V22.5 H7 Z"), 
			"fixes" => (Color: Color.FromRgb(245, 183, 0), Icon: "M21.7,6.3 L18.3,9.7 L15.3,9.3 L14.9,6.3 L18.3,2.9 C15.6,1.8 12.4,2.9 11.1,5.6 C10.4,7 10.4,8.6 10.9,10 L2.6,18.3 C1.8,19.1 1.8,20.4 2.6,21.2 L3,21.6 C3.8,22.4 5.1,22.4 5.9,21.6 L14.2,13.3 C15.6,13.8 17.2,13.8 18.6,13.1 C21.3,11.8 22.4,8.6 21.7,6.3 Z"), 
			"security" => (Color: Color.FromRgb(byte.MaxValue, 90, 90), Icon: "M12,1.5 L21,5 V11 C21,16.5 17.2,21 12,22.5 C6.8,21 3,16.5 3,11 V5 Z M10.6,15.6 L16.6,9.6 L15.2,8.2 L10.6,12.8 L8.6,10.8 L7.2,12.2 Z"), 
			"item shop" => (Color: Color.FromRgb(byte.MaxValue, 111, 181), Icon: "M6,7 V6 C6,2.7 8.7,0.5 12,0.5 C15.3,0.5 18,2.7 18,6 V7 H21 L20,22.5 H4 L3,7 Z M8.2,7 H15.8 V6 C15.8,4 14.1,2.6 12,2.6 C9.9,2.6 8.2,4 8.2,6 Z"), 
			"late game" => (Color: Color.FromRgb(164, 92, byte.MaxValue), Icon: "M12,1 A11,11 0 1 0 12.01,1 Z M12,4.5 A7.5,7.5 0 1 1 11.99,4.5 Z M12,8 A4,4 0 1 0 12.01,8 Z"), 
			"tilted menu" => (Color: Color.FromRgb(20, 200, 200), Icon: "M3,4 H13 V6.5 H3 Z M17,2.5 H19.5 V8 H17 Z M16,4 H21 V6.5 H16 Z M3,10.8 H7 V13.3 H3 Z M8.5,9.2 H11 V14.8 H8.5 Z M12,10.8 H21 V13.3 H12 Z M3,17.5 H15 V20 H3 Z M15.5,16 H18 V21.5 H15.5 Z M19,17.5 H21 V20 H19 Z"), 
			_ => (Color: Color.FromRgb(90, 180, byte.MaxValue), Icon: "M4,12 L13,4 V9 H20 V15 H13 V20 Z"), 
		};
	}

	private static FrameworkElement SectionIcon(Color color, string icon)
	{
		Color startColor = Color.FromRgb((byte)Math.Min(255, color.R + 40), (byte)Math.Min(255, color.G + 40), (byte)Math.Min(255, color.B + 40));
		return new Border
		{
			Width = 38.0,
			Height = 38.0,
			CornerRadius = new CornerRadius(8.0),
			Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
			Background = new LinearGradientBrush(startColor, color, 90.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(70, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0),
			Child = new System.Windows.Shapes.Path
			{
				Data = Geometry.Parse(icon),
				Fill = Brushes.White,
				Stretch = Stretch.Uniform,
				Margin = new Thickness(8.0),
				Effect = new DropShadowEffect
				{
					BlurRadius = 3.0,
					ShadowDepth = 1.5,
					Direction = 270.0,
					Opacity = 0.35
				}
			}
		};
	}

	private Border SectionCard(PatchSection section, FontFamily burbank, Brush paper, int index)
	{
		(Color Color, string Icon) tuple = SectionLook(section.Heading);
		Color item = tuple.Color;
		string item2 = tuple.Icon;
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(20.0, 16.0, 20.0, 18.0)
		};
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
		};
		stackPanel2.Children.Add(SectionIcon(item, item2));
		stackPanel2.Children.Add(new TextBlock
		{
			Text = section.Heading.ToUpperInvariant(),
			FontFamily = burbank,
			FontSize = 30.0,
			Foreground = Brushes.White,
			VerticalAlignment = VerticalAlignment.Center
		});
		stackPanel.Children.Add(stackPanel2);
		string[] lines = section.Lines;
		foreach (string text in lines)
		{
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 3.0, 0.0, 3.0)
			};
			Border element = new Border
			{
				Width = 6.0,
				Height = 6.0,
				CornerRadius = new CornerRadius(3.0),
				Background = new SolidColorBrush(item),
				Margin = new Thickness(4.0, 8.0, 12.0, 0.0),
				VerticalAlignment = VerticalAlignment.Top
			};
			DockPanel.SetDock(element, Dock.Left);
			dockPanel.Children.Add(element);
			dockPanel.Children.Add(new TextBlock
			{
				Text = text,
				FontSize = 15.0,
				LineHeight = 21.0,
				Foreground = paper,
				TextWrapping = TextWrapping.Wrap
			});
			stackPanel.Children.Add(dockPanel);
		}
		Border border = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Margin = new Thickness(6.0),
			Child = stackPanel,
			Opacity = 0.0,
			Background = new SolidColorBrush(Color.FromArgb(215, 16, 20, 32)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(90, item.R, item.G, item.B)),
			BorderThickness = new Thickness(1.0)
		};
		TranslateTransform translateTransform = (TranslateTransform)(border.RenderTransform = new TranslateTransform(0.0, 16.0));
		TimeSpan value = TimeSpan.FromMilliseconds(120 + 90 * index);
		border.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(420L))
		{
			BeginTime = value
		});
		translateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16.0, 0.0, TimeSpan.FromMilliseconds(420L))
		{
			BeginTime = value,
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		});
		return border;
	}

	private (Popup, StackPanel) PickerPopup(FrameworkElement anchor, double width)
	{
		StackPanel stackPanel = new StackPanel();
		Popup popup = new Popup
		{
			PlacementTarget = anchor,
			Placement = PlacementMode.Bottom,
			VerticalOffset = 6.0,
			StaysOpen = false,
			AllowsTransparency = true,
			PopupAnimation = ((!_settings.ReducedMotion) ? PopupAnimation.Fade : PopupAnimation.None)
		};
		Border surface = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Width = width,
			Padding = new Thickness(7.0),
			BorderThickness = new Thickness(1.0),
			Child = new ScrollViewer
			{
				MaxHeight = 365.0,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Content = stackPanel
			}
		};
		surface.Background = (Brush)FindResource("PanelBrush");
		surface.BorderBrush = (Brush)FindResource("LineBrush");
		surface.PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape)
			{
				popup.IsOpen = false;
				anchor.Focus();
				e.Handled = true;
			}
		};
		popup.Child = new AdornerDecorator
		{
			Child = surface
		};
		KeyboardNavigation.SetDirectionalNavigation(stackPanel, KeyboardNavigationMode.Cycle);
		KeyboardNavigation.SetTabNavigation(stackPanel, KeyboardNavigationMode.Cycle);
		popup.Closed += (object? _, EventArgs _) =>
		{
			if (IsActive)
			{
				anchor.Focus();
			}
		};
		popup.Opened += (object? _, EventArgs _) =>
		{
			surface.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
		};
		return (popup, stackPanel);
	}

	private void PickerEntry(StackPanel rows, Popup popup, string name, string action, Action run, bool selected = false, int icon = 0)
	{
		DockPanel dockPanel = new DockPanel
		{
			Width = ((popup.Child is AdornerDecorator { Child: Border child }) ? (child.Width - 64.0) : 175.0)
		};
		if (icon > 0)
		{
			dockPanel.Children.Add(ItemGlyph(icon, 62.0));
		}
		TextBlock element = new TextBlock
		{
			Text = action,
			FontSize = 11.0,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(7.0, 0.0, 0.0, 0.0),
			Foreground = (Brush)FindResource(selected ? "GoodBrush" : "MutedBrush")
		};
		DockPanel.SetDock(element, Dock.Right);
		dockPanel.Children.Add(element);
		dockPanel.Children.Add(new TextBlock
		{
			Text = name,
			TextTrimming = TextTrimming.CharacterEllipsis,
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = (Brush)FindResource("PaperBrush"),
			FontWeight = (selected ? FontWeights.Bold : FontWeights.Normal)
		});
		Button button = new Button
		{
			Content = dockPanel,
			HorizontalContentAlignment = HorizontalAlignment.Stretch,
			Padding = new Thickness(10.0, 8.0, 10.0, 8.0),
			Style = (Style)FindResource("GhostButton"),
			Margin = new Thickness(0.0, 1.0, 0.0, 1.0),
			ToolTip = name
		};
		button.Click += (object _, RoutedEventArgs _) =>
		{
			popup.IsOpen = false;
			run();
		};
		rows.Children.Add(button);
	}

	private static FrameworkElement ItemGlyph(int id, double width)
	{
		if (id == 0)
		{
			return new TextBlock
			{
				Text = "+",
				Width = width,
				Height = width * 0.68,
				FontSize = 25.0,
				FontWeight = FontWeights.Bold,
				TextAlignment = TextAlignment.Center,
				Foreground = Brushes.LightSlateGray
			};
		}
		if (!ItemImages.TryGetValue(id, out ImageSource value))
		{
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.UriSource = new Uri($"pack://application:,,,/{typeof(MainWindow).Assembly.GetName().Name};component/Assets/Loadout/{id}.png");
			bitmapImage.DecodePixelWidth = 192;
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			value = (ItemImages[id] = bitmapImage);
		}
		Image image = new Image
		{
			Source = value,
			Width = width,
			Height = width * 0.68,
			Stretch = Stretch.Uniform,
			Margin = new Thickness(0.0, 1.0, 6.0, 1.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		return image;
	}

	private void BuildChestChoices()
	{
		for (int i = 1; i < ChestPicker.Items.Count; i++)
		{
			ComboBoxItem comboBoxItem = (ComboBoxItem)ChestPicker.Items[i];
			StackPanel stackPanel = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			stackPanel.Children.Add(ItemGlyph((i <= 5) ? i : (i + 3), 37.0));
			stackPanel.Children.Add(new TextBlock
			{
				Text = (string)comboBoxItem.Content,
				VerticalAlignment = VerticalAlignment.Center,
				FontSize = 12.0
			});
			comboBoxItem.Content = stackPanel;
		}
	}

	private void SetLoadout(string value)
	{
		if (value.Length != 5 || value.Any((char c) => !"0123456789ABCDEF".Contains(c)))
		{
			value = "00000";
		}
		_starterSlots = value;
		StarterBar.Children.Clear();
		for (int num = 0; num < 5; num++)
		{
			int slot = num;
			int id = "0123456789ABCDEF".IndexOf(value[num]);
			StackPanel stackPanel = new StackPanel();
			stackPanel.Children.Add(ItemGlyph(id, 66.0));
			stackPanel.Children.Add(new TextBlock
			{
				Text = ((id == 0) ? $"Slot {num + 1}" : ItemLabels[id]),
				HorizontalAlignment = HorizontalAlignment.Center,
				FontSize = 11.0,
				TextTrimming = TextTrimming.CharacterEllipsis
			});
			Button button = new Button
			{
				Content = stackPanel,
				Style = (Style)FindResource("GhostButton"),
				Margin = new Thickness(2.0),
				Padding = new Thickness(2.0, 7.0, 2.0, 7.0),
				ToolTip = $"Slot {num + 1} / {ItemLabels[id]}"
			};
			button.Click += (object _, RoutedEventArgs _) =>
			{
				(Popup, StackPanel) tuple = PickerPopup(button, 320.0);
				Popup item = tuple.Item1;
				StackPanel item2 = tuple.Item2;
				for (int i = 0; i < ItemLabels.Length; i++)
				{
					int choice = i;
					PickerEntry(item2, item, ItemLabels[i], (id == i) ? "Selected" : "", () =>
					{
						char[] array = _starterSlots.ToCharArray();
						array[slot] = "0123456789ABCDEF"[choice];
						SetLoadout(new string(array));
						QueueModsSave();
					}, id == i, i);
				}
				item.IsOpen = true;
			};
			StarterBar.Children.Add(button);
		}
	}

	private void OnClearSlots(object sender, RoutedEventArgs e)
	{
		SetLoadout("00000");
		QueueModsSave();
	}

	private void RefreshFriendsPlay()
	{
		if (HostButton != null)
		{
			bool flag = _settings.FriendAddress.Length > 0;
			HostRuntime.Host.Servers.FriendsPlay = _settings.HostForFriends && !flag;
			FriendsLockerToggle.IsChecked = _settings.FriendsFullLocker;
			FriendsLockerToggle.IsEnabled = !flag;
			InviteRow.Visibility = ((!_settings.HostForFriends || _inviteCode == null || flag) ? Visibility.Collapsed : Visibility.Visible);
			InviteCodeText.Text = ((_inviteCode == null) ? "" : (_inviteCode.Substring(0, Math.Min(8, _inviteCode.Length)) + "••••••••"));
			JoinCodeRow.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
			JoinFriendButton.Content = (flag ? "Leave" : "Join");
			JoinFriendButton.IsEnabled = !_friendsBusy;
			JoinFriendNote.Text = (flag ? ("You're playing on " + _settings.FriendName + "'s RewyndFN. Leave to go back to your own.") : "Paste the invite code your friend sent you.");
			RefreshHostPage();
		}
	}

	private async Task ResumeHostingAsync()
	{
		WatchForFriendsWaiting();
		StartFriendStatus();
		StartRadminDiscovery();
		if (_settings.FriendAddress.Length > 0)
		{
			KeepFriendProgress();
		}
		if (!_settings.HostForFriends || _settings.FriendAddress.Length > 0 || !(await BackendService.WaitUntilReadyAsync(TimeSpan.FromMinutes(1L))))
		{
			return;
		}
		if (_settings.HostAgreement < 1)
		{
			_settings.HostForFriends = false;
			try
			{
				_settings.Save();
			}
			catch
			{
			}
			await FriendsPlay.StopHostingAsync(BackendService.Port);
			RefreshFriendsPlay();
			ShowToast("Hosting for friends is off until you read the new UPnP agreement. Press Start hosting in Host with Friends.");
		}
		else
		{
			await StartHostingAsync(newCode: false, quiet: true);
		}
	}

	private void KeepFriendProgress()
	{
		if (_progressTimer != null)
		{
			return;
		}
		_progressTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMinutes(1L)
		};
		_progressTimer.Tick += (object? _, EventArgs _) =>
		{
			string friendAddress = _settings.FriendAddress;
			if (friendAddress != null && friendAddress.Length > 0)
			{
				FriendProgress.KeepAsync(friendAddress, _settings.ProfileKey);
			}
		};
		_progressTimer.Start();
		FriendProgress.KeepAsync(_settings.FriendAddress, _settings.ProfileKey);
	}

	private bool AgreedTo(UpnpAgreementWindow.Role role)
	{
		bool flag = role == UpnpAgreementWindow.Role.Host;
		if ((flag ? _settings.HostAgreement : _settings.JoinAgreement) >= 1)
		{
			return true;
		}
		if (!UpnpAgreementWindow.Ask(this, role, BackendService.Port))
		{
			return false;
		}
		if (flag)
		{
			_settings.HostAgreement = 1;
		}
		else
		{
			_settings.JoinAgreement = 1;
		}
		try
		{
			_settings.Save();
		}
		catch (Exception ex)
		{
			Log.Write("settings: " + ex.Message);
		}
		Log.Write("friends: the " + (flag ? "hosting" : "joining") + " agreement was read and accepted");
		return true;
	}

	private async void OnHostButton(object sender, RoutedEventArgs e)
	{
		if (_friendsBusy)
		{
			return;
		}
		if (_settings.FriendAddress.Length > 0)
		{
			OnJoinFriend(sender, e);
			return;
		}
		if (!_settings.HostForFriends)
		{
			if (AgreedTo(UpnpAgreementWindow.Role.Host))
			{
				await StartHostingAsync(newCode: false, quiet: false);
			}
			return;
		}
		_friendsBusy = true;
		RefreshFriendsPlay();
		await FriendsPlay.StopHostingAsync(BackendService.Port);
		_settings.HostForFriends = false;
		_inviteCode = null;
		_hostFriends = new List<FriendsPlay.HostedFriend>();
		try
		{
			_settings.Save();
		}
		catch
		{
		}
		_friendsBusy = false;
		RefreshFriendsPlay();
		ShowToast("Hosting for friends is off.");
	}

	private async void OnFriendsLockerToggle(object sender, RoutedEventArgs e)
	{
		bool on = FriendsLockerToggle.IsChecked == true;
		_settings.FriendsFullLocker = on;
		try
		{
			_settings.Save();
		}
		catch (Exception ex)
		{
			Log.Write("settings: " + ex.Message);
		}
		try
		{
			await FriendsPlay.SetFriendsFullLockerAsync(BackendService.Port, on);
			ShowToast(on ? "Friends who join you have every skin from their next lobby." : "Friends who join you only have the skins they own, from their next lobby.");
		}
		catch (Exception ex2)
		{
			ShowToast("Saved. It applies once you host again (" + ex2.Message + ")");
		}
	}

	private async void OnNewInvite(object sender, RoutedEventArgs e)
	{
		if (LauncherDialog.Ask(this, "New invite code?", "Friends who joined with the old code will need the new one.", "Make a new code"))
		{
			await StartHostingAsync(newCode: true, quiet: false);
		}
	}

	private async Task StartHostingAsync(bool newCode, bool quiet)
	{
		_friendsBusy = true;
		_hostProblem = null;
		RefreshFriendsPlay();
		try
		{
			bool flag = BackendService.Current != BackendService.State.Ready;
			if (flag)
			{
				flag = !(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(20L)));
			}
			if (flag)
			{
				throw new InvalidOperationException("The backend isn't running yet.");
			}
			FriendsPlay.HostInfo hostInfo = await FriendsPlay.StartHostingAsync(BackendService.Port, _settings.PlayerName, newCode, _settings.FriendsFullLocker, _settings.HostAgreement >= 1, CancellationToken.None);
			_inviteCode = hostInfo.Code;
			_settings.HostForFriends = true;
			try
			{
				_settings.Save();
			}
			catch
			{
			}
			_hostRoute = hostInfo.Route;
			if (!quiet)
			{
				ShowToast("Hosting for friends through " + hostInfo.Route + ". Copy your invite code and send it to them.");
			}
		}
		catch (Exception ex)
		{
			_settings.HostForFriends = false;
			_hostProblem = ex.Message;
			Log.Write("friends: hosting failed: " + ex.Message);
			if (!quiet)
			{
				ShowToast("Couldn't host for friends. Host with Friends says why and how to fix it.");
			}
			await FriendsPlay.StopHostingAsync(BackendService.Port);
		}
		finally
		{
			_friendsBusy = false;
			RefreshFriendsPlay();
		}
	}

	private void OnCopyInvite(object sender, RoutedEventArgs e)
	{
		if (_inviteCode == null)
		{
			return;
		}
		try
		{
			Clipboard.SetText(_inviteCode);
			ShowToast("Invite code copied. Only send it to friends: anyone with it can join you.");
		}
		catch (Exception ex)
		{
			ShowToast("Couldn't copy: " + ex.Message);
		}
	}

	private async void OnJoinFriend(object sender, RoutedEventArgs e)
	{
		if (_friendsBusy)
		{
			return;
		}
		if (_settings.FriendAddress.Length > 0)
		{
			await Task.WhenAny(FriendProgress.KeepAsync(_settings.FriendAddress, _settings.ProfileKey), Task.Delay(TimeSpan.FromSeconds(15L)));
			_settings.FriendAddress = "";
			_settings.FriendName = "";
			try
			{
				_settings.Save();
			}
			catch
			{
			}
			RestartLauncher("Back to your own RewyndFN. RewyndFN restarts to switch.");
			return;
		}
		string code = JoinCodeBox.Password.Trim();
		if (code.Length == 0)
		{
			ShowToast("Paste your friend's invite code first.");
		}
		else
		{
			if (!AgreedTo(UpnpAgreementWindow.Role.Join))
			{
				return;
			}
			_friendsBusy = true;
			RefreshFriendsPlay();
			try
			{
				(List<string> Items, string? Outfit)? skins = await ReadGuestLockerAsync();
				if (!skins.HasValue)
				{
					return;
				}
				byte[] settings = await PlayerApi.GameSettingsAsync(_settings.PlayerName);
				await UseFriendAsync(await FriendsPlay.JoinAsync(code, _settings.PlayerName, (string host) =>
				{
					Dispatcher.Invoke(() => JoinFriendNote.Text = "Waiting for " + host + " to let you in: they get a pop-up in their launcher...");
				}, CancellationToken.None, skins.Value.Items, skins.Value.Outfit, settings, LauncherFriendNames()));
			}
			catch (Exception ex)
			{
				JoinFriendNote.Text = ex.Message;
				ShowToast(ex.Message);
			}
			finally
			{
				_friendsBusy = false;
				RefreshFriendsPlay();
			}
		}
	}

	private async Task<(List<string> Items, string? Outfit)?> ReadGuestLockerAsync()
	{
		(List<string>, string)? result = await PlayerApi.OwnedSkinsAsync(_settings.PlayerName);
		if (result.HasValue)
		{
			return result;
		}
		if (LauncherDialog.Show(this, "Locker unavailable", "RewyndFN couldn't load your local locker. Try again once your local profile is online, or join without bringing your skins.", LauncherDialog.Gold, 0, "Cancel", "Join without skins") != 1)
		{
			return null;
		}
		return (new List<string>(), null);
	}

	private async Task UseFriendAsync(FriendsPlay.Invite invite)
	{
		if (_settings.FriendAddress.Length == 0)
		{
			if (LauncherDialog.Show(this, "Join " + invite.HostName + "?", "Your Save the World progress and Arena points come with you, and what you earn there comes back to your own RewyndFN when you leave. V-Bucks and Battle Royale levels stay separate on each RewyndFN.", LauncherDialog.Gold, 0, "Cancel", "Join") != 1)
			{
				return;
			}
			await BackupProfileAsync();
			string profileKey = _settings.ProfileKey;
			string valueOrDefault = _settings.LocalAccountIds.GetValueOrDefault(profileKey + "|" + HostRuntime.Host.Backend.Target.DataFolder);
			bool flag = valueOrDefault == null || valueOrDefault.Length <= 0;
			if (!flag)
			{
				flag = !(await FriendProgress.BringAsync(BackendService.Port, invite.Address, profileKey, valueOrDefault));
			}
			if (flag && LauncherDialog.Show(this, "Your progress can't come along yet", invite.HostName + "'s RewyndFN didn't take your Save the World progress. It needs the same RewyndFN version as yours. You can still play there, but Save the World starts from what you have on that RewyndFN.", LauncherDialog.Gold, 0, "Cancel", "Join anyway") != 1)
			{
				return;
			}
		}
		LogChannel.Hide(invite.Address);
		LogChannel.Hide(invite.Address.Split(':')[0]);
		_settings.FriendName = invite.HostName;
		_settings.FriendAddress = invite.Address;
		if (_settings.HostForFriends)
		{
			await FriendsPlay.StopHostingAsync(BackendService.Port);
			_settings.HostForFriends = false;
		}
		try
		{
			_settings.Save();
		}
		catch
		{
		}
		JoinCodeBox.Password = "";
		RestartLauncher("Joined " + invite.HostName + "'s RewyndFN. RewyndFN restarts to play there.");
	}

	private void WatchForFriendsWaiting()
	{
		if (_waitingTimer != null)
		{
			return;
		}
		_waitingTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(3L)
		};
		_waitingTimer.Tick += async (object? _, EventArgs _) =>
		{
			if (_settings.HostForFriends)
			{
				foreach (FriendsPlay.Waiting friend in await FriendsPlay.WaitingAsync(BackendService.Port))
				{
					if (_askedAbout.Add(friend.Id))
					{
						bool allow = LauncherDialog.Ask(this, "Friend wants to join", (friend.Skins > 0) ? $"{friend.Name} wants to join your RewyndFN with your invite code, bringing the {friend.Skins} skins they own (skins, Save the World and Arena progress: never V-Bucks). Let them in?" : (friend.Name + " wants to join your RewyndFN with your invite code. Let them in?"), "Let them in", "No");
						try
						{
							await FriendsPlay.AnswerAsync(BackendService.Port, friend.Id, allow);
							ShowToast(allow ? (friend.Name + " can play on your RewyndFN now.") : (friend.Name + " was turned away."));
						}
						catch (Exception ex)
						{
							ShowToast("Couldn't answer: " + ex.Message);
						}
					}
				}
			}
		};
		_waitingTimer.Start();
	}

	private void StartRadminDiscovery()
	{
		FriendsPlay.PeersChanged += () =>
		{
			Dispatcher.BeginInvoke(new Action(RefreshRadminPeers));
		};
		FriendsPlay.StartLooking(() => (Name: _settings.PlayerName, Port: BackendService.Port, Hosting: _settings.HostForFriends && !AccountService.PlayingLocally, AccountId: AccountService.PlayingLocally ? "" : (AccountService.Current?.Id ?? "")));
		DispatcherTimer dispatcherTimer = new DispatcherTimer();
		dispatcherTimer.Interval = TimeSpan.FromSeconds(10L);
		dispatcherTimer.Tick += (object? _, EventArgs _) =>
		{
			RefreshRadminPeers();
		};
		dispatcherTimer.Start();
	}

	private void RefreshRadminPeers()
	{
		if (RadminPeersPanel == null)
		{
			return;
		}
		List<FriendsPlay.VpnPeer> list = FriendsPlay.VpnPeers();
		string text = string.Join(" and ", from vpn in FriendsPlay.VpnsOn()
			select vpn.Vpn.Name);
		VpnGetButtons.Visibility = ((text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
		TextBlock radminNote = RadminNote;
		string text2;
		if (text.Length != 0)
		{
			text2 = ((list.Count == 0) ? (text + " " + (text.Contains(" and ") ? "are" : "is") + " on. Friends on your network who open RewyndFN show up here.") : ("RewyndFN players on your " + text + " network:"));
		}
		else
		{
			text2 = "Use either one. Install the same one as your friends and join one network: they show up here and are added as friends by themselves.";
		}
		radminNote.Text = text2;
		RadminPeersPanel.Children.Clear();
		foreach (FriendsPlay.VpnPeer peer in list)
		{
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
			};
			if (peer.Hosting && _settings.FriendAddress.Length == 0)
			{
				Button button = new Button
				{
					Content = "Join",
					Style = (Style)FindResource("GhostButton"),
					Padding = new Thickness(14.0, 5.0, 14.0, 5.0)
				};
				button.Click += async (object _, RoutedEventArgs _) =>
				{
					await JoinRadminAsync(peer);
				};
				DockPanel.SetDock(button, Dock.Right);
				dockPanel.Children.Add(button);
			}
			TextBlock textBlock = new TextBlock
			{
				Text = (peer.Hosting ? (peer.Name + " · hosting") : peer.Name),
				FontWeight = FontWeights.SemiBold,
				VerticalAlignment = VerticalAlignment.Center
			};
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
			dockPanel.Children.Add(textBlock);
			RadminPeersPanel.Children.Add(dockPanel);
			AddRadminFriendAsync(peer);
		}
	}

	private async Task AddRadminFriendAsync(FriendsPlay.VpnPeer peer)
	{
		string text = AccountService.Current?.SessionToken;
		if (!string.IsNullOrEmpty(text) && peer.AccountId.Length != 0 && !(peer.AccountId == AccountService.Current?.Id) && _radminFriended.Add(peer.AccountId))
		{
			var (flag, text2) = await RemoteAccounts.FriendAction(text, "request", new
			{
				id = peer.AccountId
			});
			Log.Write("friends: request to " + peer.Name + ": " + (flag ? (text2 ?? "sent") : text2));
		}
	}

	private IReadOnlyList<string> LauncherFriendNames()
	{
		return _friends?.Friends.Select((RemoteAccounts.Friend f) => f.DisplayName).Where((string n) => !string.IsNullOrWhiteSpace(n)).Distinct()
			.Take(500)
			.ToList() ?? new List<string>();
	}

	private async Task JoinRadminAsync(FriendsPlay.VpnPeer peer)
	{
		if (_friendsBusy || !AgreedTo(UpnpAgreementWindow.Role.Join))
		{
			return;
		}
		_friendsBusy = true;
		try
		{
			(List<string> Items, string? Outfit)? skins = await ReadGuestLockerAsync();
			if (skins.HasValue)
			{
				byte[] settings = await PlayerApi.GameSettingsAsync(_settings.PlayerName);
				await UseFriendAsync(await FriendsPlay.JoinRadminAsync(peer, _settings.PlayerName, CancellationToken.None, skins.Value.Items, skins.Value.Outfit, settings, LauncherFriendNames()));
			}
		}
		catch (Exception ex)
		{
			ShowToast(ex.Message);
		}
		finally
		{
			_friendsBusy = false;
		}
	}

	private void RestartLauncher(string message)
	{
		LauncherDialog.Show(this, "Restarting RewyndFN", message, null, 0);
		try
		{
			string processPath = Environment.ProcessPath;
			if (processPath != null)
			{
				Process.Start(new ProcessStartInfo(processPath, "--restarted")
				{
					UseShellExecute = true
				});
			}
		}
		catch (Exception ex)
		{
			Log.Write("restart: " + ex.Message);
		}
		Application.Current.Shutdown();
	}

	private void ShowProblem(Problem? problem)
	{
		if (problem == null)
		{
			ProblemPanel.Visibility = Visibility.Collapsed;
			return;
		}
		ProblemTitle.Text = problem.Headline;
		ProblemSteps.ItemsSource = problem.Steps.Select((string step, int i) => $"{i + 1}.  {step}").ToList();
		ProblemRetry.Visibility = ((!(BackendService.Problem != null) && !(_startProblem != null) && !(DllTroubleNow != null) && !_filesMissing) ? Visibility.Collapsed : Visibility.Visible);
		ProblemRetry.Content = (_filesMissing ? "Repair files" : "Try again");
		ProblemPanel.Visibility = Visibility.Visible;
	}

	private Problem? DllProblem()
	{
		DllTrouble dllTroubleNow = DllTroubleNow;
		if ((object)dllTroubleNow == null)
		{
			return null;
		}
		return Problem.FromDll(dllTroubleNow, _filesMissing);
	}

	private void NoteDllTrouble()
	{
		if (!(_checkedTrouble == DllTroubleNow))
		{
			_checkedTrouble = DllTroubleNow;
			CheckFilesAsync();
		}
	}

	private async Task CheckFilesAsync()
	{
		TamperWatch.FileCheck fileCheck = await Task.Run((Func<TamperWatch.FileCheck>)TamperWatch.CheckProgramFiles);
		if (_filesMissing != fileCheck.BlocksPlay)
		{
			_filesMissing = fileCheck.BlocksPlay;
			RefreshStatus();
		}
	}

	private Problem FilesProblem()
	{
		return new Problem("Some of RewyndFN's files are missing or changed.", "Antivirus on this PC most likely removed them: allow RewyndFN there first (Windows Security > Virus & threat protection > Protection history), or they are removed again.", "Press Repair files: it puts RewyndFN's signed files back without closing the launcher, and keeps your settings and progress.");
	}

	private async Task RepairFilesAsync()
	{
		if (_repairing)
		{
			return;
		}
		GameSession client = _client;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null && !process.HasExited)
			{
				ShowToast("Close RewyndFN first.");
				return;
			}
		}
		_repairing = true;
		try
		{
			ShowToast("Getting RewyndFN's signed files…");
			Updates.Available package = await Task.Run(() => _updates.CheckAsync(CancellationToken.None, repair: true));
			if ((object)package == null)
			{
				ShowToast("The newest release is older than this RewyndFN, so it can't repair it. Download RewyndFN again.");
				return;
			}
			Progress<string> progress = new Progress<string>((string step) =>
			{
				Dispatcher.BeginInvoke((Action)(() =>
				{
					ShowToast(step);
				}));
			});
			if (package.Version > Updates.Running)
			{
				if (BuildsBusy)
				{
					LauncherDialog.Show(this, "A build is still downloading", "Repairing installs RewyndFN " + package.Manifest.Version + ", which opens the launcher again. Let the download finish or press Pause on it, then repair.", LauncherDialog.Gold, 0, "OK");
					return;
				}
				Log.Write("repair: installing the signed files of " + package.Manifest.Version);
				UpdateProgress.Visibility = Visibility.Visible;
				await Task.Run(() => _updates.InstallAsync(package, progress, CancellationToken.None));
				Application.Current.Shutdown();
				return;
			}
			Log.Write("repair: putting " + package.Manifest.Version + "'s signed files back in place");
			UpdateProgress.Visibility = Visibility.Visible;
			int files;
			bool restart;
			try
			{
				(files, restart) = await Task.Run(() => _updates.RepairAsync(package, BackendService.PauseAsync, progress, CancellationToken.None));
			}
			finally
			{
				UpdateProgress.Visibility = Visibility.Collapsed;
			}
			await CheckFilesAsync();
			_startProblem = null;
			HostRuntime.Host.RetryDlls();
			BackendService.Resume();
			RefreshStatus();
			if (restart)
			{
				LauncherDialog.Show(this, "Files repaired", BuildsBusy ? "The launcher's own program was one of them. When your build has finished downloading, close RewyndFN and open it again." : "The launcher's own program was one of them. Close RewyndFN and open it again when you're ready.", LauncherDialog.Gold, 0, "OK");
			}
			else
			{
				ShowToast(files switch
				{
					1 => "Repaired 1 file. You can play.", 
					0 => "RewyndFN's files are all fine.", 
					_ => $"Repaired {files} files. You can play.", 
				});
			}
		}
		catch (Exception ex)
		{
			UpdateProgress.Visibility = Visibility.Collapsed;
			Log.Write("repair: " + ex.Message);
			BackendService.Resume();
			LauncherDialog.Show(this, "The repair didn't finish", ex.Message + "\n\nIf antivirus removed the files again, allow RewyndFN there first.", LauncherDialog.Red, 0, "OK");
		}
		finally
		{
			_repairing = false;
		}
	}

	private async void OnProblemRetry(object sender, RoutedEventArgs e)
	{
		if (BackendService.Problem != null && !_filesMissing)
		{
			await BackendService.StartAsync(_settings.BackendPort, _settings);
			BackendService.Resume();
			EnsureServer();
		}
		else if (_filesMissing)
		{
			await CheckFilesAsync();
			if (_filesMissing)
			{
				await RepairFilesAsync();
			}
			else
			{
				_startProblem = null;
				HostRuntime.Host.RetryDlls();
				BackendService.Resume();
			}
		}
		else
		{
			DllTrouble dllTroubleNow = DllTroubleNow;
			if ((object)dllTroubleNow != null)
			{
				_startProblem = null;
				HostRuntime.Host.RetryDlls();
				if (dllTroubleNow.Server)
				{
					ShowToast("Trying again…");
				}
				else
				{
					OnPlay(sender, e);
				}
			}
			else if (_startProblem != null)
			{
				_startProblem = null;
				OnPlay(sender, e);
			}
		}
		RefreshStatus();
	}

	private static string? IconPath(string file)
	{
		if (string.IsNullOrWhiteSpace(file))
		{
			return null;
		}
		string text = System.IO.Path.Combine(Paths.UserIcons, file);
		if (File.Exists(text))
		{
			return text;
		}
		string text2 = System.IO.Path.Combine(Paths.InstallIcons, file);
		if (!File.Exists(text2))
		{
			return null;
		}
		return text2;
	}

	private static IEnumerable<string> IconFiles()
	{
		if (!Directory.Exists(Paths.InstallIcons))
		{
			yield break;
		}
		foreach (string item in (from f in Directory.EnumerateFiles(Paths.InstallIcons, "*.png")
			orderby f.Length
			select f).ThenBy((string f) => f, StringComparer.OrdinalIgnoreCase))
		{
			yield return System.IO.Path.GetFileName(item);
		}
	}

	private static string IconLabel(string file)
	{
		if (_iconNames == null)
		{
			_iconNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			try
			{
				string path = System.IO.Path.Combine(Paths.InstallIcons, "names.txt");
				if (File.Exists(path))
				{
					string[] array = File.ReadAllLines(path);
					for (int i = 0; i < array.Length; i++)
					{
						string[] array2 = array[i].Split('\t');
						if (array2.Length >= 2)
						{
							_iconNames[array2[0].Trim()] = array2[1].Trim();
						}
					}
				}
			}
			catch
			{
			}
		}
		if (!_iconNames.TryGetValue(file, out string value))
		{
			return System.IO.Path.GetFileNameWithoutExtension(file);
		}
		return value;
	}

	private static Image LoadImage(string path, int width = 512)
	{
		BitmapImage bitmapImage = new BitmapImage();
		bitmapImage.BeginInit();
		bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
		bitmapImage.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
		bitmapImage.UriSource = new Uri(path);
		bitmapImage.DecodePixelWidth = width;
		bitmapImage.EndInit();
		return new Image
		{
			Source = bitmapImage,
			Stretch = Stretch.UniformToFill
		};
	}

	private static FrameworkElement ZoomedIcon(Image image)
	{
		image.Stretch = Stretch.UniformToFill;
		image.RenderTransformOrigin = new Point(0.5, 0.34);
		image.RenderTransform = new ScaleTransform(1.42, 1.42);
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		return image;
	}

	private FrameworkElement MakeAvatar(double size, string? icon = null)
	{
		string text = icon ?? _settings.AvatarIcon;
		string text2 = IconPath(string.IsNullOrEmpty(text) ? "p01.png" : text);
		Color color = ThemeService.Parse(_settings.AvatarColor, Color.FromRgb(byte.MaxValue, 201, 60));
		SolidColorBrush foreground = new SolidColorBrush((0.2126 * (double)(int)color.R + 0.7152 * (double)(int)color.G + 0.0722 * (double)(int)color.B > 140.0) ? Color.FromRgb(9, 9, 11) : Color.FromRgb(245, 245, 242));
		SolidColorBrush background = ((text2 != null) ? new SolidColorBrush(Color.FromRgb(24, 24, 30)) : new SolidColorBrush(color));
		Grid grid = new Grid
		{
			Width = size,
			Height = size,
			Background = background
		};
		grid.Clip = Geometry.Parse(FormattableString.Invariant($"M{size * 0.14},0 H{size} L{size * 0.86},{size} H0 Z"));
		try
		{
			if (text2 != null)
			{
				grid.Children.Add(ZoomedIcon(LoadImage(text2, (size <= 60.0) ? 160 : 256)));
			}
		}
		catch (Exception ex)
		{
			Log.Write("Profile picture unavailable: " + ex.Message);
		}
		if (grid.Children.Count == 0)
		{
			string text3 = new string((string.IsNullOrWhiteSpace(_settings.PlayerName) ? "RT" : _settings.PlayerName.Trim()).Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpperInvariant();
			grid.Children.Add(new TextBlock
			{
				Text = ((text3.Length > 0) ? text3 : "RT"),
				FontFamily = (FontFamily)FindResource("DisplayFont"),
				FontWeight = (FontWeight)FindResource("TitleWeight"),
				FontSize = size * 0.42,
				Foreground = foreground,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			});
		}
		return grid;
	}

	private void OnSideProfile(object sender, MouseButtonEventArgs e)
	{
		NavSettings.IsChecked = true;
	}

	private void RefreshAvatars()
	{
		CardAvatar.Content = MakeAvatar(54.0);
		SideAvatar.Content = MakeAvatar(54.0);
		SettingsAvatar.Content = MakeAvatar(84.0);
		RemovePictureButton.Visibility = (string.IsNullOrEmpty(_settings.AvatarIcon) ? Visibility.Collapsed : Visibility.Visible);
		foreach (Button item in IconPicker.Items.OfType<Button>())
		{
			item.Opacity = (((string)item.Tag == _settings.AvatarIcon) ? 1.0 : 0.6);
		}
	}

	private void BuildProfilePickers()
	{
		if (!IconFiles().Contains(_settings.AvatarIcon ?? "", StringComparer.OrdinalIgnoreCase))
		{
			_settings.AvatarIcon = "p01.png";
		}
		BuildIconGallery();
		RefreshAvatars();
	}

	private void BuildIconGallery()
	{
		IconPicker.Items.Clear();
		List<string> list = IconFiles().ToList();
		IconEmptyHint.Visibility = ((list.Count != 0) ? Visibility.Collapsed : Visibility.Visible);
		foreach (string file in list)
		{
			Button button = new Button
			{
				Tag = file,
				Margin = new Thickness(0.0, 0.0, 10.0, 10.0),
				Cursor = Cursors.Hand,
				ToolTip = IconLabel(file),
				Template = PlainTemplate()
			};
			button.Content = MakeAvatar(52.0, file);
			button.Click += (object _, RoutedEventArgs _) =>
			{
				_settings.AvatarIcon = file;
				_settings.Save();
				RefreshAvatars();
				SyncPlayerAsync();
			};
			IconPicker.Items.Add(button);
		}
		RefreshAvatars();
	}

	private void OnOpenIconsFolder(object sender, RoutedEventArgs e)
	{
		try
		{
			Process.Start(new ProcessStartInfo(Paths.UserIcons)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("icons: " + ex.Message);
		}
	}

	private void OnRefreshIcons(object sender, RoutedEventArgs e)
	{
		BuildIconGallery();
	}

	private static ControlTemplate PlainTemplate()
	{
		return new ControlTemplate(typeof(Button))
		{
			VisualTree = new FrameworkElementFactory(typeof(ContentPresenter))
		};
	}

	private void OnRemovePicture(object sender, RoutedEventArgs e)
	{
		_settings.AvatarIcon = "";
		_settings.Save();
		RefreshAvatars();
		SyncPlayerAsync();
	}

	private void OnPlayerCardClick(object sender, MouseButtonEventArgs e)
	{
		var (popup, stackPanel) = PickerPopup((FrameworkElement)sender, 264.0);
		stackPanel.Children.Add(Muted("YOUR PROFILES", new Thickness(10.0, 8.0, 8.0, 7.0)));
		string[] array = _settings.MyProfiles().ToArray();
		foreach (string slot in array)
		{
			string name = _settings.PlayerNames[slot];
			if (Names.IsValid(name))
			{
				bool flag = slot == _settings.ProfileKey;
				PickerEntry(stackPanel, popup, name, flag ? "Active" : "Switch", () =>
				{
					SwitchProfileAsync(slot, name, create: false);
				}, flag);
			}
		}
		stackPanel.Children.Add(new Border
		{
			Height = 1.0,
			Margin = new Thickness(8.0, 6.0, 8.0, 6.0),
			Background = (Brush)FindResource("LineBrush")
		});
		PickerEntry(stackPanel, popup, "Create profile", "+", () =>
		{
			RadioButton navSettings = NavSettings;
			bool? isChecked = (SettingsProfileTab.IsChecked = true);
			navSettings.IsChecked = isChecked;
			NewProfileRow.Visibility = Visibility.Visible;
			NewProfileName.Text = "";
			NewProfileName.Focus();
		});
		PickerEntry(stackPanel, popup, "Edit profile", "", () =>
		{
			RadioButton navSettings = NavSettings;
			bool? isChecked = (SettingsProfileTab.IsChecked = true);
			navSettings.IsChecked = isChecked;
		});
		if (_settings.MyProfiles().Any((string s) => s != _settings.ActiveUserId && s != _settings.ProfileKey))
		{
			PickerEntry(stackPanel, popup, "Delete a profile", "", () =>
			{
				DeleteProfileAsync();
			});
		}
		PickerEntry(stackPanel, popup, "Switch Discord account", "", SignOutToGate);
		popup.IsOpen = true;
		e.Handled = true;
	}

	private void OnCreateProfile(object sender, RoutedEventArgs args)
	{
		SwitchProfileAsync(_settings.ActiveUserId + ":" + Guid.NewGuid().ToString("N"), NewProfileName.Text.Trim(), create: true);
	}

	private async Task SwitchProfileAsync(string slot, string name, bool create)
	{
		if (slot == _settings.ProfileKey)
		{
			return;
		}
		if (!_renaming && !_playStarting && !_shopLoading)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					goto IL_0068;
				}
			}
			string text = NameFilter.Problem(name);
			if (text != null)
			{
				ShowToast(text);
				return;
			}
			if (!NameRule.IsMatch(name) || name.Contains('@'))
			{
				ShowToast("Choose a valid player name.");
				return;
			}
			_renaming = true;
			try
			{
				string profileKey = _settings.ProfileKey;
				if (_settings.PrefsOf.Length == 0)
				{
					_settings.PrefsOf = profileKey;
				}
				string text2 = await AccountRename.SyncAsync(_settings, BackendService.Port, name, slot, create);
				if (text2 != null)
				{
					ShowToast(text2);
					return;
				}
				_settings.UsePrefsOf(_settings.ProfileKey);
				if (create)
				{
					Settings settings = _settings;
					Settings settings2 = _settings;
					Settings settings3 = _settings;
					settings.AvatarBadge = "initials";
					settings2.AvatarColor = "#FFC93C";
					settings3.AvatarIcon = "p01.png";
				}
				_settings.Save();
				ThemeService.Apply(_settings.Theme);
				LoadSettingsIntoUi();
				RefreshAvatars();
				BackendService.Configure(_settings.UnlockAll, _settings.FullLockerKeepLevel);
				BackendService.ApplyUnlockAllAsync(_settings.PlayerName);
				NewProfileRow.Visibility = Visibility.Collapsed;
				_shop = null;
				TextBox settingsName = SettingsName;
				string text3 = (NameBox.Text = name);
				settingsName.Text = text3;
				UpdateGreeting();
				UpdatePlaytime();
				if (NavShop.IsChecked == true)
				{
					LoadShopAsync();
				}
				if (NavCareer.IsChecked == true)
				{
					OpenCareerAsync();
				}
				SyncPlayerAsync();
				ShowToast("Playing as " + name);
				return;
			}
			catch (Exception ex)
			{
				Log.Write("Profile switch: " + ex.Message);
				ShowToast("Could not save the profile. Please retry.");
				return;
			}
			finally
			{
				_renaming = false;
			}
		}
		goto IL_0068;
		IL_0068:
		ShowToast("Finish your current session before switching profiles.");
	}

	private async Task DeleteProfileAsync()
	{
		if (!_renaming && !_playStarting)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					goto IL_0076;
				}
			}
			if (_settings.FriendAddress.Length <= 0)
			{
				string[] array = (from s in _settings.MyProfiles()
					where s != _settings.ActiveUserId && s != _settings.ProfileKey && Names.IsValid(_settings.PlayerNames[s])
					select s).ToArray();
				if (array.Length == 0)
				{
					ShowToast("Only extra profiles you aren't playing as can be deleted.");
					return;
				}
				int num = LauncherDialog.Show(this, "Delete a profile", "Choose the profile to delete. Your main profile and the one you're playing as can't be deleted.", LauncherDialog.Red, 0, new string[1] { "Cancel" }.Concat(array.Select((string s) => _settings.PlayerNames[s])).ToArray());
				if (num < 1 || num > array.Length)
				{
					return;
				}
				string slot = array[num - 1];
				string name = _settings.PlayerNames[slot];
				if (!LauncherDialog.Ask(this, "Delete " + name + "?", "This removes the profile, its locker, levels, stats and V-Bucks from this PC and its cloud backup. A local backup is kept.", "Delete", "Cancel", LauncherDialog.Red))
				{
					return;
				}
				_renaming = true;
				try
				{
					string key = slot + "|" + HostRuntime.Host.Backend.Target.DataFolder;
					string valueOrDefault = _settings.LocalAccountIds.GetValueOrDefault(key);
					if (valueOrDefault != null && valueOrDefault.Length > 0)
					{
						using HttpResponseMessage httpResponseMessage = await ProfileHost.PostAsJsonAsync($"http://127.0.0.1:{BackendService.Port}/rewyndhq/api/account/delete", new
						{
							slot = slot,
							id = valueOrDefault
						});
						if (httpResponseMessage.StatusCode != HttpStatusCode.Conflict)
						{
							httpResponseMessage.EnsureSuccessStatusCode();
						}
					}
					string token = Token;
					if (token != null && AccountService.ServerConfigured)
					{
						try
						{
							await RemoteAccounts.ProfileRequest(token, new
							{
								action = "delete",
								slot = slot
							});
						}
						catch (Exception ex)
						{
							Log.Write("Cloud profile delete: " + ex.Message);
						}
					}
					_settings.PlayerNames.Remove(slot);
					_settings.ProfilePrefs.Remove(slot);
					_settings.PlaySeconds.Remove(slot);
					_settings.CloudRevision.Remove(slot);
					string[] array2 = _settings.LocalAccountIds.Keys.Where((string k) => k.StartsWith(slot + "|", StringComparison.Ordinal)).ToArray();
					foreach (string key2 in array2)
					{
						_settings.LocalAccountIds.Remove(key2);
					}
					if (!_settings.DeletedSlots.Contains(slot))
					{
						_settings.DeletedSlots.Add(slot);
					}
					_settings.Save();
					ShowToast("Deleted " + name);
					return;
				}
				catch (Exception ex2)
				{
					Log.Write("Profile delete: " + ex2.Message);
					ShowToast("Could not delete the profile. Check the launcher log.");
					return;
				}
				finally
				{
					_renaming = false;
				}
			}
		}
		goto IL_0076;
		IL_0076:
		ShowToast("Close the game and return to your local profile first.");
	}

	private void UpdatePlaytime(bool finish = false)
	{
		string profileKey = _settings.ProfileKey;
		long num = _settings.PlaySeconds.GetValueOrDefault(profileKey);
		if (finish)
		{
			_playing.Stop();
		}
		long num2 = (long)_playing.Elapsed.TotalSeconds;
		if (num2 >= 60 || (finish && num2 > 0))
		{
			num = (_settings.PlaySeconds[profileKey] = num + num2);
			if (finish)
			{
				_playing.Reset();
			}
			else
			{
				_playing.Restart();
			}
			num2 = 0L;
			try
			{
				_settings.Save();
			}
			catch (Exception ex)
			{
				Log.Write("playtime: " + ex.Message);
			}
		}
		TimeSpan timeSpan = TimeSpan.FromSeconds(num + num2);
		CardPlaytime.Text = $"{(long)timeSpan.TotalHours}h {timeSpan.Minutes:00}m played";
	}

	private async Task RefreshPlayerCardAsync()
	{
		string name = (NameRule.IsMatch(_settings.PlayerName) ? _settings.PlayerName : "");
		CardName.Text = ((name.Length > 0) ? name : "New player");
		SideName.Text = CardName.Text;
		bool flag = name.Length == 0;
		if (!flag)
		{
			flag = !(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(20L)));
		}
		bool flag2 = flag;
		if (!flag2)
		{
			flag2 = await AccountRename.SyncAsync(_settings, BackendService.Port) != null;
		}
		if (flag2)
		{
			if (!(name != _settings.PlayerName))
			{
				CardVbucks.Text = "0";
			}
			return;
		}
		try
		{
			name = _settings.PlayerName;
			if (!NameRule.IsMatch(name))
			{
				return;
			}
			CardName.Text = name;
			SideName.Text = name;
			LoadKillEffectAsync();
			(int, int)? tuple = await PlayerApi.CardAsync(name);
			if (tuple.HasValue)
			{
				(int, int) valueOrDefault = tuple.GetValueOrDefault();
				if (!(name != _settings.PlayerName))
				{
					CardVbucks.Text = $"{valueOrDefault.Item2:N0}";
					BackupProfileAsync();
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("player card: " + ex.Message);
		}
	}

	private void BuildThemeEditor()
	{
		BuildPresetPicker();
		AccentPicker.Items.Clear();
		string[] accents = ThemeService.Accents;
		foreach (string hex in accents)
		{
			Button button = new Button
			{
				Width = 34.0,
				Height = 34.0,
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				Cursor = Cursors.Hand,
				Template = SwatchTemplate(),
				Background = new SolidColorBrush(ThemeService.Parse(hex, Colors.White))
			};
			AutomationProperties.SetName(button, "Accent " + hex);
			button.Click += (object _, RoutedEventArgs _) =>
			{
				SetAccent(hex);
			};
			AccentPicker.Items.Add(button);
		}
		BackgroundPicker.Items.Clear();
		(string, string)[] backgrounds = ThemeService.Backgrounds;
		for (int i = 0; i < backgrounds.Length; i++)
		{
			(string, string) tuple = backgrounds[i];
			string item = tuple.Item1;
			string hex2 = tuple.Item2;
			Color color = ThemeService.Parse(hex2, Colors.Black);
			Button button2 = new Button
			{
				Content = new TextBlock
				{
					Text = item,
					Margin = new Thickness(14.0, 7.0, 14.0, 7.0),
					FontSize = 12.5
				},
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
				Cursor = Cursors.Hand,
				Background = new SolidColorBrush(Color.FromRgb((byte)Math.Min(255, color.R + 14), (byte)Math.Min(255, color.G + 14), (byte)Math.Min(255, color.B + 14))),
				BorderBrush = (Brush)FindResource(string.Equals(hex2, _settings.Theme.Background, StringComparison.OrdinalIgnoreCase) ? "AccentBrush" : "LineBrush"),
				BorderThickness = new Thickness((!string.Equals(hex2, _settings.Theme.Background, StringComparison.OrdinalIgnoreCase)) ? 1 : 2),
				Template = ChipTemplate()
			};
			AutomationProperties.SetName(button2, item + " background");
			button2.Click += (object _, RoutedEventArgs _) =>
			{
				_settings.Theme.Background = hex2;
				ApplyTheme();
				BuildThemeEditor();
			};
			BackgroundPicker.Items.Add(button2);
		}
		_loadingTheme = true;
		AccentHexBox.Text = _settings.Theme.Accent;
		HueSlider.Value = HueOf(ThemeService.Parse(_settings.Theme.Accent, Colors.Gold));
		ArtSlider.Value = _settings.Theme.ArtBrightness;
		GlassSlider.Value = _settings.Theme.PanelOpacity;
		_loadingTheme = false;
	}

	private static ControlTemplate ChipTemplate()
	{
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
		frameworkElementFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
		frameworkElementFactory.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
		controlTemplate.VisualTree = frameworkElementFactory;
		return controlTemplate;
	}

	private void SetAccent(string hex)
	{
		_settings.Theme.Accent = hex.ToUpperInvariant();
		_loadingTheme = true;
		AccentHexBox.Text = _settings.Theme.Accent;
		HueSlider.Value = HueOf(ThemeService.Parse(hex, Colors.Gold));
		_loadingTheme = false;
		ApplyTheme();
	}

	private void ApplyTheme()
	{
		ThemeService.Apply(_settings.Theme);
		_settings.Save();
		RefreshStatus();
		RefreshSeason();
	}

	private void OnAccentHex(object sender, RoutedEventArgs e)
	{
		string text = AccentHexBox.Text.Trim();
		if (!text.StartsWith('#'))
		{
			text = "#" + text;
		}
		if (Regex.IsMatch(text, "^#[0-9A-Fa-f]{6}$"))
		{
			SetAccent(text);
		}
		else
		{
			AccentHexBox.Text = _settings.Theme.Accent;
		}
	}

	private void OnAccentHexKey(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Return)
		{
			OnAccentHex(sender, e);
		}
	}

	private void OnHueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (!_loadingTheme && IsLoaded)
		{
			Color color = FromHsv(e.NewValue, 0.76, 1.0);
			_settings.Theme.Accent = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
			AccentHexBox.Text = _settings.Theme.Accent;
			ApplyTheme();
		}
	}

	private void OnThemeSlider(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (!_loadingTheme && IsLoaded)
		{
			_settings.Theme.ArtBrightness = Math.Round(ArtSlider.Value, 2);
			_settings.Theme.PanelOpacity = Math.Round(GlassSlider.Value, 2);
			ApplyTheme();
		}
	}

	private void OnResetTheme(object sender, RoutedEventArgs e)
	{
		_settings.Theme = new Theme
		{
			Effects = _settings.Theme.Effects
		};
		ApplyTheme();
		BuildThemeEditor();
	}

	private static double HueOf(Color c)
	{
		double num = (double)(int)c.R / 255.0;
		double num2 = (double)(int)c.G / 255.0;
		double num3 = (double)(int)c.B / 255.0;
		double num4 = Math.Max(num, Math.Max(num2, num3));
		double num5 = Math.Min(num, Math.Min(num2, num3));
		double num6 = num4 - num5;
		if (num6 == 0.0)
		{
			return 0.0;
		}
		return (((num4 == num) ? ((num2 - num3) / num6 % 6.0) : ((num4 == num2) ? ((num3 - num) / num6 + 2.0) : ((num - num2) / num6 + 4.0))) * 60.0 + 360.0) % 360.0;
	}

	private static Color FromHsv(double h, double s, double v)
	{
		double num = v * s;
		double num2 = num * (1.0 - Math.Abs(h / 60.0 % 2.0 - 1.0));
		double num3 = v - num;
		var (num4, num5, num6) = ((h < 60.0) ? (num, num2, 0.0) : ((h < 120.0) ? (num2, num, 0.0) : ((h < 180.0) ? (0.0, num, num2) : ((h < 240.0) ? (0.0, num2, num) : ((!(h < 300.0)) ? (num, 0.0, num2) : (num2, 0.0, num))))));
		return Color.FromRgb((byte)Math.Round((num4 + num3) * 255.0), (byte)Math.Round((num5 + num3) * 255.0), (byte)Math.Round((num6 + num3) * 255.0));
	}

	private static async Task<JsonObject?> SnapshotAsync(string slot, bool probe = false, bool statsOnly = false, JsonObject? snapshot = null)
	{
		return await SnapshotPostAsync(new { slot, probe, statsOnly, snapshot });
	}

	private static async Task<JsonObject?> SnapshotPostAsync(object data)
	{
		using HttpResponseMessage response = await ProfileHost.PostAsJsonAsync($"http://127.0.0.1:{BackendService.Port}/rewyndhq/api/account/snapshot", data);
		HttpStatusCode statusCode = response.StatusCode;
		if ((statusCode == HttpStatusCode.NoContent || statusCode == HttpStatusCode.NotFound) ? true : false)
		{
			return null;
		}
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<JsonObject>();
	}

	private async Task<Dictionary<string, int>?> ReadTrackerAsync()
	{
		if (_settings.FriendAddress.Length > 0 || _settings.PlayerName.Length == 0)
		{
			return null;
		}
		try
		{
			JsonObject jsonObject = await SnapshotAsync(_settings.ProfileKey, probe: false, statsOnly: true);
			return (jsonObject != null) ? jsonObject.Where((KeyValuePair<string, JsonNode> p) =>
			{
				switch (p.Key)
				{
				case "kills":
				case "wins":
				case "matches":
				case "vbucks":
					return true;
				default:
					return false;
				}
			}).ToDictionary((KeyValuePair<string, JsonNode> p) => p.Key, (KeyValuePair<string, JsonNode> p) => p.Value.GetValue<int>()) : null;
		}
		catch (Exception ex)
		{
			Log.Write("Tracker unavailable: " + ex.Message);
			return null;
		}
	}

	private void ShowTracker(RemoteAccounts.Friend friend)
	{
		CloseFriends();
		if (NavCareer.IsChecked != true)
		{
			NavCareer.IsChecked = true;
		}
		DisplayPlayerAsync(friend);
	}

	private async Task BackupProfileAsync()
	{
		if (_uploading)
		{
			return;
		}
		string token = Token;
		if (token == null || _settings.FriendAddress.Length > 0 || !AccountService.ServerConfigured)
		{
			return;
		}
		string slot = _settings.ProfileKey;
		string id = _settings.LocalAccountIds.GetValueOrDefault(slot + "|" + HostRuntime.Host.Backend.Target.DataFolder);
		if (string.IsNullOrEmpty(id))
		{
			return;
		}
		_uploading = true;
		try
		{
			JsonObject save = await SnapshotAsync(slot);
			if (save == null || save["id"]?.GetValue<string>() != id || token != Token || slot != _settings.ProfileKey)
			{
				return;
			}
			if (save["damaged"] is JsonArray { Count: >0 })
			{
				await RepairFromCloudAsync(token, slot, id);
				return;
			}
			string payload = await Task.Run(() =>
			{
				using MemoryStream memoryStream = new MemoryStream();
				using (GZipStream utf8Json = new GZipStream(memoryStream, CompressionLevel.Fastest, leaveOpen: true))
				{
					JsonSerializer.Serialize(utf8Json, save);
				}
				return Convert.ToBase64String(memoryStream.ToArray());
			});
			long seconds = _settings.PlaySeconds.GetValueOrDefault(slot);
			string digest = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(payload))) + ":" + seconds;
			if (_backedUp.GetValueOrDefault(slot) == digest || token != Token)
			{
				return;
			}
			JsonObject reply;
			try
			{
				reply = await Upload();
			}
			catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Conflict && _settings.CloudRevision.GetValueOrDefault(slot) == 0)
			{
				JsonNode jsonNode = (await RemoteAccounts.ProfileRequest(token, new
				{
					action = "list"
				}))["profiles"].AsArray().FirstOrDefault((JsonNode p) => p["slot"].GetValue<string>() == slot && p["localId"].GetValue<string>() == id);
				if (jsonNode == null || token != Token)
				{
					throw;
				}
				_settings.CloudRevision[slot] = jsonNode["revision"].GetValue<int>();
				seconds = Math.Max(seconds, jsonNode["seconds"].GetValue<long>());
				_settings.PlaySeconds[slot] = seconds;
				reply = await Upload();
			}
			if (!(token != Token))
			{
				_settings.CloudRevision[slot] = reply["revision"].GetValue<int>();
				_settings.Save();
				_backedUp[slot] = digest;
			}
			Task<JsonObject> Upload()
			{
				return RemoteAccounts.ProfileRequest(token, new
				{
					action = "save",
					slot = slot,
					localId = id,
					revision = _settings.CloudRevision.GetValueOrDefault(slot),
					name = save["name"].GetValue<string>(),
					seconds = seconds,
					payload = payload
				});
			}
		}
		catch (Exception ex2)
		{
			Log.Write("Cloud profile unchanged: " + ex2.Message);
		}
		finally
		{
			_uploading = false;
		}
	}

	private async Task CheckDamagedProfilesAsync()
	{
		await Task.Delay(TimeSpan.FromSeconds(20L));
		string token = Token;
		if (token == null || _settings.FriendAddress.Length > 0 || !AccountService.ServerConfigured)
		{
			return;
		}
		string slot = _settings.ProfileKey;
		try
		{
			JsonObject jsonObject = await SnapshotAsync(slot, probe: true);
			if (jsonObject != null && jsonObject["damaged"] is JsonArray { Count: >0 })
			{
				await RepairFromCloudAsync(token, slot, jsonObject["id"].GetValue<string>());
			}
		}
		catch (Exception ex)
		{
			Log.Write("Damaged profile check: " + ex.Message);
		}
	}

	private async Task RepairFromCloudAsync(string token, string slot, string id)
	{
		JsonObject cloud = null;
		try
		{
			cloud = await ReadCloudSaveAsync(token, slot);
		}
		catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
		{
		}
		if (!(token != Token))
		{
			if (cloud?["id"]?.GetValue<string>() != id)
			{
				cloud = null;
			}
			int valueOrDefault = ((await SnapshotPostAsync(new
			{
				slot = slot,
				repair = cloud
			}))?["repaired"]?.AsArray().Count).GetValueOrDefault();
			Log.Write("Damaged profile: " + ((valueOrDefault > 0) ? "put back from the cloud backup" : "no cloud backup of it"));
			ShowToast((valueOrDefault > 0) ? "Your save was damaged on this PC, so it was put back from your cloud backup." : "Your save was damaged on this PC and had no backup, so a new one was started.");
		}
	}

	private static async Task<JsonObject> ReadCloudSaveAsync(string token, string slot)
	{
		return UnpackSave((await RemoteAccounts.ProfileRequest(token, new
		{
			action = "read",
			slot = slot
		}))["payload"].GetValue<string>());
	}

	private static JsonObject UnpackSave(string payload)
	{
		using MemoryStream stream = new MemoryStream(Convert.FromBase64String(payload));
		using GZipStream gZipStream = new GZipStream(stream, CompressionMode.Decompress);
		using MemoryStream memoryStream = new MemoryStream();
		byte[] array = new byte[65536];
		int num;
		while ((num = gZipStream.Read(array)) > 0)
		{
			if (memoryStream.Length + num > 12582912)
			{
				throw new InvalidDataException("Backup too large");
			}
			memoryStream.Write(array, 0, num);
		}
		return JsonNode.Parse(memoryStream.ToArray()).AsObject();
	}

	private async Task RecoverProfilesAsync()
	{
		string token = Token;
		if (token == null || !AccountService.ServerConfigured || _settings.FriendAddress.Length > 0)
		{
			return;
		}
		string owner = _settings.ActiveUserId;
		try
		{
			JsonObject jsonObject = await RemoteAccounts.ProfileRequest(token, new
			{
				action = "list"
			});
			bool selected = false;
			foreach (JsonNode item in jsonObject["profiles"].AsArray())
			{
				if (token != Token || owner != _settings.ActiveUserId)
				{
					return;
				}
				string slot = item["slot"].GetValue<string>();
				if ((slot != owner && !slot.StartsWith(owner + ":", StringComparison.Ordinal)) || _settings.DeletedSlots.Contains(slot))
				{
					continue;
				}
				string name = item["name"].GetValue<string>();
				string id = item["localId"].GetValue<string>();
				string key = slot + "|" + HostRuntime.Host.Backend.Target.DataFolder;
				JsonObject jsonObject2 = await SnapshotAsync(slot, probe: true);
				if (jsonObject2 != null)
				{
					if (jsonObject2["id"].GetValue<string>() != id)
					{
						continue;
					}
					name = jsonObject2["name"].GetValue<string>();
				}
				else
				{
					if (!LauncherDialog.Ask(this, "Recover " + name + "?", "A backup was found for this sign-in. Restore this missing player and its saved progress on this PC?", "Restore profile", "Skip", LauncherDialog.Gold))
					{
						continue;
					}
					JsonObject jsonObject3 = await RemoteAccounts.ProfileRequest(token, new
					{
						action = "read",
						slot = slot
					});
					if (token != Token || jsonObject3["revision"].GetValue<int>() != item["revision"].GetValue<int>())
					{
						continue;
					}
					JsonObject jsonObject4 = UnpackSave(jsonObject3["payload"].GetValue<string>());
					if (token != Token || jsonObject4["id"].GetValue<string>() != id || jsonObject4["name"].GetValue<string>() != name)
					{
						continue;
					}
					await SnapshotAsync(slot, probe: false, statsOnly: false, jsonObject4);
					_settings.CloudRevision[slot] = item["revision"].GetValue<int>();
					_settings.PlaySeconds[slot] = item["seconds"].GetValue<long>();
				}
				_settings.LocalAccountIds[key] = id;
				_settings.PlayerNames[slot] = name;
				if (slot == _settings.ProfileKey || (!selected && !_settings.LocalAccountIds.ContainsKey(_settings.ProfileKey + "|" + HostRuntime.Host.Backend.Target.DataFolder)))
				{
					_settings.SelectedSlots[owner] = slot;
					Settings settings = _settings;
					string playerName = (_settings.AccountName = name);
					settings.PlayerName = playerName;
					selected = true;
				}
				_settings.Save();
			}
		}
		catch (Exception ex)
		{
			Log.Write("Cloud recovery unavailable: " + ex.Message);
		}
	}

	private void ShowPurchaseScreen(ShopItem item)
	{
		ClosePurchaseScreen();
		Color item2 = RarityColors(item.Rarity).Top;
		bool reduced = _settings.ReducedMotion;
		Grid overlay = new Grid
		{
			Background = new LinearGradientBrush(Color.FromArgb(238, 10, 30, 74), Color.FromArgb(244, 0, 7, 36), 90.0),
			Opacity = 0.0
		};
		Panel.SetZIndex(overlay, 50);
		Grid.SetRowSpan(overlay, 10);
		Grid.SetColumnSpan(overlay, 10);
		overlay.MouseDown += (object _, MouseButtonEventArgs e) =>
		{
			if (e.OriginalSource == overlay && !_purchaseBusy)
			{
				ClosePurchaseScreen();
			}
		};
		RotateTransform raysSpin = new RotateTransform();
		Canvas rays = new Canvas
		{
			Width = 900.0,
			Height = 900.0,
			IsHitTestVisible = false,
			Opacity = 0.0,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = raysSpin
		};
		for (int num = 0; num < 16; num++)
		{
			Polygon element = new Polygon
			{
				Points = new PointCollection
				{
					new Point(450.0, 450.0),
					new Point(410.0, 0.0),
					new Point(490.0, 0.0)
				},
				Fill = new LinearGradientBrush(Color.FromArgb(112, item2.R, item2.G, item2.B), Color.FromArgb(0, item2.R, item2.G, item2.B), new Point(0.5, 1.0), new Point(0.5, 0.0)),
				RenderTransform = new RotateTransform((double)num * 22.5, 450.0, 450.0)
			};
			rays.Children.Add(element);
		}
		overlay.Children.Add(new Viewbox
		{
			Child = rays,
			Width = 900.0,
			Height = 900.0,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false
		});
		(Brush Back, Brush Border, Brush Title) tuple = TilePaint(item.Rarity);
		Brush item3 = tuple.Back;
		Brush item4 = tuple.Border;
		Brush item5 = tuple.Title;
		FontFamily fontFamily = (FontFamily)PageShop.Resources["ShopBurbank"];
		FontFamily fontFamily2 = (FontFamily)PageShop.Resources["ShopNoto"];
		ScaleTransform cardScale = new ScaleTransform(0.85, 0.85);
		Grid grid = new Grid
		{
			Width = 340.0,
			Height = 470.0
		};
		Image image = new Image
		{
			Width = 400.0,
			Height = 400.0,
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
			Stretch = Stretch.Uniform,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		grid.Children.Add(image);
		LoadShopImageAsync(item, image);
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = item.Name.ToUpperInvariant(),
			FontFamily = fontFamily,
			FontSize = 32.0,
			Foreground = item5,
			HorizontalAlignment = HorizontalAlignment.Center,
			TextAlignment = TextAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = item.Rarity + " " + item.Type,
			FontFamily = fontFamily2,
			FontSize = 17.0,
			Foreground = new SolidColorBrush(Color.FromArgb(179, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 1.0, 0.0, 0.0)
		});
		grid.Children.Add(new Border
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(0.0, 0.0, 0.0, 58.0),
			Background = TileBand,
			Padding = new Thickness(10.0, 8.0, 10.0, 10.0),
			Child = stackPanel
		});
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel2.Children.Add(new Image
		{
			Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Shop/vbuck.png")),
			Width = 36.0,
			Height = 36.0,
			VerticalAlignment = VerticalAlignment.Center
		});
		stackPanel2.Children.Add(new TextBlock
		{
			Text = item.Price.ToString("N0"),
			FontFamily = fontFamily2,
			FontWeight = FontWeights.Bold,
			FontSize = 29.0,
			Foreground = Brushes.White,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0)
		});
		grid.Children.Add(new Border
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Height = 58.0,
			Background = new SolidColorBrush(Color.FromRgb(0, 7, 36)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(26, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(0.0, 1.0, 0.0, 0.0),
			Child = stackPanel2
		});
		Border element2 = new Border
		{
			CornerRadius = new CornerRadius(2.0),
			BorderThickness = new Thickness(3.0),
			BorderBrush = item4,
			Background = item3,
			ClipToBounds = true,
			Child = grid,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = cardScale,
			Effect = new DropShadowEffect
			{
				Color = item2,
				BlurRadius = 40.0,
				ShadowDepth = 0.0,
				Opacity = 0.55
			}
		};
		Button purchase = PurchaseButton("PURCHASE", Color.FromRgb(byte.MaxValue, 225, 61), Color.FromRgb(byte.MaxValue, 238, 122), Brushes.Black);
		Button back = PurchaseButton("BACK", Color.FromRgb(0, 7, 36), Color.FromRgb(20, 42, 92), Brushes.White);
		back.Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
		back.Click += (object _, RoutedEventArgs _) =>
		{
			ClosePurchaseScreen();
		};
		StackPanel buttons = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 22.0, 0.0, 0.0),
			Children = 
			{
				(UIElement)purchase,
				(UIElement)back
			}
		};
		TextBlock balance = new TextBlock
		{
			Text = $"Your V-Bucks: {_shopVbucks:N0}",
			FontFamily = fontFamily2,
			Foreground = new SolidColorBrush(Color.FromArgb(179, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			FontSize = 15.0,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
		};
		ScaleTransform stampScale = new ScaleTransform(3.0, 3.0);
		Border stamp = new Border
		{
			Background = new SolidColorBrush(Color.FromRgb(byte.MaxValue, 225, 61)),
			Padding = new Thickness(22.0, 4.0, 22.0, 4.0),
			Opacity = 0.0,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 300.0, 0.0, 0.0),
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = new TransformGroup
			{
				Children = 
				{
					(Transform)new SkewTransform(-10.0, 0.0),
					(Transform)new RotateTransform(-6.0),
					(Transform)stampScale
				}
			},
			Effect = new DropShadowEffect
			{
				Color = Colors.Black,
				BlurRadius = 20.0,
				ShadowDepth = 6.0,
				Opacity = 0.6
			},
			Child = new TextBlock
			{
				Text = "PURCHASED!",
				FontFamily = (FontFamily)FindResource("DisplayFont"),
				FontWeight = (FontWeight)FindResource("TitleWeight"),
				FontSize = 54.0,
				Foreground = Brushes.Black
			},
			IsHitTestVisible = false
		};
		StackPanel element3 = new StackPanel
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Children = 
			{
				(UIElement)element2,
				(UIElement)buttons,
				(UIElement)balance
			}
		};
		overlay.Children.Add(element3);
		Canvas burst = new Canvas
		{
			IsHitTestVisible = false
		};
		overlay.Children.Add(burst);
		overlay.Children.Add(stamp);
		purchase.Click += async (object _, RoutedEventArgs _) =>
		{
			if (!_purchaseBusy)
			{
				_purchaseBusy = true;
				Button button = purchase;
				bool isEnabled = (back.IsEnabled = false);
				button.IsEnabled = isEnabled;
				((TextBlock)purchase.Content).Text = "PURCHASING...";
				int before = _shopVbucks;
				string text = await CompletePurchaseAsync(item);
				if (text != null)
				{
					_purchaseBusy = false;
					Button button2 = purchase;
					isEnabled = (back.IsEnabled = true);
					button2.IsEnabled = isEnabled;
					((TextBlock)purchase.Content).Text = "PURCHASE";
					balance.Text = text;
					balance.Foreground = new SolidColorBrush(Color.FromRgb(byte.MaxValue, 107, 107));
				}
				else
				{
					PurchaseSound.Play(_settings.PurchaseSoundFile);
					buttons.Visibility = Visibility.Collapsed;
					int num2 = Math.Max(0, before - item.Price);
					if (reduced)
					{
						rays.Opacity = 0.6;
						stamp.Opacity = 1.0;
						ScaleTransform scaleTransform = stampScale;
						double scaleX = (stampScale.ScaleY = 1.0);
						scaleTransform.ScaleX = scaleX;
						balance.Text = $"Your V-Bucks: {num2:N0}";
					}
					else
					{
						DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
						{
							Duration = TimeSpan.FromMilliseconds(700L)
						};
						doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.85, KeyTime.FromTimeSpan(TimeSpan.Zero)));
						doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(1.18, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260L)), new CubicEase
						{
							EasingMode = EasingMode.EaseOut
						}));
						doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(700L)), new ElasticEase
						{
							Oscillations = 2,
							Springiness = 5.0
						}));
						cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, doubleAnimationUsingKeyFrames);
						cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, doubleAnimationUsingKeyFrames);
						rays.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(400L)));
						raysSpin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, 360.0, TimeSpan.FromSeconds(18L))
						{
							RepeatBehavior = RepeatBehavior.Forever
						});
						stamp.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(120L))
						{
							BeginTime = TimeSpan.FromMilliseconds(250L)
						});
						DoubleAnimation animation2 = new DoubleAnimation(3.0, 1.0, TimeSpan.FromMilliseconds(380L))
						{
							BeginTime = TimeSpan.FromMilliseconds(250L),
							EasingFunction = new BackEase
							{
								EasingMode = EasingMode.EaseOut,
								Amplitude = 0.6
							}
						};
						stampScale.BeginAnimation(ScaleTransform.ScaleXProperty, animation2);
						stampScale.BeginAnimation(ScaleTransform.ScaleYProperty, animation2);
						SprayCoins(burst, overlay);
						CountDown(balance, before, num2);
					}
					await Task.Delay(2600);
					_purchaseBusy = false;
					ClosePurchaseScreen();
					ShowToast(item.Name + " is in your locker.");
					await LoadShopAsync();
					MaybeLoadHomeShop(force: true);
				}
			}
		};
		_purchaseOverlay = overlay;
		PageShop.Children.Add(overlay);
		if (reduced)
		{
			overlay.Opacity = 1.0;
		}
		else
		{
			overlay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(200L)));
			DoubleAnimation animation = new DoubleAnimation(0.85, 1.0, TimeSpan.FromMilliseconds(420L))
			{
				EasingFunction = new BackEase
				{
					EasingMode = EasingMode.EaseOut,
					Amplitude = 0.5
				}
			};
			cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
		}
		overlay.Focusable = true;
		overlay.KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape && !_purchaseBusy)
			{
				ClosePurchaseScreen();
			}
		};
		overlay.Focus();
	}

	private void ShowPurchaseSoundNote()
	{
		if (PurchaseSoundNote != null)
		{
			PurchaseSoundNote.Text = ((_settings.PurchaseSoundFile.Length > 0 && File.Exists(_settings.PurchaseSoundFile)) ? (System.IO.Path.GetFileName(_settings.PurchaseSoundFile) + " (first 2 seconds)") : "RewyndFN's buy sound.");
		}
	}

	private void OnChoosePurchaseSound(object sender, RoutedEventArgs e)
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "Pick a purchase sound",
			Filter = "Sound files|*.mp3;*.wav;*.wma;*.m4a|All files|*.*"
		};
		if (openFileDialog.ShowDialog(this) != true)
		{
			return;
		}
		try
		{
			string text = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RewyndFN", "Sounds");
			Directory.CreateDirectory(text);
			string text2 = System.IO.Path.Combine(text, "purchase" + System.IO.Path.GetExtension(openFileDialog.FileName).ToLowerInvariant());
			File.Copy(openFileDialog.FileName, text2, overwrite: true);
			_settings.PurchaseSoundFile = text2;
			_settings.Save();
			ShowPurchaseSoundNote();
			PurchaseSound.Play(text2);
		}
		catch (Exception ex)
		{
			ShowToast("Couldn't use that file: " + ex.Message);
		}
	}

	private void OnResetPurchaseSound(object sender, RoutedEventArgs e)
	{
		_settings.PurchaseSoundFile = "";
		try
		{
			_settings.Save();
		}
		catch
		{
		}
		ShowPurchaseSoundNote();
		PurchaseSound.Play();
	}

	private void OnTestPurchaseSound(object sender, RoutedEventArgs e)
	{
		PurchaseSound.Play(_settings.PurchaseSoundFile);
	}

	private void ClosePurchaseScreen()
	{
		if (_purchaseOverlay != null)
		{
			PageShop.Children.Remove(_purchaseOverlay);
			_purchaseOverlay = null;
		}
	}

	private Button PurchaseButton(string text, Color normal, Color hover, Brush ink)
	{
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border), "Bd");
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(2.0));
		frameworkElementFactory.SetValue(Border.PaddingProperty, new Thickness(34.0, 10.0, 34.0, 10.0));
		frameworkElementFactory.SetBinding(Border.BackgroundProperty, new Binding("Background")
		{
			RelativeSource = RelativeSource.TemplatedParent
		});
		frameworkElementFactory.SetValue(UIElement.RenderTransformOriginProperty, new Point(0.5, 0.5));
		frameworkElementFactory.SetValue(UIElement.RenderTransformProperty, new SkewTransform(-8.0, 0.0));
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory2.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		frameworkElementFactory.AppendChild(frameworkElementFactory2);
		controlTemplate.VisualTree = frameworkElementFactory;
		Trigger trigger = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(hover), "Bd"));
		controlTemplate.Triggers.Add(trigger);
		Trigger trigger2 = new Trigger
		{
			Property = UIElement.IsEnabledProperty,
			Value = false
		};
		trigger2.Setters.Add(new Setter(UIElement.OpacityProperty, 0.7));
		controlTemplate.Triggers.Add(trigger2);
		return new Button
		{
			Template = controlTemplate,
			Background = new SolidColorBrush(normal),
			Cursor = Cursors.Hand,
			Content = new TextBlock
			{
				Text = text,
				FontFamily = (FontFamily)PageShop.Resources["ShopBurbank"],
				FontSize = 28.0,
				Foreground = ink
			}
		};
	}

	private static void SprayCoins(Canvas burst, FrameworkElement area)
	{
		Random random = new Random();
		double num = area.ActualWidth / 2.0;
		double num2 = area.ActualHeight / 2.0 - 120.0;
		BitmapImage source = new BitmapImage(new Uri("pack://application:,,,/Assets/vbucks.png"));
		for (int i = 0; i < 26; i++)
		{
			double num3 = 14.0 + random.NextDouble() * 18.0;
			TranslateTransform translateTransform = new TranslateTransform(num - num3 / 2.0, num2 - num3 / 2.0);
			RotateTransform rotateTransform = new RotateTransform(0.0, num3 / 2.0, num3 / 2.0);
			Image image = new Image
			{
				Source = source,
				Width = num3,
				Height = num3,
				RenderTransform = new TransformGroup
				{
					Children = 
					{
						(Transform)rotateTransform,
						(Transform)translateTransform
					}
				}
			};
			burst.Children.Add(image);
			double num4 = random.NextDouble() * Math.PI * 2.0;
			double num5 = 180.0 + random.NextDouble() * 260.0;
			TimeSpan timeSpan = TimeSpan.FromMilliseconds(900 + random.Next(600));
			TimeSpan timeSpan2 = TimeSpan.FromMilliseconds(120 + random.Next(160));
			translateTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(num + Math.Cos(num4) * num5, timeSpan)
			{
				BeginTime = timeSpan2,
				EasingFunction = new QuadraticEase
				{
					EasingMode = EasingMode.EaseOut
				}
			});
			DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
			{
				BeginTime = timeSpan2,
				Duration = timeSpan
			};
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(num2 + Math.Sin(num4) * num5 * 0.6 - 120.0, KeyTime.FromPercent(0.45), new QuadraticEase
			{
				EasingMode = EasingMode.EaseOut
			}));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(num2 + Math.Sin(num4) * num5 * 0.6 + 260.0, KeyTime.FromPercent(1.0), new QuadraticEase
			{
				EasingMode = EasingMode.EaseIn
			}));
			translateTransform.BeginAnimation(TranslateTransform.YProperty, doubleAnimationUsingKeyFrames);
			rotateTransform.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, (random.Next(2) == 0) ? 540 : (-540), timeSpan)
			{
				BeginTime = timeSpan2
			});
			image.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(400L))
			{
				BeginTime = timeSpan2 + timeSpan - TimeSpan.FromMilliseconds(400L)
			});
		}
	}

	private static void CountDown(TextBlock balance, int from, int to)
	{
		DateTime started = DateTime.UtcNow;
		DispatcherTimer timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(30L)
		};
		timer.Tick += (object? _, EventArgs _) =>
		{
			double num = Math.Min(1.0, (DateTime.UtcNow - started).TotalMilliseconds / 900.0);
			int value = (int)Math.Round((double)from + (double)(to - from) * (1.0 - Math.Pow(1.0 - num, 3.0)));
			balance.Text = $"Your V-Bucks: {value:N0}";
			if (num >= 1.0)
			{
				timer.Stop();
			}
		};
		timer.Start();
	}

	private static SolidColorBrush Ink(byte alpha, Color color)
	{
		return new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
	}

	private static TextBlock ResetText(string text, double size, Brush brush, FontWeight? weight = null)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = size,
			Foreground = brush,
			FontWeight = (weight ?? FontWeights.Normal),
			TextWrapping = TextWrapping.Wrap
		};
	}

	private void StartResetNav()
	{
		if (_settings.ReducedMotion)
		{
			ResetNavGlow.Opacity = 0.95;
			return;
		}
		ResetNavBrush.BeginAnimation(LinearGradientBrush.StartPointProperty, new PointAnimation(new Point(-1.0, 0.0), new Point(1.0, 0.0), TimeSpan.FromSeconds(2.6))
		{
			RepeatBehavior = RepeatBehavior.Forever
		});
		ResetNavBrush.BeginAnimation(LinearGradientBrush.EndPointProperty, new PointAnimation(new Point(1.0, 0.0), new Point(3.0, 0.0), TimeSpan.FromSeconds(2.6))
		{
			RepeatBehavior = RepeatBehavior.Forever
		});
		ResetNavGlow.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.8, 1.0, TimeSpan.FromSeconds(1.3))
		{
			AutoReverse = true,
			RepeatBehavior = RepeatBehavior.Forever,
			EasingFunction = new SineEase()
		});
	}

	private void OnResetNavHover(object sender, MouseEventArgs e)
	{
		if (!_settings.ReducedMotion)
		{
			RotateTransform rotateTransform = new RotateTransform();
			ResetNavIcon.RenderTransform = rotateTransform;
			rotateTransform.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, -360.0, TimeSpan.FromMilliseconds(700L))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseInOut
				}
			});
		}
	}

	private void OnResetProgress(object sender, RoutedEventArgs e)
	{
		NavReset.IsChecked = true;
	}

	private string? ResetBlocked()
	{
		if (_settings.FriendAddress.Length <= 0)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					goto IL_0047;
				}
			}
			if (!_playStarting)
			{
				if (!_uploading)
				{
					return null;
				}
				return "Your profile is syncing. Try again in a moment.";
			}
			goto IL_0047;
		}
		return "You're on a friend's game. Leave it on Host with Friends first: only your own progress can be reset.";
		IL_0047:
		return "Close RewyndFN first. A running game would write its old progress back.";
	}

	private string? ResetPlayerId()
	{
		string valueOrDefault = _settings.LocalAccountIds.GetValueOrDefault(_settings.ProfileKey + "|" + HostRuntime.Host.Backend.Target.DataFolder);
		if (valueOrDefault == null || valueOrDefault.Length <= 0)
		{
			return null;
		}
		return valueOrDefault;
	}

	private void OpenResetPage()
	{
		_resetPicked.Clear();
		_resetSeasons.Clear();
		_resetEverything = false;
		_resetPreview = null;
		BuildResetPage();
		LoadResetPreviewAsync();
	}

	private void CloseResetPage()
	{
		if (!_resetRunning)
		{
			ResetHost.Children.Clear();
			_resetOverlay = null;
		}
	}

	private async Task LoadResetPreviewAsync()
	{
		int asked = ++_resetAsked;
		try
		{
			string id = default;
			int num;
			if (_settings.FriendAddress.Length == 0)
			{
				id = ResetPlayerId();
				num = ((id != null) ? 1 : 0);
			}
			else
			{
				num = 0;
			}
			bool flag = (byte)num != 0;
			if (flag)
			{
				flag = await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(20L));
			}
			if (flag)
			{
				using HttpResponseMessage answer = await ProfileHost.PostAsJsonAsync(ResetUrl, new
				{
					slot = _settings.ProfileKey,
					id = id
				});
				answer.EnsureSuccessStatusCode();
				ResetPreview resetPreview = await answer.Content.ReadFromJsonAsync<ResetPreview>();
				if (asked != _resetAsked)
				{
					return;
				}
				_resetPreview = resetPreview;
			}
		}
		catch (Exception ex)
		{
			Log.Write("Reset page: " + ex.Message);
		}
		if (asked == _resetAsked && PageReset.IsVisible && !_resetRunning)
		{
			BuildResetPage();
		}
	}

	private string ResetCount(string part)
	{
		ResetPreview resetPreview = _resetPreview;
		if ((object)resetPreview == null)
		{
			return "";
		}
		return part switch
		{
			"skins" => $"{resetPreview.Skins.Outfits:N0} outfits, {resetPreview.Skins.BackBlings:N0} back blings, {resetPreview.Skins.Pickaxes:N0} pickaxes, {resetPreview.Skins.Gliders:N0} gliders, {resetPreview.Skins.Emotes:N0} emotes, {resetPreview.Skins.Wraps:N0} wraps", 
			"levels" => (resetPreview.Seasons.Length == 0) ? "No season progress yet" : ((resetPreview.Seasons.Length == 1) ? "1 season with progress" : $"{resetPreview.Seasons.Length} seasons with progress"), 
			"vbucks" => $"{resetPreview.Vbucks:N0} V-Bucks", 
			"stw" => $"Commander level {resetPreview.Stw.Level:N0}, {resetPreview.Stw.Heroes:N0} heroes, {resetPreview.Stw.Schematics:N0} schematics, {resetPreview.Stw.Survivors:N0} survivors", 
			_ => $"{resetPreview.Stats.Matches:N0} matches, {resetPreview.Stats.Wins:N0} wins, {resetPreview.Stats.Kills:N0} eliminations", 
		};
	}

	private void BuildResetPage()
	{
		ResetHost.Children.Clear();
		_resetCards.Clear();
		_resetOverlay = null;
		bool reducedMotion = _settings.ReducedMotion;
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(32.0, 22.0, 32.0, 28.0)
		};
		stackPanel.Children.Add(ResetBanner());
		string text = ResetBlocked() ?? ((_resetPreview == null && ResetPlayerId() == null) ? "Play once with this profile first: there is nothing saved for it on this PC yet." : null);
		if (text != null)
		{
			stackPanel.Children.Add(new Border
			{
				CornerRadius = new CornerRadius(12.0),
				Padding = new Thickness(16.0, 12.0, 16.0, 12.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 14.0),
				Background = Ink(48, Color.FromRgb(byte.MaxValue, 201, 60)),
				Child = ResetText(text, 13.5, Brushes.White, FontWeights.SemiBold)
			});
		}
		stackPanel.Children.Add(ResetHeading("1. PICK WHAT TO RESET"));
		_resetPresets = new WrapPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
		};
		stackPanel.Children.Add(_resetPresets);
		ResetPreset("All Battle Royale", new string[3] { "skins", "levels", "stats" }, everything: false, "Skins, levels, Battle Passes, challenges and career stats. V-Bucks and Save the World stay.");
		ResetPreset("Everything", new string[5] { "skins", "levels", "vbucks", "stw", "stats" }, everything: true, "All five, plus Creative islands and playtime. Your sign-in and profile name stay.");
		ResetPreset("Clear choices", Array.Empty<string>(), everything: false, "Untick everything.");
		List<Border> list = new List<Border>();
		ResetPart[] resetParts = ResetParts;
		foreach (ResetPart part in resetParts)
		{
			Border border = ResetCard(part);
			list.Add(border);
			stackPanel.Children.Add(border);
		}
		_resetSummary = ResetText("", 14.0, Brushes.White, FontWeights.SemiBold);
		_resetSummary.VerticalAlignment = VerticalAlignment.Center;
		_resetContinue = ResetButton("Continue", ResetRed, () =>
		{
			if (_resetPicked.Count > 0)
			{
				ShowResetWarning();
			}
		});
		_resetContinue.Margin = new Thickness(18.0, 0.0, 0.0, 0.0);
		DockPanel dockPanel = new DockPanel();
		DockPanel.SetDock(_resetContinue, Dock.Right);
		dockPanel.Children.Add(_resetContinue);
		dockPanel.Children.Add(_resetSummary);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(ResetHeading("2. CHECK AND CONTINUE"));
		stackPanel2.Children.Add(dockPanel);
		Border element = new Border
		{
			Padding = new Thickness(32.0, 8.0, 32.0, 14.0),
			Background = Ink(240, Color.FromRgb(20, 22, 32)),
			BorderBrush = Ink(144, ResetRed),
			BorderThickness = new Thickness(0.0, 2.0, 0.0, 0.0),
			Child = stackPanel2
		};
		DockPanel dockPanel2 = new DockPanel();
		DockPanel.SetDock(element, Dock.Bottom);
		dockPanel2.Children.Add(element);
		dockPanel2.Children.Add(new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = stackPanel
		});
		ResetHost.Children.Add(dockPanel2);
		RefreshReset();
		if (!reducedMotion && !(_resetPreview != null))
		{
			for (int num = 0; num < list.Count; num++)
			{
				TimeSpan value = TimeSpan.FromMilliseconds(60 * num);
				TranslateTransform translateTransform = new TranslateTransform(0.0, 18.0);
				list[num].RenderTransform = translateTransform;
				list[num].BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(260L))
				{
					BeginTime = value
				});
				translateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18.0, 0.0, TimeSpan.FromMilliseconds(320L))
				{
					BeginTime = value,
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				});
			}
		}
	}

	private Border ResetBanner()
	{
		System.Windows.Shapes.Path path = new System.Windows.Shapes.Path
		{
			Data = (Geometry)FindResource("IconReset"),
			Fill = Brushes.White,
			Width = 46.0,
			Height = 46.0,
			Stretch = Stretch.Uniform,
			RenderTransformOrigin = new Point(0.5, 0.5),
			Margin = new Thickness(0.0, 0.0, 20.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = "RESET PROGRESSION",
			FontFamily = (FontFamily)FindResource("DisplayFont"),
			FontWeight = (FontWeight)FindResource("TitleWeight"),
			FontSize = 34.0,
			Foreground = Brushes.White
		});
		stackPanel.Children.Add(ResetText("Start over for " + ((_settings.PlayerName.Length > 0) ? _settings.PlayerName : "this profile") + ". Pick only what you want gone; the rest isn't touched.", 14.0, Ink(230, Colors.White)));
		stackPanel.Children.Add(ResetText("Nothing happens on this page until you hold the red button at the end.", 13.0, Ink(192, Colors.White)));
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(24.0, 20.0, 24.0, 20.0)
		};
		DockPanel.SetDock(path, Dock.Left);
		dockPanel.Children.Add(path);
		dockPanel.Children.Add(stackPanel);
		Canvas canvas = new Canvas
		{
			ClipToBounds = true,
			IsHitTestVisible = false
		};
		Grid grid = new Grid();
		grid.Children.Add(canvas);
		grid.Children.Add(dockPanel);
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush(ResetRed, ResetDark, 0.0);
		Border result = new Border
		{
			CornerRadius = new CornerRadius(16.0),
			Background = linearGradientBrush,
			Child = grid,
			Margin = new Thickness(0.0, 0.0, 0.0, 18.0)
		};
		if (_settings.ReducedMotion)
		{
			return result;
		}
		RotateTransform rotateTransform = (RotateTransform)(path.RenderTransform = new RotateTransform());
		DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
		{
			Duration = TimeSpan.FromSeconds(4L),
			RepeatBehavior = RepeatBehavior.Forever
		};
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(-360.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.1)), new CubicEase
		{
			EasingMode = EasingMode.EaseInOut
		}));
		rotateTransform.BeginAnimation(RotateTransform.AngleProperty, doubleAnimationUsingKeyFrames);
		linearGradientBrush.GradientStops[1].BeginAnimation(GradientStop.OffsetProperty, new DoubleAnimation(0.75, 1.25, TimeSpan.FromSeconds(3L))
		{
			AutoReverse = true,
			RepeatBehavior = RepeatBehavior.Forever,
			EasingFunction = new SineEase()
		});
		AddEmbers(canvas, 16, 150.0);
		return result;
	}

	private static void AddEmbers(Canvas canvas, int count, double height)
	{
		Random random = new Random(7);
		for (int i = 0; i < count; i++)
		{
			double num = 2.0 + random.NextDouble() * 3.5;
			Ellipse ellipse = new Ellipse
			{
				Width = num,
				Height = num,
				Fill = Ink(176, Color.FromRgb(byte.MaxValue, 201, 138)),
				Opacity = 0.0
			};
			Canvas.SetLeft(ellipse, random.NextDouble() * 1000.0);
			canvas.Children.Add(ellipse);
			TimeSpan timeSpan = TimeSpan.FromSeconds(3.0 + random.NextDouble() * 3.0);
			TimeSpan value = TimeSpan.FromSeconds(random.NextDouble() * 4.0);
			ellipse.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(height, -10.0, timeSpan)
			{
				BeginTime = value,
				RepeatBehavior = RepeatBehavior.Forever
			});
			DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
			{
				Duration = timeSpan,
				BeginTime = value,
				RepeatBehavior = RepeatBehavior.Forever
			};
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(0.9, KeyTime.FromPercent(0.25)));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromPercent(1.0)));
			ellipse.BeginAnimation(UIElement.OpacityProperty, doubleAnimationUsingKeyFrames);
		}
	}

	private TextBlock ResetHeading(string text)
	{
		return new TextBlock
		{
			Text = text,
			FontFamily = (FontFamily)FindResource("HeaderFont"),
			FontStyle = FontStyles.Italic,
			FontSize = 16.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			Margin = new Thickness(0.0, 6.0, 0.0, 10.0)
		};
	}

	private Border ResetButton(string text, Color color, Action click)
	{
		TextBlock textBlock = ResetText(text, 14.5, Brushes.White, FontWeights.Bold);
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		Border button = new Border
		{
			Background = new SolidColorBrush(color),
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(22.0, 11.0, 22.0, 11.0),
			Cursor = Cursors.Hand,
			Focusable = true,
			Child = textBlock,
			VerticalAlignment = VerticalAlignment.Center
		};
		AutomationProperties.SetName(button, text);
		button.MouseEnter += (object _, MouseEventArgs _) =>
		{
			button.Opacity = 0.85;
		};
		button.MouseLeave += (object _, MouseEventArgs _) =>
		{
			button.Opacity = 1.0;
		};
		button.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			click();
		};
		button.KeyDown += (object _, KeyEventArgs e) =>
		{
			Key key = e.Key;
			bool flag = ((key == Key.Return || key == Key.Space) ? true : false);
			if (flag && !e.IsRepeat)
			{
				e.Handled = true;
				click();
			}
		};
		return button;
	}

	private void ResetPreset(string text, string[] parts, bool everything, string tip)
	{
		Border border = ResetButton(text, everything ? ResetRed : Color.FromRgb(42, 47, 68), () =>
		{
			_resetPicked.Clear();
			_resetSeasons.Clear();
			string[] array = parts;
			foreach (string item in array)
			{
				_resetPicked.Add(item);
			}
			_resetEverything = everything;
			RefreshReset();
		});
		border.Padding = new Thickness(16.0, 9.0, 16.0, 9.0);
		border.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
		border.ToolTip = tip;
		_resetPresets.Children.Add(border);
	}

	private Border ResetCard(ResetPart part)
	{
		System.Windows.Shapes.Path tick = new System.Windows.Shapes.Path
		{
			Data = Geometry.Parse("M4,12 L9.5,17.5 L20,6.5"),
			Stroke = Brushes.White,
			StrokeThickness = 3.0,
			Width = 15.0,
			Height = 13.0,
			Stretch = Stretch.Uniform,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round
		};
		Border box = new Border
		{
			Width = 26.0,
			Height = 26.0,
			CornerRadius = new CornerRadius(7.0),
			BorderThickness = new Thickness(2.0),
			Child = tick,
			Margin = new Thickness(0.0, 0.0, 14.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path
		{
			Data = (Geometry)FindResource(part.Icon),
			Width = 22.0,
			Height = 22.0,
			Stretch = Stretch.Uniform,
			Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(ResetText(part.Title, 17.0, Brushes.White, FontWeights.Bold));
		stackPanel.Children.Add(ResetText((_resetPreview == null) ? "Counting what you have..." : ("You have: " + ResetCount(part.Id)), 13.0, Ink(200, Color.FromRgb(byte.MaxValue, 217, 160)), FontWeights.SemiBold));
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
		};
		UIElement[] array = new UIElement[2] { box, icon };
		foreach (UIElement element in array)
		{
			DockPanel.SetDock(element, Dock.Left);
			dockPanel.Children.Add(element);
		}
		dockPanel.Children.Add(stackPanel);
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(24.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		StackPanel element2 = ResetList("GONE FOR GOOD", part.Goes, Color.FromRgb(byte.MaxValue, 107, 116), "✕");
		StackPanel element3 = ResetList("STAYS", part.Stays, Color.FromRgb(75, 227, 138), "✓");
		Grid.SetColumn(element3, 2);
		grid.Children.Add(element2);
		grid.Children.Add(element3);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(dockPanel);
		stackPanel2.Children.Add(grid);
		object obj;
		if (part.Id == "levels")
		{
			ResetPreview resetPreview = _resetPreview;
			if ((object)resetPreview != null)
			{
				ResetSeason[] seasons = resetPreview.Seasons;
				if (seasons != null && seasons.Length > 0)
				{
					obj = ResetSeasons(stackPanel2);
					goto IL_03fb;
				}
			}
		}
		obj = null;
		goto IL_03fb;
		IL_03fb:
		Action chips = (Action)obj;
		DropShadowEffect glow = new DropShadowEffect
		{
			Color = ResetRed,
			BlurRadius = 0.0,
			ShadowDepth = 0.0,
			Opacity = 0.75
		};
		Border card = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			Padding = new Thickness(18.0, 16.0, 18.0, 16.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0),
			BorderThickness = new Thickness(2.0),
			Cursor = Cursors.Hand,
			Focusable = true
		};
		Border back = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Margin = new Thickness(-18.0, -16.0, -18.0, -16.0),
			Effect = glow
		};
		Grid grid2 = new Grid();
		grid2.Children.Add(back);
		grid2.Children.Add(stackPanel2);
		card.Child = grid2;
		AutomationProperties.SetName(card, "Reset " + part.Title);
		card.MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			Toggle();
		};
		card.KeyDown += (object _, KeyEventArgs e) =>
		{
			bool flag = e.OriginalSource == card;
			if (flag)
			{
				Key key = e.Key;
				bool flag2 = ((key == Key.Return || key == Key.Space) ? true : false);
				flag = flag2;
			}
			if (flag && !e.IsRepeat)
			{
				e.Handled = true;
				Toggle();
			}
		};
		bool? shown = null;
		_resetCards[part.Id] = () =>
		{
			chips?.Invoke();
			bool flag = _resetPicked.Contains(part.Id);
			if (flag != shown)
			{
				bool flag2 = !shown.HasValue;
				shown = flag;
				card.BorderBrush = (flag ? new SolidColorBrush(ResetRed) : Ink(48, Colors.White));
				back.Background = (flag ? new SolidColorBrush(Color.FromRgb(58, 12, 20)) : new SolidColorBrush(Color.FromRgb(20, 24, 36)));
				box.Background = (flag ? new SolidColorBrush(ResetRed) : Brushes.Transparent);
				box.BorderBrush = (flag ? new SolidColorBrush(ResetRed) : Ink(128, Colors.White));
				tick.Visibility = ((!flag) ? Visibility.Hidden : Visibility.Visible);
				icon.Fill = (flag ? new SolidColorBrush(Color.FromRgb(byte.MaxValue, 107, 116)) : Ink(192, Colors.White));
				if (_settings.ReducedMotion | flag2)
				{
					glow.BlurRadius = (flag ? 22 : 0);
				}
				else
				{
					glow.BeginAnimation(DropShadowEffect.BlurRadiusProperty, new DoubleAnimation(flag ? 22 : 0, TimeSpan.FromMilliseconds(260L)));
					if (flag)
					{
						ScaleTransform scaleTransform = new ScaleTransform();
						box.RenderTransformOrigin = new Point(0.5, 0.5);
						box.RenderTransform = scaleTransform;
						DoubleAnimation animation = new DoubleAnimation(0.4, 1.0, TimeSpan.FromMilliseconds(340L))
						{
							EasingFunction = new BackEase
							{
								Amplitude = 0.7,
								EasingMode = EasingMode.EaseOut
							}
						};
						scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
						scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
					}
				}
			}
		};
		return card;
		void Toggle()
		{
			if (!_resetPicked.Remove(part.Id))
			{
				_resetPicked.Add(part.Id);
			}
			if (part.Id == "levels")
			{
				_resetSeasons.Clear();
			}
			_resetEverything = false;
			RefreshReset();
		}
	}

	private static StackPanel ResetList(string title, IEnumerable<string> lines, Color color, string mark)
	{
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = title,
			FontSize = 11.0,
			FontWeight = FontWeights.ExtraBold,
			Foreground = new SolidColorBrush(color),
			Margin = new Thickness(0.0, 0.0, 0.0, 5.0)
		});
		foreach (string line in lines)
		{
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
			};
			TextBlock element = new TextBlock
			{
				Text = mark,
				FontSize = 12.0,
				FontWeight = FontWeights.Bold,
				Foreground = new SolidColorBrush(color),
				Width = 18.0,
				VerticalAlignment = VerticalAlignment.Top
			};
			DockPanel.SetDock(element, Dock.Left);
			dockPanel.Children.Add(element);
			dockPanel.Children.Add(ResetText(line, 13.0, Ink(216, Colors.White)));
			stackPanel.Children.Add(dockPanel);
		}
		return stackPanel;
	}

	private Action ResetSeasons(StackPanel body)
	{
		TextBlock textBlock = ResetText("WHICH SEASONS", 11.0, Ink(176, Colors.White), FontWeights.ExtraBold);
		textBlock.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
		body.Children.Add(textBlock);
		WrapPanel wrap = new WrapPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		};
		body.Children.Add(wrap);
		List<Action> paint = new List<Action>();
		Chip("All seasons", () => _resetSeasons.Count == 0, _resetSeasons.Clear);
		ResetSeason[] seasons = _resetPreview.Seasons;
		foreach (ResetSeason season in seasons)
		{
			Chip($"Season {season.Season}  ·  level {season.Level}, tier {season.Tier}", () => _resetSeasons.Contains(season.Season), () =>
			{
				if (!_resetSeasons.Remove(season.Season))
				{
					_resetSeasons.Add(season.Season);
				}
			});
		}
		return () =>
		{
			paint.ForEach((Action p) =>
			{
				p();
			});
		};
		void Chip(string text, Func<bool> on, Action pick)
		{
			TextBlock child = ResetText(text, 12.5, Brushes.White, FontWeights.SemiBold);
			Border chip = new Border
			{
				CornerRadius = new CornerRadius(9.0),
				Padding = new Thickness(11.0, 7.0, 11.0, 7.0),
				Margin = new Thickness(0.0, 0.0, 7.0, 7.0),
				BorderThickness = new Thickness(1.0),
				Child = child,
				Cursor = Cursors.Hand,
				Focusable = true
			};
			chip.MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
			{
				e.Handled = true;
				Go();
			};
			chip.KeyDown += (object _, KeyEventArgs e) =>
			{
				Key key = e.Key;
				bool flag = ((key == Key.Return || key == Key.Space) ? true : false);
				if (flag && !e.IsRepeat)
				{
					e.Handled = true;
					Go();
				}
			};
			paint.Add(() =>
			{
				bool flag = _resetPicked.Contains("levels") && on();
				chip.Background = (flag ? new SolidColorBrush(ResetRed) : Ink(24, Colors.White));
				chip.BorderBrush = (flag ? new SolidColorBrush(ResetRed) : Ink(53, Colors.White));
			});
			wrap.Children.Add(chip);
			void Go()
			{
				_resetPicked.Add("levels");
				_resetEverything = false;
				pick();
				RefreshReset();
			}
		}
	}

	private string ResetSeasonNames()
	{
		if (_resetSeasons.Count != 0)
		{
			return "Season " + string.Join(", ", _resetSeasons.Order());
		}
		return "every season";
	}

	private void RefreshReset()
	{
		foreach (Action value in _resetCards.Values)
		{
			value();
		}
		if (_resetSummary != null && _resetContinue != null)
		{
			bool flag = _resetPicked.Count > 0 && _resetPreview != null;
			_resetSummary.Text = ((_resetPicked.Count == 0) ? "Nothing picked yet." : ("You picked: " + string.Join(", ", from p in ResetParts
				where _resetPicked.Contains(p.Id)
				select (!(p.Id == "levels")) ? p.Title : (p.Title + " (" + ResetSeasonNames() + ")")) + (_resetEverything ? ", Creative islands, playtime" : "") + "."));
			_resetContinue.IsEnabled = flag;
			_resetContinue.Background = (flag ? new SolidColorBrush(ResetRed) : Ink(40, Colors.White));
			_resetContinue.Cursor = (flag ? Cursors.Hand : Cursors.Arrow);
		}
	}

	private void ShowResetWarning()
	{
		string text = ResetBlocked();
		if (text != null)
		{
			ShowToast(text);
		}
		else
		{
			if (_resetPreview == null || _resetOverlay != null)
			{
				return;
			}
			bool reducedMotion = _settings.ReducedMotion;
			Grid grid = (_resetOverlay = new Grid
			{
				Background = Ink(238, Color.FromRgb(18, 2, 5))
			});
			Border border = new Border
			{
				Background = new RadialGradientBrush(Color.FromArgb(128, byte.MaxValue, 31, 45), Color.FromArgb(0, byte.MaxValue, 31, 45)),
				IsHitTestVisible = false,
				Opacity = 0.5
			};
			grid.Children.Add(border);
			Canvas canvas = new Canvas
			{
				ClipToBounds = true,
				IsHitTestVisible = false
			};
			grid.Children.Add(canvas);
			Grid grid2 = new Grid
			{
				Width = 92.0,
				Height = 82.0,
				HorizontalAlignment = HorizontalAlignment.Center,
				RenderTransformOrigin = new Point(0.5, 0.6)
			};
			grid2.Children.Add(new System.Windows.Shapes.Path
			{
				Data = Geometry.Parse("M50,4 L96,88 L4,88 Z"),
				Fill = new SolidColorBrush(ResetRed),
				Stroke = Brushes.White,
				StrokeThickness = 5.0,
				StrokeLineJoin = PenLineJoin.Round,
				Stretch = Stretch.Uniform
			});
			grid2.Children.Add(new TextBlock
			{
				Text = "!",
				FontFamily = (FontFamily)FindResource("DisplayFont"),
				FontWeight = (FontWeight)FindResource("TitleWeight"),
				FontSize = 46.0,
				Foreground = Brushes.White,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Bottom,
				Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
			});
			StackPanel stackPanel = new StackPanel();
			foreach (ResetPart item in ResetParts.Where((ResetPart p) => _resetPicked.Contains(p.Id)))
			{
				string text2 = ((item.Id == "levels") ? (item.Title + ": " + ResetSeasonNames()) : item.Title);
				string text3 = ((item.Id == "levels" && _resetSeasons.Count > 0) ? string.Join("; ", from s in _resetPreview.Seasons
					where _resetSeasons.Contains(s.Season)
					select $"Season {s.Season} level {s.Level}, tier {s.Tier}") : ResetCount(item.Id));
				StackPanel stackPanel2 = new StackPanel
				{
					Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
				};
				stackPanel2.Children.Add(ResetText(text2, 15.5, Brushes.White, FontWeights.Bold));
				stackPanel2.Children.Add(ResetText("You lose: " + text3, 13.0, new SolidColorBrush(Color.FromRgb(byte.MaxValue, 138, 146)), FontWeights.SemiBold));
				stackPanel.Children.Add(stackPanel2);
			}
			if (_resetEverything)
			{
				stackPanel.Children.Add(ResetText("Creative islands and playtime start over too.", 13.5, Brushes.White, FontWeights.SemiBold));
			}
			StackPanel stackPanel3 = new StackPanel
			{
				Width = 560.0,
				Margin = new Thickness(20.0, 24.0, 20.0, 24.0),
				VerticalAlignment = VerticalAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Center
			};
			stackPanel3.Children.Add(grid2);
			stackPanel3.Children.Add(new TextBlock
			{
				Text = "THIS CAN'T BE UNDONE",
				FontFamily = (FontFamily)FindResource("DisplayFont"),
				FontWeight = (FontWeight)FindResource("TitleWeight"),
				FontSize = 32.0,
				Foreground = Brushes.White,
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0.0, 12.0, 0.0, 4.0)
			});
			TextBlock textBlock = ResetText(_settings.PlayerName + " loses all of this for good:", 14.5, Ink(224, Colors.White));
			textBlock.HorizontalAlignment = HorizontalAlignment.Center;
			textBlock.Margin = new Thickness(0.0, 0.0, 0.0, 14.0);
			stackPanel3.Children.Add(textBlock);
			stackPanel3.Children.Add(new Border
			{
				CornerRadius = new CornerRadius(14.0),
				Padding = new Thickness(20.0, 16.0, 20.0, 6.0),
				Background = Ink(224, Color.FromRgb(28, 8, 13)),
				BorderBrush = Ink(144, ResetRed),
				BorderThickness = new Thickness(1.0),
				Child = stackPanel
			});
			TextBlock textBlock2 = ResetText($"Hold for {ResetHold.TotalSeconds:0} seconds. Let go at any time and nothing happens.", 13.0, Ink(208, Colors.White));
			textBlock2.HorizontalAlignment = HorizontalAlignment.Center;
			textBlock2.Margin = new Thickness(0.0, 16.0, 0.0, 8.0);
			stackPanel3.Children.Add(textBlock2);
			stackPanel3.Children.Add(ResetHoldButton(textBlock2));
			Border cancel = ResetButton("Keep my progress", Color.FromRgb(42, 47, 68), CloseResetWarning);
			cancel.HorizontalAlignment = HorizontalAlignment.Center;
			cancel.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
			stackPanel3.Children.Add(cancel);
			grid.Children.Add(new ScrollViewer
			{
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Content = stackPanel3
			});
			grid.PreviewKeyDown += (object _, KeyEventArgs e) =>
			{
				if (e.Key == Key.Escape && !_resetRunning)
				{
					e.Handled = true;
					CloseResetWarning();
				}
			};
			ResetHost.Children.Add(grid);
			Dispatcher.BeginInvoke((Func<bool>)(() => cancel.Focus()), DispatcherPriority.Loaded);
			if (!reducedMotion)
			{
				grid.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(220L)));
				border.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.25, 0.95, TimeSpan.FromSeconds(0.9))
				{
					AutoReverse = true,
					RepeatBehavior = RepeatBehavior.Forever,
					EasingFunction = new SineEase
					{
						EasingMode = EasingMode.EaseInOut
					}
				});
				AddEmbers(canvas, 26, 800.0);
				TranslateTransform translateTransform = new TranslateTransform();
				RotateTransform rotateTransform = new RotateTransform();
				grid2.RenderTransform = new TransformGroup
				{
					Children = 
					{
						(Transform)rotateTransform,
						(Transform)translateTransform
					}
				};
				translateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-140.0, 0.0, TimeSpan.FromMilliseconds(620L))
				{
					EasingFunction = new BounceEase
					{
						Bounces = 2,
						Bounciness = 3.0
					}
				});
				DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
				{
					BeginTime = TimeSpan.FromMilliseconds(650L),
					Duration = TimeSpan.FromSeconds(2.4),
					RepeatBehavior = RepeatBehavior.Forever
				};
				double[] array = new double[6] { -10.0, 9.0, -7.0, 6.0, -3.0, 0.0 };
				for (int num = 0; num < array.Length; num++)
				{
					doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(array[num], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80 * (num + 1)))));
				}
				rotateTransform.BeginAnimation(RotateTransform.AngleProperty, doubleAnimationUsingKeyFrames);
			}
		}
	}

	private void CloseResetWarning()
	{
		if (_resetRunning)
		{
			return;
		}
		Grid overlay = _resetOverlay;
		if (overlay == null)
		{
			return;
		}
		_resetOverlay = null;
		if (_settings.ReducedMotion)
		{
			ResetHost.Children.Remove(overlay);
			return;
		}
		overlay.IsHitTestVisible = false;
		DoubleAnimation doubleAnimation = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(180L));
		doubleAnimation.Completed += (object? _, EventArgs _) =>
		{
			ResetHost.Children.Remove(overlay);
		};
		overlay.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
	}

	private Border ResetHoldButton(TextBlock note)
	{
		ScaleTransform level = new ScaleTransform(0.0, 1.0);
		Border element = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			Background = new LinearGradientBrush(Color.FromRgb(byte.MaxValue, 77, 58), ResetRed, 0.0),
			RenderTransformOrigin = new Point(0.0, 0.5),
			RenderTransform = level
		};
		TextBlock label = new TextBlock
		{
			Text = "HOLD TO DELETE",
			FontFamily = (FontFamily)FindResource("DisplayFont"),
			FontWeight = (FontWeight)FindResource("TitleWeight"),
			FontSize = 24.0,
			Foreground = Brushes.White,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid grid = new Grid();
		grid.Children.Add(element);
		grid.Children.Add(label);
		TranslateTransform tremble = new TranslateTransform();
		Border button = new Border
		{
			Height = 64.0,
			CornerRadius = new CornerRadius(16.0),
			Background = new SolidColorBrush(Color.FromRgb(74, 8, 18)),
			BorderBrush = new SolidColorBrush(ResetRed),
			BorderThickness = new Thickness(2.0),
			Cursor = Cursors.Hand,
			Focusable = true,
			Child = grid,
			RenderTransform = tremble
		};
		AutomationProperties.SetName(button, "Hold to delete");
		string says = note.Text;
		Stopwatch held = new Stopwatch();
		button.MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			button.Focus();
			button.CaptureMouse();
			Press();
		};
		button.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			LetGo();
		};
		button.LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			LetGo();
		};
		button.KeyDown += (object _, KeyEventArgs e) =>
		{
			Key key = e.Key;
			if ((key == Key.Return || key == Key.Space) ? true : false)
			{
				e.Handled = true;
				Press();
			}
		};
		button.KeyUp += (object _, KeyEventArgs e) =>
		{
			Key key = e.Key;
			if ((key == Key.Return || key == Key.Space) ? true : false)
			{
				e.Handled = true;
				LetGo();
			}
		};
		button.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			LetGo();
		};
		button.Unloaded += (object _, RoutedEventArgs _) =>
		{
			LetGo();
		};
		return button;
		void Frame(object? sender, EventArgs e)
		{
			if (!button.IsVisible || !IsActive || ResetBlocked() != null)
			{
				LetGo();
			}
			else
			{
				double num = Math.Min(1.0, held.Elapsed / ResetHold);
				level.ScaleX = num;
				label.Text = $"KEEP HOLDING  {Math.Max(0.0, (ResetHold - held.Elapsed).TotalSeconds):0.0}";
				if (!_settings.ReducedMotion)
				{
					tremble.X = Math.Sin(held.Elapsed.TotalMilliseconds / 14.0) * num * 3.5;
				}
				if (!(num < 1.0))
				{
					Stop();
					label.Text = "DELETING...";
					button.IsHitTestVisible = false;
					RunResetAsync();
				}
			}
		}
		void LetGo()
		{
			if (held.IsRunning)
			{
				double scaleX = level.ScaleX;
				Stop();
				label.Text = "HOLD TO DELETE";
				note.Text = "Nothing was deleted. " + says;
				level.ScaleX = 0.0;
				if (!_settings.ReducedMotion)
				{
					level.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(scaleX, 0.0, TimeSpan.FromMilliseconds(280L))
					{
						FillBehavior = FillBehavior.Stop
					});
				}
			}
		}
		void Press()
		{
			if (!held.IsRunning && !_resetRunning)
			{
				level.BeginAnimation(ScaleTransform.ScaleXProperty, null);
				note.Text = "Let go now to keep your progress.";
				held.Restart();
				CompositionTarget.Rendering += Frame;
			}
		}
		void Stop()
		{
			CompositionTarget.Rendering -= Frame;
			held.Reset();
			tremble.X = 0.0;
			if (button.IsMouseCaptured)
			{
				button.ReleaseMouseCapture();
			}
		}
	}

	private async Task RunResetAsync()
	{
		if (_resetRunning)
		{
			return;
		}
		string text = ResetPlayerId();
		if (text == null)
		{
			return;
		}
		_resetRunning = true;
		string slot = _settings.ProfileKey;
		string name = _settings.PlayerName;
		HashSet<string> picked = _resetPicked.ToHashSet();
		bool everything = _resetEverything;
		int[] seasons = ((picked.Contains("levels") && _resetSeasons.Count > 0) ? _resetSeasons.Order().ToArray() : null);
		string what = string.Join(", ", from p in ResetParts
			where picked.Contains(p.Id)
			select p.Title);
		try
		{
			HttpClient profileHost = ProfileHost;
			string resetUrl = ResetUrl;
			IEnumerable<string> parts;
			if (!everything)
			{
				IEnumerable<string> enumerable = picked;
				parts = enumerable;
			}
			else
			{
				parts = picked.Append("creative");
			}
			using HttpResponseMessage httpResponseMessage = await profileHost.PostAsJsonAsync(resetUrl, new
			{
				slot = slot,
				id = text,
				parts = parts,
				seasons = seasons
			});
			httpResponseMessage.EnsureSuccessStatusCode();
			if (picked.Contains("skins") || picked.Contains("levels"))
			{
				_settings.UnlockAll = false;
				UnlockToggle.IsChecked = false;
				BackendService.Configure(unlockAll: false, _settings.FullLockerKeepLevel);
			}
			if (picked.Contains("skins"))
			{
				Settings settings = _settings;
				bool defaultSkins = (_settings.StwHeroesInLocker = false);
				settings.DefaultSkins = defaultSkins;
				DefaultSkinsToggle.IsChecked = false;
				LoadStwHeroesAsync();
			}
			if (picked.Contains("stw"))
			{
				_settings.TesterFounders.Remove(TesterFoundersMark);
			}
			if (everything)
			{
				_settings.PlaySeconds.Remove(slot);
			}
			_settings.Save();
			_backedUp.Remove(slot);
			Log.Write($"Reset for {name}: {what}{((seasons == null) ? "" : (" (seasons " + string.Join(", ", seasons) + ")"))}");
			_resetRunning = false;
			ShowResetDone(name, what);
			RefreshPlayerCardAsync();
			BackupProfileAsync();
		}
		catch (Exception ex)
		{
			Log.Write("Reset: " + ex.Message);
			_resetRunning = false;
			CloseResetWarning();
			ShowToast("Could not finish the reset. Check the launcher log.");
			LoadResetPreviewAsync();
		}
	}

	private void ShowResetDone(string name, string what)
	{
		_resetPicked.Clear();
		_resetSeasons.Clear();
		_resetEverything = false;
		_resetPreview = null;
		if (PageReset.IsVisible)
		{
			ResetHost.Children.Clear();
			Ellipse element = new Ellipse
			{
				Width = 96.0,
				Height = 96.0,
				Stroke = new SolidColorBrush(Color.FromRgb(75, 227, 138)),
				StrokeThickness = 5.0
			};
			System.Windows.Shapes.Path element2 = new System.Windows.Shapes.Path
			{
				Data = Geometry.Parse("M4,12 L9.5,17.5 L20,6.5"),
				Stroke = new SolidColorBrush(Color.FromRgb(75, 227, 138)),
				StrokeThickness = 6.0,
				Width = 46.0,
				Height = 36.0,
				Stretch = Stretch.Uniform,
				StrokeStartLineCap = PenLineCap.Round,
				StrokeEndLineCap = PenLineCap.Round,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			Grid grid = new Grid
			{
				Width = 96.0,
				Height = 96.0,
				HorizontalAlignment = HorizontalAlignment.Center,
				RenderTransformOrigin = new Point(0.5, 0.5)
			};
			grid.Children.Add(element);
			grid.Children.Add(element2);
			StackPanel stackPanel = new StackPanel
			{
				Width = 520.0,
				VerticalAlignment = VerticalAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Center
			};
			stackPanel.Children.Add(grid);
			stackPanel.Children.Add(new TextBlock
			{
				Text = "FRESH START",
				FontFamily = (FontFamily)FindResource("DisplayFont"),
				FontWeight = (FontWeight)FindResource("TitleWeight"),
				FontSize = 34.0,
				Foreground = Brushes.White,
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0.0, 16.0, 0.0, 6.0)
			});
			TextBlock textBlock = ResetText(name + " starts over: " + what + ". Everything else is as you left it.", 14.5, Ink(224, Colors.White));
			textBlock.TextAlignment = TextAlignment.Center;
			stackPanel.Children.Add(textBlock);
			Border border = ResetButton("Back to Home", Color.FromRgb(42, 47, 68), () =>
			{
				NavHome.IsChecked = true;
			});
			border.HorizontalAlignment = HorizontalAlignment.Center;
			border.Margin = new Thickness(0.0, 20.0, 0.0, 0.0);
			stackPanel.Children.Add(border);
			ResetHost.Children.Add(stackPanel);
			if (!_settings.ReducedMotion)
			{
				ScaleTransform scaleTransform = (ScaleTransform)(grid.RenderTransform = new ScaleTransform());
				DoubleAnimation animation = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(560L))
				{
					EasingFunction = new BackEase
					{
						Amplitude = 0.8,
						EasingMode = EasingMode.EaseOut
					}
				};
				scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
				scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
				stackPanel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(300L)));
			}
		}
	}

	private void OnSettingsTab(object sender, RoutedEventArgs e)
	{
		if (SettingsProfileSection != null)
		{
			SettingsProfileSection.Visibility = ((sender != SettingsProfileTab) ? Visibility.Collapsed : Visibility.Visible);
			SettingsThemeSection.Visibility = ((sender != SettingsThemeTab) ? Visibility.Collapsed : Visibility.Visible);
			SettingsGameSection.Visibility = ((sender != SettingsGameTab) ? Visibility.Collapsed : Visibility.Visible);
			SettingsLauncherSection.Visibility = ((sender != SettingsLauncherTab) ? Visibility.Collapsed : Visibility.Visible);
			SettingsTesterSection.Visibility = ((sender != SettingsTesterTab || !MenuAllowed) ? Visibility.Collapsed : Visibility.Visible);
			if (sender == SettingsTesterTab)
			{
				BuildTesterRows();
			}
			UpdateClassicTab();
			SettingsScroll.ScrollToVerticalOffset(0.0);
		}
	}

	private void UpdateCrosshairPreview()
	{
		SolidColorBrush brush;
		if (CrosshairPreview != null)
		{
			CrosshairPreview.Children.Clear();
			brush = new SolidColorBrush(ThemeService.Parse(_settings.CrosshairColor, Color.FromRgb(75, 227, 138)));
			int num = Math.Max(2, _settings.CrosshairSize);
			int num2 = Math.Max(0, _settings.CrosshairGap);
			Arm(65.0 - (double)num2 - (double)num, 63.5, num, 3.0);
			Arm(65.0 + (double)num2, 63.5, num, 3.0);
			Arm(63.5, 65.0 - (double)num2 - (double)num, 3.0, num);
			Arm(63.5, 65.0 + (double)num2, 3.0, num);
			if (_settings.CrosshairDot)
			{
				Ellipse element = new Ellipse
				{
					Width = 4.0,
					Height = 4.0,
					Fill = brush
				};
				Canvas.SetLeft(element, 63.0);
				Canvas.SetTop(element, 63.0);
				CrosshairPreview.Children.Add(element);
			}
			CrosshairPreview.Opacity = (_settings.CrosshairEnabled ? 1.0 : 0.4);
		}
		void Arm(double left, double top, double w, double h)
		{
			Rectangle element2 = new Rectangle
			{
				Width = w,
				Height = h,
				Fill = brush,
				RadiusX = 1.0,
				RadiusY = 1.0
			};
			Canvas.SetLeft(element2, left);
			Canvas.SetTop(element2, top);
			CrosshairPreview.Children.Add(element2);
		}
	}

	private void OnCrosshairPreset(object sender, RoutedEventArgs e)
	{
		if (sender is Button { Tag: string tag })
		{
			var (text, num, num2, flag) = tag switch
			{
				"dot" => ("#FFFFFF", 4, 1, true), 
				"thin" => ("#00E5FF", 6, 3, false), 
				"wide" => ("#FF3B5C", 16, 7, false), 
				"tactical" => ("#FFC93C", 12, 4, true), 
				_ => ("#4BE38A", 10, 5, false), 
			};
			_settings.CrosshairColor = text;
			_settings.CrosshairSize = num;
			_settings.CrosshairGap = num2;
			_settings.CrosshairDot = flag;
			_settings.CrosshairEnabled = true;
			_settings.Save();
			_loadingSettings = true;
			CrosshairHexBox.Text = text;
			CrosshairSizeSlider.Value = num;
			CrosshairGapSlider.Value = num2;
			CrosshairDotToggle.IsChecked = flag;
			CrosshairToggle.IsChecked = true;
			_loadingSettings = false;
			UpdateCrosshair();
		}
	}

	private static Color RouletteColor(int number)
	{
		if (number != 0)
		{
			if (!RouletteTable.IsRed(number))
			{
				return RouletteBlack;
			}
			return RouletteRed;
		}
		return RouletteGreen;
	}

	private static Color ChipColor(int amount)
	{
		if (amount < 5000)
		{
			if (amount < 1000)
			{
				if (amount < 500)
				{
					if (amount < 100)
					{
						return Color.FromRgb(124, 134, 152);
					}
					return Color.FromRgb(47, 168, 107);
				}
				return Color.FromRgb(47, 134, 232);
			}
			return Color.FromRgb(180, 92, 245);
		}
		return Color.FromRgb(242, 154, 56);
	}

	private static string ChipText(int amount)
	{
		if (amount < 1000000)
		{
			if (amount < 1000)
			{
				return amount.ToString();
			}
			return $"{Math.Floor((double)amount / 100.0) / 10.0:0.#}K";
		}
		return $"{(double)amount / 1000000.0:0.#}M";
	}

	private UIElement RouletteGame(ShopClient.GameState state)
	{
		_wheelFace = null;
		if (!state.RouletteChips.Contains(_chip))
		{
			_chip = state.RouletteChips[0];
		}
		StackPanel stackPanel = new StackPanel();
		Viewbox wheelView = new Viewbox
		{
			Child = RouletteWheel(),
			Stretch = Stretch.Uniform
		};
		Border wheel = GamblePanel(wheelView);
		StackPanel side = new StackPanel();
		StackPanel chips = new StackPanel();
		StackPanel recent = new StackPanel();
		_gambleSay = Words("Put your chips on the table.", 19.0, FontWeights.Bold);
		_gambleSay.TextWrapping = TextWrapping.Wrap;
		_gambleSay.MinHeight = 50.0;
		side.Children.Add(_gambleSay);
		chips.Children.Add(Muted("CHIP", new Thickness(0.0, 4.0, 0.0, 8.0)));
		_chipRow = new WrapPanel();
		chips.Children.Add(_chipRow);
		_rouletteTools = new WrapPanel
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 4.0)
		};
		chips.Children.Add(_rouletteTools);
		_gambleGo = GambleButton("Spin", SpinRouletteAsync);
		Button go = _gambleGo;
		recent.Children.Add(Muted("LAST NUMBERS", new Thickness(0.0, 4.0, 0.0, 8.0)));
		_rouletteRecent = new WrapPanel
		{
			MinHeight = 30.0
		};
		recent.Children.Add(_rouletteRecent);
		StackPanel stackPanel2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Children = { (UIElement)new Viewbox
			{
				Child = RouletteFelt(),
				Stretch = Stretch.Uniform
			} }
		};
		_rouletteHint = Muted("", new Thickness(0.0, 14.0, 0.0, 0.0));
		stackPanel2.Children.Add(_rouletteHint);
		Border felt = GamblePanel(stackPanel2);
		Grid room = new Grid();
		stackPanel.Children.Add(room);
		bool? spread = null;
		_gambleFit = (double wide, double tall) =>
		{
			bool flag = wide >= 1240.0;
			wheelView.MaxHeight = (flag ? Math.Clamp(tall - 510.0, 330.0, 520.0) : 330.0);
			wheelView.Width = (flag ? double.NaN : 330.0);
			if (spread != flag)
			{
				spread = flag;
				FrameworkElement[] array = new FrameworkElement[6] { side, chips, recent, go, wheel, felt };
				foreach (FrameworkElement frameworkElement in array)
				{
					if (frameworkElement.Parent is Panel panel)
					{
						panel.Children.Remove(frameworkElement);
					}
					else if (frameworkElement.Parent is Border border)
					{
						border.Child = null;
					}
				}
				room.Children.Clear();
				room.ColumnDefinitions.Clear();
				room.RowDefinitions.Clear();
				for (int j = 0; j < 2; j++)
				{
					room.RowDefinitions.Add(new RowDefinition
					{
						Height = GridLength.Auto
					});
				}
				room.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = GridLength.Auto
				});
				room.ColumnDefinitions.Add(new ColumnDefinition());
				wheel.Margin = new Thickness(0.0, 0.0, 16.0, 16.0);
				felt.Margin = new Thickness(0.0, 0.0, 0.0, flag ? 16 : 0);
				Border border2;
				UIElement[] array3;
				if (flag)
				{
					Grid grid = new Grid();
					double[] array2 = new double[3] { 1.0, 1.5, 1.0 };
					foreach (double value in array2)
					{
						grid.ColumnDefinitions.Add(new ColumnDefinition
						{
							Width = new GridLength(value, GridUnitType.Star)
						});
					}
					StackPanel stackPanel3 = new StackPanel
					{
						Children = 
						{
							(UIElement)side,
							(UIElement)go
						}
					};
					chips.Margin = new Thickness(32.0, 0.0, 32.0, 0.0);
					Grid.SetColumn(chips, 1);
					Grid.SetColumn(recent, 2);
					array3 = new UIElement[3] { stackPanel3, chips, recent };
					foreach (UIElement element in array3)
					{
						grid.Children.Add(element);
					}
					border2 = GamblePanel(grid);
					Grid.SetRow(border2, 1);
					Grid.SetColumnSpan(border2, 2);
					Grid.SetRow(felt, 0);
					Grid.SetColumn(felt, 1);
					Grid.SetColumnSpan(felt, 1);
				}
				else
				{
					chips.Margin = new Thickness(0.0);
					recent.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
					border2 = GamblePanel(new StackPanel
					{
						VerticalAlignment = VerticalAlignment.Center,
						Children = 
						{
							(UIElement)side,
							(UIElement)chips,
							(UIElement)go,
							(UIElement)recent
						}
					}, new Thickness(0.0, 0.0, 0.0, 16.0));
					Grid.SetColumn(border2, 1);
					Grid.SetRow(felt, 1);
					Grid.SetColumn(felt, 0);
					Grid.SetColumnSpan(felt, 2);
				}
				if (flag)
				{
					recent.Margin = new Thickness(0.0);
				}
				array3 = new UIElement[3] { wheel, border2, felt };
				foreach (UIElement element2 in array3)
				{
					room.Children.Add(element2);
				}
			}
		};
		_gambleFit(1120.0, 900.0);
		stackPanel.Children.Add(Muted("Click to put a chip down, right-click to take that bet back. Click a line or a corner to bet on every number it touches. One zero, so on average 2.7% of what you bet is lost.", new Thickness(2.0, 12.0, 0.0, 0.0)));
		ShowRoulette();
		HintRoulette(null);
		return stackPanel;
	}

	private static Point OnRoulette(double degrees, double radius)
	{
		return new Point(165.0 + Math.Sin(degrees * Math.PI / 180.0) * radius, 165.0 - Math.Cos(degrees * Math.PI / 180.0) * radius);
	}

	private static Ellipse Disc(double radius, Brush fill, Brush? stroke = null, double thickness = 0.0)
	{
		Ellipse ellipse = new Ellipse
		{
			Width = radius * 2.0,
			Height = radius * 2.0,
			Fill = fill,
			Stroke = stroke,
			StrokeThickness = thickness
		};
		Canvas.SetLeft(ellipse, 165.0 - radius);
		Canvas.SetTop(ellipse, 165.0 - radius);
		return ellipse;
	}

	private FrameworkElement RouletteWheel()
	{
		Canvas canvas = new Canvas
		{
			Width = 330.0,
			Height = 330.0
		};
		Ellipse ellipse = Disc(163.0, new RadialGradientBrush
		{
			GradientStops = 
			{
				new GradientStop(Color.FromRgb(21, 22, 29), 0.8),
				new GradientStop(Color.FromRgb(51, 54, 69), 0.93),
				new GradientStop(Color.FromRgb(27, 29, 38), 1.0)
			}
		}, null, 4.0);
		ellipse.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
		canvas.Children.Add(ellipse);
		Canvas canvas2 = new Canvas
		{
			Width = 330.0,
			Height = 330.0,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = _rouletteTurn
		};
		Canvas canvas3 = canvas2;
		_rouletteWheel = canvas2;
		Canvas canvas4 = canvas3;
		for (int i = 0; i < 37; i++)
		{
			int number = RouletteTable.Wheel[i];
			double degrees = ((double)i - 0.5) * 9.72972972972973;
			double degrees2 = ((double)i + 0.5) * 9.72972972972973;
			StreamGeometry streamGeometry = new StreamGeometry();
			using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
			{
				streamGeometryContext.BeginFigure(OnRoulette(degrees, 139.0), isFilled: true, isClosed: true);
				streamGeometryContext.ArcTo(OnRoulette(degrees2, 139.0), new Size(139.0, 139.0), 0.0, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
				streamGeometryContext.LineTo(OnRoulette(degrees2, 77.0), isStroked: true, isSmoothJoin: false);
				streamGeometryContext.ArcTo(OnRoulette(degrees, 77.0), new Size(77.0, 77.0), 0.0, isLargeArc: false, SweepDirection.Counterclockwise, isStroked: true, isSmoothJoin: false);
			}
			streamGeometry.Freeze();
			canvas4.Children.Add(new System.Windows.Shapes.Path
			{
				Data = streamGeometry,
				Fill = new SolidColorBrush(RouletteColor(number)),
				Stroke = Ink(60, Colors.White),
				StrokeThickness = 1.0
			});
			TextBlock element = new TextBlock
			{
				Text = number.ToString(),
				Width = 26.0,
				FontSize = 12.0,
				FontWeight = FontWeights.Bold,
				Foreground = Brushes.White,
				TextAlignment = TextAlignment.Center,
				RenderTransformOrigin = new Point(0.5, 0.5),
				RenderTransform = new RotateTransform((double)i * 9.72972972972973)
			};
			Point point = OnRoulette((double)i * 9.72972972972973, 125.0);
			Canvas.SetLeft(element, point.X - 13.0);
			Canvas.SetTop(element, point.Y - 8.0);
			canvas4.Children.Add(element);
		}
		canvas4.Children.Add(Disc(112.0, Brushes.Transparent, Ink(70, Colors.White), 1.0));
		canvas4.Children.Add(Disc(77.0, new RadialGradientBrush(Color.FromRgb(58, 62, 80), Color.FromRgb(23, 24, 32)), Ink(90, Colors.White), 1.5));
		for (int j = 0; j < 4; j++)
		{
			Point point2 = OnRoulette(j * 90 + 45, 46.0);
			Line line = new Line
			{
				X1 = 165.0,
				Y1 = 165.0,
				X2 = point2.X,
				Y2 = point2.Y,
				StrokeThickness = 5.0,
				StrokeStartLineCap = PenLineCap.Round,
				StrokeEndLineCap = PenLineCap.Round
			};
			line.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
			canvas4.Children.Add(line);
		}
		Ellipse ellipse2 = Disc(17.0, Brushes.Black, null, 4.0);
		ellipse2.SetResourceReference(Shape.FillProperty, "InkBrush");
		ellipse2.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
		canvas4.Children.Add(ellipse2);
		Ellipse element2 = new Ellipse
		{
			Width = 13.0,
			Height = 13.0,
			Fill = new RadialGradientBrush(Colors.White, Color.FromRgb(185, 192, 204))
			{
				GradientOrigin = new Point(0.35, 0.3)
			},
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = _ballOut,
			Effect = new DropShadowEffect
			{
				BlurRadius = 5.0,
				ShadowDepth = 1.0,
				Opacity = 0.7
			}
		};
		Canvas.SetLeft(element2, 158.5);
		Canvas.SetTop(element2, 158.5);
		Canvas canvas5 = new Canvas
		{
			Width = 330.0,
			Height = 330.0,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = _ballTurn,
			Visibility = ((_rouletteNumbers.Count == 0) ? Visibility.Hidden : Visibility.Visible)
		};
		canvas5.Children.Add(element2);
		canvas4.Children.Add(canvas5);
		_rouletteBall = canvas5;
		canvas.Children.Add(canvas4);
		return canvas;
	}

	private Border FeltCell(double x, double y, double width, double height, string text, Color? color, string key, double size = 18.0)
	{
		TextBlock textBlock = new TextBlock
		{
			Text = text,
			FontSize = size,
			FontWeight = FontWeights.Bold,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Border border = new Border
		{
			Width = width - 4.0,
			Height = height - 4.0,
			CornerRadius = new CornerRadius(7.0),
			BorderThickness = new Thickness(1.5),
			Child = textBlock,
			Focusable = true,
			FocusVisualStyle = null,
			Tag = key
		};
		if (color.HasValue)
		{
			Color valueOrDefault = color.GetValueOrDefault();
			border.Background = new SolidColorBrush(valueOrDefault);
			textBlock.Foreground = Brushes.White;
		}
		else
		{
			border.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "PaperBrush");
		}
		AutomationProperties.SetName(border, $"{RouletteTable.NameOf(key)}, pays {RouletteTable.PaysTo1(key)} to 1");
		border.KeyDown += (object _, KeyEventArgs e) =>
		{
			Key key2 = e.Key;
			if ((key2 == Key.Return || key2 == Key.Space) ? true : false)
			{
				PlaceChip(key);
				e.Handled = true;
			}
			else
			{
				key2 = e.Key;
				if ((key2 == Key.Back || key2 == Key.Delete) ? true : false)
				{
					TakeChips(key);
					e.Handled = true;
				}
			}
		};
		border.GotKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			HintRoulette(key);
		};
		border.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			HintRoulette(null);
		};
		Canvas.SetLeft(border, x + 2.0);
		Canvas.SetTop(border, y + 2.0);
		_rouletteFelt.Children.Add(border);
		return border;
	}

	private FrameworkElement RouletteFelt()
	{
		Canvas canvas = new Canvas
		{
			Width = 868.0,
			Height = 254.0,
			Background = Brushes.Transparent,
			Cursor = Cursors.Hand
		};
		Canvas canvas2 = canvas;
		_rouletteFelt = canvas;
		Canvas felt = canvas2;
		_rouletteCells.Clear();
		_rouletteCells[0] = FeltCell(0.0, 0.0, 62.0, 162.0, "0", RouletteGreen, "0", 22.0);
		for (int i = 0; i < 12; i++)
		{
			for (int j = 0; j < 3; j++)
			{
				int num = RouletteTable.NumberAt(i, j);
				_rouletteCells[num] = FeltCell(62.0 * (double)(i + 1), 54.0 * (double)j, 62.0, 54.0, num.ToString(), RouletteColor(num), num.ToString());
			}
		}
		for (int k = 0; k < 3; k++)
		{
			FeltCell(806.0, 54.0 * (double)k, 62.0, 54.0, "2 to 1", null, $"column{3 - k}", 13.0);
		}
		for (int l = 0; l < 3; l++)
		{
			FeltCell(62.0 * (double)(1 + l * 4), 162.0, 248.0, 46.0, (new string[3] { "1st 12", "2nd 12", "3rd 12" })[l], null, RouletteTable.Dozens[l], 15.0);
		}
		for (int m = 0; m < 6; m++)
		{
			string text = RouletteTable.Evens[m];
			double x = 62.0 * (double)(1 + m * 2);
			string text2 = (new string[6] { "1 to 18", "Even", "Red", "Black", "Odd", "19 to 36" })[m];
			Color? color;
			if (text == "red")
			{
				color = RouletteRed;
			}
			else
			{
				color = ((text == "black") ? new Color?(RouletteBlack) : ((Color?)null));
			}
			FeltCell(x, 208.0, 124.0, 46.0, text2, color, text, 15.0);
		}
		_rouletteChips = new Canvas
		{
			Width = 868.0,
			Height = 254.0,
			IsHitTestVisible = false
		};
		felt.Children.Add(_rouletteChips);
		string over = null;
		felt.MouseMove += (object _, MouseEventArgs e) =>
		{
			string text3 = At(e);
			if (text3 != over)
			{
				HintRoulette(over = text3);
			}
		};
		felt.MouseLeave += (object _, MouseEventArgs _) =>
		{
			over = null;
			HintRoulette(null);
		};
		felt.MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			string text3 = At(e);
			if (text3 != null)
			{
				PlaceChip(text3);
			}
			e.Handled = true;
		};
		felt.MouseRightButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			string text3 = At(e);
			if (text3 != null)
			{
				TakeChips(text3);
			}
			e.Handled = true;
		};
		return felt;
		string? At(MouseEventArgs e)
		{
			Point position = e.GetPosition(felt);
			return RouletteTable.BetAt(position.X, position.Y);
		}
	}

	private void HintRoulette(string? key)
	{
		if (_rouletteHint == null)
		{
			return;
		}
		int[] array = ((key == null) ? Array.Empty<int>() : RouletteTable.Covers(key));
		foreach (var (num2, border2) in _rouletteCells)
		{
			bool flag = array.Contains(num2);
			border2.Opacity = (((key == null) | flag) ? 1.0 : 0.55);
			if (flag)
			{
				border2.BorderBrush = Brushes.White;
			}
			else if (num2 == _rouletteHit)
			{
				border2.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
			}
			else
			{
				border2.BorderBrush = Brushes.Transparent;
			}
			border2.BorderThickness = new Thickness((num2 == _rouletteHit && !flag) ? 3.0 : 1.5);
		}
		if (key == null)
		{
			_rouletteHint.Text = "Point at the table to see what a bet pays.";
			return;
		}
		int num3 = _rouletteBets.Where(((string On, int Amount) bet) => bet.On == key).Sum(((string On, int Amount) bet) => bet.Amount);
		WithBucks(_rouletteHint, $"{RouletteTable.NameOf(key)}: pays {RouletteTable.PaysTo1(key)} to 1, wins {array.Length} time{((array.Length == 1) ? "" : "s")} in 37." + ((num3 > 0) ? (" You have ◈" + Bucks(num3) + " on it.") : ""));
	}

	private Grid Chip(int amount, double size)
	{
		Color color = ChipColor(amount);
		return new Grid
		{
			Width = size,
			Height = size,
			Children = 
			{
				(UIElement)new Ellipse
				{
					Fill = new SolidColorBrush(color),
					Stroke = Brushes.White,
					StrokeThickness = size * 0.11,
					StrokeDashArray = new DoubleCollection { 1.6, 1.25 }
				},
				(UIElement)new Ellipse
				{
					Margin = new Thickness(size * 0.17),
					Fill = new SolidColorBrush(Color.FromRgb((byte)((double)(int)color.R * 0.72), (byte)((double)(int)color.G * 0.72), (byte)((double)(int)color.B * 0.72))),
					Stroke = Ink(150, Colors.White),
					StrokeThickness = 1.0
				},
				(UIElement)new TextBlock
				{
					Text = ChipText(amount),
					FontSize = size * ((ChipText(amount).Length > 3) ? 0.24 : 0.3),
					FontWeight = FontWeights.Bold,
					Foreground = Brushes.White,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				}
			}
		};
	}

	private void ShowRoulette()
	{
		ShopClient.GameState gameState = _gameState;
		if ((object)gameState == null || _rouletteChips == null || _chipRow == null || _rouletteTools == null || _rouletteRecent == null || _gambleGo == null)
		{
			return;
		}
		_rouletteChips.Children.Clear();
		foreach (IGrouping<string, (string, int)> item3 in from bet in _rouletteBets
			group bet by bet.On)
		{
			(double X, double Y) tuple = RouletteTable.SpotOf(item3.Key);
			double item = tuple.X;
			double item2 = tuple.Y;
			Grid grid = Chip(item3.Sum(((string On, int Amount) bet) => bet.Amount), 34.0);
			grid.Effect = new DropShadowEffect
			{
				BlurRadius = 6.0,
				ShadowDepth = 2.0,
				Opacity = 0.55
			};
			Canvas.SetLeft(grid, item - 17.0);
			Canvas.SetTop(grid, item2 - 17.0);
			_rouletteChips.Children.Add(grid);
		}
		_chipRow.Children.Clear();
		int[] rouletteChips = gameState.RouletteChips;
		foreach (int amount in rouletteChips)
		{
			Button button = MakeButton("", (object _, RoutedEventArgs _) =>
			{
				if (!_gambleBusy)
				{
					_chip = amount;
					ShowRoulette();
				}
			});
			button.Content = Chip(amount, 46.0);
			button.Padding = new Thickness(5.0);
			button.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
			button.BorderThickness = new Thickness(2.0);
			button.SetResourceReference(Control.BorderBrushProperty, (amount == _chip) ? "AccentBrush" : "LineBrush");
			AutomationProperties.SetName(button, Bucks(amount) + " V-Bucks chip" + ((amount == _chip) ? ", selected" : ""));
			_chipRow.Children.Add(button);
		}
		_rouletteTools.Children.Clear();
		bool flag = _rouletteBets.Count > 0;
		Tool("Undo", flag, () =>
		{
			_rouletteBets.RemoveAt(_rouletteBets.Count - 1);
		});
		Tool("Clear", flag, _rouletteBets.Clear);
		Tool("Double", flag, () =>
		{
			PutBets(_rouletteBets.Concat(_rouletteBets).ToList());
		});
		Tool("Same again", !flag && _rouletteLast.Count > 0, () =>
		{
			PutBets(_rouletteLast.ToList());
		});
		_rouletteRecent.Children.Clear();
		if (_rouletteNumbers.Count == 0)
		{
			_rouletteRecent.Children.Add(Muted("None yet.", new Thickness(0.0, 5.0, 0.0, 0.0)));
		}
		foreach (int item4 in _rouletteNumbers.AsEnumerable().Reverse().Take(12))
		{
			bool flag2 = _rouletteRecent.Children.Count == 0;
			Border border = new Border
			{
				Width = 30.0,
				Height = 28.0,
				CornerRadius = new CornerRadius(7.0),
				Margin = new Thickness(0.0, 0.0, 5.0, 5.0),
				Background = new SolidColorBrush(RouletteColor(item4)),
				BorderThickness = new Thickness(2.0),
				BorderBrush = Brushes.Transparent,
				Child = new TextBlock
				{
					Text = item4.ToString(),
					FontSize = 13.0,
					FontWeight = FontWeights.Bold,
					Foreground = Brushes.White,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				}
			};
			if (flag2)
			{
				border.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
			}
			_rouletteRecent.Children.Add(border);
		}
		OnAccent(_gambleGo, flag ? ("Spin for ◈" + Bucks(RouletteTotal)) : "Spin");
		ShowGambleMoney();
		void Tool(string text, bool can, Action act)
		{
			Button button2 = GambleChoice(text, on: false, () =>
			{
				act();
				ShowRoulette();
				HintRoulette(null);
			});
			button2.IsEnabled = can && !_gambleBusy;
			_rouletteTools.Children.Add(button2);
		}
	}

	private void PutBets(List<(string On, int Amount)> bets)
	{
		if (((IEnumerable<(string, int)>)bets).Sum((Func<(string, int), long>)(((string On, int Amount) bet) => bet.Amount)) > _gambleVbucks - _pegsOwed)
		{
			_rouletteSaidOld = true;
			SayGamble("You don't have the V-Bucks for that.", "DangerBrush");
			return;
		}
		ShopClient.GameState state = _gameState;
		if ((object)state != null && (from bet in bets
			group bet by bet.On).Any((IGrouping<string, (string On, int Amount)> spot) => ((IEnumerable<(string, int)>)spot).Sum((Func<(string, int), long>)(((string On, int Amount) bet) => bet.Amount)) > state.RouletteMost))
		{
			_rouletteSaidOld = true;
			SayGamble("The most on one bet is ◈" + Bucks(state.RouletteMost) + ".", "DangerBrush");
			return;
		}
		_rouletteBets.Clear();
		_rouletteBets.AddRange(bets);
		_rouletteHit = null;
		if (_rouletteSaidOld)
		{
			_rouletteSaidOld = false;
			SayGamble("Add more chips, or spin.");
		}
		if (_settings.GambleSound)
		{
			GambleSounds.Peg();
		}
	}

	private void PlaceChip(string key)
	{
		if (!_gambleBusy)
		{
			List<(string, int)> rouletteBets = _rouletteBets;
			int num = 1 + rouletteBets.Count;
			List<(string, int)> list = new List<(string, int)>(num);
			CollectionsMarshal.SetCount(list, num);
			Span<(string, int)> span = CollectionsMarshal.AsSpan(list);
			int num2 = 0;
			Span<(string, int)> span2 = CollectionsMarshal.AsSpan(rouletteBets);
			span2.CopyTo(span.Slice(num2, span2.Length));
			num2 += span2.Length;
			span[num2] = (key, _chip);
			PutBets(list);
			ShowRoulette();
			HintRoulette(key);
		}
	}

	private void TakeChips(string key)
	{
		if (!_gambleBusy && _rouletteBets.RemoveAll(((string On, int Amount) bet) => bet.On == key) != 0)
		{
			ShowRoulette();
			HintRoulette(key);
		}
	}

	private async Task SpinRouletteAsync()
	{
		List<(string, int)> source = (from bet in _rouletteBets
			group bet by bet.On into spot
			select (On: spot.Key, Amount: spot.Sum(((string On, int Amount) bet) => bet.Amount))).ToList();
		SayGamble("No more bets...", "MutedBrush");
		_rouletteHit = null;
		ShowRoulette();
		HintRoulette(null);
		ShopClient.RouletteResult result;
		try
		{
			result = await _games.RouletteAsync(source.Select(((string On, int Amount) bet) => (On: bet.On, Amount: bet.Amount)));
		}
		catch
		{
			_gambleBusy = false;
			ShowRoulette();
			throw;
		}
		_gambleVbucks = result.Vbucks;
		_pegsOwed += result.Pays;
		ShowGambleMoney();
		try
		{
			await RollAsync(result.Number);
		}
		finally
		{
			_pegsOwed -= result.Pays;
		}
		_rouletteNumbers.Add(result.Number);
		_rouletteLast = _rouletteBets.ToList();
		_rouletteBets.Clear();
		_rouletteHit = result.Number;
		_gambleBusy = false;
		ShowRoulette();
		HintRoulette(null);
		string value = $"{result.Number} {((result.Number == 0) ? "green" : (RouletteTable.IsRed(result.Number) ? "red" : "black"))}";
		int num = result.Pays - result.Stake;
		MainWindow mainWindow = this;
		string text;
		if (num > 0)
		{
			text = $"{value}! You're up {"◈"}{Bucks(num)}.";
		}
		else if (num != 0)
		{
			text = ((result.Pays > 0) ? $"{value}. {"◈"}{Bucks(result.Pays)} back, {"◈"}{Bucks(-num)} lost." : $"{value}. {"◈"}{Bucks(result.Stake)} lost.");
		}
		else
		{
			text = $"{value}. Your {"◈"}{Bucks(result.Stake)} back.";
		}
		mainWindow.SayGamble(text, (num > 0) ? "GoodBrush" : "PaperBrush");
		_rouletteSaidOld = true;
		RefreshPlayerCardAsync();
	}

	private async Task RollAsync(int number)
	{
		double pocket = (double)Array.IndexOf(RouletteTable.Wheel, number) * 360.0 / 37.0;
		double num = _rouletteTurn.Angle % 360.0;
		double wheelTo = num + 576.0 + Random.Shared.NextDouble() * 360.0;
		if (_rouletteBall != null)
		{
			_rouletteBall.Visibility = Visibility.Visible;
		}
		DoubleAnimationUsingKeyFrames fall;
		if (!_settings.ReducedMotion)
		{
			Canvas rouletteWheel = _rouletteWheel;
			if (rouletteWheel != null && rouletteWheel.IsVisible)
			{
				_rouletteTurn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(num, wheelTo, TimeSpan.FromSeconds(6.85))
				{
					EasingFunction = new QuadraticEase
					{
						EasingMode = EasingMode.EaseOut
					}
				});
				DoubleAnimation doubleAnimation = new DoubleAnimation(pocket + 3240.0, pocket, TimeSpan.FromSeconds(4.85))
				{
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				};
				TaskCompletionSource rested = new TaskCompletionSource();
				doubleAnimation.Completed += (object? _, EventArgs _) =>
				{
					rested.TrySetResult();
				};
				fall = new DoubleAnimationUsingKeyFrames();
				fall.KeyFrames.Add(new DiscreteDoubleKeyFrame(-150.0, TimeSpan.Zero));
				fall.KeyFrames.Add(new LinearDoubleKeyFrame(-150.0, TimeSpan.FromSeconds(3.0999999999999996)));
				To(115.0, 3.55, EasingMode.EaseIn);
				To(131.0, 3.69, EasingMode.EaseOut);
				To(103.0, 3.83, EasingMode.EaseIn);
				To(117.0, 3.95, EasingMode.EaseOut);
				To(93.0, 4.06, EasingMode.EaseIn);
				To(103.0, 4.17, EasingMode.EaseOut);
				To(93.0, 4.27, EasingMode.EaseIn);
				To(97.0, 4.36, EasingMode.EaseOut);
				To(93.0, 4.45, EasingMode.EaseIn);
				if (_settings.GambleSound)
				{
					GambleSounds.Ball();
				}
				_ballOut.BeginAnimation(TranslateTransform.YProperty, fall);
				_ballTurn.BeginAnimation(RotateTransform.AngleProperty, doubleAnimation);
				await Task.WhenAny(rested.Task, Task.Delay(7000));
				_ballTurn.BeginAnimation(RotateTransform.AngleProperty, null);
				_ballTurn.Angle = pocket;
				_ballOut.BeginAnimation(TranslateTransform.YProperty, null);
				_ballOut.Y = -93.0;
				return;
			}
		}
		Rest();
		void Rest()
		{
			_rouletteTurn.BeginAnimation(RotateTransform.AngleProperty, null);
			_rouletteTurn.Angle = wheelTo % 360.0;
			_ballTurn.BeginAnimation(RotateTransform.AngleProperty, null);
			_ballTurn.Angle = pocket;
			_ballOut.BeginAnimation(TranslateTransform.YProperty, null);
			_ballOut.Y = -93.0;
		}
		void To(double radius, double at, EasingMode mode)
		{
			fall.KeyFrames.Add(new EasingDoubleKeyFrame(0.0 - radius, TimeSpan.FromSeconds(at), new QuadraticEase
			{
				EasingMode = mode
			}));
		}
	}

	private void HookSettingsUi()
	{
		if (_settingsUiHooked)
		{
			return;
		}
		_settingsUiHooked = true;
		FrameworkElement[] array = new FrameworkElement[5] { SettingsProfileSection, SettingsThemeSection, SettingsGameSection, SettingsLauncherSection, SettingsTesterSection };
		for (int i = 0; i < array.Length; i++)
		{
			foreach (FrameworkElement item in Rows(array[i]))
			{
				string name = AutomationProperties.GetName(item);
				string help = AutomationProperties.GetHelpText(item);
				if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(help))
				{
					continue;
				}
				item.MouseEnter += (object _, MouseEventArgs _) =>
				{
					ShowSettingsHelp(name, help);
				};
				item.IsKeyboardFocusWithinChanged += (object _, DependencyPropertyChangedEventArgs e) =>
				{
					object newValue = e.NewValue;
					if (newValue is bool && (bool)newValue)
					{
						ShowSettingsHelp(name, help);
					}
				};
			}
		}
		RadioButton[] array2 = new RadioButton[5] { SettingsProfileTab, SettingsThemeTab, SettingsGameTab, SettingsLauncherTab, SettingsTesterTab };
		foreach (RadioButton tab in array2)
		{
			tab.Checked += (object _, RoutedEventArgs _) =>
			{
				ShowSectionHelp(tab.Name);
			};
		}
		ShowSectionHelp("SettingsProfileTab");
		HookStepper(PlaylistPicker);
		HookStepper(GameModePicker);
		HookStepper(ChestPicker);
		HookStepper(FpsPicker);
	}

	private void ShowSectionHelp(string tab)
	{
		if (SectionHelp.TryGetValue(tab, out (string, string) value))
		{
			ShowSettingsHelp(value.Item1, value.Item2);
		}
	}

	private void ShowSettingsHelp(string title, string body)
	{
		SettingsHelpTitle.Text = title;
		SettingsHelpBody.Text = body;
	}

	private static IEnumerable<FrameworkElement> Rows(DependencyObject root)
	{
		foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
		{
			if (child is FrameworkElement frameworkElement && !string.IsNullOrEmpty(AutomationProperties.GetHelpText(frameworkElement)))
			{
				yield return frameworkElement;
			}
			foreach (FrameworkElement item in Rows(child))
			{
				yield return item;
			}
		}
	}

	private static void HookStepper(ComboBox combo)
	{
		bool wired = false;
		if (combo.IsLoaded)
		{
			Once();
			return;
		}
		combo.Loaded += (object _, RoutedEventArgs _) =>
		{
			Once();
		};
		void Once()
		{
			if (!wired)
			{
				wired = true;
				Wire();
			}
		}
		void Wire()
		{
			combo.ApplyTemplate();
			if (combo.Template?.FindName("PART_Prev", combo) is ButtonBase buttonBase)
			{
				buttonBase.Click += (object _, RoutedEventArgs _) =>
				{
					Step(combo, -1);
				};
			}
			if (combo.Template?.FindName("PART_Next", combo) is ButtonBase buttonBase2)
			{
				buttonBase2.Click += (object _, RoutedEventArgs _) =>
				{
					Step(combo, 1);
				};
			}
		}
	}

	private static void Step(ComboBox combo, int by)
	{
		int count = combo.Items.Count;
		if (count != 0)
		{
			int num = ((combo.SelectedIndex >= 0) ? combo.SelectedIndex : 0);
			combo.SelectedIndex = ((num + by) % count + count) % count;
		}
	}

	private void OnShellLoaded(object sender, RoutedEventArgs e)
	{
		if (_currentNav == null)
		{
			RadioButton[] array = new RadioButton[12]
			{
				NavHome, NavHostFriends, NavShop, NavGamble, NavVbucks, NavLibrary, NavLogs, NavCredits, NavSettings, NavCareer,
				NavPatchNotes, NavReset
			};
			for (int i = 0; i < array.Length; i++)
			{
				array[i].Checked += OnShellNav;
			}
			_currentNav = NavHome;
			UpdateHistoryButtons();
			DependencyPropertyDescriptor dependencyPropertyDescriptor = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
			dependencyPropertyDescriptor.AddValueChanged(PlayLabel, (object? _, EventArgs _) =>
			{
				UpdatePlayLabel();
			});
			dependencyPropertyDescriptor.AddValueChanged(BuildText, (object? _, EventArgs _) =>
			{
				UpdatePlayLabel();
			});
			dependencyPropertyDescriptor.AddValueChanged(CardSeasonShort, (object? _, EventArgs _) =>
			{
				UpdatePlayLabel();
			});
			UpdatePlayLabel();
			HookAccountShell();
			HookFriends();
			HookSettingsUi();
			StartResetNav();
			SetupClassicHome();
			SetupLook();
			SyncServerWindowEnv();
			ServerWindowToggle.Click += (object _, RoutedEventArgs _) =>
			{
				SyncServerWindowEnv();
			};
		}
	}

	private void OnNavMore(object sender, RoutedEventArgs e)
	{
		NavMore.IsChecked = false;
		ShowMoreTab();
		OpenLookMore(NavMore);
	}

	private void ShowMoreTab()
	{
		SideTabs.SetHolds(NavMore, holds: false);
		SideTabs.SetHolds(NavMore, new RadioButton[4] { NavPatchNotes, NavLogs, NavCredits, NavReset }.Any((RadioButton nav) => nav.IsChecked == true));
	}

	private void SyncServerWindowEnv()
	{
		Environment.SetEnvironmentVariable("RETILTED_SERVER_CONSOLE", null);
	}

	private void UpdatePlayLabel()
	{
		if (_settingPlayLabel)
		{
			return;
		}
		_settingPlayLabel = true;
		try
		{
			bool flag = BuildText.Text == "No build imported";
			bool flag2;
			switch (PlayLabel.Text)
			{
			case "LAUNCH":
			case "PLAY":
			case "NO BUILD FOUND":
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			if (flag2)
			{
				PlayLabel.Text = (flag ? "NO BUILD FOUND" : "PLAY");
			}
			if (flag)
			{
				CardSeasonShort.Text = "ADD A BUILD IN LIBRARY";
			}
			UpdateFirstMatch(!flag);
		}
		finally
		{
			_settingPlayLabel = false;
		}
	}

	private void OnShellNav(object sender, RoutedEventArgs e)
	{
		if (!(sender is RadioButton radioButton) || radioButton == _currentNav)
		{
			return;
		}
		if (!_historyMove)
		{
			if (_currentNav != null)
			{
				_back.Add(_currentNav);
			}
			_forward.Clear();
		}
		_currentNav = radioButton;
		PageScrim.Visibility = ((radioButton == NavHome) ? Visibility.Collapsed : Visibility.Visible);
		UpdateHistoryButtons();
	}

	private void OnNavBack(object sender, RoutedEventArgs e)
	{
		Move(_back, _forward);
	}

	private void OnNavForward(object sender, RoutedEventArgs e)
	{
		Move(_forward, _back);
	}

	private void Move(List<RadioButton> from, List<RadioButton> to)
	{
		if (from.Count == 0 || _currentNav == null)
		{
			return;
		}
		RadioButton radioButton = from[from.Count - 1];
		from.RemoveAt(from.Count - 1);
		to.Add(_currentNav);
		_historyMove = true;
		try
		{
			radioButton.IsChecked = true;
		}
		finally
		{
			_historyMove = false;
		}
	}

	private void UpdateHistoryButtons()
	{
		BackButton.IsEnabled = _back.Count > 0;
		ForwardButton.IsEnabled = _forward.Count > 0;
	}

	private void OnSearchChanged(object sender, TextChangedEventArgs e)
	{
		SearchHint.Visibility = ((SearchBox.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
		string text = SearchBox.Text.Trim();
		if (text.Length >= 2 && SearchBox.IsKeyboardFocused)
		{
			OpenPlayerSearch(text);
			SearchBox.Text = "";
		}
	}

	private void OnSearchKey(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Escape)
		{
			SearchBox.Text = "";
			Keyboard.ClearFocus();
		}
		else if (e.Key == Key.Return && SearchBox.Text.Trim().Length != 0)
		{
			OpenPlayerSearch(SearchBox.Text.Trim());
		}
	}

	private void UpdateFirstMatch(bool hasBuild)
	{
		BuildInfo buildInfo = (hasBuild ? _build : null);
		SeasonInfo seasonInfo = buildInfo?.Season;
		string playlist = _settings.Playlist;
		string text;
		if (playlist == "Playlist_DefaultDuo")
		{
			text = "Duos";
		}
		else
		{
			text = ((!(playlist == "Playlist_DefaultSquad")) ? "Solo" : "Squads");
		}
		string text2 = text;
		if (_lateGame)
		{
			text2 = "Late Game · " + text2;
		}
		(string, string, string)[] array = new (string, string, string)[5]
		{
			("Build", (buildInfo != null) ? ("RewyndFN " + buildInfo.Version) : "None yet", (buildInfo != null) ? "PaperBrush" : "MutedBrush"),
			("Season", seasonInfo?.Display.Replace("Chapter 1 · ", "").Replace("Chapter 2 · ", "C2 ") ?? "-", "PaperBrush"),
			("Mode", text2, "PaperBrush"),
			("Status", (buildInfo == null) ? "-" : (buildInfo.IsSupported ? "Ready to play" : "Menu only"), ((object)buildInfo != null && buildInfo.IsSupported) ? "GoodBrush" : "MutedBrush"),
			("Backend", (BackendService.Current == BackendService.State.Ready) ? "Online" : ((BackendService.Current == BackendService.State.Failed) ? "Offline" : "Starting"), (BackendService.Current == BackendService.State.Ready) ? "GoodBrush" : ((BackendService.Current == BackendService.State.Failed) ? "DangerBrush" : "MutedBrush"))
		};
		string text3 = string.Join("|", array.Select(((string Label, string Value, string Brush) r) => r.Value));
		if (text3 == _firstMatchKey)
		{
			return;
		}
		_firstMatchKey = text3;
		FirstMatchSteps.Children.Clear();
		for (int num = 0; num < array.Length; num++)
		{
			(string, string, string) tuple = array[num];
			string item = tuple.Item1;
			string item2 = tuple.Item2;
			string item3 = tuple.Item3;
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 10.0, 0.0, 10.0)
			};
			TextBlock textBlock = new TextBlock
			{
				Text = item,
				FontSize = 13.0
			};
			textBlock.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
			TextBlock textBlock2 = new TextBlock
			{
				Text = item2,
				FontSize = 13.5,
				FontWeight = FontWeights.SemiBold,
				HorizontalAlignment = HorizontalAlignment.Right,
				TextTrimming = TextTrimming.CharacterEllipsis
			};
			textBlock2.SetResourceReference(TextBlock.ForegroundProperty, item3);
			DockPanel.SetDock(textBlock, Dock.Left);
			dockPanel.Children.Add(textBlock);
			dockPanel.Children.Add(textBlock2);
			FirstMatchSteps.Children.Add(dockPanel);
			if (num < array.Length - 1)
			{
				Border border = new Border
				{
					Height = 1.0
				};
				border.SetResourceReference(Border.BackgroundProperty, "LineBrush");
				FirstMatchSteps.Children.Add(border);
			}
		}
	}

	private void OnShopSeason(object sender, SelectionChangedEventArgs args)
	{
		if (!_shopLoading && ShopSeason.SelectedIndex >= 0)
		{
			LoadShopAsync();
		}
	}

	private void OnShopRefresh(object sender, RoutedEventArgs e)
	{
		LoadShopAsync();
	}

	private async Task LoadShopAsync()
	{
		if (_shopLoading)
		{
			return;
		}
		_shopLoading = true;
		_shopDue = DateTime.UtcNow.AddMinutes(1.0);
		if (ShopSeason.Items.Count == 0)
		{
			ShopSeason.Items.Add("Current build");
			(string, int)[] shops = Shops;
			for (int i = 0; i < shops.Length; i++)
			{
				string item = shops[i].Item1;
				SeasonInfo seasonInfo = ReTilted.Launcher.Services.BuildDetector.GuessSeason(item);
				ShopSeason.Items.Add(seasonInfo?.Display + "  ·  " + item);
			}
			ShopSeason.SelectedIndex = 0;
		}
		ShopSeason.IsEnabled = false;
		ShowShopMessage("Loading the shop...");
		try
		{
			if (_build == null)
			{
				ShowShopMessage("Add a build in the Library to see its season's Item Shop.");
				return;
			}
			if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(30L))))
			{
				ShowShopMessage("The backend is still starting. Try again in a moment.");
				return;
			}
			string text = await AccountRename.SyncAsync(_settings, BackendService.Port);
			if (text != null)
			{
				ShowShopMessage(text);
				return;
			}
			int index = ShopSeason.SelectedIndex - 1;
			_shop = ((index < 0) ? PlayerApi.For(_settings.PlayerName) : PlayerApi.For(_settings.PlayerName, Shops[index].Version, Shops[index].Build));
			if (_shop == null)
			{
				ShowShopMessage("Sign in to see the shop.");
				return;
			}
			ShopState shopState = await _shop.LoadAsync(CancellationToken.None);
			string text2 = "";
			if (index < 0 && !shopState.Items.Any((ShopItem shopItem) =>
			{
				string section2 = shopItem.Section;
				return (section2 == "Featured" || section2 == "Daily") ? true : false;
			}))
			{
				_shop = PlayerApi.For(_settings.PlayerName, Shops[0].Version, Shops[0].Build);
				if (_shop != null)
				{
					shopState = await _shop.LoadAsync(CancellationToken.None);
					text2 = "RewyndFN " + _build.Version + " had no Item Shop, so this is Chapter 1 Season 2's.";
				}
			}
			_shopVbucks = shopState.Vbucks;
			CardVbucks.Text = $"{shopState.Vbucks:N0}";
			CardVbucks.Text = $"{shopState.Vbucks:N0}";
			DateTime utcNow = DateTime.UtcNow;
			_shopDue = utcNow.Date.AddHours(utcNow.Hour + 1);
			_shopRefreshes = shopState.Refreshes;
			TextBlock shopSub = ShopSub;
			string text3;
			if (text2.Length > 0)
			{
				text3 = text2;
			}
			else
			{
				text3 = ((index < 0) ? ((_build.Season?.Display ?? "Chapter 1") + " shop for RewyndFN " + _build.Version) : ShopSeason.SelectedItem.ToString());
			}
			shopSub.Text = text3;
			UpdateShopClock();
			if (_shopClock == null)
			{
				_shopClock = new DispatcherTimer
				{
					Interval = TimeSpan.FromSeconds(30L)
				};
				_shopClock.Tick += (object? _, EventArgs _) =>
				{
					UpdateShopClock();
				};
				_shopClock.Start();
			}
			(ShopItem, BitmapImage)[] source = await Task.WhenAll(shopState.Items.Select(async (ShopItem shopItem) =>
			{
				try
				{
					BitmapImage item5 = ((!string.IsNullOrWhiteSpace(shopItem.ImageUrl)) ? (await IconCache.GetAsync(shopItem.ImageUrl, 384)) : null);
					return (item: shopItem, Picture: item5);
				}
				catch
				{
					return ((ShopItem item, BitmapImage Picture))(item: shopItem, Picture: null);
				}
			}));
			List<(ShopItem, BitmapImage)> list = source.Where(((ShopItem item, BitmapImage Picture) entry) => entry.Picture != null).ToList();
			foreach (var item6 in source.Where(((ShopItem item, BitmapImage Picture) entry) => entry.Picture == null))
			{
				ShopItem item2 = item6.Item1;
				Log.Write($"shop: {item2.TemplateId} ({item2.Name}) has no picture, so it isn't shown");
			}
			ShopFeatured.Children.Clear();
			ShopDaily.Children.Clear();
			ShopExtras.Children.Clear();
			foreach (var item7 in list)
			{
				ShopItem item3 = item7.Item1;
				BitmapImage item4 = item7.Item2;
				string section = item3.Section;
				if (!(section == "Featured"))
				{
					if (section == "Daily")
					{
						ShopDaily.Children.Add(ShopTile(item3, item4, large: false));
					}
					else
					{
						ShopExtras.Children.Add(ShopTile(item3, item4, large: false));
					}
				}
				else
				{
					ShopFeatured.Children.Add(ShopTile(item3, item4, large: true));
				}
			}
			ShopFeaturedColumn.Visibility = ((ShopFeatured.Children.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
			ShopDailyColumn.Visibility = ((ShopDaily.Children.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
			ShopExtrasColumn.Visibility = ((ShopExtras.Children.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
			if (list.Count == 0)
			{
				ShowShopMessage("This season's shop has nothing on sale right now.");
				return;
			}
			ShopMessage.Visibility = Visibility.Collapsed;
			ShopBoard.Visibility = Visibility.Visible;
			UpdateShopScale();
			ShopScroll.ScrollToTop();
		}
		catch (Exception ex)
		{
			Log.Write($"shop: {ex}");
			ShowShopMessage("Couldn't load the shop: " + ex.Message);
		}
		finally
		{
			_shopLoading = false;
			ShopSeason.IsEnabled = true;
		}
	}

	private void OnShopScrollSized(object sender, SizeChangedEventArgs e)
	{
		UpdateShopScale();
	}

	private void OnShopDesignSized(object sender, SizeChangedEventArgs e)
	{
		UpdateShopScale();
	}

	private void UpdateShopScale()
	{
		double num = ShopScroll.ActualWidth - 14.0;
		double num2 = ShopScroll.ActualHeight - 30.0;
		if (!(num <= 0.0) && !(num2 <= 0.0))
		{
			double num3 = num / 1680.0;
			double actualHeight = ShopDesign.ActualHeight;
			double num4 = ((actualHeight > 1.0) ? Math.Clamp(num2 / actualHeight, num3 * 0.7, num3) : num3);
			ShopBoard.Width = Math.Floor(1680.0 * num4);
		}
	}

	private void ShowShopMessage(string text)
	{
		ShopMessage.Text = text;
		ShopMessage.Visibility = Visibility.Visible;
		ShopBoard.Visibility = Visibility.Collapsed;
	}

	private void UpdateShopClock()
	{
		DateTimeOffset dateTimeOffset = _shopRefreshes ?? new DateTimeOffset(DateTime.UtcNow.Date.AddDays(1.0), TimeSpan.Zero);
		if (dateTimeOffset <= DateTimeOffset.UtcNow)
		{
			dateTimeOffset = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(1.0), TimeSpan.Zero);
		}
		string text = Until(dateTimeOffset);
		ShopRefreshText.Text = "Refreshes in " + text;
		ShopFeaturedTimer.Text = text;
		ShopDailyTimer.Text = text;
	}

	private static string Until(DateTimeOffset at)
	{
		TimeSpan timeSpan = at - DateTimeOffset.UtcNow;
		if (timeSpan.TotalHours >= 1.0)
		{
			return $"{(int)timeSpan.TotalHours}h {timeSpan.Minutes}m";
		}
		return $"{Math.Max(1, timeSpan.Minutes)}m";
	}

	private static (Color Top, Color Bottom) RarityColors(string rarity)
	{
		switch (rarity.Substring(rarity.LastIndexOf(':') + 1).ToLowerInvariant())
		{
		case "ordinary":
		case "uncommon":
			return (Top: Color.FromRgb(105, 187, 30), Bottom: Color.FromRgb(23, 81, 23));
		case "rare":
		case "sturdy":
			return (Top: Color.FromRgb(44, 193, byte.MaxValue), Bottom: Color.FromRgb(20, 57, 119));
		case "epic":
		case "quality":
			return (Top: Color.FromRgb(195, 89, byte.MaxValue), Bottom: Color.FromRgb(75, 36, 131));
		case "fine":
		case "legendary":
			return (Top: Color.FromRgb(234, 141, 35), Bottom: Color.FromRgb(120, 55, 29));
		case "starwars":
		case "icon":
		case "marvel":
		case "dc":
			return (Top: Color.FromRgb(232, 90, 90), Bottom: Color.FromRgb(111, 30, 47));
		default:
			return (Top: Color.FromRgb(180, 180, 180), Bottom: Color.FromRgb(74, 74, 74));
		}
	}

	private static (Brush Back, Brush Border, Brush Title) TilePaint(string rarity)
	{
		string text;
		if (TileRarity.ContainsKey(rarity))
		{
			text = rarity;
		}
		else
		{
			bool flag;
			switch (rarity.ToLowerInvariant())
			{
			case "frozen":
			case "marvel":
			case "shadow":
			case "dark":
			case "icon":
			case "lava":
			case "dc":
			case "starwars":
			case "gaminglegends":
			case "slurp":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			text = (flag ? "Series" : "Rare");
		}
		string key = text;
		if (TileBrushes.TryGetValue(key, out (Brush, Brush, Brush) value))
		{
			return value;
		}
		string[] array = TileRarity[key];
		SolidColorBrush solidColorBrush = new SolidColorBrush(Hex(array[0]));
		solidColorBrush.Freeze();
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.0),
			EndPoint = new Point(0.0, 1.0)
		};
		linearGradientBrush.GradientStops.Add(new GradientStop(Colors.White, 0.0));
		linearGradientBrush.GradientStops.Add(new GradientStop(Colors.White, 0.42));
		linearGradientBrush.GradientStops.Add(new GradientStop(Mix(Hex(array[0]), Colors.White, 0.18), 1.0));
		linearGradientBrush.Freeze();
		(Brush, Brush, Brush) tuple = (TileBackground(array), solidColorBrush, linearGradientBrush);
		TileBrushes[key] = tuple;
		return tuple;
	}

	private static Color Hex(string hex)
	{
		return (Color)ColorConverter.ConvertFromString(hex);
	}

	private static Color Mix(Color a, Color b, double t)
	{
		return Color.FromRgb((byte)Math.Round((double)(int)a.R + (double)(b.R - a.R) * t), (byte)Math.Round((double)(int)a.G + (double)(b.G - a.G) * t), (byte)Math.Round((double)(int)a.B + (double)(b.B - a.B) * t));
	}

	private static Color Alpha(Color c, double a)
	{
		return Color.FromArgb((byte)Math.Round(Math.Clamp(a, 0.0, 1.0) * 255.0), c.R, c.G, c.B);
	}

	private static GeometryDrawing FillRect(Brush brush)
	{
		return new GeometryDrawing(brush, null, new RectangleGeometry(new Rect(0.0, 0.0, 1.0, 1.0)));
	}

	private static RadialGradientBrush Radial(Point center, double rx, double ry, params (Color Color, double Offset)[] stops)
	{
		RadialGradientBrush radialGradientBrush = new RadialGradientBrush
		{
			GradientOrigin = center,
			Center = center,
			RadiusX = rx,
			RadiusY = ry
		};
		for (int i = 0; i < stops.Length; i++)
		{
			var (color, offset) = stops[i];
			radialGradientBrush.GradientStops.Add(new GradientStop(color, offset));
		}
		return radialGradientBrush;
	}

	private static Brush TileBackground(string[] c)
	{
		Color c2 = Hex(c[0]);
		Color c3 = Hex(c[1]);
		Color color = Hex(c[2]);
		Color color2 = Hex(c[3]);
		Color color3 = Hex(c[4]);
		DrawingGroup drawingGroup = new DrawingGroup();
		drawingGroup.Children.Add(FillRect(new LinearGradientBrush
		{
			StartPoint = new Point(0.5, 0.0),
			EndPoint = new Point(0.5, 1.0),
			GradientStops = 
			{
				new GradientStop(color, 0.0),
				new GradientStop(color, 0.52),
				new GradientStop(color2, 0.78),
				new GradientStop(color3, 1.0)
			}
		}));
		drawingGroup.Children.Add(FillRect(Radial(new Point(0.62, 0.4), 0.88, 0.98, (Alpha(c3, 0.9), 0.0), (Alpha(c3, 0.42), 0.42), (Alpha(c3, 0.14), 0.72), (Alpha(c3, 0.0), 1.0))));
		drawingGroup.Children.Add(FillRect(Radial(new Point(0.6, 0.55), 0.56, 0.64, (Alpha(c2, 0.5), 0.0), (Alpha(c2, 0.2), 0.42), (Alpha(c2, 0.0), 1.0))));
		drawingGroup.Children.Add(FillRect(new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.06),
			EndPoint = new Point(0.86, 0.94),
			GradientStops = 
			{
				new GradientStop(Alpha(c3, 0.0), 0.0),
				new GradientStop(Alpha(c3, 0.28), 0.34),
				new GradientStop(Alpha(c3, 0.0), 0.62)
			}
		}));
		drawingGroup.Children.Add(FillRect(new LinearGradientBrush
		{
			StartPoint = new Point(1.0, 0.2),
			EndPoint = new Point(0.2, 0.9),
			GradientStops = 
			{
				new GradientStop(Alpha(c2, 0.0), 0.0),
				new GradientStop(Alpha(c2, 0.14), 0.42),
				new GradientStop(Alpha(c2, 0.0), 0.72)
			}
		}));
		drawingGroup.Children.Add(FillRect(new LinearGradientBrush
		{
			StartPoint = new Point(0.5, 0.0),
			EndPoint = new Point(0.5, 1.0),
			GradientStops = 
			{
				new GradientStop(Alpha(color3, 0.0), 0.5),
				new GradientStop(Alpha(color3, 0.8), 1.0)
			}
		}));
		DrawingBrush drawingBrush = new DrawingBrush(drawingGroup);
		drawingBrush.Stretch = Stretch.Fill;
		drawingBrush.Viewbox = new Rect(0.0, 0.0, 1.0, 1.0);
		drawingBrush.ViewboxUnits = BrushMappingMode.Absolute;
		drawingBrush.Freeze();
		return drawingBrush;
	}

	private static Brush Frozen(Brush brush)
	{
		brush.Freeze();
		return brush;
	}

	private FrameworkElement ShopTile(ShopItem item, BitmapImage picture, bool large)
	{
		(Brush Back, Brush Border, Brush Title) tuple = TilePaint(item.Rarity);
		Brush item2 = tuple.Back;
		Brush item3 = tuple.Border;
		Brush item4 = tuple.Title;
		double width = (large ? 384 : 256);
		double height = (large ? 600 : 288);
		double num = (large ? 64 : 48);
		FontFamily fontFamily = (FontFamily)PageShop.Resources["ShopBurbank"];
		FontFamily fontFamily2 = (FontFamily)PageShop.Resources["ShopNoto"];
		Grid grid = new Grid();
		Image image = new Image
		{
			Width = (large ? 520 : 243),
			Height = (large ? 520 : 243),
			Margin = new Thickness(0.0, large ? 16 : (-7), 0.0, 0.0),
			Stretch = Stretch.Uniform,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top,
			Source = picture
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		grid.Children.Add(image);
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = item.Name.ToUpperInvariant(),
			FontFamily = fontFamily,
			FontSize = (large ? 34 : 25),
			Foreground = item4,
			HorizontalAlignment = HorizontalAlignment.Center,
			TextAlignment = TextAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = item.Type,
			FontFamily = fontFamily2,
			FontSize = (large ? 19 : 17),
			Foreground = new SolidColorBrush(Color.FromArgb(179, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 1.0, 0.0, 0.0)
		});
		grid.Children.Add(new Border
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(0.0, 0.0, 0.0, num),
			Background = TileBand,
			Padding = (large ? new Thickness(10.0, 8.0, 10.0, 12.0) : new Thickness(8.0, 5.0, 8.0, 7.0)),
			Child = stackPanel
		});
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		if (item.Owned)
		{
			stackPanel2.Children.Add(new TextBlock
			{
				Text = "OWNED",
				FontFamily = fontFamily2,
				FontWeight = FontWeights.Bold,
				FontSize = (large ? 18 : 17),
				Foreground = new SolidColorBrush(Color.FromArgb(179, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
				VerticalAlignment = VerticalAlignment.Center
			});
			stackPanel2.Children.Add(new Image
			{
				Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Shop/check-green.png")),
				Width = (large ? 24 : 19),
				Height = (large ? 24 : 19),
				Margin = new Thickness(large ? 8 : 5, 0.0, 0.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			});
		}
		else
		{
			stackPanel2.Children.Add(new Image
			{
				Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Shop/vbuck.png")),
				Width = (large ? 40 : 28),
				Height = (large ? 40 : 28),
				VerticalAlignment = VerticalAlignment.Center
			});
			stackPanel2.Children.Add(new TextBlock
			{
				Text = item.Price.ToString("N0"),
				FontFamily = fontFamily2,
				FontWeight = FontWeights.Bold,
				FontSize = (large ? 32 : 26),
				Foreground = Brushes.White,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(large ? 8 : 6, 0.0, 0.0, 0.0)
			});
		}
		grid.Children.Add(new Border
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Height = num,
			Background = new SolidColorBrush(Color.FromRgb(0, 7, 36)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(26, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(0.0, 1.0, 0.0, 0.0),
			Child = stackPanel2
		});
		Border border = new Border
		{
			CornerRadius = new CornerRadius(2.0),
			BorderBrush = item3,
			BorderThickness = new Thickness(large ? 3.0 : 2.5),
			Background = item2,
			ClipToBounds = true,
			Child = grid,
			Cursor = (item.Owned ? null : Cursors.Hand)
		};
		AutomationProperties.SetName(border, item.Owned ? (item.Name + ": owned") : $"Buy {item.Name} for {item.Price:N0} V-Bucks");
		DropShadowEffect glow = new DropShadowEffect
		{
			Color = Colors.White,
			BlurRadius = 0.0,
			ShadowDepth = 0.0,
			Opacity = 0.85
		};
		border.Effect = glow;
		border.MouseEnter += (object _, MouseEventArgs _) =>
		{
			glow.BeginAnimation(DropShadowEffect.BlurRadiusProperty, new DoubleAnimation(18.0, TimeSpan.FromMilliseconds(140L)));
		};
		border.MouseLeave += (object _, MouseEventArgs _) =>
		{
			glow.BeginAnimation(DropShadowEffect.BlurRadiusProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(180L)));
		};
		if (!item.Owned)
		{
			border.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
			{
				BuyAsync(item);
			};
		}
		return new Grid
		{
			Width = width,
			Height = height,
			Margin = new Thickness(0.0, 0.0, 24.0, large ? 24 : 24),
			Children = { (UIElement)border }
		};
	}

	private static async Task LoadShopImageAsync(ShopItem item, Image target)
	{
		BitmapImage bitmapImage = await IconCache.GetAsync(item.ImageUrl, 384);
		if (bitmapImage == null)
		{
			Log.Write("shop image " + item.TemplateId + ": couldn't download " + item.ImageUrl);
			return;
		}
		target.Source = bitmapImage;
		target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(250L)));
	}

	private Task BuyAsync(ShopItem item)
	{
		if (_shop == null)
		{
			return Task.CompletedTask;
		}
		if (_shopVbucks < item.Price)
		{
			ShowToast($"You need {item.Price - _shopVbucks:N0} more V-Bucks. Earn them in matches: 50 a kill, 250 a win.");
			return Task.CompletedTask;
		}
		ShowPurchaseScreen(item);
		return Task.CompletedTask;
	}

	private async Task<string?> CompletePurchaseAsync(ShopItem item)
	{
		if (_shop == null)
		{
			return "The shop isn't ready.";
		}
		try
		{
			string text = await _shop.BuyAsync(item, CancellationToken.None);
			if (text != null)
			{
				return text;
			}
			Log.Write($"shop: bought {item.OfferId} for {item.Price}");
			return null;
		}
		catch (Exception ex)
		{
			return "The purchase failed: " + ex.Message;
		}
	}

	private void ShowStoreTabs()
	{
		string open;
		ContentControl host;
		if (NavGamble.IsChecked != true)
		{
			if (NavVbucks.IsChecked != true)
			{
				ContentControl shopTabs = ShopTabs;
				string sideShown = _sideShown;
				open = sideShown;
				host = shopTabs;
			}
			else
			{
				ContentControl shopTabs = VbucksTabs;
				open = "vbucks";
				host = shopTabs;
			}
		}
		else
		{
			ContentControl shopTabs = GambleTabs;
			open = "gamble";
			host = shopTabs;
		}
		WrapPanel row = new WrapPanel();
		Tab("Item Shop", "", () =>
		{
			Board("");
		});
		Tab("Kill Effects", "effects", () =>
		{
			Board("effects");
		});
		Tab("My Locker", "locker", () =>
		{
			Board("locker");
		});
		Tab("Gamble", "gamble", () =>
		{
			NavGamble.IsChecked = true;
		});
		if (NavVbucks.Visibility == Visibility.Visible)
		{
			Tab("Free V-Bucks", "vbucks", () =>
			{
				NavVbucks.IsChecked = true;
			});
		}
		host.Content = row;
		void Board(string which)
		{
			if (NavShop.IsChecked != true)
			{
				NavShop.IsChecked = true;
			}
			ShowShopSide(which);
		}
		void Tab(string text, string id, Action go)
		{
			RadioButton radioButton = new RadioButton
			{
				Content = text,
				IsChecked = (id == open),
				GroupName = "Store" + host.Name
			};
			radioButton.SetResourceReference(FrameworkElement.StyleProperty, "PageTab");
			AutomationProperties.SetName(radioButton, text);
			radioButton.Click += (object _, RoutedEventArgs _) =>
			{
				if (id != open)
				{
					go();
				}
			};
			row.Children.Add(radioButton);
		}
	}

	private void ShowShopSide(string which)
	{
		_sideShown = which;
		ShopSide.Visibility = ((which.Length <= 0) ? Visibility.Collapsed : Visibility.Visible);
		ShopScroll.Visibility = ((which.Length > 0) ? Visibility.Collapsed : Visibility.Visible);
		ShopBar.Visibility = ((which.Length > 0) ? Visibility.Collapsed : Visibility.Visible);
		ShowStoreTabs();
		StopEffectFilms();
		if (which.Length > 0)
		{
			LoadShopSideAsync();
		}
	}

	private void StopEffectFilms()
	{
		_effectClock.Stop();
		_effectFilms.Clear();
	}

	private void SideNote(string text)
	{
		ShopSideHost.Children.Clear();
		ShopSideHost.Children.Add(Muted(text, new Thickness(0.0, 30.0, 0.0, 0.0)));
	}

	private async Task LoadShopSideAsync()
	{
		int asked = ++_sideAsked;
		SideNote("Loading...");
		try
		{
			if (_settings.FriendAddress.Length > 0)
			{
				SideNote("You're on a friend's game. This is about your own account, so leave theirs on Host with Friends first.");
				return;
			}
			if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(30L))))
			{
				SideNote("The backend is still starting. Open this again in a moment.");
				return;
			}
			string text = await AccountRename.SyncAsync(_settings, BackendService.Port);
			if (text != null)
			{
				SideNote(text);
				return;
			}
			_side = PlayerApi.For(_settings.PlayerName);
			if (_side == null)
			{
				SideNote("Sign in first.");
			}
			else if (_sideShown == "effects")
			{
				ShopClient.EffectState state = await _side.EffectsAsync();
				if (asked == _sideAsked)
				{
					ShowEffects(state);
				}
			}
			else
			{
				ShopClient.LockerItem[] items = await _side.LockerAsync();
				if (asked == _sideAsked)
				{
					ShowLocker(items);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("shop side: " + ex.Message);
			if (asked == _sideAsked)
			{
				SideNote((ex is ShopException) ? ex.Message : "This couldn't be loaded. Try again in a moment.");
			}
		}
	}

	private async Task LoadKillEffectAsync()
	{
		if (_settings.FriendAddress.Length > 0)
		{
			return;
		}
		try
		{
			ShopClient shopClient = PlayerApi.For(_settings.PlayerName);
			if (shopClient != null)
			{
				_killEffect = (await shopClient.EffectsAsync()).On;
				SendKeyMods();
			}
		}
		catch (Exception ex)
		{
			Log.Write("kill effect: " + ex.Message);
		}
	}

	private void ShowEffects(ShopClient.EffectState state)
	{
		_killEffect = state.On;
		SendKeyMods();
		_shopVbucks = state.Vbucks;
		CardVbucks.Text = $"{state.Vbucks:N0}";
		StopEffectFilms();
		ShopSideHost.Children.Clear();
		ShopSideHost.Children.Add(Muted("Plays where someone you eliminate goes down, player or bot, in every season. Only you see it. Point at one to watch it."));
		UniformGrid grid = new UniformGrid
		{
			Margin = new Thickness(-7.0, 11.0, -7.0, 0.0)
		};
		List<Border> films = new List<Border>();
		ShopClient.KillEffect[] effects = state.Effects;
		foreach (ShopClient.KillEffect effect in effects)
		{
			grid.Children.Add(EffectCard(effect, state, films));
		}
		ShopSideHost.Children.Add(grid);
		grid.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			if (e.WidthChanged)
			{
				Fit();
			}
		};
		_effectFit = Fit;
		if (!_effectFits)
		{
			_effectFits = true;
			ShopSide.SizeChanged += (object _, SizeChangedEventArgs _) =>
			{
				if (_sideShown == "effects")
				{
					_effectFit?.Invoke();
				}
			};
		}
		_effectClock.Tick -= OnEffectFrame;
		_effectClock.Tick += OnEffectFrame;
		void Fit()
		{
			double wide = grid.ActualWidth;
			double actualHeight = ShopSide.ActualHeight;
			if (wide <= 0.0 || actualHeight <= 0.0 || films.Count == 0)
			{
				return;
			}
			int most = Math.Clamp((int)(wide / 236.0), 1, films.Count);
			int num = (from n in Enumerable.Range(1, most)
				where n == most || wide / (double)n <= 430.0
				orderby (n - films.Count % n) % n, n descending
				select n).First();
			grid.Columns = num;
			int num2 = (films.Count + num - 1) / num;
			double num3 = wide / (double)num - 14.0;
			double height = Math.Round(Math.Clamp((actualHeight - 60.0) / (double)num2 - 166.0, num3 * 0.56, num3 * 0.82));
			foreach (Border item in films)
			{
				item.Height = height;
			}
		}
	}

	private void OnEffectFrame(object? sender, EventArgs e)
	{
		for (int i = 0; i < _effectFilms.Count; i++)
		{
			(ImageBrush Brush, int Frame) tuple = _effectFilms[i];
			ImageBrush item = tuple.Brush;
			int item2 = tuple.Frame;
			item2 = (item2 + 1) % 64;
			ShowFrame(item, item2);
			_effectFilms[i] = (item, item2);
		}
	}

	private static void ShowFrame(ImageBrush brush, int frame)
	{
		brush.Viewbox = new Rect((double)(frame % 8) / 8.0, (double)(frame / 8) / 8.0, 0.125, 0.125);
	}

	private FrameworkElement EffectCard(ShopClient.KillEffect effect, ShopClient.EffectState state, List<Border> films)
	{
		(Color Top, Color Bottom) tuple = RarityColors(effect.Rarity);
		Color item = tuple.Top;
		Color item2 = tuple.Bottom;
		bool on = state.On == effect.Id;
		ImageBrush film = new ImageBrush(new BitmapImage(new Uri($"pack://application:,,,/Assets/killfx/{effect.Id}.jpg")))
		{
			Stretch = Stretch.UniformToFill
		};
		ShowFrame(film, 18);
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(Words(effect.Name, 17.0, FontWeights.Bold, null));
		stackPanel.Children.Add(Muted(effect.About));
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(14.0, 10.0, 14.0, 14.0)
		};
		string text;
		if (on)
		{
			text = "Take off";
		}
		else
		{
			text = (effect.Owned ? "Put on" : "");
		}
		Button button = MakeButton(text, async (object _, RoutedEventArgs _) =>
		{
			await UseEffectAsync(effect, on);
		});
		if (!effect.Owned)
		{
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			stackPanel2.Children.Add(new Image
			{
				Source = new BitmapImage(new Uri("pack://application:,,,/Assets/vbucks.png")),
				Width = 18.0,
				Height = 18.0,
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
			});
			stackPanel2.Children.Add(new TextBlock
			{
				Text = $"{effect.Price:N0}",
				VerticalAlignment = VerticalAlignment.Center,
				FontWeight = FontWeights.Bold
			});
			button.Content = stackPanel2;
			button.IsEnabled = state.Vbucks >= effect.Price;
		}
		button.HorizontalAlignment = HorizontalAlignment.Stretch;
		button.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		AutomationProperties.SetName(button, effect.Owned ? ((on ? "Take off" : "Put on") + " " + effect.Name) : $"Buy {effect.Name} for {effect.Price:N0} V-Bucks");
		DockPanel.SetDock(button, Dock.Bottom);
		dockPanel.Children.Add(button);
		dockPanel.Children.Add(stackPanel);
		DockPanel dockPanel2 = new DockPanel();
		TextBlock child = new TextBlock
		{
			Text = effect.Rarity.ToUpperInvariant(),
			FontSize = 11.5,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White
		};
		Border border = new Border
		{
			Height = 146.0,
			CornerRadius = new CornerRadius(10.0, 10.0, 0.0, 0.0),
			Background = film,
			Child = new Border
			{
				Child = child,
				Background = new SolidColorBrush(Color.FromArgb(176, 10, 14, 30)),
				BorderBrush = new SolidColorBrush(item),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(8.0),
				Padding = new Thickness(8.0, 3.0, 8.0, 4.0),
				Margin = new Thickness(10.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Top
			}
		};
		films.Add(border);
		Border element = new Border
		{
			Height = 3.0,
			Background = new LinearGradientBrush(item, item2, 0.0)
		};
		DockPanel.SetDock(border, Dock.Top);
		DockPanel.SetDock(element, Dock.Top);
		dockPanel2.Children.Add(border);
		dockPanel2.Children.Add(element);
		dockPanel2.Children.Add(dockPanel);
		Border card = new Border
		{
			Margin = new Thickness(7.0),
			CornerRadius = new CornerRadius(11.0),
			BorderThickness = new Thickness((!on) ? 1 : 2),
			Child = dockPanel2,
			Background = new SolidColorBrush(Color.FromArgb(217, 18, 21, 36)),
			BorderBrush = new SolidColorBrush(on ? item : Color.FromArgb(64, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		};
		card.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Play();
		};
		card.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Stop();
		};
		button.GotKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			Play();
		};
		button.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			if (!card.IsMouseOver)
			{
				Stop();
			}
		};
		return card;
		void Play()
		{
			if (_effectFilms.All(((ImageBrush Brush, int Frame) entry) => entry.Brush != film))
			{
				_effectFilms.Add((film, 0));
			}
			_effectClock.Start();
		}
		void Stop()
		{
			_effectFilms.RemoveAll(((ImageBrush Brush, int Frame) entry) => entry.Brush == film);
			ShowFrame(film, 18);
			if (_effectFilms.Count == 0)
			{
				_effectClock.Stop();
			}
		}
	}

	private async Task UseEffectAsync(ShopClient.KillEffect effect, bool on)
	{
		if (_sideBusy || _side == null || (!effect.Owned && !LauncherDialog.Ask(this, "Kill Effects", $"Buy {effect.Name} for {effect.Price:N0} V-Bucks?", "Buy")))
		{
			return;
		}
		_sideBusy = true;
		try
		{
			ShopClient.EffectState effectState = ((!effect.Owned) ? (await _side.BuyEffectAsync(effect.Id)) : (await _side.WearEffectAsync((!on) ? effect.Id : 0)));
			ShopClient.EffectState state = effectState;
			if (_sideShown == "effects")
			{
				ShowEffects(state);
			}
			MainWindow mainWindow = this;
			string text;
			if (effect.Owned)
			{
				text = (on ? (effect.Name + " is off.") : (effect.Name + " is on."));
			}
			else
			{
				text = effect.Name + " is yours, and it's on.";
			}
			mainWindow.ShowToast(text);
		}
		catch (Exception ex)
		{
			Log.Write("kill effects: " + ex.Message);
			ShowToast((ex is ShopException) ? ex.Message : "That didn't work. Try again.");
		}
		finally
		{
			_sideBusy = false;
		}
	}

	private void ShowLocker(ShopClient.LockerItem[] items)
	{
		ShopSideHost.Children.Clear();
		(string, string)[] array = LockerKinds.Where(((string Kind, string Name) tuple2) => items.Any((ShopClient.LockerItem lockerItem) => lockerItem.Type == tuple2.Kind)).ToArray();
		if (array.Length == 0)
		{
			SideNote("This version's locker has nothing in it that can be taken out.");
			return;
		}
		if (array.All(((string Kind, string Name) tuple2) => tuple2.Kind != _lockerKind))
		{
			_lockerKind = array[0].Item1;
		}
		HashSet<string> hidden = (from lockerItem in items
			where lockerItem.Hidden
			select lockerItem.Id).ToHashSet();
		DockPanel dockPanel = new DockPanel();
		TextBox search = new TextBox
		{
			Width = 230.0,
			Height = 36.0,
			MinHeight = 0.0,
			Padding = new Thickness(12.0, 0.0, 12.0, 0.0),
			VerticalContentAlignment = VerticalAlignment.Center
		};
		AutomationProperties.SetName(search, "Search your locker");
		Grid grid = Hinted(search, "Search");
		grid.VerticalAlignment = VerticalAlignment.Top;
		grid.Margin = new Thickness(16.0, 0.0, 0.0, 0.0);
		DockPanel.SetDock(grid, Dock.Right);
		dockPanel.Children.Add(grid);
		TextBlock element = Muted("Click something to take it out of your locker in RewyndFN, and again to put it back. It stays yours, and shows the next time RewyndFN starts.", new Thickness(0.0, 8.0, 0.0, 0.0));
		dockPanel.Children.Add(element);
		ShopSideHost.Children.Add(dockPanel);
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 10.0)
		};
		ShopSideHost.Children.Add(wrapPanel);
		UniformGrid list = new UniformGrid
		{
			Columns = 8,
			Margin = new Thickness(-5.0, 0.0, -5.0, 0.0),
			VerticalAlignment = VerticalAlignment.Top
		};
		list.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			if (e.WidthChanged)
			{
				list.Columns = Math.Max(2, (int)(e.NewSize.Width / 158.0));
			}
		};
		ShopSideHost.Children.Add(list);
		TextBlock note = Muted("", new Thickness(0.0, 14.0, 0.0, 0.0));
		ShopSideHost.Children.Add(note);
		(string, string)[] array2 = array;
		for (int num = 0; num < array2.Length; num++)
		{
			(string, string) tuple = array2[num];
			string kind = tuple.Item1;
			string item = tuple.Item2;
			RadioButton radioButton = new RadioButton
			{
				Content = item,
				IsChecked = (kind == _lockerKind),
				GroupName = "LockerKinds"
			};
			radioButton.SetResourceReference(FrameworkElement.StyleProperty, "Chip");
			AutomationProperties.SetName(radioButton, item);
			radioButton.Checked += (object _, RoutedEventArgs _) =>
			{
				_lockerKind = kind;
				if (search.Text.Length > 0)
				{
					search.Text = "";
				}
				else
				{
					Fill();
				}
			};
			wrapPanel.Children.Add(radioButton);
		}
		search.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			Fill();
		};
		Fill();
		void Fill()
		{
			list.Children.Clear();
			string typed = search.Text.Trim();
			ShopClient.LockerItem[] array3 = (from lockerItem in items
				where (typed.Length <= 0) ? (lockerItem.Type == _lockerKind) : lockerItem.Name.Contains(typed, StringComparison.CurrentCultureIgnoreCase)
				orderby hidden.Contains(lockerItem.Id) descending, lockerItem.Name
				select lockerItem).ToArray();
			foreach (ShopClient.LockerItem item2 in array3.Take(240))
			{
				list.Children.Add(LockerTile(item2, hidden));
			}
			TextBlock textBlock = note;
			string text;
			if (array3.Length > 240)
			{
				text = $"{array3.Length - 240:N0} more. Search to find them.";
			}
			else
			{
				text = ((array3.Length == 0) ? "Nothing by that name." : "");
			}
			textBlock.Text = text;
		}
	}

	private Grid Hinted(TextBox box, string hint)
	{
		TextBlock words = Muted(hint);
		words.IsHitTestVisible = false;
		words.VerticalAlignment = VerticalAlignment.Center;
		words.Margin = new Thickness(14.0, 0.0, 8.0, 0.0);
		box.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			Show();
		};
		Show();
		return new Grid
		{
			Children = 
			{
				(UIElement)box,
				(UIElement)words
			}
		};
		void Show()
		{
			words.Visibility = ((box.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private Button LockerTile(ShopClient.LockerItem item, HashSet<string> hidden)
	{
		Color item2 = RarityColors(item.Rarity).Top;
		Image picture = new Image
		{
			Height = 96.0,
			Stretch = Stretch.Uniform,
			Margin = new Thickness(10.0, 12.0, 10.0, 8.0)
		};
		RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
		Border glow = new Border
		{
			CornerRadius = new CornerRadius(9.0, 9.0, 0.0, 0.0),
			Background = new RadialGradientBrush(Color.FromArgb(112, item2.R, item2.G, item2.B), Color.FromArgb(20, item2.R, item2.G, item2.B))
			{
				RadiusX = 0.75,
				RadiusY = 0.85
			}
		};
		Border outside = new Border
		{
			CornerRadius = new CornerRadius(9.0),
			Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
			Margin = new Thickness(8.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Child = Words("Taken out", 11.0, FontWeights.Bold)
		};
		outside.SetResourceReference(Border.BackgroundProperty, "DangerBrush");
		Grid grid = new Grid();
		grid.Children.Add(glow);
		grid.Children.Add(picture);
		grid.Children.Add(outside);
		TextBlock words = Words(item.Name, 12.5, FontWeights.SemiBold);
		words.Margin = new Thickness(10.0, 9.0, 10.0, 10.0);
		words.TextTrimming = TextTrimming.CharacterEllipsis;
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(grid);
		stackPanel.Children.Add(new Border
		{
			Height = 2.0,
			Background = new SolidColorBrush(item2)
		});
		stackPanel.Children.Add(words);
		Button tile = MakeButton("", null);
		tile.Content = stackPanel;
		tile.Padding = new Thickness(0.0);
		tile.Margin = new Thickness(5.0);
		Button button = tile;
		HorizontalAlignment horizontalAlignment = (tile.HorizontalContentAlignment = HorizontalAlignment.Stretch);
		button.HorizontalAlignment = horizontalAlignment;
		tile.ToolTip = item.Name;
		Show();
		tile.Click += async (object _, RoutedEventArgs _) =>
		{
			if (_sideBusy || _side == null)
			{
				return;
			}
			_sideBusy = true;
			try
			{
				bool gone = hidden.Contains(item.Id);
				await _side.HideAsync(new string[1] { item.Id }, !gone);
				if (gone)
				{
					hidden.Remove(item.Id);
				}
				else
				{
					hidden.Add(item.Id);
				}
				Show();
			}
			catch (Exception ex)
			{
				Log.Write("my locker: " + ex.Message);
				ShowToast("That didn't work. Try again.");
			}
			finally
			{
				_sideBusy = false;
			}
		};
		tile.Loaded += async (object _, RoutedEventArgs _) =>
		{
			if (picture.Source != null)
			{
				return;
			}
			try
			{
				string text = await ShopClient.PictureAsync(item.Id);
				if (text != null && text.Length > 0)
				{
					Image image = picture;
					image.Source = await IconCache.GetAsync(text, 192);
				}
			}
			catch
			{
			}
		};
		return tile;
		void Show()
		{
			bool flag = hidden.Contains(item.Id);
			Image image = picture;
			Border border = glow;
			double num = (words.Opacity = (flag ? 0.35 : 1.0));
			double opacity = (border.Opacity = num);
			image.Opacity = opacity;
			outside.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
			AutomationProperties.SetName(tile, item.Name + ", " + (flag ? "taken out" : "in your locker"));
		}
	}

	private static string? SocialOf(RemoteAccounts.SocialLinks? links, string key)
	{
		return key switch
		{
			"youtube" => links?.Youtube, 
			"tiktok" => links?.Tiktok, 
			"twitch" => links?.Twitch, 
			_ => null, 
		};
	}

	private RemoteAccounts.SocialLinks MySocials()
	{
		return new RemoteAccounts.SocialLinks
		{
			Youtube = _settings.SocialYoutube,
			Tiktok = _settings.SocialTiktok,
			Twitch = _settings.SocialTwitch
		};
	}

	private static ImageSource? SocialIcon(string asset)
	{
		try
		{
			return new BitmapImage(new Uri("pack://application:,,,/Assets/" + asset));
		}
		catch (Exception ex)
		{
			Log.Write("social icon " + asset + ": " + ex.Message);
			return null;
		}
	}

	private void ShowSocials(RemoteAccounts.SocialLinks? links)
	{
		CareerSocials.Children.Clear();
		SocialKind[] socialKinds = SocialKinds;
		foreach (SocialKind kind in socialKinds)
		{
			string name = SocialOf(links, kind.Key);
			if (name == null || !kind.Name.IsMatch(name))
			{
				continue;
			}
			string text = kind.Url(name);
			Color color = (Color)ColorConverter.ConvertFromString(kind.Color);
			StackPanel stackPanel = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			stackPanel.Children.Add(new Image
			{
				Source = SocialIcon(kind.Asset),
				Width = 18.0,
				Height = 18.0,
				VerticalAlignment = VerticalAlignment.Center
			});
			stackPanel.Children.Add(new TextBlock
			{
				Text = (name.StartsWith("UC") ? kind.Label : name),
				Foreground = Brushes.White,
				FontSize = 12.0,
				FontWeight = FontWeights.SemiBold,
				Margin = new Thickness(7.0, 0.0, 0.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center,
				MaxWidth = 150.0,
				TextTrimming = TextTrimming.CharacterEllipsis
			});
			TranslateTransform lift = new TranslateTransform();
			Border border = new Border
			{
				Child = stackPanel,
				Padding = new Thickness(9.0, 5.0, 11.0, 5.0),
				Margin = new Thickness(8.0, 3.0, 0.0, 3.0),
				CornerRadius = new CornerRadius(14.0),
				Cursor = Cursors.Hand,
				Background = new SolidColorBrush(Color.FromArgb(150, 12, 15, 24)),
				BorderBrush = new SolidColorBrush(Color.FromArgb(120, color.R, color.G, color.B)),
				BorderThickness = new Thickness(1.0),
				RenderTransform = lift,
				ToolTip = kind.Label + ": " + text,
				Focusable = true
			};
			AutomationPropertiesName(border, kind.Label + ": " + text);
			DropShadowEffect glow = new DropShadowEffect
			{
				Color = color,
				BlurRadius = 12.0,
				ShadowDepth = 0.0,
				Opacity = 0.0
			};
			border.Effect = glow;
			border.MouseEnter += (object _, MouseEventArgs _) =>
			{
				lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-2.0, TimeSpan.FromMilliseconds(140L)));
				glow.BeginAnimation(DropShadowEffect.OpacityProperty, new DoubleAnimation(0.9, TimeSpan.FromMilliseconds(140L)));
			};
			border.MouseLeave += (object _, MouseEventArgs _) =>
			{
				lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(140L)));
				glow.BeginAnimation(DropShadowEffect.OpacityProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(140L)));
			};
			border.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
			{
				OpenSocial(kind, name);
			};
			border.KeyDown += (object _, KeyEventArgs e) =>
			{
				if (e.Key == Key.Return)
				{
					OpenSocial(kind, name);
				}
			};
			CareerSocials.Children.Add(border);
		}
		CareerSocials.Visibility = ((CareerSocials.Children.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
	}

	private static void AutomationPropertiesName(DependencyObject element, string name)
	{
		AutomationProperties.SetName(element, name);
	}

	private void OpenSocial(SocialKind kind, string name)
	{
		if (!kind.Name.IsMatch(name))
		{
			return;
		}
		string fileName = kind.Url(name);
		try
		{
			Process.Start(new ProcessStartInfo(fileName)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("social link: " + ex.Message);
			ShowToast("Couldn't open the link.");
		}
	}

	private FrameworkElement SocialLinksSection()
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 18.0, 0.0, 0.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = "SOCIAL LINKS",
			FontSize = 11.0,
			FontWeight = FontWeights.Bold,
			Foreground = (Brush)FindResource("MutedBrush")
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = "Shown on your career profile. Only YouTube, TikTok and Twitch channel links are accepted.",
			FontSize = 12.0,
			Foreground = (Brush)FindResource("MutedBrush"),
			Margin = new Thickness(0.0, 3.0, 0.0, 10.0),
			TextWrapping = TextWrapping.Wrap
		});
		Dictionary<string, TextBox> inputs = new Dictionary<string, TextBox>();
		RemoteAccounts.SocialLinks links = MySocials();
		SocialKind[] socialKinds = SocialKinds;
		TextBox textBox;
		string text3;
		SocialKind socialKind;
		TextBox textBox2;
		DockPanel dockPanel;
		for (int i = 0; i < socialKinds.Length; textBox.Text = text3, textBox.MaxLength = 120, textBox.Padding = new Thickness(8.0, 5.0, 8.0, 5.0), textBox.ToolTip = socialKind.Hint, textBox2 = textBox, inputs[socialKind.Key] = textBox2, dockPanel.Children.Add(textBox2), stackPanel.Children.Add(dockPanel), i++)
		{
			socialKind = socialKinds[i];
			dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
			};
			Image element = new Image
			{
				Source = SocialIcon(socialKind.Asset),
				Width = 22.0,
				Height = 22.0,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
			};
			DockPanel.SetDock(element, Dock.Left);
			dockPanel.Children.Add(element);
			TextBlock element2 = new TextBlock
			{
				Text = socialKind.Label,
				Width = 70.0,
				FontWeight = FontWeights.SemiBold,
				VerticalAlignment = VerticalAlignment.Center
			};
			DockPanel.SetDock(element2, Dock.Left);
			dockPanel.Children.Add(element2);
			string text = SocialOf(links, socialKind.Key);
			textBox = new TextBox();
			if (text != null)
			{
				string text2 = text;
				if (socialKind.Name.IsMatch(text2))
				{
					text3 = socialKind.Url(text2);
					continue;
				}
			}
			text3 = "";
		}
		TextBlock status = new TextBlock
		{
			FontSize = 12.0,
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0),
			TextWrapping = TextWrapping.Wrap
		};
		Button save = MakeButton("Save links", null);
		save.HorizontalAlignment = HorizontalAlignment.Left;
		save.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		save.Click += async (object _, RoutedEventArgs _) =>
		{
			string token = Token;
			if (token == null)
			{
				status.Text = "Sign in to save links.";
				return;
			}
			save.IsEnabled = false;
			status.Foreground = (Brush)FindResource("MutedBrush");
			status.Text = "Checking your links...";
			try
			{
				RemoteAccounts.SocialsResult socialsResult = await RemoteAccounts.SaveSocials(token, inputs["youtube"].Text, inputs["tiktok"].Text, inputs["twitch"].Text);
				if (!socialsResult.Ok)
				{
					status.Foreground = Brushes.Salmon;
					status.Text = socialsResult.Error ?? "Those links weren't accepted.";
				}
				else
				{
					_settings.SocialYoutube = socialsResult.Socials?.Youtube;
					_settings.SocialTiktok = socialsResult.Socials?.Tiktok;
					_settings.SocialTwitch = socialsResult.Socials?.Twitch;
					try
					{
						_settings.Save();
					}
					catch (Exception ex)
					{
						Log.Write("settings: " + ex.Message);
					}
					SocialKind[] socialKinds2 = SocialKinds;
					foreach (SocialKind socialKind2 in socialKinds2)
					{
						TextBox textBox3 = inputs[socialKind2.Key];
						string text4 = SocialOf(socialsResult.Socials, socialKind2.Key);
						textBox3.Text = ((text4 != null) ? socialKind2.Url(text4) : "");
					}
					status.Foreground = (Brush)FindResource("PaperBrush");
					status.Text = "Saved. Your links are on your career profile.";
				}
			}
			catch (Exception ex2)
			{
				Log.Write("social links: " + ex2.Message);
				status.Foreground = Brushes.Salmon;
				status.Text = "Couldn't reach the account service. Try again in a moment.";
			}
			finally
			{
				save.IsEnabled = true;
			}
		};
		stackPanel.Children.Add(save);
		stackPanel.Children.Add(status);
		return stackPanel;
	}

	private Task LoadStwHeroesAsync()
	{
		if (StwHeroesToggle == null)
		{
			return Task.CompletedTask;
		}
		_loadingStwHeroes = true;
		StwHeroesToggle.IsChecked = _settings.StwHeroesInLocker;
		if (StwHeroPicker != null)
		{
			StwHeroPicker.Visibility = Visibility.Collapsed;
		}
		StwHeroNote.Text = (_settings.StwHeroesInLocker ? "On: the heroes are in your locker's Outfits. Equip one like any skin." : "Off: tick it to add every Save the World hero to your locker.");
		_loadingStwHeroes = false;
		return Task.CompletedTask;
	}

	private async void OnStwHeroesToggle(object sender, RoutedEventArgs e)
	{
		if (!_loadingStwHeroes)
		{
			_settings.StwHeroesInLocker = StwHeroesToggle.IsChecked == true;
			try
			{
				_settings.Save();
			}
			catch
			{
			}
			StwHeroNote.Text = "Updating your locker…";
			bool flag = await ApplyStwLockerAsync();
			TextBlock stwHeroNote = StwHeroNote;
			string text;
			if (flag)
			{
				text = (_settings.StwHeroesInLocker ? "On: the heroes are in your locker's Outfits. Equip one like any skin." : "Off: the heroes left your locker.");
			}
			else
			{
				text = "Couldn't change your locker: play once first, then try again.";
			}
			stwHeroNote.Text = text;
			if (flag)
			{
				ShowToast(_settings.StwHeroesInLocker ? "Save the World heroes added to your locker. Restart RewyndFN to see them." : "Save the World heroes removed from your locker.");
			}
		}
	}

	private async Task<bool> ApplyStwLockerAsync()
	{
		if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(20L))) || string.IsNullOrWhiteSpace(_settings.PlayerName))
		{
			return false;
		}
		try
		{
			return await PlayerApi.SetStwLockerAsync(_settings.PlayerName, _settings.StwHeroesInLocker);
		}
		catch (Exception ex)
		{
			Log.Write("stw locker: " + ex.Message);
			return false;
		}
	}

	private void OnStwHeroPicked(object sender, SelectionChangedEventArgs e)
	{
	}

	private void UpdateTesterTab()
	{
		if (SettingsTesterTab != null)
		{
			SettingsTesterTab.Visibility = ((!MenuAllowed) ? Visibility.Collapsed : Visibility.Visible);
			if (!MenuAllowed && SettingsTesterTab.IsChecked == true)
			{
				SettingsProfileTab.IsChecked = true;
			}
			BuildTesterRows();
		}
	}

	private void OpenTesterTab()
	{
		if (!MenuAllowed)
		{
			UpdateDevBadge();
			return;
		}
		NavSettings.IsChecked = true;
		SettingsTesterTab.IsChecked = true;
	}

	private void BuildTesterRows()
	{
		TesterRows.Children.Clear();
		TesterCheats.Visibility = ((!MenuAllowed) ? Visibility.Collapsed : Visibility.Visible);
		if (!MenuAllowed)
		{
			return;
		}
		TesterRows.Children.Add(new TextBlock
		{
			Text = "SAVE THE WORLD",
			Style = (Style)FindResource("SectionTitle")
		});
		Button founders = MakeButton(HasTesterFounders ? "Check again" : "Unlock", null);
		founders.Click += async (object _, RoutedEventArgs _) =>
		{
			founders.IsEnabled = false;
			try
			{
				string text = await GiveTesterFoundersAsync(asked: true);
				ShowToast(text);
			}
			finally
			{
				founders.IsEnabled = true;
				BuildTesterRows();
			}
		};
		TesterRows.Children.Add(Row("Ultimate Edition", "Testers get the Ultimate founder's pack in Save the World: every edition's rewards already claimed, the Founders heroes, defenders and weapons, Ramirez's Nocturno, llamas, banners, boosts and storage. You get it once, by itself, when the launcher starts. It never includes V-Bucks.", founders, "Ultimate Edition founder's pack", HasTesterFounders ? "Unlocked on this account." : "Every founder's exclusive, for Testers only."));
		TesterRows.Children.Add(new TextBlock
		{
			Text = "TILTED MENU",
			Style = (Style)FindResource("SectionTitle")
		});
		TesterRows.Children.Add(Row("Tilted Menu", "Owner, Dev and Tester only. Press the key during a match to open the Tilted Menu inside the game (it works in fullscreen too): bot ESP, aim, loot and the game server's cheats. It works in every match, including when you're the only real player and when real friends are in with you. Everything in it only ever targets bots — never you, your teammates or your friends.", BindButton(_settings.MenuKey, (string key) =>
		{
			_settings.MenuKey = key;
			SaveSettingsQuietly();
			ShowToast("Tilted Menu key: " + BindKeys.Label(key) + ". Works right away, even in a running game.");
		}), "Tilted Menu key", "Bots only, never real players."));
		CheckBox menuToggle = new CheckBox
		{
			IsChecked = _settings.TiltedMenuOn,
			VerticalAlignment = VerticalAlignment.Center
		};
		menuToggle.Click += (object _, RoutedEventArgs _) =>
		{
			_settings.TiltedMenuOn = menuToggle.IsChecked == true;
			SaveSettingsQuietly();
			ShowToast(_settings.TiltedMenuOn ? "Tilted Menu on: press your menu key in a match." : "Tilted Menu off.");
			CheatsToggle.IsChecked = _settings.TiltedMenuOn;
			GameMods.EnforceRulesAsync(BackendService.Port, CancellationToken.None, _settings.TiltedMenuOn);
		};
		TesterRows.Children.Add(Row("Tilted Menu on", "Off by default, so RewyndFN starts without it. Switch it on to open the Tilted Menu with your key in matches with bots.", menuToggle, "Tilted Menu on", "Off: RewyndFN starts without the menu."));
		Button menuCheck = new Button
		{
			Content = "Check status",
			Style = (Style)FindResource("GhostButton")
		};
		menuCheck.Click += async (object _, RoutedEventArgs _) =>
		{
			menuCheck.IsEnabled = false;
			try
			{
				GameLink link = _link;
				int? pulse = link?.Heartbeat;
				using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3L));
				Task<MatchMods> rules = GameMods.ReadAsync(BackendService.Port, timeout.Token);
				await Task.Delay(450);
				string value;
				try
				{
					value = ((await rules).Cheats ? "On for you" : "Off");
				}
				catch (Exception ex)
				{
					value = "Unavailable. Check backend status.";
					Log.Write("Menu diagnostics: settings unavailable (" + ex.GetType().Name + ")");
				}
				if (!MenuAllowed || _sessionEnded)
				{
					return;
				}
				string value2 = ((link == null || link != _link) ? "Disconnected. Start the game from RewyndFN." : ((!link.SupportsMenu) ? "This client link has no menu support." : ((link.Heartbeat == pulse) ? "No response. Check again after loading." : (link.InMatch ? "Connected in match" : "Connected in lobby"))));
				string text = $"Build   {_build?.Version ?? "None"} (CL-{_build?.Changelist})\nGame link   {value2}\nMenu   {(_settings.TiltedMenuOn ? "On" : "Off")}   /   Key   {_settings.MenuKey}\nServer commands   {value}\nHosting   {ServerText.Text}";
				Log.Write("Menu diagnostics: " + text);
				LauncherDialog.Show(this, "Tilted Menu status", text + "\n\nServer commands work for the match's host, while every real player is on the host's team.", LauncherDialog.Gold, 0, "Close");
			}
			catch (Exception ex2)
			{
				Log.Write("Menu diagnostics: " + ex2.Message);
				ShowToast("Unable to read local server settings.");
			}
			finally
			{
				menuCheck.IsEnabled = true;
			}
		};
		TesterRows.Children.Add(Row("Menu diagnostics", "Check the game connection and server settings.", menuCheck, "Menu diagnostics", "Check menu status."));
		foreach (Border item in TesterRows.Children.OfType<Border>())
		{
			string name = AutomationProperties.GetName(item);
			string help = AutomationProperties.GetHelpText(item);
			item.MouseEnter += (object _, MouseEventArgs _) =>
			{
				ShowSettingsHelp(name, help);
			};
		}
	}

	private async Task<string> GiveTesterFoundersAsync(bool asked = false)
	{
		if (_givingFounders)
		{
			return "Already unlocking the Ultimate Edition.";
		}
		if (!MenuAllowed)
		{
			return "The Ultimate Edition is for Testers.";
		}
		if (!asked && HasTesterFounders)
		{
			return "";
		}
		_givingFounders = true;
		try
		{
			var (grant, denial) = await LauncherAccess.RequestAsync();
			if (grant == null)
			{
				return denial?.Message ?? "Couldn't check your Tester role. Try again.";
			}
			string mark = TesterFoundersMark;
			int num = await PlayerApi.GiveTesterFoundersAsync(_settings.PlayerName, grant.Token);
			if (!_settings.TesterFounders.Contains(mark))
			{
				_settings.TesterFounders.Add(mark);
			}
			SaveSettingsQuietly();
			return (num > 0) ? "Ultimate Edition unlocked in Save the World. Restart the game to see it if it's open." : "You already have everything in the Ultimate Edition.";
		}
		catch (Exception ex)
		{
			Log.Write("tester founders: " + ex.Message);
			return "Couldn't unlock the Ultimate Edition. Try again once the backend is running.";
		}
		finally
		{
			_givingFounders = false;
		}
	}

	private void BuildPresetPicker()
	{
		BuildLookPicker();
		PresetPicker.Children.Clear();
		ThemePreset themePreset = ThemePresets.ForDate(DateTime.Now);
		PresetPicker.Children.Add(PresetCard("auto", "Seasonal (auto)", "Now: " + themePreset.Name, themePreset));
		ThemePreset[] all = ThemePresets.All;
		foreach (ThemePreset themePreset2 in all)
		{
			if (!(themePreset2.Id == "fortnite-classic") || Looks.Active.Length <= 0)
			{
				PresetPicker.Children.Add(PresetCard(themePreset2.Id, themePreset2.Name, (themePreset2.Id == "fortnite-classic") ? "Classic menus and status lights" : EffectName(themePreset2.Effect), themePreset2));
			}
		}
		_loadingTheme = true;
		ThemeEffectsToggle.IsChecked = _settings.Theme.Effects;
		_loadingTheme = false;
	}

	private static string EffectName(ThemeEffect effect)
	{
		return effect switch
		{
			ThemeEffect.Snow => "Snowfall", 
			ThemeEffect.Fireworks => "Fireworks and confetti", 
			ThemeEffect.Embers => "Embers", 
			ThemeEffect.Hearts => "Falling hearts", 
			ThemeEffect.Bubbles => "Bubbles", 
			ThemeEffect.Stars => "Twinkling stars", 
			ThemeEffect.Lanterns => "Floating lanterns", 
			_ => "Classic gold", 
		};
	}

	private Button PresetCard(string id, string name, string detail, ThemePreset look)
	{
		bool flag = _settings.Theme.Preset == id;
		Color color = ThemeService.Parse(look.Accent, Colors.Gold);
		Color color2 = ThemeService.Parse(look.Accent2, color);
		Color color3 = ThemeService.Parse(look.Background, Colors.Black);
		Image image = new Image
		{
			Stretch = Stretch.UniformToFill,
			VerticalAlignment = VerticalAlignment.Center
		};
		try
		{
			image.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/" + look.Art))
			{
				DecodePixelWidth = 400
			};
		}
		catch (Exception ex)
		{
			Log.Write("theme art " + look.Art + ": " + ex.Message);
		}
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		Grid grid = new Grid
		{
			Height = 96.0,
			ClipToBounds = true
		};
		grid.Children.Add(image);
		grid.Children.Add(new Border
		{
			Background = new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(Color.FromArgb(0, color3.R, color3.G, color3.B), 0.35),
				new GradientStop(Color.FromArgb(230, color3.R, color3.G, color3.B), 1.0)
			}, 90.0)
		});
		grid.Children.Add(new Border
		{
			Height = 3.0,
			VerticalAlignment = VerticalAlignment.Bottom,
			Background = new LinearGradientBrush(color, color2, 0.0)
		});
		ScaleTransform zoom = new ScaleTransform(1.0, 1.0);
		image.RenderTransformOrigin = new Point(0.5, 0.5);
		image.RenderTransform = zoom;
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(0.0, 0.0, 8.0, 6.0)
		};
		Color[] array = new Color[2] { color, color2 };
		foreach (Color color4 in array)
		{
			stackPanel.Children.Add(new Border
			{
				Width = 12.0,
				Height = 12.0,
				CornerRadius = new CornerRadius(6.0),
				Margin = new Thickness(3.0, 0.0, 0.0, 0.0),
				Background = new SolidColorBrush(color4),
				BorderBrush = new SolidColorBrush(color3),
				BorderThickness = new Thickness(1.0)
			});
		}
		Grid grid2 = new Grid();
		grid2.Children.Add(grid);
		grid2.Children.Add(stackPanel);
		if (flag)
		{
			grid2.Children.Add(new TextBlock
			{
				Text = "✓ Selected",
				Foreground = Brushes.White,
				FontWeight = FontWeights.SemiBold,
				FontSize = 11.0,
				Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			});
		}
		StackPanel stackPanel2 = new StackPanel
		{
			Margin = new Thickness(10.0, 7.0, 10.0, 8.0)
		};
		stackPanel2.Children.Add(new TextBlock
		{
			Text = name,
			FontSize = 13.0,
			FontWeight = FontWeights.Bold,
			Foreground = (Brush)FindResource("PaperBrush"),
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		stackPanel2.Children.Add(new TextBlock
		{
			Text = detail,
			FontSize = 11.0,
			Foreground = (Brush)FindResource("MutedBrush"),
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		StackPanel stackPanel3 = new StackPanel();
		stackPanel3.Children.Add(grid2);
		stackPanel3.Children.Add(stackPanel2);
		Button button = new Button
		{
			Width = 200.0,
			Margin = new Thickness(0.0, 0.0, 10.0, 10.0),
			Cursor = Cursors.Hand,
			Content = stackPanel3,
			Background = new SolidColorBrush(Color.FromRgb((byte)Math.Min(255, color3.R + 10), (byte)Math.Min(255, color3.G + 10), (byte)Math.Min(255, color3.B + 10))),
			BorderBrush = (Brush)FindResource(flag ? "AccentBrush" : "LineBrush"),
			BorderThickness = new Thickness((!flag) ? 1 : 2),
			Template = CardTemplate()
		};
		AutomationProperties.SetName(button, name + " theme");
		button.Click += (object _, RoutedEventArgs _) =>
		{
			PickPreset(id);
		};
		button.MouseEnter += (object _, MouseEventArgs _) =>
		{
			zoom.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.06, TimeSpan.FromMilliseconds(220L)));
			zoom.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.06, TimeSpan.FromMilliseconds(220L)));
		};
		button.MouseLeave += (object _, MouseEventArgs _) =>
		{
			zoom.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220L)));
			zoom.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220L)));
		};
		return button;
	}

	private static ControlTemplate CardTemplate()
	{
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(10.0));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
		frameworkElementFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
		frameworkElementFactory.SetValue(UIElement.ClipToBoundsProperty, true);
		frameworkElementFactory.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
		controlTemplate.VisualTree = frameworkElementFactory;
		return controlTemplate;
	}

	private void PickPreset(string id)
	{
		_settings.Theme.Preset = id;
		ThemePreset themePreset = ThemePresets.Active(_settings.Theme);
		if ((object)themePreset != null)
		{
			_settings.Theme.Accent = themePreset.Accent;
			_settings.Theme.Background = themePreset.Background;
		}
		ApplyTheme();
		BuildThemeEditor();
	}

	private void OnThemeEffectsToggle(object sender, RoutedEventArgs e)
	{
		if (!_loadingTheme)
		{
			_settings.Theme.Effects = ThemeEffectsToggle.IsChecked == true;
			_settings.Save();
			RefreshSeason();
		}
	}

	private void RefreshSeason()
	{
		ApplyClassicLayout();
		Theme theme = _settings.Theme;
		if (theme.Preset == "auto")
		{
			ThemePreset themePreset = ThemePresets.Active(theme);
			if ((object)themePreset != null && (!string.Equals(theme.Accent, themePreset.Accent, StringComparison.OrdinalIgnoreCase) || !string.Equals(theme.Background, themePreset.Background, StringComparison.OrdinalIgnoreCase)) && _seasonAppliedFor != themePreset.Id)
			{
				theme.Accent = themePreset.Accent;
				theme.Background = themePreset.Background;
				ThemeService.Apply(theme);
				_settings.Save();
			}
		}
		ThemePreset themePreset2 = ThemePresets.Active(theme);
		_seasonAppliedFor = themePreset2?.Id;
		Color color = ThemeService.Parse(theme.Accent, Colors.Gold);
		Color accent = ((themePreset2 != null) ? ThemeService.Parse(themePreset2.Accent2, color) : color);
		SeasonFx.Opacity = 0.48;
		SeasonFx.Show((theme.Effects && themePreset2 != null) ? themePreset2.Effect : ThemeEffect.None, color, accent, _settings.ReducedMotion);
	}

	private async void OnCheckUpdates(object sender, RoutedEventArgs e)
	{
		await CheckForUpdatesAsync(manual: true);
	}

	private async Task CheckForUpdatesAsync(bool manual = false)
	{
		if (_checkingUpdates)
		{
			return;
		}
		_checkingUpdates = true;
		CheckUpdatesButton.IsEnabled = false;
		try
		{
			if (manual)
			{
				ShowToast("Checking for updates...");
			}
			await CheckReleaseAsync(manual);
		}
		catch (Exception value)
		{
			Log.Write($"updates: {value}");
			if (manual)
			{
				ShowToast("Unable to check for updates. See Logs.");
			}
		}
		finally
		{
			_checkingUpdates = false;
			CheckUpdatesButton.IsEnabled = true;
		}
	}

	private async Task CheckReleaseAsync(bool manual)
	{
		string path = System.IO.Path.Combine(Paths.Data, "update-failed.txt");
		if (File.Exists(path))
		{
			try
			{
				File.Delete(path);
			}
			catch (Exception ex)
			{
				Log.Write(ex.Message);
			}
			LauncherDialog.Show(this, "Update incomplete", "Close all game and launcher windows before retrying. If it fails again, use the latest MSI for your launcher. Copy log: " + System.IO.Path.Combine(Paths.Data, "update-copy.log"), LauncherDialog.Gold, 0, "OK");
		}
		Updates.Manifest manifest = Updates.TakeInstalledNotes();
		if ((object)manifest != null)
		{
			if (UpdateWindow.Installed(this, manifest))
			{
				NavPatchNotes.IsChecked = true;
			}
		}
		else
		{
			int? num = Updates.TakeFailedInstall();
			if (num.HasValue)
			{
				int valueOrDefault = num.GetValueOrDefault();
				Log.Write($"updates: the last update's files couldn't be copied in (robocopy {valueOrDefault}); offering it again");
				LauncherDialog.Show(this, "The update didn't finish", "Some of RewyndFN's files were still in use, so the update couldn't replace them. Close RewyndFN and anything else RewyndFN started, then choose Update now again.", LauncherDialog.Red, 0, "OK");
			}
		}
		if (!manual && (_updateOffered || Updates.Channel == null))
		{
			return;
		}
		Updates.Available update;
		try
		{
			update = await Task.Run(() => _updates.CheckAsync(CancellationToken.None));
		}
		catch (Exception ex2)
		{
			Log.Write("updates: check failed: " + ex2.Message);
			if (manual)
			{
				ShowToast("Could not verify the latest release. Check your connection and Logs.");
			}
			return;
		}
		if (update == null)
		{
			if (manual)
			{
				ShowToast("RewyndFN " + Updates.Running.ToString(3) + " is up to date.");
			}
			return;
		}
		_updateOffered = true;
		if (!UpdateWindow.Offer(this, update.Manifest, update.Package.Size, Updates.InstallFolder != null))
		{
			return;
		}
		if (BuildsBusy && !LauncherDialog.Ask(this, "A build is still downloading", "The update closes the launcher and opens it again. The download pauses and you can resume it from the Library.", "Update now", "Wait for the download", LauncherDialog.Gold))
		{
			_updateOffered = false;
			return;
		}
		try
		{
			ShowToast("Updating to RewyndFN " + update.Manifest.Version + "…");
			UpdateProgress.Visibility = Visibility.Visible;
			await Task.Run(() => _updates.InstallAsync(update, new Progress<string>((string step) =>
			{
				Dispatcher.BeginInvoke((Action)(() =>
				{
					ShowToast(step);
				}));
			}), CancellationToken.None));
			Application.Current.Shutdown();
		}
		catch (Exception ex3)
		{
			UpdateProgress.Visibility = Visibility.Collapsed;
			Log.Write("updates: install failed: " + ex3.Message);
			LauncherDialog.Show(this, "The update didn't install", ex3.Message, LauncherDialog.Red, 0, "OK");
		}
	}

	public MainWindow(Settings settings, string page = null)
	{
		_settings = settings;
		_startupPage = page;
		BackendHost.VerifyBeforeStart = () => !TamperWatch.CheckProgramFiles().BlocksPlay;
		LaunchArguments.ClientExtras = () => ((!MenuAllowed || !_settings.TiltedMenuOn) && _killEffect <= 0 && !_settings.BusPaint) ? new _003C_003Ez__ReadOnlyArray<string>(new string[2] { "-noheartbeatthread", "-nothreadtimeout" }) : new _003C_003Ez__ReadOnlyArray<string>(new string[3] { "-noheartbeatthread", "-nothreadtimeout", "-dx11" });
		InitializeComponent();
		BuildChestChoices();
		RadioButton[] pages = new RadioButton[12]
		{
			NavHome, NavHostFriends, NavShop, NavGamble, NavVbucks, NavLibrary, NavLogs, NavCredits, NavCareer, NavPatchNotes,
			NavReset, NavSettings
		};
		if (page == null)
		{
			PadNavigation.Attach(this, () => (!ClassicHome.IsVisible) ? ((ButtonBase)pages.FirstOrDefault((RadioButton r) => r.IsChecked == true)) : ((ButtonBase)(Button)(ClassicBoard.IsVisible ? ClassicTiles.Children[0] : ClassicTabs.Children[0])), (int by) =>
		{
			if (ClassicHome.IsVisible)
			{
				UIElementCollection children = ClassicTabs.Children;
				int num = children.IndexOf(Keyboard.FocusedElement as UIElement);
				children[(((num >= 0) ? num : 0) + by + children.Count) % children.Count].Focus();
			}
			else
			{
				RadioButton[] array = pages.Where((RadioButton r) => (r.IsVisible || Looks.Active == "showcase") && r.IsEnabled).ToArray();
				if (array.Length != 0)
				{
					RadioButton obj = array[(Array.FindIndex(array, (RadioButton r) => r.IsChecked == true) + by + array.Length) % array.Length];
					obj.IsChecked = true;
					obj.Focus();
				}
			}
		}, () =>
		{
			NavHome.IsChecked = true;
			ShowClassicHome(home: true);
			if (ClassicBoard.IsVisible)
			{
				ClassicTiles.Children[0].Focus();
			}
			else
			{
				NavHome.Focus();
			}
		}, () =>
		{
			if (PlayButton.IsEnabled)
			{
				GameSession client = _client;
				if (client != null)
				{
					Process process = client.Process;
					if (process != null && !process.HasExited)
					{
						return;
					}
				}
				OnPlay(PlayButton, new RoutedEventArgs());
			}
			});
		}
		ShellVersion.Text = "v" + Updates.Running.ToString(3);
		UpdatePlaytime();
		Loaded += OnLoaded;
		Loaded += (object _, RoutedEventArgs _) =>
		{
			StartDemoCounter();
		};
		Loaded += (object _, RoutedEventArgs _) =>
		{
		};
		SourceInitialized += (object? _, EventArgs _) =>
		{
			FitStartupWindow();
			RoundCorners();
		};
		StateChanged += (object? _, EventArgs _) =>
		{
			FitToScreen();
		};
		PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (!_waitingForKey && (e.Key == Key.F11 || (e.Key == Key.Escape && _fullScreen)))
			{
				OnFullScreen(this, new RoutedEventArgs());
				e.Handled = true;
			}
		};
		BackendService.Changed += RefreshBackend;
		_statusTimer.Tick += async (object? _, EventArgs _) =>
		{
			UpdatePlaytime();
			if (NavHome.IsChecked == true && _settings.PlayerName.Length > 0)
			{
				MaybeLoadHomeShop();
			}
			if (NavShop.IsChecked == true && DateTime.UtcNow >= _shopDue && !_shopLoading)
			{
				await LoadShopAsync();
			}
			await PollServersAsync();
		};
		_logTimer.Tick += (object? _, EventArgs _) =>
		{
			RefreshOpenLog();
		};
		_logTimer.Start();
		Closed += (object? _, EventArgs _) =>
		{
			StopJobs();
			BackendService.Changed -= RefreshBackend;
			StopLivePresence();
			StopDemoCounter();
			_statusTimer.Stop();
			_logTimer.Stop();
			StopGameExtras();
			UpdatePlaytime(finish: true);
			_crosshair?.Close();
			if (Application.Current.MainWindow == null || Application.Current.MainWindow == this)
			{
				Application.Current.Shutdown();
			}
		};
		void RefreshBackend()
		{
			Dispatcher.BeginInvoke(new Action(RefreshStatus));
		}
	}

	private void SelectStartupPage()
	{
		switch (_startupPage)
		{
			case "play":
				NavHome.IsChecked = true;
				break;
			case "server":
				NavHostFriends.IsChecked = true;
				break;
			case "library":
				NavLibrary.IsChecked = true;
				break;
			case "settings":
				NavSettings.IsChecked = true;
				break;
		}
	}

	private async void OnLoaded(object sender, RoutedEventArgs e)
	{
		LoadSettingsIntoUi();
		ThemeService.Apply(_settings.Theme);
		PlayIntro();
		NewsList.ItemsSource = WhatsNew;
		int num = _settings.Library.RemoveAll((LibraryBuild b) => ReTilted.Launcher.Services.BuildDetector.IsRemoved(b.Changelist));
		int[] array = _settings.DownloadRoots.Keys.Where(ReTilted.Launcher.Services.BuildDetector.IsRemoved).ToArray();
		int[] array2 = array;
		foreach (int key in array2)
		{
			_settings.DownloadRoots.Remove(key);
		}
		if (num > 0 || array.Length != 0)
		{
			if (num > 0 && !_settings.Library.Any((LibraryBuild b) => Settings.SameRoot(b.Root, _settings.BuildPath)))
			{
				_settings.BuildPath = "";
			}
			try
			{
				_settings.Save();
			}
			catch (Exception ex)
			{
				Log.Write("settings save failed: " + ex.Message);
			}
		}
		bool rerooted = false;
		LibraryBuild[] array3 = _settings.Library.ToArray();
		foreach (LibraryBuild entry in array3)
		{
			if (File.Exists(ExeOf(entry.Root)))
			{
				continue;
			}
			string text = ((!Directory.Exists(entry.Root)) ? null : (await Task.Run(() => ReTilted.Launcher.Services.BuildDetector.FindRoot(entry.Root))));
			string found = text;
			if (found != null && !_settings.Library.Any((LibraryBuild b) => string.Equals(b.Root, found, StringComparison.OrdinalIgnoreCase)))
			{
				Log.Write("library: " + entry.Root + " found again at " + found);
				if (string.Equals(_settings.BuildPath, entry.Root, StringComparison.OrdinalIgnoreCase))
				{
					_settings.BuildPath = found;
				}
				entry.Root = found;
				rerooted = true;
			}
		}
		if (rerooted)
		{
			try
			{
				_settings.Save();
			}
			catch (Exception ex2)
			{
				Log.Write("settings save failed: " + ex2.Message);
			}
		}
		foreach (string trustedEx in _settings.TrustedExes)
		{
			ExeCheck.Trusted.Add(trustedEx);
		}
		BackendService.Configure(_settings.UnlockAll, _settings.FullLockerKeepLevel);
		await BackendService.StartAsync(_settings.BackendPort, _settings);
		if (_settings.FriendAddress.Length == 0)
		{
			if (await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(20L)))
			{
				PushTesterBotNamesAsync();
				LoadBotFriendsAsync();
				await RecoverProfilesAsync();
				CheckDamagedProfilesAsync();
				bool flag = NameRule.IsMatch(_settings.PlayerName);
				string error = default;
				if (flag)
				{
					error = await AccountRename.SyncAsync(_settings, BackendService.Port);
					flag = error != null;
				}
				if (flag)
				{
					ShowToast(error);
				}
			}
			else
			{
				ShowToast("Backend still starting. Your selected profile is saved. Retry Play when ready.");
			}
		}
		LoadSettingsIntoUi();
		SelectStartupPage();
		ShowPurchaseSoundNote();
		UpdateGreeting();
		RefreshStatus();
		ResumeHostingAsync();
		if (LauncherAccess.IsTesterLauncher)
		{
			StartTesterRevalidation();
		}
		if (_selectionId == 0 && !string.IsNullOrEmpty(_settings.BuildPath))
		{
			await LoadBuildAsync(_settings.BuildPath, quiet: true);
		}
		ScanBuildsFolderAsync(quiet: true);
		if (_build != null)
		{
			GameSession.KillStrays(_build);
		}
		_statusTimer.Start();
		GiveAccountItemsAsync();
		RefreshPlayerCardAsync();
		EnsureServer();
		CheckForUpdatesAsync();
		Task.Run((Action)OldCopies.MigrateOnce);
		string own = Updates.InstallFolder;
		if (own != null)
		{
			Task.Run(() =>
			{
				FileRepair.ClearOld(own);
			});
		}
		CheckFilesAsync();
	}

	private async Task GiveAccountItemsAsync()
	{
		if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(90L))) || !NameRule.IsMatch(_settings.PlayerName))
		{
			return;
		}
		string text = await AccountRename.SyncAsync(_settings, BackendService.Port);
		if (text != null)
		{
			ShowToast(text);
			return;
		}
		bool flag = _settings.FriendAddress.Length == 0;
		int level = default;
		if (flag)
		{
			int? num = await FriendProgress.BringHomeAsync(BackendService.Port, _settings.ProfileKey);
			int num2;
			if (num.HasValue)
			{
				level = num.GetValueOrDefault();
				num2 = 1;
			}
			else
			{
				num2 = 0;
			}
			flag = (byte)num2 != 0;
		}
		if (flag)
		{
			ShowToast($"Your Save the World progress from your friend's RewyndFN is here (level {level}).");
		}
		if (_settings.FriendAddress.Length > 0)
		{
			RefreshPlayerCardAsync();
			return;
		}
		try
		{
			if (_settings.UnlockAll)
			{
				await BackendService.ApplyUnlockAllAsync(_settings.PlayerName);
			}
			if (_settings.DefaultSkins)
			{
				await ApplyDefaults(enabled: true);
			}
			if (_settings.StwHeroesInLocker)
			{
				await ApplyStwLockerAsync();
			}
			if (_settings.BothAgentStyles)
			{
				await GameMods.SetBothAgentStylesAsync(BackendService.Port, on: true);
			}
			flag = MenuAllowed && !HasTesterFounders;
			string founders = default;
			if (flag)
			{
				founders = await GiveTesterFoundersAsync();
				flag = founders != null && founders.Length > 0;
			}
			if (flag)
			{
				ShowToast(founders);
			}
			string text2 = AccountService.Current?.StarterPackId;
			if (text2 != null && text2.Contains(':'))
			{
				await PlayerApi.GrantAsync(_settings.PlayerName, text2.Split(','));
			}
		}
		catch (Exception ex)
		{
			Log.Write("account items: " + ex.Message);
		}
		RefreshPlayerCardAsync();
	}

	private void PlayIntro()
	{
		if (_settings.ReducedMotion)
		{
			Intro.Visibility = Visibility.Collapsed;
			return;
		}
		double toValue = ActualWidth + 400.0;
		CubicEase easingFunction = new CubicEase
		{
			EasingMode = EasingMode.EaseInOut
		};
		Slash1Move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-300.0, toValue, TimeSpan.FromMilliseconds(520L))
		{
			EasingFunction = easingFunction
		});
		Slash2Move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-300.0, toValue, TimeSpan.FromMilliseconds(520L))
		{
			BeginTime = TimeSpan.FromMilliseconds(70L),
			EasingFunction = easingFunction
		});
		TimeSpan value = TimeSpan.FromMilliseconds(220L);
		IntroMark.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(260L))
		{
			BeginTime = value
		});
		BackEase easingFunction2 = new BackEase
		{
			EasingMode = EasingMode.EaseOut,
			Amplitude = 0.5
		};
		IntroMarkScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.92, 1.0, TimeSpan.FromMilliseconds(380L))
		{
			BeginTime = value,
			EasingFunction = easingFunction2
		});
		IntroMarkScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.92, 1.0, TimeSpan.FromMilliseconds(380L))
		{
			BeginTime = value,
			EasingFunction = easingFunction2
		});
		IntroMarkSkew.BeginAnimation(SkewTransform.AngleXProperty, new DoubleAnimation(-10.0, 0.0, TimeSpan.FromMilliseconds(380L))
		{
			BeginTime = value,
			EasingFunction = easingFunction2
		});
		DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(260L))
		{
			BeginTime = TimeSpan.FromMilliseconds(760L)
		};
		doubleAnimation.Completed += (object? _, EventArgs _) =>
		{
			Intro.Visibility = Visibility.Collapsed;
		};
		Intro.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
	}

	private void OnNav(object sender, RoutedEventArgs e)
	{
		if (PageHome == null)
		{
			return;
		}
		FrameworkElement frameworkElement;
		if (sender == NavShop)
		{
			frameworkElement = PageShop;
		}
		else if (sender == NavLibrary)
		{
			frameworkElement = PageLibrary;
		}
		else if (sender == NavLogs)
		{
			frameworkElement = PageLogs;
		}
		else if (sender == NavCareer)
		{
			frameworkElement = PageCareer;
		}
		else if (sender == NavSettings)
		{
			frameworkElement = PageSettings;
		}
		else if (sender == NavCredits)
		{
			frameworkElement = PageCredits;
		}
		else if (sender == NavHostFriends)
		{
			frameworkElement = PageHostFriends;
		}
		else if (sender == NavPatchNotes)
		{
			frameworkElement = PagePatchNotes;
		}
		else if (sender == NavReset)
		{
			frameworkElement = PageReset;
		}
		else if (sender == NavMods)
		{
			frameworkElement = PageMods;
		}
		else if (sender == NavGamble)
		{
			frameworkElement = PageGamble;
		}
		else
		{
			frameworkElement = ((sender == NavVbucks) ? ((FrameworkElement)PageVbucks) : ((FrameworkElement)PageHome));
		}
		FrameworkElement[] array = new FrameworkElement[13]
		{
			PageHome, PageShop, PageLibrary, PageLogs, PageSettings, PageCredits, PageCareer, PagePatchNotes, PageHostFriends, PageReset,
			PageMods, PageGamble, PageVbucks
		};
		foreach (FrameworkElement obj in array)
		{
			obj.Visibility = ((obj != frameworkElement) ? Visibility.Collapsed : Visibility.Visible);
		}
		ShowClassicHome(frameworkElement == PageHome);
		if (NavMore != null)
		{
			SideTabs.SetHolds(NavShop, holds: false);
			SideTabs.SetHolds(NavShop, sender == NavShop || InStore);
			ShowMoreTab();
			ShowStoreTabs();
		}
		if (frameworkElement == PageLogs)
		{
			LoadLogList();
		}
		if (frameworkElement == PageShop)
		{
			ShowShopSide("");
			LoadShopAsync();
		}
		else
		{
			StopEffectFilms();
		}
		if (frameworkElement == PageCareer)
		{
			CloseFriends();
			OpenCareerAsync();
		}
		else if (PageCareer != null)
		{
			StopCareer();
		}
		if (frameworkElement == PageMods)
		{
			OpenModsPageAsync();
		}
		else
		{
			CloseModDrawer();
		}
		if (frameworkElement == PageSettings)
		{
			TakeModsOutOfSettings();
			LoadModsAsync();
		}
		if (frameworkElement == PageCredits)
		{
			PlayCreditsAnimation();
		}
		if (frameworkElement == PageGamble)
		{
			OpenGambleAsync();
		}
		else
		{
			CloseGamble();
		}
		if (frameworkElement == PageVbucks)
		{
			OpenFreeVbucksAsync();
		}
		if (frameworkElement == PageHostFriends)
		{
			CloseFriends();
			OpenHostPage();
		}
		if (frameworkElement == PagePatchNotes)
		{
			OpenPatchNotes();
		}
		else
		{
			ClosePatchNotes();
		}
		if (frameworkElement == PageReset)
		{
			CloseFriends();
			OpenResetPage();
		}
		else
		{
			CloseResetPage();
		}
		if (frameworkElement == PageLibrary)
		{
			Dispatcher.BeginInvoke((Action)(() =>
			{
				LibraryScroll.ScrollToVerticalOffset(0.0);
			}), DispatcherPriority.Loaded);
		}
		if (!_settings.ReducedMotion)
		{
			TranslateTransform translateTransform = (TranslateTransform)(frameworkElement.RenderTransform = new TranslateTransform(0.0, 14.0));
			translateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14.0, 0.0, TimeSpan.FromMilliseconds(220L))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				}
			});
			frameworkElement.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180L)));
		}
	}

	private void UpdateGreeting()
	{
		bool flag = NameRule.IsMatch(_settings.PlayerName);
		NamePanel.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
		Greeting.Text = (flag ? ("Drop back in, " + _settings.PlayerName + ".") : "Drop back in.");
		RefreshAvatars();
		RefreshPlayerCardAsync();
	}

	private async void OnNameKey(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Return)
		{
			await TrySaveName(NameBox.Text);
		}
	}

	private async Task<bool> TrySaveName(string name)
	{
		name = name.Trim();
		string text = NameFilter.Problem(name);
		if (text != null)
		{
			ShowToast(text);
			return false;
		}
		if (!_renaming)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					goto IL_0087;
				}
			}
			if (!_playStarting || !NameRule.IsMatch(_settings.PlayerName))
			{
				if (name.Contains('@'))
				{
					ShowToast("Choose a player name without @.");
					return false;
				}
				_renaming = true;
				try
				{
					if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(15L))))
					{
						ShowToast("Backend unavailable. Your name was kept.");
						return false;
					}
					string text2 = await AccountRename.SyncAsync(_settings, BackendService.Port, name);
					if (text2 != null)
					{
						ShowToast(text2);
						return false;
					}
					UpdateGreeting();
					SyncPlayerAsync();
				}
				finally
				{
					_renaming = false;
					SettingsName.Text = _settings.PlayerName;
				}
				return true;
			}
		}
		goto IL_0087;
		IL_0087:
		ShowToast("Finish the current session before renaming.");
		return false;
	}

	private async void OnImportBuild(object sender, RoutedEventArgs e)
	{
		OpenFolderDialog openFolderDialog = new OpenFolderDialog
		{
			Title = "Pick your RewyndFN build folder"
		};
		if (openFolderDialog.ShowDialog(this) == true)
		{
			await LoadBuildAsync(openFolderDialog.FolderName, quiet: false);
		}
	}

	private void OnHomeLibraryCard(object sender, MouseButtonEventArgs e)
	{
		SeasonInfo season = _build?.Season;
		if ((object)season == null)
		{
			NavLibrary.IsChecked = true;
			return;
		}
		if (!_playStarting)
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					goto IL_0066;
				}
			}
			var (popup, rows) = PickerPopup((FrameworkElement)sender, 320.0);
			foreach (LibraryBuild entry in from item in _settings.Library
				where ReTilted.Launcher.Services.BuildDetector.Listed.Any((KnownBuild v) => v.Changelist == item.Changelist && v.Season == season.Number)
				orderby item.Changelist
				select item)
			{
				bool selected = Settings.SameRoot(entry.Root, _build.Root);
				PickerEntry(rows, popup, $"RewyndFN {entry.Version} - CL-{entry.Changelist}", selected ? "Current" : "Select", () =>
				{
					if (!selected && !_playStarting)
					{
						GameSession client2 = _client;
						if (client2 != null)
						{
							Process process2 = client2.Process;
							if (process2 != null && !process2.HasExited)
							{
								return;
							}
						}
						LoadBuildAsync(entry.Root, quiet: false);
					}
				}, selected);
			}
			PickerEntry(rows, popup, "Manage builds", "Library", () =>
			{
				NavLibrary.IsChecked = true;
			});
			popup.IsOpen = true;
			return;
		}
		goto IL_0066;
		IL_0066:
		ShowToast("Close the game before switching builds.");
	}

	private void OnHomeCreditsCard(object sender, MouseButtonEventArgs e)
	{
		NavCredits.IsChecked = true;
	}

	private async Task LoadBuildAsync(string folder, bool quiet)
	{
		if (_deletingBuild)
		{
			return;
		}
		if (_playStarting)
		{
			ShowToast("Wait for the current launch to finish.");
			return;
		}
		int selection = ++_selectionId;
		_libraryBusy = true;
		RefreshLibrary();
		BuildInfo info = null;
		try
		{
			info = await ReTilted.Launcher.Services.BuildDetector.DetectAsync(folder);
		}
		catch (Exception ex)
		{
			Log.Write("build check failed: " + ex.Message);
		}
		if (selection != _selectionId)
		{
			return;
		}
		_libraryBusy = false;
		if (info != null && !PlayableFiles(info.Root))
		{
			Log.Write("Missing local base game packages in " + info.Root);
			if (!quiet)
			{
				ShowToast("Missing game files. Choose the complete build with .pak files in FortniteGame\\Content\\Paks.");
			}
			RefreshLibrary(force: true);
			return;
		}
		if (info == null)
		{
			if (_build == null)
			{
				_buildProblem = Problem.NoBuild();
			}
			if (!quiet)
			{
				ShowToast("That folder has no FortniteGame\\Binaries\\Win64\\FortniteClient-Win64-Shipping.exe.");
			}
		}
		else
		{
			RememberBuild(info);
			string.Join(" and ", ReTilted.Launcher.Services.BuildDetector.Seasons.Select((SeasonProfile s) => s.Version));
			if (ReTilted.Launcher.Services.BuildDetector.IsRemoved(info.Changelist))
			{
				if (!quiet)
				{
					ShowToast("RewyndFN " + info.Version + " isn't supported. RewyndFN plays RewyndFN 1.1 to 14.60.");
				}
			}
			else if (!info.CanLaunch)
			{
				if (_build == null)
				{
					_buildProblem = Problem.WrongBuild(info.Label);
				}
				if (!quiet)
				{
					ShowToast("Added an unknown build (" + info.Label + "). RewyndFN can't tell which season it is.");
				}
			}
			else
			{
				GameSession client = _client;
				if (client != null)
				{
					Process process = client.Process;
					if (process != null && !process.HasExited && _build != null && _build.Root != info.Root)
					{
						if (!quiet)
						{
							ShowToast("RewyndFN " + info.Version + " added. Close the game to switch to it.");
						}
						goto IL_0439;
					}
				}
				if (_build != null && (_build.Changelist != info.Changelist || !string.Equals(_build.Root, info.Root, StringComparison.OrdinalIgnoreCase)))
				{
					StopHosts();
				}
				_librarySeason = int.MinValue;
				_build = info;
				BuildInputModRows();
				_buildProblem = null;
				_settings.BuildPath = info.Root;
				_settings.Save();
				try
				{
					GameSession.SelectBuild(info);
				}
				catch (Exception ex2)
				{
					Log.Write("build: couldn't select " + info.Root + " in the engine: " + ex2.Message);
				}
				if (!quiet)
				{
					ShowToast(info.IsSupported ? ("RewyndFN " + info.Version + " is now your active build.") : ("RewyndFN " + info.Version + " selected. It opens to the main menu for now; matches come once its match server is done."));
				}
				BackendService.UseSeason(info.PlayProfile);
				EnsureServer();
			}
		}
		goto IL_0439;
		IL_0439:
		RefreshStatus();
		RefreshLibrary(force: true);
	}

	private void EnsureServer()
	{
		EnsureHosts();
	}

	private async void OnPlay(object sender, RoutedEventArgs e)
	{
		if (_playStarting)
		{
			return;
		}
		if (_libraryBusy)
		{
			ShowToast("Wait for build detection to finish.");
			return;
		}
		_playStarting = true;
		PlayButton.IsEnabled = false;
		try
		{
			await PlayOnceAsync();
		}
		finally
		{
			_playStarting = false;
			RefreshStatus();
		}
	}

	private static bool HasSaveTheWorld(BuildInfo build)
	{
		try
		{
			if (!Version.TryParse(build.Version, out Version result) || result.Major < 3)
			{
				return true;
			}
			string path = System.IO.Path.Combine(build.Root, "FortniteGame", "Content", "Paks");
			if (!Directory.Exists(path) || !Directory.EnumerateFiles(path, "pakchunk0*.pak").Any())
			{
				return true;
			}
			return Directory.EnumerateFiles(path, (result.Major >= 8) ? "pakchunk11*.pak" : "pakchunk1-*.pak").Any();
		}
		catch (Exception ex)
		{
			Log.Write("save the world check: " + ex.Message);
			return true;
		}
	}

	private async Task PlayOnceAsync()
	{
		if (_renaming)
		{
			ShowToast("Wait for the name change to finish.");
			return;
		}
		bool flag = !NameRule.IsMatch(_settings.PlayerName);
		if (flag)
		{
			flag = !(await TrySaveName(NameBox.Text));
		}
		if (flag)
		{
			NameBox.Focus();
			return;
		}
		if (_resetRunning)
		{
			ShowToast("Wait for the profile reset to finish.");
			return;
		}
		if (_build == null)
		{
			ShowToast("Import your RewyndFN build first.");
			NavLibrary.IsChecked = true;
			return;
		}
		GameSession client = _client;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null && !process.HasExited)
			{
				ShowToast("RewyndFN is already running.");
				return;
			}
		}
		if (!PlayableFiles(_build.Root))
		{
			ShowToast("Base game files are missing. Select a complete build in Library.");
			return;
		}
		if (_settings.FriendAddress.Length == 0 && !_settings.HostServer)
		{
			_settings.HostServer = true;
			_loadingSettings = true;
			HostToggle.IsChecked = true;
			_loadingSettings = false;
			try
			{
				_settings.Save();
			}
			catch (Exception ex)
			{
				Log.Write("settings: " + ex.Message);
			}
			Log.Write("play: hosting was off and no friend's RewyndFN is joined, so it is on again: a match needs this PC's server");
			ShowToast("Match hosting was off. It's on again, so you can find a match.");
			EnsureHosts();
		}
		string launchToken = Token;
		if (AccountService.PlayingLocally && (_settings.FriendAddress.Length > 0 || AccountService.Current?.Id != _settings.ActiveUserId))
		{
			ShowToast("Use your online sign-in to join another host.");
			return;
		}
		flag = !AccountService.PlayingLocally && AccountService.ServerConfigured;
		if (flag)
		{
			flag = !(await SyncPlayerAsync(playCheck: true));
		}
		if (flag)
		{
			if (_sessionEnded)
			{
				return;
			}
			bool flag2 = await AccountService.ValidateAsync();
			if (_sessionEnded || Application.Current.MainWindow != this)
			{
				return;
			}
			if (!flag2 && !AccountService.SignedIn)
			{
				SignOutToGate();
				return;
			}
			if (!GoOffline())
			{
				ShowToast((_settings.FriendAddress.Length > 0) ? "You're offline, and a friend's RewyndFN needs the internet. Leave theirs to play on this PC." : "Could not verify your account. Reconnect and try Play again.");
				return;
			}
			launchToken = Token;
		}
		TamperWatch.FileCheck fileCheck = await Task.Run((Func<TamperWatch.FileCheck>)TamperWatch.CheckProgramFiles);
		if ((object)fileCheck != null && fileCheck.BlocksPlay)
		{
			_filesMissing = true;
			RefreshStatus();
			if (LauncherDialog.Ask(this, "Repair RewyndFN", "These files don't match this version of RewyndFN:\n" + string.Join("\n", from c in fileCheck.Changed.Take(6)
				select $"•  {c.File} ({c.Kind})") + "\n\nAntivirus is the usual reason: allow RewyndFN there first, or the files are removed again. Repair files then puts RewyndFN's signed files back, with the launcher open. Your settings and progress stay.", "Repair files", "Not now", LauncherDialog.Red))
			{
				await RepairFilesAsync();
			}
			return;
		}
		bool tryingChanged = false;
		if (!ExeCheck.Intact(_build.Exe))
		{
			tryingChanged = true;
			if (!LauncherDialog.Ask(this, "Changed game file", "RewyndFN " + _build.Version + "'s game file (FortniteClient-Win64-Shipping.exe) has been changed since Epic released it. Epic's copy protection usually closes a changed game a few seconds after it starts; the fix is putting the original exe back (reinstall this build).\n\nTry starting it anyway?", "Try anyway", "Cancel", LauncherDialog.Red))
			{
				return;
			}
			Log.Write("play: starting " + _build.Exe + " although it doesn't match Epic's signature (player chose to try)");
			_hostChangedBuild = true;
			EnsureServer();
		}
		if (BackendService.Current != BackendService.State.Ready)
		{
			PlayHint.Text = "Starting the backend...";
			ShowToast("Getting the backend ready...");
			if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(15L))))
			{
				ShowToast("The backend didn't start. Check the Logs page.");
				RefreshStatus();
				return;
			}
		}
		if (_build == null || _sessionEnded || launchToken != Token)
		{
			return;
		}
		string text = await AccountRename.SyncAsync(_settings, BackendService.Port);
		if (text != null)
		{
			ShowToast(text);
			RefreshStatus();
			return;
		}
		await RepairBrowserAsync(_build.Root);
		await OfferCheckoutAsync();
		if (_build == null || _sessionEnded || launchToken != Token)
		{
			return;
		}
		OpenFreeStoreAsync();
		if (!(await SkinsMatchFriendsAsync()))
		{
			RefreshStatus();
			return;
		}
		BuildInfo build = _build;
		if ((object)build != null && build.Changelist == 6165369)
		{
			await SyncCustomSkinsAsync(build.Root);
		}
		if (_settings.FriendAddress.Length == 0)
		{
			try
			{
				await GameMods.EnforceRulesAsync(BackendService.Port, CancellationToken.None);
			}
			catch (Exception ex2)
			{
				Log.Write("rules: " + ex2.Message);
			}
		}
		try
		{
			PlayLabel.Text = "STARTING";
			if (!HasSaveTheWorld(_build))
			{
				ShowToast("This copy of " + _build.Version + " only has Battle Royale. Picking Save the World in it says the content isn't ready, and then the game closes.");
			}
			PlayButton.IsEnabled = false;
			BuildInfo build2 = _build;
			Settings settings = _settings;
			if (!IsLoaded || _sessionEnded || launchToken != Token)
			{
				return;
			}
			_client = await Task.Run(() => GameSession.StartClientAsync(build2, settings));
			if (!IsLoaded || _sessionEnded || launchToken != Token)
			{
				_client.Stop();
				return;
			}
			_playing.Restart();
			_client.Exited += (GameSession ended) =>
			{
				Dispatcher.BeginInvoke(DispatcherPriority.Send, (Action)(() =>
				{
					if (_client == ended && IsLoaded)
					{
						_client = null;
						StopLivePresence();
						StopGameExtras();
						UpdatePlaytime(finish: true);
						RefreshStatus();
						SyncPlayerAsync(playCheck: false, saveStats: true);
						RefreshPlayerCardAsync();
						ReportCorruptPak();
					}
				}));
			};
			StartGameExtras();
			if (tryingChanged)
			{
				TrustIfItRunsAsync(_client, _build.Exe);
			}
			_startProblem = null;
			ShowToast("Starting RewyndFN...");
			SayLiveEvent();
		}
		catch (Exception ex3)
		{
			Log.Write($"client start failed: {ex3}");
			MainWindow mainWindow = this;
			object startProblem;
			if (ex3 is DllException ex4)
			{
				DllTrouble trouble = ex4.Trouble;
				if ((object)trouble != null)
				{
					startProblem = Problem.FromDll(trouble, _filesMissing);
					goto IL_0bd8;
				}
			}
			startProblem = ((ex3 is InvalidOperationException) ? new Problem("RewyndFN didn't start.", ex3.Message) : Problem.FromGameStart(ex3));
			goto IL_0bd8;
			IL_0bd8:
			mainWindow._startProblem = (Problem?)startProblem;
		}
		RefreshStatus();
	}

	private void OnCloseGame(object sender, RoutedEventArgs e)
	{
		_client?.Stop();
	}

	private void ShowCloseTab(bool running)
	{
		bool flag = CloseRewyndFNTab.Visibility == Visibility.Visible;
		if (running == flag)
		{
			return;
		}
		CubicEase easingFunction = new CubicEase
		{
			EasingMode = EasingMode.EaseOut
		};
		TimeSpan timeSpan = TimeSpan.FromMilliseconds(380L);
		if (running)
		{
			CloseRewyndFNTab.Visibility = Visibility.Visible;
			CloseTabSlide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-220.0, 0.0, timeSpan)
			{
				EasingFunction = easingFunction
			});
			CloseRewyndFNTab.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, timeSpan));
			return;
		}
		DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(220L));
		doubleAnimation.Completed += (object? _, EventArgs _) =>
		{
			GameSession client = _client;
			if (client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					return;
				}
			}
			CloseRewyndFNTab.Visibility = Visibility.Collapsed;
		};
		CloseTabSlide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0.0, -220.0, TimeSpan.FromMilliseconds(220L)));
		CloseRewyndFNTab.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
	}

	private Task PollServersAsync()
	{
		_serverState = ServerStateNow();
		RefreshStatus();
		return Task.CompletedTask;
	}

	private void LogServerNotes()
	{
		foreach (ServerSlotView slot in HostRuntime.Host.Servers.Slots)
		{
			int num = (slot.ProcessId.HasValue ? (HostRuntime.Host.ServerPlayers(slot)?.Current ?? 0) : 0);
			if (_slotSeen.TryGetValue(slot.Instance, out (int, int, int) value) && slot.Restarts > value.Item1 && value.Item2 > 0)
			{
				Log.Write($"servers: match server {slot.Instance} (pid {value.Item3}) stopped during a match with {value.Item2} player(s); its log is Server_log_{value.Item3}.txt");
				ShowToast($"The match server stopped during your match, so the game shows \"timing out\". Leave the match; a new server is starting. (Its log: Server_log_{value.Item3}.txt)");
			}
			_slotSeen[slot.Instance] = (slot.Restarts, slot.ProcessId.HasValue ? num : value.Item2, slot.ProcessId ?? value.Item3);
		}
		string text = string.Join(" | ", HostRuntime.Host.Servers.Slots.Select((ServerSlotView slot) => $"#{slot.Instance} {slot.State} pid={slot.ProcessId?.ToString() ?? "-"} restarts={slot.Restarts}"));
		if (!(text == _lastServerNotes))
		{
			_lastServerNotes = text;
			string value2 = string.Join(" | ", HostRuntime.Host.Servers.Slots.Select((ServerSlotView slot) => slot.Note));
			Log.Write($"servers: enabled={HostRuntime.Host.Servers.Enabled} {((text.Length == 0) ? "(no slots)" : text)} ({value2})");
			string root = _build?.Root;
			Task.Run(() =>
			{
				Log.MirrorEngineLogs(root);
			});
		}
	}

	private void RefreshStatus()
	{
		Brush brush = (Brush)FindResource("GoodBrush");
		Brush brush2 = (Brush)FindResource("DangerBrush");
		Brush brush3 = (Brush)FindResource("MutedBrush");
		Brush brush4 = (Brush)FindResource("AccentBrush");
		Ellipse backendDot = BackendDot;
		backendDot.Fill = BackendService.Current switch
		{
			BackendService.State.Ready => brush, 
			BackendService.State.Failed => brush2, 
			BackendService.State.Starting => brush4, 
			_ => brush3, 
		};
		BackendText.ToolTip = BackendService.Detail;
		TextBlock backendText = BackendText;
		string text;
		if (BackendService.Current == BackendService.State.Ready)
		{
			text = "Backend online";
		}
		else
		{
			text = (string.IsNullOrEmpty(BackendService.Detail) ? "Backend" : BackendService.Detail);
		}
		backendText.Text = text;
		bool hostingAny = HostingAny;
		ServerText.ToolTip = null;
		if (_settings.FriendAddress.Length > 0)
		{
			ServerDot.Fill = ((BackendService.Current == BackendService.State.Ready) ? brush : brush3);
			ServerText.Text = "Playing on " + _settings.FriendName + "'s RewyndFN";
			ServerText.ToolTip = _settings.FriendName + " runs the match server. Both of you need the same RewyndFN version selected.";
		}
		else
		{
			BuildInfo build = _build;
			if ((object)build != null && !build.IsSupported)
			{
				ServerDot.Fill = brush3;
				ServerText.Text = "Menu only";
				ServerText.ToolTip = "Missions are unavailable on this test build. Select another build to play.";
			}
			else if (!_settings.HostServer)
			{
				ServerDot.Fill = brush3;
				ServerText.Text = "Not hosting";
			}
			else if (_serverState == "available")
			{
				ServerDot.Fill = brush;
				ServerText.Text = "Match server ready";
			}
			else if (_serverState == "inMatch")
			{
				ServerDot.Fill = brush4;
				ServerText.Text = "Match in progress";
			}
			else if (_serverState == "ticket")
			{
				ServerDot.Fill = brush4;
				ServerText.Text = "Waiting for matchmaking ticket";
			}
			else if (hostingAny)
			{
				ServerDot.Fill = brush4;
				ServerText.Text = "Match server starting";
			}
			else
			{
				string text2 = HostRuntime.Host.Servers.Slots.Select((ServerSlotView slot) => slot.Note).FirstOrDefault((string n) => !string.IsNullOrWhiteSpace(n));
				ServerDot.Fill = ((text2 != null) ? brush2 : brush3);
				ServerText.Text = ((text2 != null) ? ("Match server: " + text2) : "Match server off");
				ServerText.ToolTip = text2;
			}
		}
		UpdateClassicLights();
		LogServerNotes();
		BuildDot.Fill = ((_build != null) ? brush : brush3);
		BuildText.Text = ((_build != null) ? ("RewyndFN " + _build.Label) : "No build imported");
		SeasonProfile seasonProfile = _build?.PlayProfile ?? ReTilted.Launcher.Services.BuildDetector.Seasons[0];
		CardSeasonShort.Text = seasonProfile.Display;
		SetArt(CardSeasonArt, seasonProfile.KeyArt);
		SetArt(BannerArt, seasonProfile.KeyArt.Replace("keyart-", "hero-"));
		MaybeLoadHomeShop();
		RefreshLibrary();
		GameSession client = _client;
		int num;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null)
			{
				num = ((!process.HasExited) ? 1 : 0);
				goto IL_0412;
			}
		}
		num = 0;
		goto IL_0412;
		IL_05f7:
		bool flag;
		if (flag && _settings.DiscordStatus)
		{
			StartLivePresence(seasonProfile.Display);
		}
		else
		{
			StopLivePresence();
		}
		UpdateCrosshair();
		UpdateFirstMatch(_build != null);
		return;
		IL_0412:
		flag = (byte)num != 0;
		PlayLabel.Text = (flag ? "IN GAME" : "LAUNCH");
		PlayButton.IsEnabled = !flag && !_playStarting;
		SetGlow(!flag && _build != null && BackendService.Current == BackendService.State.Ready);
		CloseGameButton.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		ShowCloseTab(flag);
		RefreshLook(flag, seasonProfile);
		RefreshCustomSkins();
		TextBlock playHint = PlayHint;
		object text4;
		if (!flag)
		{
			string text3 = LiveEvents.NameOf(_build?.Changelist);
			text4 = ((text3 != null) ? ("Live event: " + text3) : "");
		}
		else
		{
			text4 = "Have fun.";
		}
		playHint.Text = (string)text4;
		NoteDllTrouble();
		ShowProblem(((_filesMissing && BackendService.Problem != null) ? FilesProblem() : BackendService.Problem) ?? DllProblem() ?? (_filesMissing ? FilesProblem() : null) ?? _buildProblem ?? ((_build == null) ? Problem.NoBuild() : null) ?? _startProblem);
		if (flag)
		{
			LivePresence.Text livePresence = _livePresence;
			if ((object)livePresence != null)
			{
				DiscordPresence.Update(livePresence.Details, livePresence.State, livePresence.Small, livePresence.PartySize, livePresence.PartyMax);
				goto IL_05f7;
			}
		}
		DiscordPresence.Update(flag ? ("Playing " + seasonProfile.Display) : "In the launcher", NameRule.IsMatch(_settings.PlayerName) ? ("as " + _settings.PlayerName) : "");
		goto IL_05f7;
	}

	private void StartTesterRevalidation()
	{
		DispatcherTimer timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMinutes(10L)
		};
		timer.Tick += async (object? _, EventArgs _) =>
		{
			var (grant, denial) = await LauncherAccess.RequestAsync();
			if (grant != null)
			{
				App.TesterGrant = grant;
			}
			else
			{
				if (denial.Reason == "unverifiable")
				{
					LauncherAccess.Grant testerGrant = App.TesterGrant;
					if ((object)testerGrant != null && testerGrant.Expires > DateTimeOffset.UtcNow.AddMinutes(1.0))
					{
						Log.Write("access: couldn't recheck; the current token still has a few minutes, trying again shortly");
						timer.Interval = TimeSpan.FromMinutes(1L);
						return;
					}
				}
				timer.Stop();
				Log.Write("access: Tester session ended (" + denial.Reason + ")");
				GameSession.StopAll();
				Hide();
				AccessDeniedWindow accessDeniedWindow = new AccessDeniedWindow(denial);
				Application.Current.MainWindow = accessDeniedWindow;
				accessDeniedWindow.Show();
			}
		};
		timer.Start();
	}

	private async Task TrustIfItRunsAsync(GameSession session, string exe)
	{
		await Task.Delay(TimeSpan.FromSeconds(90L));
		if (session.Process.HasExited)
		{
			return;
		}
		try
		{
			string text = ExeCheck.KeyOf(exe);
			ExeCheck.Trusted.Add(text);
			if (!_settings.TrustedExes.Contains(text, StringComparer.OrdinalIgnoreCase))
			{
				_settings.TrustedExes.Add(text);
			}
			_settings.Save();
			Log.Write("exe check: " + exe + " ran 90 s without crashing, marked Ready to play");
			ShowToast("RewyndFN " + _build?.Version + " runs fine: it's marked Ready to play now.");
			RefreshLibrary();
		}
		catch (Exception ex)
		{
			Log.Write("exe check: " + ex.Message);
		}
	}

	private void StopLivePresence()
	{
		_presenceTimer?.Stop();
		_presenceTimer = null;
		_livePresence = null;
	}

	private void StartLivePresence(string season)
	{
		DispatcherTimer timer;
		GameSession client;
		int missed;
		if (_presenceTimer == null)
		{
			DispatcherTimer dispatcherTimer = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(10L)
			};
			DispatcherTimer dispatcherTimer2 = dispatcherTimer;
			_presenceTimer = dispatcherTimer;
			timer = dispatcherTimer2;
			client = _client;
			missed = 0;
			timer.Tick += async (object? _, EventArgs _) =>
			{
				await ReadAsync();
			};
			ReadAsync();
		}
		async Task ReadAsync()
		{
			timer.Stop();
			if (timer == _presenceTimer && client == _client && client != null)
			{
				Process process = client.Process;
				if (process != null && !process.HasExited)
				{
					string player = _settings.PlayerName;
					LivePresence.Text text = await LivePresence.ReadAsync(BackendService.Port, player, season);
					if (timer == _presenceTimer && client == _client && IsLoaded && !client.Process.HasExited)
					{
						timer.Start();
						if (!(player != _settings.PlayerName))
						{
							if (text != null)
							{
								missed = 0;
								_livePresence = text;
								DiscordPresence.Update(text.Details, text.State, text.Small, text.PartySize, text.PartyMax);
							}
							else if (++missed >= 3)
							{
								_livePresence = null;
								DiscordPresence.Update("Playing " + season, "as " + player);
							}
						}
					}
				}
			}
		}
	}

	private static void SetArt(Image img, string file)
	{
		string text = "Assets/" + file;
		if (img.Tag as string == text)
		{
			return;
		}
		img.Tag = text;
		try
		{
			img.Source = new BitmapImage(new Uri("pack://application:,,,/" + text));
		}
		catch (IOException ex)
		{
			Log.Write("art: " + ex.Message);
		}
	}

	private void LoadSettingsIntoUi()
	{
		_loadingSettings = true;
		SettingsName.Text = _settings.PlayerName;
		HostToggle.IsChecked = _settings.HostServer;
		FastRequeueToggle.IsChecked = _settings.FastRequeue;
		WindowedToggle.IsChecked = _settings.Windowed;
		ServerWindowToggle.IsChecked = _settings.ShowServerWindow;
		MotionToggle.IsChecked = _settings.ReducedMotion;
		ExtraArgsBox.Text = _settings.ExtraClientArgs;
		PlaylistPicker.SelectedItem = PlaylistPicker.Items.OfType<ComboBoxItem>().FirstOrDefault((ComboBoxItem i) => (string)i.Tag == _settings.Playlist) ?? PlaylistPicker.Items[0];
		AboutText.Text = "RewyndFN " + typeof(App).Assembly.GetName().Version?.ToString(3) + " · Data in " + Paths.Data;
		DiscordToggle.IsChecked = _settings.DiscordStatus;
		UnlockToggle.IsChecked = _settings.UnlockAll;
		KeepLevelToggle.IsChecked = _settings.FullLockerKeepLevel;
		BothStylesToggle.IsChecked = _settings.BothAgentStyles;
		DefaultSkinsToggle.IsChecked = _settings.DefaultSkins;
		CrosshairToggle.IsChecked = _settings.CrosshairEnabled;
		CrosshairHexBox.Text = _settings.CrosshairColor;
		CrosshairSizeSlider.Value = _settings.CrosshairSize;
		CrosshairGapSlider.Value = _settings.CrosshairGap;
		CrosshairDotToggle.IsChecked = _settings.CrosshairDot;
		UpdateCrosshairPreview();
		CreditsVersion.Text = "RewyndFN " + typeof(App).Assembly.GetName().Version?.ToString(3);
		BuildProfilePickers();
		BuildThemeEditor();
		RefreshSeason();
		_loadingSettings = false;
	}

	private static ControlTemplate SwatchTemplate()
	{
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory.SetValue(UIElement.RenderTransformProperty, new SkewTransform(-12.0, 0.0));
		frameworkElementFactory.SetValue(UIElement.RenderTransformOriginProperty, new Point(0.5, 0.5));
		controlTemplate.VisualTree = frameworkElementFactory;
		return controlTemplate;
	}

	private async void OnSettingsChanged(object sender, RoutedEventArgs e)
	{
		if (!_loadingSettings && PlaylistPicker != null)
		{
			if (sender == SettingsName && SettingsName.Text.Trim() != _settings.PlayerName)
			{
				await TrySaveName(SettingsName.Text);
			}
			if (sender == HostToggle)
			{
				_settings.HostServer = HostToggle.IsChecked == true;
			}
			else if (sender == FastRequeueToggle)
			{
				_settings.FastRequeue = FastRequeueToggle.IsChecked == true;
				_settings.FastRequeueOptIn = _settings.FastRequeue;
				HostRuntime.Host.SetFastRequeue(_settings.FastRequeue);
			}
			else if (sender == WindowedToggle)
			{
				_settings.Windowed = WindowedToggle.IsChecked == true;
			}
			else if (sender == ServerWindowToggle)
			{
				_settings.ShowServerWindow = ServerWindowToggle.IsChecked == true;
			}
			else if (sender == MotionToggle)
			{
				_settings.ReducedMotion = MotionToggle.IsChecked == true;
				UpdateDemoMotion();
				RefreshSeason();
			}
			else if (sender == DiscordToggle)
			{
				_settings.DiscordStatus = DiscordToggle.IsChecked == true;
				DiscordPresence.SetEnabled(_settings.DiscordStatus);
			}
			else if (sender == ExtraArgsBox)
			{
				_settings.ExtraClientArgs = ExtraArgsBox.Text.Trim();
			}
			else if (sender == PlaylistPicker && PlaylistPicker.SelectedItem is ComboBoxItem comboBoxItem)
			{
				_settings.Playlist = (string)comboBoxItem.Tag;
			}
			_settings.Save();
			EnsureServer();
			RefreshStatus();
		}
	}

	private async void OnDefaultSkins(object sender, RoutedEventArgs e)
	{
		if (!_loadingSettings)
		{
			await ApplyDefaults(DefaultSkinsToggle.IsChecked == true);
		}
	}

	private async Task ApplyDefaults(bool enabled)
	{
		DefaultSkinsToggle.IsEnabled = false;
		try
		{
			if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromSeconds(20L))))
			{
				throw new TimeoutException("Local backend unavailable");
			}
			await PlayerApi.SetDefaultSkinsAsync(_settings.PlayerName, enabled);
			if (_settings.DefaultSkins != enabled)
			{
				_settings.DefaultSkins = enabled;
				_settings.Save();
				ShowToast("Default skins updated. Sign in again to refresh the locker.");
			}
		}
		catch (Exception ex)
		{
			Log.Write($"Default skins failed {ex.GetType().Name} {(ex as HttpRequestException)?.StatusCode}");
			DefaultSkinsToggle.IsChecked = _settings.DefaultSkins;
			ShowToast("Could not update default skins. Check the local backend.");
		}
		finally
		{
			DefaultSkinsToggle.IsEnabled = true;
		}
	}

	private void OnKeepLevel(object sender, RoutedEventArgs e)
	{
		if (!_loadingSettings)
		{
			_settings.FullLockerKeepLevel = (BackendService.KeepLevel = KeepLevelToggle.IsChecked == true);
			_settings.Save();
			if (_settings.UnlockAll)
			{
				BackendService.SetUnlockAll(on: true, _settings.PlayerName);
			}
			ShowToast(_settings.FullLockerKeepLevel ? "Every cosmetic, your own level and pass. Sign in again in game." : "The full locker gives max level and a full pass again. Sign in again in game.");
		}
	}

	private async void OnBothStyles(object sender, RoutedEventArgs e)
	{
		if (!_loadingSettings)
		{
			_settings.BothAgentStyles = BothStylesToggle.IsChecked == true;
			_settings.Save();
			MainWindow mainWindow = this;
			string text;
			if (await GameMods.SetBothAgentStylesAsync(BackendService.Port, _settings.BothAgentStyles))
			{
				text = (_settings.BothAgentStyles ? "Finish one side and both styles are yours. Sign in again in game." : "An agent is Ghost or Shadow again. Styles you have stay yours.");
			}
			else
			{
				text = "Saved. It applies once the backend runs.";
			}
			mainWindow.ShowToast(text);
		}
	}

	private void OnUnlockToggle(object sender, RoutedEventArgs e)
	{
		if (!_loadingSettings)
		{
			_settings.UnlockAll = UnlockToggle.IsChecked == true;
			_settings.Save();
			BackendService.SetUnlockAll(_settings.UnlockAll, _settings.PlayerName);
			string text;
			if (_settings.UnlockAll)
			{
				text = (_settings.FullLockerKeepLevel ? "Full locker on, with your own level and pass." : "Full locker on. Your own level and pass are kept for when you turn it off.");
			}
			else
			{
				text = "Full locker off. Your own level, pass and rewards are back. Sign in again in game.";
			}
			ShowToast(text);
		}
	}

	private void UpdateCrosshair()
	{
		UpdateCrosshairPreview();
		GameSession client = _client;
		if (client != null)
		{
			Process process = client.Process;
			if (process != null && !process.HasExited && _settings.CrosshairEnabled)
			{
				if (_crosshair == null)
				{
					CrosshairWindow overlay = new CrosshairWindow();
					overlay.Closed += (object? _, EventArgs _) =>
					{
						if (_crosshair == overlay)
						{
							_crosshair = null;
						}
					};
					_crosshair = overlay;
				}
				try
				{
					if (!_crosshair.IsVisible)
					{
						_crosshair.Show();
					}
					nint gameWindow = IntPtr.Zero;
					try
					{
						GameSession client2 = _client;
						if (client2 != null)
						{
							process = client2.Process;
							if (process != null && !process.HasExited)
							{
								client2.Process.Refresh();
								gameWindow = client2.Process.MainWindowHandle;
							}
						}
					}
					catch
					{
					}
					_crosshair.Apply(_settings.CrosshairColor, _settings.CrosshairSize, _settings.CrosshairGap, _settings.CrosshairDot, gameWindow);
					return;
				}
				catch (InvalidOperationException ex)
				{
					Log.Write("crosshair: " + ex.Message);
					_crosshair = null;
					return;
				}
			}
		}
		_crosshair?.Close();
		_crosshair = null;
	}

	private void OnCrosshairChanged(object sender, RoutedEventArgs e)
	{
		if (!_loadingSettings)
		{
			_settings.CrosshairEnabled = CrosshairToggle.IsChecked == true;
			_settings.CrosshairDot = CrosshairDotToggle.IsChecked == true;
			_settings.Save();
			UpdateCrosshair();
		}
	}

	private void OnCrosshairHex(object sender, RoutedEventArgs e)
	{
		string text = CrosshairHexBox.Text.Trim();
		if (!text.StartsWith('#'))
		{
			text = "#" + text;
		}
		if (Regex.IsMatch(text, "^#[0-9A-Fa-f]{6}$"))
		{
			_settings.CrosshairColor = text.ToUpperInvariant();
			_settings.Save();
			UpdateCrosshair();
		}
		else
		{
			CrosshairHexBox.Text = _settings.CrosshairColor;
		}
	}

	private void OnCrosshairHexKey(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Return)
		{
			OnCrosshairHex(sender, e);
		}
	}

	private void OnCrosshairSlider(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (!_loadingSettings && IsLoaded)
		{
			_settings.CrosshairSize = (int)Math.Round(CrosshairSizeSlider.Value);
			_settings.CrosshairGap = (int)Math.Round(CrosshairGapSlider.Value);
			_settings.Save();
			UpdateCrosshair();
		}
	}

	private static string LogPathFor(string tag)
	{
		switch (tag)
		{
		case "LAUNCHER":
			return System.IO.Path.Combine(Paths.Logs, "launcher.log");
		case "ENGINE":
			return System.IO.Path.Combine(HostRuntime.Host.Paths.Logs, "Launcher.log");
		case "BACKEND":
			return System.IO.Path.Combine(HostRuntime.Host.Paths.Logs, "Backend.log");
		default:
		{
			InlineArray5<string> buffer = default;
			buffer[0] = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			buffer[1] = "FortniteGame";
			buffer[2] = "Saved";
			buffer[3] = "Logs";
			buffer[4] = "FortniteGame.log";
			return System.IO.Path.Combine(buffer);
		}
		}
	}

	private void ReportCorruptPak()
	{
		try
		{
			string path = LogPathFor("REWYNDFN");
			if (!File.Exists(path) || DateTime.Now - File.GetLastWriteTime(path) > TimeSpan.FromMinutes(5L))
			{
				return;
			}
			List<string> source = ReadTail(path, 60);
			if (source.Any((string l) => l.Contains("corrupted or tampered", StringComparison.OrdinalIgnoreCase) || l.Contains("Index offset for pak file", StringComparison.OrdinalIgnoreCase)))
			{
				string text = source.LastOrDefault((string l) => l.StartsWith("Mounting pak file", StringComparison.OrdinalIgnoreCase));
				string text2 = ((text != null) ? System.IO.Path.GetFileName(text.Trim().TrimEnd('.')) : "one of its .pak files");
				MessageBox.Show(this, "This RewyndFN build has a damaged game file: " + text2 + "\n\nIt was most likely cut off or corrupted while downloading. Remove the build in Library and download it again (or replace that file from a good copy).", "Damaged game file", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			}
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
		}
	}

	private static List<string> ReadTail(string path, int count)
	{
		Queue<string> queue = new Queue<string>(count);
		using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		bool flag = fileStream.Length > 524288;
		if (flag)
		{
			fileStream.Seek(-524288L, SeekOrigin.End);
		}
		using StreamReader streamReader = new StreamReader(fileStream);
		if (flag)
		{
			streamReader.ReadLine();
		}
		while (true)
		{
			string text = streamReader.ReadLine();
			if (text == null)
			{
				break;
			}
			if (queue.Count == count)
			{
				queue.Dequeue();
			}
			queue.Enqueue(text);
		}
		return queue.ToList();
	}

	private static string WithoutAddresses(string text)
	{
		return Addresses.Replace(text, "[address hidden]");
	}

	private static List<string> CrashedLogs()
	{
		List<string> list = new List<string>();
		HashSet<string> hashSet = new HashSet<string>();
		try
		{
			DirectoryInfo directoryInfo = new DirectoryInfo(HostRuntime.Host.Paths.ReTiltedLogs);
			if (!directoryInfo.Exists)
			{
				return list;
			}
			foreach (FileInfo item in (from f in directoryInfo.EnumerateFiles("*_log_*.txt")
				where !f.Name.StartsWith("Redirect", StringComparison.OrdinalIgnoreCase) && f.LastWriteTime > DateTime.Now.AddDays(-1.0)
				orderby f.LastWriteTimeUtc descending
				select f).Take(40))
			{
				if (list.Count == 3)
				{
					break;
				}
				string text = ReadTail(item.FullName, 120).FirstOrDefault((string l) => l.Contains("[Error] Exception ") || l.Contains("[Fatal]") || l.Contains("The process is ending") || l.Contains("fatal error", StringComparison.OrdinalIgnoreCase));
				if (text != null)
				{
					string value = Regex.Match(text, "[\\w-]+\\.(?:dll|exe)\\+0x[0-9A-Fa-f]+").Value;
					if (hashSet.Add((value.Length > 0) ? value : text.Substring(Math.Min(15, text.Length))))
					{
						list.Add(item.FullName);
					}
				}
			}
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
		}
		return list;
	}

	private string BuildFeed()
	{
		StringBuilder stringBuilder = new StringBuilder();
		string[] feedSources = FeedSources;
		foreach (string text in feedSources)
		{
			string path = LogPathFor(text);
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder2);
			handler.AppendLiteral("──── ");
			handler.AppendFormatted(text);
			handler.AppendLiteral(" ────");
			stringBuilder3.AppendLine(ref handler);
			try
			{
				if (!File.Exists(path))
				{
					stringBuilder.AppendLine("(nothing here yet)");
					continue;
				}
				foreach (string item in ReadTail(path, 160))
				{
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder4 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(3, 2, stringBuilder2);
					handler.AppendLiteral("[");
					handler.AppendFormatted(text);
					handler.AppendLiteral("] ");
					handler.AppendFormatted(item.TrimEnd());
					stringBuilder4.AppendLine(ref handler);
				}
			}
			catch (Exception ex)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder5 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(19, 2, stringBuilder2);
				handler.AppendLiteral("(could not read ");
				handler.AppendFormatted(text.ToLowerInvariant());
				handler.AppendLiteral(": ");
				handler.AppendFormatted(ex.Message);
				handler.AppendLiteral(")");
				stringBuilder5.AppendLine(ref handler);
			}
			stringBuilder.AppendLine();
		}
		foreach (string item2 in CrashedLogs())
		{
			string fileNameWithoutExtension = System.IO.Path.GetFileNameWithoutExtension(item2);
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder6 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(17, 1, stringBuilder2);
			handler.AppendLiteral("──── CRASH: ");
			handler.AppendFormatted(fileNameWithoutExtension);
			handler.AppendLiteral(" ────");
			stringBuilder6.AppendLine(ref handler);
			try
			{
				foreach (string item3 in ReadTail(item2, 70))
				{
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder7 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, stringBuilder2);
					handler.AppendLiteral("[CRASH] ");
					handler.AppendFormatted(item3.TrimEnd());
					stringBuilder7.AppendLine(ref handler);
				}
			}
			catch (Exception ex2)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder8 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder2);
				handler.AppendLiteral("(could not read it: ");
				handler.AppendFormatted(ex2.Message);
				handler.AppendLiteral(")");
				stringBuilder8.AppendLine(ref handler);
			}
			stringBuilder.AppendLine();
		}
		return WithoutAddresses(stringBuilder.ToString());
	}

	private void LoadLogList()
	{
		LoadFeed(scrollToEnd: true);
	}

	private void LoadFeed(bool scrollToEnd)
	{
		string text = BuildFeed();
		if (!(text == _lastLogText))
		{
			double verticalOffset = LogView.VerticalOffset;
			_lastLogText = text;
			LogView.Text = text;
			LogMeta.Text = $"{text.Count((char c) => c == '\n'):N0} lines · {DateTime.Now:HH:mm:ss}";
			if (scrollToEnd)
			{
				LogView.ScrollToEnd();
			}
			else
			{
				LogView.ScrollToVerticalOffset(verticalOffset);
			}
		}
	}

	private void RefreshOpenLog()
	{
		if (PageLogs != null && PageLogs.Visibility == Visibility.Visible)
		{
			LoadFeed(FollowLog.IsChecked == true);
		}
	}

	private void OnCopyLog(object sender, RoutedEventArgs e)
	{
		try
		{
			Clipboard.SetText(LogView.Text ?? "");
			ShowToast("Logs copied. Paste them to a dev.");
		}
		catch
		{
			ShowToast("Could not copy the logs.");
		}
	}

	private static void AddLog(ZipArchive archive, string path, string tag)
	{
		try
		{
			using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			using StreamReader streamReader = new StreamReader(stream);
			using StreamWriter streamWriter = new StreamWriter(archive.CreateEntry(System.IO.Path.GetFileName(path)).Open());
			while (true)
			{
				string text = streamReader.ReadLine();
				if (text != null)
				{
					streamWriter.WriteLine(WithoutAddresses(text));
					continue;
				}
				break;
			}
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			Log.Write("logs: skipped " + tag + ": " + ex.Message);
		}
	}

	private void OnSaveLogs(object sender, RoutedEventArgs e)
	{
		try
		{
			string text = System.IO.Path.Combine(Paths.Logs, $"rewyndhq-logs-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
			using (ZipArchive archive = ZipFile.Open(text, ZipArchiveMode.Create))
			{
				string[] feedSources = FeedSources;
				foreach (string tag in feedSources)
				{
					string path = LogPathFor(tag);
					if (File.Exists(path))
					{
						AddLog(archive, path, tag);
					}
				}
				foreach (string item in CrashedLogs())
				{
					AddLog(archive, item, "crash");
				}
				if (File.Exists(Paths.SettingsFile))
				{
					AddLog(archive, Paths.SettingsFile, "settings");
				}
			}
			ShowToast("Saved a log bundle. Send that zip to a dev.");
			Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + text + "\"")
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("logs: bundle failed: " + ex.Message);
			ShowToast("Couldn't save the log bundle.");
		}
	}

	private void OnShowLogs(object sender, RoutedEventArgs e)
	{
		NavLogs.IsChecked = true;
	}

	private void OnOpenLogs(object sender, RoutedEventArgs e)
	{
		Process.Start(new ProcessStartInfo(Paths.Logs)
		{
			UseShellExecute = true
		});
	}

	private void OnMinimize(object sender, RoutedEventArgs e)
	{
		WindowState = WindowState.Minimized;
	}

	private void OnMaximize(object sender, RoutedEventArgs e)
	{
		if (_fullScreen)
		{
			OnFullScreen(sender, e);
		}
		else
		{
			WindowState = ((WindowState != WindowState.Maximized) ? WindowState.Maximized : WindowState.Normal);
		}
	}

	private void OnFullScreen(object sender, RoutedEventArgs e)
	{
		if (!_fullScreen)
		{
			_restoreState = WindowState;
			_restoreBounds = ((WindowState == WindowState.Normal) ? new Rect(Left, Top, Width, Height) : RestoreBounds);
			Rect rect = MonitorBounds();
			_fullScreen = true;
			WindowState = WindowState.Normal;
			ResizeMode = ResizeMode.NoResize;
			Left = rect.Left;
			Top = rect.Top;
			Width = rect.Width;
			Height = rect.Height;
			Topmost = true;
			Root.Margin = new Thickness(0.0);
			ShowToast("Full screen. Press F11 or Esc to leave.");
		}
		else
		{
			_fullScreen = false;
			Topmost = false;
			ResizeMode = ResizeMode.CanResize;
			Left = _restoreBounds.Left;
			Top = _restoreBounds.Top;
			Width = _restoreBounds.Width;
			Height = _restoreBounds.Height;
			WindowState = _restoreState;
		}
	}

	[DllImport("user32.dll")]
	private static extern nint MonitorFromWindow(nint hwnd, uint flags);

	[DllImport("user32.dll")]
	private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

	private Rect MonitorBounds()
	{
		nint handle = new WindowInteropHelper(this).Handle;
		MonitorInfo info = new MonitorInfo
		{
			Size = Marshal.SizeOf<MonitorInfo>()
		};
		if (!GetMonitorInfo(MonitorFromWindow(handle, 2u), ref info))
		{
			return new Rect(0.0, 0.0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
		}
		Matrix matrix = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
		Point point = matrix.Transform(new Point(info.Monitor.Left, info.Monitor.Top));
		Point point2 = matrix.Transform(new Point(info.Monitor.Right, info.Monitor.Bottom));
		return new Rect(point, point2);
	}

	private void FitStartupWindow()
	{
		if (_startupFitted || WindowState != WindowState.Normal || _fullScreen)
		{
			return;
		}
		_startupFitted = true;
		Rect monitor = MonitorBounds();
		if (monitor.Width < 1.0 || monitor.Height < 1.0)
		{
			return;
		}
		double width = Math.Max(MinWidth, monitor.Width - 80.0);
		double height = Math.Max(MinHeight, monitor.Height - 80.0);
		if (Width > width || Height > height)
		{
			Width = Math.Min(Width, width);
			Height = Math.Min(Height, height);
			Left = monitor.Left + (monitor.Width - Width) / 2.0;
			Top = monitor.Top + (monitor.Height - Height) / 2.0;
		}
	}

	private void FitToScreen()
	{
		if (WindowState == WindowState.Maximized && !_fullScreen)
		{
			Thickness windowResizeBorderThickness = SystemParameters.WindowResizeBorderThickness;
			Root.Margin = new Thickness(windowResizeBorderThickness.Left + 3.0, windowResizeBorderThickness.Top + 3.0, windowResizeBorderThickness.Right + 3.0, windowResizeBorderThickness.Bottom + 3.0);
		}
		else
		{
			Root.Margin = new Thickness(0.0);
		}
	}

	private void OnClose(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private void ShowToast(string text)
	{
		ToastText.Text = text;
		Toast.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(160L)));
		ToastShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(220L))
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		});
		_toastTimer?.Stop();
		_toastTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(3.2)
		};
		_toastTimer.Tick += (object? _, EventArgs _) =>
		{
			_toastTimer.Stop();
			Toast.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(220L)));
			ToastShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(20.0, TimeSpan.FromMilliseconds(220L)));
		};
		_toastTimer.Start();
	}

	private void SetGlow(bool on)
	{
		if (on != _glowing)
		{
			_glowing = on;
			if (!on || _settings.ReducedMotion)
			{
				PlayGlow.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(on ? 0.45 : 0.0, TimeSpan.FromMilliseconds(250L)));
				return;
			}
			PlayGlow.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.2, 0.65, TimeSpan.FromSeconds(1.6))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = new SineEase
				{
					EasingMode = EasingMode.EaseInOut
				}
			});
		}
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

	private void RoundCorners()
	{
		try
		{
			nint handle = new WindowInteropHelper(this).Handle;
			int value = 2;
			DwmSetWindowAttribute(handle, 33, ref value, 4);
		}
		catch
		{
		}
	}
}
