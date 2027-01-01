using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace ReTilted.Launcher.Services;

public static class IconCache
{
	private static readonly HttpClient Http = CreateClient();

	private static readonly string Dir = Path.Combine(Paths.Data, "icon-cache");

	private static HttpClient CreateClient()
	{
		HttpClient httpClient = new HttpClient();
		httpClient.Timeout = TimeSpan.FromSeconds(15L);
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("RewyndHQ-Launcher/1.0");
		httpClient.DefaultRequestHeaders.Accept.ParseAdd("image/png");
		return httpClient;
	}

	private static string FileFor(string url)
	{
		string text = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(url))).Substring(0, 16).ToLowerInvariant();
		return Path.Combine(Dir, text + ".png");
	}

	public static async Task<BitmapImage?> GetAsync(string url, int decodeWidth = 256)
	{
		if (string.IsNullOrEmpty(url))
		{
			return null;
		}
		string file = FileFor(url);
		try
		{
			if (!File.Exists(file))
			{
				Directory.CreateDirectory(Dir);
				byte[] bytes = await Http.GetByteArrayAsync(url).ConfigureAwait(continueOnCapturedContext: false);
				string tmp = file + ".tmp";
				await File.WriteAllBytesAsync(tmp, bytes).ConfigureAwait(continueOnCapturedContext: false);
				File.Move(tmp, file, overwrite: true);
			}
			BitmapImage bitmapImage = new BitmapImage();
			using (FileStream streamSource = File.OpenRead(file))
			{
				bitmapImage.BeginInit();
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.DecodePixelWidth = decodeWidth;
				bitmapImage.StreamSource = streamSource;
				bitmapImage.EndInit();
			}
			bitmapImage.Freeze();
			return bitmapImage;
		}
		catch (Exception ex)
		{
			Log.Write("icon load failed " + url + ": " + ex.Message);
			try
			{
				if (File.Exists(file))
				{
					File.Delete(file);
				}
			}
			catch
			{
			}
			return null;
		}
	}
}
