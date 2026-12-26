using MelonLoader;

namespace RumbleBibleStudy.Inscryption;

/// <summary>Which cards each side starts a match with. Ids must match what CardRegistry knows.</summary>
public static class DeckLists
{
    public const string SquirrelId = "squirrel";
    public const int SquirrelCount = 15;

    // Duplicates are fine, every entry is one physical card. Unknown ids are skipped with a warning.
    // TODO: replace with your real decks (these are only the ids I could see in your code)
    public static readonly string[] Player =
    {
        "goat", "wolf", "stoat", "bullfrog", "adder", "amalgam","coyote","bat","cockroach",
        "urayuli", "wolf", "deer", "wolfcub", "adder", "deer", "direwolf","beaver"
    };

    public static readonly string[] Leshy =
    {
        "stoat", "stoat",
        "bullfrog", "bullfrog",
        "opossum", "opossum",
        "skink","boulder",

        "wolf", "wolf",
        "coyote",
        "ant",

        "raven",
        "mantis"
    };

    static readonly Dictionary<string, CardDefinitions> definitions = new();

    public static CardDefinitions Definition(string id)
    {
        if (definitions.TryGetValue(id, out CardDefinitions cached)) return cached;

        CardDefinitions def = CardRegistry.CreateInstance(id)?.Definitions;
        if (def == null) MelonLogger.Warning($"[Inscryption] Deck lists an unknown card: '{id}'");
        else definitions[id] = def;
        return def;
    }

    /// <summary>Free, or a single blood. What the player's guaranteed starting card must be.</summary>
    public static bool IsCheap(string id)
    {
        CardDefinitions def = Definition(id);
        return def != null && (def.CostType == CostType.None || def.CostAmount <= 0 ||
                               (def.CostType == CostType.Blood && def.CostAmount == 1));
    }
}

/// <summary>An ordered list of card ids that can be drawn from at random, and restored to how it started.</summary>
public class Deck
{
    string[] original;
    readonly List<string> cards = new();

    public IReadOnlyList<string> Cards => cards;
    public int Count => cards.Count;
    public bool IsEmpty => cards.Count == 0;

    /// <summary>Raised whenever the contents change.</summary>
    public event System.Action Changed;

    public Deck(IEnumerable<string> ids) => Load(ids);

    /// <summary>Swaps in a different list. Reset goes back to this one from now on.</summary>
    public void Load(IEnumerable<string> ids)
    {
        original = ids.Where(id => DeckLists.Definition(id) != null).ToArray();
        Reset();
    }

    public void Reset()
    {
        cards.Clear();
        cards.AddRange(original);
        Changed?.Invoke();
    }

    /// <summary>Removes and returns a random card, or null if the deck is empty.</summary>
    public string Draw() => Take(_ => true);

    /// <summary>Removes and returns a random card that passes the filter, or null if none does.</summary>
    public string Take(Func<string, bool> filter)
    {
        var options = new List<int>();
        for (int i = 0; i < cards.Count; i++)
            if (filter(cards[i])) options.Add(i);
        if (options.Count == 0) return null;

        int index = options[UnityEngine.Random.Range(0, options.Count)];
        string id = cards[index];
        cards.RemoveAt(index);
        Changed?.Invoke();
        return id;
    }

    /// <summary>Removes one copy of this exact card. False if the deck doesn't have it.</summary>
    public bool Remove(string id)
    {
        int index = cards.IndexOf(id);
        if (index < 0) return false;
        cards.RemoveAt(index);
        Changed?.Invoke();
        return true;
    }
}