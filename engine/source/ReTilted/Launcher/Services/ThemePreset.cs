namespace ReTilted.Launcher.Services;

public sealed record ThemePreset(string Id, string Name, string Accent, string Accent2, string Background, ThemeEffect Effect, string Greeting, string Art = "keyart-s0.jpg");
