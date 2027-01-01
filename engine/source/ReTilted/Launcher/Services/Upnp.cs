using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace ReTilted.Launcher.Services;

public static class Upnp
{
	public sealed record Gateway(Uri Control, string ServiceType, string LocalAddress);

	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(6L)
	};

	public static async Task<Gateway?> FindAsync(CancellationToken cancellation)
	{
		List<(Uri, string)> list = await DiscoverAsync(cancellation);
		if (list.Count == 0)
		{
			Log.Write("upnp: no router answered the search (UPnP is off on the router, or a firewall blocks UDP 1900)");
		}
		foreach (var (location, local) in list)
		{
			try
			{
				XDocument xDocument = XDocument.Parse(await Http.GetStringAsync(location, cancellation));
				XNamespace xNamespace = xDocument.Root.Name.Namespace;
				foreach (XElement item in xDocument.Descendants(xNamespace + "service"))
				{
					string text = item.Element(xNamespace + "serviceType")?.Value ?? "";
					if (text.Contains("WANIPConnection") || text.Contains("WANPPPConnection"))
					{
						string text2 = item.Element(xNamespace + "controlURL")?.Value;
						if (!string.IsNullOrEmpty(text2))
						{
							Gateway result = new Gateway(new Uri(location, text2), text, local);
							Log.Write("upnp: router found (" + text.Split(':')[^2] + ")");
							return result;
						}
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("upnp: couldn't read the router's description: " + ex.Message);
			}
		}
		return null;
	}

	private static async Task<List<(Uri Location, string Local)>> DiscoverAsync(CancellationToken cancellation)
	{
		List<(Uri, string)> found = new List<(Uri, string)>();
		string[] targets = new string[4] { "urn:schemas-upnp-org:device:InternetGatewayDevice:1", "urn:schemas-upnp-org:device:InternetGatewayDevice:2", "urn:schemas-upnp-org:service:WANIPConnection:1", "urn:schemas-upnp-org:service:WANPPPConnection:1" };
		string local = LocalAddress();
		using UdpClient udp = ((local != null) ? new UdpClient(new IPEndPoint(IPAddress.Parse(local), 0)) : new UdpClient(0));
		IPEndPoint multicast = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
		for (int round = 0; round < 2; round++)
		{
			string[] array = targets;
			foreach (string text in array)
			{
				byte[] bytes = Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: " + text + "\r\n\r\n");
				await udp.SendAsync(bytes, bytes.Length, multicast);
			}
		}
		DateTime until = DateTime.UtcNow.AddSeconds(3.0);
		while (DateTime.UtcNow < until && found.Count < 4)
		{
			using CancellationTokenSource wait = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
			wait.CancelAfter(until - DateTime.UtcNow);
			try
			{
				UdpReceiveResult udpReceiveResult = await udp.ReceiveAsync(wait.Token);
				Match match = Regex.Match(Encoding.ASCII.GetString(udpReceiveResult.Buffer), "^LOCATION:\\s*(\\S+)", RegexOptions.IgnoreCase | RegexOptions.Multiline);
				if (match.Success && Uri.TryCreate(match.Groups[1].Value.Trim(), UriKind.Absolute, out Uri uri) && !found.Any(((Uri, string) f) => f.Item1 == uri))
				{
					found.Add((uri, local ?? ""));
				}
			}
			catch (OperationCanceledException)
			{
				break;
			}
			catch (SocketException)
			{
				break;
			}
		}
		return found;
	}

	public static async Task<string?> ExternalAddressAsync(Gateway gateway, CancellationToken cancellation)
	{
		string text = await SoapAsync(gateway, "GetExternalIPAddress", "", cancellation);
		Match match = ((text == null) ? null : Regex.Match(text, "<NewExternalIPAddress>([^<]*)</NewExternalIPAddress>"));
		return (match != null && match.Success && match.Groups[1].Value.Length > 0) ? match.Groups[1].Value : null;
	}

	public static async Task<bool> MapAsync(Gateway gateway, int port, string protocol, string description, CancellationToken cancellation)
	{
		string args = $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{port}</NewExternalPort><NewProtocol>{protocol}</NewProtocol><NewInternalPort>{port}</NewInternalPort><NewInternalClient>{gateway.LocalAddress}</NewInternalClient><NewEnabled>1</NewEnabled><NewPortMappingDescription>{description}</NewPortMappingDescription><NewLeaseDuration>0</NewLeaseDuration>";
		return await SoapAsync(gateway, "AddPortMapping", args, cancellation) != null;
	}

	public static async Task UnmapAsync(Gateway gateway, int port, string protocol, CancellationToken cancellation)
	{
		await SoapAsync(gateway, "DeletePortMapping", $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{port}</NewExternalPort><NewProtocol>{protocol}</NewProtocol>", cancellation);
	}

	private static async Task<string?> SoapAsync(Gateway gateway, string action, string args, CancellationToken cancellation)
	{
		string content = $"<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:{action} xmlns:u=\"{gateway.ServiceType}\">{args}</u:{action}></s:Body></s:Envelope>";
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, gateway.Control)
		{
			Content = new StringContent(content, Encoding.UTF8, "text/xml")
		};
		request.Headers.TryAddWithoutValidation("SOAPAction", $"\"{gateway.ServiceType}#{action}\"");
		try
		{
			using HttpResponseMessage response = await Http.SendAsync(request, cancellation);
			string text = await response.Content.ReadAsStringAsync(cancellation);
			if (response.IsSuccessStatusCode)
			{
				return text;
			}
			Match match = Regex.Match(text, "<errorDescription>([^<]*)</errorDescription>");
			Log.Write($"upnp: {action} refused ({(int)response.StatusCode}{(match.Success ? (", " + match.Groups[1].Value) : "")})");
			return null;
		}
		catch (Exception ex)
		{
			Log.Write("upnp: " + action + " failed: " + ex.Message);
			return null;
		}
	}

	public static string? LocalAddress()
	{
		try
		{
			using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
			socket.Connect("1.1.1.1", 53);
			return (socket.LocalEndPoint as IPEndPoint)?.Address.ToString();
		}
		catch
		{
			return null;
		}
	}

	public static bool IsUnreachable(string? address)
	{
		if (!IPAddress.TryParse(address, out IPAddress address2) || address2.AddressFamily != AddressFamily.InterNetwork)
		{
			return true;
		}
		byte[] addressBytes = address2.GetAddressBytes();
		if (addressBytes[0] != 10 && addressBytes[0] != 127 && addressBytes[0] != 0 && (addressBytes[0] != 172 || addressBytes[1] < 16 || addressBytes[1] > 31) && (addressBytes[0] != 192 || addressBytes[1] != 168) && (addressBytes[0] != 100 || addressBytes[1] < 64 || addressBytes[1] > 127))
		{
			if (addressBytes[0] == 169)
			{
				return addressBytes[1] == 254;
			}
			return false;
		}
		return true;
	}
}
