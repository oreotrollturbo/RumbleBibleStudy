using System.Collections;
using Il2CppPhoton.Pun;
using MelonLoader;
using RumbleModdingAPI.RMAPI;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

public enum TurnPhase { None, Draw, Play }

public enum PlayResult
{
    Played, Paid, NotYourTurn, MustDrawFirst, NotInHand, BadSlot, SlotTaken, NotEnoughBlood, NotEnoughBones
}

/// <summary>
/// The one table match. Neither side belongs to a player, so all state is per Side
/// and anyone can act for either one.
/// Game logic is synchronous. Every visual change is queued on the Stage's timeline.
/// </summary>
public class InscryptionMatch : IMatch
{
    const float WinPause = 3.5f;  // seconds between the last tooth and the reset
    const int LeshyOpeningMin = 1; // Leshy starts the game holding this many cards...
    const int LeshyOpeningMax = 2; // ...up to this many
    const int LeshyMaxDraw = 2;    // Leshy draws 0 to this many cards at the start of his turn
    const int OpeningRandomCards = 2;

    public static InscryptionMatch Current { get; private set; }

    public BoardState Board { get; }

    /// <summary>Null until AttachStage has run. Everything visual is skipped while it is null.</summary>
    public Stage Stage { get; private set; }

    /// <summary>True while animations are still playing. For local input only, never for rules.</summary>
    public bool Busy => Stage != null && Stage.Timeline.IsBusy;

    /// <summary>The player's squirrels. Leshy has none.</summary>
    public Deck Squirrels { get; } = new(Enumerable.Repeat(DeckLists.SquirrelId, DeckLists.SquirrelCount));

    /// <summary>Whose turn it is. Null while no game is running (between matches, or while the scale settles).</summary>
    public Side? Turn { get; private set; }
    public TurnPhase Phase { get; private set; }

    /// <summary>Raised when the turn, the phase or what can be done with it changes.</summary>
    public event System.Action StateChanged;

    readonly GameObject table; // every match object lives under this
    readonly ScaleDisplay scales;
    BoneDisplay boneDisplay;   // the player's bone pile, created in AttachStage
    readonly Dictionary<Side, List<CardInstance>> hands = new()
    {
        { Side.Player, new() },
        { Side.Leshy, new() }
    };
    readonly Dictionary<Side, int> bones = new()
    {
        { Side.Player, 0 },
        { Side.Leshy, 0 }
    };
    readonly Dictionary<Side, Deck> decks = new()
    {
        { Side.Player, new Deck(DeckLists.Player) },
        { Side.Leshy, new Deck(DeckLists.Leshy) }
    };
    readonly Dictionary<Side, DeckDisplay> deckDisplays = new();
    CardInstance paidFor; // sacrifices already made for this card, but its slot got filled meanwhile
    bool playerHasHadTurn; // the player's first turn has no draw
    object resetRoutine;

    // ---------- Networking ----------
    const int AskAttempts = 8;
    const float AskInterval = 2f;

    string startMessage;                // "START|seed|player|leshy" of the running game, null if none
    readonly List<string> log = new();  // every action since the start, in order, so late joiners can replay it
    bool receiving;                     // true while applying someone else's action, so it isn't sent back
    object askRoutine;

    // Every card drawn from a deck is decided by whoever acts and written into the message (tokens).
    // Everyone else removes exactly that card instead of rolling their own.
    // Tokens: a card id, "~" for "nothing to draw", "#n" for "n cards" (Leshy's random draw count).
    const string NoCard = "~";
    readonly List<string> tokens = new();
    int cursor;        // next token to read while receiving
    bool desynced;     // something received didn't match our state
    string lastHash = "";

    public IReadOnlyList<CardInstance> Hand(Side side) => hands[side];
    public Transform HandAnchor(Side side) => deckDisplays[side].Anchor;
    public int Bones(Side side) => bones[side];
    public Deck DeckOf(Side side) => decks[side];

    public bool CanDraw(Side side) => Turn == side && Phase == TurnPhase.Draw;
    public bool CanPlay(Side side) => Turn == side && Phase == TurnPhase.Play;
    public bool HasPaid(CardInstance card) => paidFor == card;

