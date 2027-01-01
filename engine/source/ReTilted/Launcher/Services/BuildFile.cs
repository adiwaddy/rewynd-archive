namespace ReTilted.Launcher.Services;

public sealed record BuildFile(string Path, long Size, uint Crc, string? Sha256);
