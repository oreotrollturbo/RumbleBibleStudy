using System.Collections;
using Il2CppPhoton.Pun;
using Il2CppRUMBLE.Players;
using MelonLoader;
using RumbleModdingAPI.RMAPI;
using UnityEngine;

namespace RumbleBibleStudy;

public static class HatAdder
{
    // Raw prefab assets from the bundle (not scene objects). Never modify these directly,
    // only the clones, since every player's hat is a fresh Instantiate of the same prefab.
    public static GameObject SantaHat;
    public static GameObject ElfHat;
    public static GameObject TopHat;

    public static void AddHat(Player player)
    {
        if (Calls.Scene.GetSceneName() != "Park") return;

        GameObject hatPrefab = IsOreo(player) ? TopHat
            : IsHost(player) ? SantaHat
            : ElfHat;
        if (hatPrefab == null) return;

        Transform cam = player.Controller?.PlayerCamera?.transform;
        if (cam == null) return;

        // worldPositionStays = false: the prefab's position/rotation/scale become the local values
        GameObject hat = GameObject.Instantiate(hatPrefab, cam, false);
        hat.SetActive(true);

        // Same layer the old SpawnAndParent used; drop this loop if the hat looks fine without it
        foreach (Transform t in hat.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = 9;
    }

    static bool IsHost(Player player)
    {
        var controller = player.Controller;
        if (controller == null) return false;

        var master = PhotonNetwork.MasterClient;
        return master != null && controller.ActorNo == master.ActorNumber;
    }

    static bool IsOreo(Player player)
    {
        return player.Data?.GeneralData?.PublicUsername == "oreotrollturbo";
    }
}