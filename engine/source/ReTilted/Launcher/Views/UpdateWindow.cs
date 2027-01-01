using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher.Views;

public sealed class UpdateWindow : Window
{
	private static readonly Color Fixed = Color.FromRgb(47, 208, 122);

	private bool _yes;

	private static Color New
	{
		get
		{
			if (!ThemeService.FortniteActive)
			{
				return Color.FromRgb(139, 92, 246);
			}
			return (Color)Application.Current.FindResource("AccentRaw");
		}
	}

	private UpdateWindow(Window? owner, string title, string subtitle, Updates.Notes? notes, string foot, string yes, string? no)
	{
		Owner = ((owner != null && owner.IsVisible) ? owner : null);
		Title = title;
		Width = 676.0;
		Height = Math.Min(640.0, SystemParameters.WorkArea.Height - 40.0);
		WindowStartupLocation = ((Owner == null) ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner);
		ResizeMode = ResizeMode.NoResize;
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ShowInTaskbar = Owner == null;
		FontFamily = (FontFamily)Application.Current.FindResource("BodyFont");
		Grid grid = new Grid
		{
			RowDefinitions = 
			{
				new RowDefinition
				{
					Height = new GridLength(150.0)
				},
				new RowDefinition
				{
					Height = GridLength.Auto
				},
				new RowDefinition(),
				new RowDefinition
				{
					Height = GridLength.Auto
				}
			}
		};
		Grid grid2 = new Grid
		{
			Children = 
			{
				(UIElement)new Border
				{
					CornerRadius = new CornerRadius(17.0, 17.0, 0.0, 0.0),
					Background = new ImageBrush(new BitmapImage(new Uri("pack://application:,,,/Assets/patchnotes-hero.jpg")))
					{
						Stretch = Stretch.UniformToFill,
						AlignmentY = AlignmentY.Center
					}
				},
				(UIElement)new Border
				{
					CornerRadius = new CornerRadius(17.0, 17.0, 0.0, 0.0),
					Background = new LinearGradientBrush(Color.FromArgb(80, 16, 18, 28), ThemeService.WindowColor(Color.FromRgb(18, 20, 31)), 90.0)
				}
			}
		};
		StackPanel words = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(28.0, 0.0, 28.0, 10.0)
		};
		words.Children.Add(new TextBlock
		{
			Text = title.ToUpperInvariant(),
			FontSize = 32.0,
			Foreground = Brushes.White,
			FontFamily = (FontFamily)Application.Current.FindResource("DisplayFont"),
			FontWeight = (FontWeight)Application.Current.FindResource("TitleWeight"),
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		words.Children.Add(new TextBlock
		{
			Text = subtitle,
			FontSize = 13.5,
			Foreground = new SolidColorBrush(Color.FromRgb(211, 214, 226)),
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		});
		grid2.Children.Add(words);
		grid.Children.Add(grid2);
		bool still = WindowMotion.Still;
		FrameworkElement frameworkElement = WindowMotion.Wordmark(24.0, LauncherDialog.Gold, still);
		frameworkElement.HorizontalAlignment = HorizontalAlignment.Left;
		frameworkElement.VerticalAlignment = VerticalAlignment.Top;
		frameworkElement.Margin = new Thickness(28.0, 24.0, 0.0, 0.0);
		grid2.Children.Add(frameworkElement);
		(string, Color, string[])[] lists = new (string, Color, string[])[2]
		{
			("New", New, notes?.Added ?? Array.Empty<string>()),
			("Fixed", Fixed, notes?.Fixed ?? Array.Empty<string>())
		}.Where(((string, Color, string[]) l) => l.Item3.Length != 0).ToArray();
		ScrollViewer scroll = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Margin = new Thickness(28.0, 4.0, 16.0, 0.0),
			Focusable = true,
			FocusVisualStyle = null
		};
		StackPanel tabs = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(28.0, 12.0, 28.0, 8.0)
		};
		List<Button> buttons = new List<Button>();
		for (int num = 0; num < lists.Length; num++)
		{
			int index = num;
			Button button = Pill($"{lists[num].Item1}  {lists[num].Item3.Length}", lists[num].Item2, Colors.White);
			button.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
			button.Click += (object _, RoutedEventArgs _) =>
			{
				Pick(index);
			};
			buttons.Add(button);
			tabs.Children.Add(button);
		}
		Grid.SetRow(tabs, 1);
		grid.Children.Add(tabs);
		if (lists.Length != 0)
		{
			Pick(0);
		}
		else
		{
			scroll.Content = Lines(new string[1] { "Small fixes and improvements." }, Fixed);
		}
		Grid.SetRow(scroll, 2);
		grid.Children.Add(scroll);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(28.0, 14.0, 24.0, 20.0)
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		if (no != null)
		{
			Button button2 = Pill(no, Color.FromRgb(42, 47, 68), Colors.White, 11.0);
			button2.Click += (object _, RoutedEventArgs _) =>
			{
				WindowMotion.Leave(this, still);
			};
			stackPanel.Children.Add(button2);
		}
		Button now = Pill(yes, LauncherDialog.Gold, Color.FromRgb(20, 18, 24), 11.0);
		now.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
		now.IsDefault = true;
		now.Click += (object _, RoutedEventArgs _) =>
		{
			_yes = true;
			WindowMotion.Leave(this, still);
		};
		Loaded += (object _, RoutedEventArgs _) =>
		{
			now.Focus();
		};
		stackPanel.Children.Add(now);
		DockPanel.SetDock(stackPanel, Dock.Right);
		dockPanel.Children.Add(stackPanel);
		dockPanel.Children.Add(new TextBlock
		{
			Text = foot,
			FontSize = 12.0,
			Foreground = new SolidColorBrush(Color.FromRgb(154, 160, 178)),
			TextWrapping = TextWrapping.Wrap,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 18.0, 0.0)
		});
		Border footer = new Border
		{
			BorderBrush = new SolidColorBrush(Color.FromRgb(38, 42, 60)),
			BorderThickness = new Thickness(0.0, 1.0, 0.0, 0.0),
			Child = dockPanel,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		Grid.SetRow(footer, 3);
		grid.Children.Add(footer);
		Grid whole = WindowMotion.Card(new Border
		{
			CornerRadius = ThemeService.WindowCorner(18.0),
			Child = grid,
			Background = new SolidColorBrush(ThemeService.WindowColor(Color.FromRgb(18, 20, 31))),
			BorderBrush = new SolidColorBrush(ThemeService.WindowEdge(Color.FromRgb(44, 48, 68))),
			BorderThickness = new Thickness(1.0)
		});
		Content = whole;
		Loaded += (object _, RoutedEventArgs _) =>
		{
			WindowMotion.Arrive(whole, new _003C_003Ez__ReadOnlyArray<UIElement>(new UIElement[4] { words, tabs, scroll, footer }), still);
		};
		grid2.MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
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
		PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape)
			{
				WindowMotion.Leave(this, still);
			}
			else
			{
				Key key = e.Key;
				if ((key == Key.Next || key == Key.Down) ? true : false)
				{
					scroll.ScrollToVerticalOffset(scroll.VerticalOffset + ((e.Key == Key.Down) ? 48.0 : scroll.ViewportHeight));
					e.Handled = true;
				}
				else
				{
					key = e.Key;
					if ((key == Key.Prior || key == Key.Up) ? true : false)
					{
						scroll.ScrollToVerticalOffset(scroll.VerticalOffset - ((e.Key == Key.Up) ? 48.0 : scroll.ViewportHeight));
						e.Handled = true;
					}
				}
			}
		};
		void Pick(int num2)
		{
			for (int i = 0; i < buttons.Count; i++)
			{
				buttons[i].Opacity = ((i == num2) ? 1.0 : 0.45);
			}
			scroll.Content = Lines(lists[num2].Item3, lists[num2].Item2);
			scroll.ScrollToTop();
		}
	}

	private static StackPanel Lines(string[] lines, Color color)
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 0.0, 14.0, 4.0)
		};
		foreach (string text in lines)
		{
			DockPanel dockPanel = new DockPanel();
			Border element = new Border
			{
				Width = 8.0,
				Height = 8.0,
				CornerRadius = new CornerRadius(4.0),
				Background = new SolidColorBrush(color),
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(0.0, 7.0, 13.0, 0.0)
			};
			DockPanel.SetDock(element, Dock.Left);
			dockPanel.Children.Add(element);
			dockPanel.Children.Add(new TextBlock
			{
				Text = text,
				FontSize = 14.0,
				LineHeight = 21.0,
				TextWrapping = TextWrapping.Wrap,
				Foreground = new SolidColorBrush(Color.FromRgb(228, 230, 238))
			});
			stackPanel.Children.Add(new Border
			{
				Child = dockPanel,
				Padding = new Thickness(14.0, 10.0, 14.0, 10.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 7.0),
				CornerRadius = ThemeService.WindowCorner(11.0),
				Background = (ThemeService.FortniteActive ? ((Brush)Application.Current.FindResource("RaisedBrush")) : new SolidColorBrush(Color.FromRgb(26, 29, 43)))
			});
		}
		return stackPanel;
	}

	private static Button Pill(string text, Color back, Color fore, double tall = 7.0)
	{
		return WindowMotion.Button(text, back, fore, new Thickness((tall > 8.0) ? 22 : 16, tall, (tall > 8.0) ? 22 : 16, tall), 10.0);
	}

	public static bool Offer(Window owner, Updates.Manifest update, long size, bool canInstall)
	{
		UpdateWindow updateWindow = new UpdateWindow(owner, "RewyndFN " + update.Version + " is " + (canInstall ? "ready" : "out"), Date(update.Date) + "You have " + Updates.Running.ToString(3) + ((size > 0) ? $"  ·  {(double)size / 1048576.0:0} MB" : ""), update.Notes, canInstall ? "RewyndFN closes, updates and opens again. Your account, settings and games are kept." : "This copy isn't in its own install folder, so it can't update itself. Get the new version from the RewyndFN Discord.", canInstall ? "Update now" : "Got it", canInstall ? "Later" : null);
		updateWindow.ShowDialog();
		if (canInstall)
		{
			return updateWindow._yes;
		}
		return false;
	}

	public static bool Installed(Window owner, Updates.Manifest update)
	{
		UpdateWindow updateWindow = new UpdateWindow(owner, "Updated to RewyndFN " + update.Version, Date(update.Date) + "Here's what changed", update.Notes, "Patch Notes has the full list, any time.", "All patch notes", "Close");
		updateWindow.ShowDialog();
		return updateWindow._yes;
	}

	private static string Date(string? date)
	{
		if (!DateTime.TryParse(date, CultureInfo.InvariantCulture, out var result))
		{
			return "";
		}
		return result.ToString("MMMM d", CultureInfo.InvariantCulture) + "  ·  ";
	}
}