    InscryptionMatch(GameObject table, ScaleDisplay scales)
    {
        this.table = table;
        this.scales = scales;

        Board = new BoardState(this);
        scales.Init(Board); // subscribes first, so IsAnimating is set before OnDamage runs
        Board.DamageDealt += OnDamage;

        Transform root = DeckDisplay.CreateRoot(table.transform);
        deckDisplays[Side.Player] = new DeckDisplay(Side.Player, root);
        deckDisplays[Side.Leshy] = new DeckDisplay(Side.Leshy, root);
    }

    public static void Setup()
    {
        if (Current != null) return;

        if (InscryptionAssetStorage.Board == null)
        {
            MelonLogger.Error("[Inscryption] No board prefab, skipping table setup");
            return;
        }

        // Empty placeholder if the bundle has no table
        GameObject table = InscryptionAssetStorage.Table != null
            ? UnityEngine.Object.Instantiate(InscryptionAssetStorage.Table)
            : new GameObject();
        table.name = "InscryptionTable";
        UnityEngine.Object.DontDestroyOnLoad(table); // not parented to anything, so it must persist itself

        table.transform.position = new Vector3(-10.7874f, -6.2308f, -4.1542f);
        table.transform.rotation = Quaternion.Euler(0f, 332.4427f, 0f);
        table.transform.localScale = new Vector3(0.2f, 0.2f, 0.194f); // must be set before the match builds the decks

        Transform fog = table.transform.Find("FogTableQuad");
        if (fog != null) fog.gameObject.SetActive(false);

        GameObject boardObject = UnityEngine.Object.Instantiate(InscryptionAssetStorage.Board, table.transform);
        boardObject.transform.localPosition = new Vector3(-0.02f, 5.0011f, -0.5f);
        boardObject.transform.localRotation = Quaternion.identity;
        boardObject.transform.localScale = Vector3.one * 0.8f;

        Transform scalesObject = boardObject.transform.Find("Scales");
        if (scalesObject == null)
        {
            MelonLogger.Error("[Inscryption] Board has no Scales child");
            UnityEngine.Object.Destroy(table);
            return;
        }

        Current = new InscryptionMatch(table, scalesObject.gameObject.AddComponent<ScaleDisplay>());
        Current.AttachStage(boardObject.transform); // replaces BoardDisplay.Attach
        TableControls.Attach(Current, table, boardObject.transform);
    }

    /// <summary>Builds the stage that owns every card object. Call once, after the board object exists.</summary>
    void AttachStage(Transform boardTransform)
    {
        Stage = new Stage(table, Board, boardTransform, deckDisplays[Side.Player], deckDisplays[Side.Leshy]);
        boneDisplay = new BoneDisplay(boardTransform);
    }

    public void OnMapChanged(bool isPark)
    {
        table.SetActive(isPark);

        if (!isPark) Reset(); // the table is already hidden, so this does not start a new game
        else if (startMessage == null && resetRoutine == null) BeginOrAsk();
    }

    /// <summary>Back to how a fresh match starts: empty board, full decks. Starts the next game if the table is showing.</summary>
    public void Reset()
    {
        ClearState();
        if (table.activeSelf) BeginOrAsk();
    }

    void ClearState()
    {
        if (resetRoutine != null) MelonCoroutines.Stop(resetRoutine);
        resetRoutine = null;
        if (askRoutine != null) MelonCoroutines.Stop(askRoutine);
        askRoutine = null;

        Stage?.Clear(); // before Board.Clear: stops the timeline and destroys every card object
        Board.Clear();
        foreach (var hand in hands.Values) hand.Clear();
        bones[Side.Player] = 0;
        bones[Side.Leshy] = 0;
        boneDisplay?.Clear();
        foreach (Deck deck in decks.Values) deck.Reset();
        Squirrels.Reset();
        paidFor = null;
        playerHasHadTurn = false;
        Turn = null;
        Phase = TurnPhase.None;
        startMessage = null;
        log.Clear();
        scales.ResetScale(); // after Board.Clear, so it reads 0; also destroys the teeth
        StateChanged?.Invoke();
    }

    void OnDamage(Side target, int amount)
    {
        if (Board.Winner == null) return;

        // Nobody may act while the last teeth drop
        Turn = null;
        Phase = TurnPhase.None;
        paidFor = null;
        StateChanged?.Invoke();

        if (resetRoutine == null) resetRoutine = MelonCoroutines.Start(ResetAfterWin());
    }

    IEnumerator ResetAfterWin()
    {
        yield return null;
        while (scales.IsAnimating || Busy) yield return null; // let the last attacks play out
        yield return new WaitForSeconds(WinPause);

        resetRoutine = null; // so Reset doesn't try to stop the running routine
        Reset();
    }

