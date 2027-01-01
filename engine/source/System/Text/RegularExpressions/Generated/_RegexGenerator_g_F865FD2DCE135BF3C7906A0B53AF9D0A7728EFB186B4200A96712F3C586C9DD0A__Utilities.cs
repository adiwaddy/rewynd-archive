using System.Buffers;
using System.CodeDom.Compiler;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
internal static class _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__Utilities
{
	internal static readonly TimeSpan s_defaultTimeout = ((AppContext.GetData("REGEX_DEFAULT_MATCH_TIMEOUT") is TimeSpan timeSpan) ? timeSpan : Regex.InfiniteMatchTimeout);

	internal static readonly bool s_hasTimeout = s_defaultTimeout != Regex.InfiniteMatchTimeout;

	internal static readonly SearchValues<string> s_indexOfString_B2458C6FCCD5B1ED726DF524BF664A27D486C0A975A9DA8E8400855385C178CB = SearchValues.Create(new ReadOnlySpan<string>("name=\"purchaseId\" value=\""), StringComparison.Ordinal);

	internal static readonly SearchValues<string> s_indexOfString__mtx__Ordinal = SearchValues.Create(new ReadOnlySpan<string>("_mtx_"), StringComparison.Ordinal);
}
