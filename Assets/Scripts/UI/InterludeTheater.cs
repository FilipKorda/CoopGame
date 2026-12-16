using TMPro;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// The 2D theater a <see cref="StoryInterlude"/> plays on: a canvas (Screen Space - Camera) with a black backdrop
    /// and a 1920x1080 "Stage" (fitted to the screen, letterboxed on other aspects) holding the theater picture, the
    /// title and the narrator's line on the parchment banner. Its own camera renders it into <see cref="Output"/>, which
    /// <see cref="SceneFlow"/> draws over everything else on screen (other OnGUI overlays included), the way the black
    /// fade always was. Loaded from Resources/Interludes and built by Tools/Coop Game/Interludes/Build Interlude Theater.
    /// Later parallax layers go under Canvas/Stage.
    /// </summary>
    public class InterludeTheater : MonoBehaviour
    {
        public const string ResourcePath = "Interludes/Interlude Theater";

        // Far away from every level, so no level camera sees the canvas and the theater camera sees nothing else.
        static readonly Vector3 FarAway = new(0f, -10000f, 0f);

        [SerializeField] Camera theaterCamera;
        [SerializeField] TextMeshProUGUI lineText;
        [SerializeField] TextMeshProUGUI titleText;
        [SerializeField] TextMeshProUGUI hintText;

        RenderTexture output;

        /// <summary>The theater as rendered last frame, at screen size (null while hidden).</summary>
        public Texture Output => output;

        void Awake() => transform.position = FarAway;

        void OnEnable() => FitOutput();

        void Update() => FitOutput();

        void OnDisable() => ReleaseOutput();

        void FitOutput()
        {
            int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            if (output != null && output.width == w && output.height == h) return;
            ReleaseOutput();
            output = new RenderTexture(w, h, 24) { name = "Interlude Theater" };
            if (theaterCamera != null) theaterCamera.targetTexture = output;
        }

        void ReleaseOutput()
        {
            if (output == null) return;
            if (theaterCamera != null) theaterCamera.targetTexture = null;
            output.Release();
            Destroy(output);
            output = null;
        }

        /// <summary>The narrator's line on the banner, faded by <paramref name="alpha"/> (empty = none).</summary>
        public void SetLine(string text, float alpha)
        {
            if (lineText == null) return;
            if (lineText.text != text) lineText.text = text;
            lineText.alpha = alpha;
        }

        public void SetTitle(string text)
        {
            if (titleText != null && titleText.text != text) titleText.text = text;
        }

        public void SetHint(string text)
        {
            if (hintText != null && hintText.text != text) hintText.text = text;
        }
    }
}
