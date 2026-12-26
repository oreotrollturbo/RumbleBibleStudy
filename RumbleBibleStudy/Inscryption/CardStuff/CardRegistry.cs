using MelonLoader;

namespace RumbleBibleStudy.Inscryption;

public static class CardRegistry
{
    static readonly Dictionary<string, CardDefinitions> cards = new();

    public static IEnumerable<CardDefinitions> All => cards.Values;

    public static CardDefinitions Register(CardDefinitions card)
    {
        if (cards.ContainsKey(card.Id))
            MelonLogger.Warning($"[Inscryption] Card '{card.Id}' registered twice, overwriting");
        cards[card.Id] = card;
        return card;
    }

    public static CardDefinitions Get(string id) =>
        id != null && cards.TryGetValue(id.ToLowerInvariant(), out var c) ? c : null;

    public static CardInstance CreateInstance(string id)
    {
        CardDefinitions def = Get(id);
        if (def == null)
        {
            MelonLogger.Error($"[Inscryption] Unknown card: {id}");
            return null;
        }
        return new CardInstance(def);
    }

    /// <summary>Define all cards here.</summary>
    public static void RegisterCards()
    {
        // ===== SQUIRRELS =====

        Register(new CardDefinitions("squirrel", "Squirrel"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .WithBackType(CardBackType.Squirrel);

        Register(new CardDefinitions("aquasquirrel", "Aquasquirrel"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .WithSigils(Sigil.Submerge)
            .WithBackType(CardBackType.Diver);

        // ===== BIRDS =====

        Register(new CardDefinitions("cuckoo", "Cuckoo"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Flying, Sigil.Createegg)
            .WithTribe(Tribe.Bird);

        Register(new CardDefinitions("lammergeier", "Lammergeier"))
            .Stats(0, 4)
            .Cost(CostType.Blood, 3)
            .WithSigils(Sigil.Flying)
            .WithAttackStat(AttackStat.HalfBones)
            .WithTribe(Tribe.Bird);

        Register(new CardDefinitions("kingfisher", "Kingfisher"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Flying, Sigil.Submerge)
            .WithTribe(Tribe.Bird);

        Register(new CardDefinitions("sparrow", "Sparrow"))
            .Stats(1, 2)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Flying)
            .WithTribe(Tribe.Bird);

        Register(new CardDefinitions("magpie", "Magpie"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Flying, Sigil.Tutor)
            .WithTribe(Tribe.Bird);

        Register(new CardDefinitions("raven", "Raven"))
            .Stats(2, 3)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Flying)
            .WithTribe(Tribe.Bird);

        Register(new CardDefinitions("ravenegg", "Raven Egg"))
            .Stats(0, 2)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Evolve)
            .WithEvolvedForm(Get("raven"))
            .WithTribe(Tribe.Bird);

        Register(new CardDefinitions("vulture", "Turkey Vulture"))
            .Stats(3, 3)
            .Cost(CostType.Bone, 8)
            .WithSigils(Sigil.Flying)
            .WithTribe(Tribe.Bird);

        Register(new CardDefinitions("bird_tail", "Tail Feathers"))
            .Stats(0, 2)
            .Cost(CostType.None)
            .CantBeFound()
            .WithTribe(Tribe.Bird);

        // ===== CANINES =====

        Register(new CardDefinitions("wolf", "Wolf"))
            .Stats(3, 2)
            .Cost(CostType.Blood, 2)
            .WithTribe(Tribe.Canine);

        Register(new CardDefinitions("wolfcub", "Wolf Cub"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Evolve)
            .WithEvolvedForm(Get("wolf"))
            .WithTribe(Tribe.Canine);

        Register(new CardDefinitions("stuntedwolf", "Stunted Wolf"))
            .Stats(2, 2)
            .Cost(CostType.Blood, 1)
            .WithTribe(Tribe.Canine);

        Register(new CardDefinitions("direwolf", "Dire Wolf"))
            .Stats(2, 5)
            .Cost(CostType.Blood, 3)
            .WithSigils(Sigil.Doublestrike)
            .WithTribe(Tribe.Canine);

        Register(new CardDefinitions("direwolfcub", "Dire Wolf Pup"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Evolve, Sigil.Bonedigger)
            .WithEvolvedForm(Get("direwolf"))
            .WithTribe(Tribe.Canine);

        Register(new CardDefinitions("bloodhound", "Bloodhound"))
            .Stats(2, 3)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.GuardDog)
            .WithTribe(Tribe.Canine);

        Register(new CardDefinitions("coyote", "Coyote"))
            .Stats(2, 1)
            .Cost(CostType.Bone, 4)
            .WithTribe(Tribe.Canine);

        Register(new CardDefinitions("alpha", "Alpha"))
            .Stats(1, 2)
            .Cost(CostType.Bone, 4)
            .WithSigils(Sigil.BuffNeighbours)
            .WithTribe(Tribe.Canine);

        Register(new CardDefinitions("canine_tail", "Furry Tail"))
            .Stats(0, 2)
            .Cost(CostType.None)
            .CantBeFound()
            .WithTribe(Tribe.Canine);

        // ===== HOOVED =====

        Register(new CardDefinitions("goat", "Black Goat"))
            .Stats(0, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.TripleBlood)
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("deer", "Elk"))
            .Stats(2, 4)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Strafe)
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("deercub", "Elk Fawn"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Evolve, Sigil.Strafe)
            .WithEvolvedForm(Get("deer"))
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("pronghorn", "Pronghorn"))
            .Stats(1, 3)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.SplitStrike, Sigil.Strafe)
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("redhart", "Red Hart"))
            .Stats(0, 2)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Strafe)
            .WithAttackStat(AttackStat.SpilledBlood)
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("bull", "Wild Bull"))
            .Stats(3, 2)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Strafeswap)
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("moose", "Moose Buck"))
            .Stats(3, 7)
            .Cost(CostType.Blood, 3)
            .WithSigils(Sigil.Strafepush)
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("child13", "Child 13"))
            .Stats(0, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Sacrificial)
            .Rare()
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("longelk", "Long Elk"))
            .Stats(1, 2)
            .Cost(CostType.Bone, 4)
            .WithSigils(Sigil.Strafe, Sigil.Deathtouch)
            .Rare()
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("daus", "The Daus"))
            .Stats(2, 2)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Createbells)
            .Rare()
            .WithTribe(Tribe.Hooved);

        // ===== INSECTS =====

        Register(new CardDefinitions("bee", "Bee"))
            .Stats(1, 1)
            .Cost(CostType.None)
            .WithSigils(Sigil.Flying)
            .CantBeFound()
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("beehive", "Beehive"))
            .Stats(0, 2)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Beesonhit)
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("mantis", "Mantis"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.SplitStrike)
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("mantisgod", "Mantis God"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.TriStrike)
            .Rare()
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("ant", "Worker Ant"))
            .Stats(0, 2)
            .Cost(CostType.Blood, 1)
            .WithAttackStat(AttackStat.Ants)
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("antflying", "Flying Ant"))
            .Stats(0, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Flying)
            .WithAttackStat(AttackStat.Ants)
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("antqueen", "Ant Queen"))
            .Stats(0, 3)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Drawant)
            .WithAttackStat(AttackStat.Ants)
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("mealworm", "Mealworm"))
            .Stats(0, 2)
            .Cost(CostType.Bone, 2)
            .WithSigils(Sigil.Morsel)
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("ringworm", "Ring Worm"))
            .Stats(0, 1)
            .Cost(CostType.Blood, 1)
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("cockroach", "Cockroach"))
            .Stats(1, 1)
            .Cost(CostType.Bone, 4)
            .WithSigils(Sigil.DrawCopyOnDeath)
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("maggots", "Corpse Maggots"))
            .Stats(1, 2)
            .Cost(CostType.Bone, 5)
            .WithSigils(Sigil.Corpseeater)
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("stinkbug", "Stinkbug"))
            .Stats(1, 2)
            .Cost(CostType.Bone, 2)
            .WithSigils(Sigil.DebuffEnemy)
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("lice", "Pelt Lice"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 4)
            .WithSigils(Sigil.Doublestrike)
            .Rare()
            .WithTribe(Tribe.Insect);

        // Evolution chain: register final form first
        Register(new CardDefinitions("mothman", "Mothman"))
            .Stats(7, 3)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Flying)
            .CantBeFound()
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("strangepupa", "Strange Pupa"))
            .Stats(0, 3)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Evolve)
            .WithEvolvedForm(Get("mothman"))
            .CantBeFound()
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("strangelarva", "Strange Larva"))
            .Stats(0, 3)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Evolve)
            .WithEvolvedForm(Get("strangepupa"))
            .Rare()
            .WithTribe(Tribe.Insect);

        Register(new CardDefinitions("insect_tail", "Wriggling Leg"))
            .Stats(0, 2)
            .Cost(CostType.None)
            .CantBeFound()
            .WithTribe(Tribe.Insect);

        // ===== REPTILES =====

        Register(new CardDefinitions("bullfrog", "Bullfrog"))
            .Stats(1, 2)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Reach)
            .WithTribe(Tribe.Reptile);

        Register(new CardDefinitions("tadpole", "Tadpole"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .WithSigils(Sigil.Submerge, Sigil.Evolve)
            .WithEvolvedForm(Get("bullfrog"))
            .WithTribe(Tribe.Reptile);

        Register(new CardDefinitions("skink", "Skink"))
            .Stats(1, 2)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.TailOnHit)
            .WithTribe(Tribe.Reptile);

        Register(new CardDefinitions("adder", "Adder"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Deathtouch)
            .WithTribe(Tribe.Reptile);

        Register(new CardDefinitions("mudturtle", "Mud Turtle"))
            .Stats(2, 2)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Deathshield)
            .WithTribe(Tribe.Reptile);

        Register(new CardDefinitions("turtle", "River Snapper"))
            .Stats(1, 6)
            .Cost(CostType.Blood, 2)
            .WithTribe(Tribe.Reptile);

        Register(new CardDefinitions("rattler", "Rattler"))
            .Stats(3, 1)
            .Cost(CostType.Bone, 6)
            .WithTribe(Tribe.Reptile);

        Register(new CardDefinitions("geck", "Geck"))
            .Stats(1, 1)
            .Cost(CostType.None)
            .Rare()
            .WithTribe(Tribe.Reptile);

        Register(new CardDefinitions("ouroboros", "Ouroboros"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.DrawCopyOnDeath)
            .Rare()
            .WithTribe(Tribe.Reptile);

        Register(new CardDefinitions("skink_tail", "Tail"))
            .Stats(0, 2)
            .Cost(CostType.None)
            .CantBeFound()
            .WithTribe(Tribe.Reptile);

        // ===== NO TRIBE =====

        Register(new CardDefinitions("cat", "Cat"))
            .Stats(0, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Sacrificial);

        Register(new CardDefinitions("mole", "Mole"))
            .Stats(0, 4)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Whackamole);

        Register(new CardDefinitions("moleman", "Mole Man"))
            .Stats(0, 6)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Whackamole, Sigil.Reach)
            .Rare();

        Register(new CardDefinitions("porcupine", "Porcupine"))
            .Stats(1, 2)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Sharp);

        Register(new CardDefinitions("otter", "River Otter"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Submerge);

        Register(new CardDefinitions("skunk", "Skunk"))
            .Stats(0, 3)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.DebuffEnemy);

        Register(new CardDefinitions("stoat", "Stoat"))
            .Stats(1, 2)
            .Cost(CostType.Blood, 1);

        Register(new CardDefinitions("warren", "Warren"))
            .Stats(0, 2)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Drawrabbits);

        Register(new CardDefinitions("beaver", "Beaver"))
            .Stats(1, 4)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Createdams);

        Register(new CardDefinitions("fieldmice", "Field Mice"))
            .Stats(2, 2)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.DrawCopy);

        Register(new CardDefinitions("ratking", "Rat King"))
            .Stats(2, 1)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.QuadrupleBones);

        Register(new CardDefinitions("shark", "Great White"))
            .Stats(4, 2)
            .Cost(CostType.Blood, 3)
            .WithSigils(Sigil.Submerge);

        Register(new CardDefinitions("grizzly", "Grizzly"))
            .Stats(4, 6)
            .Cost(CostType.Blood, 3);

        Register(new CardDefinitions("opossum", "Opossum"))
            .Stats(1, 1)
            .Cost(CostType.Bone, 2);

        Register(new CardDefinitions("bat", "Bat"))
            .Stats(2, 1)
            .Cost(CostType.Bone, 4)
            .WithSigils(Sigil.Flying);

        Register(new CardDefinitions("raccoon", "Raccoon"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Opponentbones);

        Register(new CardDefinitions("wolverine", "Wolverine"))
            .Stats(1, 3)
            .Cost(CostType.Bone, 5)
            .WithSigils(Sigil.Gainattackonkill);

        Register(new CardDefinitions("handtentacle", "Hand Tentacle"))
            .Stats(0, 1)
            .Cost(CostType.Blood, 1)
            .WithAttackStat(AttackStat.CardsInHand);

        Register(new CardDefinitions("mirrortentacle", "Mirror Tentacle"))
            .Stats(0, 3)
            .Cost(CostType.Blood, 1)
            .WithAttackStat(AttackStat.Mirror);

        Register(new CardDefinitions("belltentacle", "Bell Tentacle"))
            .Stats(0, 3)
            .Cost(CostType.Blood, 2)
            .WithAttackStat(AttackStat.Bell);

        // ===== NO TRIBE (RARE) =====

        Register(new CardDefinitions("amalgam", "Amalgam"))
            .Stats(3, 3)
            .Cost(CostType.Blood, 2)
            .Rare()
            .WithTribe(Tribe.All);

        Register(new CardDefinitions("amoeba", "Amoeba"))
            .Stats(1, 2)
            .Cost(CostType.Bone, 2)
            .WithSigils(Sigil.Randomability)
            .Rare();

        Register(new CardDefinitions("packrat", "Pack Rat"))
            .Stats(2, 2)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Randomconsumable)
            .Rare();

        Register(new CardDefinitions("urayuli", "Urayuli"))
            .Stats(7, 7)
            .Cost(CostType.Blood, 4)
            .Rare();

        Register(new CardDefinitions("ijiraq", "Ijiraq"))
            .Stats(4, 1)
            .Cost(CostType.None)
            .WithSigils(Sigil.Preventattack)
            .Rare();

        Register(new CardDefinitions("greatkraken", "Great Kraken"))
            .Stats(1, 1)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.SubmergeSquid)
            .Rare();

        Register(new CardDefinitions("hodag", "Hodag"))
            .Stats(1, 5)
            .Cost(CostType.Blood, 2)
            .WithSigils(Sigil.Gainattackonkill)
            .Rare();

        // Hydra first so the egg can point to it
        // Register(new CardDefinitions("hydra", "Hydra"))
        //     .Stats(1, 5)
        //     .Cost(CostType.Bone, 1)
        //     .WithSigils(Sigil.SplitStrike, Sigil.TriStrike)
        //     .Rare()
        //     .CantBeFound()
        //     .WithTribe(Tribe.All);
        //
        // Register(new CardDefinitions("curiousegg", "Curious Egg"))
        //     .Stats(0, 1)
        //     .Cost(CostType.Bone, 1)
        //     .WithSigils(Sigil.HydraEgg)
        //     .WithEvolvedForm(Get("hydra"))
        //     .Rare();

        // ===== SPAWNED / GIVEN =====

        Register(new CardDefinitions("cat_undead", "Undead Cat"))
            .Stats(3, 6)
            .Cost(CostType.Blood, 1)
            .CantBeFound();

        Register(new CardDefinitions("rabbit", "Rabbit"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .CantBeFound();

        Register(new CardDefinitions("smoke", "The Smoke"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .WithSigils(Sigil.QuadrupleBones)
            .CantBeFound();

        Register(new CardDefinitions("greatersmoke", "Greater Smoke"))
            .Stats(1, 3)
            .Cost(CostType.None)
            .WithSigils(Sigil.QuadrupleBones)
            .CantBeFound();

        Register(new CardDefinitions("vertebrae", "Vertebrae"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .CantBeFound()
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("stoat_talking", "Stoat"))
            .Stats(1, 3)
            .Cost(CostType.Blood, 1)
            .CantBeFound();

        // ===== PELTS =====

        Register(new CardDefinitions("pelt_hare", "Rabbit Pelt"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("pelt_wolf", "Wolf Pelt"))
            .Stats(0, 2)
            .Cost(CostType.None)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("pelt_golden", "Golden Pelt"))
            .Stats(0, 3)
            .Cost(CostType.None)
            .TerrainCard()
            .CantBeFound();

        // ===== TERRAIN =====

        Register(new CardDefinitions("boulder", "Boulder"))
            .Stats(0, 5)
            .Cost(CostType.None)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("chime", "Chime"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("dam", "Dam"))
            .Stats(0, 2)
            .Cost(CostType.None)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("frozen_opossum", "Frozen Opossum"))
            .Stats(0, 5)
            .Cost(CostType.None)
            .WithSigils(Sigil.IceCube)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("broken_egg", "Broken Egg"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("cagedwolf", "Caged Wolf"))
            .Stats(0, 6)
            .Cost(CostType.Blood, 2)
            .TerrainCard()
            .CantBeFound()
            .WithTribe(Tribe.Canine);

        Register(new CardDefinitions("bait_bucket", "Bait Bucket"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("gold_nugget", "Gold Nugget"))
            .Stats(0, 2)
            .Cost(CostType.None)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("trap", "Leaping Trap"))
            .Stats(0, 1)
            .Cost(CostType.None)
            .WithSigils(Sigil.Reach, Sigil.SteelTrap)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("tree", "Grand Fir"))
            .Stats(0, 3)
            .Cost(CostType.None)
            .WithSigils(Sigil.Reach)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("tree_snowed", "Snowy Fir"))
            .Stats(0, 4)
            .Cost(CostType.None)
            .WithSigils(Sigil.Reach)
            .TerrainCard()
            .CantBeFound();

        Register(new CardDefinitions("stump", "Stump"))
            .Stats(0, 3)
            .Cost(CostType.None)
            .TerrainCard()
            .CantBeFound();

        // ===== BOSS / NON-OBTAINABLE =====

        Register(new CardDefinitions("starvingman", "Starvation"))
            .Stats(1, 1)
            .Cost(CostType.None)
            .WithSigils(Sigil.Preventattack)
            .CantBeFound();

        Register(new CardDefinitions("packmule", "Pack Mule"))
            .Stats(0, 5)
            .Cost(CostType.None)
            .WithSigils(Sigil.Strafe)
            .CantBeFound()
            .WithTribe(Tribe.Hooved);

        Register(new CardDefinitions("strangefrog", "Strange Frog"))
            .Stats(1, 2)
            .Cost(CostType.None)
            .WithSigils(Sigil.Reach)
            .CantBeFound()
            .WithTribe(Tribe.Reptile);

        Register(new CardDefinitions("moleseaman", "Mole Seaman"))
            .Stats(1, 8)
            .Cost(CostType.Blood, 1)
            .WithSigils(Sigil.Whackamole, Sigil.Reach)
            .CantBeFound();

        Register(new CardDefinitions("skeletoncrew", "Skeleton Crew"))
            .Stats(2, 1)
            .Cost(CostType.None)
            .WithSigils(Sigil.Brittle)
            .CantBeFound();

        Register(new CardDefinitions("zombieparrot", "Zombie Parrot"))
            .Stats(2, 3)
            .Cost(CostType.None)
            .WithSigils(Sigil.Flying, Sigil.Brittle)
            .CantBeFound()
            .WithTribe(Tribe.Bird);
    }
}