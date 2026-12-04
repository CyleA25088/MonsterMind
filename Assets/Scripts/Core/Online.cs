using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Friends;
using CsSaveOptions = Unity.Services.CloudSave.Models.Data.Player.SaveOptions;
using CsLoadOptions = Unity.Services.CloudSave.Models.Data.Player.LoadOptions;
using CsPublicWrite = Unity.Services.CloudSave.Models.Data.Player.PublicWriteAccessClassOptions;
using CsPublicRead = Unity.Services.CloudSave.Models.Data.Player.PublicReadAccessClassOptions;
using FriendsInit = Unity.Services.Friends.Options.InitializeOptions;

namespace MonsterMindClone
{
    /// <summary>Your town as other players see it (stored in Cloud Save as public player data under "town").</summary>
    [Serializable]
    public class OnlineTown
    {
        public string owner;        // friend name, e.g. "Bob#1234"
        public string townName;
        public int level;
        public List<SavedBuilding> buildings = new List<SavedBuilding>();
    }

    /// <summary>A little note sent to a friend while you're in their town (arrived / attacking / left).</summary>
    [Serializable]
    public class VisitMessage
    {
        public string kind;     // "arrive", "attack", "leave"
        public string from;     // sender's friend name
        public int wrecked;     // buildings knocked down (on "leave")
    }

    public class FriendInfo
    {
        public string id;           // UGS player id
        public string name;         // "Bob#1234"
        public string Short { get { int i = name == null ? -1 : name.IndexOf('#'); return i > 0 ? name.Substring(0, i) : (name ?? "?"); } }
    }

    /// <summary>
    /// Everything online, through Unity Gaming Services:
    ///   Authentication - username + password accounts (remembered between sessions),
    ///   Cloud Save     - your town is uploaded as public data so friends can load it,
    ///   Friends        - friend requests and your friends list.
    /// The game works fine offline; if anything here fails it just says so and the rest carries on.
    /// </summary>
    public class Online : MonoBehaviour
    {
        public static Online I;
        public enum Status { Starting, LoggedOut, Busy, SignedIn, Unavailable }

        public Status status = Status.Starting;
        public string message;              // last thing to tell the player (errors, "request sent", ...)
        public bool messageIsError;
        public string friendName;           // your own "Name#1234": what friends type to add you
        public bool typing;                 // a text box has focus (GameUI sets it) so keys don't pan the camera
        public bool loadingTown;
        public bool offline;                // chose "play offline" because the server couldn't be reached

        /// <summary>True while the login screen should cover the game.</summary>
        public bool NeedsLogin
        {
            get
            {
                var gm = GameManager.I;
                if (gm == null) return false;
                if (gm.home == null) return true;                  // nothing loaded yet
                return !offline && status != Status.SignedIn;      // logged out mid-game
            }
        }

        public readonly List<FriendInfo> friends = new List<FriendInfo>();
        public readonly List<FriendInfo> incoming = new List<FriendInfo>();
        public readonly List<FriendInfo> outgoing = new List<FriendInfo>();

        public string uploadStatus = "NOT UPLOADED YET";   // shown in the FRIENDS window
        bool friendsReady, uploadQueued;
        float nextUpload, nextRefresh;
        const string TownKey = "town";
        const string SaveKey = "save";      // your whole game (private: only you can read it)

        void Awake() { I = this; }

        async void Start()
        {
            try { await UnityServices.InitializeAsync(); }
            catch (Exception e) { Fail("Online features aren't available right now.", e, Status.Unavailable); return; }

            var auth = AuthenticationService.Instance;
            if (!auth.SessionTokenExists) { status = Status.LoggedOut; return; }
            // signed in before on this device/browser: sign straight back in to the same account
            status = Status.Busy;
            try { await auth.SignInAnonymouslyAsync(); await AfterSignIn(); }
            catch (Exception e) { Debug.LogWarning("[Online] auto sign-in failed: " + e.Message); status = Status.LoggedOut; }
        }

