using TMPro;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// One button of the 3D title screen: a sign made of cubes with a BoxCollider, picked by <see cref="MainMenu3D"/>
    /// (mouse ray, keys, gamepad). Hovered or focused it slides towards the camera (local -z), grows a little and lights
    /// up; clicked it dips back in. Its glow cubes (the neon frame) breathe slowly when <see cref="pulse"/> is on.
    /// The text is a TextMeshPro <see cref="label"/> (not cubes), so it can be localized.
    /// </summary>
    public class MenuButton3D : MonoBehaviour
    {
        /// <summary>New kinds go at the end (the scene stores the numbers). InviteFriend is no longer used (the party panel invites).</summary>
        public enum Kind { PlayCoop, InviteFriend, Settings, Quit, SettingsTab, Back, Ready, LeaveParty, Continue }

        public Kind kind;
        [Tooltip("The part that moves (the sign); the root keeps the collider in place.")]
        public Transform face;
        [Tooltip("Renderers lit up when hovered (solid submesh: tint, glow submesh: brightness).")]
        public Renderer[] renderers;
        public float hoverPush = 0.12f, hoverScale = 0.05f, pressDepth = 0.08f;
        [Tooltip("Glow parts breathe even when not hovered (the main button).")]
        public bool pulse;
        [Tooltip("The sign's text (TextMeshPro on a small world canvas over the face): set its text to localize the button.")]
        public TMP_Text label;

        [System.NonSerialized] public bool highlighted;
        /// <summary>False: shown dimmed (e.g. KONTYNUUJ without a save); it can still be focused and chosen (the menu explains why nothing happens).</summary>
        [System.NonSerialized] public bool interactable = true;

        Vector3 restPos, restScale;
        float hover, press, dim;
        MaterialPropertyBlock block;
        float[][] baseBoost;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BoostId = Shader.PropertyToID("_EmissionBoost");
        static readonly int UnlitId = Shader.PropertyToID("_Unlit");

        void Awake()
        {
            if (face == null) face = transform;
            restPos = face.localPosition;
            restScale = face.localScale;
            block = new MaterialPropertyBlock();
            baseBoost = new float[renderers.Length][];
            for (int r = 0; r < renderers.Length; r++)
            {
                var mats = renderers[r].sharedMaterials;
                baseBoost[r] = new float[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                    baseBoost[r][m] = mats[m] != null && mats[m].HasProperty(UnlitId) && mats[m].GetFloat(UnlitId) > 0.5f
                        ? mats[m].GetFloat(BoostId) : -1f;
            }
        }

        /// <summary>Dips the sign and plays its sound (Back / Tab / Click, <see cref="SoundManager"/>).</summary>
        public void Press()
        {
            press = 1f;
            SoundManager.PlayUi(kind == Kind.Back ? UiSound.Back : kind == Kind.SettingsTab ? UiSound.Tab : UiSound.Click);
        }

        bool wasHighlighted;

        void Update()
        {
            if (highlighted && !wasHighlighted) SoundManager.PlayUi(UiSound.Hover);
            wasHighlighted = highlighted;
            float dt = Time.unscaledDeltaTime;
            hover = Mathf.MoveTowards(hover, highlighted ? 1f : 0f, dt * 6f);
            press = Mathf.MoveTowards(press, 0f, dt * 5f);
            float h = Mathf.SmoothStep(0f, 1f, hover);
            float p = Mathf.Sin(press * Mathf.PI);

            face.localPosition = restPos + Vector3.back * (hoverPush * h) + Vector3.forward * (pressDepth * p);
            face.localScale = restScale * (1f + hoverScale * h - 0.03f * p);

            float breathe = pulse ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f) : 0f;
            dim = Mathf.MoveTowards(dim, interactable ? 0f : 1f, dt * 4f);
            float shade = 1f - 0.5f * dim;
            if (label != null) label.alpha = 1f - 0.55f * dim;
            for (int r = 0; r < renderers.Length; r++)
            {
                for (int m = 0; m < baseBoost[r].Length; m++)
                {
                    renderers[r].GetPropertyBlock(block, m);
                    if (baseBoost[r][m] >= 0f)
                        block.SetFloat(BoostId, baseBoost[r][m] * (1f + 0.25f * breathe + 0.6f * h + 0.8f * p) * (1f - 0.8f * dim));
                    else
                        block.SetColor(BaseColorId, Color.white * ((1f + 0.28f * h + 0.3f * p) * shade));
                    renderers[r].SetPropertyBlock(block, m);
                }
            }
        }
    }
}
