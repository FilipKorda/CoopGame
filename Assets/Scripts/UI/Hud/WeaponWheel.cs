using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoopGame
{
    /// <summary>
    /// Weapon wheel in the middle of the screen (replaces the old TAB grid): TAB / Select opens and closes it,
    /// 8 sectors = <see cref="WeaponCatalog.Slots"/> clockwise from the top. The mouse direction from the centre or
    /// the right stick points at a sector; a click, keys 1-8 or the pad's A put that weapon in the secondary slot
    /// (<see cref="PlayerWeapons.EquipSecondary"/>), and closing with TAB / Select while the stick points equips it too.
    /// Weapons the player does not own (<see cref="PlayerWeapons.Owns"/>) show a lock. While open the cursor is free
    /// and attacks/camera are paused (<see cref="GameplayUI"/>); the player can still move.
    /// </summary>
    public class WeaponWheel : MonoBehaviour
    {
        [SerializeField] GameObject content;
        [SerializeField] RectTransform wheel;
        [SerializeField] WheelSector[] sectors = new WheelSector[8];
        [SerializeField] PixelBox[] iconBoxes = new PixelBox[8];
        [SerializeField] PixelIcon[] icons = new PixelIcon[8];
        [SerializeField] PixelBox[] tabs = new PixelBox[8];
        [SerializeField] TextMeshProUGUI[] tabNumbers = new TextMeshProUGUI[8];
        [SerializeField] TextMeshProUGUI centerNumber;
        [SerializeField] TextMeshProUGUI centerName;
        [SerializeField] TextMeshProUGUI centerState;
        [SerializeField] float outerRadius = 280f;
        [SerializeField] float selectedOuterRadius = 298f;
        [Tooltip("Mouse closer to the centre than this (wheel units) points at nothing.")]
        [SerializeField] float deadZone = 70f;

        static readonly Color Gold = new Color32(0xf2, 0xc1, 0x4e, 255);
        static readonly Color GoldDim = new Color32(0x6b, 0x55, 0x2a, 255);
        static readonly Color GoldMid = new Color32(0xb0, 0x8a, 0x3a, 255);
        static readonly Color Band = new Color32(0xd4, 0xa2, 0x32, 255);
        static readonly Color SectorIn = new Color32(0x17, 0x15, 0x12, 242);
        static readonly Color SectorOut = new Color32(0x2a, 0x26, 0x20, 242);
        static readonly Color SelIn = new Color32(0x3b, 0x2f, 0x14, 250);
        static readonly Color SelOut = new Color32(0x74, 0x5a, 0x1c, 250);
        static readonly Color LockIn = new Color32(0x12, 0x11, 0x10, 230);
        static readonly Color LockOut = new Color32(0x1c, 0x1a, 0x18, 230);
        static readonly Color TabFill = new Color32(0xc9, 0xa0, 0x40, 255);
        static readonly Color TabBright = new Color32(0xfe, 0xf0, 0x8a, 255);
        static readonly Color TabLocked = new Color32(0x57, 0x52, 0x4b, 255);
        static readonly Color BoxFill = new Color32(0x0f, 0x0d, 0x0b, 255);

        InputAction menuAction;
        int hovered = -1;
        bool stickHover;
        Vector2 lastMouse;
        float openTime;

        public bool IsOpen => content != null && content.activeSelf;

        void Start()
        {
            menuAction = InputSystem.actions.FindAction("Player/WeaponMenu", true);
            for (int i = 0; i < icons.Length; i++)
                if (icons[i] != null) icons[i].Pattern = HudIcons.ForWeapon(WeaponCatalog.Slots[i].Id);
            SetOpen(false, silent: true);
        }

        void OnDisable()
        {
            if (IsOpen) SetOpen(false, silent: true);
        }

        void Update()
        {
            var local = PlayerWeapons.Local;
            if (local == null)
            {
                if (IsOpen) SetOpen(false, silent: true);
                return;
            }

            if (menuAction.WasPressedThisFrame())
            {
                if (!IsOpen) SetOpen(true);
                else
                {
                    if (stickHover && hovered >= 0 && Select(hovered)) return;
                    SetOpen(false);
                }
                return;
            }
            if (!IsOpen) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetOpen(false);
                return;
            }

            UpdateHover();

            if (Keyboard.current != null)
                for (int i = 0; i < 8; i++)
                    if (Keyboard.current[Key.Digit1 + i].wasPressedThisFrame || Keyboard.current[Key.Numpad1 + i].wasPressedThisFrame)
                    {
                        Select(i);
                        return;
                    }
            bool click = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
            if (click && hovered >= 0)
            {
                Select(hovered);
                return;
            }

            Refresh(local);
            float t = Mathf.Clamp01((Time.unscaledTime - openTime) / 0.12f);
            float s = Mathf.Lerp(0.86f, 1f, 1f - (1f - t) * (1f - t));
            wheel.localScale = new Vector3(s, s, 1f);
        }

        void UpdateHover()
        {
            int next = hovered;
            var pad = Gamepad.current;
            var stick = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
            if (stick.magnitude > 0.5f)
            {
                next = SectorAt(stick);
                stickHover = true;
            }
            else if (Mouse.current != null)
            {
                var mouse = Mouse.current.position.ReadValue();
                if ((mouse - lastMouse).sqrMagnitude > 4f || !stickHover)
                {
                    stickHover = false;
                    lastMouse = mouse;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(wheel, mouse, null, out var local);
                    local /= Mathf.Max(0.01f, wheel.localScale.x);
                    next = local.magnitude < deadZone ? -1 : SectorAt(local);
                }
            }
            if (next != hovered)
            {
                hovered = next;
                if (hovered >= 0) SoundManager.PlayUi(UiSound.Hover);
            }
        }

        // Sector 0 at the top, then clockwise.
        static int SectorAt(Vector2 direction)
        {
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            return ((Mathf.RoundToInt((90f - angle) / 45f) % 8) + 8) % 8;
        }

        bool Select(int index)
        {
            var local = PlayerWeapons.Local;
            var slot = WeaponCatalog.Slots[index];
            if (local == null || slot.IsEmpty || !local.Owns(slot.Id))
            {
                SoundManager.PlayUi(UiSound.Cancel);
                hovered = index;
                return false;
            }
            local.EquipSecondary(slot.Id);
            SoundManager.PlayUi(UiSound.Confirm);
            SetOpen(false, silent: true);
            return true;
        }

        void SetOpen(bool open, bool silent = false)
        {
            if (content != null) content.SetActive(open);
            GameplayUI.IsMenuOpen = open;
            hovered = -1;
            stickHover = false;
            if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
            if (!open)
            {
                if (!silent) SoundManager.PlayUi(UiSound.Back);
                return;
            }
            openTime = Time.unscaledTime;
            wheel.localScale = new Vector3(0.86f, 0.86f, 1f);
            if (!silent) SoundManager.PlayUi(UiSound.Tab);
            if (PlayerWeapons.Local != null) Refresh(PlayerWeapons.Local);
        }

        void Refresh(PlayerWeapons local)
        {
            var equipped = local.SecondaryId;
            int equippedIndex = HudIcons.SlotOf(equipped) - 1;
            int focus = hovered >= 0 ? hovered : equippedIndex;

            for (int i = 0; i < sectors.Length; i++)
            {
                var slot = WeaponCatalog.Slots[i];
                bool owned = !slot.IsEmpty && local.Owns(slot.Id);
                bool selected = i == focus;
                bool isEquipped = slot.Id == equipped && equipped != WeaponId.None;

                if (selected)
                    sectors[i].SetStyle(Gold, 3f, SelIn, SelOut, 14f, Band, selectedOuterRadius);
                else if (!owned)
                    sectors[i].SetStyle(GoldDim * 0.7f, 2f, LockIn, LockOut, 0f, Band, outerRadius);
                else
                    sectors[i].SetStyle(isEquipped ? GoldMid : GoldDim, 2f, SectorIn, SectorOut, 0f, Band, outerRadius);

                icons[i].Silhouette = owned ? Color.clear : new Color32(0x3a, 0x35, 0x30, 255);
                icons[i].color = owned ? Color.white : new Color(1f, 1f, 1f, 0.8f);
                iconBoxes[i].SetStyle(BoxFill, selected ? Gold : owned ? GoldMid : TabLocked, Color.clear, Color.clear);
                iconBoxes[i].rectTransform.localScale = Vector3.one * (selected ? 1.14f : 1f);

                tabs[i].SetStyle(selected || isEquipped ? TabBright : owned ? TabFill : TabLocked, GoldDim, Color.clear, Color.clear);
                var tabRt = tabs[i].rectTransform;
                float angle = (90f - 45f * i) * Mathf.Deg2Rad;
                float r = (selected ? selectedOuterRadius : outerRadius) - 2f;
                tabRt.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
            }

            if (focus < 0)
            {
                HudText.Set(centerNumber, "#-");
                SetName(L10n.Get("wheel.noWeapon"));
                HudText.Set(centerState, $"<color=#a8a29e>{L10n.Get("wheel.point")}</color>");
                return;
            }
            var focused = WeaponCatalog.Slots[focus];
            bool focusOwned = !focused.IsEmpty && local.Owns(focused.Id);
            HudText.Set(centerNumber, $"#{focus + 1}");
            SetName(focusOwned ? focused.Name.ToUpperInvariant() : "???");
            if (!focusOwned) HudText.Set(centerState, $"<color=#f87171>{L10n.Get("wheel.locked")}</color>");
            else if (focused.Id == equipped) HudText.Set(centerState, local.MainActive ? $"<color=#facc15>{L10n.Get("wheel.equipped")}</color>" : $"<color=#4ade80>{L10n.Get("hud.weapon.inHand")}</color>");
            else HudText.Set(centerState, $"<color=#a8a29e>{L10n.Get("wheel.clickSelect")}</color>");
        }

        void SetName(string name)
        {
            if (centerName.text != name) centerName.text = name;
        }
    }
}
