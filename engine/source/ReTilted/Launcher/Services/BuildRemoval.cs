using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ReTilted.Launcher.Services;

internal sealed class BuildRemoval
{
	private record Item(string Path, FileAttributes Attributes, long Length, long Modified);

	private readonly List<Item> items = new List<Item>();

	public string Root { get; }

	public long Bytes { get; private set; }

	public int Files { get; private set; }

	public string Size => $"{(decimal)Bytes / 1000000000m:N2} GB ({Bytes:N0} bytes)";

	private BuildRemoval(string root)
	{
		Root = root;
	}

	private static void CheckLink(FileSystemInfo info)
	{
		if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
		{
			throw new IOException("Linked folders and cloud placeholders cannot be deleted here. Check " + info.FullName);
		}
	}

	private static bool Inside(string child, string parent)
	{
		if (!Path.TrimEndingDirectorySeparator(child).Equals(parent, StringComparison.OrdinalIgnoreCase))
		{
			return child.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	public static BuildRemoval Inspect(string path, IEnumerable<string> protectedPaths)
	{
		if (!Path.IsPathFullyQualified(path) || path.StartsWith("\\\\") || path.Contains(".."))
		{
			throw new IOException("Choose a local installation folder.");
		}
		DirectoryInfo directoryInfo = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)));
		if (!directoryInfo.Exists || directoryInfo.Parent == null || directoryInfo.FullName.Contains('~'))
		{
			throw new IOException("This is not a dedicated build folder.");
		}
		foreach (string item in protectedPaths.Append(AppContext.BaseDirectory).Concat(from x in Enum.GetValues<Environment.SpecialFolder>()
			select Environment.GetFolderPath(x, Environment.SpecialFolderOption.DoNotVerify)))
		{
			if (!string.IsNullOrWhiteSpace(item) && Inside(Path.GetFullPath(item), directoryInfo.FullName))
			{
				throw new IOException("This folder contains a protected location or another installation. Use Unlink to keep its files.");
			}
		}
		for (DirectoryInfo directoryInfo2 = directoryInfo; directoryInfo2 != null; directoryInfo2 = directoryInfo2.Parent)
		{
			CheckLink(directoryInfo2);
		}
		BuildRemoval buildRemoval = new BuildRemoval(directoryInfo.FullName);
		buildRemoval.Walk(directoryInfo);
		if (!Directory.Exists(Path.Combine(buildRemoval.Root, "Engine")) || !File.Exists(BuildDetector.ClientPath(buildRemoval.Root)) || !Directory.Exists(Path.Combine(buildRemoval.Root, "FortniteGame", "Content", "Paks")))
		{
			throw new IOException("This folder is missing the expected game files. Use Unlink to keep its files.");
		}
		return buildRemoval;
	}

	private void Walk(DirectoryInfo folder)
	{
		foreach (FileSystemInfo item in folder.GetFileSystemInfos().OrderBy((FileSystemInfo x) => x.Name, StringComparer.Ordinal))
		{
			CheckLink(item);
			if (item is DirectoryInfo directoryInfo)
			{
				bool flag = folder.FullName == Root;
				if (flag)
				{
					bool flag2;
					switch (directoryInfo.Name.ToLowerInvariant())
					{
					case "engine":
					case "fortnitegame":
					case "cloud":
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					flag = !flag2;
				}
				if (flag)
				{
					throw new IOException("There is an extra folder named " + directoryInfo.Name + ". Move it outside the build before deleting.");
				}
				if (folder.FullName != Root && directoryInfo.Name.Equals("FortniteGame", StringComparison.OrdinalIgnoreCase) && Directory.Exists(Path.Combine(directoryInfo.FullName, "Binaries")))
				{
					throw new IOException("A second installation was found inside this folder.");
				}
				Walk(directoryInfo);
			}
			else if (item is FileInfo fileInfo)
			{
				items.Add(new Item(fileInfo.FullName, fileInfo.Attributes, fileInfo.Length, fileInfo.LastWriteTimeUtc.Ticks));
				checked
				{
					Bytes += fileInfo.Length;
				}
				Files++;
			}
		}
		items.Add(new Item(folder.FullName, folder.Attributes, 0L, 0L));
	}

	public void Delete(IEnumerable<string> protectedPaths)
	{
		BuildRemoval buildRemoval = Inspect(Root, protectedPaths);
		if (!items.SequenceEqual(buildRemoval.items))
		{
			throw new IOException("The folder changed after the size check. Review it again.");
		}
		foreach (Item item in items.Where((Item x) => !x.Attributes.HasFlag(FileAttributes.Directory)))
		{
			using (File.OpenHandle(item.Path, FileMode.Open, FileAccess.Read, FileShare.None, FileOptions.None, 0L))
			{
			}
		}
		foreach (Item item2 in items)
		{
			for (DirectoryInfo parent = Directory.GetParent(item2.Path); parent != null; parent = parent.Parent)
			{
				CheckLink(parent);
			}
			if (item2.Attributes.HasFlag(FileAttributes.Directory))
			{
				CheckLink(new DirectoryInfo(item2.Path));
				Directory.Delete(item2.Path, recursive: false);
				continue;
			}
			FileInfo fileInfo = new FileInfo(item2.Path);
			CheckLink(fileInfo);
			if (fileInfo.Length != item2.Length || fileInfo.LastWriteTimeUtc.Ticks != item2.Modified)
			{
				throw new IOException("A file changed during deletion. Removal stopped.");
			}
			if (fileInfo.IsReadOnly)
			{
				fileInfo.IsReadOnly = false;
			}
			fileInfo.Delete();
		}
	}
}
