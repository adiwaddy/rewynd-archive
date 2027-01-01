using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Threading;

namespace ReTilted.Launcher.Services;

public sealed class InputMods : IDisposable
{
	private delegate nint HookProc(int code, nint wParam, nint lParam);

	private struct KBDLLHOOKSTRUCT
	{
		public uint vkCode;

		public uint scanCode;

		public uint flags;

		public uint time;

		public nint dwExtraInfo;
	}

	private struct MSLLHOOKSTRUCT
	{
		public int x;

		public int y;

		public uint mouseData;

		public uint flags;

		public uint time;

		public nint dwExtraInfo;
	}

	private struct MOUSEINPUT
	{
		public int dx;

		public int dy;

		public uint mouseData;

		public uint dwFlags;

		public uint time;

		public nint dwExtraInfo;
	}

	private struct KEYBDINPUT
	{
		public ushort wVk;

		public ushort wScan;

		public uint dwFlags;

		public uint time;

		public nint dwExtraInfo;
	}

	[StructLayout(LayoutKind.Explicit)]
	private struct InputUnion
	{
		[FieldOffset(0)]
		public MOUSEINPUT mi;

		[FieldOffset(0)]
		public KEYBDINPUT ki;
	}

	private struct INPUT
	{
		public uint type;

		public InputUnion u;
	}

	private struct MSG
	{
		public nint hwnd;

		public uint message;

		public nint wParam;

		public nint lParam;

		public uint time;

		public int x;

		public int y;
	}

	private struct RAWINPUTDEVICE
	{
		public ushort usUsagePage;

		public ushort usUsage;

		public uint dwFlags;

		public nint hwndTarget;
	}

	private const int WH_KEYBOARD_LL = 13;

	private const int WH_MOUSE_LL = 14;

	private const int WM_KEYDOWN = 256;

	private const int WM_KEYUP = 257;

	private const int WM_SYSKEYDOWN = 260;

	private const int WM_SYSKEYUP = 261;

	private const int WM_LBUTTONDOWN = 513;

	private const int WM_LBUTTONUP = 514;

	private const uint INPUT_MOUSE = 0u;

	private const uint INPUT_KEYBOARD = 1u;

	private const uint KEYEVENTF_KEYUP = 2u;

	private const uint KEYEVENTF_SCANCODE = 8u;

	private const uint MOUSEEVENTF_LEFTDOWN = 2u;

	private const uint MOUSEEVENTF_LEFTUP = 4u;

	private static readonly nint Mark = new IntPtr(1381256276);

	private readonly Func<int?> _gamePid;

	private readonly Func<GameLink?> _link;

	private readonly Dispatcher _dispatcher;

	private readonly HookProc _keyboardProc;

	private readonly HookProc _mouseProc;

	private nint _keyboardHook;

	private nint _mouseHook;

	private readonly Timer _turbo;

	private readonly Timer _repress;

	private readonly ConcurrentDictionary<int, byte> _down = new ConcurrentDictionary<int, byte>();

	private bool _lmb;

	private long _lmbSince;

	private volatile bool _autoRunning;

	private readonly SprintInput _sprint = new SprintInput();

	private readonly DispatcherTimer _drive;

	private int _driveKey;

	private long _lastConfirm = -100L;

	private Thread? _hookThread;

	private uint _hookThreadId;

	private bool _hookHasMouse;

	private int _padButtons;

	private volatile bool _turboUp;

	private const uint WM_INPUT = 255u;

	private const uint RID_INPUT = 268435459u;

	private const uint RIDEV_INPUTSINK = 256u;

	private const uint RIDEV_REMOVE = 1u;

	private static readonly nint HWND_MESSAGE = new IntPtr(-3);

	public bool PadFallback { get; set; }

	public bool CustomFov { get; set; }

	public bool WantsNativeSprint
	{
		get
		{
			if (!_autoRunning)
			{
				return SprintByDefault;
			}
			return true;
		}
	}

	public bool ClientSprints { get; set; }

	public bool AutoRun { get; set; }

	public int AutoRunKey { get; set; } = 187;

	public Key ForwardKey { get; set; } = Key.W;

