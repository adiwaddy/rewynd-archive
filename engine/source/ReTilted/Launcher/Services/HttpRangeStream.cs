using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace ReTilted.Launcher.Services;

public sealed class HttpRangeStream : Stream
{
	private const int HeaderBlock = 65536;

	private const int DataBlock = 4194304;

	private readonly Func<Func<HttpRequestMessage>, CancellationToken, Task<HttpResponseMessage>> _send;

	private readonly string _url;

	private readonly CancellationToken _cancellation;

	private readonly string? _etag;

	private readonly Dictionary<long, byte[]> _blocks = new Dictionary<long, byte[]>();

	private readonly Queue<long> _order = new Queue<long>();

	private long _expectedNext = -1L;

	private int _inARow;

	public long Downloaded { get; private set; }

	public override bool CanRead => true;

	public override bool CanSeek => true;

	public override bool CanWrite => false;

	public override long Length { get; }

	public override long Position { get; set; }

	public HttpRangeStream(string url, long length, string? etag, Func<Func<HttpRequestMessage>, CancellationToken, Task<HttpResponseMessage>> send, CancellationToken cancellation)
	{
		_url = url;
		Length = length;
		_etag = etag;
		_send = send;
		_cancellation = cancellation;
	}

	public override int Read(byte[] buffer, int offset, int count)
	{
		return Read(buffer.AsSpan(offset, count));
	}

	public override int Read(Span<byte> buffer)
	{
		if (Position >= Length || buffer.Length == 0)
		{
			return 0;
		}
		long num = Position / 65536 * 65536;
		if (!_blocks.TryGetValue(num, out byte[] value))
		{
			Load(num);
			value = _blocks[num];
		}
		int num2 = (int)(Position - num);
		int num3 = Math.Min(buffer.Length, value.Length - num2);
		value.AsSpan(num2, num3).CopyTo(buffer);
		Position += num3;
		return num3;
	}

	private void Load(long start)
	{
		_inARow = ((start == _expectedNext) ? (_inARow + 1) : 0);
		int num = ((_inARow >= 2) ? 4194304 : 65536);
		long end = Math.Min(start + num, Length) - 1;
		int num2 = 1;
		bool flag = default;
		while (true)
		{
			_cancellation.ThrowIfCancellationRequested();
			try
			{
				using HttpResponseMessage httpResponseMessage = _send(() =>
				{
					HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, _url);
					httpRequestMessage.Headers.Range = new RangeHeaderValue(start, end);
					return httpRequestMessage;
				}, _cancellation).GetAwaiter().GetResult();
				if (httpResponseMessage.StatusCode != HttpStatusCode.PartialContent)
				{
					throw new HttpRequestException($"The server answered {(int)httpResponseMessage.StatusCode} for a part of the file.");
				}
				if (_etag != null)
				{
					string text = httpResponseMessage.Headers.ETag?.Tag;
					if (text != null && text.Trim('"') != _etag)
					{
						throw new InvalidDataException("The file on the server changed.");
					}
				}
				byte[] result = httpResponseMessage.Content.ReadAsByteArrayAsync(_cancellation).GetAwaiter().GetResult();
				if (result.Length != end - start + 1)
				{
					throw new IOException("The server sent too little.");
				}
				Downloaded += result.Length;
				for (int num3 = 0; num3 < result.Length; num3 += 65536)
				{
					long num4 = start + num3;
					if (!_blocks.ContainsKey(num4))
					{
						_order.Enqueue(num4);
					}
					_blocks[num4] = result[num3..Math.Min(num3 + 65536, result.Length)];
				}
				while (_order.Count > 512)
				{
					_blocks.Remove(_order.Dequeue());
				}
				_expectedNext = end + 1;
				break;
			}
			catch (Exception ex) when (((Func<bool>)delegate
			{
				// Could not convert BlockContainer to single expression
				flag = num2 < 5 && !_cancellation.IsCancellationRequested;
				if (flag)
				{
					flag = ((ex is HttpRequestException || ex is IOException || ex is TaskCanceledException) ? true : false);
				}
				return flag;
			}).Invoke())
			{
				Task.Delay(num2 * 700, _cancellation).GetAwaiter().GetResult();
			}
			num2++;
		}
	}

	public override long Seek(long offset, SeekOrigin origin)
	{
		return Position = origin switch
		{
			SeekOrigin.Begin => offset, 
			SeekOrigin.Current => Position + offset, 
			_ => Length + offset, 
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
}
