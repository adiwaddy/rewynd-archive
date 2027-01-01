using System.Windows;

namespace ReTilted.Launcher;

public static class SideTabs
{
	public static readonly DependencyProperty HoldsProperty = DependencyProperty.RegisterAttached("Holds", typeof(bool), typeof(SideTabs), new PropertyMetadata(false));

	public static bool GetHolds(DependencyObject tab)
	{
		return (bool)tab.GetValue(HoldsProperty);
	}

	public static void SetHolds(DependencyObject tab, bool holds)
	{
		tab.SetValue(HoldsProperty, holds);
	}
}
