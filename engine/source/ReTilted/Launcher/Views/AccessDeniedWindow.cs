using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher.Views;

public sealed class AccessDeniedWindow : Window
{
	public AccessDeniedWindow(LauncherAccess.Denial denial)
	{
		string name = "Public Release";
		string text = "Public";
		Title = "RewyndFN " + name;
		Width = 640.0;
		SizeToContent = SizeToContent.Height;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		ResizeMode = ResizeMode.NoResize;
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		Topmost = true;
		Color color = Color.FromRgb(byte.MaxValue, 77, 94);
		string invite = (string.IsNullOrWhiteSpace(denial.Invite) ? null : denial.Invite);
		(string, string) tuple;
		switch (denial.Reason)
		{
		case "no_discord":
		case "not_member":
		case "missing_role":
			tuple = ("ACCESS DENIED", text + " Role Required");
			break;
		case "invalid_token":
		case "revoked_build":
		case "unknown_build":
			tuple = ("ACCESS DENIED", "This " + name + " isn't valid");
			break;
		case "banned":
			tuple = ("ACCESS DENIED", "Banned");
			break;
		default:
			tuple = ("ACCESS DENIED", "Access couldn't be verified");
			break;
		}
		(string, string) tuple2 = tuple;
		string item = tuple2.Item1;
		string item2 = tuple2.Item2;
		string text2 = denial.Reason switch
		{
			"missing_role" => $"You do not currently have the required permissions to access this client launcher.\n\nTo access the {name}, you must have the official {text} role in our Discord server.", 
			"not_member" => $"You do not currently have the required permissions to access this client launcher.\n\nTo access the {name}, you must be in our Discord server and have the official {text} role.", 
			"no_discord" => "The " + name + " checks your Discord roles, so you have to sign in with Discord.\n\nOpen it again and choose \"Sign in with Discord\".", 
			_ => denial.Message, 
		};
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(36.0, 30.0, 36.0, 28.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = item,
			FontSize = 34.0,
			FontWeight = FontWeights.Black,
			Foreground = new SolidColorBrush(color),
			FontFamily = (FontFamily)Application.Current.FindResource("DisplayFont")
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = item2,
			FontSize = 18.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			Margin = new Thickness(0.0, 2.0, 0.0, 16.0)
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = text2,
			FontSize = 14.0,
			Foreground = new SolidColorBrush(Color.FromRgb(201, 205, 218)),
			TextWrapping = TextWrapping.Wrap,
			LineHeight = 21.0
		});
		if (invite != null)
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = "Join our Discord server to learn more and request access:",
				FontSize = 13.5,
				Foreground = Brushes.White,
				Margin = new Thickness(0.0, 18.0, 0.0, 6.0)
			});
			TextBlock textBlock = new TextBlock
			{
				Text = invite,
				FontSize = 14.0,
				FontWeight = FontWeights.SemiBold,
				Foreground = new SolidColorBrush(Color.FromRgb(138, 155, byte.MaxValue)),
				Cursor = Cursors.Hand,
				TextDecorations = TextDecorations.Underline
			};
			textBlock.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
			{
				Open(invite);
			};
			stackPanel.Children.Add(textBlock);
		}
		WrapPanel wrapPanel = new WrapPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 24.0, 0.0, 0.0)
		};
		if (invite != null)
		{
			Button copy = Button("Copy invite link", Color.FromRgb(88, 101, 242));
			copy.Click += (object _, RoutedEventArgs _) =>
			{
				try
				{
					Clipboard.SetText(invite);
					if (copy.Content is TextBlock textBlock2)
					{
						textBlock2.Text = "Copied!";
					}
				}
				catch
				{
				}
			};
			wrapPanel.Children.Add(copy);
		}
		if (AccountService.SignedIn)
		{
			Button button = Button("Sign out", LauncherDialog.Pink, Color.FromRgb(42, 16, 28));
			button.ToolTip = "Sign out, then sign back in with Discord so the " + name + " can read your roles.";
			button.Click += (object _, RoutedEventArgs _) =>
			{
				AccountService.SignOut();
				Relaunch();
				Close();
			};
			wrapPanel.Children.Insert(0, button);
		}
		Button button2 = Button("Remove " + name, Color.FromRgb(58, 63, 85));
		button2.ToolTip = "Deletes this " + name + "'s own folder and its data. Nothing else on your PC is touched.";
		button2.Click += (object _, RoutedEventArgs _) =>
		{
			bool flag = LauncherAccess.ScheduleCleanup();
			LauncherDialog.Show(this, name, flag ? ("The " + name + " will be removed as it closes.") : ("This copy isn't in a " + name + " install folder, so nothing was removed. You can delete it yourself."), LauncherDialog.Pink, 0, "OK");
			Close();
		};
		wrapPanel.Children.Add(button2);
		Button button3 = Button("Close", Color.FromRgb(42, 46, 62));
		button3.Click += (object _, RoutedEventArgs _) =>
		{
			Close();
		};
		wrapPanel.Children.Add(button3);
		stackPanel.Children.Add(wrapPanel);
		Content = new Border
		{
			CornerRadius = ThemeService.WindowCorner(14.0),
			BorderThickness = new Thickness(1.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(136, color.R, color.G, color.B)),
			Background = new LinearGradientBrush(Color.FromRgb(26, 18, 24), ThemeService.WindowColor(Color.FromRgb(16, 17, 24)), 90.0),
			Effect = new DropShadowEffect
			{
				BlurRadius = 30.0,
				ShadowDepth = 0.0,
				Opacity = 0.6,
				Color = Colors.Black
			},
			Margin = new Thickness(16.0),
			Child = stackPanel
		};
		MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			if (e.ButtonState == MouseButtonState.Pressed)
			{
				DragMove();
			}
		};
		Closed += (object? _, EventArgs _) =>
		{
			Application.Current.Shutdown();
		};
	}

	private static Button Button(string text, Color color, Color? textColor = null)
	{
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border));
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, ThemeService.WindowCorner(7.0));
		frameworkElementFactory.SetValue(Border.PaddingProperty, new Thickness(14.0, 8.0, 14.0, 8.0));
		frameworkElementFactory.SetBinding(Border.BackgroundProperty, new Binding("Background")
		{
			RelativeSource = RelativeSource.TemplatedParent
		});
		FrameworkElementFactory child = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory.AppendChild(child);
		controlTemplate.VisualTree = frameworkElementFactory;
		SolidColorBrush foreground = new SolidColorBrush(textColor ?? Colors.White);
		return new Button
		{
			Content = new TextBlock
			{
				Text = text,
				Foreground = foreground,
				FontWeight = FontWeights.SemiBold
			},
			Template = controlTemplate,
			Background = new SolidColorBrush(color),
			Foreground = foreground,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0.0, 0.0, 8.0, 8.0),
			Cursor = Cursors.Hand
		};
	}

	private static void Relaunch()
	{
		try
		{
			string processPath = Environment.ProcessPath;
			SingleInstance.Release();
			if (!string.IsNullOrEmpty(processPath))
			{
				Process.Start(new ProcessStartInfo(processPath)
				{
					UseShellExecute = false,
					WorkingDirectory = AppContext.BaseDirectory
				});
			}
		}
		catch
		{
		}
	}

	private static void Open(string url)
	{
		if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo(url)
			{
				UseShellExecute = true
			});
		}
		catch
		{
		}
	}
}
