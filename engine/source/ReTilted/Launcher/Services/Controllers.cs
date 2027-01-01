using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace ReTilted.Launcher.Services;

public static class Controllers
{
	public enum Command
	{
		None,
		Up,
		Down,
		Left,
		Right,
		Select,
		Back,
		Previous,
		Next,
		Start
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct Caps
	{
		public ushort Manufacturer;

		public ushort Product;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string Name;

		public uint XMin;

		public uint XMax;

		public uint YMin;

		public uint YMax;

		public uint ZMin;

		public uint ZMax;

		public uint Buttons;

		public uint MinPeriod;

		public uint MaxPeriod;

		public uint RMin;

		public uint RMax;

		public uint UMin;

		public uint UMax;

		public uint VMin;

		public uint VMax;

		public uint Flags;

		public uint MaxAxes;

		public uint Axes;

		public uint MaxButtons;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string RegistryKey;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string Driver;
	}

	internal readonly record struct Pad(int X, int Y, int LookX, int LookY, int Buttons);

	public sealed class EditTrigger
	{
		private int held;

		public void Reset()
		{
			held = 0;
		}

		public static bool XboxDown(byte value, bool wasDown)
		{
			return value > (wasDown ? 20 : 30);
		}

		public static bool SonyDown(int buttons)
		{
			return (buttons & 0x80) != 0;
		}

		public bool Update(int connected, int pressed)
		{
			int num = held & connected;
			held = pressed & connected;
			if (num != 0)
			{
				return held == 0;
			}
			return false;
		}

		internal bool Released()
		{
			RefreshDevices();
			int num = 0;
			int num2 = 0;
			foreach (uint item in xbox)
			{
				if (XInputGetState(item, out var state) == 0)
				{
					int num3 = 1 << (int)item;
					num |= num3;
					if (XboxDown(state.bRightTrigger, (held & num3) != 0))
					{
						num2 |= num3;
					}
				}
			}
			foreach (uint sonyPad in sonyPads)
			{
				JOYINFOEX info = new JOYINFOEX
				{
					dwSize = Marshal.SizeOf<JOYINFOEX>(),
					dwFlags = 255
				};
				if (joyGetPosEx(sonyPad, ref info) == 0)
				{
					int num4 = 1 << (int)(4 + sonyPad);
					num |= num4;
					if (SonyDown(info.dwButtons))
					{
						num2 |= num4;
					}
				}
			}
			return Update(num, num2);
		}
	}

	public sealed record Status(int XInput, int OtherJoysticks);

	private struct XINPUT_STATE
	{
		public uint dwPacketNumber;

		public ushort wButtons;

		public byte bLeftTrigger;

		public byte bRightTrigger;

		public short sThumbLX;

		public short sThumbLY;

		public short sThumbRX;

		public short sThumbRY;
	}

	private struct JOYINFOEX
	{
		public int dwSize;

		public int dwFlags;

		public int dwXpos;

		public int dwYpos;

		public int dwZpos;

		public int dwRpos;

		public int dwUpos;

		public int dwVpos;

		public int dwButtons;

		public int dwButtonNumber;

		public int dwPOV;

		public int dwReserved1;

		public int dwReserved2;
	}

	private static long refresh;

	private static readonly List<uint> xbox = new List<uint>();

	private static readonly List<uint> sonyPads = new List<uint>();

