using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

namespace ReTilted.Launcher.Services;

public static class FileRepair
{
	private const string New = ".rewyndhq-new";

	private const string Old = ".rewyndhq-old";

	public static List<string> Different(string from, string to)
	{
		List<string> list = new List<string>();
		foreach (string item in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
		{
			string relativePath = Path.GetRelativePath(from, item);
			if (!Same(item, Path.Combine(to, relativePath)))
			{
				list.Add(relativePath);
			}
		}
		return list;
	}

	private static bool Same(string source, string target)
	{
		try
		{
			FileInfo fileInfo = new FileInfo(source);
			FileInfo fileInfo2 = new FileInfo(target);
			FileInfo fileInfo3 = fileInfo;
			return fileInfo2.Exists && fileInfo3.Length == fileInfo2.Length && Hash(source).SequenceEqual(Hash(target));
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			return false;
		}
	}

	private static byte[] Hash(string file)
	{
		using FileStream source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		return SHA256.HashData(source);
	}

	public static void Replace(string from, string to, IReadOnlyList<string> files)
	{
		try
		{
			foreach (string file in files)
			{
				string text = Path.Combine(from, file);
				string text2 = Path.Combine(to, file) + ".rewyndhq-new";
				string text3 = text;
				Directory.CreateDirectory(Path.GetDirectoryName(text2));
				using (FileStream fileStream = File.OpenRead(text3))
				{
					using FileStream fileStream2 = new FileStream(text2, FileMode.Create, FileAccess.Write);
					fileStream.CopyTo(fileStream2);
					fileStream2.Flush(flushToDisk: true);
				}
				if (!Hash(text3).SequenceEqual(Hash(text2)))
				{
					throw new IOException(file + " didn't reach the disk whole. The disk may be full or failing.");
				}
			}
			foreach (string file2 in files)
			{
				Swap(Path.Combine(to, file2));
			}
		}
		finally
		{
			foreach (string file3 in files)
			{
				TryDelete(Path.Combine(to, file3) + ".rewyndhq-new");
			}
		}
	}

	private static void Swap(string target)
	{
		int num = 1;
		bool flag = default;
		while (true)
		{
			try
			{
				if (File.Exists(target))
				{
					File.SetAttributes(target, FileAttributes.Normal);
				}
				File.Move(target + ".rewyndhq-new", target, overwrite: true);
				break;
			}
			catch (Exception ex) when (((Func<bool>)delegate
			{
				// Could not convert BlockContainer to single expression
				flag = num < 10;
				if (flag)
				{
					flag = ((ex is IOException || ex is UnauthorizedAccessException) ? true : false);
				}
				return flag;
			}).Invoke())
			{
				try
				{
					string text = $"{target}.{Guid.NewGuid():N}{".rewyndhq-old"}";
					File.Move(target, text);
					try
					{
						File.Move(target + ".rewyndhq-new", target);
					}
					catch
					{
						File.Move(text, target);
						throw;
					}
					TryDelete(text);
					break;
				}
				catch (Exception ex2) when ((ex2 is IOException || ex2 is UnauthorizedAccessException) ? true : false)
				{
					if (num >= 9)
					{
						throw;
					}
					Thread.Sleep(500);
				}
			}
			num++;
		}
	}

	public static void ClearOld(string folder)
	{
		try
		{
			EnumerationOptions enumerationOptions = new EnumerationOptions
			{
				RecurseSubdirectories = true,
				IgnoreInaccessible = true
			};
			string[] array = new string[2] { ".rewyndhq-old", ".rewyndhq-new" };
			foreach (string text in array)
			{
				foreach (string item in Directory.EnumerateFiles(folder, "*" + text, enumerationOptions))
				{
					TryDelete(item);
				}
			}
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
		}
	}

	private static void TryDelete(string file)
	{
		try
		{
			File.Delete(file);
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
		}
	}

	public static void NeedSpace(string folder, long bytes)
	{
		string name;
		long num;
		try
		{
			DriveInfo driveInfo = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder)));
			long availableFreeSpace = driveInfo.AvailableFreeSpace;
			name = driveInfo.Name;
			num = availableFreeSpace;
		}
		catch (Exception ex) when ((ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) ? true : false)
		{
			return;
		}
		if (num < bytes)
		{
			throw new IOException($"Drive {name} has {num / 1048576:N0} MB free and this needs about {bytes / 1048576:N0} MB. Free some space (a build download may have filled it), then try again.");
		}
	}
}
