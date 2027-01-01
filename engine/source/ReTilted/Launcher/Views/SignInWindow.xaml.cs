using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher.Views;

public partial class SignInWindow : Window, IComponentConnector
{
	private static readonly (string File, string Name, string Eyebrow)[] ArtShow = new (string, string, string)[12]
	{
		("hero-s10.jpg", "SEASON X", "CHAPTER 1 · SEASON X"),
		("hero-s1.jpg", "SEASON 1", "CHAPTER 1 · SEASON 1"),
		("hero-s2.jpg", "SEASON 2", "CHAPTER 1 · SEASON 2"),
		("hero-s3.jpg", "SEASON 3", "CHAPTER 1 · SEASON 3"),
		("hero-s4.jpg", "SEASON 4", "CHAPTER 1 · SEASON 4"),
		("hero-s5.jpg", "SEASON 5", "CHAPTER 1 · SEASON 5"),
		("hero-s6.jpg", "SEASON 6", "CHAPTER 1 · SEASON 6"),
		("hero-s7.jpg", "SEASON 7", "CHAPTER 1 · SEASON 7"),
		("hero-s8.jpg", "SEASON 8", "CHAPTER 1 · SEASON 8"),
		("hero-s9.jpg", "SEASON 9", "CHAPTER 1 · SEASON 9"),
		("hero-s11.jpg", "CH2 SEASON 1", "CHAPTER 2 · SEASON 1"),
		("hero-s12.jpg", "CH2 SEASON 2", "CHAPTER 2 · SEASON 2")
	};

	private static readonly TimeSpan Slide = TimeSpan.FromSeconds(7L);

	private static readonly TimeSpan Fade = TimeSpan.FromSeconds(1.4);

	private readonly Random _rng = new Random();

	private readonly List<BitmapImage> _art = new List<BitmapImage>();

	private DispatcherTimer? _artTimer;

	private int _artIndex;

	private bool _artStarted;

	private readonly Settings _settings;

	private bool _createMode;

	private bool _chooseLocalName;

	private IReadOnlyList<RandomPack> _packs = Array.Empty<RandomPack>();

	private RandomPack? _selectedPack;

	private CancellationTokenSource? _oauth;

	private readonly List<Border> _packCards = new List<Border>();

	private bool NeedsLink
	{
		get
		{
			if (AccountService.OnlineVerified)
			{
				return !AccountService.AccountVerified;
			}
			return false;
		}
	}

	private void StartArtShow()
	{
		if (_artStarted)
		{
			return;
		}
		_artStarted = true;
		(string, string, string)[] artShow = ArtShow;
		for (int i = 0; i < artShow.Length; i++)
		{
			string item = artShow[i].Item1;
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.UriSource = new Uri("pack://application:,,,/Assets/" + item);
			bitmapImage.DecodePixelWidth = 1600;
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			_art.Add(bitmapImage);
		}
		for (int j = 0; j < ArtShow.Length; j++)
		{
			Border element = new Border
			{
				Width = 8.0,
				Height = 4.0,
				CornerRadius = new CornerRadius(2.0),
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
				Background = new SolidColorBrush(Color.FromArgb(85, byte.MaxValue, byte.MaxValue, byte.MaxValue))
			};
			ArtDots.Children.Add(element);
		}
		ShowArt(0, first: true);
		if (!_settings.ReducedMotion)
		{
			_artTimer = new DispatcherTimer
			{
				Interval = Slide
			};
			_artTimer.Tick += (object? _, EventArgs _) =>
			{
				ShowArt((_artIndex + 1) % ArtShow.Length, first: false);
			};
			_artTimer.Start();
			StartEmbers();
			StartSweep();
			Closed += (object? _, EventArgs _) =>
			{
				_artTimer?.Stop();
			};
		}
	}