        // ------------------------------------------------------------------ accounts
        /// <summary>Log in, or create the account first (create = true).</summary>
        public async void LogIn(string user, string pass, bool create)
        {
            if (status == Status.Busy || status == Status.Unavailable) return;
            user = (user ?? "").Trim();
            if (user.Length < 3) { Say("Usernames need at least 3 characters.", true); return; }
            status = Status.Busy; message = null;
            var auth = AuthenticationService.Instance;
            try
            {
                if (create) await auth.SignUpWithUsernamePasswordAsync(user, pass);
                else await auth.SignInWithUsernamePasswordAsync(user, pass);
            }
            catch (AuthenticationException e) { status = Status.LoggedOut; Say(AuthMessage(e, create), true); Debug.LogWarning("[Online] " + e); return; }
            catch (RequestFailedException e) { status = Status.LoggedOut; Say(AuthMessage(e, create), true); Debug.LogWarning("[Online] " + e); return; }
            catch (Exception e) { status = Status.LoggedOut; Say("Couldn't reach the server. Try again.", true); Debug.LogWarning("[Online] " + e); return; }

            // a fresh account gets its username as its friend name (the service adds a #1234 tag)
            if (create)
            {
                try { await auth.UpdatePlayerNameAsync(user.Replace(" ", "")); }
                catch (Exception e) { Debug.LogWarning("[Online] couldn't set player name: " + e.Message); }
            }
            try { await AfterSignIn(); }
            catch (Exception e) { Fail("Signed in, but friends couldn't load.", e, Status.SignedIn); }
        }

        public async void LogOut()
        {
            if (status != Status.SignedIn) return;
            var gm = GameManager.I;
            if (gm != null && gm.mode == GameMode.Attack) gm.EndAttack();
            if (gm != null) gm.Save();
            status = Status.Busy;
            try { await UploadAsync(); } catch (Exception e) { Debug.LogWarning(e); }
            try { AuthenticationService.Instance.SignOut(true); } catch (Exception e) { Debug.LogWarning(e); }
            friends.Clear(); incoming.Clear(); outgoing.Clear();
            friendName = null; friendsReady = false;
            status = Status.LoggedOut;
            Say("Logged out.", false);
        }

        async Task AfterSignIn()
        {
            var auth = AuthenticationService.Instance;
            try { friendName = await auth.GetPlayerNameAsync(); } catch (Exception e) { Debug.LogWarning(e); friendName = auth.PlayerName; }

            var fs = FriendsService.Instance;
            try
            {
                // live events (requests arriving) need a socket; if that isn't possible here, polling covers it
                try { await fs.InitializeAsync(new FriendsInit().WithEvents(true).WithMemberProfile(true)); }
                catch (Exception e) { Debug.LogWarning("[Online] friends events unavailable, polling instead: " + e.Message); await fs.InitializeAsync(new FriendsInit().WithEvents(false).WithMemberProfile(true)); }
                fs.MessageReceived += OnMessage;
                fs.RelationshipAdded += _ => RefreshLists();
                fs.RelationshipDeleted += _ => RefreshLists();
                friendsReady = true;
                RefreshLists();
            }
            catch (Exception e) { Debug.LogWarning("[Online] friends unavailable: " + e); Say("Friends list couldn't load.", true); }

            status = Status.SignedIn;
            offline = false;

            // your world: the server copy (if any) decides what loads, so a new browser doesn't start you over
            PlayerState cloud = null;
            try { cloud = await LoadCloudSave(); }
            catch (Exception e) { Debug.LogWarning("[Online] couldn't load cloud save: " + e); }
            if (GameManager.I != null) GameManager.I.OnSignedIn(cloud, auth.PlayerId);
            QueueUpload();
            nextUpload = 0f;
        }

        async Task<PlayerState> LoadCloudSave()
        {
            var res = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { SaveKey });
            Unity.Services.CloudSave.Models.Item item;
            if (res == null || !res.TryGetValue(SaveKey, out item) || item == null || item.Value == null) return null;
            string json = item.Value.GetAs<string>();
            return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<PlayerState>(json);
        }

        /// <summary>The server can't be reached: play with this device's save only.</summary>
        public void PlayOffline()
        {
            offline = true;
            if (GameManager.I != null) GameManager.I.OnSignedIn(null, null);
        }

