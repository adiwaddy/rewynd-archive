using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher.Views;

public sealed class LauncherDialog : Window
{
	public static readonly Color Gold = Color.FromRgb(byte.MaxValue, 201, 60);

	public static readonly Color Pink = Color.FromRgb(253, 208, 229);

	public static readonly Color Red = Color.FromRgb(byte.MaxValue, 77, 94);

	private int _result = -1;

	private LauncherDialog(Window? owner, string title, string message, Color accent, string[] buttons, int primary)
	{
		Owner = ((owner != null && owner.IsVisible) ? owner : null);
		if (ThemeService.FortniteActive && accent == Gold)
		{
			accent = (Color)FindResource("AccentRaw");
		}
		Title = title;
		Width = 516.0;
		SizeToContent = SizeToContent.Height;
		WindowStartupLocation = ((Owner == null) ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner);
		ResizeMode = ResizeMode.NoResize;
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ShowInTaskbar = Owner == null;
		StackPanel panel = new StackPanel
		{
			Margin = new Thickness(30.0, 26.0, 30.0, 24.0)
		};
		bool still = WindowMotion.Still;
		FrameworkElement frameworkElement = WindowMotion.Wordmark(19.0, accent, still);
		frameworkElement.HorizontalAlignment = HorizontalAlignment.Left;
		frameworkElement.Margin = new Thickness(0.0, 0.0, 0.0, 18.0);
		panel.Children.Add(frameworkElement);
		panel.Children.Add(new TextBlock
		{
			Text = title.ToUpperInvariant(),
			FontSize = 24.0,
			Foreground = Brushes.White,
			TextWrapping = TextWrapping.Wrap,
			FontFamily = (FontFamily)Application.Current.FindResource("DisplayFont"),
			FontWeight = (FontWeight)Application.Current.FindResource("TitleWeight")
		});
		panel.Children.Add(new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			MaxHeight = Math.Max(160.0, SystemParameters.WorkArea.Height - 300.0),
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
			Content = new TextBlock
			{
				Text = message,
				FontSize = 14.0,
				LineHeight = 21.0,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
				Foreground = new SolidColorBrush(Color.FromRgb(201, 205, 218))
			}
		});
		WrapPanel wrapPanel = new WrapPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
		};
		for (int i = 0; i < buttons.Length; i++)
		{
			int index = i;
			bool flag = i == primary;
			Button button = MakeButton(buttons[i], flag ? accent : Color.FromRgb(42, 47, 68), flag ? Color.FromRgb(20, 18, 24) : Colors.White);
			button.Click += (object _, RoutedEventArgs _) =>
			{
				_result = index;
				WindowMotion.Leave(this, still);
			};
			if (flag)
			{
				button.IsDefault = true;
				Loaded += (object _, RoutedEventArgs _) =>
				{
					button.Focus();
				};
			}
			wrapPanel.Children.Add(button);
		}
		panel.Children.Add(wrapPanel);
		LinearGradientBrush background = new LinearGradientBrush(accent, Color.FromArgb(0, accent.R, accent.G, accent.B), 0.0);
		Grid child = new Grid
		{
			Children = 
			{
				(UIElement)panel,
				(UIElement)new Border
				{
					Height = 2.0,
					Background = background,
					VerticalAlignment = VerticalAlignment.Top,
					Margin = new Thickness(18.0, 0.0, 18.0, 0.0)
				}
			}
		};
		Grid whole = WindowMotion.Card(new Border
		{
			CornerRadius = ThemeService.WindowCorner(18.0),
			Background = new SolidColorBrush(ThemeService.WindowColor(Color.FromRgb(18, 20, 31))),
			BorderBrush = new SolidColorBrush(ThemeService.WindowEdge(Color.FromRgb(44, 48, 68))),
			BorderThickness = new Thickness(1.0),
			Child = child
		});
		Content = whole;
		Loaded += (object _, RoutedEventArgs _) =>
		{
			WindowMotion.Arrive(whole, panel.Children.OfType<UIElement>().ToArray(), still);
		};
		MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			if (e.ButtonState == MouseButtonState.Pressed)
			{
				try
				{
					DragMove();
				}
				catch
				{
				}
			}
		};
		PadNavigation.Attach(this, null, null, () =>
		{
			WindowMotion.Leave(this, still);
		});
		KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape)
			{
				WindowMotion.Leave(this, still);
			}
		};
	}

	internal static Button MakeButton(string text, Color back, Color fore)
	{
		Button button = WindowMotion.Button(text, back, fore, new Thickness(18.0, 9.0, 18.0, 9.0));
		button.Margin = new Thickness(10.0, 8.0, 0.0, 0.0);
		return button;
	}

	public static int Show(Window? owner, string title, string message, Color? accent = null, int primary = 0, params string[] buttons)
	{
		if (buttons.Length == 0)
		{
			buttons = new string[1] { "OK" };
		}
		LauncherDialog launcherDialog = new LauncherDialog(owner, title, message, accent ?? Gold, buttons, primary);
		launcherDialog.ShowDialog();
		return launcherDialog._result;
	}

	public static bool Ask(Window? owner, string title, string message, string yes = "Yes", string no = "Cancel", Color? accent = null)
	{
		return Show(owner, title, message, accent, 1, no, yes) == 1;
	}
}
