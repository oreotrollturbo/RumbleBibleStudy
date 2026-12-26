using System.Collections;
using System.Globalization;
using Il2CppPhoton.Pun;
using Il2CppRUMBLE.Players;
using MelonLoader;
using RumbleModdingAPI.RMAPI;
using UnityEngine;

namespace RumbleBibleStudy;

/// <summary>
/// Bible networking over RMAPI's RaiseEvent system.
/// RaiseEvent routes by mod name ("RumbleBibletudy|oreotrollturbo"), unlike [PunRPC], which sends a numeric index
/// into a list shared by every loaded mod. With RPCs, a player with a different mod set had every message land on
/// the wrong method. Here each message is one string: "TAG|fields...", dispatched by TAG in HandleEvent.
/// Main sends through Main.SendBibleEvent and forwards incoming events to HandleEvent.
/// </summary>
[RegisterTypeInIl2Cpp]
public class BibleNetwork : MonoBehaviour
{
    public BibleNetwork(IntPtr ptr) : base(ptr) {}

    public static BibleNetwork Instance;
    public static GameObject Template;      // hidden prefab instance every copy is cloned from

    public static RumbleBible Local;
    public static readonly Dictionary<int, RumbleBible> Remote = new Dictionary<int, RumbleBible>();

    // The one reference every copy shows. Seed these from BibleSettings if you load a saved position somewhere.
    // While the local player is not "networked", incoming changes are still recorded here (but not shown),
    // so turning networking back on can jump straight to what everyone else is reading.
    public static BibleBook SharedBook = BibleBook.John;
    public static int SharedChapter = 3;
    public static int SharedVerse = 16;
    public static bool SharedOreo;

    /// <summary>
    /// True when the local player shares verse changes. With no local bible out there is nothing to opt out with,
    /// so that counts as networked.
    /// </summary>
    public static bool IsLocalNetworked => Local == null || Local.networked;

    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    private static int LocalActor => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : -1;

    // Message tags
    private const string TagSpawn = "SP";       // SP|actor|pos(3)|rot(4)|book|chapter|verse|oreo
    private const string TagDespawn = "DS";     // DS|actor
    private const string TagReference = "RF";   // RF|book|chapter|verse|oreo
    private const string TagGrab = "GR";        // GR|actor|rightHand|handOffset(3)|handRotOffset(4)
    private const string TagRelease = "RL";     // RL|actor|pos(3)|rot(4)
    private const string TagRequest = "RQ";     // RQ|requesterActor

    // Field counts including the tag
    private const int SpawnFields = 13;
    private const int DespawnFields = 2;
    private const int ReferenceFields = 5;
    private const int GrabFields = 10;
    private const int ReleaseFields = 9;
    private const int RequestFields = 2;

    // ───────────────────────── Setup ─────────────────────────

    public static void Create()
    {
        if (Instance != null) return;

        var go = new GameObject("BibleNetwork");
        GameObject.DontDestroyOnLoad(go);
        Instance = go.AddComponent<BibleNetwork>();     // only needed for the Update() cleanup loop now
    }

    // ───────────────────────── Local actions ─────────────────────────

    public static void SpawnLocal(Vector3 defaultPosition, Quaternion defaultRotation)
    {
        if (Template == null || Local != null) return;
        
        Local = CreateCopy(LocalActor, true, defaultPosition, defaultRotation);
        SendSpawn();
    }

    public static void DestroyLocal(bool broadcast = true)
    {
        if (Local == null) return;

        bool wasOffline = !Local.networked;

        RumbleBible leaving = Local;
        Local = null;                   // from here on the player has no bible
        RemoveCopy(leaving);

        // Without a local bible the player counts as networked again, so don't leave the others' copies stale
        if (wasOffline) CatchUp();

        if (broadcast) Send(TagDespawn, LocalActor.ToString(C));
    }

    /// Scene change: everyone leaves Park on their own, so nothing needs to be broadcast.
    public static void DestroyAll()
    {
        DestroyLocal(false);
        foreach (var b in Remote.Values)
            if (b != null) GameObject.Destroy(b.gameObject);
        Remote.Clear();
    }

