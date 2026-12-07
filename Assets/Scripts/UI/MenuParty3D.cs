using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// Party panel "GRUPA" of the 3D title screen (MainMenu scene), so the game needs no separate lobby scene.
    /// "GRAJ WE DWOJE (CO-OP)" opens it (<see cref="MainMenu3D"/>): two slots (portrait of the character, name, readiness
    /// lamp), and under them "ZAPROŚ ZNAJOMEGO" (creates the lobby, shows its code to send) or "MAM KOD" (type the
    /// friend's code: a request to join). The host who sent the code gets "X chce dołączyć" with AKCEPTUJ / ODRZUĆ;
    /// the accepted player id is the session property "guest", a refused one is taken out of the lobby. While the panel is open the signpost shows "GOTOWY" and "WYJDŹ"
    /// (leave the party) instead of "WYJŚĆ"; once both players are ready "GRAJ WE DWOJE (CO-OP)" turns into "NOWA GRA",
    /// which takes both into the game (the host starts it; the other player's click asks the host).
    /// The lobby and the Relay connection are <see cref="NetworkBootstrap"/>'s (its NetworkManager is in this scene).
    /// Lobby player data: ready, body (character: each player a different one), nick, start; session data: guest.
    /// The UI is built in the editor by <see cref="BuildUI"/>.
    /// </summary>
    public class MenuParty3D : MonoBehaviour
    {
        const string ReadyKey = "ready", BodyKey = "body", NickKey = "nick", StartKey = "start", SaveKey = "save";
        // The character last picked on this machine (shared with the bootstrap scene's LobbyMenu).
        const string BodyPrefKey = "CoopGame.Character";
        const int BodyCount = 2;

        [Serializable]
        public class Slot
        {
            public GameObject plate;
            public RawImage portrait;
            public TMP_Text unknown, name;
            public Image lamp;
            public GameObject lampFrame;
        }

        [Tooltip("The part that grows when the panel opens (its pivot at the bottom).")]
        public Transform body;
        public Canvas canvas;
        [Header("Signpost")]
        public MenuButton3D playButton;
        public MenuButton3D readyButton, leaveButton, quitButton;
        static string ReadyText => L10n.Get("menu.ready");
        static string NotReadyText => L10n.Get("menu.notReady");
        [Header("Panel")]
        public Slot[] slots;
        [Tooltip("Portraits per character (PlayerBody index: 0 man, 1 woman).")]
        public Texture[] portraits;
        public GameObject actionsRow, codeRow, joinRow, confirmRow;
        public TMP_Text codeText, confirmText, hintText, statusText;
        public TMP_InputField codeInput;
        public Button inviteButton, haveCodeButton, copyButton, joinButton, joinCancelButton, yesButton, noButton;
        public float growTime = 0.4f;
        [Header("Podium")]
        [Tooltip("The heroes on the podium per character (PlayerBody index: 0 man, 1 woman). Only this player's stands " +
                 "there; the other one comes up once a second player is in the party. Empty: found by name.")]
        public Transform[] heroes;
        public float heroPopTime = 0.45f;
        float[] heroShow;
        Vector3[] heroScale;

        public static readonly Color ReadyColor = new Color(0.4f, 0.86f, 0.36f), WaitColor = new Color(0.95f, 0.68f, 0.18f);

        enum Mode { Actions, Join }
        const string GuestKey = "guest";

        public bool IsOpen { get; private set; }
        /// <summary>True while the code field has the keyboard (the menu keys must not react then).</summary>
        public bool IsTyping => codeInput != null && codeInput.isFocused;

        NetworkBootstrap bootstrap;
        Mode mode;
        string rejectedId, announcedGuest;
        float grow;
        bool saving, startRequested, startFromSave, hadSession, leaving, rejecting, wasWaitingGuest;
        string hostSaveText; // host: this machine's save, as the lobby shows it to the other player
        bool startSent, noSaveShown;
        int sentBody = -1;
        readonly Dictionary<string, string> known = new Dictionary<string, string>(); // player id -> shown name

        void Awake()
        {
            inviteButton.onClick.AddListener(OnInvite);
            haveCodeButton.onClick.AddListener(() => SetMode(Mode.Join));
            copyButton.onClick.AddListener(OnCopy);
            joinButton.onClick.AddListener(OnJoin);
            joinCancelButton.onClick.AddListener(() => SetMode(Mode.Actions));
            yesButton.onClick.AddListener(OnAcceptGuest);
            noButton.onClick.AddListener(OnRejectGuest);
            foreach (var b in new[] { inviteButton, haveCodeButton, copyButton, joinButton }) b.onClick.AddListener(() => SoundManager.PlayUi(UiSound.Click));
            joinCancelButton.onClick.AddListener(() => SoundManager.PlayUi(UiSound.Back));
            yesButton.onClick.AddListener(() => SoundManager.PlayUi(UiSound.Confirm));
            noButton.onClick.AddListener(() => SoundManager.PlayUi(UiSound.Cancel));
            codeInput.onSubmit.AddListener(_ => OnJoin());
            grow = 0f;
            body.localScale = new Vector3(1f, 0f, 1f);
            body.gameObject.SetActive(false);
            ShowSigns(false);

            if (heroes == null || heroes.Length < BodyCount)
                heroes = new[] { "Hero Male", "Hero Female" }.Select(n => GameObject.Find(n)?.transform).ToArray();
            heroShow = new float[heroes.Length];
            heroScale = heroes.Select(h => h != null ? h.localScale : Vector3.one).ToArray();
            RefreshHeroes(null, true);
        }

        // The podium: this player's hero alone, both once the other player is in the party (accepted by the host).
        void RefreshHeroes(ISession session, bool snap = false)
        {
            int mine = session?.CurrentPlayer is { } me && Body(me) >= 0 ? Body(me) : DefaultBody(-1);
            bool duo = session != null && Accepted(session);
            for (int i = 0; i < heroes.Length; i++)
            {
                var hero = heroes[i];
                if (hero == null) continue;
                bool show = duo || i == mine;
                heroShow[i] = snap ? (show ? 1f : 0f) : Mathf.MoveTowards(heroShow[i], show ? 1f : 0f, Time.unscaledDeltaTime / heroPopTime);
                float t = heroShow[i];
                float s = show ? 1f + 2.7f * Mathf.Pow(t - 1f, 3f) + 1.7f * Mathf.Pow(t - 1f, 2f) : t * t; // pops up (ease out back), shrinks away
                hero.localScale = heroScale[i] * Mathf.Max(0.0001f, s);
                if (hero.gameObject.activeSelf != t > 0f) hero.gameObject.SetActive(t > 0f);
            }
        }

        // ---------- Open / close (MainMenu3D) ----------

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            body.gameObject.SetActive(true);
            SetMode(Mode.Actions);
            ShowSigns(true);
            MenuChat.Post("GRUPA", L10n.Get("chat.party.inviteOrJoin"), MenuChat.HintColor);
        }

        /// <summary>"WYJDŹ": leave the lobby (if any) and close the panel.</summary>
        public void Leave()
        {
            if (Session != null)
            {
                leaving = true;
                Bootstrap.LeaveLobby();
                MenuChat.Post("GRUPA", L10n.Get("chat.party.youLeave"), MenuChat.SystemColor);
            }
            IsOpen = false;
            ShowSigns(false);
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>"GOTOWY" / "NIE GOTOWY".</summary>
        public async void ToggleReady()
        {
            var session = Session;
            if (session?.CurrentPlayer == null)
            {
                MenuChat.Post("GRUPA", L10n.Get("chat.party.inviteFirst"), MenuChat.HintColor);
                return;
            }
            if (Waiting(session))
            {
                MenuChat.Post("GRUPA", session.IsHost ? L10n.Get("chat.party.answerRequest")
                    : L10n.Get("chat.party.waitForHost"), MenuChat.HintColor);
                return;
            }
            if (saving) return;
            bool ready = !IsReady(session.CurrentPlayer);
            SoundManager.PlayUi(ready ? UiSound.Confirm : UiSound.Cancel);
            saving = true;
            try
            {
                session.CurrentPlayer.SetProperty(ReadyKey, new PlayerProperty(ready ? "1" : "0", VisibilityPropertyOptions.Member));
                if (!ready) session.CurrentPlayer.SetProperty(StartKey, new PlayerProperty("0", VisibilityPropertyOptions.Member));
                await session.SaveCurrentPlayerDataAsync();
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { saving = false; }
        }

        /// <summary>Both ready and connected: "NOWA GRA" / "KONTYNUUJ" start the game.</summary>
        public bool CanStart => Session is { } s && AllReady(s) && Connected(s);

        /// <summary>In a party as the other player (not the host): "KONTYNUUJ" belongs to the host only.</summary>
        public bool IsGuest => Session is { } s && !s.IsHost;

        /// <summary>
        /// The save "KONTYNUUJ" continues ("Akt 2 · ..."), or null: the host's save, because the host runs the game. In a
        /// party the other player sees it through the lobby (player data "save"); outside one it is this machine's own.
        /// </summary>
        public string ContinueInfo
        {
            get
            {
                var session = Session;
                if (session == null || session.IsHost) return LocalSaveText();
                var host = session.Players.FirstOrDefault(p => p.Id == session.Host);
                string text = host != null ? Prop(host, SaveKey) : null;
                return string.IsNullOrEmpty(text) ? null : text;
            }
        }

        // This machine's save, read once per menu visit (it only changes in a game).
        string LocalSaveText()
        {
            hostSaveText ??= SaveData.Load() is { } save ? $"{save.Describe()} ({save.savedAt})" : "";
            return hostSaveText.Length > 0 ? hostSaveText : null;
        }

        /// <summary>
        /// "NOWA GRA" / "KONTYNUUJ" (<paramref name="fromSave"/>): the host starts the game; the other player can only
        /// ask for a new game (lobby data "start" = 1). "KONTYNUUJ" belongs to the host alone.
        /// </summary>
        public async void StartGame(bool fromSave = false)
        {
            var session = Session;
            if (session == null || !CanStart) return;
            if (session.IsHost) { startRequested = true; startFromSave = fromSave; return; }
            if (fromSave || saving) return; // "KONTYNUUJ" belongs to the host only
            saving = true;
            try
            {
                session.CurrentPlayer.SetProperty(StartKey, new PlayerProperty("1", VisibilityPropertyOptions.Member));
                await session.SaveCurrentPlayerDataAsync();
                MenuChat.Post("GRUPA", L10n.Get("chat.party.waitForStart"), MenuChat.SystemColor);
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { saving = false; }
        }

        void ShowSigns(bool party)
        {
            if (readyButton != null) readyButton.gameObject.SetActive(party);
            if (leaveButton != null) leaveButton.gameObject.SetActive(party);
            if (quitButton != null) quitButton.gameObject.SetActive(!party);
            if (!party && readyButton != null && readyButton.label != null) readyButton.label.text = ReadyText;
        }

        void SetMode(Mode m)
        {
            mode = m;
            if (m == Mode.Join)
            {
                codeInput.text = "";
                codeInput.ActivateInputField();
            }
            if (Bootstrap != null) Bootstrap.ClearStatus();
        }

        // ---------- State ----------

        NetworkBootstrap Bootstrap
        {
            get
            {
                if (bootstrap == null) bootstrap = FindAnyObjectByType<NetworkBootstrap>();
                return bootstrap;
            }
        }

        ISession Session => Bootstrap != null ? Bootstrap.Session : null;

        void Update()
        {
            grow = Mathf.MoveTowards(grow, IsOpen ? 1f : 0f, Time.unscaledDeltaTime / growTime);
            float s = IsOpen ? 1f + 2.4f * Mathf.Pow(grow - 1f, 3f) + 1.4f * Mathf.Pow(grow - 1f, 2f) : grow * grow; // ease out back
            body.localScale = new Vector3(Mathf.Lerp(0.7f, 1f, s), Mathf.Max(0.0001f, s), 1f);
            RefreshHeroes(Session);
            if (!IsOpen)
            {
                if (grow <= 0f && body.gameObject.activeSelf) body.gameObject.SetActive(false);
                return;
            }

            var session = Session;
            WatchMembers(session);
            if (session != null) KeepMyData(session);

            RefreshSlots(session);
            RefreshBottom(session);

            if (readyButton != null && readyButton.label != null)
                readyButton.label.text = session?.CurrentPlayer != null && IsReady(session.CurrentPlayer) ? NotReadyText : ReadyText;

            // host: start once both are ready and connected, on its own click or the other player's request
            if (session != null && session.IsHost && CanStart && !startSent)
            {
                string request = startRequested ? (startFromSave ? "2" : "1")
                    : session.Players.Where(p => p.Id != session.Host).Select(p => Prop(p, StartKey)).FirstOrDefault(v => v == "1"); // the other player can only ask for a new game
                startRequested = false;
                if (request == "2")
                {
                    // "KONTYNUUJ": the level and everything else come from this machine's save.
                    GameSave.PendingLoad = SaveData.Load();
                    if (GameSave.PendingLoad == null)
                    {
                        if (!noSaveShown) MenuChat.Post("GRUPA", L10n.Get("chat.party.noSave"), MenuChat.HintColor);
                        noSaveShown = true;
                        request = null;
                    }
                }
                else if (request == "1") GameSave.PendingLoad = null;
                if (request != null)
                {
                    MenuChat.Post("GRUPA", request == "2" ? L10n.Format("chat.party.loading", GameSave.PendingLoad.Describe()) : L10n.Get("chat.party.starting"), MenuChat.SystemColor);
                    startSent = true;
                    Bootstrap.StartGameFromLobby();
                }
            }
        }

        // Join / leave messages on the chat board, and the party gone (the host left).
        void WatchMembers(ISession session)
        {
            if (session == null)
            {
                if (hadSession && !leaving)
                    MenuChat.Post("GRUPA", wasWaitingGuest ? L10n.Get("party.refused") : L10n.Get("chat.party.disbanded"), MenuChat.HintColor);
                hadSession = false;
                leaving = false;
                wasWaitingGuest = false;
                announcedGuest = rejectedId = null;
                known.Clear();
                startRequested = false;
                startSent = false;
                return;
            }
            if (!hadSession)
            {
                hadSession = true;
                mode = Mode.Actions;
                foreach (var (p, i) in session.Players.Select((p, i) => (p, i))) known[p.Id] = DisplayName(p, i); // already there: no message
                if (session.IsHost) MenuChat.Post("GRUPA", L10n.Format("chat.party.created", session.Code), MenuChat.SystemColor);
                else MenuChat.Post("GRUPA", L10n.Get("chat.party.requestSent"), MenuChat.SystemColor);
            }
            wasWaitingGuest = !session.IsHost && !Accepted(session);
            var players = session.Players;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                string name = DisplayName(p, i);
                if (!known.ContainsKey(p.Id))
                {
                    if (p.Id != session.CurrentPlayer?.Id)
                    {
                        MenuChat.Post("GRUPA", Accepted(session) ? L10n.Format("chat.party.joins", name) : L10n.Format("chat.party.wantsToJoin", name), MenuChat.SystemColor);
                        SoundManager.PlayUi(UiSound.Notify);
                    }
                    known[p.Id] = name;
                }
                else known[p.Id] = name; // the nick may come later
            }
            // the host accepted the guest
            var guest = Guest(session);
            if (guest != null && Accepted(session) && announcedGuest != guest.Id)
            {
                announcedGuest = guest.Id;
                if (session.IsHost) MenuChat.Post("GRUPA", L10n.Format("chat.party.joinsClickReady", known[guest.Id]), MenuChat.SystemColor);
                else
                {
                    MenuChat.Post("GRUPA", L10n.Get("chat.party.accepted"), MenuChat.SystemColor);
                    SoundManager.PlayUi(UiSound.Notify);
                }
            }
            foreach (var id in known.Keys.ToList())
                if (players.All(p => p.Id != id))
                {
                    if (id == rejectedId) rejectedId = null; // already said
                    else MenuChat.Post("GRUPA", L10n.Format("chat.party.leaves", known[id]), MenuChat.HintColor);
                    known.Remove(id);
                    if (id == announcedGuest) announcedGuest = null;
                }
        }

        // This player's lobby data: a character (the last one picked here if free, never the other player's) and the nick.
        void KeepMyData(ISession session)
        {
            var me = session.CurrentPlayer;
            if (me == null || saving) return;
            int mine = Body(me);
            var other = session.Players.FirstOrDefault(p => p.Id != me.Id);
            int theirs = other != null ? Body(other) : -1;
            int want = mine;
            if (mine < 0) want = DefaultBody(theirs);
            else if (mine == theirs && !session.IsHost) want = (theirs + 1) % BodyCount; // the host keeps its pick
            string nick = Bootstrap.DesiredPlayerName;
            if (want != mine || Prop(me, NickKey) == null || (session.IsHost && (Prop(me, SaveKey) ?? "") != (LocalSaveText() ?? ""))) SaveMyData(session, want, nick);
            if (mine >= 0 && mine != sentBody)
            {
                sentBody = mine;
                PlayerBody.ChooseLocal(mine);
            }
        }

        async void SaveMyData(ISession session, int body, string nick)
        {
            saving = true;
            try
            {
                session.CurrentPlayer.SetProperty(BodyKey, new PlayerProperty(body.ToString(), VisibilityPropertyOptions.Member));
                session.CurrentPlayer.SetProperty(NickKey, new PlayerProperty(nick ?? "", VisibilityPropertyOptions.Member));
                // the host's save, shown to the other player (only the host can continue it)
                if (session.IsHost) session.CurrentPlayer.SetProperty(SaveKey, new PlayerProperty(LocalSaveText() ?? "", VisibilityPropertyOptions.Member));
                await session.SaveCurrentPlayerDataAsync();
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { saving = false; }
        }

        static int DefaultBody(int taken)
        {
            int preferred = PlayerPrefs.GetInt(BodyPrefKey, 0);
            if (preferred < 0 || preferred >= BodyCount) preferred = 0;
            return preferred != taken ? preferred : (preferred + 1) % BodyCount;
        }

        void RefreshSlots(ISession session)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (session == null)
                {
                    // alone, no lobby yet: this player in the first slot
                    if (i == 0) Fill(slot, NameOrDefault(Bootstrap != null ? Bootstrap.DesiredPlayerName : "", 0) + You, DefaultBody(-1), false);
                    else Empty(slot);
                    continue;
                }
                var players = session.Players;
                if (i >= players.Count) { Empty(slot); continue; }
                var p = players[i];
                bool waiting = p.Id != session.Host && !Accepted(session);
                Fill(slot, DisplayName(p, i) + (p.Id == session.CurrentPlayer?.Id ? You : "") + (waiting ? WaitingTag : ""), Body(p), IsReady(p));
                if (waiting) slot.lampFrame.SetActive(false);
            }
        }

        static string You => $" <size=70%><color=#A89C84>({L10n.Get("party.you")})</color></size>";
        static string WaitingTag => $" <size=60%><color=#E8B04A>{L10n.Get("party.waitingTag")}</color></size>";

        void Fill(Slot slot, string name, int body, bool ready)
        {
            slot.name.text = name;
            slot.name.fontStyle = FontStyles.Bold;
            slot.name.color = new Color(0.95f, 0.92f, 0.85f);
            bool known = body >= 0 && body < portraits.Length && portraits[body] != null;
            slot.portrait.gameObject.SetActive(known);
            if (known) slot.portrait.texture = portraits[body];
            slot.unknown.gameObject.SetActive(!known);
            slot.lampFrame.SetActive(true);
            slot.lamp.color = ready ? ReadyColor : WaitColor;
        }

        static void Empty(Slot slot)
        {
            slot.name.text = L10n.Get("party.freeSlot");
            slot.name.fontStyle = FontStyles.Italic;
            slot.name.color = new Color(0.62f, 0.6f, 0.56f);
            slot.portrait.gameObject.SetActive(false);
            slot.unknown.gameObject.SetActive(true);
            slot.lampFrame.SetActive(false);
        }

        void RefreshBottom(ISession session)
        {
            bool busy = Bootstrap != null && Bootstrap.IsBusy;
            bool full = session != null && session.Players.Count >= session.MaxPlayers;
            var guest = session != null ? Guest(session) : null;
            bool waiting = guest != null && !Accepted(session);
            // the host decides about the player who typed the code (not while refusing them)
            bool asking = waiting && session.IsHost && !rejecting && guest.Id != rejectedId;
            actionsRow.SetActive(session == null && mode == Mode.Actions);
            joinRow.SetActive(session == null && mode == Mode.Join);
            confirmRow.SetActive(asking);
            codeRow.SetActive(session != null && session.IsHost && guest == null);
            hintText.gameObject.SetActive(full && !asking);
            inviteButton.interactable = haveCodeButton.interactable = joinButton.interactable = !busy && Bootstrap != null;
            yesButton.interactable = noButton.interactable = !saving && !rejecting;

            if (session != null)
            {
                codeText.text = session.Code ?? "...";
                if (asking) confirmText.text = L10n.Format("party.confirm", $"<b>{known.GetValueOrDefault(guest.Id, L10n.Get("party.friend"))}</b>");
                if (full)
                    hintText.text = waiting ? L10n.Get(session.IsHost ? "party.hint.rejecting" : "party.hint.requestSent")
                        : !AllReady(session) ? L10n.Get("party.hint.clickReady")
                        : !Connected(session) ? L10n.Get("party.hint.connecting")
                        : L10n.Get(session.IsHost ? "party.hint.allReadyHost" : "party.hint.allReadyGuest");
            }
            string status = Bootstrap != null ? Bootstrap.Status : L10n.Get("party.status.noNetwork");
            if (string.IsNullOrEmpty(status) && session != null && guest == null) status = L10n.Get("party.status.waitingForFriend");
            statusText.text = status;
        }

        // ---------- Panel buttons ----------

        async void OnInvite()
        {
            if (Bootstrap == null || Bootstrap.IsBusy) return;
            Bootstrap.ClearStatus();
            await Bootstrap.CreateLobby();
        }

        void OnCopy()
        {
            var code = Session?.Code;
            if (string.IsNullOrEmpty(code)) return;
            GUIUtility.systemCopyBuffer = code;
            MenuChat.Post("GRUPA", L10n.Format("chat.party.copied", code), MenuChat.SystemColor);
        }

        /// <summary>"DOŁĄCZ": enters the friend's lobby as a request; the host accepts or refuses it.</summary>
        void OnJoin() => JoinWithCode(codeInput.text);

        /// <summary>Asks to join the group with this code (also for tests).</summary>
        public async void JoinWithCode(string code)
        {
            code = CleanCode(code);
            if (code.Length == 0 || Bootstrap == null || Bootstrap.IsBusy) return;
            if (!IsOpen) Open();
            await Bootstrap.JoinLobby(code);
            mode = Session == null ? Mode.Join : Mode.Actions; // failed: the status says why
        }

        /// <summary>Host: "AKCEPTUJ" – the player who asked becomes the guest (session property).</summary>
        async void OnAcceptGuest()
        {
            var session = Session;
            var guest = session != null && session.IsHost ? Guest(session) : null;
            if (guest == null || saving || rejecting) return;
            saving = true;
            try
            {
                var host = session.AsHost();
                host.SetProperty(GuestKey, new SessionProperty(guest.Id, VisibilityPropertyOptions.Member));
                await host.SavePropertiesAsync();
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { saving = false; }
        }

        /// <summary>Host: "ODRZUĆ" – the player who asked is taken out of the lobby.</summary>
        async void OnRejectGuest()
        {
            var session = Session;
            var guest = session != null && session.IsHost ? Guest(session) : null;
            if (guest == null || saving || rejecting) return;
            rejecting = true;
            rejectedId = guest.Id;
            MenuChat.Post("GRUPA", L10n.Format("chat.party.rejected", known.GetValueOrDefault(guest.Id, L10n.Get("party.friend"))), MenuChat.HintColor);
            try { await Bootstrap.RemoveFromLobby(guest.Id); }
            finally { rejecting = false; }
        }

        // ---------- Lobby data ----------

        /// <summary>The player who joined with the code (not the host), or null.</summary>
        static IReadOnlyPlayer Guest(ISession session) => session.Players.FirstOrDefault(p => p.Id != session.Host);

        /// <summary>The host accepted the guest's request.</summary>
        static bool Accepted(ISession session)
        {
            var guest = Guest(session);
            return guest != null && session.Properties != null && session.Properties.TryGetValue(GuestKey, out var v) && v?.Value == guest.Id;
        }

        /// <summary>Someone asked to join and the host has not answered yet.</summary>
        static bool Waiting(ISession session) => Guest(session) != null && !Accepted(session);

        static string Prop(IReadOnlyPlayer player, string key) =>
            player.Properties != null && player.Properties.TryGetValue(key, out var p) ? p?.Value : null;

        static bool IsReady(IReadOnlyPlayer player) => Prop(player, ReadyKey) == "1";

        static int Body(IReadOnlyPlayer player) =>
            int.TryParse(Prop(player, BodyKey), out int b) && b >= 0 && b < BodyCount ? b : -1;

        static bool AllReady(ISession session) =>
            session.Players.Count >= session.MaxPlayers && Accepted(session) && session.Players.All(IsReady);

        // Relay: the other player has to be connected to the host's game before the level loads.
        bool Connected(ISession session)
        {
            var nm = Bootstrap != null ? Bootstrap.Network : null;
            if (nm == null) return false;
            if (!session.IsHost) return nm.IsConnectedClient;
            return nm.IsServer && nm.ConnectedClientsIds.Count >= session.Players.Count;
        }

        static string DisplayName(IReadOnlyPlayer player, int index) => NameOrDefault(Prop(player, NickKey), index);

        static string NameOrDefault(string nick, int index) => string.IsNullOrEmpty(nick) ? L10n.Format("party.player", index + 1) : nick;

        static string CleanCode(string code) => new string((code ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

        // ---------- Portraits ----------

        static readonly string[][] PortraitArt =
        {
            new[] // man: brown hair, blue shirt
            {
                "............",
                "...HHHHHH...",
                "..HHHHHHHH..",
                "..HSSSSSSH..",
                "..SSESSESS..",
                "..SSSSSSSS..",
                "..SSSMMSSS..",
                "...SSSSSS...",
                "....SSSS....",
                "..CCCCCCCC..",
                ".CCCCCCCCCC.",
                ".CCCCCCCCCC.",
            },
            new[] // woman: long purple hair, orange top
            {
                "............",
                "...HHHHHH...",
                "..HHHHHHHH..",
                ".HHSSSSSSHH.",
                ".HSSESSESSH.",
                ".HSSSSSSSSH.",
                ".HSSSMMSSSH.",
                ".HHSSSSSSHH.",
                ".HH.SSSS.HH.",
                ".HCCCCCCCCH.",
                ".CCCCCCCCCC.",
                ".CCCCCCCCCC.",
            },
        };

        /// <summary>The portrait of a character (0 man, 1 woman) as pixels: 12 x 12, row 0 at the top.</summary>
        public static Color32[] PortraitPixels(int body, out int size)
        {
            var art = PortraitArt[body];
            size = art.Length;
            Color hair = body == 0 ? new Color(0.42f, 0.27f, 0.15f) : new Color(0.55f, 0.3f, 0.72f);
            Color shirt = body == 0 ? new Color(0.3f, 0.5f, 0.78f) : new Color(0.9f, 0.55f, 0.25f);
            var back = new Color(0.2f, 0.24f, 0.3f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    char c = art[y][x];
                    Color col = c switch
                    {
                        'H' => hair,
                        'S' => new Color(0.94f, 0.76f, 0.6f),
                        'E' => new Color(0.15f, 0.12f, 0.12f),
                        'M' => new Color(0.72f, 0.36f, 0.34f),
                        'C' => shirt,
                        _ => back,
                    };
                    pixels[(size - 1 - y) * size + x] = col;
                }
            return pixels;
        }

        // ---------- UI (built in the editor by MainMenu3DBuilder) ----------

        static readonly Color Cream = new Color(0.95f, 0.9f, 0.78f);

        /// <summary>
        /// Makes the panel's UI under <paramref name="root"/> (a world canvas; size in canvas units): title, two slots,
        /// the invite / join rows, the hint and the status line. Earlier children are removed first.
        /// </summary>
        public void BuildUI(RectTransform root, Vector2 size, TMP_FontAsset font, Material titleMaterial)
        {
            for (int i = root.childCount - 1; i >= 0; i--) DestroyImmediate(root.GetChild(i).gameObject);
            root.sizeDelta = size;
            float w = size.x;

            // dark screen behind everything (the board under it catches the lights)
            var back = Rect("Background", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            back.gameObject.AddComponent<Image>().color = new Color(0.07f, 0.085f, 0.115f, 0.96f);

            var header = Rect("Header", root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(0, 66));
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = Vector2.zero;
            header.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.11f, 0.15f);
            var title = Text(Rect("Title", header, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), font, "GRUPA", 44, TextAlignmentOptions.Center, titleMaterial);
            title.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            title.characterSpacing = 6;

            slots = new Slot[2];
            const float SlotH = 92, SlotTop = 80, SlotGap = 10;
            for (int i = 0; i < slots.Length; i++)
            {
                var plate = Rect("Slot " + (i + 1), root, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(-36, SlotH));
                plate.pivot = new Vector2(0.5f, 1f);
                plate.anchoredPosition = new Vector2(0, -SlotTop - i * (SlotH + SlotGap));
                plate.gameObject.AddComponent<Image>().color = new Color(0.14f, 0.16f, 0.21f);
                var frame = Rect("Portrait Frame", plate, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(78, 78));
                frame.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.07f, 0.09f);
                var portrait = Rect("Portrait", frame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                portrait.offsetMin = new Vector2(4, 4);
                portrait.offsetMax = new Vector2(-4, -4);
                var raw = portrait.gameObject.AddComponent<RawImage>();
                raw.raycastTarget = false;
                var unknown = Text(Rect("Unknown", frame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), font, "?", 48, TextAlignmentOptions.Center, null);
                unknown.color = new Color(0.45f, 0.45f, 0.48f);
                unknown.fontStyle = FontStyles.Bold;
                var name = Text(Rect("Name", plate, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0), Vector2.zero), font, "", 36, TextAlignmentOptions.Left, null);
                name.rectTransform.offsetMin = new Vector2(106, 0);
                name.rectTransform.offsetMax = new Vector2(-70, 0);
                var lampFrame = Rect("Lamp Frame", plate, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(38, 38));
                lampFrame.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.06f);
                var lamp = Rect("Lamp", lampFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                lamp.offsetMin = new Vector2(5, 5);
                lamp.offsetMax = new Vector2(-5, -5);
                var lampImg = lamp.gameObject.AddComponent<Image>();
                lampImg.color = WaitColor;
                lampImg.raycastTarget = false;
                slots[i] = new Slot { plate = plate.gameObject, portrait = raw, unknown = unknown, name = name, lamp = lampImg, lampFrame = lampFrame.gameObject };
            }

            // bottom area: one of the rows at a time
            float top = SlotTop + 2 * (SlotH + SlotGap) + 4;
            RectTransform Area(string n)
            {
                var r = Rect(n, root, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(-36, 112));
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(0, -top);
                return r;
            }
            float aw = w - 36;

            var actions = Area("Actions");
            actionsRow = actions.gameObject;
            inviteButton = MakeButton(actions, "ZAPROŚ ZNAJOMEGO", font, new Vector2(0, 0), new Vector2(aw * 0.62f - 6, 70), new Color(0.78f, 0.58f, 0.16f), true);
            haveCodeButton = MakeButton(actions, "MAM KOD", font, new Vector2(aw * 0.62f + 6, 0), new Vector2(aw * 0.38f - 6, 70), new Color(0.3f, 0.42f, 0.5f), false);

            var code = Area("Code");
            codeRow = code.gameObject;
            var codeLabel = Text(Rect("Label", code, new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, 0), new Vector2(aw - 170, 30)), font, "KOD GRUPY DLA ZNAJOMEGO:", 22, TextAlignmentOptions.Left, null);
            codeLabel.rectTransform.pivot = new Vector2(0, 1);
            codeLabel.color = new Color(0.8f, 0.77f, 0.7f);
            codeText = Text(Rect("Code", code, new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, -30), new Vector2(aw - 170, 66)), font, "...", 50, TextAlignmentOptions.Left, titleMaterial);
            codeText.rectTransform.pivot = new Vector2(0, 1);
            codeText.fontStyle = FontStyles.Bold;
            codeText.characterSpacing = 8;
            copyButton = MakeButton(code, "KOPIUJ", font, new Vector2(aw - 156, -22), new Vector2(156, 64), new Color(0.3f, 0.42f, 0.5f), false);

            var join = Area("Join");
            joinRow = join.gameObject;
            var joinLabel = Text(Rect("Label", join, new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, 0), new Vector2(aw, 30)), font, "WPISZ KOD OD ZNAJOMEGO:", 22, TextAlignmentOptions.Left, null);
            joinLabel.rectTransform.pivot = new Vector2(0, 1);
            joinLabel.color = new Color(0.8f, 0.77f, 0.7f);
            codeInput = MakeInput(join, font, new Vector2(0, -34), new Vector2(aw - 216, 66));
            joinButton = MakeButton(join, "DOŁĄCZ", font, new Vector2(aw - 206, -34), new Vector2(140, 66), new Color(0.78f, 0.58f, 0.16f), true);
            joinCancelButton = MakeButton(join, "X", font, new Vector2(aw - 58, -34), new Vector2(58, 66), new Color(0.55f, 0.2f, 0.18f), false);

            var confirm = Area("Confirm");
            confirmRow = confirm.gameObject;
            confirmText = Text(Rect("Question", confirm, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(0, 40)), font, "", 28, TextAlignmentOptions.Center, null);
            confirmText.rectTransform.pivot = new Vector2(0.5f, 1);
            yesButton = MakeButton(confirm, "AKCEPTUJ", font, new Vector2(aw * 0.5f - 226, -44), new Vector2(220, 62), new Color(0.3f, 0.6f, 0.28f), true);
            noButton = MakeButton(confirm, "ODRZUĆ", font, new Vector2(aw * 0.5f + 6, -44), new Vector2(220, 62), new Color(0.55f, 0.2f, 0.18f), false);

            var hint = Area("Hint");
            hintText = Text(Rect("Text", hint, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), font, "", 30, TextAlignmentOptions.Center, null);
            hintText.fontStyle = FontStyles.Bold;
            hintText.textWrappingMode = TextWrappingModes.Normal;
            hintText.color = Cream;

            statusText = Text(Rect("Status", root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 8), new Vector2(-36, 34)), font, "", 22, TextAlignmentOptions.Center, null);
            statusText.rectTransform.pivot = new Vector2(0.5f, 0);
            statusText.color = new Color(1f, 0.8f, 0.45f);
            statusText.textWrappingMode = TextWrappingModes.Normal;
            statusText.enableAutoSizing = true;
            statusText.fontSizeMin = 14;
            statusText.fontSizeMax = 22;

            codeRow.SetActive(false);
            joinRow.SetActive(false);
            confirmRow.SetActive(false);
            hintText.gameObject.SetActive(false); // RefreshBottom switches the text (its area stays on)
        }

        static Button MakeButton(RectTransform parent, string text, TMP_FontAsset font, Vector2 pos, Vector2 size, Color color, bool strong)
        {
            var r = Rect("Button " + text, parent, new Vector2(0, 1), new Vector2(0, 1), pos, size);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = pos;
            var img = r.gameObject.AddComponent<Image>();
            img.color = Color.white;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.colors = new ColorBlock
            {
                normalColor = color,
                highlightedColor = Color.Lerp(color, Color.white, 0.25f),
                selectedColor = Color.Lerp(color, Color.white, 0.25f),
                pressedColor = Color.Lerp(color, Color.black, 0.2f),
                disabledColor = new Color(0.3f, 0.3f, 0.32f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };
            var t = Text(Rect("Text", r, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), font, text, 30, TextAlignmentOptions.Center, null);
            t.fontStyle = FontStyles.Bold;
            t.color = strong ? new Color(0.16f, 0.1f, 0.04f) : Cream;
            t.enableAutoSizing = true;
            t.fontSizeMin = 16;
            t.fontSizeMax = 30;
            t.margin = new Vector4(8, 0, 8, 0);
            return b;
        }

        static TMP_InputField MakeInput(RectTransform parent, TMP_FontAsset font, Vector2 pos, Vector2 size)
        {
            var field = Rect("Code Input", parent, new Vector2(0, 1), new Vector2(0, 1), pos, size);
            field.pivot = new Vector2(0, 1);
            field.anchoredPosition = pos;
            field.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.07f, 0.1f);
            var area = Rect("Text Area", field, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            area.offsetMin = new Vector2(14, 4);
            area.offsetMax = new Vector2(-14, -4);
            area.gameObject.AddComponent<RectMask2D>();
            var hint = Text(Rect("Placeholder", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), font, "KOD", 30, TextAlignmentOptions.Left, null);
            hint.fontStyle = FontStyles.Italic;
            hint.color = new Color(1, 1, 1, 0.3f);
            var text = Text(Rect("Text", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), font, "", 36, TextAlignmentOptions.Left, null);
            text.richText = false;
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = 6;
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = hint;
            input.fontAsset = font;
            input.pointSize = 36;
            input.richText = false;
            input.characterLimit = 12;
            input.characterValidation = TMP_InputField.CharacterValidation.Alphanumeric;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.customCaretColor = true;
            input.caretColor = Color.white;
            input.caretWidth = 3;
            return input;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(anchorMin.x == anchorMax.x ? anchorMin.x : 0.5f, anchorMin.y == anchorMax.y ? anchorMin.y : 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        static TextMeshProUGUI Text(RectTransform rect, TMP_FontAsset font, string text, float size, TextAlignmentOptions align, Material mat)
        {
            var t = rect.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            if (mat != null) t.fontSharedMaterial = mat;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = Cream;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }
    }
}
