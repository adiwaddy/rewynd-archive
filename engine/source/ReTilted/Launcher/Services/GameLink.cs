using System;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Text;
using System.Threading;

namespace ReTilted.Launcher.Services;

public sealed class GameLink : IDisposable
{
	[Flags]
	public enum KeyFlags : uint
	{
		ConfirmOnRelease = 1u,
		ResetOnRelease = 2u,
		Turbo = 4u,
		NoPreEdit = 8u,
		SprintByDefault = 0x10u
	}

	private const uint Magic = 1263293522u;

	private const int OffMagic = 0;

	private const int OffVersion = 4;

	private const int OffHeartbeat = 8;

	private const int OffInMatch = 12;

	private const int OffHolding = 16;

	private const int OffWantedFov = 24;

	private const int OffCommandSeq = 28;

	private const int OffCommandAck = 32;

	private const int OffCommand = 36;

	private const int CommandChars = 256;

	private const int SizeV1 = 548;

	private const int OffMenuFlags = 548;

	private const int OffMenuKey = 552;

	private const int SizeV2 = 556;

	private const int OffStwHero = 556;

	private const int StwHeroChars = 64;

	private const int SizeV3 = 684;

	private const int OffPotato = 684;

	private const int OffBubble = 688;

	private const int SizeV4 = 692;

	private bool _hasGraphics;

	private const int OffKeys = 692;

	private const int OffExtras = 720;

	private const int SizeV5 = 724;

	private const int OffEventFlags = 724;

	private const int OffEventKey = 728;

	private const int OffEventSeq = 732;

	private const int OffEventAck = 736;

	private const int OffEventCommand = 740;

	private const int EventCommandChars = 64;

	private const int OffEventText = 868;

	private const int EventTextChars = 1024;

	private const int OffEventNote = 2916;

	private const int EventNoteChars = 160;

	private const int OffEventNoteSeq = 3236;

	private const int SizeV6 = 3240;

	private const int OffBusColor = 3240;

	private const int SizeV7 = 3244;

	private bool _hasBusColor;

	private const int OffBusParts = 3244;

	private const int SizeV8 = 3296;

	private bool _hasBusParts;

	private string _eventText = "";

	private uint _eventNotes;

	public const uint WheelEdit = 4096u;

	public const uint WheelReset = 4097u;

	private readonly MemoryMappedFile _map;

	private readonly MemoryMappedViewAccessor _view;

	private readonly bool _hasMenu;

	private bool _hasHero;

	private string _lastHero = "";

	public static readonly (string Id, string Label)[] PadButtons = new (string, string)[13]
	{
		("0", "B / Circle"),
		("1", "A / Cross"),
		("2", "X / Square"),
		("3", "Y / Triangle"),
		("4", "R3"),
		("5", "L3"),
		("6", "LB / L1"),
		("7", "RB / R1"),
		("8", "D-pad up"),
		("9", "D-pad down"),
		("10", "D-pad left"),
		("11", "D-pad right"),
		("12", "LT / L2")
	};

	public bool HasEventMenu { get; private init; }

	public bool HasKeyMods { get; private init; }

	public int ProcessId { get; }

	public bool SupportsMenu => _hasMenu;

	public int Heartbeat => _view.ReadInt32(8L);

	public bool InMatch => _view.ReadUInt32(12L) != 0;

	public bool NativeSprintApplied => (_view.ReadUInt32(12L) & 2) != 0;

	public int Holding => (int)_view.ReadUInt32(16L);

	public bool Building => Holding == 2;

	public void SetBus(BusDesign? design, bool paintSpecial = false)
	{
		if (design != null && _hasBusParts)
		{
			for (int i = 0; i < 4; i++)
			{
				BusPart busPart = design.Parts[i];
				_view.Write(3244 + i * 12, Code(busPart.Main));
				_view.Write(3244 + i * 12 + 4, Code(busPart.Second));
				_view.Write(3244 + i * 12 + 8, (uint)(busPart.Kind | (busPart.Marks << 8) | (busPart.Rainbow ? 65536 : 0)));
			}
		}
		if (_hasBusParts)
		{
			_view.Write(3292L, paintSpecial ? 1u : 0u);
		}
		string busColor;
		if (design == null)
		{
			busColor = "";
		}
		else
		{
			busColor = (_hasBusParts ? "FFFFFF" : design.Parts[1].Main);
		}
		SetBusColor(busColor);
		static uint Code(string color)
		{
			if (!uint.TryParse(color, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result) || result > 16777215)
			{
				return 0u;
			}
			return 0x1000000 | result;
		}
	}

