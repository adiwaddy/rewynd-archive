using System.Collections.Generic;

namespace ReTilted.Launcher.Services;

public sealed class BuildManifest
{
	public required string Url { get; init; }

	public required long Size { get; init; }

	public required string Etag { get; init; }

	public required int Changelist { get; init; }

	public required string Root { get; init; }

	public required IReadOnlyList<BuildFile> Files { get; init; }

	public string FileName => Url.Substring(Url.LastIndexOf('/') + 1);

	public long InstalledSize { get; init; }
}
