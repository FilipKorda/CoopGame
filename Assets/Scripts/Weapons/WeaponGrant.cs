using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Gives weapons to both players at a story moment: hook <see cref="GiveToTeam"/> to a cutscene's server event
    /// (the moment someone hands them over) or to a server-side UnityEvent (e.g. <c>AuctionHeist.onStolenServer</c>).
    /// No NetworkObject needed: only the server acts (<see cref="PlayerWeapons.ServerUnlockForTeam"/>), the unlock
    /// replicates through each player's <c>pickedUpMask</c> and every player who didn't own the weapon yet gets a
    /// "Nowa broń" notice once the cutscene is over. Players who join later get it too.
    /// Only matters in levels with <see cref="WeaponLoadoutRules"/> (the next level should list these weapons as
    /// starting weapons, so starting a game there directly gives the same loadout).
    /// </summary>
    public class WeaponGrant : MonoBehaviour
    {
        [Tooltip("Weapons both players get.")]
        [SerializeField] List<WeaponId> weapons = new();
        [Tooltip("Show \"Nowa broń: X [TAB]\" to players who didn't have it.")]
        [SerializeField] bool announce = true;

        public IReadOnlyList<WeaponId> Weapons => weapons;

        /// <summary>Give the weapons to everyone. Callable on any machine (UnityEvent); only the server acts.</summary>
        public void GiveToTeam()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return;
            foreach (var id in weapons) PlayerWeapons.ServerUnlockForTeam(manager, id, announce);
        }
    }
}
