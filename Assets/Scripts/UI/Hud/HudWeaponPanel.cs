using TMPro;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Bottom-left panel with the weapon in hand (<see cref="PlayerWeapons.Local"/>): wheel slot number (Q for the
    /// wrench), icon, kind, damage of one hit, name and the ammo line (or the wrench's state). Pops on a weapon change.
    /// </summary>
    public class HudWeaponPanel : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform iconBox;
        [SerializeField] VoxelIcon icon;
        [SerializeField] TextMeshProUGUI slotText;
        [SerializeField] RectTransform typeBox;
        [SerializeField] TextMeshProUGUI typeText;
        [SerializeField] RectTransform damageBox;
        [SerializeField] TextMeshProUGUI damageText;
        [SerializeField] TextMeshProUGUI nameText;
        [SerializeField] TextMeshProUGUI statLabel;
        [SerializeField] TextMeshProUGUI statValue;
        [SerializeField] float tagPadding = 8f;

        const string Green = "#4ade80", Yellow = "#facc15", Red = "#f87171", Grey = "#a8a29e";

        WeaponId shownId = (WeaponId)255;
        bool shownMain;
        float popUntil;

        void OnEnable() => L10n.Changed += OnLanguageChanged;
        void OnDisable() => L10n.Changed -= OnLanguageChanged;
        void OnLanguageChanged() => shownId = (WeaponId)255; // rebuild kind + name

        void LateUpdate()
        {
            var weapons = PlayerWeapons.Local;
            if (group != null) group.alpha = weapons != null ? 1f : 0f;
            if (weapons == null) return;

            var active = weapons.ActiveSecondary;
            bool main = active == null;
            var id = main ? WeaponId.None : active.Id;
            if (id != shownId || main != shownMain)
            {
                if (shownId != (WeaponId)255) popUntil = Time.unscaledTime + 0.25f;
                shownId = id;
                shownMain = main;
                icon.Pattern = HudIcons.ForWeapon(id);
                int slot = HudIcons.SlotOf(id);
                HudText.Set(slotText, main ? "Q" : slot.ToString());
                HudText.Set(typeText, HudIcons.TypeOf(id));
                Fit(typeBox, typeText);
                nameText.text = (main ? WeaponCatalog.MainWeaponName : WeaponCatalog.NameOf(id)).ToUpperInvariant();
            }

            int damage = main ? weapons.GetComponent<PlayerMelee>().Damage : active.Damage;
            if (HudText.Set(damageText, L10n.Format("hud.weapon.damage", damage > 0 ? damage.ToString() : "-"))) Fit(damageBox, damageText);

            string label, value;
            if (main)
            {
                var thrower = weapons.GetComponent<WrenchThrow>();
                bool home = thrower == null || thrower.HasWrench;
                label = L10n.Get("hud.weapon.state");
                value = home ? $"<color={Green}>{L10n.Get("hud.weapon.inHand")}</color>" : $"<color={Yellow}>{L10n.Get("hud.weapon.flying")}</color>";
            }
            else if (active.AmmoMax <= 0)
            {
                label = L10n.Get("hud.weapon.ammo");
                value = $"<color={Green}>{L10n.Get("hud.weapon.unlimited")}</color>";
            }
            else if (active.IsReloading)
            {
                label = L10n.Get("hud.weapon.ammo");
                value = $"<color={Yellow}>{L10n.Get("hud.weapon.reloading")}</color>";
            }
            else
            {
                int ammo = active.Ammo, maxAmmo = active.AmmoMax;
                string col = ammo <= 0 ? Red : ammo * 3 < maxAmmo ? Yellow : Green;
                float refill = active.RefillSeconds;
                label = refill > 0f ? $"{L10n.Get("hud.weapon.ammoTitle")} <color={Grey}><size=80%>{L10n.Format("hud.weapon.refill", Mathf.CeilToInt(refill))}</size></color>" : L10n.Get("hud.weapon.ammo");
                value = $"<color={col}>{ammo} / {maxAmmo}</color>";
            }
            if (statLabel.text != label) statLabel.text = label;
            HudText.Set(statValue, value);

            float t = Mathf.Clamp01((popUntil - Time.unscaledTime) / 0.25f);
            iconBox.localScale = Vector3.one * (1f + 0.12f * t);
        }

        void Fit(RectTransform box, TextMeshProUGUI text)
        {
            if (box == null) return;
            float w = text.GetPreferredValues(text.text).x + tagPadding * 2f;
            if (!Mathf.Approximately(box.sizeDelta.x, w)) box.sizeDelta = new Vector2(w, box.sizeDelta.y);
        }
    }
}
