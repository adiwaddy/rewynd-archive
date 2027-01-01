using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace ReTilted.Launcher.Services;

internal static class Native
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct STARTUPINFO
	{
		public int cb;

		public string? lpReserved;

		public string? lpDesktop;

		public string? lpTitle;

		public int dwX;

		public int dwY;

		public int dwXSize;

		public int dwYSize;

		public int dwXCountChars;

		public int dwYCountChars;

		public int dwFillAttribute;

		public int dwFlags;

		public short wShowWindow;

		public short cbReserved2;

		public nint lpReserved2;

		public nint hStdInput;

		public nint hStdOutput;

		public nint hStdError;
	}

	public struct PROCESS_INFORMATION
	{
		public nint hProcess;

		public nint hThread;

		public int dwProcessId;

		public int dwThreadId;
	}

	public delegate bool EnumCallback(nint window, nint parameter);

	public struct JOBOBJECT_BASIC_LIMIT_INFORMATION
	{
		public long PerProcessUserTimeLimit;

		public long PerJobUserTimeLimit;

		public uint LimitFlags;

		public nuint MinimumWorkingSetSize;

		public nuint MaximumWorkingSetSize;

		public uint ActiveProcessLimit;

		public nuint Affinity;

		public uint PriorityClass;

		public uint SchedulingClass;
	}

	public struct IO_COUNTERS
	{
		public ulong a;

		public ulong b;

		public ulong c;

		public ulong d;

		public ulong e;

		public ulong f;
	}

	public struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
	{
		public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;

		public IO_COUNTERS IoInfo;

		public nuint ProcessMemoryLimit;

		public nuint JobMemoryLimit;

		public nuint PeakProcessMemoryUsed;

		public nuint PeakJobMemoryUsed;
	}

	public const uint CREATE_SUSPENDED = 4u;

	public const uint MEM_COMMIT = 4096u;

	public const uint MEM_RESERVE = 8192u;

	public const uint PAGE_READWRITE = 4u;

	public const uint PROCESS_ALL_ACCESS = 2035711u;

	public const uint DESKTOP_ALL_ACCESS = 511u;

	public const uint GENERIC_ALL = 268435456u;

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern bool CreateProcessW(string? app, StringBuilder cmd, nint pa, nint ta, bool inherit, uint flags, nint env, string? cwd, ref STARTUPINFO si, out PROCESS_INFORMATION pi);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern uint ResumeThread(nint thread);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern uint SuspendThread(nint thread);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern bool CloseHandle(nint h);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern nint VirtualAllocEx(nint p, nint addr, nuint size, uint type, uint protect);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern bool WriteProcessMemory(nint p, nint addr, byte[] buf, nuint size, out nuint written);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern uint QueueUserAPC(nint fn, nint thread, nint data);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern nint OpenProcess(uint access, bool inherit, int pid);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern nint CreateRemoteThread(nint process, nint attributes, nuint stack, nint start, nint parameter, uint flags, nint threadId);

	[DllImport("kernel32.dll")]
	public static extern uint WaitForSingleObject(nint handle, uint milliseconds);

	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern bool GetExitCodeThread(nint thread, out nuint code);

	[DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
	public static extern nint GetProcAddress(nint module, string name);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	public static extern nint GetModuleHandleW(string name);

	[DllImport("user32.dll")]
	public static extern bool ShowWindow(nint window, int command);

	[DllImport("user32.dll")]
	public static extern bool EnumWindows(EnumCallback callback, nint parameter);

	[DllImport("user32.dll")]
	public static extern uint GetWindowThreadProcessId(nint window, out uint processId);

	[DllImport("user32.dll")]
	public static extern bool IsWindowVisible(nint window);

	[DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
	public static extern int GetWindowLong(nint window, int index);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
	public static extern int SetWindowLong(nint window, int index, int value);

	public static void HideProcessWindows(int processId)
	{
		EnumWindows((nint window, nint _) =>
		{
			GetWindowThreadProcessId(window, out var processId2);
			if (processId2 == processId)
			{
				HideFromTaskbar(window);
			}
			return true;
		}, IntPtr.Zero);
	}

	public static void HideFromTaskbar(nint window)
	{
		int windowLong = GetWindowLong(window, -20);
		SetWindowLong(window, -20, (windowLong | 0x80) & -262145);
		ShowWindow(window, 0);
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern nint CreateDesktopW(string name, nint device, nint devmode, uint flags, uint access, nint attributes);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool CloseDesktop(nint desktop);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	public static extern nint CreateJobObjectW(nint a, string? name);

	[DllImport("kernel32.dll")]
	public static extern bool SetInformationJobObject(nint job, int cls, ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, int len);

	[DllImport("kernel32.dll")]
	public static extern bool AssignProcessToJobObject(nint job, nint process);

	public static Win32Exception LastError(string what)
	{
		return new Win32Exception(Marshal.GetLastWin32Error(), what);
	}
}