    // ---------- Visual helpers ----------
    /// <summary>Queues a pause after everything queued so far. Does nothing in headless matches.</summary>
    void Pause(float seconds) => Stage?.Timeline.Wait(seconds);

    void ArrangeHand(Side side) => Stage?.ArrangeHand(side, hands[side]);

    /// <summary>Makes the bone pile match the count. Only the player has a pile on this board.</summary>
    void ShowBones(Side side)
    {
        if (side == Side.Player) boneDisplay?.Sync(bones[side]);
    }

    // ---------- Starting a game ----------
    // The host picks the seed and the decks, everyone else waits for its START message
    void BeginOrAsk()
    {
        if (PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient) HostStart();
        else if (askRoutine == null) askRoutine = MelonCoroutines.Start(AskForGame());
    }

    void HostStart()
    {
        int seed = UnityEngine.Random.Range(0, int.MaxValue); // not GameRandom: that one gets seeded by this
        BeginGame(seed, BibleSettings.DeckIds(Side.Player), BibleSettings.DeckIds(Side.Leshy));
        InscryptionNet.Send(startMessage);
    }

    IEnumerator AskForGame()
    {
        for (int i = 0; i < AskAttempts; i++)
        {
            yield return new WaitForSeconds(AskInterval); // give the room time to connect
            if (startMessage != null || !table.activeSelf) break;

            if (InscryptionNet.IsAuthority) // not in a room, or the host left
            {
                askRoutine = null;
                HostStart();
                yield break;
            }

            InscryptionNet.Send("REQ");
        }

        askRoutine = null;
    }

    // While receiving, "tokens" already holds what the sender drew. Otherwise the draws are rolled and recorded.
    void BeginGame(int seed, string[] playerIds, string[] leshyIds)
    {
        ClearState();
        BeginAction();
        GameRandom.Seed(seed);

        decks[Side.Player].Load(playerIds);
        decks[Side.Leshy].Load(leshyIds);

        // Player's opening hand: one free or one-blood card, a squirrel and two random cards
        Deck deck = decks[Side.Player];
        Give(Side.Player, Draw(deck, DeckLists.IsCheap) ?? Draw(deck, _ => true));
        Give(Side.Player, Draw(Squirrels));
        for (int i = 0; i < OpeningRandomCards; i++) Give(Side.Player, Draw(deck));

        DrawForLeshy(LeshyOpeningMin, LeshyOpeningMax);

        StartTurn(Side.Leshy); // Leshy goes first

        startMessage = $"START|{seed}|{string.Join(",", playerIds)}|{string.Join(",", leshyIds)}|{string.Join(",", tokens)}";
    }

    void DrawForLeshy(int min, int max)
    {
        int count = DrawCount(min, max);
        for (int i = 0; i < count; i++) Give(Side.Leshy, Draw(decks[Side.Leshy]));
    }

    // ---------- Asserted draws ----------
    void BeginAction()
    {
        if (receiving) return;
        tokens.Clear();
        cursor = 0;
    }

    string NextToken()
    {
        if (cursor < tokens.Count) return tokens[cursor++];
        desynced = true;
        return null;
    }

    /// <summary>Takes a card out of a deck. The acting client picks it, everyone else is told which.</summary>
    string Draw(Deck deck, System.Func<string, bool> filter = null)
    {
        if (!receiving)
        {
            string rolled = filter == null ? deck.Draw() : deck.Take(filter);
            tokens.Add(rolled ?? NoCard);
            return rolled;
        }

        string id = NextToken();
        if (id == null || id == NoCard) return null;
        if (!deck.Remove(id)) desynced = true; // our deck doesn't have the card the sender drew
        return id;
    }

    int DrawCount(int min, int max)
    {
        if (!receiving)
        {
            int count = UnityEngine.Random.Range(min, max + 1);
            tokens.Add("#" + count);
            return count;
        }

        string token = NextToken();
        if (token == null || !token.StartsWith("#")) { desynced = true; return min; }
        return int.Parse(token.Substring(1));
    }

