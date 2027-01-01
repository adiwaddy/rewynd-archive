using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using ReTilted.Hosting.Backend;

namespace ReTilted.Launcher.Services;

public static class FriendsPlay
{
	public sealed record HostInfo(string Code, string Route);

	public sealed record Vpn(string Name, byte First, string Site)
	{
		public bool Has(string address)
		{
			return address.StartsWith($"{First}.", StringComparison.Ordinal);
		}
	}

	public sealed record Invite(string HostName, string Address, string Secret, string[]? Others = null);

	public sealed record Waiting(string Id, string Name, int Skins = 0);

	public sealed record HostedFriend(string Id, string Name, bool Online, bool Launcher, bool InMatch, string? Build, int? Skins, long? Vbucks, bool? CustomSkins = null);

	public sealed record Picked(string Name, bool Connected, string? Build, bool Playing, bool You = false, int Bloom = 100, bool? CustomSkins = null);

	public sealed record VpnPeer(string Name, string Address, int Port, bool Hosting, string AccountId, DateTime Seen);

	private static readonly HttpClient Http = BackendHost.LocalClient(10);

	private static readonly HttpClient JoinHttp = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(10L)
	};

	private const string CodePrefix = "RT1-";

	private static readonly int[] GamePorts = new int[6] { 7777, 7778, 7779, 15000, 15001, 15002 };

	private static bool _portsOpen;

	public static readonly Vpn[] Vpns = new Vpn[2]
	{
		new Vpn("Radmin VPN", 26, "https://www.radmin-vpn.com/"),
		new Vpn("Hamachi", 25, "https://www.vpn.net/")
	};

	private const int BeaconPort = 5597;

	private static readonly Dictionary<string, VpnPeer> Peers = new Dictionary<string, VpnPeer>();

	private static CancellationTokenSource? _looking;

	private static readonly byte[] Key = SHA256.HashData(Encoding.UTF8.GetBytes("RewyndFN friends invite v1 · do not show the host's address"));

	public static event Action? PeersChanged;

	public static async Task<HostInfo> StartHostingAsync(int backendPort, string hostName, bool newCode, bool fullLocker, bool agreed, CancellationToken cancellation)
	{
		if (!agreed)
		{
			throw new InvalidOperationException("Read and accept the UPnP agreement first: press Start hosting.");
		}
		await PostAdminAsync(backendPort, "network", new JsonObject { ["remoteAccess"] = true }, cancellation);
		string secret = (await PostAdminAsync(backendPort, "network/invites", new JsonObject
		{
			["inviteOnly"] = true,
			["approval"] = true,
			["radmin"] = true,
			["fullLocker"] = fullLocker,
			["hostName"] = hostName,
			["rotate"] = newCode
		}, cancellation))["secret"]?.GetValue<string>() ?? throw new InvalidOperationException("The backend gave no invite secret.");
		List<(Vpn Vpn, string Address)> vpns = VpnsOn();
		string value;
		string text;
		if (vpns.Count > 0)
		{
			value = vpns[0].Address;
			text = string.Join(" and ", vpns.Select(((Vpn Vpn, string Address) on) => on.Vpn.Name));
		}
		else
		{
			_portsOpen = true;
			value = await OpenPortsAsync(backendPort, cancellation);
			text = "UPnP";
		}
		Log.Write("friends: hosting through " + text);
		return new HostInfo(MakeCode(hostName, $"{value}:{backendPort}", secret, (from @on in vpns.Skip(1)
			select $"{@on.Address}:{backendPort}").ToArray()), text);
	}

	public static Task SetFriendsFullLockerAsync(int backendPort, bool on)
	{
		return PostAdminAsync(backendPort, "network/invites", new JsonObject { ["fullLocker"] = on }, CancellationToken.None);
	}

	private static async Task<string> OpenPortsAsync(int backendPort, CancellationToken cancellation)
	{
		List<(int Port, string Protocol)> wanted = new List<(int, string)> { (backendPort, "TCP") };
		wanted.AddRange(GamePorts.Select((int item) => (port: item, "UDP")));
		string external = null;
		Upnp.Gateway gateway = await Upnp.FindAsync(cancellation);
		if ((object)gateway != null)
		{
			int opened = 0;
			foreach (var (port, protocol) in wanted)
			{
				await Upnp.UnmapAsync(gateway, port, protocol, cancellation);
				if (await Upnp.MapAsync(gateway, port, protocol, $"RewyndFN {protocol} {port}", cancellation))
				{
					opened++;
				}
			}
			external = await Upnp.ExternalAddressAsync(gateway, cancellation);
			Log.Write($"upnp: {opened} of {wanted.Count} ports open");
			if (opened == 0)
			{
				external = null;
			}
		}
		if (external == null)
		{
			external = await Task.Run(() => MapPorts(backendPort), cancellation);
		}
		if (external == null)
		{
			throw new InvalidOperationException("Your router didn't open the ports. Turn on UPnP in your router's settings (often under Advanced or NAT), restart RewyndFN, and try again. Or install Radmin VPN or Hamachi on both PCs and join the same network in it: that needs no ports.");
		}
		if (Upnp.IsUnreachable(external))
		{
			throw new InvalidOperationException("Your internet provider shares one public address between customers (CGNAT, or a second router in front of yours), so friends can't reach you through UPnP. Use Radmin VPN or Hamachi instead: install the same one on both PCs and join the same network.");
		}
		return external;
	}

	public static void ClosePortsOnExit(int backendPort)
	{
		if (!_portsOpen)
		{
			return;
		}
		try
		{
			if (!Task.Run(() => ClosePortsAsync(backendPort)).Wait(TimeSpan.FromSeconds(6L)))
			{
				Log.Write("friends: the router took too long to close the ports");
			}
		}
		catch (Exception ex)
		{
			Log.Write("friends: " + ex.GetBaseException().Message);
		}
	}

	public static async Task StopHostingAsync(int backendPort)
	{
		try
		{
			await PostAdminAsync(backendPort, "network", new JsonObject { ["remoteAccess"] = false }, CancellationToken.None);
		}
		catch (Exception ex)
		{
			Log.Write("friends: " + ex.Message);
		}
		await ClosePortsAsync(backendPort);
		Log.Write("friends: hosting off");
	}

	private static async Task ClosePortsAsync(int backendPort)
	{
		try
		{
			Upnp.Gateway gateway = await Upnp.FindAsync(CancellationToken.None);
			if ((object)gateway != null)
			{
				await Upnp.UnmapAsync(gateway, backendPort, "TCP", CancellationToken.None);
				int[] gamePorts = GamePorts;
				foreach (int port in gamePorts)
				{
					await Upnp.UnmapAsync(gateway, port, "UDP", CancellationToken.None);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("friends: " + ex.Message);
		}
		await Task.Run(() =>
		{
			UnmapPorts(backendPort);
		});
		_portsOpen = false;
		Log.Write("friends: ports closed");
	}

	private static async Task<HttpResponseMessage> PostOnceMoreAsync(string url, string body, CancellationToken cancellation)
	{
		int attempt = 1;
		while (true)
		{
			using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, url)
			{
				Content = new StringContent(body, Encoding.UTF8, "application/json")
			})
			{
				request.Headers.ConnectionClose = true;
				try
				{
					return await Http.SendAsync(request, cancellation);
				}
				catch (HttpRequestException ex) when (attempt < 6)
				{
					Log.Write("friends: the backend is moving, trying again (" + ex.Message + ")");
					await Task.Delay(200 * attempt, cancellation);
				}
			}
			attempt++;
		}
	}

	private static async Task<JsonNode> PostAdminAsync(int port, string path, JsonObject body, CancellationToken cancellation)
	{
		using HttpResponseMessage response = await PostOnceMoreAsync($"http://127.0.0.1:{port}/admin/api/{path}", body.ToJsonString(), cancellation);
		string json = await response.Content.ReadAsStringAsync(cancellation);
		if (!response.IsSuccessStatusCode)
		{
			throw new InvalidOperationException($"The backend refused ({(int)response.StatusCode}).");
		}
		return JsonNode.Parse(json) ?? new JsonObject();
	}

	public static List<(Vpn Vpn, string Address)> VpnsOn()
	{
		List<(Vpn, string)> list = new List<(Vpn, string)>();
		Vpn[] vpns = Vpns;
		foreach (Vpn vpn in vpns)
		{
			string text = VpnAddress(vpn);
			if (text != null)
			{
				list.Add((vpn, text));
			}
		}
		return list;
	}

	private static string? VpnAddress(Vpn vpn)
	{
		string value = vpn.Name.Split(' ')[0];
		NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
		foreach (NetworkInterface networkInterface in allNetworkInterfaces)
		{
			if (networkInterface.OperationalStatus != OperationalStatus.Up || (!networkInterface.Description.Contains(value, StringComparison.OrdinalIgnoreCase) && !networkInterface.Name.Contains(value, StringComparison.OrdinalIgnoreCase)))
			{
				continue;
			}
			foreach (UnicastIPAddressInformation unicastAddress in networkInterface.GetIPProperties().UnicastAddresses)
			{
				if (unicastAddress.Address.AddressFamily == AddressFamily.InterNetwork && unicastAddress.Address.GetAddressBytes()[0] == vpn.First)
				{
					return unicastAddress.Address.ToString();
				}
			}
		}
		return null;
	}

	private static string? MapPorts(int backendPort)
	{
		string text = Upnp.LocalAddress();
		object obj = Mappings();
		if (text == null || obj == null)
		{
			Log.Write("upnp: Windows' UPnP helper has no router either");
			return null;
		}
		string text2 = null;
		List<(int, string)> list = new List<(int, string)>();
		list.Add((backendPort, "TCP"));
		list.AddRange(GamePorts.Select((int port) => (port: port, "UDP")));
		foreach (var (num, text3) in list)
		{
			try
			{
				try
				{
					Call(obj, "Remove", num, text3);
				}
				catch
				{
				}
				object obj3 = Call(obj, "Add", num, text3, num, text, true, $"RewyndFN {text3} {num}");
				if (text2 == null)
				{
					text2 = ((obj3 == null) ? null : (Get(obj3, "ExternalIPAddress") as string));
				}
			}
			catch (Exception ex)
			{
				Log.Write($"friends: UPnP {text3} {num}: {ex.GetBaseException().Message}");
			}
		}
		if (!string.IsNullOrWhiteSpace(text2))
		{
			return text2;
		}
		return null;
	}

	private static void UnmapPorts(int backendPort)
	{
		object obj = Mappings();
		if (obj == null)
		{
			return;
		}
		try
		{
			Call(obj, "Remove", backendPort, "TCP");
		}
		catch
		{
		}
		int[] gamePorts = GamePorts;
		foreach (int num in gamePorts)
		{
			try
			{
				Call(obj, "Remove", num, "UDP");
			}
			catch
			{
			}
		}
	}

	private static object? Mappings()
	{
		try
		{
			Type typeFromProgID = Type.GetTypeFromProgID("HNetCfg.NATUPnP");
			object obj = ((typeFromProgID == null) ? null : Activator.CreateInstance(typeFromProgID));
			return (obj == null) ? null : Get(obj, "StaticPortMappingCollection");
		}
		catch (Exception ex)
		{
			Log.Write("friends: UPnP unavailable: " + ex.GetBaseException().Message);
			return null;
		}
	}

	private static object? Get(object target, string property)
	{
		return target.GetType().InvokeMember(property, BindingFlags.GetProperty, null, target, null);
	}

	private static object? Call(object target, string method, params object[] args)
	{
		return target.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, target, args);
	}

	public static async Task<Invite> JoinAsync(string code, string playerName, Action<string> waiting, CancellationToken cancellation, IReadOnlyList<string>? skins = null, string? outfit = null, byte[]? settings = null, IReadOnlyList<string>? friends = null)
	{
		Invite invite = ReadCode(code) ?? throw new InvalidOperationException("That isn't a RewyndFN invite code. Copy the whole code your friend sent.");
		string[] others = invite.Others;
		if (others != null && others.Length > 0)
		{
			List<(Vpn Vpn, string Address)> here = VpnsOn();
			string text = others.Prepend(invite.Address).FirstOrDefault((string address) => here.Any(((Vpn Vpn, string Address) on) => on.Vpn.Has(address)));
			invite = invite with
			{
				Address = (text ?? invite.Address),
				Others = null
			};
		}
		await KnockAsync(invite.Address, invite.Secret, invite.HostName, playerName, waiting, cancellation, skins, outfit, settings, friends);
		return invite;
	}

	public static async Task<Invite> JoinRadminAsync(VpnPeer peer, string playerName, CancellationToken cancellation, IReadOnlyList<string>? skins = null, string? outfit = null, byte[]? settings = null, IReadOnlyList<string>? friends = null)
	{
		string address = $"{peer.Address}:{peer.Port}";
		await KnockAsync(address, "", peer.Name, playerName, (string _) =>
		{
		}, cancellation, skins, outfit, settings, friends);
		return new Invite(peer.Name, address, "");
	}

	private static async Task KnockAsync(string address, string secret, string hostName, string playerName, Action<string> waiting, CancellationToken cancellation, IReadOnlyList<string>? skins = null, string? outfit = null, byte[]? settings = null, IReadOnlyList<string>? friends = null)
	{
		DateTime until = DateTime.UtcNow.AddMinutes(3.0);
		Vpn vpn = Vpns.FirstOrDefault((Vpn each) => each.Has(address));
		if (vpn != null && VpnAddress(vpn) == null)
		{
			throw new InvalidOperationException($"{hostName} hosts through {vpn.Name}, and {vpn.Name} isn't on here. Install it, join the same {vpn.Name} network as {hostName}, then join again.");
		}
		int misses = 0;
		while (true)
		{
			HttpResponseMessage response;
			try
			{
				response = await JoinHttp.PostAsync("http://" + address + "/rewyndhq/api/join", new StringContent(JsonSerializer.Serialize(new
				{
					secret = secret,
					name = playerName,
					outfit = outfit,
					skins = (skins ?? Array.Empty<string>()),
					settings = ((settings != null && settings.Length > 0) ? Convert.ToBase64String(settings) : null),
					friends = (friends ?? Array.Empty<string>())
				}), Encoding.UTF8, "application/json"), cancellation);
			}
			catch (Exception) when (!cancellation.IsCancellationRequested)
			{
				int num = misses + 1;
				misses = num;
				if (num >= 4)
				{
					if (vpn != null)
					{
						throw new InvalidOperationException($"Couldn't reach {hostName} on {vpn.Name}. Check that you're both in the same {vpn.Name} network and that {hostName} shows as online there, that they're hosting, and that they pressed Allow when Windows asked about the firewall.");
					}
					throw new InvalidOperationException("Couldn't reach " + hostName + "'s RewyndFN. Check they're hosting (Host for friends on) and that RewyndFN is open on their PC.");
				}
				await Task.Delay(1500 * misses, cancellation);
				continue;
			}
			using (response)
			{
				if (response.StatusCode == HttpStatusCode.OK)
				{
					return;
				}
				if (response.StatusCode != HttpStatusCode.Accepted)
				{
					throw new InvalidOperationException((response.StatusCode == HttpStatusCode.Forbidden) ? "That invite code is old: ask your friend for a new one." : $"{hostName}'s RewyndFN refused ({(int)response.StatusCode}).");
				}
			}
			if (DateTime.UtcNow > until)
			{
				break;
			}
			waiting(hostName);
			await Task.Delay(3000, cancellation);
		}
		throw new InvalidOperationException(hostName + " didn't let you in. Ask them to press Allow in their launcher, then join again.");
	}

	public static async Task<List<Waiting>> WaitingAsync(int backendPort)
	{
		try
		{
			return JsonNode.Parse(await Http.GetStringAsync($"http://127.0.0.1:{backendPort}/admin/api/network/invites"))?["pending"]?.AsArray().Select((JsonNode entry) => new Waiting(entry["id"].GetValue<string>(), entry["name"]?.GetValue<string>() ?? "A friend", entry["skins"]?.GetValue<int>() ?? 0)).ToList() ?? new List<Waiting>();
		}
		catch (Exception)
		{
			return new List<Waiting>();
		}
	}

	public static async Task<List<HostedFriend>?> FriendsAsync(int backendPort)
	{
		try
		{
			return JsonNode.Parse(await Http.GetStringAsync($"http://127.0.0.1:{backendPort}/admin/api/network/friends"))?["friends"]?.AsArray().Select((JsonNode f) => new HostedFriend(f["id"].GetValue<string>(), f["name"]?.GetValue<string>() ?? "A friend", f["online"]?.GetValue<bool>() ?? false, f["launcher"]?.GetValue<bool>() ?? false, f["inMatch"]?.GetValue<bool>() ?? false, f["build"]?.GetValue<string>(), f["skins"]?.GetValue<int>(), f["vbucks"]?.GetValue<long>(), f["customSkins"]?.GetValue<bool>())).ToList();
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static Task RemoveFriendAsync(int backendPort, string id)
	{
		return PostAdminAsync(backendPort, "network/invites/remove", new JsonObject { ["id"] = id }, CancellationToken.None);
	}

	public static async Task<(Picked? Host, List<Picked> Friends)?> StatusAsync(string address, string? build, bool playing, bool? customSkins)
	{
		_ = 1;
		try
		{
			using StringContent body = new StringContent(new JsonObject
			{
				["build"] = build,
				["playing"] = playing,
				["skins"] = customSkins
			}.ToJsonString(), Encoding.UTF8, "application/json");
			using HttpResponseMessage response = await JoinHttp.PostAsync("http://" + address + "/rewyndhq/api/friends/status", body);
			if (response.StatusCode == HttpStatusCode.NotFound)
			{
				return (null, new List<Picked>());
			}
			if (!response.IsSuccessStatusCode)
			{
				return null;
			}
			JsonNode jsonNode = JsonNode.Parse(await response.Content.ReadAsStringAsync());
			JsonNode jsonNode2 = jsonNode?["host"];
			return ((jsonNode2 != null) ? Read(jsonNode2) : null, jsonNode?["friends"]?.AsArray().Select((JsonNode f) => Read(f)).ToList() ?? new List<Picked>());
		}
		catch (Exception)
		{
			return null;
		}
		static Picked Read(JsonNode n)
		{
			return new Picked(n["name"]?.GetValue<string>() ?? "", n["connected"]?.GetValue<bool>() ?? false, n["build"]?.GetValue<string>(), n["playing"]?.GetValue<bool>() ?? false, n["you"]?.GetValue<bool>() ?? false, n["bloom"]?.GetValue<int>() ?? 100, n["skins"]?.GetValue<bool>());
		}
	}

	public static async Task AnswerAsync(int backendPort, string id, bool allow)
	{
		await PostAdminAsync(backendPort, "network/invites/answer", new JsonObject
		{
			["id"] = id,
			["allow"] = allow
		}, CancellationToken.None);
	}

	public static List<VpnPeer> VpnPeers()
	{
		lock (Peers)
		{
			return (from peer in Peers.Values.Where((VpnPeer peer) => DateTime.UtcNow - peer.Seen < TimeSpan.FromSeconds(20L)).OrderByDescending((VpnPeer peer) => peer.Address, StringComparer.Ordinal).DistinctBy((VpnPeer peer) => (peer.AccountId.Length <= 0) ? peer.Address : peer.AccountId)
				orderby peer.Name
				select peer).ToList();
		}
	}

	public static void StartLooking(Func<(string Name, int Port, bool Hosting, string AccountId)> me)
	{
		if (_looking == null)
		{
			_looking = new CancellationTokenSource();
			Vpn[] vpns = Vpns;
			for (int i = 0; i < vpns.Length; i++)
			{
				Look(vpns[i], me, _looking.Token);
			}
		}
	}

	private static void Look(Vpn vpn, Func<(string Name, int Port, bool Hosting, string AccountId)> me, CancellationToken stop)
	{
		Task.Run(async () =>
		{
			while (!stop.IsCancellationRequested)
			{
				string local = VpnAddress(vpn);
				if (local == null)
				{
					await Task.Delay(15000, stop).ContinueWith((Task _) =>
					{
					});
				}
				else
				{
					try
					{
						UdpClient udp = new UdpClient();
						try
						{
							udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, optionValue: true);
							udp.Client.Bind(new IPEndPoint(IPAddress.Parse(local), 5597));
							udp.EnableBroadcast = true;
							IPEndPoint broadcast = new IPEndPoint(IPAddress.Parse($"{vpn.First}.255.255.255"), 5597);
							Log.Write("friends: looking for RewyndFN players on your " + vpn.Name + " network");
							Task.Run(async () =>
							{
								while (!stop.IsCancellationRequested)
								{
									UdpReceiveResult udpReceiveResult = await udp.ReceiveAsync(stop);
									string text = udpReceiveResult.RemoteEndPoint.Address.ToString();
									if (!(text == local) && vpn.Has(text))
									{
										try
										{
											JsonNode jsonNode = JsonNode.Parse(udpReceiveResult.Buffer);
											if (!(jsonNode?["app"]?.GetValue<string>() != "rewyndhq"))
											{
												VpnPeer vpnPeer = new VpnPeer(jsonNode["name"]?.GetValue<string>() ?? "Player", text, jsonNode["port"]?.GetValue<int>() ?? 5595, jsonNode["hosting"]?.GetValue<bool>() ?? false, jsonNode["account"]?.GetValue<string>() ?? "", DateTime.UtcNow);
												bool flag;
												lock (Peers)
												{
													flag = !Peers.TryGetValue(text, out VpnPeer value) || value.Hosting != vpnPeer.Hosting || value.Name != vpnPeer.Name;
													Peers[text] = vpnPeer;
												}
												if (flag)
												{
													PeersChanged?.Invoke();
												}
											}
										}
										catch (Exception)
										{
										}
									}
								}
							}, stop);
							while (!stop.IsCancellationRequested && VpnAddress(vpn) == local)
							{
								(string, int, bool, string) tuple = me();
								string item = tuple.Item1;
								int item2 = tuple.Item2;
								bool item3 = tuple.Item3;
								string item4 = tuple.Item4;
								byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
								{
									app = "rewyndhq",
									name = item,
									port = item2,
									hosting = item3,
									account = item4
								}));
								await udp.SendAsync(bytes, bytes.Length, broadcast);
								await Task.Delay(5000, stop);
							}
						}
						finally
						{
							if (udp != null)
							{
								((IDisposable)udp).Dispose();
							}
						}
					}
					catch (OperationCanceledException)
					{
						break;
					}
					catch (Exception ex2)
					{
						Log.Write("friends: " + vpn.Name + ": " + ex2.Message);
						await Task.Delay(15000, stop).ContinueWith((Task _) =>
						{
						});
					}
				}
			}
		}, stop);
	}

	private static string MakeCode(string hostName, string address, string secret, string[] others)
	{
		byte[] bytes = Encoding.UTF8.GetBytes((others.Length == 0) ? JsonSerializer.Serialize(new
		{
			n = hostName,
			a = address,
			s = secret
		}) : JsonSerializer.Serialize(new
		{
			n = hostName,
			a = address,
			s = secret,
			b = others
		}));
		byte[] bytes2 = RandomNumberGenerator.GetBytes(12);
		byte[] array = new byte[bytes.Length];
		byte[] array2 = new byte[16];
		using (AesGcm aesGcm = new AesGcm(Key, 16))
		{
			aesGcm.Encrypt(bytes2, bytes, array, array2);
		}
		byte[] array3 = bytes2;
		byte[] array4 = array;
		byte[] array5 = array2;
		int num = 0;
		byte[] array6 = new byte[array3.Length + array4.Length + array5.Length];
		ReadOnlySpan<byte> readOnlySpan = new ReadOnlySpan<byte>(array3);
		readOnlySpan.CopyTo(new Span<byte>(array6).Slice(num, readOnlySpan.Length));
		num += readOnlySpan.Length;
		ReadOnlySpan<byte> readOnlySpan2 = new ReadOnlySpan<byte>(array4);
		readOnlySpan2.CopyTo(new Span<byte>(array6).Slice(num, readOnlySpan2.Length));
		num += readOnlySpan2.Length;
		ReadOnlySpan<byte> readOnlySpan3 = new ReadOnlySpan<byte>(array5);
		readOnlySpan3.CopyTo(new Span<byte>(array6).Slice(num, readOnlySpan3.Length));
		num += readOnlySpan3.Length;
		return "RT1-" + Base64Url(array6);
	}

	private static Invite? ReadCode(string code)
	{
		try
		{
			string text = code.Trim();
			if (!text.StartsWith("RT1-", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			byte[] array = FromBase64Url(text.Substring("RT1-".Length));
			if (array.Length < 30)
			{
				return null;
			}
			byte[] subArray = array[..12];
			byte[] subArray2 = array[^16..];
			byte[] subArray3 = array[12..^16];
			byte[] array2 = new byte[subArray3.Length];
			using (AesGcm aesGcm = new AesGcm(Key, 16))
			{
				aesGcm.Decrypt(subArray, subArray3, subArray2, array2);
			}
			JsonNode jsonNode = JsonNode.Parse(array2);
			string text2 = jsonNode?["n"]?.GetValue<string>() ?? "Friend";
			string text3 = jsonNode?["a"]?.GetValue<string>();
			string text4 = jsonNode?["s"]?.GetValue<string>();
			object result;
			if (text3 != null && text4 != null)
			{
				string hostName = ((text2.Length > 0) ? text2 : "Friend");
				JsonArray obj = jsonNode?["b"] as JsonArray;
				result = new Invite(hostName, text3, text4, (obj != null) ? obj.Select((JsonNode other) => other.GetValue<string>()).Take(4).ToArray() : null);
			}
			else
			{
				result = null;
			}
			return (Invite?)result;
		}
		catch
		{
			return null;
		}
	}

	private static string Base64Url(byte[] bytes)
	{
		return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-')
			.Replace('/', '_');
	}

	private static byte[] FromBase64Url(string text)
	{
		string text2 = text.Replace('-', '+').Replace('_', '/');
		return Convert.FromBase64String(text2 + new string('=', (4 - text2.Length % 4) % 4));
	}
}
