using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using ReTilted.Hosting.Backend;

namespace ReTilted.Launcher.Services;

public static class FriendProgress
{
	private static readonly HttpClient Own = Client(BackendHost.LocalClient(60));

	private static readonly HttpClient Friend = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(60L),
		MaxResponseContentBufferSize = 33554432L
	};

	private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);

	private static HttpClient Client(HttpClient client)
	{
		client.MaxResponseContentBufferSize = 33554432L;
		return client;
	}

	private static string FileOf(string slot)
	{
		return Path.Combine(Paths.Data, "friend-progress-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(slot))).Substring(0, 16) + ".dat");
	}

	private static JsonObject? Read(string slot)
	{
		try
		{
			string path = FileOf(slot);
			return File.Exists(path) ? (JsonNode.Parse(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser)) as JsonObject) : null;
		}
		catch (Exception ex)
		{
			Log.Write("friend progress: " + ex.GetType().Name + " reading the saved copy");
			return null;
		}
	}

	private static void Write(string slot, JsonObject value)
	{
		string text = FileOf(slot);
		byte[] array = ProtectedData.Protect(Encoding.UTF8.GetBytes(value.ToJsonString()), null, DataProtectionScope.CurrentUser);
		using (FileStream fileStream = new FileStream(text + ".new", FileMode.Create, FileAccess.Write))
		{
			fileStream.Write(array);
			fileStream.Flush(flushToDisk: true);
		}
		File.Move(text + ".new", text, overwrite: true);
	}

	private static async Task<(HttpStatusCode Status, JsonNode? Body)> PostAsync(HttpClient http, string url, JsonObject body)
	{
		using StringContent content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
		using HttpResponseMessage response = await http.PostAsync(url, content);
		string text = await response.Content.ReadAsStringAsync();
		return (Status: response.StatusCode, Body: (response.IsSuccessStatusCode && text.StartsWith('{')) ? JsonNode.Parse(text) : null);
	}

	public static async Task<bool> BringAsync(int ownPort, string friendAddress, string slot, string accountId)
	{
		await Gate.WaitAsync();
		try
		{
			(HttpStatusCode, JsonNode) tuple = await PostAsync(Own, $"http://127.0.0.1:{ownPort}/rewyndhq/api/account/progress", new JsonObject
			{
				["slot"] = slot,
				["id"] = accountId
			});
			HttpStatusCode item = tuple.Item1;
			JsonNode item2 = tuple.Item2;
			string key = item2?["key"]?.GetValue<string>();
			if (key == null)
			{
				Log.Write($"friend progress: nothing to bring ({(int)item})");
				return item == HttpStatusCode.NoContent;
			}
			(HttpStatusCode, JsonNode) tuple2 = await PostAsync(Friend, "http://" + friendAddress + "/rewyndhq/api/friends/progress", new JsonObject { ["carry"] = item2 });
			item = tuple2.Item1;
			JsonNode item3 = tuple2.Item2;
			string text = item3?["result"]?.GetValue<string>();
			if (text == null)
			{
				int num = (int)item;
				text = num.ToString();
			}
			Log.Write("friend progress: brought to the friend's RewyndFN: " + text);
			if (item3 == null)
			{
				return false;
			}
			Write(slot, new JsonObject
			{
				["id"] = accountId,
				["key"] = key
			});
			return true;
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException || ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException || ex is JsonException) ? true : false)
		{
			Log.Write("friend progress: couldn't bring it (" + ex.GetType().Name + ")");
			return false;
		}
		finally
		{
			Gate.Release();
		}
	}

	public static async Task KeepAsync(string friendAddress, string slot)
	{
		await Gate.WaitAsync();
		try
		{
			JsonObject saved = Read(slot);
			if (saved == null)
			{
				return;
			}
			string text = saved["key"]?.GetValue<string>();
			if (text != null)
			{
				JsonNode item = (await PostAsync(Friend, "http://" + friendAddress + "/rewyndhq/api/friends/progress", new JsonObject
				{
					["key"] = text,
					["seen"] = saved["carry"]?["now"]?.GetValue<string>()
				})).Item2;
				if (item != null)
				{
					saved["carry"] = item;
					Write(slot, saved);
					Log.Write($"friend progress: kept (Save the World level {item["level"]})");
				}
			}
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException || ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException || ex is JsonException) ? true : false)
		{
		}
		finally
		{
			Gate.Release();
		}
	}

	public static async Task<int?> BringHomeAsync(int ownPort, string slot)
	{
		await Gate.WaitAsync();
		try
		{
			JsonObject jsonObject = Read(slot);
			if (jsonObject == null)
			{
				return null;
			}
			if (jsonObject["carry"] is JsonObject jsonObject2)
			{
				string text = jsonObject["id"]?.GetValue<string>();
				if (text != null)
				{
					int? level = jsonObject2["level"]?.GetValue<int>();
					(HttpStatusCode, JsonNode) tuple = await PostAsync(Own, $"http://127.0.0.1:{ownPort}/rewyndhq/api/account/progress", new JsonObject
					{
						["slot"] = slot,
						["id"] = text,
						["carry"] = jsonObject2.DeepClone()
					});
					HttpStatusCode item = tuple.Item1;
					string text2 = tuple.Item2?["result"]?.GetValue<string>();
					string text3 = text2;
					if (text3 == null)
					{
						int num = (int)item;
						text3 = num.ToString();
					}
					Log.Write("friend progress: brought home: " + text3);
					if (text2 == null)
					{
						return null;
					}
					File.Delete(FileOf(slot));
					return (text2 == "taken") ? level : ((int?)null);
				}
			}
			File.Delete(FileOf(slot));
			return null;
		}
		catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException || ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException || ex is JsonException) ? true : false)
		{
			Log.Write("friend progress: couldn't bring it home (" + ex.GetType().Name + "); trying again at the next start");
			return null;
		}
		finally
		{
			Gate.Release();
		}
	}
}
