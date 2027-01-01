using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher.Views;

public sealed class SeasonalFx : FrameworkElement
{
	private sealed class Particle
	{
		public double X;

		public double Y;

		public double Vx;

		public double Vy;

		public double Size;

		public double Phase;

		public double Spin;

		public double Angle;

		public double Life;

		public double MaxLife;

		public Color Color;
	}

	private const int FrameMs = 33;

	private readonly List<Particle> _particles = new List<Particle>();

	private readonly List<Particle> _sparks = new List<Particle>();

	private readonly Random _random = new Random();

	private ThemeEffect _effect;

	private Color _accent = Colors.Gold;

	private Color _accent2 = Colors.Orange;

	private bool _still;

	private TimeSpan _last;

	private double _time;

	private double _nextBurst;

	private bool _hooked;

	private static readonly Geometry Heart = Geometry.Parse("M 0,-0.35 C -0.15,-0.75 -0.75,-0.6 -0.6,-0.1 C -0.5,0.25 0,0.6 0,0.75 C 0,0.6 0.5,0.25 0.6,-0.1 C 0.75,-0.6 0.15,-0.75 0,-0.35 Z");

	private int TargetCount => _effect switch
	{
		ThemeEffect.Snow => 32, 
		ThemeEffect.Fireworks => 16, 
		ThemeEffect.Embers => 24, 
		ThemeEffect.Hearts => 10, 
		ThemeEffect.Bubbles => 14, 
		ThemeEffect.Stars => 42, 
		ThemeEffect.Lanterns => 7, 
		_ => 0, 
	};

	public SeasonalFx()
	{
		IsHitTestVisible = false;
		Focusable = false;
		IsVisibleChanged += (object _, DependencyPropertyChangedEventArgs _) =>
		{
			Hook();
		};
		Loaded += (object _, RoutedEventArgs _) =>
		{
			Hook();
		};
		Unloaded += (object _, RoutedEventArgs _) =>
		{
			Unhook();
		};
		SizeChanged += (object _, SizeChangedEventArgs _) =>
		{
			if (_particles.Count == 0)
			{
				Seed();
			}
		};
	}

	public void Show(ThemeEffect effect, Color accent, Color accent2, bool still)
	{
		_effect = effect;
		_accent = accent;
		_accent2 = accent2;
		_still = still;
		_particles.Clear();
		_sparks.Clear();
		Seed();
		Hook();
		InvalidateVisual();
	}

	private void Seed()
	{
		if (!(ActualWidth <= 0.0) && !(ActualHeight <= 0.0))
		{
			while (_particles.Count < TargetCount)
			{
				_particles.Add(Spawn(anywhere: true));
			}
		}
	}