    /// A button press on ANY copy ends up here. Networked: apply everywhere locally, then tell the others.
    /// Not networked: only the local player's own bible changes, and nothing is sent.
    public static void ChangeReference(BibleBook book, int chapter, int verse, bool oreo)
    {
        if (!IsLocalNetworked)
        {
            Local.Apply(book, chapter, verse, oreo);    // Local can't be null here, IsLocalNetworked would be true
            return;
        }

        ApplyShared(book, chapter, verse, oreo);
        Send(TagReference, (int)book + "|" + chapter + "|" + verse + "|" + (oreo ? "1" : "0"));
    }

    // ───────────────────────── Networked toggle ─────────────────────────

    /// The "networked" button on any copy ends up here: it controls the local player's sharing.
    public static void ToggleLocalNetworked()
    {
        if (Local == null) return;
        Local.SetNetworked(!Local.networked);
    }

    /// Shows the shared reference on every copy right now (used when networking is turned back on).
    public static void CatchUp()
    {
        if (Local != null) Local.Apply(SharedBook, SharedChapter, SharedVerse, SharedOreo);
        foreach (var b in Remote.Values)
            if (b != null) b.Apply(SharedBook, SharedChapter, SharedVerse, SharedOreo);
    }

    /// Re-colors the "networked" label on every copy so they all show the local player's state.
    public static void RefreshNetworkedVisuals()
    {
        if (Local != null) Local.UpdateNetworkedVisual();
        foreach (var b in Remote.Values)
            if (b != null) b.UpdateNetworkedVisual();
    }

    // ───────────────────────── Grab / release ─────────────────────────

    public static void SendGrab(bool rightHand, Vector3 handOffset, Quaternion handRotOffset)
    {
        Send(TagGrab, LocalActor + "|" + (rightHand ? "1" : "0") + "|" + V(handOffset) + "|" + Q(handRotOffset));
    }

    public static void SendRelease(Vector3 position, Quaternion rotation)
    {
        Send(TagRelease, LocalActor + "|" + V(position) + "|" + Q(rotation));
    }

    // ───────────────────────── Late joiners ─────────────────────────

    // Existing holder -> new player (push). Kept as a best effort; the pull below is the reliable path.
    public static void OnPlayerSpawned(Player player)
    {
        if (Calls.Scene.GetSceneName() != "Park") return;
        if (Calls.Players.GetLocalPlayer().Equals(player)) return;
        if (Local == null || Instance == null) return;
        MelonCoroutines.Start(ResendAfterDelay());
    }

    private static IEnumerator ResendAfterDelay()
    {
        // Give the new player a moment to finish loading into the map
        yield return new WaitForSeconds(2f);
        if (Local == null) yield break;

        SendSpawn();
        Local.BroadcastHoldState();
    }

    /// Called by the joiner once Park has loaded. Asks everyone who has a bible out to re-send it.
    public static void RequestStateWithRetries()
    {
        MelonCoroutines.Start(RequestRoutine());
    }

    private static IEnumerator RequestRoutine()
    {
        // Two attempts in case the first lands before the other side is ready
        foreach (float wait in new[] { 2f, 6f })
        {
            yield return new WaitForSeconds(wait);
            if (!PhotonNetwork.InRoom) yield break;
            if (Calls.Scene.GetSceneName() != "Park") yield break;

            MelonLogger.Msg("[BibleNetwork] Requesting bibles from other players");
            Send(TagRequest, LocalActor.ToString(C));
        }
    }

    // ───────────────────────── Sending ─────────────────────────

    private static void Send(string tag, string payload)
    {
        if (!PhotonNetwork.InRoom) return;
        if (PhotonNetwork.CurrentRoom == null || PhotonNetwork.CurrentRoom.PlayerCount < 2) return;  // alone, nobody to tell
        if (Main.Instance == null) return;

        Main.Instance.SendBibleEvent(tag + "|" + payload);
    }

