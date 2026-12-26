using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>Physical bone tokens that pile up at the board's BoneDrop marker. One token per bone.</summary>
public class BoneDisplay
{
    readonly Transform board;
    readonly Transform drop;
    readonly List<GameObject> tokens = new();

    public BoneDisplay(Transform board)
    {
        this.board = board;
        drop = board.Find("BoneDrop");
        if (drop == null) MelonLogger.Error("[Inscryption] Board has no BoneDrop child");
    }

    /// <summary>Drops or removes tokens until the pile matches the bone count.</summary>
    public void Sync(int count)
    {
        if (drop == null || InscryptionAssetStorage.BoneToken == null) return;

        tokens.RemoveAll(t => t == null);

        while (tokens.Count < count) tokens.Add(Spawn());

        while (tokens.Count > count)
        {
            GameObject last = tokens[tokens.Count - 1];
            tokens.RemoveAt(tokens.Count - 1);
            UnityEngine.Object.Destroy(last);
        }
    }

    GameObject Spawn()
    {
        // Parented to the board so tokens inherit its size (same as the scale's teeth)
        GameObject bone = UnityEngine.Object.Instantiate(InscryptionAssetStorage.BoneToken, board);
        Vector3 jitter = UnityEngine.Random.insideUnitSphere * (0.01f * board.lossyScale.x); // visual only
        bone.transform.position = drop.position + jitter;
        bone.transform.rotation = UnityEngine.Random.rotation;
        bone.SetActive(true);

        if (bone.GetComponentInChildren<Collider>() == null) bone.AddComponent<BoxCollider>();
        MeshCollider mesh = bone.GetComponentInChildren<MeshCollider>();
        if (mesh != null) mesh.convex = true;

        Rigidbody body = bone.GetComponent<Rigidbody>();
        if (body == null) body = bone.AddComponent<Rigidbody>();
        body.isKinematic = false;
        body.useGravity = true;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        return bone;
    }

    public void Clear() => Sync(0);
}

/// <summary>
/// The four tokens on the board, Sacrifice1blood to Sacrifice4blood (direct children of the board).
/// Shows one per blood of the card being paid for and flips one over (X rotation -90 to 90)
/// for every blood already sacrificed. Hidden, and face down again, the rest of the time.
/// </summary>
public class SacrificeTokenDisplay
{
    const float FlipSpeed = 5f; // flips per second

    readonly Transform[] tokens;
    readonly Vector3[] baseEuler; // the face down pose (X = -90)
    readonly float[] startX;      // -90, as a signed angle
    readonly float[] flip;        // 0 = face down (-90), 1 = flipped (90)

    public SacrificeTokenDisplay(Transform board)
    {
        var found = new List<Transform>();
        for (int i = 1; i <= 4; i++)
        {
            Transform token = board.Find($"Sacrifice{i}blood");
            if (token != null) found.Add(token);
        }

        if (found.Count < 4)
        {
            // Old layout: the tokens are the children of a SacrificeTokens group
            found.Clear();
            Transform root = board.Find("SacrificeTokens");
            if (root != null)
                for (int i = 0; i < root.childCount; i++) found.Add(root.GetChild(i));

            MelonLogger.Warning($"[Inscryption] Board has no Sacrifice1blood..Sacrifice4blood, using {found.Count} children of SacrificeTokens instead");
        }

        int count = found.Count;
        tokens = found.ToArray();
        baseEuler = new Vector3[count];
        startX = new float[count];
        flip = new float[count];

        for (int i = 0; i < count; i++)
        {
            baseEuler[i] = tokens[i].localEulerAngles;
            startX[i] = Mathf.DeltaAngle(0f, baseEuler[i].x); // 270 -> -90
            tokens[i].gameObject.SetActive(false);
        }

        MelonLogger.Msg($"[Inscryption] Sacrifice tokens: {string.Join(", ", found.ConvertAll(t => t.name))}");
    }

    /// <param name="shown">Tokens to show (the blood cost, 0 hides them all).</param>
    /// <param name="flipped">How many of those are flipped (blood already paid).</param>
    public void Update(int shown, int flipped, float deltaTime)
    {
        for (int i = 0; i < tokens.Length; i++)
        {
            if (tokens[i] == null) continue;

            bool active = i < shown;
            if (tokens[i].gameObject.activeSelf != active) tokens[i].gameObject.SetActive(active);

            // Hidden tokens snap back so they start face down next time
            float target = active && i < flipped ? 1f : 0f;
            flip[i] = active ? Mathf.MoveTowards(flip[i], target, FlipSpeed * deltaTime) : 0f;

            float x = startX[i] + 180f * Mathf.SmoothStep(0f, 1f, flip[i]); // -90 -> 90
            tokens[i].localEulerAngles = new Vector3(x, baseEuler[i].y, baseEuler[i].z);
        }
    }
}