    // A fingerprint of everything that matters. The sender attaches it, receivers compare after applying.
    string StateHash()
    {
        var sb = new System.Text.StringBuilder();
        foreach (Side side in new[] { Side.Player, Side.Leshy })
        {
            foreach (CardInstance c in hands[side]) sb.Append(c.Definitions.Id).Append(',');
            sb.Append('|').Append(bones[side]).Append('|');
            sb.Append(string.Join(",", decks[side].Cards.OrderBy(x => x, System.StringComparer.Ordinal))).Append('|');
        }

        sb.Append(Squirrels.Count).Append('|').Append(Turn.HasValue ? (int)Turn.Value : -1).Append((int)Phase).Append('|');

        foreach (Slot slot in Board.Player.Concat(Board.Leshy).Concat(Board.Upcoming))
        {
            CardInstance c = slot.Card;
            if (c != null)
                sb.Append(c.Definitions.Id).Append(':').Append(c.Health).Append(':').Append(c.Power).Append(':')
                  .Append(string.Join("", c.Sigils.Select(s => (int)s)));
            sb.Append(';');
        }

        uint hash = 2166136261;
        foreach (char ch in sb.ToString()) { hash ^= ch; hash *= 16777619; }
        return hash.ToString("x");
    }

    // ---------- Host authority ----------
    /// <summary>
    /// A player joined: the host pushes its game (decks included) to everyone. Clients already in this game
    /// ignore it, anyone in a different one (or none) switches to the host's.
    /// </summary>
    public void OnPlayerSpawned()
    {
        // Not while a finished game waits to reset, or clients that already reset would replay it
        if (PhotonNetwork.IsMasterClient && table.activeSelf && resetRoutine == null) SendGame();
    }

    // The running game: how it started, then every action since
    void SendGame()
    {
        if (startMessage == null) return;
        InscryptionNet.Send(startMessage);
        for (int i = 0; i < log.Count; i++) InscryptionNet.Send($"A|{i}|{log[i]}");
    }

    // ---------- Receiving ----------
    public void ReceiveNet(string message)
    {
        string[] p = message.Split('|');
        switch (p[0])
        {
            case "REQ":
                // Everyone hears this, only the host answers. Others ignore the repeated START and old actions.
                if (PhotonNetwork.IsMasterClient) SendGame();
                break;

            case "START": // START|seed|playerIds|leshyIds|tokens
                if (p.Length != 5 || !table.activeSelf || message == startMessage) break;

                LoadTokens(p[4]);
                try { BeginGame(int.Parse(p[1]), p[2].Split(','), p[3].Split(',')); }
                finally { receiving = false; }

                if (desynced || cursor != tokens.Count)
                    MelonLogger.Warning("[Inscryption] The host's opening hands didn't match its decks");
                break;

            case "A": // A|index|kind|side|args|tokens|hash
                ReceiveAction(p);
                break;
        }
    }

    void LoadTokens(string text)
    {
        tokens.Clear();
        tokens.AddRange(text.Split(',', System.StringSplitOptions.RemoveEmptyEntries));
        cursor = 0;
        desynced = false;
        receiving = true;
    }

    void ReceiveAction(string[] p)
    {
        if (p.Length < 7 || startMessage == null || !table.activeSelf) return;

        int index = int.Parse(p[1]);
        if (index < log.Count) return; // already applied
        if (index > log.Count) { Resync(); return; } // missed one

        LoadTokens(p[5]);
        try
        {
            Side side = (Side)int.Parse(p[3]);
            switch (p[2])
            {
                case "D": DrawFromDeck(side); break;
                case "Q": DrawSquirrel(side); break;
                case "E": EndTurn(side); break;
                case "P": PlayFromNet(side, p[4]); break;
                case "S": PayFromNet(side, p[4]); break;
                case "C": Cheat(side, p[4]); break;
            }
        }
        finally
        {
            receiving = false;
        }

        bool applied = log.Count == index + 1;
        if (applied && !desynced && cursor == tokens.Count && lastHash == p[6]) return;

        MelonLogger.Warning($"[Inscryption] Action {index} ({p[2]}) left us different from the sender" +
                            $" (applied {applied}, draws matched {!desynced && cursor == tokens.Count}, state matched {lastHash == p[6]})");
        Resync();
    }

    void PlayFromNet(Side side, string args)
    {
        string[] a = args.Split(';'); // hand;column;sacrificeColumns
        if (a.Length < 3) return;

        int handIndex = int.Parse(a[0]);
        IReadOnlyList<CardInstance> hand = hands[side];
        if (handIndex < 0 || handIndex >= hand.Count) return;

        int column = int.Parse(a[1]);
        Slot slot = side == Side.Player ? Board.Player[column] : Board.Upcoming[column];
        var sacrifices = new List<CardInstance>();
        foreach (string text in a[2].Split(',', System.StringSplitOptions.RemoveEmptyEntries))
        {
            CardInstance c = Board.Row(side)[int.Parse(text)].Card;
            if (c != null) sacrifices.Add(c);
        }

        TryPlay(side, hand[handIndex], slot, sacrifices);
    }

