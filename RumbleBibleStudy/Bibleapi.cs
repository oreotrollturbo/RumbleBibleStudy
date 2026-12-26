using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace RumbleBibleStudy;

/// <summary>A resolved position in the Bible.</summary>
public sealed record BibleRef(BibleBook Book, int Chapter, int Verse);

/// <summary>A run of verses that fits the text box. On failure, Text holds the error message and First == Last.</summary>
public sealed record BibleBatch(int First, int Last, string Text, string Error);

/// <summary>
/// Fetches single verses. Two providers, tried in this order:
///   1. API.Bible (https://rest.api.bible/v1), if <see cref="ApiBibleKey"/> is set. Needed for NLT.
///   2. The Free Use Bible API (https://bible.helloao.org), whose ".simple.json" endpoint gives flat verse strings.
/// Chapters are cached in memory, so asking for another verse in the same chapter is instant.
/// Safe to call from a background thread. Never touches Unity objects.
/// </summary>
public static class BibleApi
{
    // BSB is public domain :3
    public const BibleTranslation DefaultTranslation = BibleTranslation.BSB;

    private const string HelloAoBaseUrl = "https://bible.helloao.org/api";

    
    private const string DefaultApiBibleEndpoint = "https://rest.api.bible/v1";
    private const string DefaultApiBibleKey = "RCky9Ikricjc_DxsvZKBk";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    

    private const int MaxCachedChapters = 101;

    private static readonly object CacheLock = new();
    private static readonly LinkedList<KeyValuePair<string, Dictionary<int, string>>> CacheOrder = new(); // newest first
    private static readonly Dictionary<string, LinkedListNode<KeyValuePair<string, Dictionary<int, string>>>> CacheMap = new();

    private static bool TryGetCached(string key, out Dictionary<int, string> verses)
    {
        lock (CacheLock)
        {
            if (CacheMap.TryGetValue(key, out var node))
            {
                CacheOrder.Remove(node);
                CacheOrder.AddFirst(node);
                verses = node.Value.Value;
                return true;
            }
        }
        verses = null;
        return false;
    }

    private static void AddToCache(string key, Dictionary<int, string> verses)
    {
        lock (CacheLock)
        {
            if (CacheMap.TryGetValue(key, out var existing))
            {
                CacheOrder.Remove(existing);
                CacheMap.Remove(key);
            }

            var node = new LinkedListNode<KeyValuePair<string, Dictionary<int, string>>>(
                new KeyValuePair<string, Dictionary<int, string>>(key, verses));
            CacheOrder.AddFirst(node);
            CacheMap[key] = node;

            while (CacheOrder.Count > MaxCachedChapters)
            {
                var oldest = CacheOrder.Last;
                CacheOrder.RemoveLast();
                CacheMap.Remove(oldest.Value.Key);
            }
        }
    }

    // ---- API.Bible configuration ------------------------------------------------------------

    private static string _apiBibleKey = string.IsNullOrWhiteSpace(DefaultApiBibleKey) ? null : DefaultApiBibleKey.Trim();
    private static string _apiBibleEndpoint = DefaultApiBibleEndpoint.TrimEnd('/');
    private static volatile bool _apiBibleRejected;

    /// <summary>API.Bible base URL. Defaults to <see cref="DefaultApiBibleEndpoint"/>; override at runtime if needed.</summary>
    public static string ApiBibleEndpoint
    {
        get => _apiBibleEndpoint;
        set
        {
            _apiBibleEndpoint = string.IsNullOrWhiteSpace(value) ? DefaultApiBibleEndpoint : value.Trim().TrimEnd('/');
            _apiBibleRejected = false;
            ResolvedBibleIds.Clear(); // ids belong to the endpoint they were looked up on
        }
    }

    /// <summary>
    /// Your API.Bible key (https://api.bible, dashboard). Defaults to <see cref="DefaultApiBibleKey"/>;
    /// set it at startup (e.g. from a preference) to override.
    /// Leave empty to skip API.Bible and use only the fallback (NLT then won't be available).
    /// </summary>
    public static string ApiBibleKey
    {
        get => _apiBibleKey;
        set
        {
            _apiBibleKey = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            _apiBibleRejected = false; // a new key deserves a fresh try
        }
    }

