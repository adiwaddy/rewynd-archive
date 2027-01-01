using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Windows;
using System.Windows.Media.Imaging;

namespace ReTilted.Launcher.Services;

public sealed class BusCamera : IDisposable
{
	public readonly record struct View(float Turn, float Tilt, float Far, float Lift);

	public const int Width = 752;

	public const int Height = 678;

	public const int PictureSize = 2039424;

	private const int TextChars = 2048;

	private const int OffWant = 8;

	private const int OffLook = 12;

	private const int OffKnown = 28;

	private const int OffSeen = 4124;

	private const int OffSeenSeq = 8220;

	private const int OffSpecial = 8224;

	private const int SpecialChars = 256;

	private const int OffState = 8736;

	private const int OffBalloon = 8740;

	private const int OffFront = 8756;

	private const int OffFrameSeq = 8760;

	private const int OffFrameAt = 8764;

	private const int OffPixels = 8796;

	private readonly MemoryMappedFile _map;

	private readonly MemoryMappedViewAccessor _view;

	private uint _want;

	private uint _last;

	public uint State => _view.ReadUInt32(8736L);

	public (float X, float Y, float Z, float Radius) Balloon => (X: _view.ReadSingle(8740L), Y: _view.ReadSingle(8744L), Z: _view.ReadSingle(8748L), Radius: _view.ReadSingle(8752L));

	private BusCamera(MemoryMappedFile map, MemoryMappedViewAccessor view)
	{
		_map = map;
		_view = view;
		_want = view.ReadUInt32(8L);
	}

	public static BusCamera? TryOpen(int pid)
	{
		MemoryMappedFile memoryMappedFile = null;
		try
		{
			memoryMappedFile = MemoryMappedFile.OpenExisting($"Local\\RewyndHQBus-{pid}", MemoryMappedFileRights.ReadWrite);
			MemoryMappedViewAccessor memoryMappedViewAccessor = memoryMappedFile.CreateViewAccessor(0L, 4087644L, MemoryMappedFileAccess.ReadWrite);
			if (memoryMappedViewAccessor.ReadUInt32(0L) == 1396855890 && memoryMappedViewAccessor.ReadUInt32(4L) == 1)
			{
				return new BusCamera(memoryMappedFile, memoryMappedViewAccessor);
			}
			memoryMappedViewAccessor.Dispose();
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
		}
		memoryMappedFile?.Dispose();
		return null;
	}

	public void Tell(string known)
	{
		_view.WriteArray(28L, known.PadRight(2048, '\0').Substring(0, 2047).ToCharArray(), 0, 2047);
	}

	public string SeenSpecial()
	{
		char[] array = new char[256];
		_view.ReadArray(8224L, array, 0, 256);
		return new string(array, 0, Math.Max(0, Array.IndexOf(array, '\0')));
	}

	public string Seen()
	{
		if (_view.ReadUInt32(8220L) == 0)
		{
			return "";
		}
		char[] array = new char[2048];
		_view.ReadArray(4124L, array, 0, 2048);
		return new string(array, 0, Math.Max(0, Array.IndexOf(array, '\0')));
	}

	public void Look(View from)
	{
		_view.Write(12L, from.Turn);
		_view.Write(16L, from.Tilt);
		_view.Write(20L, from.Far);
		_view.Write(24L, from.Lift);
		_view.Write(8L, ++_want);
	}

	public unsafe bool Take(WriteableBitmap into)
	{
		uint num = _view.ReadUInt32(8760L);
		if (num == _last)
		{
			return false;
		}
		_last = num;
		int num2 = (int)(_view.ReadUInt32(8756L) & 1);
		into.Lock();
		try
		{
			byte* ptr = (byte*)(_view.SafeMemoryMappedViewHandle.DangerousGetHandle() + (nint)_view.PointerOffset + 8796 + (nint)((long)num2 * 2039424L));
			for (int i = 0; i < 678; i++)
			{
				Buffer.MemoryCopy(ptr + (long)i * 752L * 4, (void*)(into.BackBuffer + (nint)((long)i * (long)into.BackBufferStride)), into.BackBufferStride, 3008L);
			}
			into.AddDirtyRect(new Int32Rect(0, 0, 752, 678));
		}
		finally
		{
			into.Unlock();
		}
		return true;
	}

	public void Dispose()
	{
		_view.Dispose();
		_map.Dispose();
	}
}
