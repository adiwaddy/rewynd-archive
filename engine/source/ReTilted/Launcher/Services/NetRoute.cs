using System;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;

namespace ReTilted.Launcher.Services;

public static class NetRoute
{
	private static readonly HttpClient Normal = Make(useProxy: true);

	private static readonly HttpClient Direct = Make(useProxy: false);

	private static readonly HttpClient Asker = new HttpClient(new SocketsHttpHandler
	{
		UseProxy = false,
		AllowAutoRedirect = false
	})
	{
		Timeout = TimeSpan.FromSeconds(8L)
	};

	private static volatile HttpClient? _works;

	private static HttpClient Make(bool useProxy)
	{
		HttpClient httpClient = new HttpClient(new SocketsHttpHandler
		{
			UseProxy = useProxy,
			ConnectTimeout = TimeSpan.FromSeconds(20L)
		});
		httpClient.Timeout = Timeout.InfiniteTimeSpan;
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("RewyndHQ-Launcher/1.0");
		return httpClient;
	}

	public static async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> make, HttpCompletionOption completion, CancellationToken cancellation)
	{
		HttpClient works = _works;
		if (works != null)
		{
			return await works.SendAsync(make(), completion, cancellation);
		}
		Exception last = null;
		HttpClient[] array = new HttpClient[2] { Normal, Direct };
		bool flag = default;
		foreach (HttpClient client in array)
		{
			try
			{
				HttpResponseMessage result = await client.SendAsync(make(), completion, cancellation);
				if (_works == null && client == Direct)
				{
					Log.Write("network: the system proxy doesn't let the builds site through, going without it");
				}
				_works = client;
				return result;
			}
			catch (Exception ex) when (((Func<bool>)delegate
			{
				// Could not convert BlockContainer to single expression
				flag = !cancellation.IsCancellationRequested;
				if (flag)
				{
					flag = ((ex is HttpRequestException || ex is IOException) ? true : false);
				}
				return flag;
			}).Invoke())
			{
				last = ex;
			}
		}
		Log.Write("network: " + last.Message + ((last.InnerException != null) ? (" (" + last.InnerException.Message + ")") : ""));
		if ((last is HttpRequestException ex2 && (last.InnerException is AuthenticationException || ex2.HttpRequestError == HttpRequestError.SecureConnectionError)) ? true : false)
		{
			throw new SiteBlockedException(await WhoBlocksAsync(make().RequestUri.Host, cancellation), last);
		}
		throw last;
	}

	private static async Task<string> WhoBlocksAsync(string host, CancellationToken cancellation)
	{
		string who = "Something on this PC or network";
		string where = "Check antivirus web protection, a VPN or proxy app, and your router's security settings, or try another network.";
		try
		{
			using HttpResponseMessage response = await Asker.GetAsync("http://" + host + "/", HttpCompletionOption.ResponseHeadersRead, cancellation);
			string text = response.Headers.Location?.ToString() ?? "";
			bool flag = text.Length == 0;
			if (flag)
			{
				long? contentLength = response.Content.Headers.ContentLength;
				bool flag2 = ((!contentLength.HasValue || contentLength.GetValueOrDefault() < 1048576) ? true : false);
				flag = flag2;
			}
			if (flag)
			{
				string text2 = await response.Content.ReadAsStringAsync(cancellation);
				text = text2.Substring(0, Math.Min(text2.Length, 4000));
			}
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(34, 3);
			defaultInterpolatedStringHandler.AppendLiteral("network: over plain HTTP ");
			defaultInterpolatedStringHandler.AppendFormatted(host);
			defaultInterpolatedStringHandler.AppendLiteral(" answers ");
			defaultInterpolatedStringHandler.AppendFormatted((int)response.StatusCode);
			Uri location = response.Headers.Location;
			defaultInterpolatedStringHandler.AppendFormatted(((object)location != null && location.IsAbsoluteUri) ? (", sent to " + location.Host) : "");
			Log.Write(defaultInterpolatedStringHandler.ToStringAndClear());
			if (text.Contains("asus", StringComparison.OrdinalIgnoreCase) && text.Contains("hns.tm", StringComparison.OrdinalIgnoreCase))
			{
				who = "Your ASUS router's security (AiProtection by Trend Micro)";
				where = "It lists the site as unsafe. Whoever runs the router can allow it under AiProtection > Malicious Sites Blocking > Whitelist.";
			}
			else if (text.Contains("trendmicro", StringComparison.OrdinalIgnoreCase) || text.Contains("Trend Micro", StringComparison.OrdinalIgnoreCase))
			{
				who = "Trend Micro's web protection";
			}
			else
			{
				Uri location2 = response.Headers.Location;
				if ((object)location2 != null && location2.IsAbsoluteUri && location2.Host != host)
				{
					who = "A web filter (" + location2.Host + ")";
				}
			}
		}
		catch (Exception ex) when (((Func<bool>)delegate
		{
			// Could not convert BlockContainer to single expression
			bool flag = !cancellation.IsCancellationRequested;
			if (flag)
			{
				flag = ((ex is HttpRequestException || ex is IOException || ex is TaskCanceledException) ? true : false);
			}
			return flag;
		}).Invoke())
		{
			Log.Write("network: over plain HTTP: " + ex.Message);
		}
		return $"{who} is blocking {host}. {where} Or use Link folder with a build you already have.";
	}
}
