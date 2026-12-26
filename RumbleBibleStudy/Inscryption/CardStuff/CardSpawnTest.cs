using System.Collections;
using MelonLoader;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>Temporary: shows a few cards in the Park to check that card faces render.</summary>
public static class CardSpawnTest
{
    static readonly string[] CardIds = { "pronghorn", "wolf", "geck", "boulder" };

    // Tweak these if the cards are out of view, the wrong way round or the wrong size
    const float Height = 1.5f;      // above the bible study root
    const float Distance = 2f;      // forward from the campfire
    const float Spacing = 0.8f;     // between cards
    const float Delay = 1f;         // seconds between cards
    const float Scale = 1f;         // multiplies the prefab's scale
    static readonly Vector3 Rotation = Vector3.zero; // e.g. (0, 180, 0) if you only see the back

    static readonly List<(GameObject card, RenderTexture face)> spawned = new();
    static object routine;

    public static void OnMapChanged(bool isPark, Transform root)
    {
        Clear();
        if (isPark) routine = MelonCoroutines.Start(Spawn(root));
    }

    static IEnumerator Spawn(Transform root)
    {
        for (int i = 0; i < CardIds.Length; i++)
        {
            yield return new WaitForSeconds(Delay);
            SpawnCard(root, CardIds[i], i);
        }

        routine = null;
    }

    static void SpawnCard(Transform root, string id, int index)
    {
        if (InscryptionAssetStorage.BendableCard == null)
        {
            MelonLogger.Error("[CardTest] No BendableCard prefab");
            return;
        }

        CardInstance card = CardRegistry.CreateInstance(id);
        if (card == null)
        {
            MelonLogger.Error($"[CardTest] No card registered as '{id}'");
            return;
        }

        RenderTexture face = CardFaceRenderer.Render(card);
        if (face == null) return; // the renderer already logged why

        // Not parented to the root: it is hidden until study mode is turned on
        float side = (index - (CardIds.Length - 1) / 2f) * Spacing;
        GameObject cardObject = UnityEngine.Object.Instantiate(InscryptionAssetStorage.BendableCard);
        cardObject.name = "TestCard_" + id;
        cardObject.transform.position = root.TransformPoint(new Vector3(side, Height, Distance));
        cardObject.transform.rotation = root.rotation * Quaternion.Euler(Rotation) * cardObject.transform.rotation;
        cardObject.transform.localScale *= Scale;
        cardObject.SetActive(true);

        // The bundle's layers don't match the game's
        foreach (Transform t in cardObject.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = 0;

        CardFaceRenderer.ApplyTo(cardObject, card, face);
        spawned.Add((cardObject, face));
        MelonLogger.Msg($"[CardTest] Spawned {id} at {cardObject.transform.position}");
    }

    static void Clear()
    {
        if (routine != null) MelonCoroutines.Stop(routine);
        routine = null;

        foreach (var (card, face) in spawned)
        {
            if (card != null) UnityEngine.Object.Destroy(card);
            if (face != null) UnityEngine.Object.Destroy(face);
        }

        spawned.Clear();
    }
}