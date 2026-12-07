using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Bottom-right "ŻYCIE" panel: the local player's HP (<see cref="PlayerHealth.Local"/>) as one red cube per hit
    /// point, the counter (HP x <see cref="pointsPerCube"/>, so 10 HP read 100/100), the condition line and the cube count.
    /// A lost cube flashes white, healed cubes pop, low HP makes the cubes and the heart pulse.
    /// </summary>
    public class HudHealthPanel : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform heart;
        [SerializeField] TextMeshProUGUI counter;
        [SerializeField] RectTransform cubeRow;
        [SerializeField] VoxelIcon cubeTemplate;
        [SerializeField] TextMeshProUGUI condition;
        [SerializeField] TextMeshProUGUI cubeCount;
        [Tooltip("Counter points per hit point (10 HP -> 100/100).")]
        [SerializeField] int pointsPerCube = 10;
        [SerializeField] int maxCubes = 20;
        [SerializeField] float cubeGap = 3f;

        static readonly Color CubeFill = new Color32(0xe1, 0x2a, 0x50, 255);
        static readonly Color CubeLight = new Color32(0xff, 0x6b, 0x8a, 255);
        static readonly Color EmptyFill = new Color32(0x3a, 0x26, 0x2a, 255);
        static readonly Color PoisonFill = new Color32(0x6e, 0xc2, 0x3c, 255);

        readonly List<VoxelIcon> cubes = new();
        readonly List<float> flashUntil = new();
        readonly List<float> popUntil = new();
        PlayerHealth subscribedTo;
        int shownHp = -1;

        void Awake()
        {
            if (cubeTemplate != null) cubeTemplate.gameObject.SetActive(false);
        }

        void OnDestroy() => Subscribe(null);

        void Subscribe(PlayerHealth health)
        {
            if (subscribedTo != null) subscribedTo.HealthChanged -= OnHealthChanged;
            subscribedTo = health;
            shownHp = -1;
            if (subscribedTo != null)
            {
                subscribedTo.HealthChanged += OnHealthChanged;
                OnHealthChanged(subscribedTo.Current, subscribedTo.Max);
            }
        }

        void OnHealthChanged(int current, int max)
        {
            EnsureCubes(max);
            int perCube = CubeHp(max);
            int filledNow = Mathf.CeilToInt(current / (float)perCube);
            if (shownHp >= 0)
            {
                int filledBefore = Mathf.CeilToInt(shownHp / (float)perCube);
                for (int i = filledNow; i < filledBefore && i < cubes.Count; i++) flashUntil[i] = Time.time + 0.35f;
                for (int i = filledBefore; i < filledNow && i < cubes.Count; i++) popUntil[i] = Time.time + 0.3f;
            }
            shownHp = current;
        }

        int CubeHp(int max) => Mathf.Max(1, Mathf.CeilToInt(max / (float)maxCubes));

        void EnsureCubes(int max)
        {
            int count = Mathf.Clamp(Mathf.CeilToInt(max / (float)CubeHp(max)), 1, maxCubes);
            if (cubes.Count == count || cubeTemplate == null) return;
            foreach (var cube in cubes) if (cube != null) Destroy(cube.gameObject);
            cubes.Clear();
            flashUntil.Clear();
            popUntil.Clear();
            var area = cubeRow.rect;
            float size = Mathf.Min(area.height, (area.width - cubeGap * (count - 1)) / count);
            float total = count * size + (count - 1) * cubeGap;
            for (int i = 0; i < count; i++)
            {
                var cube = Instantiate(cubeTemplate, cubeRow);
                cube.name = "Cube " + (i + 1);
                cube.gameObject.SetActive(true);
                var rt = cube.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = new Vector2(-total * 0.5f + size * 0.5f + i * (size + cubeGap), 0f);
                cubes.Add(cube);
                flashUntil.Add(0f);
                popUntil.Add(0f);
            }
        }

        void LateUpdate()
        {
            var health = PlayerHealth.Local;
            if (health != subscribedTo) Subscribe(health);
            if (group != null) group.alpha = health != null ? 1f : 0f;
            if (health == null) return;

            int max = health.Max, current = health.Current;
            EnsureCubes(max);
            int perCube = CubeHp(max);
            int filled = Mathf.CeilToInt(current / (float)perCube);
            float ratio = max > 0 ? current / (float)max : 0f;
            bool low = current > 0 && ratio <= 0.3f;
            bool poisoned = health.IsPoisoned && current > 0;
            float pulse = low ? 0.5f + 0.5f * Mathf.Sin(Time.time * 9f) : 0f;

            for (int i = 0; i < cubes.Count; i++)
            {
                var cube = cubes[i];
                bool on = i < filled;
                Color c;
                if (Time.time < flashUntil[i]) c = Color.white;
                else if (!on) c = EmptyFill;
                else if (poisoned) c = PoisonFill;
                else c = Color.Lerp(CubeFill, CubeLight, pulse * 0.6f);
                if (cube.color != c) cube.color = c;
                float pop = Time.time < popUntil[i] ? 1f + 0.35f * ((popUntil[i] - Time.time) / 0.3f) : 1f;
                cube.rectTransform.localScale = Vector3.one * pop;
            }

            if (heart != null)
            {
                float speed = low ? 9f : 3f;
                float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * speed)), 8f);
                heart.localScale = Vector3.one * (current > 0 ? 1f + 0.08f * beat : 0.9f);
            }

            HudText.Set(counter, $"<color=#ff6b8a>{current * pointsPerCube}</color>/{max * pointsPerCube}");
            HudText.Set(cubeCount, L10n.Format("hud.health.cubes", filled, cubes.Count));

            string state;
            Color stateColor;
            if (current <= 0) { state = L10n.Get("hud.health.state.downed"); stateColor = new Color32(0xf8, 0x71, 0x71, 255); }
            else if (poisoned) { state = L10n.Get("hud.health.state.poisoned"); stateColor = new Color32(0x86, 0xef, 0xac, 255); }
            else if (ratio >= 0.7f) { state = L10n.Get("hud.health.state.stable"); stateColor = new Color32(0xd6, 0xd3, 0xd1, 255); }
            else if (ratio >= 0.4f) { state = L10n.Get("hud.health.state.weak"); stateColor = new Color32(0xfc, 0xd3, 0x4d, 255); }
            else { state = L10n.Get("hud.health.state.critical"); stateColor = new Color32(0xf8, 0x71, 0x71, 255); }
            string text = $"{L10n.Get("hud.health.condition")} <color=#{ColorUtility.ToHtmlStringRGB(stateColor)}>{state}</color>";
            if (condition.text != text) condition.text = text;
        }
    }
}