	private void SetBusColor(string color)
	{
		if (_hasBusColor)
		{
			_view.Write(3240L, (uint.TryParse(color, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result) && result <= 16777215) ? (0x1000000 | result) : 0u);
		}
	}

	public void SetEventMenu(bool on, uint key, bool stormHeld, bool peaceful, int? hour, int pace, string events)
	{
		if (HasEventMenu)
		{
			if (events != _eventText)
			{
				WriteText(868, 1024, _eventText = events);
			}
			_view.Write(728L, key);
			MemoryMappedViewAccessor view = _view;
			long position = 724L;
			int num = (int)((on ? 1u : 0u) | (uint)(stormHeld ? 2 : 0)) | (peaceful ? 4 : 0);
			int? num2;
			switch (hour)
			{
			default:
				num2 = 0;
				break;
			case 0:
			case 1:
			case 2:
			case 3:
			case 4:
			case 5:
			case 6:
			case 7:
			case 8:
			case 9:
			case 10:
			case 11:
			case 12:
			case 13:
			case 14:
			case 15:
			case 16:
			case 17:
			case 18:
			case 19:
			case 20:
			case 21:
			case 22:
			case 23:
				num2 = hour + 1;
				break;
			}
			int? num3 = num2;
			view.Write(position, (uint)(num | (num3.Value << 8) | (Math.Clamp(pace, 0, 2) << 16)));
		}
	}

	public string? TakeEventCommand()
	{
		if (!HasEventMenu)
		{
			return null;
		}
		int num = _view.ReadInt32(732L);
		if (num == _view.ReadInt32(736L))
		{
			return null;
		}
		char[] array = new char[64];
		_view.ReadArray(740L, array, 0, array.Length);
		_view.Write(736L, num);
		int num2 = Array.IndexOf(array, '\0');
		return new string(array, 0, (num2 < 0) ? array.Length : num2);
	}

	public void EventNote(string text)
	{
		if (HasEventMenu && text.Length != 0)
		{
			WriteText(2916, 160, text);
			_view.Write(3236L, ++_eventNotes);
		}
	}

	private void WriteText(int offset, int size, string text)
	{
		char[] array = new char[size];
		text.AsSpan(0, Math.Min(text.Length, size - 1)).CopyTo(array);
		_view.WriteArray(offset, array, 0, array.Length);
	}

	public void SetKeyMods(KeyFlags flags, uint editKey, uint resetKey, uint sprintKey, int turboMs, uint wheelUp, uint wheelDown, string slotOrder, int killEffect)
	{
		if (!HasKeyMods)
		{
			return;
		}
		uint[] array = new uint[7]
		{
			(uint)flags,
			editKey,
			resetKey,
			sprintKey,
			(uint)Math.Clamp(turboMs, 16, 500),
			wheelUp,
			wheelDown
		};
		for (int i = 0; i < array.Length; i++)
		{
			_view.Write(692 + i * 4, array[i]);
		}
		uint num = 0u;
		uint num2;
		int num3;
		for (int j = 0; j < 5; num = num2 | (uint)(num3 << 3 * j), j++)
		{
			num2 = num;
			if (j < slotOrder.Length)
			{
				char c = slotOrder[j];
				if (c >= '0' && c <= '7')
				{
					num3 = slotOrder[j] - 48;
					continue;
				}
			}
			num3 = 0;
		}
		_view.Write(720L, (uint)((num != 0) ? 2 : 0) | (num << 2) | (uint)(Math.Clamp(killEffect, 0, 63) << 20));
	}

	public void SetGraphics(int potato, bool bubbleBuilds)
	{
		if (_hasGraphics)
		{
			_view.Write(684L, (uint)Math.Clamp(potato, 0, 10));
			_view.Write(688L, bubbleBuilds ? 1u : 0u);
		}
	}

	public void SetStwHero(string hero)
	{
		if (_hasHero && !(hero == _lastHero))
		{
			char[] array = new char[64];
			hero.AsSpan(0, Math.Min(hero.Length, 63)).CopyTo(array);
			_view.WriteArray(556L, array, 0, array.Length);
			_lastHero = hero;
		}
	}

	private GameLink(int pid, MemoryMappedFile map, MemoryMappedViewAccessor view, bool hasMenu)
	{
		ProcessId = pid;
		_map = map;
		_view = view;
		_hasMenu = hasMenu;
	}

