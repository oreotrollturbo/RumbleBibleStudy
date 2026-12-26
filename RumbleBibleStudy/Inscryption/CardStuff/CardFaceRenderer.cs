using System.Collections;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>
/// One shared copy of the card render rig. Cards are drawn one per frame into their own RenderTexture.
/// </summary>
public static class CardFaceRenderer
{
    const int DefaultWidth = 512;
    const int DefaultHeight = 780;
    const int RigLayer = 31; // only the card camera should draw this; check that RUMBLE doesn't use it
    static readonly Vector3 RigPosition = new(0f, -1000f, 0f); // out of everyone's sight

    // The font material's face color property (TextMeshPro/Distance Field)
    const string FaceColorProperty = "_FaceColor";

    // Stat colors. Health is red below max, power is green when it differs from the card's printed attack.
    static readonly Color HurtHealthColor = new Color32(0xC0, 0x1E, 0x1E, 0xFF);
    static readonly Color ChangedPowerColor = new Color32(0x1F, 0x8A, 0x2E, 0xFF);

    static GameObject rig;
    static Camera camera;
    static Transform cardBase, cost, portrait, abilities;
    static TMP_Text nameText, healthText, damageText;
    static Color healthDefaultColor = Color.black, damageDefaultColor = Color.black; // the prefab's own face colors
    static int width = DefaultWidth, height = DefaultHeight;

    static readonly List<(CardInstance card, RenderTexture target)> queue = new();
    static object routine;

    static readonly Dictionary<(int, int), Sprite> sprites = new(); // (renderer, texture)

    /// <summary>
    /// Returns the card's face texture. It gets drawn within the next few frames.
    /// Pass the same texture back in to redraw after stats or sigils change.
    /// </summary>
    public static RenderTexture Render(CardInstance card, RenderTexture target = null)
    {
        if (card == null || !EnsureRig()) return target;

        if (target == null)
        {
            target = new RenderTexture(width, height, 24);
            target.hideFlags = HideFlags.DontUnloadUnusedAsset;
            target.name = "CardFace_" + card.Definitions.Id;
        }

        if (!queue.Exists(job => job.target == target)) queue.Add((card, target));
        routine ??= MelonCoroutines.Start(Process()); // only ever one, it drains the queue
        return target;
    }

    /// <summary>Puts the face and the matching back onto a BendableCard instance.</summary>
    public static void ApplyTo(GameObject bendableCard, CardInstance card, Texture face)
    {
        Texture2D back = card.BackType switch
        {
            CardBackType.Squirrel => InscryptionAssetStorage.SquirrelBack,
            CardBackType.Diver => InscryptionAssetStorage.SubmergeBack,
            _ => InscryptionAssetStorage.CardBack
        };

        bool appliedFace = false;

        // Renderer, not MeshRenderer: the card is a SkinnedMeshRenderer
        foreach (Renderer renderer in bendableCard.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.materials; // per-card copies
            foreach (Material material in materials)
            {
                if (material == null) continue;

                if (material.name.StartsWith("mat_front"))
                {
                    material.mainTexture = face;
                    appliedFace = true;
                }
                else if (material.name.StartsWith("mat_back") && back != null) material.mainTexture = back;
            }
        }

        if (appliedFace) return;

        foreach (Renderer renderer in bendableCard.GetComponentsInChildren<Renderer>(true))
            foreach (Material material in renderer.sharedMaterials)
                MelonLogger.Warning($"[Inscryption] No mat_front. {renderer.name} has " +
                    (material == null ? "an empty slot" : $"'{material.name}' with shader '{material.shader.name}'"));
    }