	public Key BackKey { get; set; } = Key.S;

	public Key LeftKey { get; set; } = Key.A;

	public Key RightKey { get; set; } = Key.D;

	public Key SprintKey { get; set; } = Key.LeftShift;

	public bool SprintByDefault { get; set; }

	public bool ConfirmRelease { get; set; }

	public Key ConfirmKey { get; set; } = Key.G;

	public bool ResetRelease { get; set; }

	public Key? ResetKey { get; set; }

	public bool QuadDrive { get; set; }

	public bool PadSprint { get; private set; }

	public bool TurboBuild { get; set; }

	public int TurboBuildMs { get; set; } = 45;

	public bool Running => _hookThread != null;

	private void Drive(int axis)
	{
		int num = ((axis > 0) ? Vk(ForwardKey) : ((axis < 0) ? Vk(BackKey) : 0));
		if (_driveKey != num)
		{
			if (_driveKey != 0 && !_down.ContainsKey(_driveKey))
			{
				Send(_driveKey, down: false);
			}
			_driveKey = 0;
			if (num != 0 && !Held(ForwardKey) && !Held(BackKey))
			{
				Send(num, down: true);
				_driveKey = num;
			}
		}
	}

	private bool Editing()
	{
		if (Running && (ConfirmRelease || ResetRelease) && GameInFront())
		{
			GameLink gameLink = _link();
			if (gameLink != null && gameLink.InMatch)
			{
				return gameLink.Holding == 3;
			}
			return false;
		}
		return false;
	}

	private void ConfirmEdit()
	{
		long tickCount = Environment.TickCount64;
		if (Editing() && !Held(ConfirmKey) && tickCount - _lastConfirm >= 45)
		{
			_lastConfirm = tickCount;
			Send(Vk(ConfirmKey), down: true);
			Send(Vk(ConfirmKey), down: false);
		}
	}

	private void OnResetRelease()
	{
		if (!ResetRelease)
		{
			return;
		}
		_dispatcher.BeginInvoke((Func<Task>)(async () =>
		{
			if (Editing())
			{
				await Task.Delay(40);
				ConfirmEdit();
			}
		}));
	}

	private void OnMouseRelease()
	{
		if (_lmb)
		{
			_lmb = false;
			if (ConfirmRelease)
			{
				_dispatcher.BeginInvoke(new Action(ConfirmEdit));
			}
		}
	}

	public InputMods(Func<int?> gamePid, Func<GameLink?> link, Dispatcher dispatcher)
	{
		_gamePid = gamePid;
		_link = link;
		_dispatcher = dispatcher;
		_drive = new DispatcherTimer(DispatcherPriority.Input, dispatcher)
		{
			Interval = TimeSpan.FromMilliseconds(40L)
		};
		_drive.Tick += (object? _, EventArgs _) =>
		{
			GameLink gameLink = _link();
			bool flag = GameInFront();
			bool flag2 = flag && (gameLink?.InMatch ?? false);
			if (!flag && _autoRunning)
			{
				EndAutoRun();
			}
			UpdatePad(PadFallback ? Controllers.SonyInput() : null);
			gameLink?.RequestZoom(flag2 && CustomFov && Controllers.AimHeld());
			bool flag3 = flag2 && QuadDrive && gameLink.Holding == 5;
			Drive(flag3 ? Controllers.DriveAxis() : 0);
			PadSprint = flag2 && SprintByDefault && !flag3 && Controllers.StickActive() && !Held(ForwardKey) && !Held(BackKey) && !Held(LeftKey) && !Held(RightKey);
			gameLink?.RequestSprint(WantsNativeSprint);
			UpdateSprint();
		};
		_keyboardProc = KeyboardHook;
		_mouseProc = MouseHook;
		_turbo = new Timer((object? _) =>
		{
			TurboTick();
		}, null, -1, -1);
		_repress = new Timer((object? _) =>
		{
			Repress();
		}, null, -1, -1);
	}

