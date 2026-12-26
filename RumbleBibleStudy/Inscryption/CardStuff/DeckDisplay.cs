using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>The object each side's hand cards sit under. The player sits at -Z, Leshy at +Z.</summary>
public class DeckDisplay
{
    // World layout, measured from the table origin
    const float DeckDistance = 1.6f; // from the table centre along Z
    const float DeckHeight = 1.75f;  // above the table origin (the board sits about 1.0 up)

    public Transform Anchor { get; }

    /// <summary>A child of the table whose world scale is 1, so the distances above are world units.</summary>
    public static Transform CreateRoot(Transform table)
    {
        Transform root = new GameObject("InscryptionDecks").transform;
        root.SetParent(table, false);
        root.localScale = Vector3.one * 3.2f;
        return root;
    }

    public DeckDisplay(Side side, Transform root)
    {
        float sign = side == Side.Player ? -1f : 1f;
        Anchor = new GameObject(side + "Deck").transform;
        Anchor.SetParent(root, false);
        Anchor.localPosition = new Vector3(0f, DeckHeight, sign * DeckDistance);
        Anchor.localRotation = Quaternion.Euler(45f, side == Side.Player ? 180f : 0f, 0f);
    }
}