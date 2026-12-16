using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Aiming HUD for the local player: a crosshair while aiming and a lock marker over every locked target (more are
    /// made as needed for multi-lock weapons). Both are <see cref="ReticleGraphic"/>s made at start next to the old
    /// text placeholders (which stay in the prefab, hidden, as anchors). On something the wrench beam can grab the
    /// marker is the beam's sigil in the beam's two colours (see GrabBeamFx); on enemies it is red brackets.
    /// Weapon-agnostic, it only reads <see cref="PlayerTargeting"/>.
    /// </summary>
    public class TargetingHUD : MonoBehaviour
    {
        [Tooltip("Old text crosshair: hidden, its place in the HUD is where the new one goes.")]
        [SerializeField] TextMeshProUGUI crosshair;
        [Tooltip("Old text lock marker: hidden, new markers go next to it.")]
        [SerializeField] TextMeshProUGUI lockMarker;

        [Header("Colours (grab: the same two as the beam)")]
        [SerializeField] Color reticleIdle = new Color(1f, 1f, 1f, 0.92f);
        [SerializeField] Color grabColorA = new Color(0.45f, 0.95f, 1f, 1f);
        [SerializeField] Color grabColorB = new Color(0.72f, 0.42f, 1f, 1f);
        [SerializeField] Color enemyLockColor = new Color(1f, 0.35f, 0.25f, 1f);

        [Header("Markers")]
        [Tooltip("Marker radius from the target's size on screen (canvas units), clamped to this range.")]
        [SerializeField] Vector2 markerRadiusRange = new Vector2(18f, 44f);
        [Tooltip("Seconds for a new lock to snap in.")]
        [SerializeField] float lockSnapTime = 0.22f;
        [Tooltip("Seconds for the ping ring after a new lock.")]
        [SerializeField] float lockPingTime = 0.5f;

        class Marker
        {
            public ReticleGraphic graphic;
            public Targetable target;
            public float lockedAt;
            public float latched;
        }

        readonly List<Marker> markers = new();
        ReticleGraphic cross;
        RectTransform markerParent;
        Canvas canvas;
        float overGrab, overEnemy, crossFade;

        void Awake()
        {
            canvas = GetComponentInParent<Canvas>();
            if (crosshair != null) crosshair.enabled = false;
            if (lockMarker != null) lockMarker.enabled = false;

            var crossParent = crosshair != null ? (RectTransform)crosshair.transform.parent : (RectTransform)transform;
            markerParent = lockMarker != null ? (RectTransform)lockMarker.transform.parent : (RectTransform)transform;
            cross = MakeGraphic("Reticle Crosshair", crossParent, ReticleGraphic.Kind.Crosshair);
            if (crosshair != null) cross.rectTransform.anchoredPosition = crosshair.rectTransform.anchoredPosition;
            cross.rectTransform.SetSiblingIndex(crosshair != null ? crosshair.transform.GetSiblingIndex() + 1 : crossParent.childCount - 1);
        }

        ReticleGraphic MakeGraphic(string name, RectTransform parent, ReticleGraphic.Kind kind)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(ReticleGraphic));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(64f, 64f);
            var g = go.GetComponent<ReticleGraphic>();
            g.kind = kind;
            g.colorA = grabColorA;
            g.colorB = grabColorB;
            g.idleColor = reticleIdle;
            g.enemyColor = enemyLockColor;
            g.color = new Color(1f, 1f, 1f, 0f);
            return g;
        }

        void LateUpdate()
        {
            var targeting = PlayerTargeting.Local;
            bool aiming = targeting != null && targeting.IsAiming;
            Targetable latest = aiming ? targeting.CurrentTarget : null;
            float dt = Time.unscaledDeltaTime;
            float ease = 1f - Mathf.Exp(-14f * dt);

            // Crosshair: fades in with aim, eases between idle / grabbable / enemy.
            bool latestGrabbable = latest != null && latest.Graspable != null;
            overGrab = Mathf.Lerp(overGrab, latestGrabbable ? 1f : 0f, ease);
            overEnemy = Mathf.Lerp(overEnemy, latest != null && !latestGrabbable ? 1f : 0f, ease);
            crossFade = Mathf.MoveTowards(crossFade, aiming ? 1f : 0f, dt * 8f);
            cross.enabled = crossFade > 0.001f;
            if (cross.enabled)
            {
                cross.overGrab = overGrab;
                cross.overEnemy = overEnemy;
                cross.clock = Time.unscaledTime;
                cross.color = new Color(1f, 1f, 1f, crossFade);
                cross.SetVerticesDirty();
            }

            int shown = 0;
            var cam = Camera.main;
            if (aiming && cam != null)
            {
                foreach (var target in targeting.LockedTargets)
                {
                    if (target == null) continue;
                    Vector3 screen = cam.WorldToScreenPoint(target.AimPoint);
                    if (screen.z <= 0f) continue;
                    ShowMarker(shown++, target, screen, cam, dt);
                }
            }
            for (int i = shown; i < markers.Count; i++)
            {
                markers[i].graphic.enabled = false;
                markers[i].target = null;
            }
        }

        void ShowMarker(int index, Targetable target, Vector3 screen, Camera cam, float dt)
        {
            if (index == markers.Count)
                markers.Add(new Marker { graphic = MakeGraphic("Reticle Lock " + (index + 1), markerParent, ReticleGraphic.Kind.GrabLock) });
            var m = markers[index];
            bool grabbable = target.Graspable != null;
            if (m.target != target)
            {
                m.target = target;
                m.lockedAt = Time.unscaledTime;
                m.latched = 0f;
            }

            var g = m.graphic;
            g.enabled = true;
            g.kind = grabbable ? ReticleGraphic.Kind.GrabLock : ReticleGraphic.Kind.EnemyLock;

            // Where: the canvas's own units, so it works on overlay and camera canvases alike.
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(markerParent, screen, uiCam, out Vector2 local))
                g.rectTransform.localPosition = local;

            // How big: the target's size on screen, clamped.
            float scaleFactor = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
            Vector3 edge = cam.WorldToScreenPoint(target.AimPoint + cam.transform.right * target.Radius);
            float r = Vector2.Distance(screen, edge) / scaleFactor;
            g.radius = Mathf.Clamp(r * 0.9f, markerRadiusRange.x, markerRadiusRange.y);

            float age = Time.unscaledTime - m.lockedAt;
            g.appear = Mathf.Clamp01(age / Mathf.Max(0.01f, lockSnapTime));
            g.ping = age / Mathf.Max(0.01f, lockPingTime);

            var local0 = PlayerTargeting.Local;
            bool held = grabbable && local0 != null && target.Graspable.IsHeld && target.Graspable.HolderClientId == local0.OwnerClientId;
            m.latched = Mathf.MoveTowards(m.latched, held ? 1f : 0f, dt * 5f);
            g.latched = m.latched;
            g.clock = Time.unscaledTime;
            g.color = Color.white;
            g.SetVerticesDirty();
        }
    }
}