        // ------------------------------------------------------------------ friends
        void RefreshLists()
        {
            if (!friendsReady) return;
            var fs = FriendsService.Instance;
            Fill(friends, fs.Friends);
            Fill(incoming, fs.IncomingFriendRequests);
            Fill(outgoing, fs.OutgoingFriendRequests);
        }

        static void Fill(List<FriendInfo> into, IReadOnlyList<Unity.Services.Friends.Models.Relationship> from)
        {
            into.Clear();
            if (from == null) return;
            foreach (var r in from)
            {
                if (r == null || r.Member == null) continue;
                string n = r.Member.Profile != null && !string.IsNullOrEmpty(r.Member.Profile.Name) ? r.Member.Profile.Name : "Player";
                into.Add(new FriendInfo { id = r.Member.Id, name = n });
            }
        }

        async void Poll()
        {
            if (!friendsReady) return;
            try { await FriendsService.Instance.ForceRelationshipsRefreshAsync(); RefreshLists(); }
            catch (Exception e) { Debug.LogWarning("[Online] refresh failed: " + e.Message); }
        }

        /// <summary>Send a friend request to "Name#1234".</summary>
        public async void SendRequest(string name)
        {
            name = (name ?? "").Trim();
            if (!friendsReady) { Say("Friends aren't connected.", true); return; }
            if (name.IndexOf('#') < 0) { Say("Include the number too, like  Bob#1234", true); return; }
            if (name == friendName) { Say("That's you!", true); return; }
            try { await FriendsService.Instance.AddFriendByNameAsync(name); RefreshLists(); Say("Friend request sent to " + name + "!", false); }
            catch (Exception e) { Debug.LogWarning("[Online] " + e); Say("Couldn't send the request. Check the name and number.", true); }
        }

        public async void Accept(FriendInfo f)
        {
            try { await FriendsService.Instance.AddFriendAsync(f.id); RefreshLists(); Say(f.Short + " is now your friend!", false); }
            catch (Exception e) { Debug.LogWarning("[Online] " + e); Say("Couldn't accept that request.", true); }
        }

        public async void Decline(FriendInfo f)
        {
            try { await FriendsService.Instance.DeleteIncomingFriendRequestAsync(f.id); RefreshLists(); }
            catch (Exception e) { Debug.LogWarning("[Online] " + e); Say("Couldn't decline that request.", true); }
        }

        public async void Cancel(FriendInfo f)
        {
            try { await FriendsService.Instance.DeleteOutgoingFriendRequestAsync(f.id); RefreshLists(); }
            catch (Exception e) { Debug.LogWarning("[Online] " + e); }
        }

        public async void Unfriend(FriendInfo f)
        {
            try { await FriendsService.Instance.DeleteFriendAsync(f.id); RefreshLists(); Say(f.Short + " removed.", false); }
            catch (Exception e) { Debug.LogWarning("[Online] " + e); Say("Couldn't remove that friend.", true); }
        }

        // ------------------------------------------------------------------ visit notes
        // While you're in a friend's town, they get a little message (if they're online): you arrived, you started
        // attacking, you left. Sent with the Friends service's messaging, so it needs no extra setup.
        public string visitingId;      // the friend whose town you're in right now (null if none)
        string visitingName;

        public async void SendVisit(string friendId, string kind, int wrecked = 0)
        {
            if (!friendsReady || string.IsNullOrEmpty(friendId)) return;
            try { await FriendsService.Instance.MessageAsync(friendId, new VisitMessage { kind = kind, from = friendName, wrecked = wrecked }); }
            catch (Exception e) { Debug.Log("[Online] couldn't send visit note (they may be offline): " + e.Message); }
        }

        /// <summary>Called when your attack in a friend's town begins (first monster released).</summary>
        public void OnAttackStarted() { if (visitingId != null) SendVisit(visitingId, "attack"); }

        /// <summary>Called when you leave a friend's town.</summary>
        public void OnLeftTown(int wrecked)
        {
            if (visitingId == null) return;
            SendVisit(visitingId, "leave", wrecked);
            visitingId = null; visitingName = null;
        }

