using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using ReTilted.Launcher.Services;

namespace ReTilted.Launcher;

public partial class CrosshairWindow : Window, IComponentConnector
{
	private struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private struct POINT
	{
		public int X;

		public int Y;
	}

	private const int GWL_EXSTYLE = -20;

	private const int WS_EX_TRANSPARENT = 32;

	private const int WS_EX_LAYERED = 524288;

	[DllImport("user32.dll")]
	private static extern int GetWindowLong(nint hwnd, int index);

	[DllImport("user32.dll")]
	private static extern int SetWindowLong(nint hwnd, int index, int value);

	[DllImport("user32.dll")]
	private static extern bool GetClientRect(nint hwnd, out RECT rect);

	[DllImport("user32.dll")]
	private static extern bool ClientToScreen(nint hwnd, ref POINT point);

	public CrosshairWindow()
	{
		InitializeComponent();
		SourceInitialized += (object? _, EventArgs _) =>
		{
			MakeClickThrough();
		};
	}

	private void MakeClickThrough()
	{
		try
		{
			nint handle = new WindowInteropHelper(this).Handle;
			SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x20 | 0x80000);
		}
		catch
		{
		}
	}

	public void Apply(string color, int length, int gap, bool dot, nint gameWindow = 0)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(ThemeService.Parse(color, Color.FromRgb(75, 227, 138)));
		solidColorBrush.Freeze();
		length = Math.Clamp(length, 4, 40);
		gap = Math.Clamp(gap, 1, 20);
		double num = Width / 2.0;
		double num2 = Height / 2.0;
		Rectangle[] array = new Rectangle[4] { ArmTop, ArmBottom, ArmLeft, ArmRight };
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Fill = solidColorBrush;
		}
		Dot.Fill = solidColorBrush;
		Dot.Visibility = ((!dot) ? Visibility.Collapsed : Visibility.Visible);
		Ellipse dot2 = Dot;
		double width = (Dot.Height = (dot ? 2 : 0));
		dot2.Width = width;
		ArmTop.Width = 2.0;
		ArmTop.Height = length;
		Canvas.SetLeft(ArmTop, num - 1.0);
		Canvas.SetTop(ArmTop, num2 - (double)gap - (double)length);
		ArmBottom.Width = 2.0;
		ArmBottom.Height = length;
		Canvas.SetLeft(ArmBottom, num - 1.0);
		Canvas.SetTop(ArmBottom, num2 + (double)gap);
		ArmLeft.Width = length;
		ArmLeft.Height = 2.0;
		Canvas.SetLeft(ArmLeft, num - (double)gap - (double)length);
		Canvas.SetTop(ArmLeft, num2 - 1.0);
		ArmRight.Width = length;
		ArmRight.Height = 2.0;
		Canvas.SetLeft(ArmRight, num + (double)gap);
		Canvas.SetTop(ArmRight, num2 - 1.0);
		Canvas.SetLeft(Dot, num - 1.0);
		Canvas.SetTop(Dot, num2 - 1.0);
		if (gameWindow != IntPtr.Zero && GetClientRect(gameWindow, out var rect) && rect.Right > 0 && rect.Bottom > 0)
		{
			POINT point = default;
			ClientToScreen(gameWindow, ref point);
			Point point2 = (PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity).Transform(new Point((double)point.X + (double)rect.Right / 2.0, (double)point.Y + (double)rect.Bottom / 2.0));
			Left = point2.X - Width / 2.0;
			Top = point2.Y - Height / 2.0;
		}
		else
		{
			Left = (SystemParameters.PrimaryScreenWidth - Width) / 2.0;
			Top = (SystemParameters.PrimaryScreenHeight - Height) / 2.0;
		}
	}
}