	public static Command Decode(int buttons, int x, int y, bool sony, int pov = -1)
	{
		if ((buttons & (sony ? 4 : 8192)) != 0)
		{
			return Command.Back;
		}
		if ((buttons & (sony ? 2 : 4096)) != 0)
		{
			return Command.Select;
		}
		if ((buttons & (sony ? 512 : 16)) != 0)
		{
			return Command.Start;
		}
		if ((buttons & (sony ? 16 : 256)) != 0)
		{
			return Command.Previous;
		}
		if ((buttons & (sony ? 32 : 512)) != 0)
		{
			return Command.Next;
		}
		if (sony && pov >= 0 && pov < 36000)
		{
			return ((pov + 4500) / 9000 % 4) switch
			{
				0 => Command.Up, 
				1 => Command.Right, 
				2 => Command.Down, 
				_ => Command.Left, 
			};
		}
		if (!sony)
		{
			if ((buttons & 1) != 0)
			{
				return Command.Up;
			}
			if ((buttons & 2) != 0)
			{
				return Command.Down;
			}
			if ((buttons & 4) != 0)
			{
				return Command.Left;
			}
			if ((buttons & 8) != 0)
			{
				return Command.Right;
			}
		}
		if (Math.Max(Math.Abs(x), Math.Abs(y)) < 17000)
		{
			return Command.None;
		}
		if (Math.Abs(x) <= Math.Abs(y))
		{
			if (y >= 0)
			{
				return Command.Up;
			}
			return Command.Down;
		}
		if (x >= 0)
		{
			return Command.Right;
		}
		return Command.Left;
	}

	[DllImport("winmm.dll", EntryPoint = "joyGetDevCapsW", ExactSpelling = true)]
	private static extern int GetCaps(nuint id, out Caps caps, uint size);

