using UnityEngine;

namespace CoopGame
{
    /// <summary>What a player's feet sound like on something (see <see cref="Footsteps"/>). Order = the Foot* sounds.</summary>
    public enum FootSurface { Grass, Sand, Metal, Wood, Stone, Concrete }

    /// <summary>
    /// Sets the footstep sound on this object and everything under it, when <see cref="Footsteps"/> guesses it wrong
    /// from the materials and names.
    /// </summary>
    public class FootstepSurface : MonoBehaviour
    {
        public FootSurface surface = FootSurface.Stone;
    }
}
