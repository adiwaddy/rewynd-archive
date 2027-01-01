using System.IO;

namespace ReTilted.Launcher.Services;

public static class DiskSpace
{
	public static long Available(string folder)
	{
		return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))).AvailableFreeSpace;
	}

	public static void Need(string folder, long bytes, string what)
	{
		string pathRoot = Path.GetPathRoot(Path.GetFullPath(folder));
		long availableFreeSpace = new DriveInfo(pathRoot).AvailableFreeSpace;
		if (bytes + 1073741824 > availableFreeSpace)
		{
			throw new IOException($"{what} needs {Sizes.Text(bytes + 1073741824)} free on {pathRoot} and {Sizes.Text(availableFreeSpace)} is. Free some space, or pick another builds folder at the bottom of the Library.");
		}
	}
}
