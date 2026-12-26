using System.Collections.Generic;
using System.Linq;

namespace RumbleBibleStudy.Inscryption;

public class CardInstance
{
    public CardDefinitions Definitions { get; private set; }
    public int Power { get; set; }
    public int MaxHealth { get; set; }
    public int Health { get; set; }
    public List<Sigil> Sigils { get; } = new();
    public Slot Slot { get; set; } // null while not on the board
    public bool IsSubmerged { get; set; }

    /// <summary>Null for ghosts, dead cards and headless matches. Every call on it is optional.</summary>
    public CardVisual Visual { get; private set; }

    readonly List<SigilEffect> effects = new();

    public bool IsDead => Health <= 0;
    public CardBackType BackType => IsSubmerged ? CardBackType.Diver : Definitions.BackType;

    public CardInstance(CardDefinitions def)
    {
        Definitions = def;
        Power = def.Attack;
        MaxHealth = Health = def.Health;
        foreach (Sigil s in def.Sigils) AddSigil(s);
    }

    /// <summary>
    /// A detached card that matches a snapshot exactly. Used to draw a face as it was
    /// when a change was queued, not as the card is now.
    /// </summary>
    public static CardInstance FromLook(CardLook look)
    {
        var ghost = new CardInstance(look.Def);
        ghost.Sigils.Clear();
        ghost.effects.Clear();
        foreach (Sigil s in look.Sigils) ghost.AddSigil(s);
        ghost.Power = look.Power; // Slot is null, so GetPower() returns exactly this
        ghost.MaxHealth = look.MaxHealth;
        ghost.Health = look.Health;
        ghost.IsSubmerged = look.Back == CardBackType.Diver;
        return ghost;
    }

    /// <summary>Creates the card object. Call when the card is drawn or created.</summary>
    public void AttachVisual(Stage stage, CardPose start)
    {
        if (Visual != null) return;
        Visual = CardVisual.Create(this, stage, start);
    }

    public bool Has(Sigil s) => Sigils.Contains(s);

    public void AddSigil(Sigil s)
    {
        if (Has(s)) return;
        Sigils.Add(s);
        effects.Add(SigilEffect.Create(s));
        Visual?.QueueRefresh();
    }

    public void RemoveSigil(Sigil s)
    {
        int i = Sigils.IndexOf(s);
        if (i < 0) return;
        Sigils.RemoveAt(i);
        effects.RemoveAt(i);
        Visual?.QueueRefresh();
    }

    // Copies, because effects can change the list while we loop
    SigilEffect[] Effects => effects.ToArray();

    public void StartTurn() { foreach (var e in Effects) e.StartTurn(this); }
    public void EndTurn() { foreach (var e in Effects) e.EndTurn(this); }
    public void AfterCombat() { foreach (var e in Effects) e.AfterCombat(this); }
    public void OnPlaced() { foreach (var e in Effects) e.Placed(this); }
    public void OnOtherPlaced(CardInstance other) { foreach (var e in Effects) e.OtherPlaced(this, other); }
    public void OnOtherDeath(CardInstance other, Slot slot) { foreach (var e in Effects) e.OtherDeath(this, other, slot); }

    public int GetPower()
    {
        int power = Power;
        if (Slot != null)
            foreach (Slot n in new[] { Slot.Left, Slot.Right })
                if (n?.Card != null && n.Card.Has(Sigil.BuffNeighbours)) power++;
        if (Slot?.Opposing?.Card?.Has(Sigil.Buffenemy) == true) power++;
        if (Slot?.Opposing?.Card?.Has(Sigil.DebuffEnemy) == true && !Has(Sigil.Madeofstone)) power--;
        return System.Math.Max(0, power);
    }

    /// <param name="repeat">True for the second hit of Doublestrike.</param>
    public void Attack(Slot target, bool repeat = false)
    {
        if (IsDead || GetPower() <= 0) return;
        IsSubmerged = false;

        bool replaced = false;
        foreach (var e in Effects) replaced |= e.Attack(this, target, repeat);
        if (!replaced) Strike(target);

        if (!repeat) foreach (var e in Effects) e.AfterAttack(this);
    }

