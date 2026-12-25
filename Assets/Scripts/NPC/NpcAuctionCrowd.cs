using System;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// A6 auction bidders: before the auction they wander (<see cref="NpcWanderer"/> in the auction sector); once
    /// <see cref="AuctionHeist"/> starts the auction (the guest player sits down) each one walks to its own spot in
    /// front of a bidding chair and stays there in IDLE, facing the auctioneer. They stay there for the rest of the
    /// level (also after the weapon is stolen).
    ///
    /// Networking: the trigger is the heist's synced state (AuctionRunning / Stolen are NetworkVariables), so it
    /// fires on the host and on every client, late joiners included. The walking itself is local and cosmetic.
    /// </summary>
    public class NpcAuctionCrowd : MonoBehaviour
    {
        [Serializable]
        public class Place
        {
            public NpcWanderer npc;
            [Tooltip("Where this NPC stands once the auction runs; forward = the way it faces.")]
            public Transform spot;
        }

        public AuctionHeist heist;
        public Place[] places;
        [Tooltip("Each NPC sets off after a random delay in this range (seconds), so they don't all move at once.")]
        public Vector2 startDelay = new Vector2(0.3f, 2.5f);

        bool sent;

        public bool Sent => sent;

        void Update()
        {
            if (sent || heist == null || !heist.IsSpawned) return;
            if (!heist.AuctionRunning && !heist.Stolen) return;
            SendAll();
        }

        /// <summary>Send every NPC to its spot now (also handy for tests).</summary>
        public void SendAll()
        {
            sent = true;
            if (places == null) return;
            foreach (var p in places)
            {
                if (p == null || p.npc == null || p.spot == null) continue;
                // Same delay on every machine: seeded from the NPC's name.
                int h = 7;
                unchecked { foreach (char c in p.npc.name) h = h * 31 + c; }
                float t = (h & 0x3ff) / 1023f;
                p.npc.SendToSpot(p.spot, Mathf.Lerp(startDelay.x, startDelay.y, t));
            }
        }
    }
}
