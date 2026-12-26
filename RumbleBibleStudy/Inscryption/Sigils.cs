namespace RumbleBibleStudy.Inscryption;

public abstract class SigilEffect
{
    public virtual void StartTurn(CardInstance self) { }
    public virtual void EndTurn(CardInstance self) { }
    /// <summary>Runs once every card on this side has attacked.</summary>
    public virtual void AfterCombat(CardInstance self) { }
    public virtual void Placed(CardInstance self) { }
    public virtual void OtherPlaced(CardInstance self, CardInstance other) { }
    public virtual void OtherDeath(CardInstance self, CardInstance other, Slot slot) { }
    public virtual void Death(CardInstance self, Slot slot) { }
    public virtual void Sacrificed(CardInstance self, CardInstance into) { }

    /// <summary>Return true to replace the normal strike.</summary>
    public virtual bool Attack(CardInstance self, Slot target, bool repeat) => false;
    public virtual void AfterAttack(CardInstance self) { }
    public virtual void BeforeStruck(CardInstance self) { }
    public virtual void Hit(CardInstance self, CardInstance attacker) { }
    public virtual void DealtHit(CardInstance self, CardInstance target) { }
    public virtual void Killed(CardInstance self, CardInstance victim) { }
    public virtual int ModifyIncomingDamage(CardInstance self, CardInstance attacker, int damage) => damage;

    public virtual bool SkipsOver(CardInstance self, CardInstance defender) => false;
    public virtual bool CanBlock(CardInstance self, CardInstance attacker) => false;
    public virtual bool PreventsAttack(CardInstance self, CardInstance attacker) => false;
    public virtual bool SurvivesSacrifice => false;
    public virtual int BloodValue(int value) => value;
    public virtual int BoneValue(int value) => value;

    public static SigilEffect Create(Sigil sigil) => sigil switch
    {
        Sigil.Flying => new Flying(),
        Sigil.Reach => new Passive(),
        Sigil.BuffNeighbours => new Passive(),     // CardInstance.GetPower
        Sigil.Buffenemy => new Passive(),          // CardInstance.GetPower
        Sigil.Madeofstone => new Passive(),        // checked by Deathtouch and GetPower
        Sigil.Movebeside => new Passive(),         // TODO: effect not defined yet
        Sigil.HydraEgg => new Passive(),           // TODO: hatch condition not defined yet
        Sigil.Submerge => new Submerge(),
        Sigil.SubmergeSquid => new Submerge(),
        Sigil.Sharp => new Sharp(),
        Sigil.Beesonhit => new BeesOnHit(),
        Sigil.Bonedigger => new BoneDigger(),
        Sigil.Corpseeater => new CorpseEater(),
        Sigil.Createbells => new CreateBeside("chime"),
        Sigil.Createdams => new CreateBeside("dam"),
        Sigil.Brittle => new Brittle(),
        Sigil.TripleBlood => new TripleBlood(),
        Sigil.DrawCopy => new DrawCopy(),
        Sigil.DrawCopyOnDeath => new DrawCopyOnDeath(),
        Sigil.Createegg => new CreateEgg(),
        Sigil.Deathshield => new DeathShield(),
        Sigil.Doublestrike => new DoubleStrike(),
        Sigil.Drawant => new DrawCard("ant"),
        Sigil.Drawrabbits => new DrawCard("rabbit"),
        Sigil.Deathtouch => new Deathtouch(),
        Sigil.Evolve => new Evolve(),
        Sigil.Strafe => new Strafe(),
        Sigil.Strafeswap => new StrafeSwap(),
        Sigil.Strafepush => new StrafePush(),
        Sigil.Sacrificial => new Sacrificial(),
        Sigil.TailOnHit => new TailOnHit(),
        Sigil.Gainattackonkill => new GainAttackOnKill(),
        Sigil.Morsel => new Morsel(),
        Sigil.GuardDog => new GuardDog(),
        Sigil.DebuffEnemy => new Passive(),      // CardInstance.GetPower
        Sigil.Tutor => new Tutor(),
        Sigil.IceCube => new IceCube(),
        Sigil.SplitStrike => new SplitStrike(),
        Sigil.TriStrike => new TriStrike(),
        Sigil.Opponentbones => new OpponentBones(),
        Sigil.Preventattack => new PreventAttack(),
        Sigil.QuadrupleBones => new QuadrupleBones(),
        Sigil.Randomconsumable => new RandomConsumable(),
        Sigil.Randomability => new RandomAbility(),
        Sigil.Whackamole => new Whackamole(),
        Sigil.SteelTrap => new SteelTrap(),
        _ => new Passive()
    };

