using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ReTilted.Launcher.Services;

public static class JobObject
{
	private static readonly nint Job = Create();

	private static nint Create()
	{
		nint num = Native.CreateJobObjectW(IntPtr.Zero, null);
		Native.JOBOBJECT_EXTENDED_LIMIT_INFORMATION info = new Native.JOBOBJECT_EXTENDED_LIMIT_INFORMATION
		{
			BasicLimitInformation = 
			{
				LimitFlags = 8192u
			}
		};
		Native.SetInformationJobObject(num, 9, ref info, Marshal.SizeOf<Native.JOBOBJECT_EXTENDED_LIMIT_INFORMATION>());
		return num;
	}

	public static void Add(Process p)
	{
		Native.AssignProcessToJobObject(Job, p.Handle);
	}

	public static void Add(nint processHandle)
	{
		Native.AssignProcessToJobObject(Job, processHandle);
	}
}
