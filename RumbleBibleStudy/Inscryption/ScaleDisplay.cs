using System.Collections;
using Il2CppInterop.Runtime.Attributes;
using MelonLoader;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>Goes on the "Scales" object of the board.</summary>
[RegisterTypeInIl2Cpp]
public class ScaleDisplay : MonoBehaviour
{
    public ScaleDisplay(System.IntPtr ptr) : base(ptr) { }

    // ---------- Angles (Y axis, negative = Leshy's side) ----------
    const float ArrowMaxAngle = 30f;
    const float ArmsMaxAngle = 13f;

    // ---------- Timing (seconds) ----------
    const float ResponseDelay = 0.2f; // tooth drop -> scale starts moving
    const float NextDropDelay = 0.5f; // scale starts moving -> next tooth drop
    const float TiltDuration = 0.3f;  // must not exceed NextDropDelay

    Transform arrow, arms, handLeft, handRight;
    Transform playerDrop, leshyDrop;
    Quaternion arrowBase, armsBase, handLeftBase, handRightBase;

    BoardState board;
    readonly Queue<Side> pending = new(); // one entry per tooth, value = side taking the damage
    readonly List<GameObject> teeth = new();
    object routine;
    int shown; // the scale value currently on display

    /// <summary>True while teeth are still dropping.</summary>
    public bool IsAnimating => routine != null;

    [HideFromIl2Cpp]
    public void Init(BoardState state)
    {
        arrow = Find("Scale/Arrow");
        arms = Find("Scale/Arms");
        handLeft = Find("Scale/Arms/HandLeft");
        handRight = Find("Scale/Arms/HandRight");
        Transform leshyPlate = Find("Scale/Arms/HandLeft/Plate_Opponent");
        Transform playerPlate = Find("Scale/Arms/HandRight/Plate_Player");
        leshyDrop = Find("Scale/Arms/HandLeft/Plate_Opponent/DropMarker");
        playerDrop = Find("Scale/Arms/HandRight/Plate_Player/DropMarker");

        arrowBase = arrow.localRotation;
        armsBase = arms.localRotation;
        handLeftBase = handLeft.localRotation;
        handRightBase = handRight.localRotation;

        MakeKinematic(leshyPlate);
        MakeKinematic(playerPlate);

        if (board != null) board.DamageDealt -= OnDamage;
        board = state;
        board.DamageDealt += OnDamage;

        ResetScale();
    }

    /// <summary>Removes all teeth and snaps to the board's current value.</summary>
    public void ResetScale()
    {
        StopRoutine();
        pending.Clear();
        foreach (GameObject tooth in teeth)
            if (tooth != null) Destroy(tooth);
        teeth.Clear();

        shown = board?.Scale ?? 0;
        Apply(shown);
    }

    void OnDestroy()
    {
        StopRoutine();
        if (board != null) board.DamageDealt -= OnDamage;
    }

    void StopRoutine()
    {
        if (routine != null) MelonCoroutines.Stop(routine);
        routine = null;
    }

    [HideFromIl2Cpp]
    void OnDamage(Side target, int amount)
    {
        for (int i = 0; i < amount; i++) pending.Enqueue(target);
        routine ??= MelonCoroutines.Start(Animate());
    }

    [HideFromIl2Cpp]
    IEnumerator Animate()
    {
        // Wait one frame so "routine" is assigned before this can finish
        yield return null;

        while (pending.Count > 0)
        {
            Side target = pending.Dequeue();
            DropTooth(target == Side.Leshy ? leshyDrop : playerDrop);
            yield return new WaitForSeconds(ResponseDelay);

            int from = shown;
            shown += target == Side.Leshy ? 1 : -1;

            for (float t = 0f; t < TiltDuration; t += Time.deltaTime)
            {
                Apply(Mathf.Lerp(from, shown, Mathf.SmoothStep(0f, 1f, t / TiltDuration)));
                WakeTeeth();
                yield return null;
            }
            Apply(shown);
            WakeTeeth();

            yield return new WaitForSeconds(NextDropDelay - TiltDuration);
        }

        routine = null;
    }

    /// <param name="value">-ScaleLimit..+ScaleLimit, may be between notches.</param>
    void Apply(float value)
    {
        float fraction = value / BoardState.ScaleLimit;
        float arrowAngle = -fraction * ArrowMaxAngle; // 6 degrees per damage
        float armsAngle = -fraction * ArmsMaxAngle;   // 2.6 degrees per damage

        arrow.localRotation = Quaternion.Euler(0f, arrowAngle, 0f) * arrowBase;
        arms.localRotation = Quaternion.Euler(0f, armsAngle, 0f) * armsBase;

        // Cancel the arms' rotation so both plates keep their orientation
        Quaternion counter = Quaternion.Inverse(armsBase) * Quaternion.Euler(0f, -armsAngle, 0f) * armsBase;
        handLeft.localRotation = counter * handLeftBase;
        handRight.localRotation = counter * handRightBase;
    }

    void DropTooth(Transform marker)
    {
        if (InscryptionAssetStorage.ToothDice == null) return;

        // Parented to Scales (which never tilts) so teeth inherit the board's size
        GameObject tooth = Instantiate(InscryptionAssetStorage.ToothDice, transform,true);
        tooth.GetComponent<MeshCollider>().convex = true;
        Vector3 jitter = UnityEngine.Random.insideUnitSphere * (0.01f * transform.lossyScale.x);
        tooth.transform.position = marker.position + jitter;
        tooth.transform.rotation = UnityEngine.Random.rotation;
        tooth.SetActive(true);

        MeshCollider mesh = tooth.GetComponentInChildren<MeshCollider>();
        if (mesh != null) mesh.convex = true;
        else if (tooth.GetComponentInChildren<Collider>() == null) tooth.AddComponent<BoxCollider>();

        Rigidbody body = tooth.GetComponent<Rigidbody>();
        if (body == null) body = tooth.AddComponent<Rigidbody>();
        body.isKinematic = false;
        body.useGravity = true;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        teeth.Add(tooth);
    }

    // Sleeping bodies don't notice a plate moving underneath them
    void WakeTeeth()
    {
        foreach (GameObject tooth in teeth)
            if (tooth != null) tooth.GetComponent<Rigidbody>().WakeUp();
    }

    static void MakeKinematic(Transform plate)
    {
        Rigidbody body = plate.GetComponent<Rigidbody>();
        if (body == null) body = plate.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
    }

    Transform Find(string path)
    {
        Transform found = transform.Find(path);
        if (found == null) MelonLogger.Error($"[Inscryption] Scales: missing child {path}");
        return found;
    }
}