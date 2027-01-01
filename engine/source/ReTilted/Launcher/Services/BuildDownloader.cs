using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace ReTilted.Launcher.Services;

public static class BuildDownloader
{
	private sealed class Pieces
	{
		private sealed record Saved(string Etag, long Size, int PieceSize, byte[] Done);

		private readonly string _path;

		private readonly BuildManifest _build;

		private readonly bool[] _done;

		private readonly object _gate = new object();

		private DateTime _saved = DateTime.UtcNow;

		public long BytesDone
		{
			get
			{
				lock (_gate)
				{
					return (from i in Enumerable.Range(0, _done.Length)
						where _done[i]
						select i).Sum((Func<int, long>)SizeOf);
				}
			}
		}

		public Pieces(string path, BuildManifest build)
		{
			_path = path;
			_build = build;
			_done = new bool[(int)((build.Size + 4194304 - 1) / 4194304)];
		}

		public static Pieces? Read(string path, BuildManifest build)
		{
			try
			{
				Saved saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(path));
				if ((object)saved == null || saved.Etag != build.Etag || saved.Size != build.Size || saved.PieceSize != 4194304)
				{
					return null;
				}
				Pieces pieces = new Pieces(path, build);
				if (saved.Done.Length != pieces._done.Length)
				{
					return null;
				}
				for (int i = 0; i < saved.Done.Length; i++)
				{
					pieces._done[i] = saved.Done[i] == 1;
				}
				return pieces;
			}
			catch (Exception ex) when ((ex is IOException || ex is JsonException || ex is UnauthorizedAccessException) ? true : false)
			{
				return null;
			}
		}

		private long SizeOf(int index)
		{
			return Math.Min(4194304L, _build.Size - (long)index * 4194304L);
		}

		public IReadOnlyList<int> Missing()
		{
			lock (_gate)
			{
				List<int> list = new List<int>();
				list.AddRange(from i in Enumerable.Range(0, _done.Length)
					where !_done[i]
					select i);
				return new _003C_003Ez__ReadOnlyList<int>(list);
			}
		}

		public bool Finish(int index)
		{
			lock (_gate)
			{
				_done[index] = true;
				if (DateTime.UtcNow - _saved < TimeSpan.FromSeconds(3L))
				{
					return false;
				}
				_saved = DateTime.UtcNow;
				return true;
			}
		}