        void OnMessage(Unity.Services.Friends.Notifications.IMessageReceivedEvent e)
        {
            VisitMessage m = null;
            try { m = e.GetAs<VisitMessage>(); } catch (Exception ex) { Debug.LogWarning("[Online] bad message: " + ex.Message); }
            if (m == null || GameManager.I == null) return;
            string who = m.from;
            if (string.IsNullOrEmpty(who)) { var f = friends.Find(x => x.id == e.UserId); who = f != null ? f.name : "A friend"; }
            int i = who.IndexOf('#'); if (i > 0) who = who.Substring(0, i);
            switch (m.kind)
            {
                case "arrive": GameManager.I.Toast(who + " is visiting your town!"); break;
                case "attack": GameManager.I.Toast(who + " is attacking your town with monsters!"); break;
                case "leave":
                    GameManager.I.Toast(m.wrecked > 0 ? who + " left your town after smashing " + m.wrecked + (m.wrecked == 1 ? " building!" : " buildings!")
                                                      : who + " left your town.");
                    break;
            }
        }

        // ------------------------------------------------------------------ towns
        /// <summary>Ask for your town to be uploaded (at most every 30 seconds).</summary>
        public void QueueUpload() { uploadQueued = true; }

        async void Upload() { await UploadAsync(); }