    /// <summary>
    /// Optional: pin an API.Bible Bible id (like "78a9f6124f344018-01") for a translation.
    /// Without an override, the id is looked up by abbreviation from the Bibles your key can access.
    /// </summary>
    public static ConcurrentDictionary<BibleTranslation, string> BibleIdOverrides { get; } = new();

    // Looked-up Bible ids (only successful lookups are stored, so failures get retried).
    private static readonly ConcurrentDictionary<BibleTranslation, string> ResolvedBibleIds = new();

    private static bool ApiBibleUsable => _apiBibleKey != null && !_apiBibleRejected;

    // ---- Public API --------------------------------------------------------------------------

    /// <summary>
    /// Returns the verse text, or a short human-readable error message if something went wrong.
    /// Never throws.
    /// </summary>
    public static async Task<string> GetVerseAsync(BibleTranslation translation, BibleBook book, int chapter, int verse)
    {
        // The Greek original only exists for the New Testament
        if (translation == BibleTranslation.SBLGNT && !book.IsNewTestament())
            return $"The Greek original only covers the New Testament.\nTurn oreo mode off to read {book.DisplayName()}.";

        var (verses, error) = await LoadChapterAsync(translation, book, chapter).ConfigureAwait(false);
        if (verses == null) return error;

        if (verses.TryGetValue(verse, out string text)) return text;

        int last = verses.Count == 0 ? 0 : verses.Keys.Max();
        return verse > last
            ? $"{book.DisplayName()} {chapter} only has {last} verses."
            : $"This verse isn't in the {translation.ShortName()} text.";
    }

    /// <summary>Sorted verse numbers in a chapter, or an empty array if it couldn't be loaded.</summary>
    public static async Task<int[]> GetVerseNumbersAsync(BibleTranslation translation, BibleBook book, int chapter)
    {
        var (verses, _) = await LoadChapterAsync(translation, book, chapter).ConfigureAwait(false);
        if (verses == null) return Array.Empty<int>();

        int[] nums = verses.Keys.ToArray();
        Array.Sort(nums);
        return nums;
    }

    // ---- Batches: as many verses as fit the text box ---------------------------------------------

    private static BibleBatch Fail(int verse, string message) => new BibleBatch(verse, verse, message, message);

    // Rich-text superscript. Using <sup> instead of unicode superscript digits because TMP fonts often lack those glyphs.
    private static string Entry(int number, string text) => $"{text}<sup>{number}</sup>";

    // Visible characters an entry costs: text + number digits + the separating space
    private static int Cost(int number, string text) => text.Length + number.ToString().Length + 1;

    private static BibleBatch PackForward(Dictionary<int, string> verses, int start, int maxChars)
    {
        int[] nums = verses.Keys.Where(n => n >= start).OrderBy(n => n).ToArray();
        if (nums.Length == 0) return null;

        var sb = new StringBuilder();
        int used = 0, first = -1, last = -1;
        foreach (int n in nums)
        {
            string text = verses[n];
            int cost = Cost(n, text);
            // Always take at least one verse, even if it alone is over the limit
            if (first != -1 && used + cost > maxChars) break;

            if (first == -1) first = n; else sb.Append(' ');
            sb.Append(Entry(n, text));
            used += cost;
            last = n;
        }
        return new BibleBatch(first, last, sb.ToString(), null);
    }

    private static BibleBatch PackBackward(Dictionary<int, string> verses, int end, int maxChars)
    {
        int[] nums = verses.Keys.Where(n => n <= end).OrderByDescending(n => n).ToArray();
        if (nums.Length == 0) return null;

        var parts = new List<string>();
        int used = 0, first = -1, last = -1;
        foreach (int n in nums)
        {
            string text = verses[n];
            int cost = Cost(n, text);
            if (last != -1 && used + cost > maxChars) break;

            if (last == -1) last = n;
            parts.Add(Entry(n, text));
            used += cost;
            first = n;
        }
        parts.Reverse();
        return new BibleBatch(first, last, string.Join(" ", parts), null);
    }

