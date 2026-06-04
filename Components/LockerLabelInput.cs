using UnityEngine;

namespace LockerLabel.Components;

internal static class LockerLabelInput
{
    internal static bool IsRenameModifierPressed()
    {
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    }
}
