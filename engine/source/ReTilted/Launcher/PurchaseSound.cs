using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows;
using System.Windows.Media;
using System.Windows.Resources;
using System.Windows.Threading;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher;

public static class PurchaseSound
{
	private static byte[]? _wav;

	private static MediaPlayer? _custom;

	public static string? BuiltIn(string name = "buy.mp3")
	{
		try
		{
			string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RewyndFN", "Sounds", name);
			StreamResourceInfo resourceStream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Sounds/" + name));
			if (resourceStream == null)
			{
				return null;
			}
			using Stream stream = resourceStream.Stream;
			if (!File.Exists(text) || new FileInfo(text).Length != stream.Length)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(text));
				using FileStream destination = File.Create(text);
				stream.CopyTo(destination);
			}
			return text;
		}
		catch (Exception ex)
		{
			Log.Write("purchase sound: " + ex.Message);
			return null;
		}
	}

	public static void Play(string customFile = "")
	{
		bool flag = false;
		if (customFile.Length == 0 || !File.Exists(customFile))
		{
			customFile = BuiltIn() ?? "";
			flag = customFile.Length > 0;
		}
		if (customFile.Length > 0 && File.Exists(customFile))
		{
			try
			{
				_custom?.Close();
				MediaPlayer player = new MediaPlayer
				{
					Volume = 0.9
				};
				_custom = player;
				player.Open(new Uri(customFile));
				player.Play();
				DispatcherTimer stop = new DispatcherTimer
				{
					Interval = TimeSpan.FromSeconds(flag ? 4 : 2)
				};
				stop.Tick += (object? _, EventArgs _) =>
				{
					stop.Stop();
					player.Stop();
					player.Close();
				};
				stop.Start();
				return;
			}
			catch (Exception ex)
			{
				Log.Write("purchase sound: " + customFile + ": " + ex.Message);
			}
		}
		try
		{
			if (_wav == null)
			{
				_wav = Make();
			}
			new SoundPlayer(new MemoryStream(_wav)).Play();
		}
		catch (Exception ex2)
		{
			Log.Write("purchase sound: " + ex2.Message);
		}
	}

	private static byte[] Make()
	{
		int length = 57330;
		double[] samples = new double[length];
		Random random = new Random(7);
		double num = 0.0;
		for (int i = 0; (double)i < 8820.0; i++)
		{
			double num2 = (double)i / 44100.0;
			num += (random.NextDouble() * 2.0 - 1.0 - num) * (0.05 + num2 * 1.2);
			samples[i] += num * Math.Sin(Math.PI * num2 / 0.2) * 0.35;
		}
		Bell(0.16, 1318.5, 0.32, 7.0);
		Bell(0.27, 1975.5, 0.34, 5.5);
		double[] array = new double[4] { 2637.0, 3135.9, 3951.1, 5274.0 };
		for (int j = 0; j < array.Length; j++)
		{
			Bell(0.42 + (double)j * 0.055, array[j], 0.1, 9.0);
		}
		double num3 = ((IEnumerable<double>)samples).Max((Func<double, double>)Math.Abs);
		byte[] array2 = new byte[length * 2];
		for (int k = 0; k < length; k++)
		{
			short num4 = (short)Math.Clamp(samples[k] / num3 * 0.8 * 32767.0, -32768.0, 32767.0);
			array2[k * 2] = (byte)num4;
			array2[k * 2 + 1] = (byte)(num4 >> 8);
		}
		using (MemoryStream memoryStream = new MemoryStream())
		{
			using BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
			binaryWriter.Write("RIFF"u8.ToArray());
			binaryWriter.Write(36 + array2.Length);
			binaryWriter.Write("WAVEfmt "u8.ToArray());
			binaryWriter.Write(16);
			binaryWriter.Write((short)1);
			binaryWriter.Write((short)1);
			binaryWriter.Write(44100);
			binaryWriter.Write(88200);
			binaryWriter.Write((short)2);
			binaryWriter.Write((short)16);
			binaryWriter.Write("data"u8.ToArray());
			binaryWriter.Write(array2.Length);
			binaryWriter.Write(array2);
			binaryWriter.Flush();
			return memoryStream.ToArray();
		}
		void Bell(double start, double frequency, double volume, double decay)
		{
			int num5 = (int)(start * 44100.0);
			for (int l = num5; l < length; l++)
			{
				double num6 = (double)(l - num5) / 44100.0;
				double num7 = Math.Exp((0.0 - num6) * decay) * Math.Min(1.0, num6 * 400.0);
				samples[l] += volume * num7 * (Math.Sin(Math.PI * 2.0 * frequency * num6) + 0.5 * Math.Sin(Math.PI * 2.0 * frequency * 2.76 * num6) * Math.Exp((0.0 - num6) * 6.0) + 0.25 * Math.Sin(Math.PI * 2.0 * frequency * 5.4 * num6) * Math.Exp((0.0 - num6) * 10.0));
			}
		}
	}
}