	public static GameLink? TryOpen(int pid)
	{
		try
		{
			MemoryMappedFile memoryMappedFile = MemoryMappedFile.OpenExisting($"Local\\RewyndHQLink-{pid}", MemoryMappedFileRights.ReadWrite);
			MemoryMappedViewAccessor memoryMappedViewAccessor;
			try
			{
				memoryMappedViewAccessor = memoryMappedFile.CreateViewAccessor(0L, 548L, MemoryMappedFileAccess.ReadWrite);
			}
			catch (Exception)
			{
				memoryMappedFile.Dispose();
				return null;
			}
			if (memoryMappedViewAccessor.ReadUInt32(0L) != 1263293522)
			{
				memoryMappedViewAccessor.Dispose();
				memoryMappedFile.Dispose();
				return null;
			}
			uint num = memoryMappedViewAccessor.ReadUInt32(4L);
			if (num >= 2)
			{
				memoryMappedViewAccessor.Dispose();
				long offset = 0L;
				int num2;
				switch (num)
				{
				case 0u:
				case 1u:
				case 2u:
					num2 = 556;
					break;
				case 3u:
					num2 = 684;
					break;
				case 4u:
					num2 = 692;
					break;
				case 5u:
					num2 = 724;
					break;
				case 6u:
					num2 = 3240;
					break;
				case 7u:
					num2 = 3244;
					break;
				default:
					num2 = 3296;
					break;
				}
				memoryMappedViewAccessor = memoryMappedFile.CreateViewAccessor(offset, num2, MemoryMappedFileAccess.ReadWrite);
				return new GameLink(pid, memoryMappedFile, memoryMappedViewAccessor, hasMenu: true)
				{
					_hasHero = (num >= 3),
					_hasGraphics = (num >= 4),
					HasKeyMods = (num >= 5),
					HasEventMenu = (num >= 6),
					_hasBusColor = (num >= 7),
					_hasBusParts = (num >= 8)
				};
			}
			return new GameLink(pid, memoryMappedFile, memoryMappedViewAccessor, hasMenu: false);
		}
		catch (Exception ex2) when ((ex2 is FileNotFoundException || ex2 is IOException || ex2 is UnauthorizedAccessException) ? true : false)
		{
			return null;
		}
	}

	public void RequestZoom(bool on)
	{
		if (_hasMenu)
		{
			uint num = _view.ReadUInt32(548L);
			_view.Write(548L, on ? (num | 8) : (num & 0xFFFFFFF7u));
		}
	}

	public void RequestSprint(bool on)
	{
		if (_hasMenu)
		{
			uint num = _view.ReadUInt32(548L);
			_view.Write(548L, on ? (num | 2) : (num & 0xFFFFFFFDu));
		}
	}

	public void SetFov(int degrees)
	{
		_view.Write(24L, (degrees <= 0) ? 0f : ((float)Math.Clamp(degrees, 60, 130)));
	}

	public bool SendCheat(string command)
	{
		command = command.Trim();
		if (!command.StartsWith("cheat ", StringComparison.OrdinalIgnoreCase))
		{
			command = "cheat " + command;
		}
		if (command.Length >= 256 || command.Any(char.IsControl))
		{
			return false;
		}
		int num = _view.ReadInt32(28L);
		if (num != _view.ReadInt32(32L))
		{
			return false;
		}
		byte[] array = new byte[512];
		Encoding.Unicode.GetBytes(command, 0, command.Length, array, 0);
		_view.WriteArray(36L, array, 0, array.Length);
		Thread.MemoryBarrier();
		_view.Write(28L, num + 1);
		return true;
	}

	public void SetMenu(bool allowed, int virtualKey, bool sprintByDefault = false, bool muteStwVoices = false, bool joined = false, bool doublePump = false, uint padMods = 0u, int bloom = 100, bool firstPerson = false)
	{
		if (_hasMenu)
		{
			_view.Write(552L, (uint)Math.Clamp(virtualKey, 1, 254));
			_view.Write(548L, (_view.ReadUInt32(548L) & 8) | (allowed ? 1u : 0u) | (uint)(sprintByDefault ? 2 : 0) | (uint)(muteStwVoices ? 4 : 0) | (uint)(joined ? 16 : 0) | (uint)((doublePump && !joined) ? 32 : 0) | (padMods & 0x1FFFFC0) | (uint)(Math.Clamp(bloom, 0, 200) / 5 + 1 << 25) | (uint)(firstPerson ? int.MinValue : 0));
		}
	}

	public static uint PadMods(bool confirmOnRelease, bool turbo, int turboMs, int confirmButton, bool resetOnRelease, int resetButton)
	{
		return (uint)((confirmOnRelease ? 64 : 0) | (turbo ? 128 : 0) | (Math.Clamp(turboMs / 2, 1, 255) << 8) | (Math.Clamp(confirmButton, 0, 12) << 16) | (resetOnRelease ? 1048576 : 0) | (Math.Clamp(resetButton, 0, 12) << 21));
	}

	public void Dispose()
	{
		_view.Dispose();
		_map.Dispose();
	}
}
