using MelonLoader;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

public enum MarkerState
{
    Off,    // hidden
    Hover,  // the marker in its own color: "you could sacrifice this card"
    Marked  // black marker, splatter, blood particles: "this card is being sacrificed"
}

/// <summary>
/// The SacrificeMarker child that every BendableCard comes with (Splatter and BloodParticles live under it).
/// Every card object has its own copy, and the marker's material is cloned per card (.material),
/// so tinting one card's marker never touches another.
/// Creating one switches the marker off, so it is created for every card as soon as the card exists.
/// </summary>
public class SacrificeMarker
{
    static bool warnedMissing;

    readonly GameObject marker, splatter;
    readonly ParticleSystem particles;
    readonly Material material;
    readonly Color baseColor; // the tint set in the prefab, used while hovering

    MarkerState state = MarkerState.Off;

    /// <summary>The sacrifice is paid for and the card is about to die. The controls leave it alone from now on.</summary>
    public bool Committed { get; set; }

    /// <summary>False once the card object (and with it the marker) has been destroyed.</summary>
    public bool Alive => marker != null;

    /// <summary>Null if the card object isn't there (yet) or has no SacrificeMarker child.</summary>
    public static SacrificeMarker Create(GameObject cardRoot)
    {
        if (cardRoot == null) return null;

        Transform found = cardRoot.transform.Find("SacrificeMarker");
        if (found == null)
        {
            if (!warnedMissing)
            {
                warnedMissing = true;
                MelonLogger.Warning($"[Inscryption] '{cardRoot.name}' has no SacrificeMarker child (the card prefab in the bundle needs one)");
            }
            return null;
        }

        return new SacrificeMarker(found);
    }

    SacrificeMarker(Transform root)
    {
        marker = root.gameObject;

        Transform splat = root.Find("Splatter");
        splatter = splat != null ? splat.gameObject : null;

        Transform blood = root.Find("BloodParticles");
        particles = blood != null ? blood.GetComponent<ParticleSystem>() : null;

        Renderer renderer = marker.GetComponent<Renderer>();
        if (renderer != null)
        {
            material = renderer.material; // clones it for this card only
            baseColor = material.GetColor("_Color"); // "Tint" on TextMeshPro/Sprite
        }
        else
        {
            MelonLogger.Warning("[Inscryption] SacrificeMarker has no Renderer");
            baseColor = Color.white;
        }

        Apply(MarkerState.Off, MarkerState.Off); // off, whatever the prefab says
    }

    public void Set(MarkerState wanted)
    {
        if (wanted == state || marker == null) return;

        MarkerState previous = state;
        state = wanted;
        Apply(previous, wanted);
    }

    void Apply(MarkerState previous, MarkerState wanted)
    {
        marker.SetActive(wanted != MarkerState.Off);
        if (splatter != null) splatter.SetActive(wanted == MarkerState.Marked);

        if (material != null)
            material.SetColor("_Color", wanted == MarkerState.Marked ? new Color(0f, 0f, 0f, baseColor.a) : baseColor);

        if (particles == null) return;

        if (wanted == MarkerState.Marked)
        {
            if (previous != MarkerState.Marked) particles.Play(); // once, when the card gets picked
        }
        else
        {
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}