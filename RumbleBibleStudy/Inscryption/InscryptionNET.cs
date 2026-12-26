using Il2CppPhoton.Pun;
using MelonLoader;

namespace RumbleBibleStudy.Inscryption;

/// <summary>
/// Every client runs the same game. Only the start (seed + both decks) and the actions
/// (draw, play, end turn) are sent, and every client replays them.
/// Messages: "INSCNET|START|seed|playerIds|leshyIds", "INSCNET|A|index|body", "INSCNET|REQ".
/// </summary>
public static class InscryptionNet
{
    const string Prefix = "INSCNET|";

    /// <summary>The host decides when a game starts. Counts as host while not in a room, so solo still works.</summary>
    public static bool IsAuthority => !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;

    public static void Send(string body)
    {
        if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null || PhotonNetwork.CurrentRoom.PlayerCount < 2) return;
        if (Main.Instance == null) return;
        Main.Instance.SendBibleEvent(Prefix + body);
    }

    /// <summary>Returns false if the message isn't about the Inscryption table.</summary>
    public static bool HandleEvent(string message)
    {
        if (!message.StartsWith(Prefix)) return false;

        try
        {
            InscryptionMatch.Current?.ReceiveNet(message.Substring(Prefix.Length));
        }
        catch (System.Exception e)
        {
            MelonLogger.Warning($"[Inscryption] Failed to handle '{message}': {e.Message}");
        }

        return true;
    }
}

/// <summary>
/// Random numbers that affect the game. Seeded from the host's START message so every client
/// rolls the same numbers. Visual randomness (tooth jitter) must keep using UnityEngine.Random.
/// </summary>
public static class GameRandom
{
    static System.Random rng = new();

    public static void Seed(int seed) => rng = new System.Random(seed);

    /// <summary>Same as UnityEngine.Random.Range for ints: max is exclusive.</summary>
    public static int Range(int min, int max) => rng.Next(min, max);
}