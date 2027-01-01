using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace ReTilted.Launcher.Services;

public static class PadNavigation
{
	private sealed class Outline : Adorner
	{
		public Outline(UIElement target)
			: base(target)
		{
		}

		protected override void OnRender(DrawingContext dc)
		{
			Size renderSize = AdornedElement.RenderSize;
			dc.DrawRoundedRectangle(null, new Pen(Brushes.DeepSkyBlue, 3.0), new Rect(1.0, 1.0, Math.Max(0.0, renderSize.Width - 2.0), Math.Max(0.0, renderSize.Height - 2.0)), 7.0, 7.0);
		}
	}

	public static bool Resting { get; set; }

	private static void Activate(FrameworkElement focus)
	{
		if (focus.IsEnabled)
		{
			if (focus is ComboBox comboBox)
			{
				comboBox.SelectedIndex = (comboBox.SelectedIndex + 1) % Math.Max(1, comboBox.Items.Count);
			}
			else if (focus is RadioButton radioButton)
			{
				radioButton.IsChecked = true;
			}
			else if (focus is ToggleButton owner)
			{
				((IToggleProvider)new ToggleButtonAutomationPeer(owner)).Toggle();
			}
			else if (focus is Button owner2)
			{
				((IInvokeProvider)new ButtonAutomationPeer(owner2)).Invoke();
			}
			else if ((focus is Border || focus is Panel || focus is TextBlock) ? true : false)
			{
				focus.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
				{
					RoutedEvent = UIElement.MouseLeftButtonUpEvent
				});
			}
		}
	}

	private static ScrollViewer? Scroller(Window window)
	{
		DependencyObject dependencyObject = Keyboard.FocusedElement as DependencyObject;
		while (dependencyObject is Visual)
		{
			if (dependencyObject is ScrollViewer { ScrollableHeight: >0.0 } scrollViewer)
			{
				return scrollViewer;
			}
			dependencyObject = VisualTreeHelper.GetParent(dependencyObject);
		}
		ScrollViewer best = null;
		Look(window);
		return best;
		void Look(DependencyObject root)
		{
			for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
			{
				DependencyObject child = VisualTreeHelper.GetChild(root, i);
				if (!(child is UIElement { IsVisible: false }))
				{
					if (child is ScrollViewer { ScrollableHeight: >0.0 } scrollViewer2 && (best == null || scrollViewer2.ActualHeight * scrollViewer2.ActualWidth > best.ActualHeight * best.ActualWidth))
					{
						best = scrollViewer2;
					}
					Look(child);
				}
			}
		}
	}

	public static void Attach(Window window, Func<FrameworkElement?>? start = null, Action<int>? page = null, Action? back = null, Action? play = null)
	{
		DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Input)
		{
			Interval = TimeSpan.FromMilliseconds(33L)
		};
		Outline marker = null;
		AdornerLayer layer = null;
		bool armed = false;
		Controllers.Command last = Controllers.Command.None;
		long repeat = 0L;
		timer.Tick += (object? _, EventArgs _) =>
		{
			if (!window.IsActive || !window.IsEnabled)
			{
				return;
			}
			Controllers.Command command;
			try
			{
				command = Controllers.Read();
			}
			catch (Exception ex) when ((ex is DllNotFoundException || ex is EntryPointNotFoundException) ? true : false)
			{
				timer.Stop();
				Log.Write("Controller input unavailable " + ex.Message);
				return;
			}
			if (Resting)
			{
				armed = false;
				return;
			}
			double num = Controllers.Scroll();
			if (num != 0.0)
			{
				ScrollViewer scrollViewer = Scroller(window);
				scrollViewer?.ScrollToVerticalOffset(scrollViewer.VerticalOffset - num * 34.0);
			}
			if (command == Controllers.Command.None)
			{
				armed = true;
				last = Controllers.Command.None;
				return;
			}
			if (!armed)
			{
				return;
			}
			long tickCount = Environment.TickCount64;
			bool flag = command == last;
			if (flag)
			{
				bool flag2 = tickCount < repeat;
				if (!flag2)
				{
					bool flag3 = (uint)(command - 5) <= 4u;
					flag2 = flag3;
				}
				flag = flag2;
			}
			if (flag)
			{
				return;
			}
			repeat = tickCount + ((command == last) ? 115 : 360);
			last = command;
			FrameworkElement frameworkElement = Keyboard.FocusedElement as FrameworkElement;
			if (frameworkElement != null)
			{
				Window window2 = Window.GetWindow(frameworkElement);
				if (window2 != null && window2 != window)
				{
					return;
				}
			}
			if (command == Controllers.Command.Start)
			{
				play?.Invoke();
				return;
			}
			if (command == Controllers.Command.Back)
			{
				if (frameworkElement is ComboBox { IsDropDownOpen: not false } comboBox)
				{
					comboBox.IsDropDownOpen = false;
				}
				else
				{
					if (frameworkElement != null)
					{
						PresentationSource presentationSource = PresentationSource.FromVisual(frameworkElement);
						if (presentationSource != null)
						{
							KeyEventArgs e = new KeyEventArgs(Keyboard.PrimaryDevice, presentationSource, Environment.TickCount, Key.Escape)
							{
								RoutedEvent = Keyboard.PreviewKeyDownEvent
							};
							frameworkElement.RaiseEvent(e);
							if (!e.Handled)
							{
								back?.Invoke();
							}
							goto IL_0421;
						}
					}
					back?.Invoke();
				}
			}
			else
			{
				flag = (uint)(command - 7) <= 1u;
				if (flag && page != null)
				{
					page((command == Controllers.Command.Next) ? 1 : (-1));
				}
				else if (frameworkElement == null || !frameworkElement.IsVisible || !frameworkElement.IsEnabled || frameworkElement is Window)
				{
					Func<FrameworkElement?>? func = start;
					if (func == null || func()?.Focus() != true)
					{
						window.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
					}
				}
				else if (command == Controllers.Command.Select)
				{
					Activate(frameworkElement);
				}
				else
				{
					flag = ((command == Controllers.Command.Up || command == Controllers.Command.Left || command == Controllers.Command.Previous) ? true : false);
					int num2 = ((!flag) ? 1 : (-1));
					flag = (uint)(command - 3) <= 1u;
					if (flag && frameworkElement is Slider slider)
					{
						slider.Value = Math.Clamp(slider.Value + (double)num2 * (slider.IsSnapToTickEnabled ? slider.TickFrequency : slider.SmallChange), slider.Minimum, slider.Maximum);
					}
					else
					{
						flag = (uint)(command - 3) <= 1u;
						if (flag && frameworkElement is ComboBox comboBox2 && comboBox2.Items.Count > 0)
						{
							comboBox2.SelectedIndex = (Math.Max(0, comboBox2.SelectedIndex) + num2 + comboBox2.Items.Count) % comboBox2.Items.Count;
						}
						else if (!frameworkElement.MoveFocus(new TraversalRequest(command switch
						{
							Controllers.Command.Left => FocusNavigationDirection.Left, 
							Controllers.Command.Right => FocusNavigationDirection.Right, 
							Controllers.Command.Up => FocusNavigationDirection.Up, 
							Controllers.Command.Down => FocusNavigationDirection.Down, 
							Controllers.Command.Previous => FocusNavigationDirection.Previous, 
							_ => FocusNavigationDirection.Next, 
						})))
						{
							frameworkElement.MoveFocus(new TraversalRequest((num2 < 0) ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next));
						}
					}
				}
			}
			goto IL_0421;
			IL_0421:
			window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Highlight));
		};
		window.PreviewMouseDown += (object _, MouseButtonEventArgs _) =>
		{
			Clear();
		};
		window.Activated += (object? _, EventArgs _) =>
		{
			armed = false;
			timer.Start();
		};
		window.Deactivated += (object? _, EventArgs _) =>
		{
			timer.Stop();
			Clear();
		};
		window.Closed += (object? _, EventArgs _) =>
		{
			timer.Stop();
			Clear();
		};
		void Clear()
		{
			if (marker != null)
			{
				layer?.Remove(marker);
			}
			marker = null;
		}
		void Highlight()
		{
			Clear();
			if (window.IsActive && Keyboard.FocusedElement is FrameworkElement { IsVisible: not false } frameworkElement)
			{
				frameworkElement.BringIntoView();
				layer = AdornerLayer.GetAdornerLayer(frameworkElement);
				marker = new Outline(frameworkElement)
				{
					IsHitTestVisible = false
				};
				layer?.Add(marker);
			}
		}
	}
}