	private void ShowArt(int index, bool first)
	{
		_artIndex = index;
		(string, string, string) tuple = ArtShow[index];
		string name = tuple.Item2;
		string eyebrow = tuple.Item3;
		bool reducedMotion = _settings.ReducedMotion;
		if (first)
		{
			ArtFront.Source = _art[index];
			KenBurns(ArtFront);
		}
		else
		{
			ArtBack.Source = _art[index];
			KenBurns(ArtBack);
			DoubleAnimation doubleAnimation = new DoubleAnimation(0.0, 1.0, Fade)
			{
				EasingFunction = new SineEase()
			};
			doubleAnimation.Completed += (object? _, EventArgs _) =>
			{
				Image artBack = ArtBack;
				Image artFront = ArtFront;
				ArtFront = artBack;
				ArtBack = artFront;
				Panel.SetZIndex(ArtFront, 1);
				Panel.SetZIndex(ArtBack, 0);
				ArtBack.BeginAnimation(UIElement.OpacityProperty, null);
				ArtBack.Opacity = 0.0;
			};
			Panel.SetZIndex(ArtBack, 1);
			Panel.SetZIndex(ArtFront, 0);
			ArtBack.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
		}
		if (reducedMotion | first)
		{
			ArtSeasonRun.Text = name;
			ArtEyebrow.Text = eyebrow;
		}
		else
		{
			TranslateTransform lift = new TranslateTransform();
			ArtCaption.RenderTransform = lift;
			DoubleAnimation doubleAnimation2 = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(260L));
			doubleAnimation2.Completed += (object? _, EventArgs _) =>
			{
				ArtSeasonRun.Text = name;
				ArtEyebrow.Text = eyebrow;
				ArtCaption.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(420L)));
				lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14.0, 0.0, TimeSpan.FromMilliseconds(520L))
				{
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				});
			};
			ArtCaption.BeginAnimation(UIElement.OpacityProperty, doubleAnimation2);
		}
		for (int num = 0; num < ArtDots.Children.Count; num++)
		{
			Border border = (Border)ArtDots.Children[num];
			bool flag = num == index;
			border.Background = (flag ? ((Brush)FindResource("AccentBrush")) : new SolidColorBrush(Color.FromArgb(85, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
			if (reducedMotion)
			{
				border.Width = (flag ? 22 : 8);
				continue;
			}
			border.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(flag ? 22 : 8, TimeSpan.FromMilliseconds(300L))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				}
			});
		}
	}

	private void KenBurns(Image image)
	{
		ScaleTransform scaleTransform = new ScaleTransform(1.04, 1.04);
		TranslateTransform translateTransform = new TranslateTransform();
		TransformGroup transformGroup = new TransformGroup();
		transformGroup.Children.Add(scaleTransform);
		transformGroup.Children.Add(translateTransform);
		image.RenderTransform = transformGroup;
		if (!_settings.ReducedMotion)
		{
			TimeSpan timeSpan = Slide + Fade + Fade;
			bool flag = _rng.Next(2) == 0;
			DoubleAnimation animation = new DoubleAnimation(flag ? 1.04 : 1.16, flag ? 1.16 : 1.04, timeSpan);
			scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
			double num = (_rng.NextDouble() - 0.5) * 50.0;
			double num2 = (_rng.NextDouble() - 0.5) * 24.0;
			translateTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0.0 - num, num, timeSpan));
			translateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0 - num2, num2, timeSpan));
		}
	}

	private void StartEmbers()
	{
		Color color = (Color)FindResource("AccentColor");
		for (int i = 0; i < 26; i++)
		{
			double num = 2.0 + _rng.NextDouble() * 3.5;
			Ellipse ellipse = new Ellipse
			{
				Width = num,
				Height = num,
				IsHitTestVisible = false,
				Fill = new RadialGradientBrush((i % 3 == 0) ? Colors.White : color, Color.FromArgb(0, color.R, color.G, color.B)),
				Opacity = 0.0
			};
			Embers.Children.Add(ellipse);
			Ember(ellipse, firstRun: true);
		}
	}

	private void Ember(Ellipse ember, bool firstRun)
	{
		double num = Math.Max(Embers.ActualWidth, 560.0);
		double num2 = Math.Max(Embers.ActualHeight, 540.0);
		double num3 = _rng.NextDouble() * num;
		TimeSpan timeSpan = TimeSpan.FromSeconds(6.0 + _rng.NextDouble() * 7.0);
		TimeSpan value = (firstRun ? TimeSpan.FromSeconds(_rng.NextDouble() * 6.0) : TimeSpan.Zero);
		Canvas.SetLeft(ember, num3);
		DoubleAnimation doubleAnimation = new DoubleAnimation(num2 + 10.0, num2 * (0.1 + _rng.NextDouble() * 0.4), timeSpan)
		{
			BeginTime = value
		};
		DoubleAnimation animation = new DoubleAnimation(num3, num3 + (_rng.NextDouble() - 0.5) * 120.0, timeSpan)
		{
			BeginTime = value
		};
		DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
		{
			Duration = timeSpan,
			BeginTime = value
		};
		double num4 = 0.35 + _rng.NextDouble() * 0.55;
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromPercent(0.0)));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(num4, KeyTime.FromPercent(0.2)));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(num4 * 0.8, KeyTime.FromPercent(0.7)));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromPercent(1.0)));
		doubleAnimation.Completed += (object? _, EventArgs _) =>
		{
			if (IsVisible)
			{
				Ember(ember, firstRun: false);
			}
		};
		ember.BeginAnimation(Canvas.TopProperty, doubleAnimation);
		ember.BeginAnimation(Canvas.LeftProperty, animation);
		ember.BeginAnimation(UIElement.OpacityProperty, doubleAnimationUsingKeyFrames);
	}

	private void StartSweep()
	{
		DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
		{
			RepeatBehavior = RepeatBehavior.Forever,
			Duration = TimeSpan.FromSeconds(9L)
		};
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(-400.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(-400.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3L))));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(1000.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.6)), new SineEase
		{
			EasingMode = EasingMode.EaseInOut
		}));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(1000.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(9L))));
		ArtSweepShift.BeginAnimation(TranslateTransform.XProperty, doubleAnimationUsingKeyFrames);
	}

	private void OnArtStageSized(object sender, SizeChangedEventArgs e)
	{
		ArtStage.Clip = new RectangleGeometry(new Rect(0.0, 0.0, e.NewSize.Width, e.NewSize.Height), 15.0, 15.0);
	}

	public SignInWindow(Settings settings)
	{
		_settings = settings;
		InitializeComponent();
		if (ThemeService.FortniteActive)
		{
			Resources["Entry111114"] = (Resources["Entry0E0E11"] = (Resources["EntryF2141417"] = FindResource("PanelBrush")));
			Resources["Entry0B0B0E"] = FindResource("InkBrush");
			Resources["Entry17171B"] = FindResource("RaisedBrush");
			Resources["EntryFFCB48"] = FindResource("AccentBrush");
			Resources["EntryC80B0B0E"] = FindResource("GlassBrush");
		}
		PadNavigation.Attach(this);
		VersionText.Text = "v" + (typeof(SignInWindow).Assembly.GetName().Version?.ToString(3) ?? "0.1.0");
		ApplyMode();
		EmailBox.Text = AccountService.Current?.Email ?? "";
		UpdateHints();
		Loaded += (object _, RoutedEventArgs _) =>
		{
			StartArtShow();
			if (File.Exists(System.IO.Path.Combine(Paths.Data, "update-failed.txt")))
			{
				ShowError("The last update failed. Check the update log or retry from Check for updates.");
			}
			if (AccountService.AccountVerified && AccountService.NeedsStarterPack)
			{
				ShowStarter();
			}
			else if (LocalPlay.IsVisible)
			{
				LocalPlay.Focus();
			}
			else
			{
				DiscordButton.Focus();
			}
		};
	}

	private void ApplyMode()
	{
		string text = AccountService.LocalName(_settings);
		bool flag = AccountService.CanPlayLocally && _settings.FriendAddress.Length == 0 && AccountService.Current?.Id == _settings.ActiveUserId && !_createMode;
		Button localPlay = LocalPlay;
		Visibility visibility = (LocalHint.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible));
		localPlay.Visibility = visibility;
		LocalPlay.Content = ((text.Length > 0) ? ("Play locally as " + text) : "Play locally");
		StackPanel onlineFields = OnlineFields;
		StackPanel onlineSwitch = OnlineSwitch;
		Button primaryButton = PrimaryButton;
		Visibility visibility3 = (DiscordButton.Visibility = (_chooseLocalName ? Visibility.Collapsed : Visibility.Visible));
		Visibility visibility5 = (primaryButton.Visibility = visibility3);
		visibility = (onlineSwitch.Visibility = visibility5);
		onlineFields.Visibility = visibility;
		TextBlock nameLabel = NameLabel;
		visibility = (NameField.Visibility = ((!_createMode && !_chooseLocalName) ? Visibility.Collapsed : Visibility.Visible));
		nameLabel.Visibility = visibility;
		Forgot.Visibility = (_createMode ? Visibility.Collapsed : Visibility.Visible);
		PasswordHint.Text = (_createMode ? "8 characters or more" : "Your password");
		Forgot.Content = (_chooseLocalName ? "Back to sign-in" : "Forgot password?");
		PrimaryButton.Content = (_createMode ? "Create Account" : "Sign In");
		TextBlock subHead = SubHead;
		string text2;
		if (_chooseLocalName)
		{
			text2 = "Choose a player name for this PC";
		}
		else if (_createMode)
		{
			text2 = "An email and a password is all you need";
		}
		else
		{
			text2 = (flag ? "Local Play is available" : "Sign in once to unlock Local Play");
		}
		subHead.Text = text2;
		SwitchPrompt.Text = (_createMode ? "Have an account?" : "New to RewyndFN?");
		SwitchLink.Text = (_createMode ? "Sign In" : "Create Account");
		DiscordLabel.Text = (NeedsLink ? "Link Discord" : "Continue with Discord");
		if (NeedsLink)
		{
			StackPanel onlineFields2 = OnlineFields;
			StackPanel onlineSwitch2 = OnlineSwitch;
			visibility5 = (PrimaryButton.Visibility = Visibility.Collapsed);
			visibility = (onlineSwitch2.Visibility = visibility5);
			onlineFields2.Visibility = visibility;
			SubHead.Text = "Link Discord once to continue with this account";
			Forgot.Content = "Use a different account";
		}
		HideError();
	}

	private void OnToggleMode(object sender, MouseButtonEventArgs e)
	{
		_createMode = !_createMode;
		ApplyMode();
	}

	private void OnForgot(object sender, RoutedEventArgs e)
	{
		if (NeedsLink)
		{
			AccountService.SignOut();
			ApplyMode();
		}
		else if (_chooseLocalName)
		{
			_chooseLocalName = false;
			PasswordBox.Clear();
			ApplyMode();
		}
		else
		{
			ShowError("RewyndFN can't reset passwords by email. If you linked Discord, use Continue with Discord. Otherwise ask on the RewyndFN Discord.");
		}
	}

	private void OnLocalPlay(object sender, RoutedEventArgs e)
	{
		if (!_chooseLocalName && AccountService.LocalName(_settings).Length == 0)
		{
			_chooseLocalName = true;
			ApplyMode();
			NameBox.Focus();
			return;
		}
		string text = AccountService.OpenLocalPlayer(_settings, NameBox.Text);
		if (text != null)
		{
			ShowError(text);
		}
		else
		{
			ProceedToLauncher();
		}
	}

	private async void OnPublicUpdate(object sender, RoutedEventArgs e)
	{
		SetBusy(busy: true);
		try
		{
			PublicUpdate.Content = "Checking…";
			Updates service = new Updates();
			Updates.Available available = await service.CheckAsync(CancellationToken.None);
			if (!IsVisible)
			{
				return;
			}
			string text = "Installed   v" + Updates.Running.ToString(3) + "     /     Public   v" + service.Latest?.Version;
			if (available == null)
			{
				bool flag = Version.TryParse(service.Latest?.Version, out Version result) && result < Updates.Running;
				LauncherDialog.Show(this, flag ? "Local preview" : "Up to date", text + (flag ? "\n\nYou're testing a newer build than the public release." : "\n\nYou have the latest release."), null, 0);
			}
			else if (UpdateWindow.Offer(this, available.Manifest, available.Package.Size, Updates.InstallFolder != null))
			{
				await service.InstallAsync(available, new Progress<string>((string s) =>
				{
					PublicUpdate.Content = s;
				}), CancellationToken.None);
				Application.Current.Shutdown();
			}
		}
		catch (Exception ex)
		{
			LauncherDialog.Show(this, "Update failed", ex.Message, LauncherDialog.Red, 0);
		}
		finally
		{
			PublicUpdate.Content = "Check for updates";
			SetBusy(busy: false);
		}
	}

	private void UpdateHints()
	{
		EmailHint.Visibility = ((EmailBox.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
		NameHint.Visibility = ((NameBox.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
		PasswordHint.Visibility = ((PasswordBox.Password.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
	}

	private void OnFieldChanged(object sender, TextChangedEventArgs e)
	{
		UpdateHints();
	}

	private void OnPasswordChanged(object sender, RoutedEventArgs e)
	{
		UpdateHints();
	}

	private void OnNameKey(object sender, KeyEventArgs e)
	{
		if (_chooseLocalName && e.Key == Key.Return)
		{
			e.Handled = true;
			OnLocalPlay(sender, e);
		}
	}

	private void OnPasswordKey(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Return && PrimaryButton.IsEnabled)
		{
			OnPrimary(sender, e);
		}
	}

	private void ShowError(string msg)
	{
		ErrorText.Text = msg;
		ErrorText.Visibility = Visibility.Visible;
	}

	private void HideError()
	{
		ErrorText.Visibility = Visibility.Collapsed;
	}

	private async void OnPrimary(object sender, RoutedEventArgs e)
	{
		HideError();
		SetBusy(busy: true);
		string text = EmailBox.Text;
		string password = PasswordBox.Password;
		AccountService.Result result = ((!_createMode) ? (await AccountService.SignInWithEmailAsync(text, password)) : (await AccountService.CreateWithEmailAsync(text, password, NameBox.Text)));
		AccountService.Result result2 = result;
		SetBusy(busy: false);
		if (!result2.Ok)
		{
			ShowError(result2.Error ?? "Sign-in failed.");
		}
		else
		{
			AfterSignIn();
		}
	}

	private async void OnDiscord(object sender, RoutedEventArgs e)
	{
		await Provider("Discord");
	}

	private void OnCancelDiscord(object sender, RoutedEventArgs e)
	{
		_oauth?.Cancel();
	}

	private async Task Provider(string name)
	{
		HideError();
		SetBusy(busy: true);
		using CancellationTokenSource cancellation = new CancellationTokenSource();
		_oauth = cancellation;
		CancelDiscord.Visibility = Visibility.Visible;
		AccountService.Result result = ((!NeedsLink) ? (await AccountService.SignInWithProviderAsync(name, cancellation.Token)) : (await AccountService.LinkDiscordAsync(cancellation.Token)));
		AccountService.Result result2 = result;
		CancelDiscord.Visibility = Visibility.Collapsed;
		_oauth = null;
		SetBusy(busy: false);
		if (!result2.Ok)
		{
			ShowError(result2.Error ?? (name + " sign-in failed."));
		}
		else
		{
			AfterSignIn();
		}
	}

	private void SetBusy(bool busy)
	{
		StackPanel loginFields = LoginFields;
		bool isEnabled = (PublicUpdate.IsEnabled = !busy);
		loginFields.IsEnabled = isEnabled;
		PrimaryButton.IsEnabled = !busy;
		DiscordButton.IsEnabled = !busy;
	}

	private void AfterSignIn()
	{
		if (!AccountService.AccountVerified)
		{
			_createMode = (_chooseLocalName = false);
			PasswordBox.Clear();
			ApplyMode();
			return;
		}
		Account current = AccountService.Current;
		if (current != null)
		{
			if (_settings.ActiveUserId.Length == 0)
			{
				_settings.ActiveUserId = current.Id;
			}
			_settings.SelectPlayer(current);
		}
		if (AccountService.NeedsStarterPack)
		{
			ShowWelcomeThenStarter(current?.DisplayName ?? "player");
		}
		else
		{
			ProceedToLauncher();
		}
	}

	private void ShowWelcomeThenStarter(string name)
	{
		SignInPanel.Visibility = Visibility.Collapsed;
		WelcomePanel.Visibility = Visibility.Visible;
		WelcomeName.Text = "WELCOME, " + name.ToUpperInvariant();
		WelcomeAvatar.Content = new TextBlock
		{
			Text = (string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant()),
			FontSize = 52.0,
			FontFamily = (FontFamily)FindResource("DisplayFont"),
			FontWeight = (FontWeight)FindResource("TitleWeight"),
			Foreground = (Brush)FindResource("AccentBrush"),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		DoubleAnimation doubleAnimation = new DoubleAnimation(0.0, 100.0, new Duration(TimeSpan.FromSeconds(1.6)));
		doubleAnimation.Completed += (object? _, EventArgs _) =>
		{
			ShowStarter();
		};
		WelcomeBar.BeginAnimation(RangeBase.ValueProperty, doubleAnimation);
	}

	private void ShowStarter()
	{
		BuildPackCards();
		SignInPanel.Visibility = Visibility.Collapsed;
		WelcomePanel.Visibility = Visibility.Collapsed;
		StarterPanel.Visibility = Visibility.Visible;
		ShowStep(StepPick);
	}

	private void ShowStep(FrameworkElement step)
	{
		FrameworkElement[] array = new FrameworkElement[3] { StepPick, StepReady, StepDone };
		foreach (FrameworkElement obj in array)
		{
			obj.Visibility = ((obj != step) ? Visibility.Collapsed : Visibility.Visible);
		}
		step.Opacity = 0.0;
		step.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(220L)));
	}

	private static (Color hi, Color lo, Color label) RarityColors(string r)
	{
		return r switch
		{
			"legendary" => (hi: Color.FromRgb(234, 141, 35), lo: Color.FromRgb(120, 55, 29), label: Color.FromRgb(240, 160, 60)), 
			"epic" => (hi: Color.FromRgb(195, 89, byte.MaxValue), lo: Color.FromRgb(75, 36, 131), label: Color.FromRgb(199, 107, byte.MaxValue)), 
			"rare" => (hi: Color.FromRgb(73, 202, byte.MaxValue), lo: Color.FromRgb(20, 60, 151), label: Color.FromRgb(92, 200, byte.MaxValue)), 
			_ => (hi: Color.FromRgb(135, 227, 57), lo: Color.FromRgb(28, 107, 28), label: Color.FromRgb(135, 227, 57)), 
		};
	}

	private static Geometry KindIcon(string kind)
	{
		return Geometry.Parse(kind switch
		{
			"Outfit" => "M12,3 A4.5,4.5 0 1 1 11.99,3 Z M3,21 C3,16 7,13.5 12,13.5 C17,13.5 21,16 21,21 Z", 
			"Pickaxe" => "M3,19.6 L14,8.6 L15.4,10 L4.4,21 Z M8,3 C14,2.4 21.6,10 21,16 L18.6,16 C18,10.6 13.4,6 8,5.4 Z", 
			"Glider" => "M2,12 C2,6.5 6.5,3 12,3 C17.5,3 22,6.5 22,12 H2 Z M4,13 L11,21 H13 L20,13 H17.6 L12,19.4 L6.4,13 Z", 
			_ => "M7,8 V7 A5,5 0 0 1 17,7 V8 H20 V21 H4 V8 Z M9,8 H15 V7 A3,3 0 0 0 9,7 Z", 
		});
	}

	private static async Task LoadIconAsync(Image target, string url)
	{
		BitmapImage bitmapImage = await Task.Run(() => IconCache.GetAsync(url));
		if (bitmapImage != null)
		{
			target.Source = bitmapImage;
		}
	}

	private FrameworkElement ItemTile(PoolItem it, double size, bool last)
	{
		(Color hi, Color lo, Color label) tuple = RarityColors(it.r);
		Color item = tuple.hi;
		Color item2 = tuple.lo;
		Color item3 = tuple.label;
		Grid grid = new Grid();
		RadialGradientBrush background = new RadialGradientBrush(item, item2)
		{
			GradientOrigin = new Point(0.5, 0.35),
			Center = new Point(0.5, 0.4),
			RadiusX = 0.75,
			RadiusY = 0.75
		};
		grid.Children.Add(new Border
		{
			Background = background
		});
		Image image = new Image
		{
			Stretch = Stretch.UniformToFill
		};
		grid.Children.Add(image);
		LoadIconAsync(image, it.i);
		grid.Children.Add(new Border
		{
			Width = 20.0,
			Height = 20.0,
			CornerRadius = new CornerRadius(5.0),
			Margin = new Thickness(5.0),
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Bottom,
			Background = new SolidColorBrush(Color.FromArgb(153, 0, 0, 0)),
			Child = new System.Windows.Shapes.Path
			{
				Data = KindIcon(it.k),
				Width = 11.0,
				Height = 11.0,
				Stretch = Stretch.Uniform,
				Fill = Brushes.White,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		});
		double num = Math.Max(0.0, size - 4.0);
		Border element = new Border
		{
			Width = size,
			Height = size,
			CornerRadius = new CornerRadius(8.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(204, item.R, item.G, item.B)),
			BorderThickness = new Thickness(2.0),
			Child = new Border
			{
				Clip = new RectangleGeometry(new Rect(0.0, 0.0, num, num), 6.0, 6.0),
				Child = grid
			}
		};
		return new StackPanel
		{
			Width = size,
			Margin = new Thickness(0.0, 0.0, (!last) ? ((size > 110.0) ? 14 : 8) : 0, 0.0),
			Children = 
			{
				(UIElement)element,
				(UIElement)new TextBlock
				{
					Text = it.n,
					FontSize = ((size > 110.0) ? 15.0 : 13.5),
					FontWeight = FontWeights.Bold,
					Foreground = Brushes.White,
					TextWrapping = TextWrapping.Wrap,
					Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
				},
				(UIElement)new TextBlock
				{
					Text = it.Rarity + " " + it.k,
					FontSize = ((size > 110.0) ? 12.5 : 11.5),
					FontWeight = FontWeights.Bold,
					Foreground = new SolidColorBrush(item3),
					TextWrapping = TextWrapping.Wrap,
					Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
				}
			}
		};
	}

	private StackPanel Tiles(RandomPack pack, double size)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		for (int i = 0; i < pack.Items.Length; i++)
		{
			stackPanel.Children.Add(ItemTile(pack.Items[i], size, i == pack.Items.Length - 1));
		}
		return stackPanel;
	}

	private void BuildPackCards()
	{
		if (_packCards.Count > 0)
		{
			return;
		}
		_packs = StarterPool.PacksFor(AccountService.Current?.Id ?? "");
		PacksHost.Items.Clear();
		for (int i = 0; i < _packs.Count; i++)
		{
			RandomPack pack = _packs[i];
			StackPanel stackPanel = new StackPanel();
			stackPanel.Children.Add(new TextBlock
			{
				Text = pack.Name + " Pack",
				FontSize = 18.0,
				FontWeight = FontWeights.Bold,
				Foreground = Brushes.White,
				TextTrimming = TextTrimming.CharacterEllipsis
			});
			stackPanel.Children.Add(new TextBlock
			{
				Text = pack.Blurb,
				FontSize = 13.5,
				Foreground = new SolidColorBrush(Color.FromRgb(212, 212, 216)),
				TextWrapping = TextWrapping.Wrap,
				Height = 60.0,
				Margin = new Thickness(0.0, 10.0, 0.0, 6.0),
				LineHeight = 20.0
			});
			stackPanel.Children.Add(Tiles(pack, 78.0));
			Border border = new Border
			{
				Margin = new Thickness((i != 0) ? 8 : 0, 0.0, (i != _packs.Count - 1) ? 8 : 0, 0.0),
				MinHeight = 320.0,
				Padding = new Thickness(18.0, 18.0, 18.0, 16.0),
				CornerRadius = new CornerRadius(14.0),
				Background = new SolidColorBrush(Color.FromRgb(28, 28, 33)),
				BorderBrush = new SolidColorBrush(Color.FromArgb(36, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
				BorderThickness = new Thickness(1.0),
				Cursor = Cursors.Hand,
				Child = stackPanel,
				Tag = pack
			};
			border.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
			{
				SelectPack(pack);
			};
			_packCards.Add(border);
			PacksHost.Items.Add(border);
		}
	}

	private void SelectPack(RandomPack pack)
	{
		_selectedPack = pack;
		foreach (Border packCard in _packCards)
		{
			bool flag = packCard.Tag == pack;
			packCard.BorderBrush = (flag ? Brushes.White : new SolidColorBrush(Color.FromArgb(36, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
			packCard.BorderThickness = new Thickness((!flag) ? 1 : 2);
			packCard.Padding = new Thickness(flag ? 17 : 18, flag ? 17 : 18, flag ? 17 : 18, flag ? 15 : 16);
		}
		ContinueButton.IsEnabled = true;
	}

	private void OnStarterContinue(object sender, RoutedEventArgs e)
	{
		if (!(_selectedPack == null))
		{
			ReadySub.Text = "You're picking the " + _selectedPack.Name + " Pack. You only get one starter pack, so make it count.";
			ReadyTiles.Content = Tiles(_selectedPack, 118.0);
			ReadyButton.Content = "Pick " + _selectedPack.Name + " Pack";
			ShowStep(StepReady);
		}
	}

	private void OnStarterBack(object sender, RoutedEventArgs e)
	{
		ShowStep(StepPick);
	}

	private async void OnStarterConfirm(object sender, RoutedEventArgs e)
	{
		if (!(_selectedPack == null))
		{
			ReadyButton.IsEnabled = false;
			try
			{
				await AccountService.SetStarterPackAsync(_selectedPack.Key);
			}
			catch (Exception ex)
			{
				Log.Write("starter pack save failed: " + ex.Message);
			}
			ReadyButton.IsEnabled = true;
			DoneTitle.Text = _selectedPack.Name.ToUpperInvariant() + " PACK IS YOURS";
			DoneTiles.Content = Tiles(_selectedPack, 132.0);
			ShowStep(StepDone);
		}
	}

	private async void OnStarterSkip(object sender, RoutedEventArgs e)
	{
		SkipStarterButton.IsEnabled = false;
		ContinueButton.IsEnabled = false;
		try
		{
			await AccountService.SetStarterPackAsync("skipped");
		}
		catch (Exception ex)
		{
			Log.Write("starter pack skip failed: " + ex.Message);
		}
		ProceedToLauncher();
	}

	private void OnStarterDone(object sender, RoutedEventArgs e)
	{
		ProceedToLauncher();
	}

	private void OnStarterSignOut(object sender, RoutedEventArgs e)
	{
		AccountService.SignOut();
		StarterPanel.Visibility = Visibility.Collapsed;
		SignInPanel.Visibility = Visibility.Visible;
		_packCards.Clear();
		_selectedPack = null;
		ContinueButton.IsEnabled = false;
	}

	private async void ProceedToLauncher()
	{
		if (!AccountService.PlayingLocally && !AccountService.AccountVerified)
		{
			ApplyMode();
			return;
		}
		if (!(await App.PassesAccessGateAsync()))
		{
			Hide();
			return;
		}
		MainWindow mainWindow = new MainWindow(_settings);
		Application.Current.MainWindow = mainWindow;
		mainWindow.Show();
		Close();
	}

	private void OnDrag(object sender, MouseButtonEventArgs e)
	{
		if (e.ButtonState == MouseButtonState.Pressed)
		{
			DragMove();
		}
	}

	private void OnMin(object sender, RoutedEventArgs e)
	{
		WindowState = WindowState.Minimized;
	}

	private void OnClose(object sender, RoutedEventArgs e)
	{
		Application.Current.Shutdown();
	}
}
