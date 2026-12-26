using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using RumbleModdingAPI.RMAPI;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>The hand used to pick cards.</summary>
public static class TableInput
{
    // Assign the same transform your other mod uses as rightHandTransform, again after each map load
    public static Transform RightHand;
}

/// <summary>
/// Input only: proximity hover and trigger selection. The card objects themselves belong to
/// CardVisual, this just lifts them.
/// </summary>
public class TableControls
{
    const float PressThreshold = 0.7f;
    const float ReleaseThreshold = 0.4f;
    const float HoverRange = 0.5f;       // world units (meters)
    const float HoverLiftWorld = 0.05f;  // world units (meters) when a hand card is hovered
    const float SelectLiftWorld = 0.11f; // world units (meters) when a card is selected via trigger
    const float ObjectLiftWorld = 0.03f; // world units (meters) for deck / squirrel when hovered
    const float DrawWatchSeconds = 3f;   // how long after pressing a draw pile we wait for the hand to grow

    // While a card is picked up, tile distances count for this fraction, so tiles win over everything near them
    const float SelectedTileBias = 0.5f;

    // After the blood is paid the tokens stay up this long, so the last one is seen flipping
    const float TokenLinger = 0.6f;

    // Pause between picking the last sacrifice and the cards dying, so its marker animation can play
    const float LastSacrificeDelay = 0.6f;

    // Tile tint colors ("Tint" on the TextMeshPro/Sprite shader is the _Color property)
    static readonly Color SlotBase       = Hex("FF8900");
    static readonly Color SlotHighlight  = Hex("FFA742");
    static readonly Color QueueBase      = Hex("959595");
    static readonly Color QueueHighlight = Hex("D7D7D7");

    // A hovered bell swaps its material for the glowing one (InscryptionAssetStorage.BellGlowingMat)
    // and back when the hand moves away. Only slots whose material name starts with this are swapped.
    const string BellMaterialName = "BellMat";

    // The only parts of a bell that glow (object names inside the bell)
    static readonly string[] BellGlowParts = { "BellPin", "BellEyes" };

    // The pin on each bell that is pushed in when the bell is rung (a child of the bell, found by name)
    const string BellPinName = "pin";         
    const float BellPinDownZ = 0.918f;         // local z when pushed in (resting is 1.01, read from the pin at startup)
    const float BellPinDuration = 0.5f;        // seconds to push in
    const bool BellPinReturns = true;          // true = pops back out afterwards (same duration), false = stays in

    static readonly Side[] Sides = { Side.Player, Side.Leshy };

    bool paying; // the last sacrifice is animating, trigger presses are ignored

    static Color Hex(string hex) =>
        ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.white;

    class HandState
    {
        public CardInstance Selected;
        public readonly List<CardInstance> Sacrifices = new();
    }

    /// <summary>One renderer of a bell, with its normal and its glowing material slots.</summary>
    class BellRenderer
    {
        public Renderer Renderer;
        public Material[] Normal;
        public Material[] Glowing;
    }

    /// <summary>Something on the board that can be hovered and triggered (everything except hand cards).</summary>
    class Target
    {
        public Transform Anchor;
        public Vector3 LocalBase;      // anchor's resting local position
        public Action OnPress;
        public Func<Slot> GetSlot;     // set for board tiles, null otherwise
        public Func<bool> IsActive;    // null = always a target; false = ignored completely
        public bool LiftOnHover;       // deck, squirrel
        public bool IsLifted;
        public bool IsQueue;           // upcoming (queue) slot vs. player slot
        public Material TileMaterial;  // per-tile instance, so tiles never share a color
        public List<BellRenderer> Glow;     // the bell's renderers, null for everything else
        public List<Transform> HoverParts;  // the bell's meshes: the hand is measured to their middle
        public bool IsGlowing;
        public Side BellSide;          // whose bell this is (bells only)

        public Vector3 BaseWorld => Anchor.parent != null
            ? Anchor.parent.TransformPoint(LocalBase)
            : LocalBase;

        /// <summary>Where the hand is measured to. A bell's root can sit far from its meshes.</summary>
        public Vector3 HoverPoint()
        {
            if (HoverParts == null || HoverParts.Count == 0) return BaseWorld;

            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (Transform part in HoverParts)
            {
                if (part == null) continue;
                sum += part.position;
                count++;
            }

            return count > 0 ? sum / count : BaseWorld;
        }
    }

