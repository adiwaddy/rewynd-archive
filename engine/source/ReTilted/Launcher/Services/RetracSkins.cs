using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ReTilted.Hosting.Components;
using ReTilted.Hosting.Processes;

namespace ReTilted.Launcher.Services;

public static class RetracSkins
{
	public const string Id = "retrac";

	public const int Changelist = 6165369;

	public const string FileName = "pakchunkRetrac851-WindowsClient_P.pak";

	public const long Size = 903420629L;

	private const string Sha256 = "553eaf81f383a1d30e27c30b032cc1e37cc7e0ce647cef33234e984fac0299ce";

	public static readonly (string Kind, string[] Names)[] Contents = new (string, string[])[5]
	{
		("Outfits", new string[41]
		{
			"Brilliant Bomber", "Champion Siren", "Chun-Li", "Clash", "Cyanite Striker", "Domino", "Dread Fate", "Focus", "Green Roots Billie", "Grimoire",
			"Harley Quinn", "Hush", "Indigo Kuno", "Iris", "Jawbreaker", "Jennifer Walters", "Kor", "Lara Croft", "Marigold", "Michael Myers",
			"Midas", "Miles Morales", "Mineluke", "Naruto Uzumaki", "NiteBeam", "Obey", "Par Patroller", "Penguin", "Peter Griffin", "Polo Prodigy",
			"Psylocke", "Rue", "Scuba Crystal", "Siren", "Skeleton", "Spider-Gwen", "Summer Fable", "Travis Scott", "Wildcat", "Wonder",
			"Yellowjacket"
		}),
		("Emotes", new string[90]
		{
			"7 Rings", "Back On 74", "BBoom BBoom (Part 1)", "BBoom BBoom (Part 2)", "BeatzBunny", "Bhangra Boogie", "Billy Bounce", "Bizcochito", "Blueberry Faygo", "Boney Bounce",
			"Boo'd Up Groove", "Bounce Wit' It", "Boy's a Liar", "Boy's a Liar", "Bust a Move", "Call Me Maybe", "Carefree", "Classy", "Click Click Flash", "Copines",
			"Cupid's Arrow", "Dance Monkey", "Dancin' Domino", "Do the 'Split", "Don't Start Now", "Down the Drain", "Drippin' Flavor", "Du-Du Du-Du", "Elle est bonne sa mère", "Evil Plan",
			"Fast Feet", "Fast Flex", "Flashback Breakdown", "Forget Me Not", "Get Griddy", "Go Mufasa", "Go With the Flow", "GOATed", "Hey Mama", "I'm a Mystery",
			"In Da Party", "It's a Vibe", "Jabba Switchway", "Jubi Slide", "Jump Rope Jig", "Lazer Blast", "Live From Haddonfield", "Make Some Waves", "Mask Off", "Mineluke Shuffle",
			"Mood", "Move Your Hands", "Mr. Saxobeat", "Night Out", "No Cure", "Party Hips", "Perfect Score", "Phut Hon", "Poppy (Part 1)", "Poppy (Part 2)",
			"Popular Vibe", "Pump Me Up", "Real Slim Shady", "Reaper's Showtime", "Rich Scholar", "Rollie", "Run It Down", "Say So", "See Tinh", "Shadows in My Room",
			"Show Ya", "Smeeze", "Snare Solo", "Social Climber", "Springy", "Starlit", "Start it Up", "Steady", "Stuck", "Surfin' Bird",
			"Sweet Shot", "The Squabble", "Verve", "Victory Dance 102", "Victory Dance 112", "Victory Dance 114", "Victory Dance 116", "Walkin' Pretty", "Without You", "You're a Winner"
		}),
		("Lobby music", new string[8] { "Anders", "Balanci Fleece", "Elle est bonne sa mère", "FMod DissTrack", "Metamorphosis (Sped Up)", "Race to the Horizon", "Rich Scholar", "Sea Of Problems" }),
		("Back blings", new string[6] { "Loons", "Roundabout", "Scroll", "Shurayuki", "Sleek Strike", "Super Cab-Masher" }),
		("Pickaxes", new string[5] { "Catwoman's Grappling Claw", "Harley Hitter", "Pop Axe", "Skully Sceptre", "The Axe of Champions" })
	};

	private static readonly HttpClient Http = MakeHttp();

	private const string Kept = "QQbPdD6s8AcW03ck4LwJE9ZvZNCYcBvbYDm8qh0lxzJw/IoQF/rOJr6oRgDQnzT1qg0P24oo47dADpzEa7vmDRnTkDeipn4D0pI24r5MAsSLI+jsKFeCryjkt3MS3bQs4Ld1EPKmEfiwcQ==";

	private static readonly uint[] Table = MakeTable();

	public static string PakName => "pakchunkRewyndHQRetrac-WindowsClient_P.pak";

	public static string SigName => "pakchunkRewyndHQRetrac-WindowsClient_P.sig";

