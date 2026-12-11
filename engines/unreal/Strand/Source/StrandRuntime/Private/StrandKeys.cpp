// Strand for Unreal. MIT OR Apache-2.0. By Helix Studios.
//
// Bindings are written as in the Unity Input System (<Keyboard>/space, <Gamepad>/buttonSouth), so
// Events port between engines unchanged. This maps their control names to Unreal keys; a name
// that is not in the table is tried as an Unreal key name (<Keyboard>/SpaceBar works too).

#include "InputCoreTypes.h"
#include "StrandRuntimeInternal.h"

namespace
{
	struct FKeyName
	{
		const TCHAR* Binding;
		const TCHAR* Key;
	};

	const FKeyName KeyboardNames[] = {
		{TEXT("space"), TEXT("SpaceBar")},
		{TEXT("enter"), TEXT("Enter")},
		{TEXT("numpadenter"), TEXT("Enter")},
		{TEXT("escape"), TEXT("Escape")},
		{TEXT("tab"), TEXT("Tab")},
		{TEXT("backspace"), TEXT("BackSpace")},
		{TEXT("delete"), TEXT("Delete")},
		{TEXT("insert"), TEXT("Insert")},
		{TEXT("home"), TEXT("Home")},
		{TEXT("end"), TEXT("End")},
		{TEXT("pageup"), TEXT("PageUp")},
		{TEXT("pagedown"), TEXT("PageDown")},
		{TEXT("uparrow"), TEXT("Up")},
		{TEXT("downarrow"), TEXT("Down")},
		{TEXT("leftarrow"), TEXT("Left")},
		{TEXT("rightarrow"), TEXT("Right")},
		{TEXT("leftshift"), TEXT("LeftShift")},
		{TEXT("rightshift"), TEXT("RightShift")},
		{TEXT("leftctrl"), TEXT("LeftControl")},
		{TEXT("rightctrl"), TEXT("RightControl")},
		{TEXT("leftalt"), TEXT("LeftAlt")},
		{TEXT("rightalt"), TEXT("RightAlt")},
		{TEXT("capslock"), TEXT("CapsLock")},
		{TEXT("minus"), TEXT("Hyphen")},
		{TEXT("equals"), TEXT("Equals")},
		{TEXT("comma"), TEXT("Comma")},
		{TEXT("period"), TEXT("Period")},
		{TEXT("slash"), TEXT("Slash")},
		{TEXT("backslash"), TEXT("Backslash")},
		{TEXT("semicolon"), TEXT("Semicolon")},
		{TEXT("quote"), TEXT("Apostrophe")},
		{TEXT("leftbracket"), TEXT("LeftBracket")},
		{TEXT("rightbracket"), TEXT("RightBracket")},
		{TEXT("backquote"), TEXT("Tilde")},
		{TEXT("0"), TEXT("Zero")},
		{TEXT("1"), TEXT("One")},
		{TEXT("2"), TEXT("Two")},
		{TEXT("3"), TEXT("Three")},
		{TEXT("4"), TEXT("Four")},
		{TEXT("5"), TEXT("Five")},
		{TEXT("6"), TEXT("Six")},
		{TEXT("7"), TEXT("Seven")},
		{TEXT("8"), TEXT("Eight")},
		{TEXT("9"), TEXT("Nine")},
		{TEXT("numpad0"), TEXT("NumPadZero")},
		{TEXT("numpad1"), TEXT("NumPadOne")},
		{TEXT("numpad2"), TEXT("NumPadTwo")},
		{TEXT("numpad3"), TEXT("NumPadThree")},
		{TEXT("numpad4"), TEXT("NumPadFour")},
		{TEXT("numpad5"), TEXT("NumPadFive")},
		{TEXT("numpad6"), TEXT("NumPadSix")},
		{TEXT("numpad7"), TEXT("NumPadSeven")},
		{TEXT("numpad8"), TEXT("NumPadEight")},
		{TEXT("numpad9"), TEXT("NumPadNine")},
	};

	const FKeyName MouseNames[] = {
		{TEXT("leftbutton"), TEXT("LeftMouseButton")},
		{TEXT("rightbutton"), TEXT("RightMouseButton")},
		{TEXT("middlebutton"), TEXT("MiddleMouseButton")},
		{TEXT("backbutton"), TEXT("ThumbMouseButton")},
		{TEXT("forwardbutton"), TEXT("ThumbMouseButton2")},
	};

	const FKeyName GamepadNames[] = {
		{TEXT("buttonsouth"), TEXT("Gamepad_FaceButton_Bottom")},
		{TEXT("buttoneast"), TEXT("Gamepad_FaceButton_Right")},
		{TEXT("buttonwest"), TEXT("Gamepad_FaceButton_Left")},
		{TEXT("buttonnorth"), TEXT("Gamepad_FaceButton_Top")},
		{TEXT("leftshoulder"), TEXT("Gamepad_LeftShoulder")},
		{TEXT("rightshoulder"), TEXT("Gamepad_RightShoulder")},
		{TEXT("start"), TEXT("Gamepad_Special_Right")},
		{TEXT("select"), TEXT("Gamepad_Special_Left")},
		{TEXT("leftstickpress"), TEXT("Gamepad_LeftThumbstick")},
		{TEXT("rightstickpress"), TEXT("Gamepad_RightThumbstick")},
		{TEXT("dpad/up"), TEXT("Gamepad_DPad_Up")},
		{TEXT("dpad/down"), TEXT("Gamepad_DPad_Down")},
		{TEXT("dpad/left"), TEXT("Gamepad_DPad_Left")},
		{TEXT("dpad/right"), TEXT("Gamepad_DPad_Right")},
		{TEXT("leftx"), TEXT("Gamepad_LeftX")},
		{TEXT("lefty"), TEXT("Gamepad_LeftY")},
		{TEXT("rightx"), TEXT("Gamepad_RightX")},
		{TEXT("righty"), TEXT("Gamepad_RightY")},
		{TEXT("lefttrigger"), TEXT("Gamepad_LeftTriggerAxis")},
		{TEXT("righttrigger"), TEXT("Gamepad_RightTriggerAxis")},
	};

	template <int32 N>
	const TCHAR* FindKeyName(const FKeyName (&Table)[N], const FString& Name)
	{
		for (const FKeyName& Entry : Table)
		{
			if (Name.Equals(Entry.Binding, ESearchCase::IgnoreCase))
			{
				return Entry.Key;
			}
		}
		return nullptr;
	}
}

FKey StrandKeyOf(const FString& Device, const std::string& Name)
{
	const FString Control = StrandConvert::ToUnreal(Name);
	const TCHAR* Mapped = nullptr;
	if (Device == TEXT("Keyboard"))
	{
		Mapped = FindKeyName(KeyboardNames, Control);
		if (!Mapped && Control.Len() == 1 && FChar::IsAlpha(Control[0]))
		{
			return FKey(FName(*Control.ToUpper())); // letters: a -> A
		}
		if (!Mapped && Control.Len() >= 2 && (Control[0] == TEXT('f') || Control[0] == TEXT('F')) && Control.Mid(1).IsNumeric())
		{
			return FKey(FName(*Control.ToUpper())); // f1 -> F1
		}
	}
	else if (Device == TEXT("Mouse"))
	{
		Mapped = FindKeyName(MouseNames, Control);
	}
	else if (Device == TEXT("Gamepad"))
	{
		Mapped = FindKeyName(GamepadNames, Control);
	}
	return FKey(FName(Mapped ? Mapped : *Control));
}