    // ---------- Setup ----------
    static bool EnsureRig()
    {
        if (rig != null) return true;

        if (InscryptionAssetStorage.CardRenderer == null)
        {
            MelonLogger.Error("[Inscryption] No card renderer prefab");
            return false;
        }

        rig = UnityEngine.Object.Instantiate(InscryptionAssetStorage.CardRenderer);
        rig.name = "InscryptionCardRenderer";
        rig.transform.position = RigPosition;
        UnityEngine.Object.DontDestroyOnLoad(rig);

        camera = rig.GetComponent<Camera>();
        if (camera.targetTexture != null)
        {
            width = camera.targetTexture.width;
            height = camera.targetTexture.height;
        }
        camera.enabled = false;
        camera.targetTexture = null;
        camera.stereoTargetEye = StereoTargetEyeMask.None; // never draw to the headset

        // The bundle's layers don't match the game's, so set our own
        foreach (Transform t in rig.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = RigLayer;
        camera.cullingMask = 1 << RigLayer;

        SetActive(Find(rig.transform, "EmissionRenderCamera"), false);

        cardBase = Find(rig.transform, "CardsPlane/CardBase");
        Transform elements = Find(cardBase, "CardElements");
        cost = Find(elements, "Cost");
        portrait = Find(elements, "Portrait");
        abilities = Find(elements, "CardAbilityIcons");
        nameText = Find(elements, "Name")?.GetComponent<TMP_Text>();
        healthText = Find(elements, "Health")?.GetComponent<TMP_Text>();
        damageText = Find(elements, "Damage")?.GetComponent<TMP_Text>();

        // The numbers are colored through the face color of their font material, not through the text's
        // vertex color (the prefab's is black, and the face color is multiplied by it, so it would stay black).
        // Each text gets its own material instance, so recoloring one never touches the shared font material.
        if (healthText != null)
        {
            healthDefaultColor = GetFaceColor(healthText);
            healthText.color = Color.white;
        }

        if (damageText != null)
        {
            damageDefaultColor = GetFaceColor(damageText);
            damageText.color = Color.white;
        }

        // Things that are never used for a normal card
        foreach (string unused in new[] { "Portrait_Emission", "Damage_Graphic", "Name_Graphic", "CardStatIcons", "CardDecals" })
            SetActive(Find(elements, unused), false);
        foreach (string unused in new[] { "CardMergeIcons", "TotemIcon", "TotemIcon_Emissive", "BoonIcon" })
            SetActive(Find(abilities, unused), false);

        rig.SetActive(false);
        return true;
    }

    // ---------- Rendering ----------
    static IEnumerator Process()
    {
        yield return null; // so "routine" is assigned before this can finish

        while (queue.Count > 0)
        {
            var (card, target) = queue[0];
            queue.RemoveAt(0);
            if (target == null) continue;

            rig.SetActive(true);
            try
            {
                Fill(card);
            }
            catch (System.Exception e)
            {
                // one bad card must not stall the queue forever
                MelonLogger.Error($"[Inscryption] Failed to draw a card: {e}");
                continue;
            }
            camera.targetTexture = target;
            camera.enabled = true;

            yield return null; // the camera draws at the end of this frame

            camera.enabled = false;
            camera.targetTexture = null;
        }

        rig.SetActive(false);
        routine = null;
    }

    static void Fill(CardInstance card)
    {
        CardDefinitions def = card.Definitions;

        // Background (never hidden, everything else is a child of it)
        Texture2D front = def.IsTerrainCard ? InscryptionAssetStorage.CardFrontTerrain
            : def.IsRare ? InscryptionAssetStorage.CardFrontRare
            : InscryptionAssetStorage.CardFront;
        if (front == null) front = InscryptionAssetStorage.CardFront;
        SetTexture(cardBase, front);

        // Health is red when hurt. Power is green when buffed or debuffed away from the printed attack
        // (cards whose attack is calculated, like ants, never match a printed number so they stay normal).
        int power = card.GetPower();
        bool hurt = card.Health < card.MaxHealth;
        bool powerChanged = def.AttackStat == AttackStat.None && power != def.Attack;

        SetText(nameText, def.DisplayName);
        SetText(healthText, card.Health.ToString(), hurt ? HurtHealthColor : healthDefaultColor);
        SetText(damageText, power.ToString(), powerChanged ? ChangedPowerColor : damageDefaultColor);

        Show(cost, InscryptionAssetStorage.GetCost(def.CostType, def.CostAmount));
        Show(portrait, InscryptionAssetStorage.GetPortrait(def.Portrait));

        FillSigils(card);
        FillTribes(def.Tribe);
    }

    static void FillSigils(CardInstance card)
    {
        int count = System.Math.Min(card.Sigils.Count, 3); // the rig has room for 3

        Transform one = Find(abilities, "DefaultIcons_1Ability");
        Transform two = Find(abilities, "DefaultIcons_2Abilities");
        Transform three = Find(abilities, "DefaultIcons_3Abilities");

        SetActive(one, count == 1);
        SetActive(two, count == 2);
        SetActive(three, count == 3);

        if (count == 1) Show(one, InscryptionAssetStorage.GetSigil(card.Sigils[0]));

        Transform group = count == 2 ? two : count == 3 ? three : null;
        if (group == null) return;

        // The children share a name, so go by index
        for (int i = 0; i < count; i++)
            Show(group.GetChild(i), InscryptionAssetStorage.GetSigil(card.Sigils[i]));
    }

    static void FillTribes(Tribe tribe)
    {
        Tribe[] tribes = tribe == Tribe.All
            ? new[] { Tribe.Hooved, Tribe.Canine, Tribe.Insect, Tribe.Reptile, Tribe.Bird }
            : new[] { tribe };

        Transform icons = Find(cardBase, "CardElements/TribeIcons");
        if (icons == null) return;

        for (int i = 0; i < 5; i++)
            Show(Find(icons, $"TribeIcon_{i + 1}"),
                i < tribes.Length ? InscryptionAssetStorage.GetTribe(tribes[i]) : null);
    }

    // ---------- Helpers ----------
    static void Show(Transform target, Texture2D texture)
    {
        SetActive(target, texture != null);
        if (texture != null) SetTexture(target, texture);
    }

    static void SetTexture(Transform target, Texture2D texture)
    {
        if (target == null || texture == null) return;

        SpriteRenderer spriteRenderer = target.GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.sprite = GetSprite(spriteRenderer, texture);
            return;
        }

        MeshRenderer meshRenderer = target.GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            meshRenderer.material.mainTexture = texture;
            return;
        }