        async Task UploadAsync()
        {
            var gm = GameManager.I;
            if (gm == null || gm.home == null || gm.state == null || Tutorial.Active) return;
            var auth = AuthenticationService.Instance;
            if (!auth.IsSignedIn || gm.state.ownerId != auth.PlayerId) return;   // never write one account's world into another
            try
            {
                await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { SaveKey, JsonUtility.ToJson(gm.state) } });
            }
            catch (Exception e) { Debug.LogWarning("[Online] save upload failed: " + e.Message); }
            var t = new OnlineTown { owner = friendName, townName = gm.state.townName, level = gm.state.level, buildings = gm.home.Serialize() };
            try
            {
                var data = new Dictionary<string, object> { { TownKey, JsonUtility.ToJson(t) } };
                await CloudSaveService.Instance.Data.Player.SaveAsync(data, new CsSaveOptions(new CsPublicWrite()));
                uploadStatus = "TOWN SHARED AT " + DateTime.Now.ToString("h:mm tt");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] town upload failed: " + e);
                uploadStatus = "TOWN UPLOAD FAILED: " + Short(e.Message);
                uploadQueued = true;
            }
        }

        async Task<OnlineTown> LoadTown(string playerId)
        {
            var keys = new HashSet<string> { TownKey };
            var res = await CloudSaveService.Instance.Data.Player.LoadAsync(keys, new CsLoadOptions(new CsPublicRead(playerId)));
            Unity.Services.CloudSave.Models.Item item;
            if (res == null || !res.TryGetValue(TownKey, out item) || item == null || item.Value == null) return null;
            string json = item.Value.GetAs<string>();
            return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<OnlineTown>(json);
        }

        /// <summary>Download a friend's latest town and attack it.</summary>
        public async void AttackFriend(FriendInfo f)
        {
            if (loadingTown) return;
            var gm = GameManager.I;
            loadingTown = true;
            gm.Toast("Flying to " + f.Short + "'s town...");
            OnlineTown town = null;
            string err = null;
            try { town = await LoadTown(f.id); }
            catch (Exception e) { Debug.LogWarning("[Online] couldn't load " + f.name + "'s town: " + e); err = Short(e.Message); }
            loadingTown = false;
            if (err != null) { gm.Toast("Couldn't load " + f.Short + "'s town: " + err); return; }
            if (town == null || town.buildings == null || town.buildings.Count == 0)
            { gm.Toast(f.Short + "'s town isn't online yet. They need to log in and play for a minute (not in the tutorial)."); return; }
            if (gm.mode == GameMode.Attack) gm.EndAttack();   // hopping to another friend ends the attack you're in
            if (gm.mode != GameMode.Home) { gm.Toast("Go home first, then visit " + f.Short + "."); return; }

            int worth = 0;
            foreach (var b in town.buildings) if (!b.destroyed) worth++;
            var def = new EnemyTownDef
            {
                id = "friend:" + f.id,
                name = string.IsNullOrEmpty(town.townName) ? f.Short + "ville" : town.townName,
                owner = f.Short,
                unlockLevel = 1,
                objective = ObjectiveType.DestroyTownHall,
                timeLimit = 90f,
                rewardCoins = 500 + worth * 40,
                rewardXp = 40 + worth * 2,
                hidden = true,
                snapshot = Crop(town.buildings),
            };
            gm.StartAttack(def);
            if (gm.mode == GameMode.Attack && gm.attack.def == def)
            {
                visitingId = f.id; visitingName = f.Short;
                SendVisit(f.id, "arrive");
            }
        }

        /// <summary>Home towns sit on a big 30-wide grid; trim the empty land so the attack map is just the town
        /// (plus a cell of grass round it).</summary>
        static SavedTown Crop(List<SavedBuilding> list)
        {
            int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
            foreach (var b in list)
            {
                var d = Catalog.Building(b.defId);
                if (d == null) continue;
                minX = Mathf.Min(minX, b.x); minZ = Mathf.Min(minZ, b.z);
                maxX = Mathf.Max(maxX, b.x + d.sizeX - 1); maxZ = Mathf.Max(maxZ, b.z + d.sizeZ - 1);
            }
            if (minX == int.MaxValue) return new SavedTown { size = 15 };
            int size = Mathf.Max(15, Mathf.Max(maxX - minX, maxZ - minZ) + 3);
            int ox = (size - (maxX - minX + 1)) / 2 - minX, oz = (size - (maxZ - minZ + 1)) / 2 - minZ;
            var t = new SavedTown { size = size };
            foreach (var b in list)
                t.buildings.Add(new SavedBuilding { defId = b.defId, x = b.x + ox, z = b.z + oz, hp = b.hp, buildRemaining = 0f,
                    incomeTimer = 0f, destroyed = b.destroyed, yaw = b.yaw });
            return t;
        }

        // ------------------------------------------------------------------ loop
        void Update()
        {
            if (status != Status.SignedIn) return;
            if (uploadQueued && Time.unscaledTime >= nextUpload)
            {
                uploadQueued = false;
                nextUpload = Time.unscaledTime + 30f;
                Upload();
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 30f;   // new requests show up within half a minute even without live events
                Poll();
            }
        }

        void OnApplicationPause(bool paused) { if (paused && status == Status.SignedIn) { nextUpload = 0f; if (uploadQueued) { uploadQueued = false; Upload(); } } }

        // ------------------------------------------------------------------ helpers
        void Say(string msg, bool error) { message = msg; messageIsError = error; }

        static string Short(string m) { m = m ?? ""; return m.Length > 90 ? m.Substring(0, 90) + "..." : m; }

        /// <summary>Upload right now (FRIENDS window opened, etc.) instead of waiting for the next autosave.</summary>
        public void UploadNow() { if (status == Status.SignedIn && !Tutorial.Active) { uploadQueued = true; nextUpload = 0f; } }

        void Fail(string msg, Exception e, Status s)
        {
            Debug.LogWarning("[Online] " + msg + " " + e);
            status = s; Say(msg, true);
        }

        static string AuthMessage(RequestFailedException e, bool create)
        {
            string m = (e.Message ?? "").ToLowerInvariant();
            if (m.Contains("password") && (m.Contains("format") || m.Contains("requirement") || m.Contains("invalid") && create))
                return "Passwords need 8-30 characters with an uppercase letter, a lowercase letter, a number and a symbol.";
            if (m.Contains("username") && (m.Contains("format") || m.Contains("invalid")))
                return "Usernames are 3-20 characters: letters, numbers and . - @ _";
            if (m.Contains("exist") || m.Contains("taken") || m.Contains("already"))
                return "That username is taken. Try another, or log in.";
            if (m.Contains("not found") || m.Contains("invalid username or password") || m.Contains("credentials") || m.Contains("unauthorized"))
                return "Wrong username or password.";
            if (m.Contains("disabled") || m.Contains("not enabled") || m.Contains("provider is not available") || m.Contains("permission_denied"))
                return "Username sign-in isn't switched on in the Unity dashboard yet.";
            return create ? "Couldn't create that account: " + e.Message : "Couldn't log in: " + e.Message;
        }
    }
}
