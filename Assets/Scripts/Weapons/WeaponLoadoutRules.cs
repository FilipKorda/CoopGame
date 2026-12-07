using System.Collections.Generic;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Put one in a level to make players earn their secondary weapons: only <see cref="startingWeapons"/> plus the
    /// weapons picked up from <see cref="WeaponPickup"/>s show in the weapon select panel (TAB). A level without one
    /// keeps the old behaviour (every weapon unlocked), so acts that don't place pickups lose nothing.
    /// Every client reads it locally (it's scene data, nothing to replicate).
    /// </summary>
    public class WeaponLoadoutRules : MonoBehaviour
    {
        static readonly List<WeaponLoadoutRules> s_All = new();

        [Tooltip("Secondary weapons every player has from the start (the wrench is always the main weapon). " +
                 "Everything else has to be picked up.")]
        [SerializeField] List<WeaponId> startingWeapons = new();

        /// <summary>Rules of the loaded level; null = no restriction, every weapon is unlocked.</summary>
        public static WeaponLoadoutRules Active => s_All.Count > 0 ? s_All[s_All.Count - 1] : null;

        public bool IsStarting(WeaponId id) => startingWeapons.Contains(id);

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);
    }
}