    protected static void ToHand(Side side, BoardState board, string id)
    {
        CardInstance card = CardRegistry.CreateInstance(id);
        if (card != null) board.Match.AddToHand(side, card);
    }

    protected static void Spawn(Slot slot, string id)
    {
        if (slot == null || slot.Card != null) return;
        slot.Board.Place(CardRegistry.CreateInstance(id), slot);
    }
}

public class Passive : SigilEffect { }

// ---------- Attacking ----------
public class Flying : SigilEffect
{
    public override bool SkipsOver(CardInstance self, CardInstance defender) => !defender.Has(Sigil.Reach);
}

public class DoubleStrike : SigilEffect
{
    public override bool Attack(CardInstance self, Slot target, bool repeat)
    {
        if (!repeat) self.Attack(target, true);
        return false;
    }
}

public class SplitStrike : SigilEffect
{
    public override bool Attack(CardInstance self, Slot target, bool repeat)
    {
        self.Strike(target.Left);
        self.Strike(target.Right);
        return true;
    }
}

public class TriStrike : SigilEffect
{
    public override bool Attack(CardInstance self, Slot target, bool repeat)
    {
        self.Strike(target.Left);
        self.Strike(target);
        self.Strike(target.Right);
        return true;
    }
}

public class Brittle : SigilEffect
{
    public override void AfterAttack(CardInstance self) => self.Damage(self.Health);
}

public class Deathtouch : SigilEffect
{
    public override void DealtHit(CardInstance self, CardInstance target)
    {
        if (!target.Has(Sigil.Madeofstone)) target.Health = 0;
    }
}

public class GainAttackOnKill : SigilEffect
{
    public override void Killed(CardInstance self, CardInstance victim) => self.Power++;
}

// ---------- Defending ----------
public class DeathShield : SigilEffect
{
    bool used;
    public override int ModifyIncomingDamage(CardInstance self, CardInstance attacker, int damage)
    {
        if (used || damage <= 0) return damage;
        used = true;
        return 0;
    }
}

public class Sharp : SigilEffect
{
    public override void Hit(CardInstance self, CardInstance attacker) => attacker.Damage(1);
}

public class BeesOnHit : SigilEffect
{
    public override void Hit(CardInstance self, CardInstance attacker) =>
        ToHand(self.Slot.Side, self.Slot.Board, "bee");
}

public class TailOnHit : SigilEffect
{
    bool used;
    public override void BeforeStruck(CardInstance self)
    {
        Slot from = self.Slot;
        if (used || from == null) return;
        if (!from.Board.Move(self, from.Right) && !from.Board.Move(self, from.Left)) return;
        used = true;
        Spawn(from, "skink_tail");
    }
}

public class Submerge : SigilEffect
{
    public override void StartTurn(CardInstance self) => self.IsSubmerged = false;
    public override void EndTurn(CardInstance self) => self.IsSubmerged = true;
}

public class PreventAttack : SigilEffect
{
    public override bool PreventsAttack(CardInstance self, CardInstance attacker) => true;
}

public class Whackamole : SigilEffect
{
    public override bool CanBlock(CardInstance self, CardInstance attacker) =>
        !attacker.Has(Sigil.Flying) || self.Has(Sigil.Reach);
}

// ---------- Turns and movement ----------
public class Evolve : SigilEffect
{
    public override void StartTurn(CardInstance self) => self.Transform(self.Definitions.EvolvedForm);
}

public class BoneDigger : SigilEffect
{
    public override void EndTurn(CardInstance self) => self.Slot?.Board.Match.AddBones(self.Slot.Side, 1);
}

public class Strafe : SigilEffect
{
    int direction = 1;

    public override void AfterCombat(CardInstance self)
    {
        if (self.Slot == null) return;
        if (TryMove(self, direction)) return;
        direction = -direction;
        TryMove(self, direction);
    }

    protected virtual bool TryMove(CardInstance self, int dir) =>
        self.Slot.Board.Move(self, dir > 0 ? self.Slot.Right : self.Slot.Left);
}

public class StrafeSwap : Strafe
{
    public override void AfterCombat(CardInstance self)
    {
        base.AfterCombat(self);
        (self.Power, self.Health) = (self.Health, self.Power);
        self.MaxHealth = self.Health;
        if (self.IsDead) self.Die();
    }
}

