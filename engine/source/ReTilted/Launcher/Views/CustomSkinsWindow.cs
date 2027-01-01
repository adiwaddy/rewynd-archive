using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher.Views;

public sealed class CustomSkinsWindow : Window
{
	private static readonly Color Soft = Color.FromRgb(169, 175, 194);

	private static readonly Color Line = Color.FromRgb(46, 51, 72);

	private static readonly Color Card = Color.FromRgb(27, 30, 45);

	private readonly Color _accent;

	private readonly List<(Button Button, Border Frame)> _tabs = new List<(Button, Border)>();

	private readonly WrapPanel _names = new WrapPanel();

	private readonly ScrollViewer _scroll;

	private bool _yes;

	private CustomSkinsWindow(Window? owner, string buildRoot, bool download)
	{
		Owner = ((owner != null && owner.IsVisible) ? owner : null);
		_accent = (Color)FindResource("AccentRaw");
		Title = "Custom skins";
		Width = 700.0;
		SizeToContent = SizeToContent.Height;
		MaxHeight = SystemParameters.WorkArea.Height;
		WindowStartupLocation = ((Owner == null) ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner);
		ResizeMode = ResizeMode.NoResize;
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ShowInTaskbar = Owner == null;
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(32.0, 28.0, 32.0, 26.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = "CUSTOM SKINS",
			FontSize = 32.0,
			Foreground = Brushes.White,
			FontFamily = (FontFamily)Application.Current.FindResource("DisplayFont"),
			FontWeight = (FontWeight)Application.Current.FindResource("TitleWeight")
		});
		stackPanel.Children.Add(Words("For RewyndFN 8.51  ·  Made by Project Retrac  ·  Free", 14.0, Soft, new Thickness(0.0, 2.0, 0.0, 20.0)));
		Grid grid = new Grid();
		for (int i = 0; i < RetracSkins.Contents.Length; i++)
		{
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			(string Kind, string[] Names) tuple = RetracSkins.Contents[i];
			string item = tuple.Kind;
			string[] item2 = tuple.Names;
			StackPanel stackPanel2 = new StackPanel
			{
				Margin = new Thickness(0.0, 11.0, 0.0, 12.0)
			};
			TextBlock textBlock = Words(item2.Length.ToString(), 26.0, Colors.White, new Thickness(0.0), FontWeights.Bold);
			TextBlock textBlock2 = Words(item, 12.5, Soft, new Thickness(0.0, 1.0, 0.0, 0.0), FontWeights.SemiBold);
			HorizontalAlignment horizontalAlignment = (textBlock2.HorizontalAlignment = HorizontalAlignment.Center);
			textBlock.HorizontalAlignment = horizontalAlignment;
			stackPanel2.Children.Add(textBlock);
			stackPanel2.Children.Add(textBlock2);
			Border border = new Border
			{
				Child = stackPanel2,
				CornerRadius = ThemeService.WindowCorner(10.0),
				BorderThickness = new Thickness(1.5),
				Background = new SolidColorBrush(Card)
			};
			int index = i;
			Button button = Bare(border, $"{item2.Length} {item}", () =>
			{
				Pick(index);
			});
			button.Margin = new Thickness((i != 0) ? 8 : 0, 0.0, 0.0, 0.0);
			Grid.SetColumn(button, i);
			grid.Children.Add(button);
			_tabs.Add((button, border));
		}
		stackPanel.Children.Add(grid);
		_scroll = new ScrollViewer
		{
			Height = Math.Clamp(SystemParameters.WorkArea.Height - 560.0, 120.0, 208.0),
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
			Focusable = false,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Content = _names
		};
		stackPanel.Children.Add(_scroll);
		StackPanel stackPanel3 = new StackPanel
		{
			Margin = new Thickness(18.0, 14.0, 18.0, 14.0)
		};
		if (download)
		{
			stackPanel3.Children.Add(Fact("Downloads once", "862 MB. Keep using RewyndFN meanwhile, and stop or go on whenever you like.", first: true));
		}
		stackPanel3.Children.Add(Fact("Adds 2 files", (download ? "N" : "862 MB, n") + "ext to the game's own. None of RewyndFN's files change.", !download));
		stackPanel3.Children.Add(Fact("Playing with friends", "Everyone needs custom skins on, or everyone off."));
		stackPanel3.Children.Add(Fact("Changed your mind?", "Switch it off. The files go and 8.51 is as it was."));
		stackPanel.Children.Add(new Border
		{
			Child = stackPanel3,
			Margin = new Thickness(0.0, 16.0, 0.0, 0.0),
			CornerRadius = ThemeService.WindowCorner(12.0),
			Background = new SolidColorBrush(Card)
		});
		StackPanel files = new StackPanel
		{
			Visibility = Visibility.Collapsed,
			Margin = new Thickness(2.0, 10.0, 2.0, 0.0)
		};
		files.Children.Add(Small("Added", RetracSkins.PakName + "\n" + RetracSkins.SigName));
		files.Children.Add(Small("Folder", RetracSkins.PaksFolder(buildRoot)));
		files.Children.Add(Small("Updated", "pakchunkRewyndHQConfig, RewyndHQ's own settings file, so the game finds the skins"));
		files.Children.Add(Small("Good to know", "Ghoul Trooper uses the pack's look while this is on"));
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
			LastChildFill = false
		};
		TextBlock more = Words("Show files", 13.0, Soft, new Thickness(2.0, 8.0, 0.0, 0.0), FontWeights.SemiBold);
		more.TextDecorations = TextDecorations.Underline;
		Button button2 = Bare(more, "Show files", () =>
		{
			bool flag2 = files.Visibility != Visibility.Visible;
			files.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
			more.Text = (flag2 ? "Hide files" : "Show files");
		});
		button2.VerticalAlignment = VerticalAlignment.Center;
		DockPanel.SetDock(button2, Dock.Left);
		dockPanel.Children.Add(button2);
		bool flag = (double)(int)_accent.R * 0.299 + (double)(int)_accent.G * 0.587 + (double)(int)_accent.B * 0.114 > 140.0;
		Button yes = LauncherDialog.MakeButton(download ? "Download and turn on" : "Turn on", _accent, flag ? Color.FromRgb(20, 18, 24) : Colors.White);
		yes.IsDefault = true;
		yes.MinWidth = 130.0;
		yes.Click += (object _, RoutedEventArgs _) =>
		{
			_yes = true;
			Close();
		};
		Button button3 = LauncherDialog.MakeButton("Cancel", Color.FromRgb(42, 47, 68), Colors.White);
		button3.Click += (object _, RoutedEventArgs _) =>
		{
			Close();
		};
		DockPanel.SetDock(yes, Dock.Right);
		DockPanel.SetDock(button3, Dock.Right);
		dockPanel.Children.Add(yes);
		dockPanel.Children.Add(button3);
		stackPanel.Children.Add(files);
		stackPanel.Children.Add(dockPanel);
		Content = new Border
		{
			CornerRadius = ThemeService.WindowCorner(18.0),
			Margin = new Thickness(16.0),
			BorderThickness = new Thickness(1.0),
			Background = new SolidColorBrush(ThemeService.WindowColor(Color.FromRgb(18, 20, 31))),
			BorderBrush = new SolidColorBrush(ThemeService.WindowEdge(Color.FromRgb(44, 48, 68))),
			Effect = new DropShadowEffect
			{
				BlurRadius = 28.0,
				ShadowDepth = 6.0,
				Opacity = 0.55
			},
			Child = stackPanel
		};
		Pick(0);
		Loaded += (object _, RoutedEventArgs _) =>
		{
			yes.Focus();
		};
		MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			if (e.ButtonState == MouseButtonState.Pressed)
			{
				try
				{
					DragMove();
				}
				catch (InvalidOperationException)
				{
				}
			}
		};
		KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape)
			{
				Close();
			}
		};
		PadNavigation.Attach(this, null, null, Close);
	}

	private void Pick(int index)
	{
		for (int i = 0; i < _tabs.Count; i++)
		{
			bool flag = i == index;
			_tabs[i].Frame.BorderBrush = new SolidColorBrush(flag ? _accent : Line);
			_tabs[i].Frame.Background = new SolidColorBrush(flag ? Color.FromArgb(38, _accent.R, _accent.G, _accent.B) : Card);
		}
		_names.Children.Clear();
		string[] item = RetracSkins.Contents[index].Names;
		foreach (string text in item)
		{
			_names.Children.Add(new Border
			{
				Child = Words(text, 13.0, Color.FromRgb(232, 234, 242), new Thickness(0.0)),
				Padding = new Thickness(11.0, 5.0, 11.0, 6.0),
				Margin = new Thickness(0.0, 0.0, 7.0, 7.0),
				CornerRadius = ThemeService.WindowCorner(7.0),
				Background = new SolidColorBrush(Color.FromRgb(35, 39, 57))
			});
		}
		_scroll.ScrollToTop();
	}

	private static Grid Fact(string head, string text, bool first = false)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, (!first) ? 9 : 0, 0.0, 0.0),
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(158.0)
				},
				new ColumnDefinition()
			},
			Children = { (UIElement)Words(head, 14.0, Colors.White, new Thickness(0.0, 0.0, 10.0, 0.0), FontWeights.Bold) }
		};
		TextBlock element = Words(text, 14.0, Color.FromRgb(201, 205, 218), new Thickness(0.0));
		Grid.SetColumn(element, 1);
		grid.Children.Add(element);
		return grid;
	}

	private static Grid Small(string head, string text)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 3.0, 0.0, 3.0),
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(110.0)
				},
				new ColumnDefinition()
			},
			Children = { (UIElement)Words(head, 12.0, Soft, new Thickness(0.0), FontWeights.SemiBold) }
		};
		TextBlock element = Words(text, 12.0, Color.FromRgb(201, 205, 218), new Thickness(0.0));
		Grid.SetColumn(element, 1);
		grid.Children.Add(element);
		return grid;
	}

	private static TextBlock Words(string text, double size, Color color, Thickness margin, FontWeight? weight = null)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = size,
			Foreground = new SolidColorBrush(color),
			Margin = margin,
			FontWeight = (weight ?? FontWeights.Normal),
			TextWrapping = TextWrapping.Wrap
		};
	}

	private static Button Bare(FrameworkElement content, string name, Action click)
	{
		ControlTemplate template = new ControlTemplate(typeof(Button))
		{
			VisualTree = new FrameworkElementFactory(typeof(ContentPresenter))
		};
		Button button = new Button();
		button.Template = template;
		button.Content = content;
		button.Cursor = Cursors.Hand;
		button.MouseEnter += (object _, MouseEventArgs _) =>
		{
			content.Opacity = 0.86;
		};
		button.MouseLeave += (object _, MouseEventArgs _) =>
		{
			content.Opacity = 1.0;
		};
		button.Click += (object _, RoutedEventArgs _) =>
		{
			click();
		};
		AutomationProperties.SetName(button, name);
		return button;
	}

	public static bool Ask(Window? owner, string buildRoot, bool download)
	{
		CustomSkinsWindow customSkinsWindow = new CustomSkinsWindow(owner, buildRoot, download);
		customSkinsWindow.ShowDialog();
		return customSkinsWindow._yes;
	}
}