    void PayFromNet(Side side, string args)
    {
        string[] a = args.Split(';'); // hand;sacrificeColumns
        if (a.Length < 2) return;

        int handIndex = int.Parse(a[0]);
        IReadOnlyList<CardInstance> hand = hands[side];
        if (handIndex < 0 || handIndex >= hand.Count) return;

        var sacrifices = new List<CardInstance>();
        foreach (string text in a[1].Split(',', System.StringSplitOptions.RemoveEmptyEntries))
        {
            CardInstance c = Board.Row(side)[int.Parse(text)].Card;
            if (c != null) sacrifices.Add(c);
        }

        PaySacrifices(side, hand[handIndex], sacrifices);
    }

    // Throw the game away and ask the host for it again
    void Resync()
    {
        if (InscryptionNet.IsAuthority || askRoutine != null) return;
        MelonLogger.Warning("[Inscryption] Out of sync, asking the host for the game again");
        ClearState();
        askRoutine = MelonCoroutines.Start(AskForGame());
    }

    // Call once the action is finished: remembers it, and tells the others unless it came from them
    void Publish(string kind, Side side, string args = "")
    {
        lastHash = StateHash();
        string body = $"{kind}|{(int)side}|{args}|{string.Join(",", tokens)}|{lastHash}";
        log.Add(body);
        if (!receiving) InscryptionNet.Send($"A|{log.Count - 1}|{body}");
    }

    // ---------- Turns ----------
    void StartTurn(Side side)
    {
        Turn = side;
        Phase = TurnPhase.None; // locked while Leshy's cards come down and attack
        paidFor = null;

        if (side == Side.Leshy)
        {
            // Queued cards step down, then everything in his row attacks, and only then does he draw
            bool moved = AdvanceUpcoming();
            foreach (CardInstance card in RowCards(side)) card.StartTurn();
            if (moved) Pause(AnimationConfig.PlayDelay);

            ResolveAttacks(side);
            if (Board.Winner != null) return; // OnDamage has already locked the game

            DrawForLeshy(0, LeshyMaxDraw);
            Phase = TurnPhase.Play;
        }
        else
        {
            foreach (CardInstance card in RowCards(side)) card.StartTurn();

            bool canDraw = playerHasHadTurn; // no draw on the very first turn
            playerHasHadTurn = true;

            bool nothingToDraw = decks[side].IsEmpty && Squirrels.IsEmpty;
            Phase = canDraw && !nothingToDraw ? TurnPhase.Draw : TurnPhase.Play;
        }

        StateChanged?.Invoke();
    }

    // Queued cards step into Leshy's row if the space in front of them is free. True if any moved.
    bool AdvanceUpcoming()
    {
        bool moved = false;
        foreach (Slot from in Board.Upcoming)
        {
            CardInstance card = from.Card;
            Slot to = Board.Leshy[from.Index];
            if (card == null || to.Card != null) continue;

            Board.Remove(card);
            Board.Place(card, to); // runs the on-placed sigils (upcoming cards skip them), and the card slides forward
            moved = true;
        }
        return moved;
    }

    /// <summary>Draws a main deck card for the player. Only possible at the start of their turn, once.</summary>
    public bool DrawFromDeck(Side side)
    {
        BeginAction();
        if (!CanDraw(side) || !Give(side, Draw(decks[side]))) return false;
        SetPhase(TurnPhase.Play);
        Publish("D", side);
        return true;
    }

    /// <summary>Draws a squirrel for the player. Only possible at the start of their turn, once.</summary>
    public bool DrawSquirrel(Side side)
    {
        BeginAction();
        if (side != Side.Player || !CanDraw(side) || !Give(side, Draw(Squirrels))) return false;
        SetPhase(TurnPhase.Play);
        Publish("Q", side);
        return true;
    }

    /// <summary>Attacks with this side's cards, then hands the turn over.</summary>
    public bool EndTurn(Side side)
    {
        if (!CanPlay(side)) return false;
        BeginAction();

        try { ResolveEndTurn(side); }
        finally { Publish("E", side); } // after Leshy's draws, so they are in the message
        return true;
    }

