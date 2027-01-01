using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Hashing;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using SharpCompress.Archives;

namespace ReTilted.Launcher.Services;

public static class BuildVerifier
{
	private sealed class FileHash(BuildFile file) : IDisposable
	{
		private readonly Crc32 _crc = new Crc32();

		private readonly IncrementalHash? _sha = ((file.Sha256 != null) ? IncrementalHash.CreateHash(HashAlgorithmName.SHA256) : null);

		public void Add(ReadOnlySpan<byte> data)
		{
			_crc.Append(data);
			_sha?.AppendData(data);
		}

		public bool Matches()
		{
			if (_crc.GetCurrentHashAsUInt32() == file.Crc)
			{
				if (_sha != null)
				{
					return Convert.ToHexString(_sha.GetHashAndReset()).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase);
				}
				return true;
			}
			return false;
		}

		public void Dispose()
		{
			_sha?.Dispose();
		}
	}

	public static string PathOf(string root, BuildFile file)
	{
		return Path.Combine(root, file.Path.Replace('/', Path.DirectorySeparatorChar));
	}

	public static async Task<IReadOnlyList<BadFile>> CheckAsync(string root, BuildManifest manifest, IProgress<DownloadProgress> progress, CancellationToken cancellation)
	{
		List<BadFile> bad = new List<BadFile>();
		SpeedMeter meter = new SpeedMeter();
		Stopwatch clock = Stopwatch.StartNew();
		long read = 0L;
		int done = 0;
		object gate = new object();
		await Parallel.ForEachAsync(manifest.Files, new ParallelOptions
		{
			MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4),
			CancellationToken = cancellation
		}, async (BuildFile file, CancellationToken stop) =>
		{
			FileProblem? fileProblem = await CheckFileAsync(PathOf(root, file), file, Report, stop);
			lock (gate)
			{
				int num = done + 1;
				done = num;
				if (fileProblem.HasValue)
				{
					FileProblem valueOrDefault = fileProblem.GetValueOrDefault();
					bad.Add(new BadFile(file, valueOrDefault));
				}
			}
		});
		return bad;
		void Report(long bytes)
		{
			lock (gate)
			{
				read += bytes;
				if (meter.Add(bytes, clock.Elapsed))
				{
					progress.Report(new DownloadProgress(DownloadStage.Verifying, read, manifest.InstalledSize, meter.BytesPerSecond, $"{done:N0} of {manifest.Files.Count:N0} files checked"));
				}
			}
		}
	}

	public static async Task<FileProblem?> CheckFileAsync(string path, BuildFile file, Action<long> report, CancellationToken cancellation)
	{
		FileInfo fileInfo = new FileInfo(path);
		if (!fileInfo.Exists)
		{
			report(file.Size);
			return FileProblem.Missing;
		}
		if (fileInfo.Length != file.Size)
		{
			report(file.Size);
			return FileProblem.WrongSize;
		}
		try
		{
			FileProblem? result;
			await using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.Asynchronous | FileOptions.SequentialScan))
			{
				using FileHash check = new FileHash(file);
				byte[] buffer = new byte[1048576];
				int num;
				while ((num = await stream.ReadAsync(buffer, cancellation)) > 0)
				{
					check.Add(buffer.AsSpan(0, num));
					report(num);
				}
				result = (check.Matches() ? ((FileProblem?)null) : new FileProblem?(FileProblem.Damaged));
			}
			return result;
		}
		catch (IOException)
		{
			return FileProblem.Damaged;
		}
	}

	public static async Task RepairAsync(string root, BuildManifest manifest, IReadOnlyList<BadFile> bad, IProgress<DownloadProgress> progress, CancellationToken cancellation)
	{
		long total = bad.Sum((BadFile b) => b.File.Size);
		DiskSpace.Need(root, total, "Repairing this build");
		progress.Report(new DownloadProgress(DownloadStage.Repairing, 0L, total, 0.0, "Reading the archive's file list"));
		await Task.Run(() =>
		{
			using HttpRangeStream stream = new HttpRangeStream(manifest.Url, manifest.Size, manifest.Etag, (Func<HttpRequestMessage> make, CancellationToken stop) => NetRoute.SendAsync(make, HttpCompletionOption.ResponseHeadersRead, stop), cancellation);
			using IArchive archive = BuildArchive.Open(stream);
			Dictionary<string, IArchiveEntry> dictionary = (from e in archive.Entries
				where !e.IsDirectory && e.Key != null
				group e by e.Key.Replace('\\', '/')).ToDictionary((IGrouping<string, IArchiveEntry> g) => g.Key, (IGrouping<string, IArchiveEntry> g) => g.First());
			SpeedMeter meter = new SpeedMeter();
			Stopwatch clock = Stopwatch.StartNew();
			long written = 0L;
			for (int i = 0; i < bad.Count; i++)
			{
				BuildFile file = bad[i].File;
				if (!dictionary.TryGetValue(manifest.Root + file.Path, out var value))
				{
					throw new InvalidDataException(file.Path + " isn't in the archive any more.");
				}
				string text = PathOf(root, file);
				Directory.CreateDirectory(Path.GetDirectoryName(text));
				string text2 = text + ".rewyndhq-new";
				try
				{
					using (Stream source = value.OpenEntryStream())
					{
						Write(source, text2, file, (long count) =>
						{
							written += count;
							if (meter.Add(count, clock.Elapsed))
							{
								progress.Report(new DownloadProgress(DownloadStage.Repairing, written, total, meter.BytesPerSecond, $"File {i + 1} of {bad.Count}: {Path.GetFileName(file.Path)}"));
							}
						}, cancellation);
					}
					if (File.Exists(text))
					{
						File.SetAttributes(text, FileAttributes.Normal);
					}
					File.Move(text2, text, overwrite: true);
				}
				finally
				{
					if (File.Exists(text2))
					{
						File.Delete(text2);
					}
				}
			}
		}, cancellation);
	}

	public static void Write(Stream source, string path, BuildFile file, Action<long> report, CancellationToken cancellation)
	{
		using FileStream fileStream = new FileStream(path, new FileStreamOptions
		{
			Mode = FileMode.Create,
			Access = FileAccess.Write,
			BufferSize = 0,
			PreallocationSize = file.Size
		});
		using FileHash fileHash = new FileHash(file);
		byte[] array = new byte[1048576];
		long num = 0L;
		int num2;
		while ((num2 = source.ReadAtLeast(array, array.Length, throwOnEndOfStream: false)) > 0)
		{
			cancellation.ThrowIfCancellationRequested();
			if ((num += num2) > file.Size)
			{
				break;
			}
			fileStream.Write(array, 0, num2);
			fileHash.Add(array.AsSpan(0, num2));
			report(num2);
		}
		if (num != file.Size || !fileHash.Matches())
		{
			throw new InvalidDataException(file.Path + " came out damaged.");
		}
	}
}