	public void Refresh()
	{
		_drive.Interval = TimeSpan.FromMilliseconds((PadFallback || CustomFov) ? 16 : 40);
		_drive.IsEnabled = QuadDrive || SprintByDefault || AutoRun || PadFallback || CustomFov;
		if (!PadFallback)
		{
			UpdatePad(null);
		}
		if (!CustomFov)
		{
			_link()?.RequestZoom(on: false);
		}
		if (!SprintByDefault)
		{
			PadSprint = false;
			_link()?.RequestSprint(on: false);
		}
		if (!QuadDrive)
		{
			Drive(0);
		}
		bool flag = TurboBuild || ConfirmRelease || (ResetRelease && !ResetKey.HasValue);
		bool flag2 = ((AutoRun || SprintByDefault) | flag) || QuadDrive || PadFallback || ResetRelease;
		if (Running && (!flag2 || _hookHasMouse != flag))
		{
			StopHooks();
		}
		if (flag2 && !Running)
		{
			StartHooks(flag);
		}
		if (!AutoRun && _autoRunning)
		{
			EndAutoRun();
		}
		UpdateSprint();
		int num = (TurboBuild ? Math.Clamp(TurboBuildMs, 25, 250) : (-1));
		_turbo.Change(num, num);
		_repress.Change((AutoRun || SprintByDefault) ? 300 : (-1), (AutoRun || SprintByDefault) ? 300 : (-1));
	}