    // Sends the SHARED reference, never an un-networked player's private one
    private static void SendSpawn()
    {
        if (Local == null) return;
        Transform t = Local.transform;
        Send(TagSpawn, LocalActor + "|" + V(t.position) + "|" + Q(t.rotation) + "|"
                       + (int)SharedBook + "|" + SharedChapter + "|" + SharedVerse + "|" + (SharedOreo ? "1" : "0"));
    }

    // ───────────────────────── Receiving ─────────────────────────

    /// Entry point for every incoming message. Called from Main.OnEvent with the single string we sent.
    public static void HandleEvent(string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        try
        {
            string[] p = message.Split('|');
            switch (p[0])
            {
                case TagSpawn: OnSpawn(p); break;
                case TagDespawn: OnDespawn(p); break;
                case TagReference: OnReference(p); break;
                case TagGrab: OnGrab(p); break;
                case TagRelease: OnRelease(p); break;
                case TagRequest: OnRequest(p); break;
                default:
                    MelonLogger.Warning("[BibleNetwork] Unknown message tag: " + p[0]);
                    break;
            }
        }
        catch (Exception e)
        {
            MelonLogger.Warning("[BibleNetwork] Failed to handle '" + message + "': " + e.Message);
        }
    }

    private static void OnRequest(string[] p)
    {
        if (p.Length != RequestFields) return;
        if (Local == null) return;      // we have no bible out, nothing to share

        MelonLogger.Msg("[BibleNetwork] Bible requested, re-sending spawn state");
        SendSpawn();
        Local.BroadcastHoldState();     // events are ordered, so this lands after the spawn
    }

    private static void OnSpawn(string[] p)
    {
        if (p.Length != SpawnFields) return;
        MelonLogger.Msg("[BibleNetwork] Receiving bible spawn from actor " + p[1]);

        int actor = int.Parse(p[1], C);
        if (actor == LocalActor) return;

        if (Template == null)
        {
            MelonLogger.Warning("[BibleNetwork] Spawn ignored: Template is null");
            return;
        }
        if (Calls.Scene.GetSceneName() != "Park")
        {
            MelonLogger.Warning("[BibleNetwork] Spawn ignored: not in Park yet (" + Calls.Scene.GetSceneName() + ")");
            return;
        }

        Vector3 pos = ReadV(p, 2);
        Quaternion rot = ReadQ(p, 5);
        BibleBook book = (BibleBook)int.Parse(p[9], C);
        int chapter = int.Parse(p[10], C);
        int verse = int.Parse(p[11], C);
        bool oreo = p[12] == "1";

        // Update the shared reference first so a brand-new copy is created already showing it
        ApplyShared(book, chapter, verse, oreo);

        if (Remote.TryGetValue(actor, out var existing) && existing != null)
        {
            // Re-broadcast from a late join: just correct the pose
            if (!existing.IsHolding) existing.transform.SetPositionAndRotation(pos, rot);
            return;
        }

        MelonLogger.Msg("[BibleNetwork] Creating remote bible for actor " + actor);
        Remote[actor] = CreateCopy(actor, false, pos, rot);
    }

    private static void OnDespawn(string[] p)
    {
        if (p.Length != DespawnFields) return;
        int actor = int.Parse(p[1], C);

        // Out of the dictionary right away, so a quick re-spawn from the same player makes a fresh copy
        if (Remote.TryGetValue(actor, out var b) && b != null) RemoveCopy(b);
        Remote.Remove(actor);
    }

    private static void OnReference(string[] p)
    {
        if (p.Length != ReferenceFields) return;
        ApplyShared((BibleBook)int.Parse(p[1], C), int.Parse(p[2], C), int.Parse(p[3], C), p[4] == "1");
    }

    private static void OnGrab(string[] p)
    {
        if (p.Length != GrabFields) return;
        int actor = int.Parse(p[1], C);
        if (Remote.TryGetValue(actor, out var b) && b != null)
            b.RemoteGrab(p[2] == "1", ReadV(p, 3), ReadQ(p, 6));
    }

