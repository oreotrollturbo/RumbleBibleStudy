using MelonLoader;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>The card object for one CardInstance. Every change is queued on the stage's timeline.</summary>
public sealed class CardVisual
{
    readonly CardInstance card;
    readonly Stage stage;
    public GameObject root
        ;
    RenderTexture face;
    CardLook shown, queued;

    /// <summary>
    /// True once a queued move has put this card on a slot. Every later slot move (upcoming to the
    /// Leshy row, strafing, etc.) is a flat slide, and only the first one from the hand is a flight.
    /// </summary>
    bool queuedOnBoard;

    public bool Alive => root != null;

    /// <summary>Where the card was before a lunge, so it can return.</summary>
    public CardPose? RestPose;
    
    /// <summary>World-space offset (hover/select lift) added on top of whatever the animations set.</summary>
    public Vector3 Offset { get; private set; }

    public void SetLift(Vector3 lift)
    {
        if (root == null || lift == Offset) return;
        root.transform.position += lift - Offset; // moves now, even when nothing is animating
        Offset = lift;
    }

    public CardPose Pose
    {
        get
        {
            Transform t = root.transform;
            return new CardPose(t.position - Offset, t.eulerAngles, t.lossyScale);
        }
    }

    public static CardVisual Create(CardInstance card, Stage stage, CardPose start)
    {
        if (InscryptionAssetStorage.BendableCard == null)
        {
            MelonLogger.Error("[Inscryption] No BendableCard prefab");
            return null;
        }

        RenderTexture face = CardFaceRenderer.Render(card);
        if (face == null) return null;

        GameObject obj = UnityEngine.Object.Instantiate(InscryptionAssetStorage.BendableCard);
        obj.SetActive(true);
        foreach (Transform t in obj.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
        foreach (Collider c in obj.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        CardFaceRenderer.ApplyTo(obj, card, face);

        obj.transform.SetParent(stage.Table.transform, true); // hidden together with the table

        var visual = new CardVisual(card, stage, obj, face);
        visual.Apply(start);
        stage.Register(visual);
        return visual;
    }

    CardVisual(CardInstance card, Stage stage, GameObject root, RenderTexture face)
    {
        this.card = card;
        this.stage = stage;
        this.root = root;
        this.face = face;
        shown = queued = CardLook.Of(card);
    }

    // ---- Queue API (called from game logic) ----

    public void Queue(CardAnimation animation) => stage.Timeline.Enqueue(animation);

    public CardAnimation CreateMove(CardPose target, float? time = null, Vector3? arc = null, bool lockY = false) =>
        new MoveAnimation(this, target, time ?? AnimationConfig.FlyTime, arc ?? AnimationConfig.Arc, lockY);

    /// <summary>Flat slide: no arc, Y stays at the starting height.</summary>
    public CardAnimation CreateSlide(CardPose target, float? time = null) =>
        CreateMove(target, time, Vector3.zero, lockY: true);

    public void QueueMoveTo(CardPose target, float? time = null, Vector3? arc = null) =>
        Queue(CreateMove(target, time, arc));

    /// <summary>
    /// Flies from the hand to a slot the first time. A card that is already on the board
    /// (upcoming slot to the Leshy row, for example) slides instead of jumping.
    /// </summary>
    public void QueueMoveToSlot(Slot slot)
    {
        if (queuedOnBoard) Queue(CreateSlide(stage.SlotPose(slot)));
        else QueueMoveTo(stage.SlotPose(slot));
        queuedOnBoard = true;
    }

    /// <summary>Slot to slot on the board (sigil movement): flat slide, no jump.</summary>
    public void QueueSlideToSlot(Slot slot)
    {
        queuedOnBoard = true;
        Queue(CreateSlide(stage.SlotPose(slot)));
    }

    public void QueueLungeOut(Slot target) =>
        Queue(new LungeOutAnimation(this, stage.SlotPose(target).Position,
            AnimationConfig.LungeDistance, AnimationConfig.LungeTime));

    public void QueueLungeBack() => Queue(new LungeBackAnimation(this, AnimationConfig.LungeTime));

    public void QueueDeath() => Queue(new DeathAnimation(this, AnimationConfig.Sink, AnimationConfig.DeathTime));

    /// <summary>
    /// Snapshots the card now and redraws the face from that snapshot when the step plays,
    /// so two hits in one resolution show two separate faces.
    /// </summary>
    public void QueueRefresh()
    {
        CardLook look = CardLook.Of(card);
        if (!look.Differs(queued)) return;
        queued = look;
        stage.Timeline.Do(() => Redraw(look));
    }

    // ---- Used by animations ----

    public void Apply(CardPose pose) => Apply(pose.Position, pose.Quat, pose.Scale);

    public void Apply(Vector3 position, Quaternion rotation, Vector3 worldScale)
    {
        if (root == null) return;
        Transform t = root.transform;
        t.SetPositionAndRotation(position + Offset, rotation);

        Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(
            p.x != 0f ? worldScale.x / p.x : 0f,
            p.y != 0f ? worldScale.y / p.y : 0f,
            p.z != 0f ? worldScale.z / p.z : 0f);
    }

    void Redraw(CardLook look)
    {
        if (root == null) return;

        CardInstance ghost = CardInstance.FromLook(look);
        if (look.FaceDiffers(shown)) CardFaceRenderer.Render(ghost, face);
        if (look.Back != shown.Back) CardFaceRenderer.ApplyTo(root, ghost, face);
        shown = look;
    }

    public void Dispose()
    {
        stage.Unregister(this);

        if (root != null)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            foreach (Material m in r.sharedMaterials)
                if (m != null) UnityEngine.Object.Destroy(m);
            UnityEngine.Object.Destroy(root);
            root = null;
        }

        if (face != null)
        {
            UnityEngine.Object.Destroy(face);
            face = null;
        }
    }
}