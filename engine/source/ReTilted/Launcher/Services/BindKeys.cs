using System;
using System.Windows.Input;

namespace ReTilted.Launcher.Services;

internal static class BindKeys
{
	public static string? Of(MouseButton button)
	{
		return button switch
		{
			MouseButton.Right => "RightMouse", 
			MouseButton.Middle => "MiddleMouse", 
			MouseButton.XButton1 => "Mouse4", 
			MouseButton.XButton2 => "Mouse5", 
			_ => null, 
		};
	}

	public static uint Code(string name)
	{
		int result2;
		switch (name)
		{
		case "RightMouse":
			return 2u;
		case "MiddleMouse":
			return 4u;
		case "Mouse4":
			return 5u;
		case "Mouse5":
			return 6u;
		default:
			{
				if (Enum.TryParse<Key>(name, out var result))
				{
					int num = KeyInterop.VirtualKeyFromKey(result);
					if (num > 0 && num < 256)
					{
						result2 = num;
						goto IL_0067;
					}
				}
				result2 = 0;
				goto IL_0067;
			}
			IL_0067:
			return (uint)result2;
		}
	}

	public static string Label(string name)
	{
		switch (name)
		{
		default:
			if (name.Length != 2 || name[0] != 'D' || !char.IsDigit(name[1]))
			{
				break;
			}
			return name.Substring(1);
		case "RightMouse":
			return "Right mouse";
		case "MiddleMouse":
			return "Middle mouse";
		case "Mouse4":
			return "Mouse 4";
		case "Mouse5":
			return "Mouse 5";
		case "LeftShift":
			return "L Shift";
		case "RightShift":
			return "R Shift";
		case "LeftCtrl":
			return "L Ctrl";
		case "RightCtrl":
			return "R Ctrl";
		case "LeftAlt":
			return "L Alt";
		case "RightAlt":
			return "R Alt";
		case "CapsLock":
		case "Capital":
			return "Caps Lock";
		case "OemTilde":
			return "`";
		case "OemPlus":
			return "=";
		case "OemMinus":
			return "-";
		case "Return":
			return "Enter";
		case null:
			break;
		}
		return name;
	}
}