    readonly InscryptionMatch match;
    readonly GameObject table;
    readonly SacrificeTokenDisplay sacrificeTokens;
    readonly Dictionary<Side, Transform> bells = new();
    readonly Dictionary<Side, Transform> bellPins = new();
    readonly Dictionary<Side, float> bellPinRestZ = new();
    readonly Dictionary<Side, int> bellPinToken = new(); // bumped on every press, so an old animation stops itself
    readonly Dictionary<CardInstance, SacrificeMarker> markers = new(); // one per card object, created off
    readonly List<CardInstance> staleMarkers = new();
    readonly Dictionary<Side, HandState> states = new()
    {
        { Side.Player, new() },
        { Side.Leshy, new() }
    };
    readonly HashSet<CardInstance> lifted = new(); // cards currently carrying a lift offset
    readonly List<Target> targets = new();

    CardInstance hoveredCard;
    Target hoveredTarget;
    Target highlightedTile; // the tile currently highlighted
    bool triggerDown;
    bool warnedMissingHand;
    float tokenLingerUntil;
    int tokenLingerCount;

    // Draw tracking. If InscryptionMatch already knows "has drawn this turn", use that instead.
    bool playerHasDrawn;
    int drawBaseline;      // hand size when a draw pile was pressed
    float drawWatchUntil;  // 0 = not waiting for a draw

    public static void Attach(InscryptionMatch match, GameObject table, Transform board) =>
        new TableControls(match, table, board);

    TableControls(InscryptionMatch match, GameObject table, Transform board)
    {
        this.match = match;
        this.table = table;
        sacrificeTokens = new SacrificeTokenDisplay(board);

        // ---------- Fill these in with objects inside the board, e.g. board.Find("Some/Child") ----------
        Transform drawDeckAnchor = board.GetChild(6).GetChild(0);
        Transform drawSquirrelAnchor = board.GetChild(6).GetChild(1);

        // The two bells are children 3 and 4, but which one belongs to whom is decided by where they
        // stand: the player's bell is the one nearer the player's side of the table.
        Transform bellA = board.GetChild(3);
        Transform bellB = board.GetChild(4);
        Vector3 playerSide = match.HandAnchor(Side.Player).position;
        bool aIsPlayers = Vector3.Distance(CenterOf(bellA), playerSide) <= Vector3.Distance(CenterOf(bellB), playerSide);
        Transform playerEndTurnAnchor = aIsPlayers ? bellA : bellB;
        Transform leshyEndTurnAnchor = aIsPlayers ? bellB : bellA;
        MelonLogger.Msg($"[Inscryption] Player's bell is '{playerEndTurnAnchor.name}', Leshy's bell is '{leshyEndTurnAnchor.name}'");

        // Entry 0 to 3 of both arrays are board columns 0 to 3, so entry 0 of each must face the other
        Transform[] playerSlotAnchors =
        {
            board.GetChild(0).GetChild(0), // column 0
            board.GetChild(0).GetChild(1), // column 1
            board.GetChild(0).GetChild(2), // column 2
            board.GetChild(0).GetChild(3)  // column 3
        };
        Transform[] upcomingSlotAnchors =
        {
            board.GetChild(1).GetChild(4), // column 0
            board.GetChild(1).GetChild(5), // column 1
            board.GetChild(1).GetChild(6), // column 2
            board.GetChild(1).GetChild(7)  // column 3
        };

        // The draw piles stop being targets once the player has drawn, or has a card picked up
        Func<bool> drawPilesActive = () => match.CanDraw(Side.Player) && states[Side.Player].Selected == null;

        AddObject(drawDeckAnchor, () => PressDraw(() => match.DrawFromDeck(Side.Player)), drawPilesActive);
        AddObject(drawSquirrelAnchor, () => PressDraw(() => match.DrawSquirrel(Side.Player)), drawPilesActive);
        AddBell(playerEndTurnAnchor, Side.Player);
        AddBell(leshyEndTurnAnchor, Side.Leshy);

        for (int i = 0; i < BoardState.Width; i++)
        {
            int column = i; // each target needs its own copy
            AddTile(playerSlotAnchors[i], () => match.Board.Player[column], false);
            AddTile(upcomingSlotAnchors[i], () => match.Board.Upcoming[column], true);
        }

        MelonCoroutines.Start(Run());
    }

