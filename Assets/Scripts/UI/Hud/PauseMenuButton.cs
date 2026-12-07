using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// Button of the pause menu in the pixel-HUD look: a sunken dark field (<see cref="HudBevel"/>) that turns into a raised
    /// gold plate while focused (mouse over it or the keyboard / pad focus), with a gold marker on the left. The mouse
    /// moves the focus too, so only one button is ever lit. Sounds: hover tick, confirm click.
    /// </summary>
    public class PauseMenuButton : Button
    {
        [SerializeField] HudBevel plate;
        [SerializeField] TMP_Text label;
        [SerializeField] Graphic marker;
        [SerializeField] bool danger;

        static readonly Color IdleText = new Color32(0xe7, 0xe5, 0xe4, 255);
        static readonly Color FocusText = new Color32(0x1c, 0x19, 0x17, 255);
        static readonly Color DangerText = new Color32(0xfc, 0xa5, 0xa5, 255);
        static readonly Color DisabledText = new Color32(0x6b, 0x66, 0x60, 255);

        public TMP_Text Label => label;

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (IsInteractable() && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            if (Application.isPlaying) SoundManager.PlayUi(UiSound.Hover);
        }

        public override void OnSubmit(BaseEventData eventData)
        {
            if (IsInteractable() && Application.isPlaying) SoundManager.PlayUi(UiSound.Confirm);
            base.OnSubmit(eventData);
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && IsInteractable() && Application.isPlaying)
                SoundManager.PlayUi(UiSound.Confirm);
            base.OnPointerClick(eventData);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            bool lit = state == SelectionState.Highlighted || state == SelectionState.Selected || state == SelectionState.Pressed;
            bool off = state == SelectionState.Disabled;
            if (plate != null)
            {
                if (state == SelectionState.Pressed)
                    plate.SetColors(new Color32(0xe0, 0xa8, 0x00, 255), new Color32(0xc9, 0x8a, 0x12, 255), new Color32(0x8f, 0x5a, 0x05, 255), new Color32(0xff, 0xf1, 0xa8, 255));
                else if (lit)
                    plate.SetColors(new Color32(0xfd, 0xe0, 0x47, 255), new Color32(0xe0, 0xa8, 0x00, 255), new Color32(0xff, 0xfb, 0xe0, 255), new Color32(0xb0, 0x7c, 0x08, 255));
                else
                    // recess look on a raised plate: dark top-left edge, light bottom-right edge
                    plate.SetColors(new Color32(0x0b, 0x0a, 0x09, 255), new Color32(0x1b, 0x19, 0x16, 255), new Color32(0x05, 0x04, 0x04, 255), new Color32(0x54, 0x4c, 0x42, 255));
            }
            if (label != null) label.color = off ? DisabledText : lit ? FocusText : danger ? DangerText : IdleText;
            if (marker != null) marker.enabled = lit;
        }
    }
}
