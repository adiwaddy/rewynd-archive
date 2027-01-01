using System;
using System.Windows.Media;

namespace ReTilted.Launcher;

internal static class GambleSounds
{
	public static readonly double[] WheelClicks = new double[57]
	{
		0.04, 0.09, 0.14, 0.19, 0.25, 0.3, 0.35, 0.41, 0.47, 0.52,
		0.58, 0.64, 0.7, 0.77, 0.83, 0.9, 0.97, 1.04, 1.1, 1.18,
		1.25, 1.33, 1.41, 1.48, 1.56, 1.65, 1.73, 1.82, 1.91, 2.01,
		2.1, 2.2, 2.31, 2.42, 2.52, 2.64, 2.76, 2.89, 3.02, 3.15,
		3.29, 3.44, 3.6, 3.76, 3.93, 4.12, 4.31, 4.52, 4.75, 4.99,
		5.26, 5.55, 5.86, 6.22, 6.62, 7.08, 7.58
	};

	private static readonly MediaPlayer[] Pegs = new MediaPlayer[8];

	private static MediaPlayer? _wheel;

	private static MediaPlayer? _ball;

	private static int _next;

	private static long _last;

	public static void Ready()
	{
		if (_wheel != null)
		{
			return;
		}
		string text = PurchaseSound.BuiltIn("wheel.mp3");
		if (text != null)
		{
			_wheel = new MediaPlayer
			{
				Volume = 0.7
			};
			_wheel.Open(new Uri(text));
		}
		string text2 = PurchaseSound.BuiltIn("roulette.mp3");
		if (text2 != null)
		{
			_ball = new MediaPlayer
			{
				Volume = 0.6
			};
			_ball.Open(new Uri(text2));
		}
		string text3 = PurchaseSound.BuiltIn("peg.wav");
		if (text3 != null)
		{
			for (int i = 0; i < Pegs.Length; i++)
			{
				Pegs[i] = new MediaPlayer
				{
					Volume = 0.45
				};
				Pegs[i].Open(new Uri(text3));
			}
		}
	}

	public static void Wheel()
	{
		if (_wheel != null)
		{
			_wheel.Stop();
			_wheel.Play();
		}
	}

	public static void Ball()
	{
		_ball?.Stop();
		_ball?.Play();
	}

	public static void StopWheel()
	{
		_wheel?.Stop();
		_ball?.Stop();
	}

	public static void Peg()
	{
		long tickCount = Environment.TickCount64;
		if (tickCount - _last >= 25)
		{
			MediaPlayer mediaPlayer = Pegs[_next];
			if (mediaPlayer != null)
			{
				_last = tickCount;
				_next = (_next + 1) % Pegs.Length;
				mediaPlayer.Stop();
				mediaPlayer.Play();
			}
		}
	}
}
