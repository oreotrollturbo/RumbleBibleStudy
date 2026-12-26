using MelonLoader;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>All animation timings, in seconds. Editable in the preferences file.</summary>
public static class AnimationConfig
{
    static MelonPreferences_Entry<float> speed, attackDelay, playDelay, turnDelay,
        flyTime, handTime, lungeTime, lungeDistance, arcHeight, deathTime, sinkDistance;

    public static void Init(MelonPreferences_Category c)
    {
        speed         = c.CreateEntry("Anim_Speed", 1f, "Speed multiplier", "2 = twice as fast, 0.5 = half speed");
        attackDelay   = c.CreateEntry("Anim_AttackDelay", 0.35f, "Delay between attacks");
        playDelay     = c.CreateEntry("Anim_PlayDelay", 0.30f, "Delay after a card is played");
        turnDelay     = c.CreateEntry("Anim_TurnDelay", 0.60f, "Delay between turns");
        flyTime       = c.CreateEntry("Anim_FlyTime", 0.45f, "Card flight time");
        handTime      = c.CreateEntry("Anim_HandTime", 0.25f, "Hand re-fan time");
        lungeTime     = c.CreateEntry("Anim_LungeTime", 0.12f, "Attack lunge time (each way)");
        lungeDistance = c.CreateEntry("Anim_LungeDistance", 0.25f, "Attack lunge distance");
        arcHeight     = c.CreateEntry("Anim_ArcHeight", 0.3f, "Flight arc height");
        deathTime     = c.CreateEntry("Anim_DeathTime", 0.35f, "Death animation time");
        sinkDistance  = c.CreateEntry("Anim_SinkDistance", 0.15f, "How far a dying card sinks");
    }

    static float Speed => Mathf.Max(0.05f, speed?.Value ?? 1f);
    static float Scaled(MelonPreferences_Entry<float> e, float fallback) => (e?.Value ?? fallback) / Speed;

    public static float AttackDelay => Scaled(attackDelay, 0.35f);
    public static float PlayDelay => Scaled(playDelay, 0.30f);
    public static float TurnDelay => Scaled(turnDelay, 0.60f);
    public static float FlyTime => Scaled(flyTime, 0.45f);
    public static float HandTime => Scaled(handTime, 0.25f);
    public static float LungeTime => Scaled(lungeTime, 0.12f);
    public static float DeathTime => Scaled(deathTime, 0.35f);

    public static float LungeDistance => lungeDistance?.Value ?? 0.25f;
    public static Vector3 Arc => Vector3.up * (arcHeight?.Value ?? 0.3f);
    public static Vector3 Sink => Vector3.down * (sinkDistance?.Value ?? 0.15f);
}