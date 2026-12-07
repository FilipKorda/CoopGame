using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoopGame
{
    /// <summary>
    /// A row of the "Sterowanie" tab (<see cref="MenuSettings3D"/>): what an action of the game is called and its keys
    /// on the keyboard / mouse and on the gamepad, read from the project's input actions (InputSystem.actions), so the
    /// list always shows the real bindings.
    /// </summary>
    public class MenuBindingRow : MonoBehaviour
    {
        [Tooltip("Action path in the project's input actions, e.g. Player/Jump.")]
        public string action;
        public TMP_Text label, keyText, padText;

        public void Refresh()
        {
            var a = InputSystem.actions != null ? InputSystem.actions.FindAction(action) : null;
            if (keyText != null) keyText.text = a != null ? Keys(a, "Keyboard&Mouse") : "-";
            if (padText != null) padText.text = a != null ? Keys(a, "Gamepad") : "-";
        }

        /// <summary>The first two bindings of the action in a control scheme, short names ("W/A/S/D", "LPM", "A").</summary>
        public static string Keys(InputAction a, string group)
        {
            var found = new List<string>();
            var bindings = a.bindings;
            for (int i = 0; i < bindings.Count && found.Count < 2; i++)
            {
                var b = bindings[i];
                if (b.isPartOfComposite) continue;
                string text;
                if (b.isComposite)
                {
                    // one control per part (the first), in the order of the parts: up/down/left/right -> W/S/A/D
                    var parts = new List<string>();
                    var seen = new HashSet<string>();
                    bool inGroup = false;
                    for (int j = i + 1; j < bindings.Count && bindings[j].isPartOfComposite; j++)
                    {
                        if (!InGroup(bindings[j], group) || !seen.Add(bindings[j].name)) continue;
                        inGroup = true;
                        parts.Add(Short(bindings[j].effectivePath));
                    }
                    if (!inGroup) continue;
                    if (parts.Count == 4) parts = new List<string> { parts[0], parts[2], parts[1], parts[3] }; // W/A/S/D
                    text = string.Join("/", parts);
                }
                else
                {
                    if (!InGroup(b, group)) continue;
                    text = Short(b.effectivePath);
                }
                if (!found.Contains(text)) found.Add(text);
            }
            return found.Count > 0 ? string.Join(", ", found) : "-";
        }

        static bool InGroup(InputBinding b, string group) =>
            !string.IsNullOrEmpty(b.groups) && System.Array.IndexOf(b.groups.Split(';'), group) >= 0;

        // Short key names; "@input.x" = a String Table UI key (names that differ between languages).
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["Left Button"] = "@input.lmb", ["Right Button"] = "@input.rmb", ["Middle Button"] = "@input.mmb", ["Delta"] = "@input.mouse",
            ["Space"] = "@input.space", ["Left Shift"] = "L-Shift", ["Right Shift"] = "@input.rshift", ["Left Ctrl"] = "L-Ctrl",
            ["Enter"] = "Enter", ["Escape"] = "Esc", ["Tab"] = "Tab",
            ["Up Arrow"] = "↑", ["Down Arrow"] = "↓", ["Left Arrow"] = "←", ["Right Arrow"] = "→",
            ["Button South"] = "A", ["Button East"] = "B", ["Button West"] = "X", ["Button North"] = "Y",
            ["Left Stick"] = "@input.lstick", ["Right Stick"] = "@input.rstick", ["Left Stick Press"] = "L3", ["Right Stick Press"] = "R3",
            ["Left Shoulder"] = "LB", ["Right Shoulder"] = "RB", ["Left Trigger"] = "LT", ["Right Trigger"] = "RT",
            ["Start"] = "Start", ["Select"] = "Select",
            ["D-Pad/Up"] = "@input.dup", ["D-Pad/Down"] = "@input.ddown", ["D-Pad/Left"] = "@input.dleft", ["D-Pad/Right"] = "@input.dright",
        };

        static string Short(string path)
        {
            string s = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            if (!Names.TryGetValue(s, out var n)) return s;
            return n.StartsWith("@") ? L10n.Get(n.Substring(1)) : n; // "@key" = String Table UI key
        }
    }
}
