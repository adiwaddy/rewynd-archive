using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SharpCompress.Archives;

namespace ReTilted.Launcher.Services;

public static class BuildArchive
{
	private sealed class Part(Stream inner, long start, long length) : Stream
	{
		public override bool CanRead => true;

		public override bool CanSeek => true;

		public override bool CanWrite => false;

		public override long Length => length;

		public override long Position { get; set; }

		public override int Read(byte[] buffer, int offset, int count)
		{
			return Read(buffer.AsSpan(offset, count));
		}

		public override int Read(Span<byte> buffer)
		{
			long num = length - Position;
			if (num <= 0)
			{
				return 0;
			}
			inner.Position = start + Position;
			int num2 = inner.Read(buffer.Slice(0, (int)Math.Min(num, buffer.Length)));
			Position += num2;
			return num2;
		}

		public override long Seek(long offset, SeekOrigin origin)
		{
			return Position = origin switch
			{
				SeekOrigin.Begin => offset, 
				SeekOrigin.Current => Position + offset, 
				_ => length + offset, 
			};
		}

		public override void Flush()
		{
		}

		public override void SetLength(long value)
		{
			throw new NotSupportedException();
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			throw new NotSupportedException();
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				inner.Dispose();
			}
			base.Dispose(disposing);
		}
	}

	private static readonly string[] Inner = new string[3] { ".7z", ".rar", ".zip" };

	public static IArchive Open(Stream stream)
	{
		IArchive archive = ArchiveFactory.OpenArchive(stream);
		List<IArchiveEntry> list = archive.Entries.Where((IArchiveEntry entry) => !entry.IsDirectory && entry.Key != null).Take(2).ToList();
		if (list.Count != 1 || !Inner.Contains(Path.GetExtension(list[0].Key).ToLowerInvariant()))
		{
			return archive;
		}
		string key = list[0].Key;
		long size = list[0].Size;
		bool flag = list[0].Size == list[0].CompressedSize;
		long length = size;
		string text = key;
		if (flag)
		{
			long? num = InnerOffset(stream, Encoding.UTF8.GetByteCount(text));
			if (num.HasValue)
			{
				long valueOrDefault = num.GetValueOrDefault();
				return ArchiveFactory.OpenArchive(new Part(stream, valueOrDefault, length));
			}
		}
		throw new InvalidDataException(text + " is packed twice.");
	}

	private static long? InnerOffset(Stream stream, int nameLength)
	{
		Span<byte> buffer = stackalloc byte[30];
		stream.Position = 0L;
		stream.ReadExactly(buffer);
		if (buffer.Length < 4 || buffer[0] != 80 || buffer[1] != 75 || buffer[2] != 3 || buffer[3] != 4)
		{
			return null;
		}
		int num = buffer[26] | (buffer[27] << 8);
		int num2 = buffer[28] | (buffer[29] << 8);
		if (num != nameLength)
		{
			return null;
		}
		return 30 + num + num2;
	}
}