	private void StartHooks(bool withMouse)
	{
		ManualResetEventSlim ready = new ManualResetEventSlim();
		try
		{
			_hookHasMouse = withMouse;
			_hookThread = new Thread(() =>
			{
				_hookThreadId = GetCurrentThreadId();
				nint moduleHandle = GetModuleHandle(Process.GetCurrentProcess().MainModule?.ModuleName);
				_keyboardHook = SetWindowsHookEx(13, _keyboardProc, moduleHandle, 0u);
				nint num = (withMouse ? CreateWindowEx(0u, "STATIC", "RewyndFN input", 0u, 0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) : IntPtr.Zero);
				bool flag = false;
				if (num != IntPtr.Zero)
				{
					RAWINPUTDEVICE rAWINPUTDEVICE = new RAWINPUTDEVICE
					{
						usUsagePage = 1,
						usUsage = 2,
						dwFlags = 256u,
						hwndTarget = num
					};
					flag = RegisterRawInputDevices(new RAWINPUTDEVICE[1] { rAWINPUTDEVICE }, 1u, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
				}
				Log.Write((_keyboardHook == IntPtr.Zero) ? $"input mods: hooks refused ({Marshal.GetLastWin32Error()})" : ("input mods: on (own thread" + ((!withMouse) ? ", keyboard only" : (flag ? ", mouse through Raw Input for turbo building" : ", mouse refused")) + ")"));
				ready.Set();
				MSG msg;
				while (GetMessage(out msg, IntPtr.Zero, 0u, 0u) > 0)
				{
					if (msg.message == 255)
					{
						ReadRawMouse(msg.lParam);
					}
					TranslateMessage(ref msg);
					DispatchMessage(ref msg);
				}
				if (flag)
				{
					RAWINPUTDEVICE rAWINPUTDEVICE2 = new RAWINPUTDEVICE
					{
						usUsagePage = 1,
						usUsage = 2,
						dwFlags = 1u,
						hwndTarget = IntPtr.Zero
					};
					RegisterRawInputDevices(new RAWINPUTDEVICE[1] { rAWINPUTDEVICE2 }, 1u, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
				}
				if (num != IntPtr.Zero)
				{
					DestroyWindow(num);
				}
				if (_keyboardHook != IntPtr.Zero)
				{
					UnhookWindowsHookEx(_keyboardHook);
				}
				_keyboardHook = (_mouseHook = IntPtr.Zero);
			})
			{
				IsBackground = true,
				Name = "RewyndFN input mods",
				Priority = ThreadPriority.Normal
			};
			_hookThread.Start();
			ready.Wait(2000);
		}
		finally
		{
			if (ready != null)
			{
				((IDisposable)ready).Dispose();
			}
		}
	}

	private void StopHooks()
	{
		if (_hookThread != null)
		{
			PostThreadMessage(_hookThreadId, 18u, IntPtr.Zero, IntPtr.Zero);
			_hookThread.Join(2000);
			_hookThread = null;
		}
	}

	public void Stop()
	{
		_turbo.Change(-1, -1);
		_repress.Change(-1, -1);
		_drive.Stop();
		Drive(0);
		ReleaseAll();
		StopHooks();
		_down.Clear();
		_lmb = false;
	}

	private async void Repress()
	{
		try
		{
			if (!_autoRunning)
			{
				return;
			}
			await _dispatcher.InvokeAsync(() =>
			{
				if (_autoRunning)
				{
					int? num = _gamePid();
					if (num.HasValue)
					{
						int valueOrDefault = num.GetValueOrDefault();
						using Process process = Process.GetProcessById(valueOrDefault);
						nint mainWindowHandle = process.MainWindowHandle;
						if (mainWindowHandle != IntPtr.Zero)
						{
							GetWindowThreadProcessId(mainWindowHandle, out var pid);
							if (pid == valueOrDefault)
							{
								int vk = Vk(ForwardKey);
								if (GameInFront())
								{
									Send(vk, down: true);
								}
								else
								{
									EndAutoRun();
								}
							}
						}
						return;
					}
					_autoRunning = false;
				}
			});
		}
		catch (Exception ex)
		{
			Log.Write("auto run: " + ex.Message);
		}
	}

	public void Dispose()
	{
		Stop();
		_turbo.Dispose();
		_repress.Dispose();
	}

	private bool GameInFront()
	{
		int? num = _gamePid();
		if (num.HasValue)
		{
			int valueOrDefault = num.GetValueOrDefault();
			GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
			return pid == valueOrDefault;
		}
		return false;
	}

	private nint KeyboardHook(int code, nint message, nint data)
	{
		if (code >= 0)
		{
			KBDLLHOOKSTRUCT kBDLLHOOKSTRUCT = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(data);
			if (kBDLLHOOKSTRUCT.dwExtraInfo != Mark)
			{
				int num = (int)message;
				int vk = (int)kBDLLHOOKSTRUCT.vkCode;
				bool flag = ((num == 256 || num == 260) ? true : false);
				bool flag2 = flag;
				flag = ((num == 257 || num == 261) ? true : false);
				bool up = flag;
				bool first = flag2 && _down.TryAdd(vk, 0);
				if (up)
				{
					_down.TryRemove(vk, out var _);
				}
				_dispatcher.BeginInvoke((Action)(() =>
				{
					OnKey(vk, first, up);
				}));
			}
		}
		return CallNextHookEx(IntPtr.Zero, code, message, data);
	}

	private unsafe void ReadRawMouse(nint handle)
	{
		byte* ptr = stackalloc byte[64];
		uint size = 64u;
		if (GetRawInputData(handle, 268435459u, (nint)ptr, ref size, 24u) == uint.MaxValue || size < 48 || *(uint*)ptr != 0)
		{
			return;
		}
		ushort num = ((ushort*)(ptr + 24))[2];
		if (((uint*)(ptr + 24))[5] != (uint)((IntPtr)Mark).ToInt64())
		{
			if ((num & 1) != 0)
			{
				_lmb = true;
				_lmbSince = Environment.TickCount64;
			}
			if ((num & 2) != 0)
			{
				OnMouseRelease();
			}
			if ((num & 8) != 0 && !ResetKey.HasValue)
			{
				OnResetRelease();
			}
		}
	}

	private nint MouseHook(int code, nint message, nint data)
	{
		if (code >= 0)
		{
			MSLLHOOKSTRUCT mSLLHOOKSTRUCT = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(data);
			if (mSLLHOOKSTRUCT.dwExtraInfo != Mark && (mSLLHOOKSTRUCT.flags & 1) == 0)
			{
				if ((int)message == 513)
				{
					_lmb = true;
					_lmbSince = Environment.TickCount64;
				}
				else if ((int)message == 514)
				{
					OnMouseRelease();
				}
			}
		}
		return CallNextHookEx(IntPtr.Zero, code, message, data);
	}

	private static int Vk(Key key)
	{
		return KeyInterop.VirtualKeyFromKey(key);
	}

	private bool Held(Key key)
	{
		return _down.ContainsKey(Vk(key));
	}

	private void OnKey(int vk, bool pressed, bool released)
	{
		if (!GameInFront())
		{
			UpdateSprint();
			return;
		}
		if (released)
		{
			Key? resetKey = ResetKey;
			if (resetKey.HasValue)
			{
				Key valueOrDefault = resetKey.GetValueOrDefault();
				if (vk == Vk(valueOrDefault))
				{
					OnResetRelease();
				}
			}
		}
		if (AutoRun & pressed)
		{
			if (AutoRun && vk == AutoRunKey)
			{
				if (_autoRunning)
				{
					EndAutoRun();
				}
				else
				{
					_autoRunning = true;
					Send(Vk(ForwardKey), down: true);
				}
			}
			else if (_autoRunning && (vk == Vk(ForwardKey) || vk == Vk(BackKey)))
			{
				_autoRunning = false;
				if (vk == Vk(BackKey))
				{
					Send(Vk(ForwardKey), down: false);
				}
			}
		}
		UpdateSprint();
	}

	private void EndAutoRun()
	{
		_autoRunning = false;
		if (!Held(ForwardKey))
		{
			Send(Vk(ForwardKey), down: false);
		}
		UpdateSprint();
	}

	private void UpdateSprint()
	{
		bool wantsNativeSprint = WantsNativeSprint;
		if (wantsNativeSprint)
		{
			_link()?.RequestSprint(on: true);
		}
		bool flag = _autoRunning || Held(ForwardKey) || Held(BackKey) || Held(LeftKey) || Held(RightKey);
		bool flag2 = PadSprint && !flag && Controllers.HasAnyPad();
		SprintInput sprint = _sprint;
		int key = Vk(SprintKey);
		int wanted;
		if ((wantsNativeSprint & flag) && (!ClientSprints || _autoRunning) && !flag2)
		{
			GameLink gameLink = _link();
			if (gameLink == null || !gameLink.NativeSprintApplied)
			{
				wanted = (GameInFront() ? 1 : 0);
				goto IL_00c9;
			}
		}
		wanted = 0;
		goto IL_00c9;
		IL_00c9:
		sprint.Update(key, (byte)wanted != 0, _down.ContainsKey, Send);
	}

	private void UpdatePad(Controllers.Pad? state)
	{
		Controllers.Pad valueOrDefault = state.GetValueOrDefault();
		int bits = valueOrDefault.Buttons | ((valueOrDefault.X < -11000) ? 65536 : 0) | ((valueOrDefault.X > 11000) ? 131072 : 0) | ((valueOrDefault.Y < -11000) ? 262144 : 0) | ((valueOrDefault.Y > 11000) ? 524288 : 0);
		int changes = bits ^ _padButtons;
		_padButtons = bits;
		Bind(65536, LeftKey);
		Bind(131072, RightKey);
		Bind(262144, ForwardKey);
		Bind(524288, BackKey);
		Bind(1, Key.R);
		Bind(2, Key.Space);
		Bind(4, Key.LeftCtrl);
		Bind(8, Key.F);
		Bind(16, Key.Q);
		Bind(32, Key.E);
		Bind(512, Key.Escape);
		Bind(1024, SprintKey);
		if ((changes & 0x40) != 0)
		{
			SendMouse(((bits & 0x40) != 0) ? 8u : 16u);
		}
		if ((changes & 0x80) != 0)
		{
			SendMouse(((bits & 0x80) != 0) ? 2u : 4u);
		}
		int num = Axis(valueOrDefault.LookX);
		int num2 = Axis(valueOrDefault.LookY);
		if (num != 0 || num2 != 0)
		{
			INPUT iNPUT = new INPUT
			{
				type = 0u,
				u = new InputUnion
				{
					mi = new MOUSEINPUT
					{
						dx = num,
						dy = num2,
						dwFlags = 1u,
						dwExtraInfo = Mark
					}
				}
			};
			SendInput(1u, new INPUT[1] { iNPUT }, Marshal.SizeOf<INPUT>());
		}
		static int Axis(int v)
		{
			return Math.Sign(v) * Math.Max(0, Math.Abs(v) - 6500) / 1050;
		}
		void Bind(int bit, Key key)
		{
			if ((changes & bit) != 0 && !Held(key))
			{
				Send(Vk(key), (bits & bit) != 0);
			}
		}
	}

	private void ReleaseAll()
	{
		UpdatePad(null);
		if (_autoRunning)
		{
			_autoRunning = false;
			Send(Vk(ForwardKey), down: false);
		}
		_sprint.Update(Vk(SprintKey), wanted: false, _down.ContainsKey, Send);
	}

	private void TurboTick()
	{
		try
		{
			if (TurboBuild && _lmb)
			{
				GameLink gameLink = _link();
				if (gameLink != null && gameLink.Building && GameInFront())
				{
					if (Environment.TickCount64 - _lmbSince >= 120)
					{
						if (!_turboUp)
						{
							SendMouse(4u);
						}
						SendMouse(2u);
						_turboUp = false;
						if (TurboBuildMs > 80)
						{
							Thread.Sleep(30);
							SendMouse(4u);
							_turboUp = true;
						}
						else if (!_lmb)
						{
							SendMouse(4u);
						}
					}
					return;
				}
			}
			if (_turboUp)
			{
				_turboUp = false;
				if (_lmb && GameInFront())
				{
					SendMouse(2u);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("turbo building: " + ex.Message);
		}
	}

	private static void Send(int vk, bool down)
	{
		ushort wScan = (ushort)MapVirtualKey((uint)vk, 0u);
		INPUT iNPUT = new INPUT
		{
			type = 1u,
			u = new InputUnion
			{
				ki = new KEYBDINPUT
				{
					wVk = 0,
					wScan = wScan,
					dwFlags = (uint)(8 | ((!down) ? 2 : 0)),
					dwExtraInfo = Mark
				}
			}
		};
		SendInput(1u, new INPUT[1] { iNPUT }, Marshal.SizeOf<INPUT>());
	}

	private static void SendMouse(uint flags)
	{
		INPUT iNPUT = new INPUT
		{
			type = 0u,
			u = new InputUnion
			{
				mi = new MOUSEINPUT
				{
					dwFlags = flags,
					dwExtraInfo = Mark
				}
			}
		};
		SendInput(1u, new INPUT[1] { iNPUT }, Marshal.SizeOf<INPUT>());
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetWindowsHookEx(int idHook, HookProc proc, nint hMod, uint threadId);

	[DllImport("user32.dll")]
	private static extern bool UnhookWindowsHookEx(nint hook);

	[DllImport("user32.dll")]
	private static extern nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern nint GetModuleHandle(string? name);

	[DllImport("user32.dll")]
	private static extern bool PostMessageW(nint hWnd, int msg, int key, nint flags);

	[DllImport("user32.dll")]
	private static extern uint MapVirtualKeyW(uint key, uint mode);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint hwnd, out int pid);

	[DllImport("user32.dll")]
	private static extern uint SendInput(uint count, INPUT[] inputs, int size);

	[DllImport("user32.dll")]
	private static extern uint MapVirtualKey(uint code, uint mapType);

	[DllImport("user32.dll")]
	private static extern int GetMessage(out MSG msg, nint hwnd, uint min, uint max);

	[DllImport("user32.dll")]
	private static extern bool TranslateMessage(ref MSG msg);

	[DllImport("user32.dll")]
	private static extern nint DispatchMessage(ref MSG msg);

	[DllImport("user32.dll")]
	private static extern bool PostThreadMessage(uint threadId, uint msg, nint wParam, nint lParam);

	[DllImport("kernel32.dll")]
	private static extern uint GetCurrentThreadId();

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);

	[DllImport("user32.dll")]
	private static extern uint GetRawInputData(nint rawInput, uint command, nint data, ref uint size, uint headerSize);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint CreateWindowEx(uint exStyle, string className, string windowName, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

	[DllImport("user32.dll")]
	private static extern bool DestroyWindow(nint hwnd);
}
