using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace ReTilted.Launcher.Services;

public static class BuildFiles
{
	public static IReadOnlyDictionary<int, BuildManifest> Load(Stream packed)
	{
		using GZipStream utf8Json = new GZipStream(packed, CompressionMode.Decompress);
		using JsonDocument jsonDocument = JsonDocument.Parse(utf8Json);
		Dictionary<string, string> dictionary = jsonDocument.RootElement.GetProperty("programs").EnumerateObject().ToDictionary((JsonProperty p) => p.Name, (JsonProperty p) => p.Value.GetString());
		Dictionary<int, BuildManifest> dictionary2 = new Dictionary<int, BuildManifest>();
		foreach (JsonElement item in jsonDocument.RootElement.GetProperty("archives").EnumerateArray())
		{
			List<BuildFile> list = new List<BuildFile>();
			long num = 0L;
			foreach (JsonElement item2 in item.GetProperty("files").EnumerateArray())
			{
				string[] array = item2.GetString().Split('|', 3);
				long num2 = long.Parse(array[0], CultureInfo.InvariantCulture);
				list.Add(new BuildFile(array[2], num2, uint.Parse(array[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture), IsProgram(array[2]) ? dictionary[$"{num2}-{array[1]}"] : null));
				num += num2;
			}
			int @int = item.GetProperty("changelist").GetInt32();
			dictionary2.TryAdd(@int, new BuildManifest
			{
				Url = item.GetProperty("url").GetString(),
				Size = item.GetProperty("size").GetInt64(),
				Etag = item.GetProperty("etag").GetString(),
				Changelist = @int,
				Root = item.GetProperty("root").GetString(),
				Files = list,
				InstalledSize = num
			});
		}
		return dictionary2;
	}

	public static bool IsProgram(string path)
	{
		if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			return path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}
}