    void ResolveEndTurn(Side side)
    {
        SetPhase(TurnPhase.None); // locked while the attacks resolve

        // The player attacks now. Leshy's cards attack at the start of his own turn, after coming down.
        if (side == Side.Player)
        {
            ResolveAttacks(side);
            if (Board.Winner != null) return;
        }

        foreach (CardInstance card in RowCards(side)) card.EndTurn();

        Pause(AnimationConfig.TurnDelay);
        StartTurn(side == Side.Player ? Side.Leshy : Side.Player);
    }

    void ResolveAttacks(Side side)
    {
        foreach (CardInstance card in RowCards(side)) // left to right
        {
            if (Board.Winner != null) return; // OnDamage has already locked the game
            if (card.Slot == null) continue;  // died earlier in this turn

            bool attacks = card.GetPower() > 0;
            card.Attack(card.Slot.Opposing);
            if (attacks) Pause(AnimationConfig.AttackDelay); // the animations queued by this attack play, then this wait
        }
    }

    // A copy, because attacks and effects change the board while we loop
    List<CardInstance> RowCards(Side side) =>
        Board.Row(side).Where(s => s.Card != null).Select(s => s.Card).ToList();

    void SetPhase(TurnPhase phase)
    {
        Phase = phase;
        StateChanged?.Invoke();
    }

    bool Give(Side side, string id)
    {
        if (id == null) return false;
        CardInstance card = CardRegistry.CreateInstance(id);
        if (card == null) return false;
        AddCard(side, card);
        return true;
    }

    /// <summary>Puts a card in a hand. Its object flies out of the deck, then the hand re-fans.</summary>
    void AddCard(Side side, CardInstance card)
    {
        hands[side].Add(card);
        if (Stage == null) return;

        card.AttachVisual(Stage, Stage.DeckPose(side));
        ArrangeHand(side);
    }

    // ---------- Playing cards ----------
    /// <summary>
    /// Pays a blood cost on its own: the chosen cards are sacrificed (they die) right now, before the
    /// card is played. The card then costs nothing, so its slot is picked afterwards, the freed ones included.
    /// Returns Paid on success, also when there was nothing left to pay.
    /// </summary>
    public PlayResult PaySacrifices(Side side, CardInstance card, IReadOnlyList<CardInstance> sacrifices)
    {
        BeginAction();
        if (Turn != side) return PlayResult.NotYourTurn;
        if (Phase != TurnPhase.Play) return PlayResult.MustDrawFirst;
        if (card == null || !hands[side].Contains(card)) return PlayResult.NotInHand;

        CardDefinitions def = card.Definitions;
        bool pays = side == Side.Player && paidFor != card && def.CostType == CostType.Blood && def.CostAmount > 0;
        if (!pays) return PlayResult.Paid;

        var toSacrifice = new List<CardInstance>();
        if (sacrifices != null)
            foreach (CardInstance s in sacrifices)
                if (s != null && s.Slot != null && s.Slot.Side == side && !s.Slot.Upcoming && !toSacrifice.Contains(s))
                    toSacrifice.Add(s);

        if (toSacrifice.Sum(s => s.BloodValue()) < def.CostAmount) return PlayResult.NotEnoughBlood;

        // Columns, since the cards are gone afterwards (what the other players need to replay this)
        string args = $"{hands[side].IndexOf(card)};" + string.Join(",", toSacrifice.Select(s => s.Slot.Index));

        foreach (CardInstance s in toSacrifice) s.Sacrifice(card); // their death animations are queued now

        paidFor = card; // playing it costs nothing from here on
        Publish("S", side, args);
        StateChanged?.Invoke();
        return PlayResult.Paid;
    }

