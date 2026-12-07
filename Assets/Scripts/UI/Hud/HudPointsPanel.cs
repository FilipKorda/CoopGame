using TMPro;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Top-right "PUNKTY PRZYGODY" panel: the team's shared bolts (<see cref="PickupSystem.TeamBolts"/>, the points
    /// the game collects and spends). The number counts up to a new value and the cube pops when points come in.
    /// </summary>
    public class HudPointsPanel : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] TextMeshProUGUI value;
        [SerializeField] RectTransform cube;
        [SerializeField] float countSpeed = 6f;
        [SerializeField] float popTime = 0.35f;

        float shown;
        int target;
        bool hasValue;
        float popUntil;

        void LateUpdate()
        {
            var pickups = PickupSystem.Instance;
            bool visible = pickups != null && pickups.IsSpawned;
            if (group != null) group.alpha = visible ? 1f : 0f;
            if (!visible)
            {
                hasValue = false;
                return;
            }

            int total = pickups.TeamBolts;
            if (!hasValue)
            {
                hasValue = true;
                shown = target = total;
            }
            else if (total != target)
            {
                if (total > target) popUntil = Time.unscaledTime + popTime;
                target = total;
            }

            // Count towards the target, quickly for big jumps.
            float step = Mathf.Max(1f, Mathf.Abs(target - shown) * countSpeed) * Time.unscaledDeltaTime;
            shown = Mathf.MoveTowards(shown, target, step);
            HudText.Set(value, Format(Mathf.RoundToInt(shown)));

            if (cube != null)
            {
                float t = Mathf.Clamp01((popUntil - Time.unscaledTime) / popTime);
                cube.localScale = Vector3.one * (1f + 0.25f * t);
                cube.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 3f) * 8f * t);
            }
        }

        /// <summary>Thousands split by a space: 2600 -> "2 600".</summary>
        static string Format(int n)
        {
            string s = Mathf.Abs(n).ToString();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && (s.Length - i) % 3 == 0) sb.Append(' ');
                sb.Append(s[i]);
            }
            return (n < 0 ? "-" : "") + sb;
        }
    }
}
