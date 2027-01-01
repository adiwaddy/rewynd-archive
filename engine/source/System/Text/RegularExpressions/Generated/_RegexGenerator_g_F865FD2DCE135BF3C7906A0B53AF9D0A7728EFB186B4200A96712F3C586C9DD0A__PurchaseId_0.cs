using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__PurchaseId_0 : Regex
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
				if (num <= inputSpan.Length - 27)
				{
					int num2 = inputSpan.Slice(num).IndexOfAny(_003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__Utilities.s_indexOfString_B2458C6FCCD5B1ED726DF524BF664A27D486C0A975A9DA8E8400855385C178CB);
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
				if (!span.StartsWith("name=\"purchaseId\" value=\""))
				{
					UncaptureUntil(0);
					return false;
				}
				num += 25;
				span = inputSpan.Slice(num);
				num2 = num;
				int num3 = span.IndexOf('"');
				if (num3 < 0)
				{
					num3 = span.Length;
				}
				if (num3 == 0)
				{
					UncaptureUntil(0);
					return false;
				}
				span = span.Slice(num3);
				num += num3;
				Capture(1, num2, num);
				if (span.IsEmpty || span[0] != '"')
				{
					UncaptureUntil(0);
					return false;
				}
				Capture(0, start, runtextpos = num + 1);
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

	internal static readonly _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__PurchaseId_0 Instance = new _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__PurchaseId_0();

	private _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__PurchaseId_0()
	{
		pattern = "name=\"purchaseId\" value=\"([^\"]+)\"";
		roptions = RegexOptions.None;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF865FD2DCE135BF3C7906A0B53AF9D0A7728EFB186B4200A96712F3C586C9DD0A__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 2;
	}
}