		public void Save()
		{
			lock (_gate)
			{
				File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(new Saved(_build.Etag, _build.Size, 4194304, _done.Select((bool d) => d ? ((byte)1) : ((byte)0)).ToArray())));
				File.Move(_path + ".tmp", _path, overwrite: true);
			}
		}
	}

	private const int PieceSize = 4194304;

	private const int Connections = 8;

	public static string InstallFolder(string seasonsRoot, string version, int season, int changelist)
	{
		return Path.Combine(seasonsRoot, (season > 10) ? "Chapter 2 Seasons" : "Chapter 1 Seasons", $"{version}-CL-{changelist}");
	}

	public static string WorkFolder(string seasonsRoot)
	{
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RewyndFN", "Downloads");
		if (!string.Equals(Path.GetPathRoot(text), Path.GetPathRoot(Path.GetFullPath(seasonsRoot)), StringComparison.OrdinalIgnoreCase))
		{
			return Path.Combine(seasonsRoot, ".downloads");
		}
		return text;
	}

	private static string ArchivePath(string work, BuildManifest build)
	{
		return Path.Combine(work, build.FileName);
	}

	private static string StagingPath(string work, BuildManifest build)
	{
		return Path.Combine(work, $"unpacking-{build.Changelist}");
	}

	public static long Have(string seasonsRoot, BuildManifest build)
	{
		string text = ArchivePath(WorkFolder(seasonsRoot), build);
		if (File.Exists(text + ".installed"))
		{
			TryDelete(text);
			if (!File.Exists(text))
			{
				TryDelete(text + ".installed");
			}
			return 0L;
		}
		if (File.Exists(text) && new FileInfo(text).Length == build.Size)
		{
			return build.Size;
		}
		Pieces pieces = Pieces.Read(text + ".pieces", build);
		if (pieces == null || !File.Exists(text + ".part"))
		{
			return 0L;
		}
		return pieces.BytesDone;
	}

	public static void Discard(string seasonsRoot, BuildManifest build)
	{
		string work = WorkFolder(seasonsRoot);
		string text = ArchivePath(work, build);
		string[] array = new string[3]
		{
			text,
			text + ".part",
			text + ".pieces"
		};
		for (int i = 0; i < array.Length; i++)
		{
			TryDelete(array[i]);
		}
		DeleteFolder(StagingPath(work, build));
	}

	public static async Task<string> RunAsync(BuildManifest build, string seasonsRoot, string target, IProgress<DownloadProgress> progress, CancellationToken cancellation)
	{
		string text = WorkFolder(seasonsRoot);
		Directory.CreateDirectory(text);
		string archive = ArchivePath(text, build);
		string staging = StagingPath(text, build);
		TryDelete(archive + ".installed");
		DeleteFolder(staging);
		progress.Report(new DownloadProgress(DownloadStage.Starting, Have(seasonsRoot, build), build.Size, 0.0, "Connecting"));
		DiskSpace.Need(text, build.Size - Have(seasonsRoot, build) + build.InstalledSize, "This download");
		if (!File.Exists(archive) || new FileInfo(archive).Length != build.Size)
		{
			await DownloadAsync(build, archive, progress, cancellation);
		}
		try
		{
			IReadOnlyList<BadFile> readOnlyList = await Task.Run(() => Extract(build, archive, staging, progress, cancellation), cancellation);
			if (readOnlyList.Count > 0)
			{
				Log.Write($"download: {readOnlyList.Count} file(s) of {build.FileName} came out damaged, fetching them again");
				await BuildVerifier.RepairAsync(staging, build, readOnlyList, progress, cancellation);
			}
			Directory.CreateDirectory(Path.GetDirectoryName(target));
			if (Directory.Exists(target))
			{
				target = FreeName(target);
			}
			Directory.Move(staging, target);
		}
		catch
		{
			DeleteFolder(staging);
			throw;
		}
		TryDelete(archive);
		if (File.Exists(archive))
		{
			try
			{
				File.WriteAllText(archive + ".installed", target);
			}
			catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
			{
			}
		}
		progress.Report(new DownloadProgress(DownloadStage.Done, 1L, 1L, 0.0, "Installed"));
		return target;
	}

	private static string FreeName(string target)
	{
		int num = 2;
		while (Directory.Exists($"{target} ({num})"))
		{
			num++;
		}
		return $"{target} ({num})";
	}

	private static async Task DownloadAsync(BuildManifest build, string archive, IProgress<DownloadProgress> progress, CancellationToken cancellation)
	{
		string part = archive + ".part";
		Pieces pieces = (File.Exists(part) ? Pieces.Read(archive + ".pieces", build) : null);
		if (pieces == null)
		{
			pieces = new Pieces(archive + ".pieces", build);
		}
		await CheckServerAsync(build, cancellation);
		SafeFileHandle file = File.OpenHandle(part, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read, FileOptions.Asynchronous, 0L);
		try
		{
			Stopwatch clock = Stopwatch.StartNew();
			SpeedMeter meter = new SpeedMeter();
			object gate = new object();
			long received = pieces.BytesDone;
			await Parallel.ForEachAsync(pieces.Missing(), new ParallelOptions
			{
				MaxDegreeOfParallelism = 8,
				CancellationToken = cancellation
			}, async (int index, CancellationToken stop) =>
			{
				await DownloadPieceAsync(build, file, index, Got, stop);
				if (pieces.Finish(index))
				{
					RandomAccess.FlushToDisk(file);
					pieces.Save();
				}
			}).ContinueWith((Task run) =>
			{
				try
				{
					RandomAccess.FlushToDisk(file);
					pieces.Save();
				}
				catch (IOException)
				{
				}
				return run;
			}, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
			void Got(long count)
			{
				lock (gate)
				{
					received += count;
					if (meter.Add(Math.Max(count, 0L), clock.Elapsed))
					{
						progress.Report(new DownloadProgress(DownloadStage.Downloading, received, build.Size, meter.BytesPerSecond, ""));
					}
				}
			}
		}
		finally
		{
			if (file != null)
			{
				((IDisposable)file).Dispose();
			}
		}
		if (new FileInfo(part).Length != build.Size)
		{
			throw new IOException("The download stopped early. Press Resume to carry on.");
		}
		File.Move(part, archive, overwrite: true);
		TryDelete(archive + ".pieces");
	}

	private static async Task CheckServerAsync(BuildManifest build, CancellationToken cancellation)
	{
		using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
		limit.CancelAfter(TimeSpan.FromSeconds(45L));
		try
		{
			using HttpResponseMessage response = await NetRoute.SendAsync(() =>
			{
				HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, build.Url);
				httpRequestMessage.Headers.Range = new RangeHeaderValue(0L, 0L);
				return httpRequestMessage;
			}, HttpCompletionOption.ResponseHeadersRead, limit.Token);
			CheckAnswer(build, response);
		}
		catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
		{
			throw new IOException("The download server didn't answer. Check your connection, then press Resume.");
		}
		catch (HttpRequestException ex2)
		{
			throw new IOException("The download server can't be reached (" + ex2.Message + ") Check your connection, then press Resume.", ex2);
		}
	}

	private static void CheckAnswer(BuildManifest build, HttpResponseMessage response)
	{
		if (response.StatusCode == HttpStatusCode.NotFound)
		{
			throw new InvalidDataException("This build isn't on the download server any more.");
		}
		if (response.StatusCode != HttpStatusCode.PartialContent)
		{
			throw new HttpRequestException($"The download server answered {(int)response.StatusCode}.");
		}
		if (response.Content.Headers.ContentRange?.Length != build.Size)
		{
			throw new InvalidDataException("The server did not confirm the expected download size. Check for a launcher update before retrying.");
		}
		string text = response.Headers.ETag?.Tag.Trim('"');
		if (text != null && text != build.Etag)
		{
			throw new InvalidDataException("This archive on the download server isn't the one RewyndFN checked, so it wasn't downloaded.");
		}
	}

	private static async Task DownloadPieceAsync(BuildManifest build, SafeFileHandle file, int index, Action<long> got, CancellationToken cancellation)
	{
		long num = (long)index * 4194304L;
		long end = Math.Min(num + 4194304, build.Size);
		long at = num;
		byte[] buffer = new byte[262144];
		int failures = 0;
		bool flag = default;
		while (at < end)
		{
			using CancellationTokenSource quiet = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
			quiet.CancelAfter(TimeSpan.FromSeconds(30L));
			try
			{
				using HttpResponseMessage response = await NetRoute.SendAsync(() =>
				{
					HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, build.Url);
					httpRequestMessage.Headers.Range = new RangeHeaderValue(at, end - 1);
					return httpRequestMessage;
				}, HttpCompletionOption.ResponseHeadersRead, quiet.Token);
				CheckAnswer(build, response);
				await using Stream body = await response.Content.ReadAsStreamAsync(quiet.Token);
				while (at < end)
				{
					quiet.CancelAfter(TimeSpan.FromSeconds(30L));
					int count = await body.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, end - at)), quiet.Token);
					if (count == 0)
					{
						throw new IOException("The connection closed early.");
					}
					await RandomAccess.WriteAsync(file, buffer.AsMemory(0, count), at, cancellation);
					at += count;
					failures = 0;
					got(count);
					await SpeedLimit.TakeAsync(count, cancellation);
				}
			}
			catch (Exception ex) when (((Func<bool>)delegate
			{
				// Could not convert BlockContainer to single expression
				flag = !cancellation.IsCancellationRequested;
				if (flag)
				{
					flag = ((ex is HttpRequestException || ex is IOException || ex is OperationCanceledException) ? true : false);
				}
				return flag;
			}).Invoke())
			{
				cancellation.ThrowIfCancellationRequested();
				int hResult = ex.HResult;
				if ((hResult == -2147024857 || hResult == -2147024784) ? true : false)
				{
					throw new IOException("The disk is full. Free some space, then press Resume.", ex);
				}
				hResult = failures + 1;
				failures = hResult;
				if (hResult > 8)
				{
					throw new IOException("The connection to the download server was lost. Press Resume to carry on where it stopped.", ex);
				}
				await Task.Delay(TimeSpan.FromSeconds(Math.Min(failures * 2, 15)), cancellation);
			}
		}
	}

	private static IReadOnlyList<BadFile> Extract(BuildManifest build, string archivePath, string staging, IProgress<DownloadProgress> progress, CancellationToken cancellation)
	{
		Dictionary<string, BuildFile> wanted = build.Files.ToDictionary((BuildFile file) => build.Root + file.Path);
		List<BadFile> bad = new List<BadFile>();
		Stopwatch clock = Stopwatch.StartNew();
		SpeedMeter meter = new SpeedMeter();
		object gate = new object();
		long written = 0L;
		using (IArchive archive = BuildArchive.Open(File.OpenRead(archivePath)))
		{
			if (archive.IsSolid || archive.Type == ArchiveType.SevenZip)
			{
				using IReader reader = archive.ExtractAllEntries();
				while (reader.MoveToNextEntry())
				{
					cancellation.ThrowIfCancellationRequested();
					if (!reader.Entry.IsDirectory)
					{
						string key = reader.Entry.Key;
						if (key != null)
						{
							Unpack(key.Replace('\\', '/'), reader.OpenEntryStream);
						}
					}
				}
			}
			else
			{
				List<string> order = (from e in archive.Entries
					where !e.IsDirectory && e.Key != null
					orderby e.Size descending
					select e.Key).ToList();
				int next = -1;
				Task.WaitAll((from _ in Enumerable.Range(0, Math.Clamp(Environment.ProcessorCount / 2, 1, 4))
					select Task.Run(() =>
					{
						using IArchive archive2 = BuildArchive.Open(File.OpenRead(archivePath));
						Dictionary<string, IArchiveEntry> dictionary = (from e in archive2.Entries
							where !e.IsDirectory && e.Key != null
							group e by e.Key).ToDictionary((IGrouping<string, IArchiveEntry> g) => g.Key, (IGrouping<string, IArchiveEntry> g) => g.First());
						int index;
						while ((index = Interlocked.Increment(ref next)) < order.Count)
						{
							cancellation.ThrowIfCancellationRequested();
							Unpack(order[index].Replace('\\', '/'), dictionary[order[index]].OpenEntryStream);
						}
					})).ToArray(), cancellation);
			}
		}
		bad.AddRange(wanted.Values.Select((BuildFile file) => new BadFile(file, FileProblem.Missing)));
		return bad;
		void Unpack(string key2, Func<Stream> open)
		{
			BuildFile value;
			lock (gate)
			{
				if (!wanted.Remove(key2, out value))
				{
					return;
				}
			}
			string path = BuildVerifier.PathOf(staging, value);
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			try
			{
				using Stream source = open();
				BuildVerifier.Write(source, path, value, Wrote, cancellation);
			}
			catch (Exception ex) when (!(ex is OperationCanceledException) && !(ex is UnauthorizedAccessException) && !IsDiskFull(ex))
			{
				Log.Write("download: " + value.Path + ": " + ex.Message);
				lock (gate)
				{
					bad.Add(new BadFile(value, FileProblem.Damaged));
				}
			}
		}
		void Wrote(long count)
		{
			lock (gate)
			{
				written += count;
				if (meter.Add(count, clock.Elapsed))
				{
					progress.Report(new DownloadProgress(DownloadStage.Extracting, written, build.InstalledSize, meter.BytesPerSecond, ""));
				}
			}
		}
	}

	private static bool IsDiskFull(Exception ex)
	{
		int hResult = ex.HResult;
		if (hResult == -2147024857 || hResult == -2147024784)
		{
			return true;
		}
		return false;
	}

	private static void TryDelete(string file)
	{
		try
		{
			if (File.Exists(file))
			{
				File.Delete(file);
			}
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			Log.Write("download: couldn't delete " + file + ": " + ex.Message);
		}
	}

	private static void DeleteFolder(string folder)
	{
		try
		{
			if (Directory.Exists(folder))
			{
				Directory.Delete(folder, recursive: true);
			}
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			Log.Write("download: couldn't clear " + folder + ": " + ex.Message);
		}
	}
}
