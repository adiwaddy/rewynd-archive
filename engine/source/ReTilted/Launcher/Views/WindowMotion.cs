using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher.Views;

internal static class WindowMotion
{
	public static bool Still
	{
		get
		{
			try
			{
				return Settings.Load().ReducedMotion;
			}
			catch
			{
				return false;
			}
		}
	}

	private static CubicEase Out => new CubicEase
	{
		EasingMode = EasingMode.EaseOut
	};

	private static TimeSpan Ms(double ms)
	{
		return TimeSpan.FromMilliseconds(ms);
	}

	public static FrameworkElement Wordmark(double height, Color accent, bool still)
	{
		BitmapImage bitmapImage = new BitmapImage(new Uri("pack://application:,,,/Assets/wordmark.png"));
		double width = height * (double)bitmapImage.PixelWidth / (double)bitmapImage.PixelHeight;
		Grid grid = new Grid
		{
			Width = width,
			Height = height
		};
		Image image = new Image
		{
			Source = bitmapImage,
			Stretch = Stretch.Uniform
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		grid.Children.Add(image);
		if (still)
		{
			return grid;
		}
		Color color = Color.FromArgb(0, accent.R, accent.G, accent.B);
		TranslateTransform translateTransform = new TranslateTransform(-1.2, 0.0);
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.35),
			EndPoint = new Point(1.0, 0.65),
			RelativeTransform = translateTransform
		};
		linearGradientBrush.GradientStops.Add(new GradientStop(color, 0.32));
		linearGradientBrush.GradientStops.Add(new GradientStop(accent, 0.5));
		linearGradientBrush.GradientStops.Add(new GradientStop(color, 0.68));
		grid.Children.Add(new Rectangle
		{
			Fill = linearGradientBrush,
			OpacityMask = new ImageBrush(bitmapImage)
			{
				Stretch = Stretch.Uniform
			}
		});
		DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
		{
			RepeatBehavior = RepeatBehavior.Forever,
			Duration = Ms(4200.0),
			BeginTime = Ms(350.0)
		};
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(-1.2, KeyTime.FromTimeSpan(TimeSpan.Zero)));
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(1.2, KeyTime.FromTimeSpan(Ms(1300.0)), new SineEase
		{
			EasingMode = EasingMode.EaseInOut
		}));
		translateTransform.BeginAnimation(TranslateTransform.XProperty, doubleAnimationUsingKeyFrames);
		return grid;
	}

	public static Grid Card(Border card)
	{
		return new Grid
		{
			Margin = new Thickness(24.0),
			RenderTransformOrigin = new Point(0.5, 0.5),
			Children = 
			{
				(UIElement)new Border
				{
					CornerRadius = card.CornerRadius,
					Background = card.Background,
					Effect = new DropShadowEffect
					{
						BlurRadius = 34.0,
						ShadowDepth = 6.0,
						Opacity = 0.6
					}
				},
				(UIElement)card
			}
		};
	}

	public static void Arrive(FrameworkElement whole, IEnumerable<UIElement> rows, bool still)
	{
		if (still)
		{
			return;
		}
		ScaleTransform scaleTransform = new ScaleTransform(0.94, 0.94);
		TranslateTransform translateTransform = new TranslateTransform(0.0, 18.0);
		whole.RenderTransform = new TransformGroup
		{
			Children = 
			{
				(Transform)scaleTransform,
				(Transform)translateTransform
			}
		};
		whole.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, Ms(200.0)));
		DoubleAnimation animation = new DoubleAnimation(0.94, 1.0, Ms(420.0))
		{
			EasingFunction = new BackEase
			{
				EasingMode = EasingMode.EaseOut,
				Amplitude = 0.35
			}
		};
		scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
		scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
		translateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18.0, 0.0, Ms(380.0))
		{
			EasingFunction = Out
		});
		double num = 90.0;
		foreach (UIElement row in rows)
		{
			TranslateTransform translateTransform2 = (TranslateTransform)(row.RenderTransform = new TranslateTransform(0.0, 12.0));
			row.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, Ms(260.0))
			{
				BeginTime = Ms(num)
			});
			translateTransform2.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12.0, 0.0, Ms(340.0))
			{
				BeginTime = Ms(num),
				EasingFunction = Out
			});
			row.Opacity = 0.0;
			num += 55.0;
		}
	}

	public static void Leave(Window window, bool still)
	{
		if (window.Tag as string == "leaving")
		{
			return;
		}
		window.Tag = "leaving";
		if (still || !(window.Content is FrameworkElement frameworkElement))
		{
			window.Close();
			return;
		}
		frameworkElement.IsHitTestVisible = false;
		DoubleAnimation doubleAnimation = new DoubleAnimation(0.0, Ms(130.0));
		doubleAnimation.Completed += (object? _, EventArgs _) =>
		{
			window.Close();
		};
		ScaleTransform scaleTransform = new ScaleTransform(1.0, 1.0);
		frameworkElement.RenderTransformOrigin = new Point(0.5, 0.5);
		frameworkElement.RenderTransform = scaleTransform;
		scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, Ms(130.0)));
		scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, Ms(130.0)));
		frameworkElement.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
	}

	public static Button Button(string text, Color back, Color fore, Thickness padding, double corner = 11.0)
	{
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border))
		{
			Name = "Bd"
		};
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, ThemeService.WindowCorner(corner));
		frameworkElementFactory.SetValue(Border.PaddingProperty, padding);
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new SolidColorBrush(back));
		frameworkElementFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1.5));
		frameworkElementFactory.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory2.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		frameworkElementFactory2.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory.AppendChild(frameworkElementFactory2);
		controlTemplate.VisualTree = frameworkElementFactory;
		Trigger trigger = new Trigger
		{
			Property = UIElement.IsKeyboardFocusedProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(112, byte.MaxValue, byte.MaxValue, byte.MaxValue)), "Bd"));
		controlTemplate.Triggers.Add(trigger);
		Color color = Color.FromRgb((byte)(back.R + (255 - back.R) / 5), (byte)(back.G + (255 - back.G) / 5), (byte)(back.B + (255 - back.B) / 5));
		Trigger trigger2 = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		trigger2.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(color), "Bd"));
		controlTemplate.Triggers.Add(trigger2);
		ScaleTransform scale = new ScaleTransform(1.0, 1.0);
		Button button = new Button
		{
			Content = new TextBlock
			{
				Text = text,
				Foreground = new SolidColorBrush(fore)
			},
			Template = controlTemplate,
			FontWeight = FontWeights.Bold,
			FontSize = 13.5,
			Cursor = Cursors.Hand,
			FocusVisualStyle = null,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = scale
		};
		if (Still)
		{
			return button;
		}
		button.MouseEnter += (object _, MouseEventArgs _) =>
		{
			To(1.035, 140.0);
		};
		button.MouseLeave += (object _, MouseEventArgs _) =>
		{
			To(1.0, 160.0);
		};
		button.PreviewMouseLeftButtonDown += (object _, MouseButtonEventArgs _) =>
		{
			To(0.965, 70.0);
		};
		button.PreviewMouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			To(button.IsMouseOver ? 1.035 : 1.0, 120.0);
		};
		return button;
		void To(double size, double ms)
		{
			DoubleAnimation animation = new DoubleAnimation(size, Ms(ms))
			{
				EasingFunction = Out
			};
			scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
		}
	}
}
