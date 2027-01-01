using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace ReTilted.Launcher.Services;

public static class ModPaks
{
	public static void RetireBubble(string root)
	{
		string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RewyndFN", "Mods", "BubbleTextures-WindowsClient_P.pak");
		InlineArray5<string> buffer = default;
		buffer[0] = root;
		buffer[1] = "FortniteGame";
		buffer[2] = "Content";
		buffer[3] = "Paks";
		buffer[4] = "BubbleTextures-WindowsClient_P.pak";
		string text = Path.Combine(buffer);
		if (!File.Exists(path) || !File.Exists(text))
		{
			return;
		}
		try
		{
			using (FileStream fileStream = File.OpenRead(path))
			{
				using FileStream fileStream2 = File.OpenRead(text);
				if (fileStream.Length != fileStream2.Length || !SHA256.HashData(fileStream).SequenceEqual(SHA256.HashData(fileStream2)))
				{
					return;
				}
			}
			File.Move(text, text + ".disabled-" + Guid.NewGuid().ToString("N"));
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			Log.Write("Couldn't disable legacy texture pack. " + ex.Message);
		}
	}
}