    /// <summary>As many consecutive verses as fit in maxChars, starting at startVerse (stays inside the chapter).</summary>
    public static async Task<BibleBatch> GetVersesAsync(BibleTranslation translation, BibleBook book,
        int chapter, int startVerse, int maxChars)
    {
        if (translation == BibleTranslation.SBLGNT && !book.IsNewTestament())
            return Fail(startVerse, $"The Greek original only covers the New Testament.\nTurn oreo mode off to read {book.DisplayName()}.");

        var (verses, error) = await LoadChapterAsync(translation, book, chapter).ConfigureAwait(false);
        if (verses == null) return Fail(startVerse, error);

        BibleBatch batch = PackForward(verses, startVerse, maxChars);
        if (batch != null) return batch;

        int lastVerse = verses.Count == 0 ? 0 : verses.Keys.Max();
        return Fail(startVerse, startVerse > lastVerse
            ? $"{book.DisplayName()} {chapter} only has {lastVerse} verses."
            : $"This verse isn't in the {translation.ShortName()} text.");
    }

    /// <summary>
    /// Where the batch BEFORE the verse at (book, chapter, verse) starts: the verses just before it,
    /// as many as fit in maxChars. Null if loading failed.
    /// </summary>
    public static async Task<BibleRef> GetPreviousBatchStartAsync(BibleTranslation navT, BibleTranslation measureT,
        BibleBook book, int chapter, int verse, int maxChars)
    {
        try
        {
            BibleRef prev = await GetPreviousAsync(navT, book, chapter, verse).ConfigureAwait(false);
            if (prev == null) return null;

            // Greek can't measure Old Testament chapters
            BibleTranslation m = measureT == BibleTranslation.SBLGNT && !prev.Book.IsNewTestament() ? navT : measureT;

            var (verses, _) = await LoadChapterAsync(m, prev.Book, prev.Chapter).ConfigureAwait(false);
            if (verses == null) return prev;

            BibleBatch batch = PackBackward(verses, prev.Verse, maxChars);
            return batch == null ? prev : new BibleRef(prev.Book, prev.Chapter, batch.First);
        }
        catch (Exception e)
        {
            MelonLoader.MelonLogger.Error($"[BibleApi] PreviousBatch failed: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// The verse after the given one: next verse, else first verse of the next chapter,
    /// else first verse of the next book (Revelation wraps to Genesis). Null if loading failed.
    /// </summary>
    public static async Task<BibleRef> GetNextAsync(BibleTranslation t, BibleBook book, int chapter, int verse)
    {
        try
        {
            int[] nums = await GetVerseNumbersAsync(t, book, chapter).ConfigureAwait(false);
            if (nums.Length == 0) return null;

            foreach (int n in nums)
                if (n > verse) return new BibleRef(book, chapter, n);

            // End of the chapter
            BibleBook nextBook = book;
            int nextChapter = chapter + 1;
            if (nextChapter > book.ChapterCount())
            {
                nextBook = book.NextBook();
                nextChapter = 1;
            }

            int[] nextNums = await GetVerseNumbersAsync(t, nextBook, nextChapter).ConfigureAwait(false);
            if (nextNums.Length == 0) return null;
            return new BibleRef(nextBook, nextChapter, nextNums[0]);
        }
        catch (Exception e)
        {
            MelonLoader.MelonLogger.Error($"[BibleApi] Next failed: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// The verse before the given one: previous verse, else last verse of the previous chapter,
    /// else last verse of the previous book (Genesis wraps to Revelation). Null if loading failed.
    /// </summary>
    public static async Task<BibleRef> GetPreviousAsync(BibleTranslation t, BibleBook book, int chapter, int verse)
    {
        try
        {
            int[] nums = await GetVerseNumbersAsync(t, book, chapter).ConfigureAwait(false);
            if (nums.Length == 0) return null;

            for (int i = nums.Length - 1; i >= 0; i--)
                if (nums[i] < verse) return new BibleRef(book, chapter, nums[i]);

            // Start of the chapter
            BibleBook prevBook = book;
            int prevChapter = chapter - 1;
            if (prevChapter < 1)
            {
                prevBook = book.PreviousBook();
                prevChapter = prevBook.ChapterCount();
            }

            int[] prevNums = await GetVerseNumbersAsync(t, prevBook, prevChapter).ConfigureAwait(false);
            if (prevNums.Length == 0) return null;
            return new BibleRef(prevBook, prevChapter, prevNums[prevNums.Length - 1]);
        }
        catch (Exception e)
        {
            MelonLoader.MelonLogger.Error($"[BibleApi] Previous failed: {e.Message}");
            return null;
        }
    }

    
    private static async Task<(Dictionary<int, string> verses, string error)> LoadChapterAsync(
        BibleTranslation translation, BibleBook book, int chapter)
    {
        string cacheKey = $"{translation}/{book.ApiId()}/{chapter}";
        if (TryGetCached(cacheKey, out var cached)) return (cached, null);

        //Main api
        string primaryError = null;
        if (translation.ApiBibleAbbreviation() != null)
        {
            if (ApiBibleUsable)
            {
                var (verses, error) = await LoadFromApiBibleAsync(translation, book, chapter).ConfigureAwait(false);
                if (verses != null)
                {
                    AddToCache(cacheKey, verses);
                    return (verses, null);
                }
                primaryError = error;
            }
            else if (!translation.HasHelloAo())
            {
                primaryError = _apiBibleKey == null
                    ? $"{translation.ShortName()} needs an API.Bible key."
                    : $"{translation.ShortName()} isn't available with your API.Bible key.";
            }
        }

        //FALLBACK
        if (!translation.HasHelloAo())
            return (null, primaryError ?? $"{translation.ShortName()} isn't available right now.");

        var (fallbackVerses, fallbackError) = await LoadFromHelloAoAsync(translation, book, chapter).ConfigureAwait(false);
        if (fallbackVerses != null)
        {
            AddToCache(cacheKey, fallbackVerses);
            return (fallbackVerses, null);
        }
        return (null, fallbackError);
    }


    private static async Task<(Dictionary<int, string> verses, string error)> LoadFromApiBibleAsync(
        BibleTranslation translation, BibleBook book, int chapter)
    {
        string bookName = book.DisplayName();
        try
        {
            string bibleId = await ResolveBibleIdAsync(translation).ConfigureAwait(false);
            if (bibleId == null)
                return (null, $"{translation.ShortName()} isn't available with your API.Bible key.");

            // JSON content gives us verse ids per text run, which is far more reliable than parsing "[1] ..." text.
            string path = $"/bibles/{bibleId}/chapters/{book.ApiId()}.{chapter}" +
                          "?content-type=json&include-notes=false&include-titles=false" +
                          "&include-chapter-numbers=false&include-verse-numbers=true&include-verse-spans=false";

            var (status, body) = await SendApiBibleAsync(path).ConfigureAwait(false);

            switch (status)
            {
                case HttpStatusCode.OK:
                    var verses = ParseApiBibleChapter(body);
                    return verses.Count > 0
                        ? (verses, null)
                        : (null, $"Couldn't find {bookName} {chapter} in {translation.ShortName()}.");
                case HttpStatusCode.Unauthorized:
                case HttpStatusCode.Forbidden:
                    // Bad key, or this Bible isn't in the plan. Stop hammering the API for this session.
                    _apiBibleRejected = true;
                    MelonLoader.MelonLogger.Warning($"[BibleApi] API.Bible rejected the request (HTTP {(int)status}). Using the fallback.");
                    return (null, $"API.Bible refused the request (HTTP {(int)status}). Check your key.");
                case HttpStatusCode.NotFound:
                    return (null, $"Couldn't find {bookName} {chapter} in {translation.ShortName()}.");
                case (HttpStatusCode)429:
                    return (null, "API.Bible rate limit reached.");
                default:
                    return (null, $"Couldn't load verse (API.Bible HTTP {(int)status}).");
            }
        }
        catch (Exception e)
        {
            MelonLoader.MelonLogger.Error($"[BibleApi] API.Bible failed for {translation}/{book.ApiId()}/{chapter}: {e.Message}");
            return (null, "Couldn't reach API.Bible.");
        }
    }

    private static async Task<(HttpStatusCode status, string body)> SendApiBibleAsync(string pathAndQuery)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _apiBibleEndpoint + pathAndQuery);
        request.Headers.TryAddWithoutValidation("api-key", _apiBibleKey);
        using HttpResponseMessage response = await Http.SendAsync(request).ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        return (response.StatusCode, body);
    }

    // Finds the API.Bible Bible id for a translation: override, then cache, then a lookup by abbreviation
    // among the Bibles this key can access. Returns null if the key has no such Bible.
    private static async Task<string> ResolveBibleIdAsync(BibleTranslation translation)
    {
        if (BibleIdOverrides.TryGetValue(translation, out string pinned) && !string.IsNullOrWhiteSpace(pinned))
            return pinned;
        if (ResolvedBibleIds.TryGetValue(translation, out string known)) return known;

        string abbreviation = translation.ApiBibleAbbreviation();
        if (abbreviation == null) return null;

        var (status, body) = await SendApiBibleAsync(
            $"/bibles?language=eng&abbreviation={Uri.EscapeDataString(abbreviation)}").ConfigureAwait(false);

        if (status == HttpStatusCode.Unauthorized || status == HttpStatusCode.Forbidden)
        {
            _apiBibleRejected = true;
            MelonLoader.MelonLogger.Warning($"[BibleApi] API.Bible rejected the key (HTTP {(int)status}). Using the fallback.");
            return null;
        }
        if (status != HttpStatusCode.OK) return null;

        using JsonDocument doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("data", out JsonElement data) || data.ValueKind != JsonValueKind.Array)
            return null;

        foreach (JsonElement bible in data.EnumerateArray())
        {
            string id = GetString(bible, "id");
            if (string.IsNullOrEmpty(id)) continue;

            // Only accept an exact abbreviation match; the search can rank similar names first
            if (string.Equals(GetString(bible, "abbreviation"), abbreviation, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(GetString(bible, "abbreviationLocal"), abbreviation, StringComparison.OrdinalIgnoreCase))
            {
                ResolvedBibleIds[translation] = id;
                return id;
            }
        }

        // No exact match: better to fall back than to show the wrong translation under the right label.
        return null;
    }

    // Turns API.Bible's JSON chapter content into (verse number -> text).
    private static Dictionary<int, string> ParseApiBibleChapter(string json)
    {
        var builders = new Dictionary<int, StringBuilder>();

        using JsonDocument doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("data", out JsonElement data) &&
            data.TryGetProperty("content", out JsonElement content) &&
            content.ValueKind == JsonValueKind.Array)
        {
            int currentVerse = 0;
            foreach (JsonElement block in content.EnumerateArray())
                CollectVerseText(block, builders, ref currentVerse, inHeading: false);
        }

        var verses = new Dictionary<int, string>();
        foreach (var pair in builders)
        {
            string text = Regex.Replace(pair.Value.ToString(), @"\s+", " ").Trim();
            if (text.Length > 0) verses[pair.Key] = text;
        }
        return verses;
    }

    private static void CollectVerseText(JsonElement node, Dictionary<int, StringBuilder> builders,
        ref int currentVerse, bool inHeading)
    {
        if (node.ValueKind != JsonValueKind.Object) return;

        string type = GetString(node, "type");
        JsonElement attrs = default;
        bool hasAttrs = node.TryGetProperty("attrs", out attrs) && attrs.ValueKind == JsonValueKind.Object;

        if (type == "text")
        {
            string text = GetString(node, "text");
            if (string.IsNullOrEmpty(text)) return;

            // Each text run normally carries its verse id ("JHN.3.16"). Fall back to the last verse marker
            // we saw, but never for headings, which sit between verses.
            int verse = 0;
            if (hasAttrs && attrs.TryGetProperty("verseId", out JsonElement verseId))
                verse = LeadingInt(LastSegment(verseId.GetString()));
            else if (!inHeading)
                verse = currentVerse;

            if (verse <= 0) return;

            if (!builders.TryGetValue(verse, out StringBuilder sb))
                builders[verse] = sb = new StringBuilder();
            if (sb.Length > 0 && !char.IsWhiteSpace(sb[sb.Length - 1]) && !char.IsWhiteSpace(text[0]))
                sb.Append(' ');
            sb.Append(text);
            return;
        }

        string name = GetString(node, "name");

        if (name == "verse")
        {
            // The marker's own items are just the printed number; don't treat that as verse text.
            if (hasAttrs && attrs.TryGetProperty("number", out JsonElement number))
            {
                int n = LeadingInt(number.GetString());
                if (n > 0) currentVerse = n;
            }
            return;
        }

        if (name == "note") return; // footnotes

        bool heading = inHeading;
        if (name == "para" && hasAttrs && attrs.TryGetProperty("style", out JsonElement style))
            heading |= IsHeadingStyle(style.GetString());

        if (node.TryGetProperty("items", out JsonElement items) && items.ValueKind == JsonValueKind.Array)
            foreach (JsonElement child in items.EnumerateArray())
                CollectVerseText(child, builders, ref currentVerse, heading);
    }

    // USX paragraph styles that are headings / titles / references rather than verse text.
    private static bool IsHeadingStyle(string style)
    {
        if (string.IsNullOrEmpty(style)) return false;
        return style[0] is 's' or 'r' or 'd' or 'h'
               || style.StartsWith("mt") || style.StartsWith("ms") || style.StartsWith("mr")
               || style.StartsWith("cl") || style.StartsWith("cd");
    }

    private static string LastSegment(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        int dot = id.LastIndexOf('.');
        return dot >= 0 ? id.Substring(dot + 1) : id;
    }

    // "16" -> 16, "16-17" -> 16, anything else -> 0
    private static int LeadingInt(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int i = 0;
        while (i < s.Length && char.IsDigit(s[i])) i++;
        return i > 0 && int.TryParse(s.Substring(0, i), out int n) ? n : 0;
    }

    private static string GetString(JsonElement obj, string property) =>
        obj.ValueKind == JsonValueKind.Object &&
        obj.TryGetProperty(property, out JsonElement value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    // ---- Provider 2 (fallback): bible.helloao.org ---------------------------------------------------------

    // NIV / ESV / NASB / NLT are NOT in this API (publisher licensing); that's why NLT only comes from API.Bible.
    private static async Task<(Dictionary<int, string> verses, string error)> LoadFromHelloAoAsync(
        BibleTranslation translation, BibleBook book, int chapter)
    {
        string key = $"{translation.ApiId()}/{book.ApiId()}/{chapter}";
        string bookName = book.DisplayName();

        try
        {
            string url = $"{HelloAoBaseUrl}/{key}.simple.json";
            using HttpResponseMessage response = await Http.GetAsync(url).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return (null, $"Couldn't find {bookName} {chapter} in {translation.ShortName()}.");
            if (!response.IsSuccessStatusCode)
                return (null, $"Couldn't load verse (HTTP {(int)response.StatusCode}).");

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return (ParseHelloAoChapter(json), null);
        }
        catch (Exception e)
        {
            MelonLoader.MelonLogger.Error($"[BibleApi] Failed to fetch {key}: {e.Message}");
            return (null, "Couldn't load verse. Check your connection.");
        }
    }

    private static Dictionary<int, string> ParseHelloAoChapter(string json)
    {
        var verses = new Dictionary<int, string>();

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement content = doc.RootElement.GetProperty("chapter").GetProperty("content");

        foreach (JsonElement item in content.EnumerateArray())
        {
            if (!item.TryGetProperty("type", out JsonElement type) || type.GetString() != "verse") continue;
            if (!item.TryGetProperty("number", out JsonElement number)) continue;

            string text = item.TryGetProperty("text", out JsonElement t) ? t.GetString() ?? "" : "";
            verses[number.GetInt32()] = text.Trim();
        }

        return verses;
    }
}