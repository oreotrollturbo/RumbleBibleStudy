using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>Where things are in the world, plus the timeline all visuals share.</summary>
public class Stage
{
    public const float SlotLiftY = 0.01f;
    public const float BoardCardScale = 0.16f;
    public const float HandCardScale = 0.16f;
    const float HandSpread = 0.19f;
    static readonly Vector3 BoardRotation = new(0f, 180f, 0f);

    public readonly Timeline Timeline = new();
    public readonly GameObject Table;

    readonly Dictionary<Slot, Transform> anchors = new();
    readonly Dictionary<Side, Transform> handAnchors = new();
    readonly List<CardVisual> visuals = new();

    public Stage(GameObject table, BoardState board, Transform boardTransform,
                 DeckDisplay playerDeck, DeckDisplay leshyDeck)
    {
        Table = table;

        RegisterRow(board.Player, boardTransform.GetChild(0), 0);
        RegisterRow(board.Leshy, boardTransform.GetChild(1), 0);
        RegisterRow(board.Upcoming, boardTransform.GetChild(1), 4);

        handAnchors[Side.Player] = playerDeck.Anchor;
        handAnchors[Side.Leshy] = leshyDeck.Anchor;

        board.Stage = this;
    }

    void RegisterRow(Slot[] row, Transform parent, int firstChild)
    {
        for (int i = 0; i < row.Length && firstChild + i < parent.childCount; i++)
            anchors[row[i]] = parent.GetChild(firstChild + i);
    }

    public CardPose SlotPose(Slot slot)
    {
        Transform a = anchors[slot];
        return new CardPose(
            a.position + new Vector3(0f, SlotLiftY, 0f),
            (a.rotation * Quaternion.Euler(BoardRotation)).eulerAngles,
            Vector3.one * BoardCardScale);
    }

    /// <summary>A simple fan. Replace with your own layout if the hand already has one.</summary>
    public CardPose HandPose(Side side, int index, int count)
    {
        Transform a = handAnchors[side];
        float x = (index - (count - 1) * 0.5f) * HandSpread;
        Vector3 local = new(x / a.lossyScale.x, 0f, -index * 0.002f);
        return new CardPose(a.TransformPoint(local), a.rotation.eulerAngles, Vector3.one * HandCardScale);
    }

    public CardPose DeckPose(Side side) => HandPose(side, 0, 1);

    /// <summary>Re-fans a hand. All cards move together.</summary>
    public void ArrangeHand(Side side, IReadOnlyList<CardInstance> hand)
    {
        var moves = new List<CardAnimation>();
        for (int i = 0; i < hand.Count; i++)
        {
            CardVisual v = hand[i].Visual;
            if (v == null) continue;
            moves.Add(v.CreateMove(HandPose(side, i, hand.Count), AnimationConfig.HandTime, Vector3.zero));
        }
        if (moves.Count > 0) Timeline.EnqueueParallel(moves);
    }

    public void Register(CardVisual v) => visuals.Add(v);
    public void Unregister(CardVisual v) => visuals.Remove(v);

    /// <summary>Stops animating and destroys every card object (match reset or end).</summary>
    public void Clear()
    {
        Timeline.Clear();
        foreach (CardVisual v in visuals.ToArray()) v.Dispose();
        visuals.Clear();
    }
}