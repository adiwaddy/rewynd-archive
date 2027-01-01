using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using ReTilted.Hosting.Builds;

namespace ReTilted.Launcher.Services;

public static class ExeCheck
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct WinTrustFileInfo
	{
		public uint cbStruct;

		[MarshalAs(UnmanagedType.LPWStr)]
		public string pcwszFilePath;

		public nint hFile;

		public nint pgKnownSubject;
	}

	private struct WinTrustData
	{
		public uint cbStruct;

		public nint pPolicyCallbackData;

		public nint pSIPClientData;

		public uint dwUIChoice;

		public uint fdwRevocationChecks;

		public uint dwUnionChoice;

		public nint pFile;

		public uint dwStateAction;

		public nint hWVTStateData;

		public nint pwszURLReference;

		public uint dwProvFlags;

		public uint dwUIContext;

		public nint pSignatureSettings;
	}

	private static readonly Dictionary<string, (DateTime Stamp, bool Intact)> Cache = new Dictionary<string, (DateTime, bool)>(StringComparer.OrdinalIgnoreCase);

	public static HashSet<string> Trusted { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	public static string KeyOf(string exe)
	{
		FileInfo fileInfo = new FileInfo(exe);
		return $"{fileInfo.FullName}|{fileInfo.Length}|{fileInfo.LastWriteTimeUtc.Ticks}";
	}

	public static IReadOnlyList<string> Tampered(string buildRoot)
	{
		string path = Path.Combine(buildRoot, "FortniteGame", "Binaries", "Win64");
		if (!Directory.Exists(path))
		{
			return Array.Empty<string>();
		}
		List<string> list = new List<string>();
		list.AddRange(Directory.EnumerateFiles(path).Where(BuildFiles.IsProgram).Where((string file) =>
		{
			try
			{
				return Verify(file) == -2146869232;
			}
			catch (Exception ex)
			{
				Log.Write("exe check: " + file + ": " + ex.Message);
				return false;
			}
		}));
		return new _003C_003Ez__ReadOnlyList<string>(list);
	}

	public static bool Intact(string exe)
	{
		try
		{
			if (!File.Exists(exe))
			{
				return true;
			}
			if (Trusted.Contains(KeyOf(exe)))
			{
				return true;
			}
			try
			{
				if (ExePatcher.RestoreWhitelist(exe))
				{
					Log.Write("exe check: restored " + exe + " to Epic's original whitelist");
					lock (Cache)
					{
						Cache.Remove(exe);
					}
				}
			}
			catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
			{
				Log.Write("exe check: couldn't restore " + exe + ": " + ex.Message);
			}
			DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(exe);
			lock (Cache)
			{
				if (Cache.TryGetValue(exe, out (DateTime, bool) value) && value.Item1 == lastWriteTimeUtc)
				{
					return value.Item2;
				}
			}
			bool flag = Verify(exe) != -2146869232;
			lock (Cache)
			{
				Cache[exe] = (lastWriteTimeUtc, flag);
			}
			if (!flag)
			{
				Log.Write("exe check: " + exe + " doesn't match Epic's signature (changed after release)");
			}
			return flag;
		}
		catch (Exception ex2)
		{
			Log.Write("exe check: " + ex2.Message);
			return true;
		}
	}

	private static int Verify(string path)
	{
		WinTrustFileInfo structure = new WinTrustFileInfo
		{
			cbStruct = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
			pcwszFilePath = path
		};
		nint num = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());
		try
		{
			Marshal.StructureToPtr(structure, num, fDeleteOld: false);
			WinTrustData data = new WinTrustData
			{
				cbStruct = (uint)Marshal.SizeOf<WinTrustData>(),
				dwUIChoice = 2u,
				fdwRevocationChecks = 0u,
				dwUnionChoice = 1u,
				pFile = num,
				dwStateAction = 0u,
				dwProvFlags = 6144u
			};
			Guid action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
			return WinVerifyTrust(IntPtr.Zero, ref action, ref data);
		}
		finally
		{
			Marshal.FreeHGlobal(num);
		}
	}

	[DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
	private static extern int WinVerifyTrust(nint hwnd, ref Guid action, ref WinTrustData data);
}
