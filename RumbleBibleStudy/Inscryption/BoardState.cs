using System.Collections.Generic;
using System.Linq;

namespace RumbleBibleStudy.Inscryption;

public enum Side { Player, Leshy }

/// <summary>Things outside the board. Implement this in your match class.</summary>
public interface IMatch
{
    void AddBones(Side side, int amount);
    void AddToHand(Side side, CardInstance card);
    void PlayFromHand(Side side, CardInstance card, Slot slot);
    void Tutor(Side side);
    void GiveConsumable(Side side);
}

public class Slot
{
    public BoardState Board;
    public Side Side;
    public int Index;
    public bool Upcoming;
    public CardInstance Card;

    Slot[] Row => Upcoming ? Board.Upcoming : Board.Row(Side);
    public Slot Left => Index > 0 ? Row[Index - 1] : null;
    public Slot Right => Index < BoardState.Width - 1 ? Row[Index + 1] : null;
    public Slot Opposing => Upcoming ? null : Board.Row(Side == Side.Player ? Side.Leshy : Side.Player)[Index];
}

public class BoardState
{
    public const int Width = 4;
    public const int ScaleLimit = 5;

    public readonly IMatch Match;
    public readonly Slot[] Player, Leshy, Upcoming;

    /// <summary>Set by Stage. Null in headless or simulated matches, which then skip all visuals.</summary>
    public Stage Stage { get; set; }

    // +5 is Leshy's end (player wins), -5 is the player's end (Leshy wins)
    public int Scale { get; private set; }

    public Side? Winner =>
        Scale >= ScaleLimit ? Side.Player :
        Scale <= -ScaleLimit ? Side.Leshy : null;

    /// <summary>Side that took damage, and how far the scale actually moved.</summary>
    public event System.Action<Side, int> DamageDealt;

    public BoardState(IMatch match)
    {
        Match = match;
        Player = MakeRow(Side.Player, false);
        Leshy = MakeRow(Side.Leshy, false);
        Upcoming = MakeRow(Side.Leshy, true);
    }

    Slot[] MakeRow(Side side, bool upcoming) => Enumerable.Range(0, Width)
        .Select(i => new Slot { Board = this, Side = side, Index = i, Upcoming = upcoming })
        .ToArray();

    /// <param name="target">The side taking the damage.</param>
    public void DealDamage(Side target, int amount)
    {
        int before = Scale;
        int change = target == Side.Leshy ? amount : -amount;
        Scale = System.Math.Clamp(Scale + change, -ScaleLimit, ScaleLimit);

        int moved = System.Math.Abs(Scale - before);
        if (moved > 0) DamageDealt?.Invoke(target, moved);
    }

    public Slot[] Row(Side side) => side == Side.Player ? Player : Leshy;

    // Cards in play (upcoming cards are not in play yet)
    public List<CardInstance> Cards() =>
        Player.Concat(Leshy).Where(s => s.Card != null).Select(s => s.Card).ToList();

    public bool Place(CardInstance card, Slot slot)
    {
        bool fromUpcoming = card.Slot != null && card.Slot.Upcoming; // already on the table, just stepping up

        slot.Card = card;
        card.Slot = slot;

        // Cards that never sat in a hand (Leshy's draws, spawned cards) appear at their deck
        if (card.Visual == null && Stage != null)
            card.AttachVisual(Stage, Stage.DeckPose(slot.Side));

        if (fromUpcoming) card.Visual?.QueueSlideToSlot(slot);
        else card.Visual?.QueueMoveToSlot(slot);              

        if (slot.Upcoming) return true;

        card.OnPlaced();
        foreach (CardInstance other in Cards())
            if (other != card) other.OnOtherPlaced(card);
        Settle();
        return true;
    }

    public bool Move(CardInstance card, Slot to)
    {
        if (to == null || to.Card != null || card.Slot == null) return false;
        card.Slot.Card = null;
        to.Card = card;
        card.Slot = to;
        card.Visual?.QueueSlideToSlot(to); // slides, e.g. Whackamole
        Settle();
        return true;
    }

    public void Remove(CardInstance card)
    {
        if (card.Slot == null) return;
        card.Slot.Card = null;
        card.Slot = null;
    }

    /// <summary>
    /// Queues a face redraw for anything whose power, health or sigils changed (neighbour buffs and so on).
    /// Only queues when the snapshot actually differs, so calling it often is cheap.
    /// </summary>
    public void Settle()
    {
        foreach (CardInstance c in Cards()) c.Visual?.QueueRefresh();
    }

    /// <summary>Empties the board without triggering any death effects. Call Stage.Clear() first.</summary>
    public void Clear()
    {
        foreach (Slot slot in Player.Concat(Leshy).Concat(Upcoming))
        {
            if (slot.Card != null) slot.Card.Slot = null;
            slot.Card = null;
        }
        Scale = 0;
    }
}