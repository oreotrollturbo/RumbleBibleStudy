namespace RumbleBibleStudy.Inscryption;

public enum CostType { None, Blood, Bone }

// All = counts as every tribe (Amalgam, Hydra)
public enum Tribe { None, Hooved, Canine, Bird, Reptile, Insect, All }
public enum CardBackType { Normal, Squirrel, Diver }

// Attack that is calculated during the game instead of a fixed number
public enum AttackStat { None, Ants, HalfBones, SpilledBlood, CardsInHand, Mirror, Bell }

// Enum name lowercased == the code name in "ability_<codename>". Keep in sync with SigilNames in InscryptionAssetStorage.
public enum Sigil
{
    Flying, Reach, Submerge, Sharp,Beesonhit,Bonedigger,Buffenemy,Corpseeater,Createbells,Createdams,
    Brittle, TripleBlood, DrawCopy, DrawCopyOnDeath,Createegg,Deathshield,Doublestrike,Drawant,Drawrabbits,
    Deathtouch, Evolve, Strafe, Sacrificial, TailOnHit, BuffNeighbours,Gainattackonkill,Madeofstone,Morsel,
    GuardDog, DebuffEnemy, Tutor, IceCube, SplitStrike,Movebeside,Opponentbones,Preventattack,
    TriStrike, QuadrupleBones,Randomconsumable,Strafeswap,Strafepush,Whackamole,Randomability,
    SubmergeSquid, HydraEgg, SteelTrap
}

/// <summary>Static data describing a card. Not a live card on the board.</summary>
public class CardDefinitions
{
    public string Id { get; } // unique lookup key, lowercase
    public string DisplayName { get; private set; }
    public int Attack { get; private set; }
    public int Health { get; private set; }
    public AttackStat AttackStat { get; private set; } = AttackStat.None;
    public CostType CostType { get; private set; } = CostType.None;
    public int CostAmount { get; private set; }
    public Tribe Tribe { get; private set; } = Tribe.None;
    public string Portrait { get; private set; } // key for InscryptionAssetStorage.GetPortrait
    public CardBackType BackType { get; set; } = CardBackType.Normal;
    public CardDefinitions EvolvedForm { get; set; }
    public bool CanBeFound { get; set; } = true;
    public bool IsTerrainCard { get; set; }
    public bool IsRare { get; set; }
    public bool IsGolden { get; set; }
    public List<Sigil> Sigils { get; } = new();

    public CardDefinitions(string id, string displayName = null)
    {
        Id = id.ToLowerInvariant();
        DisplayName = displayName ?? id;
        Portrait = Id; // default: portrait named after the card
    }

    public CardDefinitions Name(string name)
    {
        DisplayName = name;
        return this;
    }

    public CardDefinitions Stats(int attack, int health)
    {
        Attack = attack;
        Health = health;
        return this;
    }

    public CardDefinitions WithAttackStat(AttackStat stat)
    {
        AttackStat = stat;
        return this;
    }

    public CardDefinitions Cost(CostType type, int amount = 0)
    {
        CostType = type;
        CostAmount = amount;
        return this;
    }

    public CardDefinitions WithTribe(Tribe tribe)
    {
        Tribe = tribe;
        return this;
    }

    public CardDefinitions WithPortrait(string portrait)
    {
        Portrait = portrait;
        return this;
    }

    public CardDefinitions WithBackType(CardBackType type)
    {
        BackType = type;
        return this;
    }

    public CardDefinitions CantBeFound()
    {
        CanBeFound = false;
        return this;
    }

    public CardDefinitions TerrainCard()
    {
        IsTerrainCard = true;
        return this;
    }

    public CardDefinitions Rare()
    {
        IsRare = true;
        return this;
    }

    public CardDefinitions Golden()
    {
        IsGolden = true;
        return this;
    }

    public CardDefinitions WithEvolvedForm(CardDefinitions card)
    {
        EvolvedForm = card;
        return this;
    }

    public CardDefinitions WithSigils(params Sigil[] sigils)
    {
        foreach (Sigil s in sigils)
        {
            if (!Sigils.Contains(s)) Sigils.Add(s);
        }

        return this;
    }
}