public class StrafePush : Strafe
{
    protected override bool TryMove(CardInstance self, int dir)
    {
        Slot next = dir > 0 ? self.Slot.Right : self.Slot.Left;
        if (next == null) return false;
        if (next.Card != null && !Push(next, dir)) return false;
        return self.Slot.Board.Move(self, next);
    }

    static bool Push(Slot from, int dir)
    {
        Slot next = dir > 0 ? from.Right : from.Left;
        if (next == null || (next.Card != null && !Push(next, dir))) return false;
        return from.Board.Move(from.Card, next);
    }
}

public class GuardDog : SigilEffect
{
    public override void OtherPlaced(CardInstance self, CardInstance other)
    {
        if (self.Slot == null || other.Slot == null || other.Slot.Side == self.Slot.Side) return;
        if (self.Slot.Opposing.Card == null) self.Slot.Board.Move(self, other.Slot.Opposing);
    }
}

// ---------- Creating and drawing ----------
public class CreateBeside : SigilEffect
{
    readonly string id;
    public CreateBeside(string id) => this.id = id;

    public override void Placed(CardInstance self)
    {
        Spawn(self.Slot.Left, id);
        Spawn(self.Slot.Right, id);
    }
}

public class CreateEgg : SigilEffect
{
    public override void Placed(CardInstance self) => Spawn(self.Slot.Opposing, "broken_egg");
}

public class DrawCard : SigilEffect
{
    readonly string id;
    public DrawCard(string id) => this.id = id;
    public override void Placed(CardInstance self) => ToHand(self.Slot.Side, self.Slot.Board, id);
}

public class DrawCopy : SigilEffect
{
    public override void Placed(CardInstance self) =>
        ToHand(self.Slot.Side, self.Slot.Board, self.Definitions.Id);
}

public class DrawCopyOnDeath : SigilEffect
{
    public override void Death(CardInstance self, Slot slot) =>
        ToHand(slot.Side, slot.Board, self.Definitions.Id);
}

public class Tutor : SigilEffect
{
    public override void Placed(CardInstance self) => self.Slot.Board.Match.Tutor(self.Slot.Side);
}

public class RandomConsumable : SigilEffect
{
    public override void Placed(CardInstance self) => self.Slot.Board.Match.GiveConsumable(self.Slot.Side);
}

public class RandomAbility : SigilEffect
{
    public override void Placed(CardInstance self)
    {
        var all = (Sigil[])System.Enum.GetValues(typeof(Sigil));
        Sigil pick;
        do pick = all[GameRandom.Range(0, all.Length)];
        while (pick == Sigil.Randomability);
        self.RemoveSigil(Sigil.Randomability);
        self.AddSigil(pick);
    }
}

public class CorpseEater : SigilEffect
{
    // Lives on a card in hand, so your match class has to call this for hand cards
    public override void OtherDeath(CardInstance self, CardInstance other, Slot slot)
    {
        if (self.Slot == null && slot.Card == null) slot.Board.Match.PlayFromHand(slot.Side, self, slot);
    }
}

// ---------- Death, sacrifice, bones ----------
public class IceCube : SigilEffect
{
    public override void Death(CardInstance self, Slot slot) => Spawn(slot, "opossum");
}

public class SteelTrap : SigilEffect
{
    public override void Death(CardInstance self, Slot slot)
    {
        CardInstance victim = slot.Opposing?.Card;
        if (victim == null) return;
        victim.Die();
        ToHand(slot.Side, slot.Board, "pelt_wolf");
    }
}

public class OpponentBones : SigilEffect
{
    public override void OtherDeath(CardInstance self, CardInstance other, Slot slot)
    {
        if (self.Slot != null && slot.Side != self.Slot.Side)
            self.Slot.Board.Match.AddBones(self.Slot.Side, 1);
    }
}

public class Sacrificial : SigilEffect { public override bool SurvivesSacrifice => true; }
public class TripleBlood : SigilEffect { public override int BloodValue(int value) => 3; }
public class QuadrupleBones : SigilEffect { public override int BoneValue(int value) => 4; }

public class Morsel : SigilEffect
{
    public override void Sacrificed(CardInstance self, CardInstance into)
    {
        if (into == null) return;
        into.Power += self.Power;
        into.MaxHealth += self.MaxHealth;
        into.Health += self.MaxHealth;
    }
}