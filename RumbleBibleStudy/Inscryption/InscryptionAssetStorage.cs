using MelonLoader;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

public static class InscryptionAssetStorage
{
    // ---------- Hard-coded asset names (must match the names inside the bundle) ----------
    const string CardRendererName = "CardRenderCamera_Live 1";
    const string BendableCardName = "BendableCard";
    // const string CardRenderTextureMat = "mat_front";
    // const string CardBackMat = "mat_back_normal";
    const string BoardName = "Board";
    const string ToothDiceName = "ToothDice";
    const string BoneTokenName = "BoneToken";
    const string TableName = "Table";

    const string CardBackName = "card_back";
    const string SquirrelBackName = "card_back_squirrel";
    const string SubmergeBackName = "card_back_submerge";
    const string CardBackCool = "card_back_rare";
    
    const string CardFrontName = "card_empty";
    const string CardFrontRareName = "card_empty_rare";
    const string CardFrontTerrainName = "card_terrain_empty";
    const string CardFronRareCoolName = "card_empty_rare_colored";

    const string HoovedName = "tribeicon_hooved";
    const string CanineName = "tribeicon_canine";
    const string BugName = "tribeicon_insect";
    const string ReptileName = "tribeicon_reptile";
    const string BirdName = "tribeicon_bird";
    
    const string BellGlowingName = "BellMatGlow";

    // Every texture in the bundle whose name starts with this is loaded as a portrait
    const string PortraitPrefix = "portrait_";

    // ---------- Storage ----------
    public static GameObject CardRenderer { get; private set; }
    public static GameObject BendableCard { get; private set; }
    public static GameObject Board { get; private set; }
    public static GameObject ToothDice { get; private set; }
    public static GameObject BoneToken { get; private set; }
    public static GameObject Table { get; private set; }

    public static Texture2D CardBack { get; private set; }
    public static Texture2D SquirrelBack { get; private set; }
    public static Texture2D SubmergeBack { get; private set; }
    
    public static Texture2D CardFront { get; private set; }
    public static Texture2D CardFrontRare { get; private set; }
    public static Texture2D CardFrontTerrain { get; private set; }
    public static Texture2D CardFronRareCool { get; private set; }

    public static Texture2D Hooved { get; private set; }
    public static Texture2D Canine { get; private set; }
    public static Texture2D Bug { get; private set; }
    public static Texture2D Reptile { get; private set; }
    public static Texture2D Bird { get; private set; }
    public static Material BellGlowingMat { get; private set; }

    static readonly Dictionary<string, Texture2D> sigilTextures = new();   // key = code name, e.g. "flying"
    static readonly Dictionary<string, Texture2D> portraitTextures = new();// key = lowercase name, e.g. "stoat"
    static readonly Dictionary<string, Texture2D> costTextures = new();    // key = "1blood", "3bone", ...

    public static bool Loaded { get; private set; }

    public static void Load(AssetBundle bundle)
    {
        sigilTextures.Clear();
        portraitTextures.Clear();
        costTextures.Clear();

        CardRenderer = LoadObj(bundle, CardRendererName);
        BendableCard = LoadObj(bundle, BendableCardName);
        Board = LoadObj(bundle, BoardName);
        ToothDice = LoadObj(bundle, ToothDiceName);
        BoneToken = LoadObj(bundle, BoneTokenName);
        Table = LoadObj(bundle, TableName);

        CardBack = LoadTex(bundle, CardBackName);
        SquirrelBack = LoadTex(bundle, SquirrelBackName);
        SubmergeBack = LoadTex(bundle, SubmergeBackName);
        
        CardFront = LoadTex(bundle, CardFrontName);
        CardFrontRare = LoadTex(bundle, CardFrontRareName);
        CardFrontTerrain = LoadTex(bundle, CardFrontTerrainName);
        CardFronRareCool = LoadTex(bundle, CardFronRareCoolName);

        Hooved = LoadTex(bundle, HoovedName);
        Canine = LoadTex(bundle, CanineName);
        Bug = LoadTex(bundle, BugName);
        Reptile = LoadTex(bundle, ReptileName);
        Bird = LoadTex(bundle, BirdName);
        
        BellGlowingMat = LoadMat(bundle, BellGlowingName);

        foreach (string name in Enum.GetNames(typeof(Sigil)))
        {
            string s = name.ToLowerInvariant();
            Add(sigilTextures, s, LoadTex(bundle, "ability_" + s));
        }

        LoadPortraits(bundle);

        // Blood costs 1-4
        for (int i = 1; i <= 4; i++)
            Add(costTextures, i + "blood", LoadTex(bundle, $"cost_{i}blood"));
        // Bone costs 1-10
        for (int i = 1; i <= 10; i++)
            Add(costTextures, i + "bone", LoadTex(bundle, $"cost_{i}bone"));

        Loaded = true;
        MelonLogger.Msg($"[Inscryption] Loaded {sigilTextures.Count} sigils, {portraitTextures.Count} portraits, {costTextures.Count} costs");
    }

    // ---------- Lookups ----------
    public static Texture2D GetSigil(Sigil sigil) =>
        sigilTextures.TryGetValue(sigil.ToString().ToLowerInvariant(), out var t) ? t : null;

    public static Texture2D GetPortrait(string name) => 
        portraitTextures.TryGetValue(name.ToLowerInvariant(), out var t) ? t : null;

    public static Texture2D GetCost(CostType type, int amount)
    {
        if (type == CostType.None || amount <= 0) return null;
        return costTextures.TryGetValue(amount + type.ToString().ToLowerInvariant(), out var t) ? t : null;
    }

    public static Texture2D GetTribe(Tribe tribe) => tribe switch
    {
        Tribe.Hooved => Hooved,
        Tribe.Canine => Canine,
        Tribe.Insect => Bug,
        Tribe.Reptile => Reptile,
        Tribe.Bird => Bird,
        _ => null
    };

    // ---------- Helpers ----------
    // Key = texture name without the prefix, e.g. "portrait_stoat" -> "stoat"
    static void LoadPortraits(AssetBundle bundle)
    {
        // These are full paths, e.g. "assets/.../portrait_stoat.png"
        foreach (string path in bundle.GetAllAssetNames())
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (!name.StartsWith(PortraitPrefix)) continue;
            if (path.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase)) continue; // sprite assets, not textures

            Add(portraitTextures, name.Substring(PortraitPrefix.Length), LoadTex(bundle, path));
        }
    }

    static GameObject LoadObj(AssetBundle bundle, string name)
    {
        GameObject asset = bundle.LoadAsset<GameObject>(name);
        if (asset == null)
        {
            MelonLogger.Warning($"[Inscryption] Missing prefab: {name}");
            return null;
        }
        asset.hideFlags = HideFlags.DontUnloadUnusedAsset; // survives bundle.Unload(false)
        return asset;
    }

    static Texture2D LoadTex(AssetBundle bundle, string name)
    {
        Texture2D tex = bundle.LoadAsset<Texture2D>(name);
        if (tex == null)
        {
            MelonLogger.Warning($"[Inscryption] Missing texture: {name}");
            return null;
        }
        tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return tex;
    }
    
    static Material LoadMat(AssetBundle bundle, string name)
    {
        Material mat = bundle.LoadAsset<Material>(name);
        if (mat == null)
        {
            MelonLogger.Warning($"[Inscryption] Missing material: {name}");
            return null;
        }
        mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return mat;
    }

    static void Add(Dictionary<string, Texture2D> dict, string key, Texture2D tex)
    {
        if (tex != null) dict[key] = tex;
    }
}