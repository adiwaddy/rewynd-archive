using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace ReTilted.Launcher.Services;

public static class StarterPool
{
	private static List<PoolItem>? _pool;

	private static List<PoolItem> Pool
	{
		get
		{
			if (_pool != null)
			{
				return _pool;
			}
			try
			{
				using Stream stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/starter-pool.json"))?.Stream;
				_pool = ((stream == null) ? new List<PoolItem>() : (JsonSerializer.Deserialize<List<PoolItem>>(stream) ?? new List<PoolItem>()));
			}
			catch (Exception ex)
			{
				Log.Write("starter pool unreadable: " + ex.Message);
				_pool = new List<PoolItem>();
			}
			return _pool;
		}
	}

	private static int Seed(string s)
	{
		uint num = 2166136261u;
		foreach (char c in s)
		{
			num ^= c;
			num *= 16777619;
		}
		return (int)(num & 0x7FFFFFFF);
	}

	public static IReadOnlyList<RandomPack> PacksFor(string accountId)
	{
		List<PoolItem> pool = Pool;
		Random random = new Random(Seed(string.IsNullOrEmpty(accountId) ? Environment.MachineName : accountId));
		HashSet<string> used = new HashSet<string>();
		string[] array = new string[3] { "legendary", "epic", "rare" };
		List<RandomPack> list = new List<RandomPack>();
		string[] array2 = array;
		foreach (string text in array2)
		{
			PoolItem poolItem = Pick(pool, random, used, "Outfit", text) ?? Pick(pool, random, used, "Outfit", null);
			PoolItem poolItem2 = Pick(pool, random, used, "Pickaxe", (text == "legendary") ? "epic" : text) ?? Pick(pool, random, used, "Pickaxe", null);
			PoolItem poolItem3 = ((random.Next(2) == 0) ? (Pick(pool, random, used, "Glider", text) ?? Pick(pool, random, used, "Glider", null)) : (Pick(pool, random, used, "Back Bling", text) ?? Pick(pool, random, used, "Back Bling", null)));
			PoolItem[] array3 = new PoolItem[3] { poolItem, poolItem2, poolItem3 }.Where((PoolItem x) => x != null).Cast<PoolItem>().ToArray();
			if (array3.Length != 0)
			{
				string n = array3[0].n;
				string blurb = ((array3.Length == 3) ? $"The {array3[0].n} outfit, the {array3[1].n} pickaxe and the {array3[2].n} {array3[2].k.ToLowerInvariant()}." : ("Starts you off with " + string.Join(", ", array3.Select((PoolItem x) => x.n)) + "."));
				list.Add(new RandomPack($"pack{list.Count}", n, blurb, array3));
			}
		}
		return list;
	}

	private static PoolItem? Pick(List<PoolItem> pool, Random rng, HashSet<string> used, string kind, string? rarity)
	{
		List<PoolItem> list = pool.Where((PoolItem x) => x.k == kind && (rarity == null || x.r == rarity) && !used.Contains(x.t)).ToList();
		if (list.Count == 0)
		{
			return null;
		}
		PoolItem poolItem = list[rng.Next(list.Count)];
		used.Add(poolItem.t);
		return poolItem;
	}

	public static string[] ChosenItems(string? starterPackId)
	{
		if (!string.IsNullOrEmpty(starterPackId) && starterPackId.Contains(':'))
		{
			return starterPackId.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		}
		return Array.Empty<string>();
	}
}