    /// <summary>One hit on one slot. The attacker lunges, the hit resolves, then it returns.</summary>
    public void Strike(Slot target)
    {
        if (IsDead || Slot == null || target == null) return;
        BoardState board = Slot.Board;

        CardVisual visual = Visual; // Die() clears Visual, but a card that died still has to step back
        visual?.QueueLungeOut(target);
        StrikeCore(target, board);
        if (visual != null && Visual == visual) visual.QueueLungeBack();

        board.Settle();
    }

    void StrikeCore(Slot target, BoardState board)
    {
        if (target.Card != null)
            foreach (var e in target.Card.Effects) e.BeforeStruck(target.Card);

        // Whackamole: a card may move into the way
        if (target.Card == null)
        {
            CardInstance blocker = board.Row(target.Side)
                .Select(s => s.Card)
                .FirstOrDefault(c => c != null && c.effects.Any(e => e.CanBlock(c, this)));
            if (blocker != null) board.Move(blocker, target);
        }

        CardInstance defender = target.Card;
        if (defender != null && defender.effects.Any(e => e.PreventsAttack(defender, this))) return;

        if (defender == null || SkipsOver(defender))
        {
            board.DealDamage(target.Side, GetPower());
            return;
        }

        defender.TakeDamage(this);
    }

    bool SkipsOver(CardInstance defender) =>
        defender.IsSubmerged || effects.Any(e => e.SkipsOver(this, defender));

    public void TakeDamage(CardInstance attacker)
    {
        int damage = attacker.GetPower();
        foreach (var e in Effects) damage = e.ModifyIncomingDamage(this, attacker, damage);
        if (damage <= 0) return;

        Health -= damage;
        Visual?.QueueRefresh(); // snapshot of this hit only
        foreach (var e in attacker.Effects) e.DealtHit(attacker, this);
        foreach (var e in Effects) e.Hit(this, attacker);

        if (IsDead)
        {
            foreach (var e in attacker.Effects) e.Killed(attacker, this);
            Die();
        }
    }

    /// <summary>Damage that does not come from an attack (Sharp, Brittle, traps).</summary>
    public void Damage(int amount)
    {
        Health -= amount;
        Visual?.QueueRefresh();
        if (IsDead) Die();
    }

    /// <summary>Takes the card off the board without it counting as a death: no bones, no sigils.</summary>
    public void Discard()
    {
        if (Slot == null) return;
        Slot.Board.Remove(this);

        CardVisual visual = Visual;
        Visual = null;
        visual?.QueueDeath();
    }

    public void Die()
    {
        if (Slot == null) return; // already gone
        Slot slot = Slot;
        BoardState board = slot.Board;
        board.Remove(this);

        CardVisual visual = Visual;
        Visual = null;
        visual?.QueueDeath();

        int bones = 1;
        foreach (var e in Effects) bones = e.BoneValue(bones);
        board.Match.AddBones(slot.Side, bones);

        foreach (var e in Effects) e.Death(this, slot);
        foreach (CardInstance c in board.Cards()) c.OnOtherDeath(this, slot);
        board.Settle();
    }

    public bool IsTerrain => Definitions.IsTerrainCard;
    public bool CanBeSacrificed => !IsTerrain;

    public int BloodValue()
    {
        if (!CanBeSacrificed) return 0;
        return Effects.Aggregate(1, (v, e) => e.BloodValue(v));
    }

    public void Sacrifice(CardInstance into)
    {
        if (!CanBeSacrificed) return; // Does not run Sacrificed effects or call Die()
        foreach (var e in Effects) e.Sacrificed(this, into);
        if (!effects.Any(e => e.SurvivesSacrifice)) Die();
    }

    public void Transform(CardDefinitions def)
    {
        if (def == null) return;
        int damageTaken = MaxHealth - Health;
        Definitions = def;
        Power = def.Attack;
        MaxHealth = def.Health;
        Health = MaxHealth - damageTaken;
        Sigils.Clear();
        effects.Clear();
        foreach (Sigil s in def.Sigils) AddSigil(s);
        Visual?.QueueRefresh();
        if (IsDead) Die();
    }
}