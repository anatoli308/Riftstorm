using System;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Uebersetzt die Aktionen der Registry (<see cref="GameActions"/>, gelesen ueber
    /// <see cref="GameInput"/>) in die Combat- und Bewegungs-Events des lokalen Spielers.
    /// Welche Taste eine Aktion ausloest, steht allein in den Tastenbelegungen; welche
    /// Bewegungsquelle gilt, entscheidet der <see cref="MobaCommandController"/>.
    /// </summary>
    public sealed class PlayerInputController : MonoBehaviour
    {
        /// <summary>
        /// Anzahl der Slots in der Zahlenreihe der unteren Action-Bar (Default-Tasten 1..9, 0);
        /// dahinter liegt der Maus-Slot (<see cref="PlayerSpellInput.MouseSlotIndex"/>).
        /// </summary>
        public const int SpellSlotCount = 10;

        private NetworkObject m_OwnerNetworkObject;

        /// <summary>True from a move-command press on the HUD until the button is released.</summary>
        private bool m_MoveCommandStartedOnHud;

        /// <summary>
        /// Linksklick in die Welt (<see cref="GameActions.WorldSelect"/>), nicht auf das HUD und
        /// nicht auf etwas, das den Zeiger beansprucht. Dient der Ziel-Selektion
        /// (<c>PlayerTargetingInput</c>).
        /// </summary>
        public event Action AttackPressed;

        /// <summary>Naechstes Ziel (<see cref="GameActions.NextTarget"/>, Default: Tab).</summary>
        public event Action NextTargetPressed;

        /// <summary>Reichweiten-Kreis umschalten (<see cref="GameActions.ToggleRangeIndicator"/>).</summary>
        public event Action AttackRangeIndicatorPressed;

        /// <summary>
        /// Bewegungs-/Angriffs-Befehl am Cursor (<see cref="GameActions.MoveCommand"/>, Default: RMB).
        /// Konsument ist <see cref="MobaCommandController"/>.
        /// </summary>
        public event Action MoveCommandPressed;

        /// <summary>
        /// Ein Slot einer der beiden Action-Bars wurde ausgeloest: Slot und ob die Belegung eine
        /// Maustaste ist (dann zielt ein Boden-Spell direkt auf den Cursor). Ein Slot, der sich die
        /// Belegung mit dem Bewegungs-Befehl teilt, meldet sich hier nicht; ueber ihn entscheidet
        /// der <see cref="MobaCommandController"/>.
        /// </summary>
        public event Action<ActionSlotRef, bool> SpellSlotPressed;

        /// <summary>Waffen-Modus umschalten (<see cref="GameActions.ToggleWeaponMode"/>, Default: T).</summary>
        public event Action WeaponModeTogglePressed;

        /// <summary>True, solange der Bewegungs-Befehl gehalten wird und nicht auf dem HUD begann.</summary>
        public bool IsMoveCommandHeld => !m_MoveCommandStartedOnHud && ReadsInput && GameInput.IsHeld(GameActions.MoveCommand);

        /// <summary>
        /// Richtung der vier Bewegungs-Aktionen (x = rechts, y = oben), bei Diagonalen normalisiert.
        /// Null, solange keine gehalten wird, der Spieler tippt oder das Menue offen ist.
        /// </summary>
        public Vector2 MoveInput => ReadsInput
            ? GameInput.Axis(GameActions.MoveLeft, GameActions.MoveRight, GameActions.MoveDown, GameActions.MoveUp)
            : Vector2.zero;

        /// <summary>Nur der eigene Spieler liest Eingaben; die Controller fremder Spieler bleiben still.</summary>
        private bool ReadsInput => m_OwnerNetworkObject == null || m_OwnerNetworkObject.IsOwner;

        private void Awake()
        {
            m_OwnerNetworkObject = GetComponentInParent<NetworkObject>();
        }

        private void OnDisable()
        {
            m_MoveCommandStartedOnHud = false;
        }

        private void Update()
        {
            if (!ReadsInput)
            {
                return;
            }
            if (GameInput.WasPressed(GameActions.WorldSelect) && !WorldPointerClaim.IsClaimed)
            {
                AttackPressed?.Invoke();
            }
            if (GameInput.WasPressed(GameActions.NextTarget))
            {
                NextTargetPressed?.Invoke();
            }
            if (GameInput.WasPressed(GameActions.ToggleRangeIndicator))
            {
                AttackRangeIndicatorPressed?.Invoke();
            }
            if (GameInput.WasPressed(GameActions.ToggleWeaponMode))
            {
                WeaponModeTogglePressed?.Invoke();
            }

            bool commandPressed = UpdateMoveCommand();
            UpdateSpellSlots(commandPressed);
        }

        /// <summary>Meldet den Bewegungs-Befehl; ein Druck auf dem HUD gehoert dem HUD, bis die Taste losgelassen wird.</summary>
        private bool UpdateMoveCommand()
        {
            bool pressed = GameInput.WasPressed(GameActions.MoveCommand);
            if (pressed)
            {
                m_MoveCommandStartedOnHud = WorldPointerClaim.IsOverHud;
            }
            else if (!GameInput.IsHeld(GameActions.MoveCommand))
            {
                m_MoveCommandStartedOnHud = false;
            }
            if (pressed && !m_MoveCommandStartedOnHud)
            {
                MoveCommandPressed?.Invoke();
            }
            return pressed;
        }

        private void UpdateSpellSlots(bool commandPressed)
        {
            UpdateSpellSlots(ActionBarId.Bottom, commandPressed);
            UpdateSpellSlots(ActionBarId.Right, commandPressed);
        }

        private void UpdateSpellSlots(ActionBarId bar, bool commandPressed)
        {
            int slotCount = ActionBarLoadout.SlotCount(bar);
            for (int index = 0; index < slotCount; index++)
            {
                ActionSlotRef slot = new(bar, index);
                GameAction action = GameActions.ActionBarSlot(slot);
                if (!GameInput.WasPressed(action))
                {
                    continue;
                }
                InputChord fired = GameInput.FiredChord(action);
                // Ein Mausklick auf dem HUD gehoert dem HUD (z. B. Rechtsklick auf ein Item).
                if (fired.IsMouse && WorldPointerClaim.IsOverHud)
                {
                    continue;
                }
                if (commandPressed && fired == GameInput.FiredChord(GameActions.MoveCommand))
                {
                    continue;
                }
                SpellSlotPressed?.Invoke(slot, fired.IsMouse);
            }
        }
    }
}
