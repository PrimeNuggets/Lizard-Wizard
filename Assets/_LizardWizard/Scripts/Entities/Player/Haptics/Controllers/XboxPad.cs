using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XInput;

//-- Uses the default rumble from PadHaptics, the same xinput rumble that works on the legion go
//-- https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/api/UnityEngine.InputSystem.XInput.XInputController.html
[Serializable]
public class XboxPad : PadHaptics
{
    protected override bool Matches(Gamepad pad) => pad is XInputController;
}
