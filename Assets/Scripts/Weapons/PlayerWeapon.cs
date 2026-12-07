using Unity.Netcode;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Base for a secondary weapon living on the Player prefab. <see cref="PlayerWeapons"/> decides which one is
    /// equipped and active. Ranged weapons fire while the player aims (<see cref="PlayerTargeting"/>) and presses
    /// Attack; melee weapons (<see cref="IsMelee"/>) don't aim at all and attack on a plain Attack press instead.
    /// Each weapon has a model in the hand and a copy on the back for when it's put away.
    /// </summary>
    public abstract class PlayerWeapon : NetworkBehaviour
    {
        [SerializeField] GameObject handModel;
        [SerializeField] GameObject backModel;

        public abstract WeaponId Id { get; }

        /// <summary>Whether aiming with this weapon locks onto targets (the wrench throw does, the pistol doesn't).</summary>
        public virtual bool UsesLockOn => false;

        /// <summary>How far lock-on reaches with this weapon; 0 = the targeting default.</summary>
        public virtual float LockRange => 0f;

        /// <summary>How many targets this weapon locks at once while aiming (the rocket launcher paints several).</summary>
        public virtual int MaxLocks => 1;

        /// <summary>Short extra text for the loadout HUD, e.g. ammo.</summary>
        public virtual string StatusText => "";

        /// <summary>Most ammo this weapon holds (0 = it uses no ammo, e.g. the shock whip). Same on every instance.</summary>
        public virtual int AmmoMax => 0;

        /// <summary>Damage of one hit (for the HUD; 0 = deals none, e.g. the charm robot).</summary>
        public virtual int Damage => 0;

        /// <summary>Ammo left right now (owner-side state; meaningful only when <see cref="AmmoMax"/> &gt; 0).</summary>
        public virtual int Ammo => 0;

        /// <summary>Whether the weapon is reloading right now (the pistol), for the HUD.</summary>
        public virtual bool IsReloading => false;

        /// <summary>Seconds until one more round comes back by itself (0 = full or it does not regenerate), for the HUD.</summary>
        public virtual float RefillSeconds => 0f;

        /// <summary>Owner: top up ammo from a pickup, never past <see cref="AmmoMax"/>.</summary>
        public virtual void AddAmmo(int amount) { }

        /// <summary>
        /// Melee weapons replace the wrench's close-range attack while active: Attack uses them (the game doesn't
        /// switch back to the wrench), and there's no aiming, throwing or slam.
        /// </summary>
        public virtual bool IsMelee => false;

        /// <summary>Owner, ranged weapons: called every frame while active and the player is aiming with it.</summary>
        public virtual void TickAiming(bool firePressed, bool fireHeld) { }

        /// <summary>Owner, melee weapons: Attack was pressed (not aiming) while this weapon is active.</summary>
        public virtual void MeleeAttack() { }

        /// <summary>Owner: called every frame while this weapon is equipped (active or not), e.g. for reloading.</summary>
        public virtual void TickEquipped() { }

        /// <summary>The model held in the hand (its pivot is placed in the hand by <see cref="PlayerWeaponPose"/>).</summary>
        public GameObject HandModel => handModel;

        /// <summary>Time of the last attack (shot, throw) on this client, for the arm animation; every client sets it.</summary>
        public float LastAttackTime { get; private set; } = float.NegativeInfinity;

        /// <summary>Call where an attack plays on every client (fire / throw RPC), so the arms animate it.</summary>
        protected void NotifyAttack() => LastAttackTime = Time.time;

        public void SetModels(bool inHand, bool onBack)
        {
            if (handModel != null && handModel.activeSelf != inHand) handModel.SetActive(inHand);
            if (backModel != null && backModel.activeSelf != onBack) backModel.SetActive(onBack);
        }
    }
}