    private static void OnRelease(string[] p)
    {
        if (p.Length != ReleaseFields) return;
        int actor = int.Parse(p[1], C);
        if (Remote.TryGetValue(actor, out var b) && b != null)
            b.RemoteRelease(ReadV(p, 2), ReadQ(p, 5));
    }

    // ───────────────────────── Internals ─────────────────────────

    /// Removes a copy: disables it right away, then destroys it so it doesn't linger under DontDestroyOnLoad.
    private static void RemoveCopy(RumbleBible bible)
    {
        if (bible == null) return;

        bible.gameObject.SetActive(false);
        GameObject.Destroy(bible.gameObject);
    }

    private static RumbleBible CreateCopy(int actor, bool isLocal, Vector3 pos, Quaternion rot)
    {
        // The template is inactive, so the clone starts inactive too and Awake hasn't run yet
        GameObject go = GameObject.Instantiate(Template);
        go.name = isLocal ? "InteractiveBible_Local" : "InteractiveBible_Remote_" + actor;
        GameObject.DontDestroyOnLoad(go);

        RumbleBible bible = go.AddComponent<RumbleBible>();
        bible.isLocal = isLocal;
        bible.ownerActor = actor;
        bible.book = SharedBook;
        bible.chapter = SharedChapter;
        bible.verse = SharedVerse;
        bible.oreoMode = SharedOreo;

        // Awake measures the text's rotation offset from the prefab's own orientation,
        // so activate first and only then move it to its pose.
        go.SetActive(true);
        go.transform.SetPositionAndRotation(pos, rot);
        return bible;
    }

    /// Records a reference as the shared one and, if the local player is networked, shows it on every copy.
    /// If not networked, it's only remembered, ready for CatchUp when networking is turned back on.
    private static void ApplyShared(BibleBook book, int chapter, int verse, bool oreo)
    {
        SharedBook = book;
        SharedChapter = chapter;
        SharedVerse = verse;
        SharedOreo = oreo;

        if (!IsLocalNetworked) return;
        CatchUp();
    }

    /// Match a Player to its Photon actor number.
    public static Player FindPlayer(int actor)
    {
        foreach (Player p in Calls.Players.GetAllPlayers())
        {
            try
            {
                var pv = p?.Controller?.gameObject.GetComponent<PhotonView>();
                if (pv != null && pv.Owner != null && pv.Owner.ActorNumber == actor) return p;
            }
            catch { }
        }
        return null;
    }

    private static string F(float f) => f.ToString("0.#####", C);
    private static string V(Vector3 v) => F(v.x) + "|" + F(v.y) + "|" + F(v.z);
    private static string Q(Quaternion q) => F(q.x) + "|" + F(q.y) + "|" + F(q.z) + "|" + F(q.w);
    private static float P(string[] p, int i) => float.Parse(p[i], C);
    private static Vector3 ReadV(string[] p, int i) => new Vector3(P(p, i), P(p, i + 1), P(p, i + 2));
    private static Quaternion ReadQ(string[] p, int i) =>
        Quaternion.Normalize(new Quaternion(P(p, i), P(p, i + 1), P(p, i + 2), P(p, i + 3)));

    // ───────────────────────── Cleanup of players who left ─────────────────────────

    private float nextPrune;

    private void Update()
    {
        if (Time.unscaledTime < nextPrune || Remote.Count == 0) return;
        nextPrune = Time.unscaledTime + 2f;

        if (!PhotonNetwork.InRoom)
        {
            foreach (var b in Remote.Values) if (b != null) GameObject.Destroy(b.gameObject);
            Remote.Clear();
            return;
        }

        // Check every remote copy's owner directly
        List<int> gone = null;
        foreach (var kv in Remote)
        {
            if (kv.Value == null || FindPlayer(kv.Key) == null)
            {
                gone ??= new List<int>();
                gone.Add(kv.Key);
            }
        }

        if (gone == null) return;
        foreach (int actor in gone)
        {
            if (Remote.TryGetValue(actor, out var b) && b != null) RemoveCopy(b);
            Remote.Remove(actor);
        }
    }
}