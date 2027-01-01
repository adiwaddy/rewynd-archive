using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher.Views;

public sealed class UpnpAgreementWindow : Window
{
	public enum Role
	{
		Host,
		Join
	}

	private sealed class HoldButton : Button
	{
		private readonly double _seconds;

		private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Render)
		{
			Interval = TimeSpan.FromMilliseconds(16L)
		};

		private readonly Stopwatch _held = new Stopwatch();

		private readonly ScaleTransform _fill = new ScaleTransform(0.0, 1.0);

		private readonly TextBlock _label = new TextBlock
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			FontSize = 15.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			TextAlignment = TextAlignment.Center
		};

		private Func<bool> _still = () => false;

		public event Action? Held;

		public HoldButton(double seconds, Color color, Color done)
		{
			_seconds = seconds;
			Height = 46.0;
			Cursor = Cursors.Hand;
			Focusable = true;
			CornerRadius cornerRadius = ThemeService.WindowCorner(11.0);
			Grid grid = new Grid
			{
				ClipToBounds = true
			};
			grid.Children.Add(new Border
			{
				CornerRadius = cornerRadius,
				Background = new SolidColorBrush(Color.FromArgb(85, color.R, color.G, color.B)),
				BorderBrush = new SolidColorBrush(color),
				BorderThickness = new Thickness(1.5)
			});
			grid.Children.Add(new Border
			{
				CornerRadius = cornerRadius,
				Background = new LinearGradientBrush(color, done, 0.0),
				RenderTransform = _fill,
				RenderTransformOrigin = new Point(0.0, 0.5)
			});
			grid.Children.Add(_label);
			ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
			FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(ContentPresenter));
			frameworkElementFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
			frameworkElementFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
			controlTemplate.VisualTree = frameworkElementFactory;
			Template = controlTemplate;
			Content = grid;
			IsEnabledChanged += (object _, DependencyPropertyChangedEventArgs _) =>
			{
				Rest();
			};
			Rest();
			_timer.Tick += (object? _, EventArgs _) =>
			{
				if (_still() && IsEnabled)
				{
					Window window = Window.GetWindow(this);
					if (window != null && window.IsActive)
					{
						double num = Math.Min(1.0, _held.Elapsed.TotalSeconds / _seconds);
						_fill.ScaleX = num;
						_label.Text = $"Keep holding... {Math.Max(1.0, Math.Ceiling(_seconds - _held.Elapsed.TotalSeconds)):0}";
						if (!(num < 1.0))
						{
							Stop();
							Held?.Invoke();
						}
						return;
					}
				}
				Stop();
			};
			PreviewMouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
			{
				Focus();
				Start(() => Mouse.LeftButton == MouseButtonState.Pressed && IsMouseOver);
				e.Handled = true;
			};
			PreviewKeyDown += (object _, KeyEventArgs e) =>
			{
				Key key = e.Key;
				if ((key == Key.Return || key == Key.Space) ? true : false)
				{
					Key key2 = e.Key;
					if (!e.IsRepeat)
					{
						Start(() => Keyboard.IsKeyDown(key2) && IsKeyboardFocused);
					}
					e.Handled = true;
				}
			};
		}

		protected override void OnClick()
		{
			Start(() =>
			{
				try
				{
					return Controllers.Read() == Controllers.Command.Select;
				}
				catch
				{
					return false;
				}
			});
		}

		private void Start(Func<bool> still)
		{
			if (IsEnabled && !_timer.IsEnabled)
			{
				_still = still;
				_held.Restart();
				_timer.Start();
			}
		}

		private void Stop()
		{
			_timer.Stop();
			_held.Reset();
			Rest();
		}

		private void Rest()
		{
			_fill.ScaleX = 0.0;
			_label.Text = (IsEnabled ? $"Hold for {_seconds:0} seconds: I understand" : "Scroll to the end first");
			Opacity = (IsEnabled ? 1.0 : 0.55);
			AutomationProperties.SetName(this, _label.Text);
		}
	}

	public const int Version = 1;

	private const double HoldSeconds = 3.0;

	private static readonly Color Purple = Color.FromRgb(139, 92, 246);

	private static readonly Color Green = Color.FromRgb(47, 208, 122);

	private readonly HoldButton? _agree;

	private bool _agreed;

	private static (string Title, string[] Lines)[] Text(Role role, int backendPort)
	{
		(string, string[])[] array = new (string, string[])[1] { ("What UPnP is", new string[3] { "Your router works like a locked front door. Your PC can go out to the internet, but nobody on the internet can come in by themselves.", "UPnP (Universal Plug and Play) is a feature of most routers. It lets a program on your PC ask the router to open a numbered door, called a port, and send whoever knocks there to your PC. Consoles and many games use it so you never have to set up the router yourself.", "The router doesn't ask you when a program does this. That is why RewyndFN asks you first." }) };
		(string, string[])[] array2 = ((role != Role.Host) ? new (string, string[])[3]
		{
			("What RewyndFN does when you join a friend", new string[3] { "Your friend's PC runs the match, and yours connects to it. If they host over the internet, it is their router that has open ports.", "Joining opens nothing on your router, and RewyndFN doesn't use UPnP on your side.", "Your player name, the skins you own, your key bindings and your friends' player names go to their RewyndFN. So do your Save the World and Arena progress if you go on. V-Bucks never do, and no password does." }),
			("The risks", new string[3] { "Your friend's PC sees your internet address (IP), as any server you connect to does. RewyndFN never shows it, but someone who knows how can look it up. With it they can see roughly which area you live in and your internet provider, or try to knock your connection offline.", "Your friend is in charge on their RewyndFN: they see your name and what you own there, and can remove you.", "What goes between your PC and theirs isn't encrypted." }),
			("How to stay safe", new string[4] { "Only join people you really know. Don't use codes from strangers, comments or streams.", "Never run a file somebody says you need to join them. Joining only ever takes the code, or Radmin VPN or Hamachi from its own website.", "Press Leave when you're done. Your launcher goes back to your own RewyndFN.", "If you ever host yourself, RewyndFN explains what that opens on your router before it does." })
		} : new (string, string[])[3]
		{
			("What RewyndFN does when you host", new string[4]
			{
				"Your PC runs the match, so your friends' PCs have to reach it.",
				$"RewyndFN asks your router to open 7 ports to this PC and no other: {backendPort} (TCP) for sign-in, lobby and lockers, and 7777, 7778, 7779, 15000, 15001 and 15002 (UDP) for the matches.",
				"If Radmin VPN or Hamachi is on, RewyndFN uses that instead and opens nothing on your router.",
				"The ports are closed when you press Stop hosting and when you close RewyndFN. After a crash or a power cut they can stay listed in your router until you host and stop again, or restart the router. Nothing answers on them while RewyndFN is closed."
			}),
			("The risks", new string[5] { "While you host, those ports are open to the whole internet, not only to your friends. Strangers and automatic scanners can find them and knock.", "RewyndFN's sign-in turns away anyone without your invite code, and you say yes or no to every new friend. But no program is perfect: a mistake in RewyndFN, in RewyndFN's old game files or in your router could let someone in who shouldn't be, or let them crash your match.", "The people you play with connect to your internet address (IP). RewyndFN never shows it, but it is inside your invite code, scrambled, and their PC has to use it. Someone who knows how can find it out. With it they can see roughly which area you live in and your internet provider, or try to knock your connection offline.", "What goes between you and your friends isn't encrypted.", "UPnP itself is a known weak spot: with it on, any program on any device in your home can open ports too, also a harmful one." }),
			("How to stay safe", new string[6] { "Only host for people you really know. Never post your code in public, on a stream or in a big Discord server.", "Say no to any pop-up from a name you don't expect. Made a mistake? Press Remove on their card, then New code.", "Stop hosting when you're done, and keep Windows and your router up to date.", "Don't want open ports at all? Use Radmin VPN or Hamachi (free). Your friends join your private network, and your router stays closed. Only let people you trust into that network.", "You can turn UPnP off in your router's settings at any time. Hosting then needs Radmin VPN or Hamachi, and some consoles and games may complain.", "Not your internet? Ask whoever it belongs to first." })
		});
		(string, string[])[] array3 = array;
		(string, string[])[] array4 = array2;
		int num = 0;
		(string, string[])[] array5 = new (string, string[])[1 + (array3.Length + array4.Length)];
		ReadOnlySpan<(string, string[])> readOnlySpan = new ReadOnlySpan<(string, string[])>(array3);
		readOnlySpan.CopyTo(new Span<(string, string[])>(array5).Slice(num, readOnlySpan.Length));
		num += readOnlySpan.Length;
		ReadOnlySpan<(string, string[])> readOnlySpan2 = new ReadOnlySpan<(string, string[])>(array4);
		readOnlySpan2.CopyTo(new Span<(string, string[])>(array5).Slice(num, readOnlySpan2.Length));
		num += readOnlySpan2.Length;
		array5[num] = ("What you agree to", new string[2]
		{
			(role == Role.Host) ? "You understand that hosting opens ports on your router while it is on, what can go wrong, and that you decide who gets in." : "You understand that you connect straight to someone else's PC, what they can see, and that you only do this with people you trust.",
			"You can read this again at any time in Host with Friends."
		});
		return array5;
	}

	private UpnpAgreementWindow(Window? owner, Role role, int backendPort, bool readOnly)
	{
		Owner = ((owner != null && owner.IsVisible) ? owner : null);
		Title = ((role == Role.Host) ? "Before you host" : "Before you join");
		Width = 640.0;
		SizeToContent = SizeToContent.Height;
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
		stackPanel.Children.Add(new Border
		{
			Height = 4.0,
			Width = 56.0,
			CornerRadius = new CornerRadius(2.0),
			Background = new SolidColorBrush(Purple),
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(0.0, 0.0, 0.0, 14.0)
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = Title.ToUpperInvariant(),
			FontSize = 26.0,
			Foreground = Brushes.White,
			FontFamily = (FontFamily)Application.Current.FindResource("DisplayFont"),
			FontWeight = (FontWeight)Application.Current.FindResource("TitleWeight")
		});
		stackPanel.Children.Add(Words("Playing with others connects your PC straight to theirs. Please read what that means.", 14.0, Color.FromRgb(201, 205, 218), new Thickness(0.0, 6.0, 0.0, 0.0)));
		StackPanel stackPanel2 = new StackPanel
		{
			Margin = new Thickness(18.0, 4.0, 18.0, 16.0)
		};
		(string, string[])[] array = Text(role, backendPort);
		for (int i = 0; i < array.Length; i++)
		{
			(string, string[]) tuple = array[i];
			string item = tuple.Item1;
			string[] item2 = tuple.Item2;
			TextBlock textBlock = Words(item, 16.5, (item == "The risks") ? Color.FromRgb(byte.MaxValue, 138, 149) : Colors.White, new Thickness(0.0, 14.0, 0.0, 2.0));
			textBlock.FontWeight = FontWeights.Bold;
			stackPanel2.Children.Add(textBlock);
			string[] array2 = item2;
			foreach (string text in array2)
			{
				stackPanel2.Children.Add(Words(text, 14.0, Color.FromRgb(207, 211, 223), new Thickness(0.0, 5.0, 0.0, 3.0)));
			}
		}
		ScrollViewer scroll = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
			Focusable = true,
			Content = stackPanel2,
			Height = Math.Clamp(SystemParameters.WorkArea.Height - 330.0, 180.0, 400.0)
		};
		AutomationProperties.SetName(scroll, "The agreement. Scroll to the end to go on.");
		stackPanel.Children.Add(new Border
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
			CornerRadius = ThemeService.WindowCorner(12.0),
			BorderThickness = new Thickness(1.0),
			BorderBrush = new SolidColorBrush(Color.FromRgb(51, 56, 78)),
			Background = new SolidColorBrush(Color.FromArgb(144, 8, 10, 18)),
			Child = scroll
		});
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 16.0, 0.0, 0.0),
			LastChildFill = true
		};
		Button element = Small(readOnly ? "Close" : "Cancel", Close);
		DockPanel.SetDock(element, Dock.Left);
		dockPanel.Children.Add(element);
		if (!readOnly)
		{
			if (role == Role.Host)
			{
				Button element2 = Small("Use Radmin VPN instead", () =>
				{
					OpenRadmin();
					Close();
				});
				DockPanel.SetDock(element2, Dock.Left);
				dockPanel.Children.Add(element2);
			}
			_agree = new HoldButton(3.0, Purple, Green)
			{
				Margin = new Thickness(12.0, 0.0, 0.0, 0.0),
				IsEnabled = false
			};
			_agree.Held += () =>
			{
				_agreed = true;
				Close();
			};
			dockPanel.Children.Add(_agree);
			scroll.ScrollChanged += (object _, ScrollChangedEventArgs _) =>
			{
				if (IsLoaded)
				{
					Look();
				}
			};
			ContentRendered += (object? _, EventArgs _) =>
			{
				Look();
			};
		}
		stackPanel.Children.Add(dockPanel);
		Content = new Border
		{
			CornerRadius = ThemeService.WindowCorner(18.0),
			Margin = new Thickness(16.0),
			Child = stackPanel,
			BorderThickness = new Thickness(1.0),
			Background = new SolidColorBrush(ThemeService.WindowColor(Color.FromArgb(250, 18, 20, 31))),
			BorderBrush = new SolidColorBrush(ThemeService.WindowEdge(Color.FromRgb(44, 48, 68))),
			Effect = new DropShadowEffect
			{
				BlurRadius = 28.0,
				ShadowDepth = 6.0,
				Opacity = 0.55
			}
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
		KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape)
			{
				Close();
			}
		};
		PadNavigation.Attach(this, null, null, Close);
		Loaded += (object _, RoutedEventArgs _) =>
		{
			scroll.Focus();
		};
		void Look()
		{
			if (!_agree.IsEnabled && !(scroll.VerticalOffset < scroll.ScrollableHeight - 6.0))
			{
				_agree.IsEnabled = true;
			}
		}
	}

	private static void OpenRadmin()
	{
		try
		{
			Process.Start(new ProcessStartInfo("https://www.radmin-vpn.com/")
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Log.Write("radmin site: " + ex.Message);
		}
	}

	private static TextBlock Words(string text, double size, Color color, Thickness margin)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = size,
			LineHeight = size * 1.5,
			Foreground = new SolidColorBrush(color),
			Margin = margin,
			TextWrapping = TextWrapping.Wrap
		};
	}

	private static Button Small(string text, Action act)
	{
		Button button = new Button();
		button.Content = text;
		button.Style = (Style)Application.Current.FindResource("GhostButton");
		button.Padding = new Thickness(16.0, 11.0, 16.0, 11.0);
		button.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		button.VerticalAlignment = VerticalAlignment.Center;
		button.Click += (object _, RoutedEventArgs _) =>
		{
			act();
		};
		return button;
	}

	public static bool Ask(Window? owner, Role role, int backendPort)
	{
		UpnpAgreementWindow upnpAgreementWindow = new UpnpAgreementWindow(owner, role, backendPort, readOnly: false);
		upnpAgreementWindow.ShowDialog();
		return upnpAgreementWindow._agreed;
	}

	public static void Read(Window? owner, Role role, int backendPort)
	{
		new UpnpAgreementWindow(owner, role, backendPort, readOnly: true).ShowDialog();
	}
}
