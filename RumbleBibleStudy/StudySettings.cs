using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MelonLoader;
using RumbleBibleStudy.Inscryption;
using RumbleModdingAPI.RMAPI;
using UIFramework;

namespace RumbleBibleStudy;

public static class BibleSettings
{
    public const string UserDataPath = "UserData/RumbleBibletudy/";
    public const string ConfigFile = "settings.cfg";

    const int MaxDeckCards = 30; // decks are laid out in one row, so keep them sane
    static readonly char[] DeckSeparators = { ',', ';', '|', ' ', '\t', '\r', '\n' };

    private static MelonPreferences_Category main;
    private static MelonPreferences_Category inscryption;

    // Change Entry type from int to BibleBook enum
    private static MelonPreferences_Entry<bool> showButtons;
    private static MelonPreferences_Entry<BibleBook> bookEntry;
    private static MelonPreferences_Entry<int> chapterEntry;
    private static MelonPreferences_Entry<int> verseEntry;
    private static MelonPreferences_Entry<bool> oreoEntry;
    private static MelonPreferences_Entry<BibleTranslation> translationEntry;

    // Comma separated card ids. Only the host's matter: they go to everyone in the match's START message
    private static MelonPreferences_Entry<string> playerDeckEntry;
    private static MelonPreferences_Entry<string> leshyDeckEntry;

    /// <summary>
    /// The translation the player picked in the settings menu. This is a personal preference and is not
    /// synced over the network. The Greek (SBLGNT) is what "oreo mode" is for, so picking it here
    /// just means the default translation.
    /// </summary>
    public static BibleTranslation Translation
    {
        get
        {
            BibleTranslation t = translationEntry?.Value ?? BibleApi.DefaultTranslation;
            return t == BibleTranslation.SBLGNT ? BibleApi.DefaultTranslation : t;
        }
    }

    public static void Init(Main instance)
    {
        if (!Directory.Exists(UserDataPath))
            Directory.CreateDirectory(UserDataPath);

        string configPath = Path.Combine(UserDataPath, ConfigFile);

        main = MelonPreferences.CreateCategory("RumbleBibletudy", "Bible Study");
        main.SetFilePath(configPath);

        //Register the entry with <BibleBook> instead of <int>
        showButtons = main.CreateEntry("BibleStudy_ShowButtons", true, "Show the bible study toggle buttons.");

        bookEntry = main.CreateEntry("BibleStudy_Book", BibleBook.Deuteronomy, "The book of the bible you want to read from.");
        chapterEntry = main.CreateEntry("BibleStudy_Chapter", 22, "Chapter");
        verseEntry = main.CreateEntry("BibleStudy_Verse", 20, "Verse");
        translationEntry = main.CreateEntry("BibleStudy_Translation", BibleApi.DefaultTranslation,
            "Which translation to read.");
        oreoEntry = main.CreateEntry("BibleStudy_OreoMode", false, "Show the original Greek");

        InitInscryption(configPath);

        // Register with UIFramework after creating entries, each category is its own tab
        var uiHandle = UI.RegisterMelon(instance, main, inscryption);

        // Directly access the enum value without casting
        BibleBook book = bookEntry.Value;
        int chapter = Math.Clamp(chapterEntry.Value, 1, book.ChapterCount());
        int verse = Math.Max(1, verseEntry.Value);

        BibleNetwork.SharedBook = book;
        BibleNetwork.SharedChapter = chapter;
        BibleNetwork.SharedVerse = verse;
        BibleNetwork.SharedOreo = oreoEntry.Value;

        uiHandle.OnModSaved += OnSettingsSaved;
    }

    private static void InitInscryption(string configPath)
    {
        // Same identifiers as before, so saved decks carry over
        inscryption = MelonPreferences.CreateCategory("RumbleBibletudy_Decks", "Inscryption");
        inscryption.SetFilePath(configPath);

        playerDeckEntry = inscryption.CreateEntry("Inscryption_PlayerDeck", string.Join(", ", DeckLists.Player),
            "Player deck", "Card ids separated by commas");
        leshyDeckEntry = inscryption.CreateEntry("Inscryption_LeshyDeck", string.Join(", ", DeckLists.Leshy),
            "Leshy deck", "Card ids separated by commas");

        InscryptionCheats.Init(inscryption);
        AnimationConfig.Init(inscryption);
    }

    /// <summary>The valid card ids of a side's deck. Falls back to the built in deck if none are valid.</summary>
    public static string[] DeckIds(Side side)
    {
        string text = (side == Side.Player ? playerDeckEntry : leshyDeckEntry).Value ?? "";

        var valid = new List<string>();
        foreach (string id in text.ToLowerInvariant().Split(DeckSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (CardRegistry.Get(id) != null) valid.Add(id);
            else MelonLogger.Warning($"[Inscryption] {side} deck: unknown card '{id}'");
        }

        if (valid.Count > 0) return valid.Take(MaxDeckCards).ToArray();

        MelonLogger.Warning($"[Inscryption] {side} deck has no valid cards, using the default");
        return side == Side.Player ? DeckLists.Player : DeckLists.Leshy;
    }

    public static void OnSettingsSaved()
    {
        // Log deck typos now instead of when the next match starts
        if (CardRegistry.All.Any())
        {
            DeckIds(Side.Player);
            DeckIds(Side.Leshy);
        }

        if (Calls.Scene.GetSceneName() != "Park") return;

        // Passed directly as BibleBook. The translation is read from Translation when the verse is shown.
        BibleNetwork.ChangeReference(bookEntry.Value, chapterEntry.Value, verseEntry.Value, oreoEntry.Value);
    }

    public static void SavePosition(BibleBook book, int chapter, int verse)
    {
        if (main == null) return;

        // Assigned directly as BibleBook
        bookEntry.Value = book;
        chapterEntry.Value = chapter;
        verseEntry.Value = verse;
        main.SaveToFile(false);
    }

    public static void SaveOreoMode(bool oreo)
    {
        if (main == null) return;
        oreoEntry.Value = oreo;
        main.SaveToFile(false);
    }
}