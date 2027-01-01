using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__MtxAmount_1 : Regex
{
	private sealed class RunnerFactory : RegexRunnerFactory
	{
		private sealed class Runner : RegexRunner
		{
			protected override void Scan(ReadOnlySpan<char> inputSpan)
			{
				while (TryFindNextPossibleStartingPosition(inputSpan) && !TryMatchAtCurrentPosition(inputSpan) && runtextpos != inputSpan.Length)
				{
					runtextpos++;
					if (_003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
				}
			}

			private bool TryFindNextPossibleStartingPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				if (num <= inputSpan.Length - 6)
				{
					int num2 = inputSpan.Slice(num).IndexOfAny(_003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__Utilities.s_indexOfString__mtx__Ordinal);
					if (num2 >= 0)
					{
						runtextpos = num + num2;
						return true;
					}
				}
				runtextpos = inputSpan.Length;
				return false;
			}

			private bool TryMatchAtCurrentPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				int start = num;
				int num2 = 0;
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				if (!span.StartsWith("_mtx_"))
				{
					UncaptureUntil(0);
					return false;
				}
				num += 5;
				span = inputSpan.Slice(num);
				num2 = num;
				int i;
				for (i = 0; (uint)i < (uint)span.Length && char.IsDigit(span[i]); i++)
				{
				}
				if (i == 0)
				{
					UncaptureUntil(0);
					return false;
				}
				span = span.Slice(i);
				num += i;
				Capture(1, num2, num);
				if (num < inputSpan.Length - 1 || ((uint)num < (uint)inputSpan.Length && inputSpan[num] != '\n'))
				{
					UncaptureUntil(0);
					return false;
				}
				runtextpos = num;
				Capture(0, start, num);
				return true;
				[MethodImpl(MethodImplOptions.AggressiveInlining)]
				void UncaptureUntil(int capturePosition)
				{
					while (Crawlpos() > capturePosition)
					{
						Uncapture();
					}
				}
			}
		}

		protected override RegexRunner CreateInstance()
		{
			return new Runner();
		}
	}

	internal static readonly _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__MtxAmount_1 Instance = new _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__MtxAmount_1();

	private _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__MtxAmount_1()
	{
		pattern = "_mtx_(\\d+)$";
		roptions = RegexOptions.None;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 2;
	}
}