    /// <summary>The middle of an object's meshes (the object's own origin can be far from them).</summary>
    static Vector3 CenterOf(Transform anchor)
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (Renderer renderer in anchor.GetComponentsInChildren<Renderer>(true))
        {
            sum += renderer.transform.position;
            count++;
        }

        return count > 0 ? sum / count : anchor.position;
    }

    // ---------- Target setup ----------
    void AddObject(Transform anchor, Action onPress, Func<bool> isActive = null)
    {
        targets.Add(new Target
        {
            Anchor = anchor,
            LocalBase = anchor.localPosition,
            OnPress = onPress,
            IsActive = isActive,
            LiftOnHover = true
        });
    }

    /// <summary>
    /// A combat bell. While hovered on its side's turn, the materials of its pin and eyes are swapped
    /// for the glowing material from the bundle, and swapped back when the hand moves away. The renderers' shared materials are swapped,
    /// so no material copies are made. Ringing the bell also pushes its pin in (see PressBellPin).
    /// </summary>
    void AddBell(Transform anchor, Side side)
    {
        bells[side] = anchor;

        Material glowMaterial = InscryptionAssetStorage.BellGlowingMat;
        if (glowMaterial == null)
            MelonLogger.Warning("[Inscryption] BellGlowingMat is missing, the bells will not glow.");

        var glow = new List<BellRenderer>();
        var parts = new List<Transform>();
        var seenMaterials = new HashSet<string>();

        foreach (Renderer renderer in anchor.GetComponentsInChildren<Renderer>(true))
        {
            // The shadow under the bell is not part of the bell
            if (renderer.name.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) >= 0) continue;

            Material[] normal = renderer.sharedMaterials.ToArray();
            bool hasBellMaterial = false;

            foreach (Material material in normal)
            {
                if (material == null) continue;
                seenMaterials.Add(material.name);
                hasBellMaterial |= IsBellMaterial(material);
            }

            // The hand is still measured to the middle of the whole bell
            if (hasBellMaterial) parts.Add(renderer.transform);

            if (!BellGlowParts.Contains(renderer.name, StringComparer.OrdinalIgnoreCase)) continue;

            // Swap the BellMat slots, or every slot if this part uses some other material
            Material[] glowing = normal
                .Select(m => glowMaterial != null && (!hasBellMaterial || IsBellMaterial(m)) ? glowMaterial : m)
                .ToArray();

            glow.Add(new BellRenderer { Renderer = renderer, Normal = normal, Glowing = glowing });
        }

        MelonLogger.Msg($"[Inscryption] Bell '{anchor.name}': {glow.Count} part(s) can glow, " +
                        $"glow material: {(glowMaterial != null ? glowMaterial.name : "none")}");
        if (glow.Count < BellGlowParts.Length)
            MelonLogger.Warning($"[Inscryption] Bell '{anchor.name}' is missing one of [{string.Join(", ", BellGlowParts)}]. " +
                                $"Materials found: [{string.Join(", ", seenMaterials)}]");

        // The pin that gets pushed in when the bell is rung
        Transform pin = FindBellPin(anchor);
        if (pin != null)
        {
            bellPins[side] = pin;
            bellPinRestZ[side] = pin.localPosition.z;
            bellPinToken[side] = 0;
            MelonLogger.Msg($"[Inscryption] Bell '{anchor.name}': pin '{pin.name}', resting local z = {pin.localPosition.z}");
        }
        else
        {
            var names = new List<string>();
            foreach (Transform child in anchor.GetComponentsInChildren<Transform>(true)) names.Add(child.name);
            MelonLogger.Warning($"[Inscryption] No pin ('{BellPinName}') found under bell '{anchor.name}'. Children: [{string.Join(", ", names)}]");
        }

        targets.Add(new Target
        {
            Anchor = anchor,
            LocalBase = anchor.localPosition,
            OnPress = () => PressEndTurn(side),
            LiftOnHover = false,
            Glow = glow,
            BellSide = side,
            HoverParts = parts
        });
    }

    static bool IsBellMaterial(Material material) =>
        material != null && material.name.StartsWith(BellMaterialName, StringComparison.OrdinalIgnoreCase);

    /// <summary>The bell's pin: a child named exactly BellPinName, otherwise one whose name contains it.</summary>
    static Transform FindBellPin(Transform bell)
    {
        Transform contains = null;
        foreach (Transform child in bell.GetComponentsInChildren<Transform>(true))
        {
            if (child == bell) continue;
            if (string.Equals(child.name, BellPinName, StringComparison.OrdinalIgnoreCase)) return child;
            if (contains == null && child.name.IndexOf(BellPinName, StringComparison.OrdinalIgnoreCase) >= 0)
                contains = child;
        }

        return contains;
    }

    void AddTile(Transform anchor, Func<Slot> getSlot, bool isQueue)
    {
        // The Quad with the "Slot" material: on the anchor itself or one of its children
        Renderer renderer = anchor.GetComponent<Renderer>();
        if (renderer == null) renderer = anchor.GetComponentInChildren<Renderer>(true);

        Material instance = null;
        if (renderer != null)
        {
            instance = renderer.material; // .material (not .sharedMaterial) clones it for this tile only
            instance.SetColor("_Color", isQueue ? QueueBase : SlotBase);
        }
        else
        {
            MelonLogger.Warning($"[Inscryption] No Renderer found under tile '{anchor.name}'.");
        }

        targets.Add(new Target
        {
            Anchor = anchor,
            LocalBase = anchor.localPosition,
            GetSlot = getSlot,
            OnPress = () => PressSlot(getSlot()),
            LiftOnHover = false,
            IsQueue = isQueue,
            TileMaterial = instance
        });
    }

    // ---------- Draw piles and end turn ----------
    void PressDraw(Action draw)
    {
        drawBaseline = match.Hand(Side.Player).Count;
        drawWatchUntil = Time.time + DrawWatchSeconds;
        draw();
        WatchDraw(); // a draw that lands instantly is noticed right away
    }

    /// <summary>The player has drawn once their hand has grown after pressing a draw pile.</summary>
    void WatchDraw()
    {
        if (drawWatchUntil <= 0f) return;

        if (match.Hand(Side.Player).Count > drawBaseline)
        {
            playerHasDrawn = true;
            drawWatchUntil = 0f;
        }
        else if (Time.time > drawWatchUntil)
        {
            drawWatchUntil = 0f; // nothing was drawn (empty pile, refused press)
        }
    }

    void PressEndTurn(Side side)
    {
        bool allowed = match.CanPlay(side); // a refused press must not reset the draw
        MelonLogger.Msg($"[Inscryption] {side}'s bell pressed (turn: {match.Turn}, phase: {match.Phase}) -> " +
                        (allowed ? "ending the turn" : "ignored"));

        if (allowed) PlayBellSound(side);
        if (allowed) PressBellPin(side);

        match.EndTurn(side);
        if (!allowed) return;

        // Next turn starts fresh: draw first, nothing carried over
        playerHasDrawn = false;
        drawWatchUntil = 0f;
        HandState player = states[Side.Player];
        player.Selected = null;
        player.Sacrifices.Clear();
    }

    /// <summary>Called when a bell is rung, which is when its side's turn ends. Put the bell sound here.</summary>
    void PlayBellSound(Side side)
    {
        Transform bell = bells[side];
        if (bell == null) return;

        // TODO: play the bell sound, e.g. at bell.position
    }

    /// <summary>Pushes the rung bell's pin in (local z down to BellPinDownZ) over BellPinDuration seconds.</summary>
    void PressBellPin(Side side)
    {
        if (!bellPins.TryGetValue(side, out Transform pin) || pin == null) return;

        int token = ++bellPinToken[side]; // a newer press cancels an older animation
        MelonCoroutines.Start(AnimatePin(side, pin, bellPinRestZ[side], token));
    }

    IEnumerator AnimatePin(Side side, Transform pin, float restZ, int token)
    {
        // In, from wherever the pin is right now
        float startZ = pin.localPosition.z;
        for (float t = 0f; t < BellPinDuration; t += Time.deltaTime)
        {
            if (pin == null || bellPinToken[side] != token) yield break;
            SetPinZ(pin, Mathf.Lerp(startZ, BellPinDownZ, t / BellPinDuration));
            yield return null;
        }

        if (pin == null || bellPinToken[side] != token) yield break;
        SetPinZ(pin, BellPinDownZ);
        if (!BellPinReturns) yield break;

        // Back out
        for (float t = 0f; t < BellPinDuration; t += Time.deltaTime)
        {
            if (pin == null || bellPinToken[side] != token) yield break;
            SetPinZ(pin, Mathf.Lerp(BellPinDownZ, restZ, t / BellPinDuration));
            yield return null;
        }

        if (pin != null && bellPinToken[side] == token) SetPinZ(pin, restZ);
    }

    static void SetPinZ(Transform pin, float z)
    {
        Vector3 position = pin.localPosition;
        position.z = z;
        pin.localPosition = position;
    }

    // ---------- Tile highlight ----------
    /// <summary>
    /// Called with true when the hand gets closest to this tile, and false when it stops being
    /// the closest. Only ever touches this tile's own material instance.
    /// </summary>
    void HighlightTile(Target tile, bool highlighted)
    {
        if (tile?.TileMaterial == null) return;

        Color color = tile.IsQueue
            ? (highlighted ? QueueHighlight : QueueBase)
            : (highlighted ? SlotHighlight : SlotBase);

        tile.TileMaterial.SetColor("_Color", color);
    }

    // ---------- Slots ----------
    void PressSlot(Slot slot)
    {
        Side side = slot.Side;
        HandState state = states[side];
        CardInstance card = state.Selected;
        if (card == null || !match.CanPlay(side)) return;

        CardDefinitions def = card.Definitions;
        bool needsBlood = side == Side.Player && def.CostType == CostType.Blood &&
                          def.CostAmount > 0 && !match.HasPaid(card);

        if (needsBlood)
        {
            // Still paying: pressing a card marks or unmarks it for sacrifice
            if (slot.Card == null || !slot.Card.CanBeSacrificed) return;
            if (!state.Sacrifices.Remove(slot.Card)) state.Sacrifices.Add(slot.Card);

            int blood = state.Sacrifices.Sum(s => s.BloodValue());
            MelonLogger.Msg($"[Inscryption] Blood: {blood}/{def.CostAmount}");

            // Enough: the marked cards die after a short pause, before the new card is played
            if (blood >= def.CostAmount) MelonCoroutines.Start(PayAfterDelay(state, card, def));
            return;
        }

        // Paid for, free, or bones: this press picks where the card goes
        PlayResult result = match.TryPlay(side, card, slot);
        MelonLogger.Msg($"[Inscryption] {result}");

        if (result == PlayResult.Played) state.Selected = null;
    }

    /// <summary>Lets the last marker animate, then pays, unless things changed in the meantime.</summary>
    IEnumerator PayAfterDelay(HandState state, CardInstance card, CardDefinitions def)
    {
        paying = true;
        var picked = state.Sacrifices.ToList();
        yield return new WaitForSeconds(LastSacrificeDelay);
        paying = false;

        // The turn may have ended, the match reset or a picked card died while we waited
        if (state.Selected == card && match.CanPlay(Side.Player) &&
            picked.All(c => c.Slot != null && state.Sacrifices.Contains(c)))
            PaySelected(state, card, def);
    }

    /// <summary>Sacrifices the marked cards. The selected card then costs nothing and is played into any free slot.</summary>
    void PaySelected(HandState state, CardInstance card, CardDefinitions def)
    {
        var chosen = state.Sacrifices.ToList(); // the list is cleared below, the markers still need it
        PlayResult result = match.PaySacrifices(Side.Player, card, chosen);
        MelonLogger.Msg($"[Inscryption] {result}");
        if (result != PlayResult.Paid) return;

        // The cards that died keep their black marker through the death effect.
        // One that is still on the board (Sacrificial) goes back to normal.
        foreach (CardInstance sacrificed in chosen)
            if (sacrificed.Slot == null && markers.TryGetValue(sacrificed, out SacrificeMarker marker))
                marker.Committed = true;

        state.Sacrifices.Clear();

        tokenLingerCount = Math.Min(def.CostAmount, 4);
        tokenLingerUntil = Time.time + TokenLinger;
    }

    // ---------- Hands ----------
    IEnumerator Run()
    {
        while (table != null)
        {
            if (table.activeSelf) Tick();
            yield return null;
        }
    }

    void Tick()
    {
        Transform hand = TableInput.RightHand;
        if (hand == null)
        {
            if (!warnedMissingHand)
            {
                warnedMissingHand = true;
                MelonLogger.Warning("[Inscryption] TableInput.RightHand is null; hover detection is inactive.");
            }
        }
        else
        {
            warnedMissingHand = false;
        }

        WatchDraw();

        // With a card picked up the hand is aiming for a tile, not for another card
        bool anySelected = false;
        foreach (HandState s in states.Values)
            if (s.Selected != null) anySelected = true;

        var inHands = new HashSet<CardInstance>();
        float closest = HoverRange;
        hoveredCard = null;
        Target newTarget = null;

        // Hand cards
        foreach (var pair in states)
        {
            IReadOnlyList<CardInstance> cards = match.Hand(pair.Key);
            HandState state = pair.Value;
            inHands.UnionWith(cards);

            if (state.Selected != null && !cards.Contains(state.Selected)) state.Selected = null;
            if (!match.CanPlay(pair.Key)) state.Sacrifices.Clear();
            state.Sacrifices.RemoveAll(s => s.Slot == null);

            if (hand == null) continue;

            // The player's cards can't be picked until they have drawn this turn
            if (pair.Key == Side.Player && !match.CanPlay(Side.Player)) continue;

            foreach (CardInstance card in cards)
            {
                // Only the picked card can still be hovered (to put it back), not its neighbours
                if (state.Selected != null && card != state.Selected) continue;

                CardVisual visual = card.Visual;
                if (visual == null || !visual.Alive) continue;

                // Pose excludes the lift, so hover doesn't flicker
                float distance = Vector3.Distance(hand.position, visual.Pose.Position);
                if (distance < closest)
                {
                    closest = distance;
                    hoveredCard = card;
                    newTarget = null;
                }
            }
        }

        // Deck, squirrel, bells and tiles (rest position, so lifting doesn't flicker either)
        if (hand != null)
        {
            foreach (Target target in targets)
            {
                if (target.Anchor == null) continue;
                if (target.IsActive != null && !target.IsActive()) continue; // ignored right now

                float distance = Vector3.Distance(hand.position, target.HoverPoint());
                if (anySelected && target.GetSlot != null) distance *= SelectedTileBias;

                if (distance < closest)
                {
                    closest = distance;
                    hoveredCard = null;
                    newTarget = target;
                }
            }
        }

        hoveredTarget = newTarget;

        // Trigger: whatever is closest gets pressed
        float trigger = Calls.ControllerMap.RightController.GetTrigger();
        if (!triggerDown && trigger > PressThreshold)
        {
            triggerDown = true;
            if (!paying)
            {
                if (hoveredCard != null) ToggleSelect(hoveredCard);
                else hoveredTarget?.OnPress();
            }
        }
        else if (trigger <= ReleaseThreshold)
        {
            triggerDown = false;
        }

        UpdateTargetVisuals();

        // Lift hovered and selected hand cards
        foreach (var pair in states)
        {
            HandState state = pair.Value;
            foreach (CardInstance card in match.Hand(pair.Key))
            {
                float lift = card == state.Selected ? SelectLiftWorld
                           : card == hoveredCard ? HoverLiftWorld : 0f;

                card.Visual?.SetLift(Vector3.up * lift);
                if (lift > 0f) lifted.Add(card);
                else lifted.Remove(card);
            }
        }

        // A card that left the hand (played) must not keep its lift on the board
        foreach (CardInstance card in lifted.Where(c => !inHands.Contains(c)).ToList())
        {
            card.Visual?.SetLift(Vector3.zero);
            lifted.Remove(card);
        }

        // Sacrifice tokens: one per blood of the selected card, flipped as blood is paid
        int needed = 0, paid = 0;
        HandState playerState = states[Side.Player];
        CardInstance selectedCard = playerState.Selected;
        if (selectedCard != null && match.CanPlay(Side.Player))
        {
            CardDefinitions d = selectedCard.Definitions;
            if (d.CostType == CostType.Blood && d.CostAmount > 0 && !match.HasPaid(selectedCard))
            {
                needed = Math.Min(d.CostAmount, 4);
                paid = Math.Min(needed, playerState.Sacrifices.Sum(s => s.BloodValue()));
            }
        }

        // Just paid: keep them up, all flipped, for a moment
        if (needed == 0 && Time.time < tokenLingerUntil)
        {
            needed = tokenLingerCount;
            paid = needed;
        }

        sacrificeTokens.Update(needed, paid, Time.deltaTime);

        UpdateSacrificeMarkers(needed > 0 && paid < needed);
    }

    // ---------- Sacrifice markers ----------
    /// <summary>
    /// Makes sure every card object has its marker, created switched off (the prefab's own state
    /// is ignored), so no card shows one until it is asked to.
    /// </summary>
    void EnsureMarkers()
    {
        foreach (Side side in Sides)
        {
            foreach (CardInstance card in match.Hand(side)) EnsureMarker(card);
            foreach (Slot slot in match.Board.Row(side)) EnsureMarker(slot.Card);
        }

        foreach (Slot slot in match.Board.Upcoming) EnsureMarker(slot.Card);
    }

    void EnsureMarker(CardInstance card)
    {
        if (card == null || markers.ContainsKey(card)) return;

        // CardVisual.root = the BendableCard object of this card
        GameObject root = card.Visual != null && card.Visual.Alive ? card.Visual.root : null;
        SacrificeMarker marker = SacrificeMarker.Create(root);
        if (marker != null) markers[card] = marker;
    }

    /// <summary>
    /// Every player card on the board shows one of three things: nothing, the hover marker (only while
    /// still choosing sacrifices and the hand is over that card), or the picked look (black marker,
    /// splatter, blood particles), which stays until the card dies.
    /// </summary>
    void UpdateSacrificeMarkers(bool choosing)
    {
        EnsureMarkers();

        HandState player = states[Side.Player];

        Slot hoveredSlot = hoveredTarget?.GetSlot?.Invoke();
        CardInstance hoveredBoardCard = null;
        if (choosing && hoveredSlot != null && hoveredSlot.Side == Side.Player && !hoveredSlot.Upcoming &&
            hoveredSlot.Card != null && hoveredSlot.Card.CanBeSacrificed)
            hoveredBoardCard = hoveredSlot.Card;

        foreach (Slot slot in match.Board.Player)
        {
            CardInstance card = slot.Card;
            if (card == null || !markers.TryGetValue(card, out SacrificeMarker marker) || marker.Committed) continue;

            marker.Set(player.Sacrifices.Contains(card) ? MarkerState.Marked
                     : card == hoveredBoardCard ? MarkerState.Hover
                     : MarkerState.Off);
        }

        // Forget the markers whose card object is gone (died, or the match was reset)
        staleMarkers.Clear();
        foreach (var pair in markers)
            if (!pair.Value.Alive) staleMarkers.Add(pair.Key);
        foreach (CardInstance card in staleMarkers) markers.Remove(card);
    }

    void UpdateTargetVisuals()
    {
        // Raise / lower deck and squirrel objects (only touches them when state changes).
        // An ignored target is never hovered, so it drops back down by itself.
        foreach (Target target in targets)
        {
            // Bells glow while hovered, but only if ringing is allowed (only touched when the state changes)
            if (target.Glow != null)
            {
                bool shouldGlow = target == hoveredTarget && match.CanPlay(target.BellSide);
                if (shouldGlow != target.IsGlowing)
                {
                    target.IsGlowing = shouldGlow;
                    foreach (BellRenderer bellRenderer in target.Glow) SetGlow(bellRenderer, shouldGlow);
                }
                continue;
            }

            if (!target.LiftOnHover || target.Anchor == null) continue;

            bool shouldLift = target == hoveredTarget;
            if (shouldLift == target.IsLifted) continue;

            target.IsLifted = shouldLift;
            target.Anchor.position = target.BaseWorld + (shouldLift ? Vector3.up * ObjectLiftWorld : Vector3.zero);
        }

        // Tile highlight: only the single closest tile is lit, the previous one is reset first
        Target tile = hoveredTarget?.GetSlot != null ? hoveredTarget : null;
        if (tile == highlightedTile) return;

        if (highlightedTile != null) HighlightTile(highlightedTile, false);
        if (tile != null)            HighlightTile(tile, true);

        highlightedTile = tile;
    }

    static void SetGlow(BellRenderer bellRenderer, bool on)
    {
        if (bellRenderer.Renderer == null) return;
        bellRenderer.Renderer.sharedMaterials = on ? bellRenderer.Glowing : bellRenderer.Normal;
    }

    void ToggleSelect(CardInstance card)
    {
        Side side = match.Hand(Side.Player).Contains(card) ? Side.Player : Side.Leshy;
        HandState state = states[side];

        // Once the blood is paid the sacrificed cards are gone, so this card can't be put back
        if (state.Selected != null && match.HasPaid(state.Selected)) return;

        state.Selected = state.Selected == card ? null : card;
        state.Sacrifices.Clear();
    }
}