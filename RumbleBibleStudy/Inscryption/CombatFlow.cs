using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>Match steps that wait for animations. Start them with MelonCoroutines.Start or yield return them.</summary>
public static class CombatFlow
{
    /// <summary>Every card on one side attacks in turn, with a delay after each. Then that side's movement sigils run.</summary>
    public static IEnumerator ResolveCombat(BoardState board, Stage stage, Side attackingSide)
    {
        foreach (Slot slot in board.Row(attackingSide).ToArray())
        {
            CardInstance card = slot.Card;
            if (card == null || card.IsDead) continue;

            card.Attack(slot.Opposing);
            yield return stage.Timeline.Drain(); // lunge, hit, deaths, face redraws
            yield return new WaitForSeconds(AnimationConfig.AttackDelay);

            if (board.Winner != null) yield break;
        }

        // Snapshot taken before anything moves, so a card that moves right isn't processed twice
        CardInstance[] cards = board.Row(attackingSide)
            .Where(s => s.Card != null)
            .Select(s => s.Card)
            .ToArray();

        foreach (CardInstance card in cards)
        {
            if (card.IsDead || card.Slot == null) continue;

            card.AfterCombat();
            yield return stage.Timeline.Drain(); // slides, face redraws, deaths
        }
    }

    /// <summary>The card flies from the hand to the slot, then the rest of the hand re-fans.</summary>
    public static IEnumerator PlayCard(Stage stage, BoardState board, Side side,
        CardInstance card, Slot slot, List<CardInstance> hand)
    {
        hand.Remove(card);
        board.Place(card, slot);
        stage.ArrangeHand(side, hand);

        yield return stage.Timeline.Drain();
        yield return new WaitForSeconds(AnimationConfig.PlayDelay);
    }

    /// <summary>A drawn card flies out of the deck into the hand.</summary>
    public static void DrawCard(Stage stage, Side side, CardInstance card, List<CardInstance> hand)
    {
        hand.Add(card);
        card.AttachVisual(stage, stage.DeckPose(side));
        stage.ArrangeHand(side, hand);
    }

    public static IEnumerator TurnPause(Stage stage)
    {
        yield return stage.Timeline.Drain();
        yield return new WaitForSeconds(AnimationConfig.TurnDelay);
    }
}