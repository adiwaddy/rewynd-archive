using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace ReTilted.Launcher.Services;

/// <summary>
/// A deliberately small Electron-to-Engine handoff. Electron remains the only
/// visible interface; this process validates an installed build and owns the
/// real game/backend processes until that game exits.
/// </summary>
public sealed record HostPlayRequest(string Root, int Changelist, string ResultPath, string? Error = null)
{
	public static HostPlayRequest? FromArgs(string[] args)
	{
		if (!args.Contains("--host-play", StringComparer.Ordinal))
		{
			return null;
		}
		string root = Value("--host-build=");
		string result = Value("--host-result=");
		int changelist = 0;
		string? error = null;
		if (root.Length == 0 || root.Length > 4096 || root.Contains('\0'))
		{
			error = "--host-build must name the exact root of an installed Library build.";
		}
		else if (!int.TryParse(Value("--host-changelist="), NumberStyles.None, CultureInfo.InvariantCulture, out changelist) || changelist <= 0)
		{
			error = "--host-changelist must be the positive changelist of the same installed build.";
		}
		else if (result.Length == 0)
		{
			error = "--host-result is required so Electron can receive the launch result.";
		}
		else
		{
			try
			{
				result = Path.GetFullPath(result);
			}
			catch (Exception ex)
			{
				error = "The host result path is invalid: " + ex.Message;
			}
		}
		return new HostPlayRequest(root, changelist, result, error);
		string Value(string name)
		{
			return args.FirstOrDefault((string arg) => arg.StartsWith(name, StringComparison.Ordinal))?.Substring(name.Length) ?? "";
		}
	}
}

public static class HostPlay
{
	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	public static void ReportFailure(HostPlayRequest request, string error)
	{
		try
		{
			Write(request, "failed", 0, error);
		}
		catch (Exception ex)
		{
			Log.Write("host play result: " + ex.Message);
			Console.Error.WriteLine("Rewynd host play failed: " + error);
		}
	}

	public static async Task RunAsync(Settings settings, HostPlayRequest request)
	{
		Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
		if (request.Error != null)
		{
			ReportFailure(request, request.Error);
			Application.Current.Shutdown(2);
			return;
		}
		Write(request, "validating", 0, null);
		try
		{
			LibraryBuild? entry = settings.Library.FirstOrDefault((LibraryBuild item) => item.Changelist == request.Changelist && Settings.SameRoot(item.Root, request.Root));
			if (entry == null)
			{
				throw new InvalidOperationException("That exact root and changelist are not together in the installed Library. Refresh the combined UI and try again.");
			}
			BuildInfo? build = await BuildDetector.DetectAsync(entry.Root);
			if (build == null || !build.CanLaunch || build.Changelist != request.Changelist || !Settings.SameRoot(build.Root, request.Root))
			{
				throw new InvalidOperationException("The installed build could not be verified as this exact supported changelist. Check its files in the combined UI.");
			}
			if (!File.Exists(build.Exe))
			{
				throw new InvalidOperationException("The game executable is missing. Verify this build before playing.");
			}
			Write(request, "starting-backend", 0, null);
			if (!(await BackendService.WaitUntilReadyAsync(TimeSpan.FromMinutes(2L))))
			{
				throw new InvalidOperationException("The local backend did not start: " + BackendService.Detail);
			}
			string? accountProblem = await AccountRename.SyncAsync(settings, BackendService.Port);
			if (accountProblem != null)
			{
				throw new InvalidOperationException(accountProblem);
			}
			GameSession.SelectBuild(build);
			await GameMods.EnforceRulesAsync(BackendService.Port, CancellationToken.None);
			Write(request, "starting-game", 0, null);
			GameSession session = await GameSession.StartClientAsync(build, settings);
			int processId = session.Process.Id;
			Write(request, "started", processId, null);
			int completed = 0;
			void Ended(GameSession ended)
			{
				if (Interlocked.Exchange(ref completed, 1) != 0)
				{
					return;
				}
				int exitCode = 0;
				try
				{
					exitCode = ended.Process.ExitCode;
				}
				catch
				{
				}
				Write(request, "exited", processId, exitCode == 0 ? null : $"The game exited with code {exitCode}.");
				Application.Current.Dispatcher.BeginInvoke(() => Application.Current.Shutdown(exitCode));
			}
			session.Exited += Ended;
			try
			{
				if (session.Process.HasExited)
				{
					Ended(session);
				}
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			Log.Write("host play: " + ex);
			ReportFailure(request, ex.Message);
			Application.Current.Shutdown(2);
		}
	}

	private static void Write(HostPlayRequest request, string state, int processId, string? error)
	{
		string? directory = Path.GetDirectoryName(request.ResultPath);
		if (!string.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}
		string temporary = request.ResultPath + "." + Environment.ProcessId + ".tmp";
		string json = JsonSerializer.Serialize(new
		{
			protocol = "rewynd-host-play/v1",
			state,
			changelist = request.Changelist,
			root = request.Root,
			processId = processId > 0 ? (int?)processId : null,
			error,
			at = DateTime.UtcNow.ToString("O")
		}, Json) + "\n";
		File.WriteAllText(temporary, json);
		File.Move(temporary, request.ResultPath, overwrite: true);
	}
}
