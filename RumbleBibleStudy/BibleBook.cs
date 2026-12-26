namespace RumbleBibleStudy;

/// <summary>
/// All 66 books, in canonical order. The enum order matters: Next/Previous chapter logic can use (int) casts.
/// </summary>
public enum BibleBook
{
    Genesis, Exodus, Leviticus, Numbers, Deuteronomy, Joshua, Judges, Ruth,
    FirstSamuel, SecondSamuel, FirstKings, SecondKings, FirstChronicles, SecondChronicles,
    Ezra, Nehemiah, Esther, Job, Psalms, Proverbs, Ecclesiastes, SongOfSolomon,
    Isaiah, Jeremiah, Lamentations, Ezekiel, Daniel, Hosea, Joel, Amos, Obadiah, Jonah,
    Micah, Nahum, Habakkuk, Zephaniah, Haggai, Zechariah, Malachi,
    Matthew, Mark, Luke, John, Acts, Romans, FirstCorinthians, SecondCorinthians,
    Galatians, Ephesians, Philippians, Colossians, FirstThessalonians, SecondThessalonians,
    FirstTimothy, SecondTimothy, Titus, Philemon, Hebrews, James,
    FirstPeter, SecondPeter, FirstJohn, SecondJohn, ThirdJohn, Jude, Revelation
}

/// <summary>
/// Translations the mod can show. Everything except NLT is served by API.Bible (when a key is set)
/// and falls back to bible.helloao.org. NLT is licensed, so it only works through API.Bible.
/// New entries are appended at the end so the numeric values of existing ones never change.
/// </summary>
public enum BibleTranslation
{
    BSB,    // Berean Standard Bible - modern English, public domain (dedicated 2023)
    WEB,    // World English Bible - public domain
    KJV,    // King James Version - public domain
    SBLGNT, // SBL Greek New Testament - the original Greek (NT only), used by "oreo mode"
    NLT     // New Living Translation - API.Bible only (needs a key whose plan includes the NLT)
}

public static class BibleBookExtensions
{
    // Index = (int)BibleBook. USFM book ids, used by both bible.helloao.org and API.Bible.
    private static readonly string[] Ids =
    {
        "GEN","EXO","LEV","NUM","DEU","JOS","JDG","RUT","1SA","2SA","1KI","2KI","1CH","2CH","EZR","NEH","EST","JOB",
        "PSA","PRO","ECC","SNG","ISA","JER","LAM","EZK","DAN","HOS","JOL","AMO","OBA","JON","MIC","NAM","HAB","ZEP",
        "HAG","ZEC","MAL","MAT","MRK","LUK","JHN","ACT","ROM","1CO","2CO","GAL","EPH","PHP","COL","1TH","2TH","1TI",
        "2TI","TIT","PHM","HEB","JAS","1PE","2PE","1JN","2JN","3JN","JUD","REV"
    };

    private static readonly string[] Names =
    {
        "Genesis","Exodus","Leviticus","Numbers","Deuteronomy","Joshua","Judges","Ruth","1 Samuel","2 Samuel",
        "1 Kings","2 Kings","1 Chronicles","2 Chronicles","Ezra","Nehemiah","Esther","Job","Psalms","Proverbs",
        "Ecclesiastes","Song of Solomon","Isaiah","Jeremiah","Lamentations","Ezekiel","Daniel","Hosea","Joel","Amos",
        "Obadiah","Jonah","Micah","Nahum","Habakkuk","Zephaniah","Haggai","Zechariah","Malachi","Matthew","Mark",
        "Luke","John","Acts","Romans","1 Corinthians","2 Corinthians","Galatians","Ephesians","Philippians",
        "Colossians","1 Thessalonians","2 Thessalonians","1 Timothy","2 Timothy","Titus","Philemon","Hebrews",
        "James","1 Peter","2 Peter","1 John","2 John","3 John","Jude","Revelation"
    };

    // Number of chapters per book, same order as the enum (1,189 chapters total).
    private static readonly int[] Chapters =
    {
        50,40,27,36,34,24,21,4,31,24,22,25,29,36,10,13,10,42,150,31,12,8,
        66,52,5,48,12,14,3,9,1,4,7,3,3,3,2,14,4,
        28,16,24,21,28,16,16,13,6,6,4,4,5,3,6,4,3,1,13,5,5,3,5,1,1,1,22
    };

    private const int BookCount = 66;

    public static int ChapterCount(this BibleBook book) => Chapters[(int)book];

    /// <summary>Next book in canonical order; Revelation wraps to Genesis.</summary>
    public static BibleBook NextBook(this BibleBook book) => (BibleBook)(((int)book + 1) % BookCount);

    /// <summary>Previous book in canonical order; Genesis wraps to Revelation.</summary>
    public static BibleBook PreviousBook(this BibleBook book) => (BibleBook)(((int)book + BookCount - 1) % BookCount);

    public static bool IsNewTestament(this BibleBook book) => book >= BibleBook.Matthew;

    public static string ApiId(this BibleBook book) => Ids[(int)book];
    public static string DisplayName(this BibleBook book) => Names[(int)book];

    /// <summary>The translation id used by the fallback API (bible.helloao.org). Not valid for NLT, see HasHelloAo.</summary>
    public static string ApiId(this BibleTranslation t) => t switch
    {
        BibleTranslation.BSB => "BSB",
        BibleTranslation.WEB => "ENGWEB",
        BibleTranslation.KJV => "eng_kjv",
        BibleTranslation.SBLGNT => "grc_sbl",
        _ => "BSB"
    };

    /// <summary>True if bible.helloao.org (the fallback) serves this translation. NLT is licensed, so it doesn't.</summary>
    public static bool HasHelloAo(this BibleTranslation t) => t != BibleTranslation.NLT;

    /// <summary>
    /// The abbreviation used to look the Bible up on API.Bible (GET /v1/bibles?abbreviation=...),
    /// or null if API.Bible isn't tried for this translation.
    /// </summary>
    public static string ApiBibleAbbreviation(this BibleTranslation t) => t switch
    {
        BibleTranslation.BSB => "BSB",
        BibleTranslation.WEB => "WEB",
        BibleTranslation.KJV => "KJV",
        BibleTranslation.NLT => "NLT",
        _ => null // SBLGNT: only the fallback serves it
    };

    public static string ShortName(this BibleTranslation t) => t.ToString();
}