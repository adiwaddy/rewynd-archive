using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher.Views;

public sealed class SplashWindow : Window
{
	private const int Segments = 30;

	private readonly Rectangle[] _cells = new Rectangle[30];

	private readonly TextBlock _status;

	private readonly DispatcherTimer _timer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(55L)
	};

	private int _head;

	public string Status
	{
		get
		{
			return _status.Text;
		}
		set
		{
			_status.Text = value;
		}
	}

	public SplashWindow()
	{
		Width = 380.0;
		Height = 236.0;
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		ShowInTaskbar = true;
		Topmost = false;
		Title = "RewyndFN";
		try
		{
			Icon = new BitmapImage(new Uri("pack://application:,,,/Assets/rewynd.ico"));
		}
		catch
		{
		}
		Image image = new Image
		{
			Source = new BitmapImage(new Uri("pack://application:,,,/Assets/wordmark.png")),
			Height = 34.0,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		_status = new TextBlock
		{
			Text = "Starting RewyndFN",
			FontSize = 17.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 26.0, 0.0, 0.0)
		};
		_status.SetResourceReference(TextBlock.FontFamilyProperty, "BodyFont");
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 22.0, 0.0, 0.0)
		};
		for (int i = 0; i < 30; i++)
		{
			_cells[i] = new Rectangle
			{
				Width = 6.0,
				Height = 7.0,
				Margin = new Thickness(1.5, 0.0, 1.5, 0.0),
				RadiusX = 1.0,
				RadiusY = 1.0
			};
			stackPanel.Children.Add(_cells[i]);
		}
		StackPanel stackPanel2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel2.Children.Add(image);
		stackPanel2.Children.Add(_status);
		stackPanel2.Children.Add(stackPanel);
		Border content = new Border
		{
			CornerRadius = ThemeService.WindowCorner(12.0),
			BorderThickness = new Thickness(1.5),
			Margin = new Thickness(8.0),
			Background = new SolidColorBrush(ThemeService.WindowColor(Color.FromRgb(20, 20, 23))),
			BorderBrush = new SolidColorBrush(ThemeService.WindowEdge(Color.FromRgb(58, 58, 68))),
			Child = stackPanel2
		};
		Content = content;
		MouseLeftButtonDown += (object _, MouseButtonEventArgs _) =>
		{
			try
			{
				DragMove();
			}
			catch
			{
			}
		};
		Paint();
		_timer.Tick += (object? _, EventArgs _) =>
		{
			_head = (_head + 1) % 38;
			Paint();
		};
		Loaded += (object _, RoutedEventArgs _) =>
		{
			_timer.Start();
		};
		Closed += (object? _, EventArgs _) =>
		{
			_timer.Stop();
		};
	}

	private void Paint()
	{
		Color color = ((TryFindResource(ThemeService.FortniteActive ? "AccentRaw" : "AccentColor") is Color color2) ? color2 : Color.FromRgb(byte.MaxValue, 201, 60));
		for (int i = 0; i < 30; i++)
		{
			byte b = (_head - i) switch
			{
				0 => byte.MaxValue, 
				1 => (byte)224, 
				2 => (byte)192, 
				3 => (byte)154, 
				4 => (byte)112, 
				5 => (byte)72, 
				_ => (byte)0, 
			};
			_cells[i].Fill = ((b == 0) ? new SolidColorBrush(Color.FromArgb(85, color.R, color.G, color.B))
			{
				Opacity = 0.35
			} : new SolidColorBrush(Color.FromArgb(b, color.R, color.G, color.B)));
		}
	}
}
