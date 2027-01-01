using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using ReTilted.Hosting.Backend;

namespace ReTilted.Launcher.Services;

public static class AccountRename
{
	private record Lookup(Settings Settings, int Port, string Owner, string Slot, string Name, string Previous, string? Id, string Folder);

	private static readonly HttpClient Http = BackendHost.LocalClient(12);

	private static readonly Dictionary<Lookup, Task<string?>> Pending = new Dictionary<Lookup, Task<string>>();

	public static async Task<string?> SyncAsync(Settings settings, int port, string? requested = null, string? targetSlot = null, bool create = false)
	{
		if ((requested != null || targetSlot != null) | create)
		{
			return await ResolveAsync(settings, port, requested, targetSlot, create);
		}
		string dataFolder = HostRuntime.Host.Backend.Target.DataFolder;
		Lookup lookup = new Lookup(settings, port, settings.ActiveUserId, settings.ProfileKey, settings.PlayerName, settings.AccountName, settings.LocalAccountIds.GetValueOrDefault(settings.ProfileKey + "|" + dataFolder), dataFolder);
		Task<string?> task;
		lock (Pending)
		{
			if (!Pending.TryGetValue(lookup, out task) || task.IsCompleted)
			{
				Dictionary<Lookup, Task<string?>> pending = Pending;
				Task<string> value;
				task = (value = ResolveAsync(settings, port, null, null, create: false));
				pending[lookup] = value;
			}
		}
		try
		{
			return await task;
		}
		finally
		{
			lock (Pending)
			{
				if (Pending.GetValueOrDefault(lookup) == task)
				{
					Pending.Remove(lookup);
				}
			}
		}
	}

