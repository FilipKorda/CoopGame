using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// Pixel-art icon from a text pattern (rows split by '/', one palette letter per pixel, '.' = empty; palette in
    /// <see cref="HudIcons"/>). Fitted and centred in the rect; the graphic colour tints it.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class PixelIcon : MaskableGraphic
    {
        [TextArea(4, 14)] [SerializeField] string pattern = "";
        [Tooltip("Alpha > 0: every pixel in this one colour (e.g. a locked weapon's silhouette).")]
        [SerializeField] Color silhouette = new Color(0f, 0f, 0f, 0f);

        public string Pattern
        {
            get => pattern;
            set
            {
                if (pattern == value) return;
                pattern = value;
                SetVerticesDirty();
            }
        }

        public Color Silhouette
        {
            get => silhouette;
            set
            {
                if (silhouette == value) return;
                silhouette = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (string.IsNullOrEmpty(pattern)) return;
            var rows = pattern.Replace("\r", "").Replace("\n", "/").Split('/');
            int cols = 0;
            foreach (var row in rows) cols = Mathf.Max(cols, row.Length);
            if (cols == 0) return;
            var r = GetPixelAdjustedRect();
            float u = Mathf.Min(r.width / cols, r.height / rows.Length);
            var origin = new Vector2(r.center.x - cols * u * 0.5f, r.center.y + rows.Length * u * 0.5f);
            for (int y = 0; y < rows.Length; y++)
            {
                string row = rows[y];
                for (int x = 0; x < row.Length; x++)
                {
                    char ch = row[x];
                    if (ch == '.' || ch == ' ') continue;
                    var c = silhouette.a > 0f ? silhouette : HudIcons.PaletteColor(ch);
                    var min = origin + new Vector2(x * u, -(y + 1) * u);
                    HudMesh.Quad(vh, min, min + new Vector2(u, u), c * color);
                }
            }
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SetVerticesDirty();
        }
#endif
    }

    /// <summary>Pixel patterns and labels for the HUD: heart, gold cube, lock and one icon per weapon.</summary>
    public static class HudIcons
    {
        static readonly Dictionary<char, Color32> Palette = new()
        {
            ['k'] = new Color32(0x12, 0x0d, 0x0b, 255),
            ['w'] = new Color32(0xff, 0xff, 0xff, 255),
            ['l'] = new Color32(0xd4, 0xd8, 0xde, 255),
            ['g'] = new Color32(0x8f, 0x96, 0xa3, 255),
            ['d'] = new Color32(0x4b, 0x50, 0x5a, 255),
            ['y'] = new Color32(0xfd, 0xe0, 0x47, 255),
            ['Y'] = new Color32(0xfe, 0xf9, 0xc3, 255),
            ['o'] = new Color32(0xea, 0xb3, 0x08, 255),
            ['O'] = new Color32(0xa1, 0x62, 0x07, 255),
            ['b'] = new Color32(0x9a, 0x5a, 0x1f, 255),
            ['n'] = new Color32(0x5b, 0x32, 0x10, 255),
            ['c'] = new Color32(0x67, 0xe8, 0xf9, 255),
            ['C'] = new Color32(0x0e, 0x74, 0x90, 255),
            ['r'] = new Color32(0xe1, 0x2a, 0x50, 255),
            ['R'] = new Color32(0x9f, 0x12, 0x39, 255),
            ['p'] = new Color32(0xff, 0xe4, 0xe6, 255),
            ['v'] = new Color32(0xc0, 0x84, 0xfc, 255),
            ['V'] = new Color32(0x6b, 0x21, 0xa8, 255),
            ['G'] = new Color32(0x4a, 0xde, 0x80, 255),
            ['e'] = new Color32(0xfb, 0x92, 0x3c, 255),
            ['E'] = new Color32(0xc2, 0x41, 0x0c, 255),
            ['W'] = new Color32(0xe0, 0xf2, 0xfe, 255),
            ['B'] = new Color32(0x60, 0xa5, 0xfa, 255),
        };

        public static Color PaletteColor(char ch) => Palette.TryGetValue(ch, out var c) ? (Color)c : Color.magenta;

        static string P(params string[] rows) => string.Join("/", rows);

        public static readonly string Heart = P(
            ".rrr...rrr.",
            "rrrrr.rrrrr",
            "rpprrrrrrrr",
            "rprrrrrrrrr",
            "rrrrrrrrrrR",
            ".rrrrrrrrR.",
            "..rrrrrrR..",
            "...rrrrR...",
            "....rrR....",
            ".....R.....");

        public static readonly string GoldCube = P(
            ".....yy.....",
            "...yyyyyy...",
            ".yyyYYyyyyy.",
            "oyyyyyyyyyyO",
            "oooyyyyyyOOO",
            "oooooyyOOOOO",
            "ooooooOOOOOO",
            "ooooooOOOOOO",
            "ooooooOOOOOO",
            ".oooooOOOOO.",
            "...oooOOO...",
            ".....oO.....");

        public static readonly string Lock = P(
            "....dddd....",
            "...d....d...",
            "...d....d...",
            "..gggggggg..",
            "..gddddddg..",
            "..gdd..ddg..",
            "..gddd.ddg..",
            "..gddddddg..",
            "..gggggggg..");

        public static readonly string Wrench = P(
            "........ggg.",
            ".......glccg",
            "......glcCCg",
            ".......gCCg.",
            "......dggg..",
            ".....dd.....",
            "....dd......",
            "...bd.......",
            "..bb........",
            ".bn.........",
            "bn..........",
            "n...........");

        static readonly string Pistol = P(
            "..........c.",
            ".gggggggg.cC",
            "dlllllllgcc.",
            "dggggggggdc.",
            "dggdbbd.....",
            "...dbbd.....",
            "...bbn......",
            "..bbn.......",
            "..bn........");

        static readonly string Whip = P(
            "......c.....",
            ".....cWc....",
            "....dcccd...",
            "....d.c.d...",
            ".....bnb....",
            ".....bnb....",
            "......b.....",
            ".yy...y.....",
            "y..y..y.....",
            "y...yy......",
            ".y..........",
            "..yy........");

        static readonly string Grenade = P(
            ".....dd.....",
            "....dggd....",
            ".....gg.....",
            "....nbbn....",
            "...eeeeee...",
            "..eyyyyyye..",
            ".eyyYYyyyye.",
            ".eyyYyyyyye.",
            ".eyyyyyyyyE.",
            "..eyyyyyyE..",
            "...EeeeeE...",
            "....EEEE....");

        static readonly string Shotgun = P(   // the storm bellows: square copper horn glowing lime, caged crystal, pressure tank
            "........eeee",
            ".......eGGGe",
            "......eGYGGe",
            ".....ddeGGGe",
            "....dGdeeee.",
            "...dGGd.....",
            "..ddGd......",
            ".EEdd.......",
            "EeeE........",
            "eeE.........",
            "EE..........");

        static readonly string Rocket = P(
            "..........ee",
            ".........rre",
            "........rrRe",
            ".......rrRR.",
            "......rrRR..",
            ".....rrRR...",
            "....rrRR....",
            "...ddRR.....",
            "..dddR......",
            "...bd.......",
            "..bn........");

        static readonly string Robot = P(
            "...y....y...",
            "...d....d...",
            "..dddddddd..",
            "..dlllllld..",
            "..dlclclld..",
            "..dlclclld..",
            "..dlllllld..",
            "..dlyyyyld..",
            "..dddddddd..",
            "...gd..dg...",
            "...dd..dd...");

        static readonly string Disc = P(
            "....vvvv....",
            "..vvVVVVvv..",
            ".vVVvwwvVVv.",
            ".vVwwkkwwVv.",
            "vVvwk..kwvVv",
            "vVwk....kwVv",
            "vVwk....kwVv",
            "vVvwk..kwvVv",
            ".vVwwkkwwVv.",
            ".vVVvwwvVVv.",
            "..vvVVVVvv..",
            "....vvvv....");

        static readonly string Freezer = P(
            ".....dd.....",
            "....d..d....",
            "..dddddddd..",
            "..dWccccWd..",
            "..dcWcCcCd..",
            "..dccWCccd..",
            "..dcCcWccd..",
            "..dWccccWd..",
            "..dddddddd..",
            "...dddddd...",
            "....d..d....");

        /// <summary>Icon of a weapon; <see cref="WeaponId.None"/> = the wrench.</summary>
        public static string ForWeapon(WeaponId id) => id switch
        {
            WeaponId.Pistol => Pistol,
            WeaponId.ShockWhip => Whip,
            WeaponId.Grenade => Grenade,
            WeaponId.Shotgun => Shotgun,
            WeaponId.RocketLauncher => Rocket,
            WeaponId.CharmRobot => Robot,
            WeaponId.DiscLauncher => Disc,
            WeaponId.Freezer => Freezer,
            _ => Wrench,
        };

        /// <summary>Kind of weapon for the HUD tag; <see cref="WeaponId.None"/> = the wrench.</summary>
        public static string TypeOf(WeaponId id) => L10n.Get("weapon.type." + (id == WeaponId.None ? "Wrench" : id.ToString()));

        /// <summary>1-based wheel slot of a weapon (0 = not in the wheel, i.e. the wrench).</summary>
        public static int SlotOf(WeaponId id)
        {
            for (int i = 0; i < WeaponCatalog.Slots.Length; i++)
                if (WeaponCatalog.Slots[i].Id == id) return i + 1;
            return 0;
        }
    }
}
