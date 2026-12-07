using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// "Shotgun" — the storm bellows: no pellets. Each shot lets out one blast of compressed storm air, a cone in front
    /// of the player (half-angle <see cref="coneAngle"/>, <see cref="blastRange"/> deep) that shows as square frames
    /// of glowing cubes rushing out of the square horn (<see cref="ShotgunBlastEffect"/>). Everything in the cone that
    /// the blast can reach (nothing solid in between) is hit once: full damage up to <see cref="fullDamageRange"/>,
    /// falling off to <see cref="minDamage"/> at the far end, with a shove that is huge up close and weak far out.
    /// It also tears apart enemy bolts flying in the cone, and fired straight down at the ground close below it throws
    /// the shooter up (a blast jump). 10 charges, one comes back every few seconds (<see cref="RegeneratingAmmo"/>).
    /// The shooter finds the targets and reports them; the server checks each one and works out the damage from its own
    /// distance, so the falloff can't be cheated. Everyone sees the blast.
    /// </summary>
    public class ShotgunWeapon : PlayerWeapon
    {
        const int MaxTargets = 16;

        [SerializeField] RegeneratingAmmo shells = new RegeneratingAmmo(10, 2f);
        [Tooltip("Damage up close (up to Full Damage Range).")]
        [SerializeField] int maxDamage = 6;
        [Tooltip("Damage at the far end of the blast.")]
        [SerializeField] int minDamage = 1;
        [SerializeField] float fullDamageRange = 2.5f;
        [Tooltip("How far the blast reaches.")]
        [SerializeField] float blastRange = 7.5f;
        [Tooltip("Half-angle of the blast cone, degrees.")]
        [SerializeField] float coneAngle = 30f;
        [Tooltip("This close, anything in front of the player is hit even outside the cone (point blank).")]
        [SerializeField] float pointBlank = 1.3f;
        [Tooltip("Shove up close (1 = like the wrench); it falls off with the damage.")]
        [SerializeField] float blastPush = 2.6f;
        [SerializeField] float fireInterval = 0.75f;
        [Tooltip("Upward speed of a blast jump (fired steeply down with the ground close below). 0 = off.")]
        [SerializeField] float blastJumpSpeed = 9f;
        [Tooltip("Extra distance the server accepts between the shooter and what got hit.")]
        [SerializeField] float serverRangeTolerance = 2.5f;
        [SerializeField] Transform muzzle;
        [Tooltip("Old tracer material (sparks on hits).")]
        [SerializeField] Material tracerMaterial;

        PlayerTargeting targeting;
        PlayerMovement movement;
        float nextShotTime;
        readonly HashSet<Damageable> found = new();
        readonly List<Vector3> hitPoints = new();
        static readonly Collider[] s_Overlap = new Collider[64];

        public override WeaponId Id => WeaponId.Shotgun;
        public override string StatusText => shells.StatusText;
        public override int Damage => maxDamage;
        public override int AmmoMax => shells.Max;
        public override int Ammo => shells.Count;
        public override float RefillSeconds => shells.SecondsToNext;
        public override void AddAmmo(int amount) => shells.Add(amount);

        void Awake()
        {
            targeting = GetComponent<PlayerTargeting>();
            movement = GetComponent<PlayerMovement>();
        }

        void Update()
        {
            if (IsSpawned && IsOwner) shells.Tick(Time.deltaTime);
        }

        public override void TickAiming(bool firePressed, bool fireHeld)
        {
            if (!firePressed || Time.time < nextShotTime || !shells.TryUse()) return;
            nextShotTime = Time.time + fireInterval;
            Blast();
        }

        /// <summary>Damage at <paramref name="distance"/> metres from the player's axis.</summary>
        int DamageAt(float distance)
        {
            if (distance <= fullDamageRange) return maxDamage;
            float k = Mathf.InverseLerp(fullDamageRange, blastRange, distance);
            return Mathf.Max(minDamage, Mathf.RoundToInt(Mathf.Lerp(maxDamage, minDamage, k)));
        }

        /// <summary>How hard it shoves at that distance (1 up close).</summary>
        float PushAt(float distance) => Mathf.Lerp(1f, 0.25f, Mathf.InverseLerp(fullDamageRange * 0.5f, blastRange, distance));

        void Blast()
        {
            Vector3 from = muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.2f;
            // The cone starts on the player's own axis at muzzle height: point blank, the horn can already be inside the
            // enemy, and a ray never hits the collider it starts in. (Our own capsule is skipped.)
            Vector3 origin = new Vector3(transform.position.x, from.y, transform.position.z);
            Vector3 aim = (targeting.GetAimPoint() - origin).normalized;
            if (aim.sqrMagnitude < 0.5f) aim = transform.forward;

            found.Clear();
            hitPoints.Clear();
            float cos = Mathf.Cos(coneAngle * Mathf.Deg2Rad);
            int count = Physics.OverlapSphereNonAlloc(origin, blastRange, s_Overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count && found.Count < MaxTargets; i++)
            {
                var collider = s_Overlap[i];
                if (collider.GetComponentInParent<PlayerMovement>() != null || collider.GetComponentInParent<IEnemyTarget>() != null) continue;
                var target = collider.GetComponentInParent<Damageable>();
                if (target == null || found.Contains(target) || !target.IsSpawned || target.IsDead) continue;

                Vector3 point = collider.ClosestPoint(origin);
                Vector3 to = point - origin;
                float distance = to.magnitude;
                if (distance > blastRange) continue;
                if (distance > 0.05f)
                {
                    float along = Vector3.Dot(to / distance, aim);
                    bool inCone = along >= cos || (distance <= pointBlank && along > 0.2f);
                    if (!inCone) continue;
                    if (Blocked(origin, point, target)) continue;
                }
                found.Add(target);
                hitPoints.Add(point);
                HitRpc(target.NetworkObject, aim);
            }

            if (blastJumpSpeed > 0f && movement != null && aim.y < -0.6f
                && Physics.Raycast(origin, aim, out RaycastHit ground, 2.6f, ~0, QueryTriggerInteraction.Ignore)
                && ground.collider.GetComponentInParent<PlayerMovement>() == null)
            {
                // Fired at the floor right below: the blast throws the shooter up and a little back.
                Vector3 back = Vector3.ProjectOnPlane(-aim, Vector3.up) * 2f;
                movement.ApplyKnockback(Vector3.up * blastJumpSpeed + back, 0.15f);
            }

            ShredRpc(origin, aim);
            var points = hitPoints.ToArray();
            ShowBlast(from, aim, points);
            ShotRpc(from, aim, points);
        }

        /// <summary>Something solid (not a player, not the target itself) between the blast and that point.</summary>
        static bool Blocked(Vector3 from, Vector3 to, Damageable target)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude - 0.05f;
            if (distance <= 0f) return false;
            foreach (var hit in Physics.RaycastAll(from, delta.normalized, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<PlayerMovement>() != null) continue;
                var other = hit.collider.GetComponentInParent<Damageable>();
                if (other == target) continue;
                if (other != null) continue;   // another enemy or crate in front doesn't shield it: the blast is wide
                var body = hit.collider.attachedRigidbody;
                if (body != null && !body.isKinematic) continue;   // loose debris
                return true;
            }
            return false;
        }

        void ShowBlast(Vector3 from, Vector3 aim, Vector3[] hits)
        {
            NotifyAttack();
            if (!ShotgunBlastEffect.Play(from, aim, blastRange, coneAngle))
                ShotEffects.Spawn(from, from + aim * 0.3f, tracerMaterial);   // the effect isn't built: at least a flash
            SoundManager.PlayImpact(ImpactSound.GasBurst, from, 1f);
            foreach (var point in hits)
            {
                ShotEffects.Sparks(point, tracerMaterial, 6);
                SoundManager.PlayImpact(ImpactSound.BulletHit, point, 0.8f);
            }
        }

        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        void ShotRpc(Vector3 from, Vector3 aim, Vector3[] hits) => ShowBlast(from, aim, hits);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void HitRpc(NetworkObjectReference targetRef, Vector3 aim)
        {
            if (!targetRef.TryGet(out NetworkObject targetObject) || !targetObject.TryGetComponent(out Damageable target)) return;
            // The server's own distance decides the damage (nearest point of the target to the shooter's axis).
            Vector3 origin = transform.position + Vector3.up * 1.2f;
            float distance = Vector3.Distance(origin, targetObject.transform.position);
            foreach (var c in targetObject.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger) distance = Mathf.Min(distance, Vector3.Distance(origin, c.ClosestPoint(origin)));
            if (distance > blastRange + serverRangeTolerance) return;
            Vector3 push = Vector3.ProjectOnPlane(aim, Vector3.up).normalized * (blastPush * PushAt(distance));
            target.ApplyDamage(DamageAt(Mathf.Max(0f, distance - serverRangeTolerance * 0.5f)), push);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ShredRpc(Vector3 origin, Vector3 aim)
        {
            if (Vector3.Distance(origin, transform.position) > 4f) return;
            EnemyShooter.ServerShredBolts(origin, aim.normalized, blastRange, coneAngle);
        }
    }
}