	private Particle Spawn(bool anywhere)
	{
		double num = Math.Max(1.0, ActualWidth);
		double num2 = Math.Max(1.0, ActualHeight);
		Particle particle = new Particle
		{
			X = _random.NextDouble() * num,
			Phase = _random.NextDouble() * Math.PI * 2.0
		};
		bool flag;
		switch (_effect)
		{
		case ThemeEffect.Embers:
		case ThemeEffect.Bubbles:
		case ThemeEffect.Lanterns:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		bool flag2 = flag;
		ref double y = ref particle.Y;
		double num3;
		if (anywhere)
		{
			num3 = _random.NextDouble() * num2;
		}
		else
		{
			num3 = (flag2 ? (num2 + 20.0) : (-20.0));
		}
		y = num3;
		switch (_effect)
		{
		case ThemeEffect.Snow:
			particle.Size = 1.2 + _random.NextDouble() * 2.8;
			particle.Vy = 18.0 + particle.Size * 9.0;
			particle.Vx = -6.0 + _random.NextDouble() * 12.0;
			particle.Color = Color.FromArgb((byte)(110 + _random.Next(120)), byte.MaxValue, byte.MaxValue, byte.MaxValue);
			break;
		case ThemeEffect.Fireworks:
		{
			particle.Size = 3.0 + _random.NextDouble() * 4.0;
			particle.Vy = 30.0 + _random.NextDouble() * 40.0;
			particle.Vx = -10.0 + _random.NextDouble() * 20.0;
			particle.Spin = -3.0 + _random.NextDouble() * 6.0;
			Particle particle2 = particle;
			particle2.Color = _random.Next(3) switch
			{
				0 => _accent, 
				1 => _accent2, 
				_ => Colors.White, 
			};
			particle.Color.A = 190;
			break;
		}
		case ThemeEffect.Embers:
			particle.Size = 1.0 + _random.NextDouble() * 2.4;
			particle.Vy = 0.0 - (20.0 + _random.NextDouble() * 45.0);
			particle.Vx = -8.0 + _random.NextDouble() * 16.0;
			particle.Color = ((_random.Next(4) == 0) ? _accent2 : _accent);
			break;
		case ThemeEffect.Hearts:
			particle.Size = 6.0 + _random.NextDouble() * 8.0;
			particle.Vy = 16.0 + _random.NextDouble() * 22.0;
			particle.Vx = -5.0 + _random.NextDouble() * 10.0;
			particle.Spin = -0.6 + _random.NextDouble() * 1.2;
			particle.Color = ((_random.Next(2) == 0) ? _accent : _accent2);
			particle.Color.A = 150;
			break;
		case ThemeEffect.Bubbles:
			particle.Size = 3.0 + _random.NextDouble() * 9.0;
			particle.Vy = 0.0 - (14.0 + _random.NextDouble() * 26.0);
			particle.Vx = -4.0 + _random.NextDouble() * 8.0;
			particle.Color = ((_random.Next(3) == 0) ? _accent2 : _accent);
			break;
		case ThemeEffect.Stars:
		{
			particle.Size = 0.6 + _random.NextDouble() * 1.8;
			ref Color color = ref particle.Color;
			Color color2;
			if (_random.Next(5) != 0)
			{
				color2 = ((_random.Next(4) == 0) ? _accent : Colors.White);
			}
			else
			{
				color2 = _accent2;
			}
			color = color2;
			break;
		}
		case ThemeEffect.Lanterns:
			particle.Size = 7.0 + _random.NextDouble() * 7.0;
			particle.Vy = 0.0 - (10.0 + _random.NextDouble() * 14.0);
			particle.Vx = -3.0 + _random.NextDouble() * 6.0;
			particle.Color = ((_random.Next(3) == 0) ? _accent2 : _accent);
			break;
		}
		return particle;
	}

	private void Hook()
	{
		bool flag = _effect != ThemeEffect.None && !_still && IsVisible && IsLoaded;
		if (flag && !_hooked)
		{
			CompositionTarget.Rendering += OnFrame;
			_hooked = true;
			_last = TimeSpan.Zero;
		}
		else if (!flag)
		{
			Unhook();
		}
	}

	private void Unhook()
	{
		if (_hooked)
		{
			CompositionTarget.Rendering -= OnFrame;
			_hooked = false;
		}
	}

	private void OnFrame(object? sender, EventArgs e)
	{
		if (!(e is RenderingEventArgs e2))
		{
			return;
		}
		Window window = Window.GetWindow(this);
		if (window != null && (window.WindowState == WindowState.Minimized || !window.IsActive))
		{
			return;
		}
		if (_last == TimeSpan.Zero)
		{
			_last = e2.RenderingTime;
			return;
		}
		double totalMilliseconds = (e2.RenderingTime - _last).TotalMilliseconds;
		if (!(totalMilliseconds < 33.0))
		{
			_last = e2.RenderingTime;
			Step(Math.Min(totalMilliseconds, 100.0) / 1000.0);
			InvalidateVisual();
		}
	}

	private void Step(double dt)
	{
		_time += dt;
		double actualWidth = ActualWidth;
		double actualHeight = ActualHeight;
		for (int i = 0; i < _particles.Count; i++)
		{
			Particle particle = _particles[i];
			bool flag;
			switch (_effect)
			{
			case ThemeEffect.Snow:
			case ThemeEffect.Hearts:
			case ThemeEffect.Bubbles:
			case ThemeEffect.Lanterns:
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			double num = (flag ? (Math.Sin(_time * 1.3 + particle.Phase) * 14.0) : 0.0);
			particle.X += (particle.Vx + num) * dt;
			particle.Y += particle.Vy * dt;
			particle.Angle += particle.Spin * dt;
			if ((particle.Y > actualHeight + 30.0 || particle.Y < -30.0 || particle.X < -40.0 || particle.X > actualWidth + 40.0) && _effect != ThemeEffect.Stars)
			{
				_particles[i] = Spawn(anywhere: false);
			}
		}
		if (_effect != ThemeEffect.Fireworks)
		{
			return;
		}
		if (_time >= _nextBurst)
		{
			_nextBurst = _time + 1.4 + _random.NextDouble() * 2.2;
			double x = actualWidth * (0.45 + _random.NextDouble() * 0.5);
			double y = actualHeight * (0.12 + _random.NextDouble() * 0.35);
			Color color = _random.Next(3) switch
			{
				0 => _accent, 
				1 => _accent2, 
				_ => Colors.White, 
			};
			int num2 = 34 + _random.Next(18);
			for (int j = 0; j < num2; j++)
			{
				double num3 = Math.PI * 2.0 * (double)j / (double)num2 + _random.NextDouble() * 0.2;
				double num4 = 60.0 + _random.NextDouble() * 90.0;
				_sparks.Add(new Particle
				{
					X = x,
					Y = y,
					Vx = Math.Cos(num3) * num4,
					Vy = Math.Sin(num3) * num4,
					Size = 1.6 + _random.NextDouble(),
					Color = color,
					MaxLife = 1.3 + _random.NextDouble() * 0.6
				});
			}
		}
		for (int num5 = _sparks.Count - 1; num5 >= 0; num5--)
		{
			Particle particle2 = _sparks[num5];
			particle2.Life += dt;
			particle2.Vx *= 1.0 - 1.6 * dt;
			particle2.Vy = particle2.Vy * (1.0 - 1.6 * dt) + 40.0 * dt;
			particle2.X += particle2.Vx * dt;
			particle2.Y += particle2.Vy * dt;
			if (particle2.Life >= particle2.MaxLife)
			{
				_sparks.RemoveAt(num5);
			}
		}
	}

	private static SolidColorBrush Brush(Color c, double alpha)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(Color.FromArgb((byte)Math.Clamp((double)(int)c.A * alpha, 0.0, 255.0), c.R, c.G, c.B));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	protected override void OnRender(DrawingContext dc)
	{
		if (_effect == ThemeEffect.None || _particles.Count == 0)
		{
			return;
		}
		foreach (Particle particle in _particles)
		{
			switch (_effect)
			{
			case ThemeEffect.Snow:
				dc.DrawEllipse(Brush(particle.Color, 1.0), null, new Point(particle.X, particle.Y), particle.Size, particle.Size);
				break;
			case ThemeEffect.Fireworks:
				dc.PushTransform(new RotateTransform(particle.Angle * 57.3, particle.X, particle.Y));
				dc.DrawRectangle(Brush(particle.Color, 1.0), null, new Rect(particle.X - particle.Size / 2.0, particle.Y - particle.Size / 4.0, particle.Size, particle.Size / 2.0));
				dc.Pop();
				break;
			case ThemeEffect.Embers:
			{
				double num2 = 0.55 + 0.45 * Math.Sin(_time * 7.0 + particle.Phase);
				dc.DrawEllipse(Brush(particle.Color, 0.18 * num2), null, new Point(particle.X, particle.Y), particle.Size * 3.0, particle.Size * 3.0);
				dc.DrawEllipse(Brush(particle.Color, 0.9 * num2), null, new Point(particle.X, particle.Y), particle.Size, particle.Size);
				break;
			}
			case ThemeEffect.Hearts:
				dc.PushTransform(new TranslateTransform(particle.X, particle.Y));
				dc.PushTransform(new RotateTransform(particle.Angle * 57.3));
				dc.PushTransform(new ScaleTransform(particle.Size, particle.Size));
				dc.DrawGeometry(Brush(particle.Color, 1.0), null, Heart);
				dc.Pop();
				dc.Pop();
				dc.Pop();
				break;
			case ThemeEffect.Bubbles:
			{
				Pen pen = new Pen(Brush(particle.Color, 0.55), 1.2);
				pen.Freeze();
				dc.DrawEllipse(Brush(particle.Color, 0.08), pen, new Point(particle.X, particle.Y), particle.Size, particle.Size);
				dc.DrawEllipse(Brush(Colors.White, 0.5), null, new Point(particle.X - particle.Size * 0.35, particle.Y - particle.Size * 0.35), particle.Size * 0.18, particle.Size * 0.18);
				break;
			}
			case ThemeEffect.Stars:
			{
				double alpha = 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(_time * (1.2 + particle.Size) + particle.Phase));
				dc.DrawEllipse(Brush(particle.Color, alpha), null, new Point(particle.X, particle.Y), particle.Size, particle.Size);
				break;
			}
			case ThemeEffect.Lanterns:
			{
				double num = 0.75 + 0.25 * Math.Sin(_time * 2.0 + particle.Phase);
				dc.DrawEllipse(Brush(particle.Color, 0.16 * num), null, new Point(particle.X, particle.Y), particle.Size * 2.2, particle.Size * 2.2);
				dc.DrawRoundedRectangle(Brush(particle.Color, 0.85 * num), null, new Rect(particle.X - particle.Size * 0.55, particle.Y - particle.Size * 0.7, particle.Size * 1.1, particle.Size * 1.4), particle.Size * 0.35, particle.Size * 0.35);
				dc.DrawRectangle(Brush(Color.FromRgb(byte.MaxValue, 236, 170), 0.8 * num), null, new Rect(particle.X - particle.Size * 0.2, particle.Y + particle.Size * 0.7, particle.Size * 0.4, particle.Size * 0.18));
				break;
			}
			}
		}
		foreach (Particle spark in _sparks)
		{
			double alpha2 = 1.0 - spark.Life / spark.MaxLife;
			dc.DrawEllipse(Brush(spark.Color, alpha2), null, new Point(spark.X, spark.Y), spark.Size, spark.Size);
		}
	}
}
