using System;
using System.Collections;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace RumbleBibleStudy.Inscryption;

/// <summary>Plays animations one after another, in the order the game logic queued them.</summary>
public class Timeline
{
    readonly Queue<CardAnimation> queue = new();
    bool running;
    int generation;

    public bool IsBusy => running || queue.Count > 0;

    public void Enqueue(CardAnimation animation)
    {
        if (animation == null) return;
        queue.Enqueue(animation);
        if (running) return;
        running = true;
        MelonCoroutines.Start(Pump(generation));
    }

    public void EnqueueParallel(IEnumerable<CardAnimation> animations) =>
        Enqueue(new ParallelAnimation(animations));

    public void Do(Action action) => Enqueue(new ActionAnimation(action));
    public void Wait(float seconds) => Enqueue(new DelayAnimation(seconds));

    /// <summary>yield return this from the match to wait for every queued animation.</summary>
    public IEnumerator Drain()
    {
        while (IsBusy) yield return null;
    }

    /// <summary>Drops everything queued and abandons the animation in progress.</summary>
    public void Clear()
    {
        queue.Clear();
        generation++;
        running = false;
    }

    IEnumerator Pump(int gen)
    {
        while (gen == generation && queue.Count > 0)
        {
            CardAnimation animation = queue.Dequeue();
            animation.Begin();

            float dt = 0f;
            while (!animation.Tick(dt))
            {
                yield return null;
                if (gen != generation) yield break;
                dt = Time.deltaTime;
            }

            animation.End();
        }

        if (gen == generation) running = false;
    }
}