	public static string PaksFolder(string buildRoot)
	{
		return Path.Combine(buildRoot, "FortniteGame", "Content", "Paks");
	}

	public static bool IsOn(string buildRoot)
	{
		try
		{
			FileInfo fileInfo = new FileInfo(Path.Combine(PaksFolder(buildRoot), PakName));
			return fileInfo != null && fileInfo.Exists && fileInfo.Length == 903420629;
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			return false;
		}
	}

	public static string? Find()
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		foreach (string item in new string[3]
		{
			Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
			Path.Combine(folderPath, "Desktop"),
			Path.Combine(folderPath, "Downloads")
		}.Distinct(StringComparer.OrdinalIgnoreCase))
		{
			try
			{
				if (!Directory.Exists(item))
				{
					continue;
				}
				foreach (string item2 in Directory.EnumerateDirectories(item).Prepend(item))
				{
					if (RightSize(Path.Combine(item2, "pakchunkRetrac851-WindowsClient_P.pak")))
					{
						return Path.Combine(item2, "pakchunkRetrac851-WindowsClient_P.pak");
					}
				}
			}
			catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
			{
				Log.Write("custom skins: couldn't look in " + item + ": " + ex.Message);
			}
		}
		return null;
	}

	public static bool RightSize(string file)
	{
		try
		{
			FileInfo fileInfo = new FileInfo(file);
			return fileInfo != null && fileInfo.Exists && fileInfo.Length == 903420629;
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			return false;
		}
	}

	private static HttpClient MakeHttp()
	{
		HttpClient httpClient = new HttpClient();
		httpClient.Timeout = Timeout.InfiniteTimeSpan;
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("RewyndFN");
		return httpClient;
	}

	private static string DownloadPath(string buildRoot)
	{
		return Path.Combine(PaksFolder(buildRoot), PakName + ".download");
	}

	public static string? Downloaded(string buildRoot)
	{
		if (!RightSize(DownloadPath(buildRoot)))
		{
			return null;
		}
		return DownloadPath(buildRoot);
	}

	public static async Task<string> DownloadAsync(string buildRoot, Func<CancellationToken, Task<string>> newLink, IProgress<double> progress, CancellationToken cancellation)
	{
		string target = DownloadPath(buildRoot);
		if (!Directory.Exists(PaksFolder(buildRoot)))
		{
			throw new IOException("This build has no FortniteGame\\Content\\Paks folder.");
		}
		long num = (File.Exists(target) ? new FileInfo(target).Length : 0);
		if (FreeSpace(target) < 903420629 - num + 209715200)
		{
			throw new IOException("There isn't enough free space on the drive with the game. The skins need about 1.1 GB.");
		}
		int failures = 0;
		while (true)
		{
			long from = (File.Exists(target) ? new FileInfo(target).Length : 0);
			string text = await newLink(cancellation);
			if (!Uri.TryCreate(text, UriKind.Absolute, out Uri result) || result.Scheme != Uri.UriSchemeHttps || (!result.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) && !result.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase)))
			{
				throw new IOException("The skin pack isn't up for download right now. Try again later.");
			}
			try
			{
				await Downloads.VerifiedAsync(Http, text, target, "pakchunkRetrac851-WindowsClient_P.pak", 903420629L, null, null, cancellation, new DownloadOptions
				{
					Resume = true,
					Attempts = 3,
					StallTimeout = TimeSpan.FromSeconds(45L),
					RetryDelay = (int n) => TimeSpan.FromSeconds(3 * n),
					Received = (long bytes, long? _) =>
					{
						progress.Report((double)bytes / 903420629.0);
					}
				});
			}
			catch (InvalidDataException)
			{
				File.Delete(target);
				throw new IOException("The download isn't the skin pack RewyndFN knows, so it was thrown away. Try again later.");
			}
			catch (Exception ex2) when ((ex2 is IOException || ex2 is HttpRequestException) ? true : false)
			{
				Log.Write("custom skins: download interrupted (" + ex2.GetType().Name + ((ex2 is HttpRequestException { StatusCode: { } statusCode }) ? $" {(int)statusCode}" : "") + ")");
				failures = ((!File.Exists(target) || new FileInfo(target).Length <= from) ? (failures + 1) : 0);
				if (failures >= 3)
				{
					throw new IOException("The download stopped. Check your internet connection, then switch it on again: it goes on from where it was.");
				}
				await Task.Delay(TimeSpan.FromSeconds(4 * (failures + 1)), cancellation);
				continue;
			}
			break;
		}
		Log.Write("custom skins: Retrac's 8.51 pak downloaded");
		return target;
	}

	public static async Task<string> LinkAsync(CancellationToken cancellation)
	{
		byte[] array = Convert.FromBase64String("QQbPdD6s8AcW03ck4LwJE9ZvZNCYcBvbYDm8qh0lxzJw/IoQF/rOJr6oRgDQnzT1qg0P24oo47dADpzEa7vmDRnTkDeipn4D0pI24r5MAsSLI+jsKFeCryjkt3MS3bQs4Ld1EPKmEfiwcQ==");
		for (int i = 0; i < array.Length; i++)
		{
			array[i] ^= (byte)(i * 73 + 41);
		}
		string link = Encoding.ASCII.GetString(array);
		try
		{
			using CancellationTokenSource wait = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
			wait.CancelAfter(TimeSpan.FromSeconds(20L));
			using HttpRequestMessage ask = new HttpRequestMessage(HttpMethod.Head, link);
			using HttpResponseMessage httpResponseMessage = await Http.SendAsync(ask, wait.Token);
			HttpStatusCode statusCode = httpResponseMessage.StatusCode;
			if ((statusCode != HttpStatusCode.Unauthorized && (uint)(statusCode - 403) > 1u) || 1 == 0)
			{
				return link;
			}
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is OperationCanceledException) ? true : false) && !cancellation.IsCancellationRequested)
		{
			return link;
		}
		return await LauncherAccess.SkinLinkAsync(cancellation);
	}

	private static long FreeSpace(string file)
	{
		return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(file))).AvailableFreeSpace;
	}

	public static async Task TurnOnAsync(string source, string buildRoot, IProgress<double> progress)
	{
		string paks = PaksFolder(buildRoot);
		if (!Directory.Exists(paks))
		{
			throw new IOException("This build has no FortniteGame\\Content\\Paks folder.");
		}
		bool here = string.Equals(source, DownloadPath(buildRoot), StringComparison.OrdinalIgnoreCase);
		if (!here && FreeSpace(paks) < 1113135829)
		{
			throw new IOException("There isn't enough free space on the drive with the game. The skins need about 1.1 GB.");
		}
		string pak = Path.Combine(paks, PakName);
		string partial = pak + ".partial";
		string sig = Path.Combine(paks, SigName);
		try
		{
			using IncrementalHash sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			using MemoryStream sums = new MemoryStream();
			sums.Write(new byte[64]);
			sums.Write(BitConverter.GetBytes(13786u));
			await using (FileStream input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 1048576, useAsync: true))
			{
				await using FileStream output = (here ? null : new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 1048576, useAsync: true));
				byte[] buffer = new byte[1048576];
				long done = 0L;
				while (true)
				{
					int num;
					int read = (num = await input.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false));
					if (num > 0)
					{
						sha.AppendData(buffer, 0, read);
						for (int i = 0; i < read; i += 65536)
						{
							sums.Write(BitConverter.GetBytes(Crc32(buffer.AsSpan(i, Math.Min(65536, read - i)))));
						}
						if (output != null)
						{
							await output.WriteAsync(buffer.AsMemory(0, read));
						}
						done += read;
						progress.Report((double)done / 903420629.0);
						continue;
					}
					break;
				}
			}
			if (!Convert.ToHexString(sha.GetHashAndReset()).Equals("553eaf81f383a1d30e27c30b032cc1e37cc7e0ce647cef33234e984fac0299ce", StringComparison.OrdinalIgnoreCase))
			{
				if (here)
				{
					File.Delete(source);
				}
				throw new InvalidDataException("That file isn't the Retrac 8.51 pak RewyndFN knows. It may be damaged or changed by someone, so it wasn't added.");
			}
			if (ServerAssets.SignsPaks(paks))
			{
				await File.WriteAllBytesAsync(sig, sums.ToArray());
			}
			File.Move(here ? source : partial, pak, overwrite: true);
			CustomPakScan.Refresh(buildRoot, 6165369);
			Log.Write("custom skins: Retrac's 8.51 pak on in " + paks);
		}
		catch
		{
			TurnOff(buildRoot, keepDownload: true);
			throw;
		}
	}

	public static void TurnOff(string buildRoot, bool keepDownload = false)
	{
		string text = PaksFolder(buildRoot);
		string[] array = new string[3]
		{
			PakName,
			SigName,
			PakName + ".partial"
		};
		foreach (string path in array)
		{
			File.Delete(Path.Combine(text, path));
		}
		if (!keepDownload)
		{
			File.Delete(DownloadPath(buildRoot));
		}
		CustomPakScan.Refresh(buildRoot, 6165369);
		Log.Write("custom skins: Retrac's 8.51 pak off in " + text);
	}

	private static uint[] MakeTable()
	{
		uint[] array = new uint[256];
		for (uint num = 0u; num < 256; num++)
		{
			uint num2 = num;
			for (int i = 0; i < 8; i++)
			{
				num2 = (((num2 & 1) != 0) ? ((num2 >> 1) ^ 0xEDB88320u) : (num2 >> 1));
			}
			array[num] = num2;
		}
		return array;
	}

	private static uint Crc32(ReadOnlySpan<byte> data)
	{
		uint num = uint.MaxValue;
		ReadOnlySpan<byte> readOnlySpan = data;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			byte b = readOnlySpan[i];
			num = (num >> 8) ^ Table[(byte)(num ^ b)];
		}
		return ~num;
	}
}
