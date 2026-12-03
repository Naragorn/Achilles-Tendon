using System;
using AchillesTendon.Logic;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace AchillesTendon
{
    /// <summary>
    /// Runs one callback per frame after all Update work (every ThunderScript's ScriptUpdate, coroutines) and right before
    /// the animators evaluate their state machines: a system of Unity's player loop placed just before
    /// PreLateUpdate.DirectorUpdateAnimationBegin (docs.unity.com, Profiler markers reference: "In this stage, every
    /// Animator that's active and enabled is processed"; crawlers' animators run in Normal update mode, logged at the cut).
    /// Why: DMCS starts its cower in its ScriptUpdate, after Achilles' (run 20261203-155031), so a guard in Achilles'
    /// ScriptUpdate saw it only after the animator had played it. Taken out again on ScriptDisable and ScriptUnload, so the
    /// player loop is left as it was found.
    /// </summary>
    internal static class PreAnimatorHook
    {
        // Names our system in the player loop (and in the profiler).
        private struct AchillesCrawlerReactionGuard
        {
        }

        private static Action callback;

        /// <summary>The system sits in the player loop.</summary>
        public static bool Installed { get; private set; }

        /// <summary>Time.frameCount of its last run; -1 before the first.</summary>
        public static int LastFrame { get; private set; } = -1;

        /// <summary>Puts the system in (again, never twice). False when the player loop has no animator system to put it before.</summary>
        public static bool Install(Action onBeforeAnimators)
        {
            callback = onBeforeAnimators;
            LastFrame = -1;
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            Installed = Edit(ref loop, install: true);
            if (Installed)
            {
                PlayerLoop.SetPlayerLoop(loop);
            }
            return Installed;
        }

        /// <summary>Takes the system out; the rest of the player loop stays as it is.</summary>
        public static void Remove()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            if (Edit(ref loop, install: false))
            {
                PlayerLoop.SetPlayerLoop(loop);
            }
            Installed = false;
            callback = null;
        }

        private static bool Edit(ref PlayerLoopSystem loop, bool install)
        {
            var phases = loop.subSystemList;
            if (phases == null)
            {
                return false;
            }
            for (var i = 0; i < phases.Length; i++)
            {
                if (phases[i].type != typeof(PreLateUpdate))
                {
                    continue;
                }
                var ours = new PlayerLoopSystem { type = typeof(AchillesCrawlerReactionGuard), updateDelegate = Run };
                var systems = install
                    ? LoopInsert.Before(phases[i].subSystemList, IsAnimators, IsOurs, ours)
                    : LoopInsert.Without(phases[i].subSystemList, IsOurs);
                if (systems == null)
                {
                    return false;
                }
                phases[i].subSystemList = systems.ToArray();
                return true;
            }
            return false;
        }

        private static bool IsAnimators(PlayerLoopSystem system) => system.type == typeof(PreLateUpdate.DirectorUpdateAnimationBegin);

        private static bool IsOurs(PlayerLoopSystem system) => system.type == typeof(AchillesCrawlerReactionGuard);

        private static void Run()
        {
            LastFrame = Time.frameCount;
            callback?.Invoke();
        }
    }
}