    /// <summary>
    /// The rules for playing a card: right turn, already drawn, and the player pays the cost.
    /// Leshy plays for free. Use this from interaction code; PlayFromHand skips all the rules.
    /// </summary>
    /// <param name="sacrifices">The player's cards on the board to sacrifice. Only read for blood costs.</param>
    public PlayResult TryPlay(Side side, CardInstance card, Slot slot, IReadOnlyList<CardInstance> sacrifices = null)
    {
        BeginAction();
        if (Turn != side) return PlayResult.NotYourTurn;
        if (Phase != TurnPhase.Play) return PlayResult.MustDrawFirst;
        if (card == null || !hands[side].Contains(card)) return PlayResult.NotInHand;
        if (slot == null || slot.Board != Board) return PlayResult.BadSlot;

        // The player plays into their own row, Leshy only into the upcoming row
        bool rightRow = side == Side.Player ? !slot.Upcoming && slot.Side == side : slot.Upcoming;
        if (!rightRow) return PlayResult.BadSlot;

        CardDefinitions def = card.Definitions;
        bool pays = side == Side.Player && paidFor != card && def.CostAmount > 0;
        var toSacrifice = new List<CardInstance>();

        if (pays && def.CostType == CostType.Blood)
        {
            if (sacrifices != null)
                foreach (CardInstance s in sacrifices)
                    if (s != null && s.Slot != null && s.Slot.Side == side && !s.Slot.Upcoming && !toSacrifice.Contains(s))
                        toSacrifice.Add(s);

            if (toSacrifice.Sum(s => s.BloodValue()) < def.CostAmount) return PlayResult.NotEnoughBlood;
        }
        else if (pays && def.CostType == CostType.Bone && bones[side] < def.CostAmount)
        {
            return PlayResult.NotEnoughBones;
        }

        // The slot has to be empty once the sacrifices are gone (a card with Sacrificial stays)
        if (slot.Card != null && (!toSacrifice.Contains(slot.Card) || slot.Card.Has(Sigil.Sacrificial)))
            return PlayResult.SlotTaken;

        // What the other players need to replay this play (columns, since the cards die in the process)
        string args = $"{hands[side].IndexOf(card)};{slot.Index};" +
                      string.Join(",", toSacrifice.Select(s => s.Slot.Index));

        if (pays && def.CostType == CostType.Bone)
        {
            bones[side] -= def.CostAmount;
            ShowBones(side); // the spent bones leave the pile
        }
        foreach (CardInstance s in toSacrifice) s.Sacrifice(card); // their death animations are queued first

        if (slot.Card != null)
        {
            // A death effect filled the slot (Ice Cube). The cost is paid, so don't charge it twice
            paidFor = card;
            Publish("P", side, args);
            StateChanged?.Invoke();
            return PlayResult.SlotTaken;
        }

        paidFor = null;
        PlayFromHand(side, card, slot);
        Pause(AnimationConfig.PlayDelay);
        Publish("P", side, args);
        StateChanged?.Invoke();
        return PlayResult.Played;
    }

    // ---------- Cheats ----------
    /// <summary>
    /// Testing only, ignores turns and costs. Commands: "bones;amount", "damage;amount" (side takes it),
    /// "give;cardId" and "place;queue(0/1);column;cardId". False if no game is running.
    /// </summary>
    public bool Cheat(Side side, string command)
    {
        if (startMessage == null || Turn == null) return false;
        BeginAction();

        string[] a = command.Split(';');
        switch (a[0])
        {
            case "bones":
                AddBones(side, int.Parse(a[1]));
                break;
            case "damage":
                Board.DealDamage(side, int.Parse(a[1])); // a win is handled by OnDamage as usual
                break;
            case "give":
                if (!Give(side, a[1])) return false;
                break;
            case "place":
                CardInstance card = CardRegistry.CreateInstance(a[3]);
                if (card == null) return false;

                int column = int.Parse(a[2]);
                Slot slot = a[1] == "1" ? Board.Upcoming[column] : Board.Row(side)[column];
                slot.Card?.Discard();
                Board.Place(card, slot); // on-placed sigils run like a normal play
                Board.Settle();
                break;
            default:
                return false;
        }

        Publish("C", side, command);
        StateChanged?.Invoke();
        return true;
    }

    // ---------- IMatch ----------
    public void AddBones(Side side, int amount)
    {
        bones[side] += amount;
        ShowBones(side); // new bone tokens drop onto the pile
    }

    public void AddToHand(Side side, CardInstance card) => AddCard(side, card);

    // No rules here on purpose: sigils like Corpse Eater play cards through this
    public void PlayFromHand(Side side, CardInstance card, Slot slot)
    {
        if (!hands[side].Remove(card)) return;

        Board.Place(card, slot); // the card flies from the hand to the slot
        ArrangeHand(side);       // the rest of the hand closes the gap at the same time
    }

    public void Tutor(Side side)
    {
        // TODO: let whoever is playing this side pick a card from the deck
    }

    public void GiveConsumable(Side side)
    {
        // TODO: consumables don't exist yet
    }
}