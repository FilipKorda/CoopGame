using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoopGame
{
    /// <summary>
    /// The player's loadout: the wrench (always the main weapon) plus one secondary weapon picked in the
    /// weapon select panel. Q / E choose which one is active. The rules:
    /// - Attack without aiming is always a wrench melee hit; if the secondary was active, the wrench becomes active.
    /// - Attack while aiming uses the active weapon: wrench → throw, secondary → that weapon.
    /// The inactive weapon is shown on the player's back. Loadout and active slot are replicated so everyone sees it.
    /// In levels with <see cref="WeaponLoadoutRules"/> only owned weapons (starting + picked up, see <see cref="Owns"/>)
    /// can be equipped; elsewhere every weapon is.
    /// </summary>
    [RequireComponent(typeof(PlayerMelee))]
    public class PlayerWeapons : NetworkBehaviour
    {
        public static PlayerWeapons Local { get; private set; }

        [Tooltip("Copy of the wrench shown on the back while a secondary weapon is in hand.")]
        [SerializeField] GameObject wrenchBackModel;

        readonly NetworkVariable<byte> secondaryId = new((byte)WeaponId.None,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> secondaryActive = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // Aiming, for the arm poses on every client (PlayerWeaponPose): 0 = not aiming, else 128 + aim pitch in degrees (+ = up).
        readonly NetworkVariable<byte> aimVisual = new(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // Weapons this player has picked up (bit = 1 << WeaponId). Only matters in levels with WeaponLoadoutRules.
        readonly NetworkVariable<ushort> pickedUpMask = new(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // Server: weapons unlocked "for the team" (a pickup that gives to everyone), so a player who joins or
        // respawns as a new object later gets them too. Belongs to one game: a new NetworkManager (back to the
        // menu and a new game) starts with nothing.
        static ushort s_TeamUnlocked;
        static NetworkManager s_TeamSession;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_TeamUnlocked = 0;
            s_TeamSession = null;
        }

        static ushort TeamUnlocked(NetworkManager manager)
        {
            if (s_TeamSession != manager)
            {
                s_TeamSession = manager;
                s_TeamUnlocked = 0;
            }
            return s_TeamUnlocked;
        }

        static ushort Bit(WeaponId id) => (ushort)(1 << (int)id);

        PlayerMelee melee;
        WrenchThrow wrenchThrow;
        PlayerTargeting targeting;
        PlayerHealth health;
        PlayerMovement movement;
        PlayerWeapon[] weapons;
        InputAction selectMainAction, selectSecondaryAction, attackAction;

        public WeaponId SecondaryId => (WeaponId)secondaryId.Value;
        public PlayerWeapon Secondary => Find(SecondaryId);
        public bool MainActive => !secondaryActive.Value || Secondary == null;
        public PlayerWeapon ActiveSecondary => MainActive ? null : Secondary;

        /// <summary>Whether the player is aiming (any weapon), on every client.</summary>
        public bool IsAimingForVisuals => IsOwner ? targeting != null && targeting.IsAiming : aimVisual.Value != 0;
        /// <summary>How far up (+) or down the player aims, in degrees, on every client.</summary>
        public float AimPitchForVisuals => IsOwner ? OwnerAimPitch() : aimVisual.Value != 0 ? aimVisual.Value - 128 : 0f;

        float OwnerAimPitch() => targeting != null ? Mathf.Clamp(Mathf.Asin(Mathf.Clamp(targeting.AimRay.direction.y, -1f, 1f)) * Mathf.Rad2Deg, -80f, 80f) : 0f;

        void Awake()
        {
            melee = GetComponent<PlayerMelee>();
            wrenchThrow = GetComponent<WrenchThrow>();
            targeting = GetComponent<PlayerTargeting>();
            health = GetComponent<PlayerHealth>();
            movement = GetComponent<PlayerMovement>();
            weapons = GetComponents<PlayerWeapon>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                ushort team = TeamUnlocked(NetworkManager);
                if (team != 0) pickedUpMask.Value |= team;
            }
            if (!IsOwner) return;
            Local = this;
            selectMainAction = InputSystem.actions.FindAction("Player/SelectMainWeapon", true);
            selectSecondaryAction = InputSystem.actions.FindAction("Player/SelectSecondaryWeapon", true);
            attackAction = InputSystem.actions.FindAction("Player/Attack", true);
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
        }

        // ---------- Owned weapons ----------

        /// <summary>
        /// Whether this player may use the weapon: always in levels without <see cref="WeaponLoadoutRules"/>,
        /// otherwise only the level's starting weapons and the ones picked up. Valid on every instance.
        /// </summary>
        public bool Owns(WeaponId id)
        {
            if (id == WeaponId.None || Find(id) == null) return false;
            var rules = WeaponLoadoutRules.Active;
            return rules == null || rules.IsStarting(id) || (pickedUpMask.Value & Bit(id)) != 0;
        }

        /// <summary>Whether this player has picked the weapon up (ignores starting weapons and unrestricted levels).</summary>
        public bool HasPickedUp(WeaponId id) => id != WeaponId.None && (pickedUpMask.Value & Bit(id)) != 0;

        /// <summary>
        /// Server: give this player a weapon (from a <see cref="WeaponPickup"/> or a <see cref="WeaponGrant"/>).
        /// <paramref name="announce"/>: if the player didn't own it yet, their screen shows "Nowa broń: X".
        /// </summary>
        public void ServerUnlock(WeaponId id, bool announce = false)
        {
            if (!IsServer || id == WeaponId.None) return;
            bool isNew = !Owns(id);
            pickedUpMask.Value = (ushort)(pickedUpMask.Value | Bit(id));
            if (announce && isNew) AnnounceUnlockRpc((byte)id);
        }

        /// <summary>Server: give the weapon to every connected player and to players who spawn later.</summary>
        public static void ServerUnlockForTeam(NetworkManager manager, WeaponId id, bool announce = false)
        {
            if (manager == null || !manager.IsServer || id == WeaponId.None) return;
            TeamUnlocked(manager);
            s_TeamUnlocked |= Bit(id);
            foreach (var client in manager.ConnectedClientsList)
                if (client.PlayerObject != null && client.PlayerObject.TryGetComponent(out PlayerWeapons weapons))
                    weapons.ServerUnlock(id, announce);
        }

        /// <summary>The weapons this player has picked up or been given (bit = 1 &lt;&lt; WeaponId).</summary>
        public ushort PickedUpMask => pickedUpMask.Value;

        /// <summary>Server: the weapons given to the whole team this game (bit = 1 &lt;&lt; WeaponId).</summary>
        public static ushort ServerTeamMask(NetworkManager manager) => manager != null && manager.IsServer ? TeamUnlocked(manager) : (ushort)0;

        /// <summary>Server, loading a save: the team owns these weapons (players who spawn later get them too). No "Nowa broń" notice.</summary>
        public static void ServerRestoreTeam(NetworkManager manager, ushort mask)
        {
            if (manager == null || !manager.IsServer) return;
            TeamUnlocked(manager);
            s_TeamUnlocked |= mask;
            foreach (var client in manager.ConnectedClientsList)
                if (client.PlayerObject != null && client.PlayerObject.TryGetComponent(out PlayerWeapons weapons) && weapons.IsSpawned)
                    weapons.pickedUpMask.Value |= mask;
        }

        // ---------- "Nowa broń" notice (owner) ----------

        const float AnnounceTime = 4.5f;
        readonly System.Collections.Generic.List<WeaponId> announceQueue = new();
        readonly System.Collections.Generic.List<WeaponId> announcedIds = new();
        string announceLanguage;
        string announceText;
        float announceStart = -100f;
        float hudFreeSince;
        GUIStyle announceStyle;

        // A cutscene (also while it waits for players behind a black screen), a level change or no level at all.
        static bool AnnounceBlocked =>
            CutsceneSystem.IsPlaying || (CutsceneSystem.Instance != null && CutsceneSystem.Instance.IsSpawned && CutsceneSystem.Instance.IsBusy)
            || PlayerSpawnPoints.Instance == null
            || (SceneFlow.Instance != null && (SceneFlow.Instance.IsTransitioning || SceneFlow.Instance.IsShowingInterlude));

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void AnnounceUnlockRpc(byte weaponId)
        {
            var id = (WeaponId)weaponId;
            if (!announceQueue.Contains(id)) announceQueue.Add(id);
        }

        // Shown once nothing covers the HUD: after the cutscene that gave it, or in the next level if the cutscene
        // leads there. Weapons given together show in one notice.
        void UpdateAnnounce()
        {
            if (AnnounceBlocked) hudFreeSince = Time.time;
            // A new level's opening cutscene starts a moment after the load: wait until the HUD stays free.
            if (announceQueue.Count == 0 || Time.time - hudFreeSince < 1.5f) return;
            if (Time.time - announceStart < AnnounceTime) return; // let the previous one finish
            announcedIds.Clear();
            announcedIds.AddRange(announceQueue);
            announceQueue.Clear();
            BuildAnnounceText();
            announceStart = Time.time;
        }

        // "Nowa broń: X" in the selected language (String Table UI); rebuilt if the language changes while it shows.
        void BuildAnnounceText()
        {
            var names = new System.Text.StringBuilder();
            foreach (var id in announcedIds)
            {
                if (names.Length > 0) names.Append(", ");
                names.Append(WeaponCatalog.NameOf(id));
            }
            announceText = L10n.Format(announcedIds.Count > 1 ? "notice.newWeapons" : "notice.newWeapon", names)
                + "\n<size=70%>" + L10n.Get("notice.weaponWheelHint") + "</size>";
            announceLanguage = L10n.Code;
        }

        void OnGUI()
        {
            if (!IsOwner || announceText == null) return;
            float t = (Time.time - announceStart) / AnnounceTime;
            if (t >= 1f || AnnounceBlocked) return;
            if (announceLanguage != L10n.Code) BuildAnnounceText();
            int h = Screen.height;
            announceStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true, fontStyle = FontStyle.Bold };
            announceStyle.fontSize = Mathf.Max(18, h / 24);
            string text = announceText.Replace("70%", Mathf.Max(13, h / 42).ToString());
            float alpha = t < 0.08f ? t / 0.08f : t > 0.8f ? (1f - t) / 0.2f : 1f;
            var rect = new Rect(0f, h * 0.18f, Screen.width, h * 0.16f);
            GUI.color = new Color(0f, 0f, 0f, 0.8f * alpha);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, announceStyle);
            GUI.color = new Color(1f, 0.85f, 0.35f, alpha);
            GUI.Label(rect, text, announceStyle);
            GUI.color = Color.white;
        }

        // ---------- Owner API ----------

        /// <summary>Owner: put a weapon in the secondary slot (replacing the old one) and switch to it.</summary>
        public void EquipSecondary(WeaponId id)
        {
            if (!IsOwner || !Owns(id)) return;
            secondaryId.Value = (byte)id;
            secondaryActive.Value = true;
        }

        public void SelectMain()
        {
            if (IsOwner && secondaryActive.Value) secondaryActive.Value = false;
        }

        public void SelectSecondary()
        {
            if (IsOwner && Secondary != null && !secondaryActive.Value) secondaryActive.Value = true;
        }

        void Update()
        {
            if (IsSpawned && IsOwner && PlayerSpawnPoints.Instance != null) UpdateOwner();
            if (IsSpawned && IsOwner) UpdateAnnounce();
        }

        void UpdateOwner()
        {
            byte aim = targeting.IsAiming ? (byte)Mathf.Clamp(128 + Mathf.RoundToInt(OwnerAimPitch() * 0.5f) * 2, 1, 255) : (byte)0;
            if (aimVisual.Value != aim) aimVisual.Value = aim;

            // Entered a level that restricts weapons with one equipped that isn't owned here: put it away.
            if (SecondaryId != WeaponId.None && !Owns(SecondaryId))
            {
                secondaryId.Value = (byte)WeaponId.None;
                secondaryActive.Value = false;
            }

            if (selectMainAction.WasPressedThisFrame()) SelectMain();
            if (selectSecondaryAction.WasPressedThisFrame()) SelectSecondary();

            var active = ActiveSecondary;
            bool meleeActive = active != null && active.IsMelee;

            // Lock-on only for weapons that use it (wrench throw, grenade); the pistol fires where you point.
            // Only the wrench locks beam sockets (it grabs them). Melee weapons don't aim at all.
            targeting.LockOnEnabled = MainActive || (active != null && active.UsesLockOn);
            targeting.GraspablesLockable = MainActive;
            targeting.LockRangeOverride = active != null ? active.LockRange : 0f;
            targeting.MaxLocks = active != null ? active.MaxLocks : 1;
            targeting.AimAllowed = !meleeActive;

            foreach (var weapon in weapons)
                if (weapon.Id == SecondaryId) weapon.TickEquipped();

            if (active == null) return;

            bool canAttack = !GameplayUI.IsMenuOpen && (health == null || health.IsAlive)
                && !movement.IsSwimming && !movement.IsHanging && !movement.IsSlamming;
            if (meleeActive)
            {
                // Melee secondary: plain Attack swings it; the game stays on this weapon (no switch back to the wrench).
                if (canAttack && attackAction.WasPressedThisFrame()) active.MeleeAttack();
            }
            else if (targeting.IsAiming)
            {
                active.TickAiming(canAttack && attackAction.WasPressedThisFrame(), canAttack && attackAction.IsPressed());
            }
        }

        // ---------- Visuals (every client) ----------

        void LateUpdate()
        {
            bool wrenchHome = wrenchThrow == null || wrenchThrow.HasWrench;
            SetActive(melee.WeaponPivot.gameObject, MainActive && wrenchHome);
            if (wrenchBackModel != null) SetActive(wrenchBackModel, !MainActive && wrenchHome);

            foreach (var weapon in weapons)
            {
                bool equipped = weapon.Id == SecondaryId;
                weapon.SetModels(inHand: equipped && !MainActive, onBack: equipped && MainActive);
            }
        }

        static void SetActive(GameObject go, bool active)
        {
            if (go.activeSelf != active) go.SetActive(active);
        }

        // ---------- Ammo pickups ----------

        /// <summary>Most ammo the given weapon holds (0 = no such weapon or it uses none). Valid on every instance.</summary>
        public int AmmoMaxOf(WeaponId id)
        {
            var weapon = Find(id);
            return weapon != null ? weapon.AmmoMax : 0;
        }

        /// <summary>
        /// Server → owner: ammo from a pickup (<see cref="AmmoRefillPanel"/>). Ammo is owner-side state, so the server
        /// only decides how much and tells the owner. Works whether or not that weapon is equipped right now.
        /// </summary>
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        public void GiveAmmoRpc(byte weaponId, int amount)
        {
            var weapon = Find((WeaponId)weaponId);
            if (weapon != null && amount > 0) weapon.AddAmmo(amount);
        }

        PlayerWeapon Find(WeaponId id)
        {
            if (id == WeaponId.None || weapons == null) return null;
            foreach (var weapon in weapons)
                if (weapon.Id == id) return weapon;
            return null;
        }
    }
}
