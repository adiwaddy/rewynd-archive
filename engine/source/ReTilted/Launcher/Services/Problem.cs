using System;
using System.ComponentModel;
using System.IO;
using ReTilted.Hosting.Dlls;

namespace ReTilted.Launcher.Services;

public sealed record Problem(string Headline, params string[] Steps)
{
	public static Problem NodeMissing()
	{
		return new Problem("The backend can't start: Node.js isn't installed.", "Install Node.js LTS from nodejs.org.", "Close RewyndFN and open it again.");
	}

	public static Problem BackendFilesMissing()
	{
		return new Problem("The backend files are missing.", "Open your RewyndFN folder and run BUILD.cmd again.", "Or download the latest RewyndFN and unpack all of it.");
	}

	public static Problem BackendWontStart(string? why)
	{
		return new Problem("The backend didn't start.", string.IsNullOrWhiteSpace(why) ? "Press Try again." : why.Trim(), "Close every RewyndFN window and open it again.", "Still stuck? Open the logs and send backend.log.");
	}

	public static Problem NoBuild()
	{
		return new Problem("No RewyndFN build imported yet.", "Go to Library, pick a season and press Download.", "Or link a build folder you already have.");
	}

	public static Problem WrongBuild(string found)
	{
		return new Problem("That folder is RewyndFN " + found + ", which RewyndFN doesn't play.", "RewyndFN plays RewyndFN 1.1 to 14.60. Download one in the Library.");
	}

	public static Problem NoName()
	{
		return new Problem("Pick a player name first.", "Type it in the box above and press Enter. 3 to 24 characters: letters, numbers, symbols and spaces are fine, offensive names are not.");
	}

	public static Problem DllMissing(string dll)
	{
		return new Problem(dll + " is missing.", "Run BUILD.cmd in your RewyndFN folder.", "If Windows Security removed it, allow it under Protection history, then build again.");
	}

	public static Problem FromDll(DllTrouble trouble, bool filesMissing)
	{
		string text = (filesMissing ? "Then press Repair files: it downloads RewyndFN's signed files again and keeps your settings and progress." : "Then press Try again.");
		string headline = (trouble.Server ? "Matches can't start on this PC." : "RewyndFN can't start with RewyndFN on this PC.");
		return trouble.Block switch
		{
			DllBlock.Policy => new Problem(headline, trouble.Message + ".", "Check Windows Security > App & browser control > Smart App Control settings. It has no list of allowed apps, and on some PCs it can't be turned back on once it's off, so read what Windows says there first.", text), 
			DllBlock.Damaged => new Problem(headline, trouble.Message + ".", filesMissing ? "Press Repair files." : "Press Try again. RewyndFN copies the file again."), 
			DllBlock.Memory => new Problem(headline, trouble.Message + ".", "Close other programs, then press Try again."), 
			_ => new Problem(headline, trouble.Message + ".", "Open Windows Security > Virus & threat protection > Protection history, open the entry for this file and choose Restore or Allow. With another antivirus: its quarantine list.", text), 
		};
	}

	public static Problem FromGameStart(Exception ex)
	{
		if (!(ex is FileNotFoundException ex2))
		{
			if (ex is Win32Exception { NativeErrorCode: var nativeErrorCode })
			{
				switch (nativeErrorCode)
				{
				case 5:
					return new Problem("Windows blocked RewyndFN from starting.", "Open Windows Security > Virus & threat protection > Protection history and allow RewyndFN.", "Try Play again.");
				case 2:
				case 3:
					return new Problem("RewyndFN's files can't be found anymore.", "Check the build folder still exists, then import it again in Library.");
				case 740:
					return new Problem("RewyndFN needs to run as administrator on this PC.", "Right-click RewyndFN and choose Run as administrator.");
				}
			}
		}
		else if (ex2.Message.Contains(".dll"))
		{
			return DllMissing(ex2.Message.Split(' ')[0]);
		}
		return new Problem("RewyndFN didn't start.", "Try Play again.", "Still stuck? Open the logs and send launcher.log.");
	}
}
