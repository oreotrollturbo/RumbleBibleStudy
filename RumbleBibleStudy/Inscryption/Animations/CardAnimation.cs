using System;
using System.Collections.Generic;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

public static class Easing
{
    public static float Linear(float t) => t;
    public static float SmoothStep(float t) => t * t * (3f - 2f * t);
    public static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
    public static float EaseIn(float t) => t * t;
}

/// <summary>Position, rotation (euler degrees) and scale, all in world space.</summary>
public struct CardPose
{
    public Vector3 Position;
    public Vector3 Rotation;
    public Vector3 Scale;

    public Quaternion Quat => Quaternion.Euler(Rotation);

    public CardPose(Vector3 position, Vector3 rotation, Vector3 scale)
    {
        Position = position;
        Rotation = rotation;
        Scale = scale;
    }
}

/// <summary>
/// One step on the Timeline. Begin runs once, Tick runs every frame until it returns true,
/// then End runs once. Derive from this for fully custom logic.
/// </summary>
public abstract class CardAnimation
{
    public virtual void Begin() { }

    /// <returns>True when the animation is finished.</returns>
    public abstract bool Tick(float deltaTime);

    public virtual void End() { }
}

/// <summary>An animation with a duration and an eased 0..1 value. Implement Apply.</summary>
public abstract class TimedAnimation : CardAnimation
{
    readonly float duration;
    float elapsed;

    protected Func<float, float> Ease = Easing.SmoothStep;

    protected TimedAnimation(float duration) => this.duration = Mathf.Max(0f, duration);

    protected abstract void Apply(float k);

    public override void Begin() => elapsed = 0f;

    public override bool Tick(float deltaTime)
    {
        elapsed += deltaTime;
        float t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
        Apply(Ease(t));
        return t >= 1f;
    }
}

/// <summary>Runs a callback once, instantly.</summary>
public sealed class ActionAnimation : CardAnimation
{
    readonly Action action;
    public ActionAnimation(Action action) => this.action = action;

    public override bool Tick(float deltaTime)
    {
        action?.Invoke();
        return true;
    }
}

public sealed class DelayAnimation : TimedAnimation
{
    public DelayAnimation(float seconds) : base(seconds) { }
    protected override void Apply(float k) { }
}

/// <summary>Starts every child together and finishes when the last one does.</summary>
public sealed class ParallelAnimation : CardAnimation
{
    readonly List<CardAnimation> children;
    readonly bool[] done;

    public ParallelAnimation(IEnumerable<CardAnimation> animations)
    {
        children = new List<CardAnimation>(animations);
        done = new bool[children.Count];
    }

    public override void Begin()
    {
        foreach (CardAnimation a in children) a.Begin();
    }

    public override bool Tick(float deltaTime)
    {
        bool all = true;
        for (int i = 0; i < children.Count; i++)
        {
            if (done[i]) continue;
            if (children[i].Tick(deltaTime))
            {
                done[i] = true;
                children[i].End();
            }
            else all = false;
        }
        return all;
    }
}

/// <summary>
/// Flies a card to a pose. The arc is a Vector3 added at the midpoint, so it can bend any direction.
/// With a zero arc and lockY it is a flat slide that never changes height.
/// </summary>
public sealed class MoveAnimation : TimedAnimation
{
    readonly CardVisual visual;
    readonly CardPose target;
    readonly Vector3 arc;
    readonly bool lockY;
    CardPose from;

    public MoveAnimation(CardVisual visual, CardPose target, float duration, Vector3 arc, bool lockY = false) : base(duration)
    {
        this.visual = visual;
        this.target = target;
        this.arc = arc;
        this.lockY = lockY;
    }

    public override void Begin()
    {
        base.Begin();
        from = visual.Pose;
    }

    protected override void Apply(float k)
    {
        Vector3 pos = Vector3.Lerp(from.Position, target.Position, k) + arc * Mathf.Sin(Mathf.PI * k);
        if (lockY) pos.y = from.Position.y;
        Quaternion rot = Quaternion.Slerp(Quaternion.Euler(from.Rotation), target.Quat, k);
        visual.Apply(pos, rot, Vector3.Lerp(from.Scale, target.Scale, k));
    }

    public override bool Tick(float deltaTime)
    {
        if (!visual.Alive) return true;
        return base.Tick(deltaTime);
    }

    public override void End()
    {
        if (!visual.Alive) return;
        if (lockY)
        {
            Vector3 p = target.Position;
            p.y = from.Position.y;
            visual.Apply(p, target.Quat, target.Scale);
        }
        else visual.Apply(target);
    }
}

/// <summary>Jumps toward a world position, remembering where it started so LungeBackAnimation can return.</summary>
public sealed class LungeOutAnimation : TimedAnimation
{
    readonly CardVisual visual;
    readonly Vector3 towards;
    readonly float distance;
    CardPose rest;
    Vector3 offset;

    public LungeOutAnimation(CardVisual visual, Vector3 towards, float distance, float duration) : base(duration)
    {
        this.visual = visual;
        this.towards = towards;
        this.distance = distance;
        Ease = Easing.EaseOut;
    }

    public override void Begin()
    {
        base.Begin();
        rest = visual.Pose;
        visual.RestPose = rest;
        Vector3 dir = Vector3.ProjectOnPlane(towards - rest.Position, Vector3.up);
        offset = dir.sqrMagnitude > 1e-6f ? dir.normalized * distance : Vector3.zero;
    }

    protected override void Apply(float k)
    {
        if (!visual.Alive) return;
        visual.Apply(rest.Position + offset * k, rest.Quat, rest.Scale);
    }

    public override bool Tick(float deltaTime) => !visual.Alive || base.Tick(deltaTime);
}

/// <summary>Returns a card to the pose it had before its lunge.</summary>
public sealed class LungeBackAnimation : TimedAnimation
{
    readonly CardVisual visual;
    CardPose from, rest;
    bool valid;

    public LungeBackAnimation(CardVisual visual, float duration) : base(duration)
    {
        this.visual = visual;
        Ease = Easing.EaseIn;
    }

    public override void Begin()
    {
        base.Begin();
        valid = visual.Alive && visual.RestPose.HasValue;
        if (!valid) return;
        from = visual.Pose;
        rest = visual.RestPose.Value;
    }

    protected override void Apply(float k)
    {
        if (!valid || !visual.Alive) return;
        visual.Apply(Vector3.Lerp(from.Position, rest.Position, k), rest.Quat, rest.Scale);
    }

    public override bool Tick(float deltaTime) => !valid || !visual.Alive || base.Tick(deltaTime);

    public override void End()
    {
        if (valid && visual.Alive) visual.Apply(rest);
        visual.RestPose = null;
    }
}

/// <summary>Sinks and shrinks along Vector3s, then destroys the card object.</summary>
public sealed class DeathAnimation : TimedAnimation
{
    readonly CardVisual visual;
    readonly Vector3 sink;
    CardPose from;

    public DeathAnimation(CardVisual visual, Vector3 sink, float duration) : base(duration)
    {
        this.visual = visual;
        this.sink = sink;
        Ease = Easing.Linear;
    }

    public override void Begin()
    {
        base.Begin();
        if (visual.Alive) from = visual.Pose;
    }

    protected override void Apply(float k)
    {
        if (!visual.Alive) return;
        visual.Apply(from.Position + sink * k, from.Quat, from.Scale * (1f - k));
    }

    public override bool Tick(float deltaTime) => !visual.Alive || base.Tick(deltaTime);

    public override void End() => visual.Dispose();
}