	private static async Task<string?> ResolveAsync(Settings settings, int port, string? requested, string? targetSlot, bool create)
	{
		string originalSlot = settings.ProfileKey;
		string originalName = settings.PlayerName;
		string now = (requested ?? originalName).Trim();
		if (now.Length == 0)
		{
			return "Choose a player name first.";
		}
		if (settings.FriendAddress.Length > 0)
		{
			return (requested == null) ? null : "Leave the remote server before renaming.";
		}
		string owner = settings.ActiveUserId;
		string user = targetSlot ?? settings.ProfileKey;
		if (owner.Length == 0 || (user != owner && !user.StartsWith(owner + ":", StringComparison.Ordinal)))
		{
			return "Sign in again to select this profile.";
		}
		if (settings.PlayerNames.Any((KeyValuePair<string, string> p) => p.Key != user && string.Equals(p.Value, now, StringComparison.OrdinalIgnoreCase)))
		{
			return "That name belongs to a different saved sign-in. Switch accounts to use it.";
		}
		string folder = HostRuntime.Host.Backend.Target.DataFolder;
		string key = user + "|" + folder;
		string id = settings.LocalAccountIds.GetValueOrDefault(key);
		string was = ((targetSlot == null) ? settings.AccountName : settings.PlayerNames.GetValueOrDefault(user, "")).Trim();
		if (was.Length == 0)
		{
			was = now;
		}
		try
		{
			JsonObject body = new JsonObject
			{
				["owner"] = owner,
				["slot"] = user,
				["create"] = create,
				["accountId"] = id,
				["from"] = was,
				["to"] = now
			};
			body["resumeName"] = requested == null && !create && was == now;
			using (HttpResponseMessage response = await VerifyAsync())
			{
				if (response.StatusCode == HttpStatusCode.Forbidden)
				{
					return "The local backend rejected the launcher. Restart RewyndFN to reconnect.";
				}
				if (response.StatusCode == HttpStatusCode.BadRequest)
				{
					return "Check your player name and selected profile, then retry.";
				}
				if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.Conflict)
				{
					Log.Write($"account: profile service returned HTTP {(int)response.StatusCode} on port {port}");
					return (response.StatusCode == HttpStatusCode.NotFound) ? "Profile service missing. Close other launchers and restart RewyndFN." : $"Profile service unavailable (HTTP {(int)response.StatusCode}). Retry Play when the backend is ready.";
				}
				JsonNode jsonNode = JsonNode.Parse(await response.Content.ReadAsStringAsync());
				bool flag = jsonNode != null && jsonNode["renamed"]?.GetValue<bool>() == true;
				string value = jsonNode?["reason"]?.GetValue<string>() ?? "";
				if (Changed())
				{
					return "Account changed. Try again.";
				}
				if (response.IsSuccessStatusCode & flag)
				{
					string text = jsonNode?["accountId"]?.GetValue<string>();
					if (text != null)
					{
						if (string.IsNullOrWhiteSpace(text) || (id != null && id.Length > 0 && id != text))
						{
							return "The backend returned a different profile. Your saved selection was kept.";
						}
						string saved = jsonNode["displayName"]?.GetValue<string>();
						if (saved != null && saved != now)
						{
							if (((requested != null) | create) || was != now || !Names.IsValid(saved) || saved.Contains('@') || settings.PlayerNames.Any((KeyValuePair<string, string> p) => p.Key != user && string.Equals(p.Value, saved, StringComparison.OrdinalIgnoreCase)))
							{
								return "The saved name differs from your selection. Check your profiles before continuing.";
							}
							now = saved;
						}
						if (id == text && settings.ProfileKey == user && settings.PlayerName == now && settings.AccountName == now && settings.PlayerNames.GetValueOrDefault(user) == now)
						{
							return null;
						}
						string valueOrDefault = settings.SelectedSlots.GetValueOrDefault(owner);
						string valueOrDefault2 = settings.PlayerNames.GetValueOrDefault(user);
						string accountName = settings.AccountName;
						settings.SelectedSlots[owner] = user;
						settings.LocalAccountIds[key] = text;
						Dictionary<string, string> playerNames = settings.PlayerNames;
						string key2 = user;
						Settings settings2 = settings;
						string text2 = (settings.AccountName = now);
						string value2 = (settings2.PlayerName = text2);
						playerNames[key2] = value2;
						try
						{
							settings.Save();
						}
						catch
						{
							Restore(settings.SelectedSlots, owner, valueOrDefault);
							Restore(settings.LocalAccountIds, key, id);
							Restore(settings.PlayerNames, user, valueOrDefault2);
							settings.PlayerName = originalName;
							settings.AccountName = accountName;
							throw;
						}
						return null;
					}
				}
				if (response.StatusCode == HttpStatusCode.Conflict)
				{
					Log.Write($"account: can't rename {was} to {now}: {value}");
					return $"Could not switch to {now}. {value}. Your saved profile was kept.";
				}
				Log.Write($"account: rename answered {(int)response.StatusCode} {value}");
			}
			async Task<HttpResponseMessage> SendAsync()
			{
				return await Http.PostAsync($"http://127.0.0.1:{port}/rewyndhq/api/account/rename", new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
			}
			async Task<HttpResponseMessage> VerifyAsync()
			{
				int attempt = 0;
				while (true)
				{
					bool retry = !create && was == now && attempt < 2;
					try
					{
						HttpResponseMessage httpResponseMessage = await SendAsync();
						bool flag2 = !retry;
						if (!flag2)
						{
							int statusCode = (int)httpResponseMessage.StatusCode;
							bool flag3 = (uint)(statusCode - 502) <= 2u;
							flag2 = !flag3;
						}
						if (flag2)
						{
							return httpResponseMessage;
						}
						httpResponseMessage.Dispose();
					}
					catch (HttpRequestException) when (retry)
					{
					}
					await Task.Delay(500 * (attempt + 1));
					if (Changed())
					{
						break;
					}
					attempt++;
				}
				throw new InvalidOperationException("Profile changed while waiting for backend");
			}
		}
		catch (Exception ex) when ((ex is OperationCanceledException || ex is HttpRequestException) ? true : false)
		{
			Log.Write($"account: profile request on port {port} failed ({ex.GetType().Name})");
			return "The local backend did not respond. Your profile is saved. Retry Play when the backend is ready.";
		}
		catch (JsonException)
		{
			Log.Write($"account: invalid profile response on port {port}");
			return "The local service returned an invalid profile response. Restart RewyndFN and retry.";
		}
		catch (Exception ex3) when ((ex3 is IOException || ex3 is UnauthorizedAccessException) ? true : false)
		{
			Log.Write("account: could not save profile settings (" + ex3.GetType().Name + ")");
			return "Your profile was verified, but the launcher couldn't save the selection. Check disk space and folder permissions.";
		}
		catch (Exception ex4)
		{
			Log.Write("account: rename failed: " + ex4.Message);
		}
		return "Could not verify your local profile. Check the backend and try again.";
		bool Changed()
		{
			if (!(owner != settings.ActiveUserId) && !(originalSlot != settings.ProfileKey) && !(originalName != settings.PlayerName) && settings.FriendAddress.Length == 0 && !(folder != HostRuntime.Host.Backend.Target.DataFolder))
			{
				return id != settings.LocalAccountIds.GetValueOrDefault(key);
			}
			return true;
		}
		static void Restore(Dictionary<string, string> values, string k, string? v)
		{
			if (v == null)
			{
				values.Remove(k);
			}
			else
			{
				values[k] = v;
			}
		}
	}
}
