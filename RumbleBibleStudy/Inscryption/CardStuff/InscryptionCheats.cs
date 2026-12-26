using MelonLoader;
using UIFramework;

namespace RumbleBibleStudy.Inscryption;

/// <summary>
/// Testing cheats in the UI Framework window: type into a field, then press the button under it.
/// They only parse the text here; InscryptionMatch.Cheat applies and networks them.
/// </summary>
public static class InscryptionCheats
{
    const int MaxBones = 2147483647; // YOU CANT TELL ME HOW MANY BONES I CAN FREAKING HAVE SO ILL DO THE INTEGER LIMIT AHHAHAHHAHAHAHAHAHHAHAH

    static readonly char[] Separators = { ' ', ',', ';', '\t' };

    /// <summary>Adds the fields and buttons to a category. Call before it is registered with UI Framework.</summary>
    public static void Init(MelonPreferences_Category category)
    {
        Add(category, "Bones", "Cheat: bones", "[player|leshy] amount, e.g. 8 or leshy 3", "Give bones", Bones);
        Add(category, "Damage", "Cheat: damage", "Side taking the damage and amount, e.g. leshy 3", "Deal damage", Damage);
        Add(category, "Give", "Cheat: give card", "Side and card id, e.g. player wolf", "Give card", Give);
        Add(category, "Place", "Cheat: place card",
            "Row (player, leshy or queue), column 1-4 and card id, e.g. queue 2 grizzly", "Place card", Place);
    }

    static void Add(MelonPreferences_Category category, string key, string name, string help,
        string button, System.Action<string[]> run)
    {
        MelonPreferences_Entry<string> entry = category.CreateEntry("Inscryption_Cheat" + key, "", name, help);

        UI.CreateButtonEntry(category, button, name + " (run)", help, () =>
        {
            if (InscryptionMatch.Current == null)
            {
                MelonLogger.Warning("[Inscryption] Cheats need the table, visit the Park first");
                return;
            }

            // EditedValue is what's in the field, Value only catches up on Save
            run((entry.EditedValue ?? "").ToLowerInvariant().Split(Separators, System.StringSplitOptions.RemoveEmptyEntries));
        });
    }

    static void Bones(string[] a)
    {
        Side side = Side.Player;
        bool ok = a.Length == 1 || (a.Length == 2 && TrySide(a[0], out side));
        if (!ok || !int.TryParse(a[a.Length - 1], out int amount) || amount < 1 || amount > MaxBones)
        {
            Usage($"[player|leshy] amount (1-{MaxBones})");
            return;
        }

        Run(side, $"bones;{amount}");
    }

    static void Damage(string[] a)
    {
        if (a.Length != 2 || !TrySide(a[0], out Side side) || !int.TryParse(a[1], out int amount) || amount < 1)
        {
            Usage("player|leshy amount");
            return;
        }

        Run(side, $"damage;{amount}");
    }

    static void Give(string[] a)
    {
        if (a.Length != 2 || !TrySide(a[0], out Side side) || CardRegistry.Get(a[1]) == null)
        {
            Usage("player|leshy cardId");
            return;
        }

        Run(side, $"give;{a[1]}");
    }

    static void Place(string[] a)
    {
        bool queue = a.Length == 3 && (a[0] == "queue" || a[0] == "upcoming");
        Side side = Side.Leshy; // the queue is Leshy's

        if (a.Length != 3 || (!queue && !TrySide(a[0], out side)) || !int.TryParse(a[1], out int column) ||
            column < 1 || column > BoardState.Width || CardRegistry.Get(a[2]) == null)
        {
            Usage($"player|leshy|queue column(1-{BoardState.Width}) cardId");
            return;
        }

        Run(side, $"place;{(queue ? 1 : 0)};{column - 1};{a[2]}");
    }

    static bool TrySide(string text, out Side side)
    {
        side = text == "leshy" ? Side.Leshy : Side.Player;
        return text == "player" || text == "leshy";
    }

    static void Run(Side side, string command)
    {
        bool done = InscryptionMatch.Current.Cheat(side, command);
        MelonLogger.Msg($"[Inscryption] Cheat {side} {command}: {(done ? "done" : "no game is running")}");
    }

    static void Usage(string format) =>
        MelonLogger.Warning($"[Inscryption] Cheat not run. Expected: {format}");
}