        MelonLogger.Warning($"[Inscryption] {target.name} has no SpriteRenderer or MeshRenderer, can't show {texture.name}");
    }

    // A SpriteRenderer needs a sprite, so wrap the texture and keep the prefab sprite's size and pivot
    static Sprite GetSprite(SpriteRenderer renderer, Texture2D texture)
    {
        var key = (renderer.GetInstanceID(), texture.GetInstanceID());
        if (sprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        Sprite old = renderer.sprite;
        Vector2 pivot = new(0.5f, 0.5f);
        float pixelsPerUnit = 100f;
        if (old != null)
        {
            pivot = new Vector2(old.pivot.x / old.rect.width, old.pivot.y / old.rect.height);
            pixelsPerUnit = old.pixelsPerUnit;
        }

        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
            pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        sprites[key] = sprite;
        return sprite;
    }

    /// <param name="faceColor">The font material's face color for this text. Null leaves it as it is.</param>
    static void SetText(TMP_Text text, string value, Color? faceColor = null)
    {
        if (text == null) return;
        text.text = value;
        if (faceColor.HasValue) SetFaceColor(text, faceColor.Value);
        text.ForceMeshUpdate();
    }

    // fontMaterial is this text's own instance of the font material (created on first use),
    // unlike fontSharedMaterial, which every text using that font shares.
    static void SetFaceColor(TMP_Text text, Color color)
    {
        Material material = text.fontMaterial;
        if (material != null) material.SetColor(FaceColorProperty, color);
    }

    static Color GetFaceColor(TMP_Text text)
    {
        Material material = text.fontMaterial;
        return material != null ? material.GetColor(FaceColorProperty) : Color.black;
    }

    static void SetActive(Transform target, bool active)
    {
        if (target != null) target.gameObject.SetActive(active);
    }

    static Transform Find(Transform parent, string path)
    {
        if (parent == null) return null;
        Transform found = parent.Find(path);
        if (found == null) MelonLogger.Warning($"[Inscryption] Card renderer is missing {path}");
        return found;
    }
}