	private static bool IsSony(uint index, Caps caps)
	{
		if (string.IsNullOrEmpty(caps.RegistryKey))
		{
			return false;
		}
		try
		{
			string name = "System\\CurrentControlSet\\Control\\MediaProperties\\PrivateProperties\\Joystick\\" + caps.RegistryKey + "\\CurrentJoystickSettings";
			RegistryKey[] array = new RegistryKey[2]
			{
				Registry.CurrentUser,
				Registry.LocalMachine
			};
			for (int i = 0; i < array.Length; i++)
			{
				using RegistryKey registryKey = array[i].OpenSubKey(name);
				if (registryKey?.GetValue($"Joystick{index + 1}OEMName") is string text && text.Contains("VID_054C", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
		}
		catch (Exception ex) when ((ex is UnauthorizedAccessException || ex is IOException || ex is SecurityException) ? true : false)
		{
		}
		return false;
	}

	internal static bool HasXInput()
	{
		RefreshDevices();
		return xbox.Count > 0;
	}

	internal static bool HasAnyPad()
	{
		RefreshDevices();
		if (xbox.Count <= 0)
		{
			return sonyPads.Count > 0;
		}
		return true;
	}

	internal static Pad? SonyInput()
	{
		RefreshDevices();
		if (xbox.Count > 0)
		{
			return null;
		}
		foreach (uint sonyPad in sonyPads)
		{
			JOYINFOEX info = new JOYINFOEX
			{
				dwSize = Marshal.SizeOf<JOYINFOEX>(),
				dwFlags = 255
			};
			if (joyGetPosEx(sonyPad, ref info) == 0)
			{
				return new Pad(info.dwXpos - 32768, info.dwYpos - 32768, info.dwZpos - 32768, info.dwRpos - 32768, info.dwButtons);
			}
		}
		return null;
	}

	internal static bool AimHeld()
	{
		RefreshDevices();
		foreach (uint item in xbox)
		{
			if (XInputGetState(item, out var state) == 0 && state.bLeftTrigger > 30)
			{
				return true;
			}
		}
		Pad? pad = SonyInput();
		if (pad.HasValue)
		{
			return (pad.GetValueOrDefault().Buttons & 0x40) != 0;
		}
		return false;
	}

	internal static bool StickActive()
	{
		Read();
		foreach (uint item in xbox)
		{
			if (XInputGetState(item, out var state) == 0 && (Math.Abs((int)state.sThumbLX) > 9000 || Math.Abs((int)state.sThumbLY) > 9000))
			{
				return true;
			}
		}
		foreach (uint sonyPad in sonyPads)
		{
			JOYINFOEX info = new JOYINFOEX
			{
				dwSize = Marshal.SizeOf<JOYINFOEX>(),
				dwFlags = 255
			};
			if (joyGetPosEx(sonyPad, ref info) == 0 && (Math.Abs(info.dwXpos - 32768) > 9000 || Math.Abs(info.dwYpos - 32768) > 9000))
			{
				return true;
			}
		}
		return false;
	}

	internal static int DriveAxis()
	{
		Read();
		foreach (uint item in xbox)
		{
			if (XInputGetState(item, out var state) == 0)
			{
				if (state.bRightTrigger > 60 || state.bLeftTrigger > 60)
				{
					return Math.Sign(state.bRightTrigger - state.bLeftTrigger);
				}
				if (Math.Abs((int)state.sThumbLY) > 12000)
				{
					return Math.Sign(state.sThumbLY);
				}
			}
		}
		foreach (uint sonyPad in sonyPads)
		{
			JOYINFOEX info = new JOYINFOEX
			{
				dwSize = Marshal.SizeOf<JOYINFOEX>(),
				dwFlags = 255
			};
			if (joyGetPosEx(sonyPad, ref info) == 0)
			{
				if ((info.dwButtons & 0xC0) != 0)
				{
					return ((info.dwButtons >> 7) & 1) - ((info.dwButtons >> 6) & 1);
				}
				if (Math.Abs(info.dwYpos - 32768) > 12000)
				{
					return Math.Sign(32768 - info.dwYpos);
				}
			}
		}
		return 0;
	}

	private static void RefreshDevices()
	{
		if (Environment.TickCount64 < refresh)
		{
			return;
		}
		refresh = Environment.TickCount64 + 1000;
		xbox.Clear();
		sonyPads.Clear();
		for (uint num = 0u; num < 4; num++)
		{
			if (XInputGetState(num, out var _) == 0)
			{
				xbox.Add(num);
			}
		}
		uint num2 = Math.Min(joyGetNumDevs(), 16u);
		for (uint num3 = 0u; num3 < num2; num3++)
		{
			JOYINFOEX info = new JOYINFOEX
			{
				dwSize = Marshal.SizeOf<JOYINFOEX>(),
				dwFlags = 255
			};
			if (joyGetPosEx(num3, ref info) == 0 && GetCaps(num3, out var caps, (uint)Marshal.SizeOf<Caps>()) == 0 && (IsSony(num3, caps) || caps.Manufacturer == 1356 || caps.Name.Contains("DualSense", StringComparison.OrdinalIgnoreCase) || caps.Name.Contains("Wireless Controller", StringComparison.OrdinalIgnoreCase) || caps.Name.Contains("DualShock", StringComparison.OrdinalIgnoreCase)))
			{
				sonyPads.Add(num3);
			}
		}
	}

	public static Command Read()
	{
		RefreshDevices();
		foreach (uint item in xbox)
		{
			if (XInputGetState(item, out var state) == 0)
			{
				Command command = Decode(state.wButtons, state.sThumbLX, state.sThumbLY, sony: false);
				if (command != Command.None)
				{
					return command;
				}
			}
		}
		foreach (uint sonyPad in sonyPads)
		{
			JOYINFOEX info = new JOYINFOEX
			{
				dwSize = Marshal.SizeOf<JOYINFOEX>(),
				dwFlags = 255
			};
			if (joyGetPosEx(sonyPad, ref info) == 0)
			{
				Command command2 = Decode(info.dwButtons, info.dwXpos - 32768, 32768 - info.dwYpos, sony: true, info.dwPOV);
				if (command2 != Command.None)
				{
					return command2;
				}
			}
		}
		return Command.None;
	}

	internal static double Scroll()
	{
		foreach (uint item in xbox)
		{
			if (XInputGetState(item, out var state) == 0)
			{
				double num = Of(state.sThumbRY);
				if (num != 0.0)
				{
					return num;
				}
			}
		}
		Pad? pad = SonyInput();
		if (!pad.HasValue)
		{
			return 0.0;
		}
		return Of(-pad.GetValueOrDefault().LookY);
		static double Of(int y)
		{
			if (Math.Abs(y) >= 9000)
			{
				return Math.Clamp((double)(Math.Abs(y) - 9000) / 23000.0, 0.0, 1.0) * (double)Math.Sign(y);
			}
			return 0.0;
		}
	}

	internal static int? PressedButton()
	{
		RefreshDevices();
		int? result;
		foreach (uint item in xbox)
		{
			if (XInputGetState(item, out var state) != 0)
			{
				continue;
			}
			result = XboxButton(state.wButtons, state.bLeftTrigger);
			if (!result.HasValue)
			{
				continue;
			}
			int valueOrDefault = result.GetValueOrDefault();
			result = valueOrDefault;
			goto IL_0100;
		}
		foreach (uint sonyPad in sonyPads)
		{
			JOYINFOEX info = new JOYINFOEX
			{
				dwSize = Marshal.SizeOf<JOYINFOEX>(),
				dwFlags = 255
			};
			if (joyGetPosEx(sonyPad, ref info) != 0)
			{
				continue;
			}
			int? num = SonyButton(info.dwButtons, info.dwPOV);
			if (!num.HasValue)
			{
				continue;
			}
			int valueOrDefault2 = num.GetValueOrDefault();
			result = valueOrDefault2;
			goto IL_0100;
		}
		return null;
		IL_0100:
		return result;
	}

	public static int? XboxButton(int buttons, int leftTrigger)
	{
		(int, int)[] array = new (int, int)[12]
		{
			(8192, 0),
			(4096, 1),
			(16384, 2),
			(32768, 3),
			(128, 4),
			(64, 5),
			(256, 6),
			(512, 7),
			(1, 8),
			(2, 9),
			(4, 10),
			(8, 11)
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (num, value) = array[i];
			if ((buttons & num) != 0)
			{
				return value;
			}
		}
		if (leftTrigger <= 120)
		{
			return null;
		}
		return 12;
	}

	public static int? SonyButton(int buttons, int pov)
	{
		(int, int)[] array = new (int, int)[9]
		{
			(4, 0),
			(2, 1),
			(1, 2),
			(8, 3),
			(2048, 4),
			(1024, 5),
			(16, 6),
			(32, 7),
			(64, 12)
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (num, value) = array[i];
			if ((buttons & num) != 0)
			{
				return value;
			}
		}
		return pov switch
		{
			0 => (int?)8, 
			18000 => 9, 
			27000 => 10, 
			9000 => 11, 
			_ => null, 
		};
	}

	public static Status Detect()
	{
		int num = 0;
		for (uint num2 = 0u; num2 < 4; num2++)
		{
			try
			{
				if (XInputGetState(num2, out var _) == 0)
				{
					num++;
				}
			}
			catch (DllNotFoundException)
			{
				break;
			}
			catch (EntryPointNotFoundException)
			{
				break;
			}
		}
		int num3 = 0;
		try
		{
			uint val = joyGetNumDevs();
			JOYINFOEX info = new JOYINFOEX
			{
				dwSize = Marshal.SizeOf<JOYINFOEX>(),
				dwFlags = 255
			};
			for (uint num4 = 0u; num4 < Math.Min(val, 16u); num4++)
			{
				if (joyGetPosEx(num4, ref info) == 0)
				{
					num3++;
				}
			}
		}
		catch (DllNotFoundException)
		{
		}
		return new Status(num, Math.Max(0, num3 - num));
	}

	[DllImport("xinput1_4.dll")]
	private static extern uint XInputGetState(uint index, out XINPUT_STATE state);

	[DllImport("winmm.dll")]
	private static extern uint joyGetNumDevs();

	[DllImport("winmm.dll")]
	private static extern uint joyGetPosEx(uint id, ref JOYINFOEX info);
}
