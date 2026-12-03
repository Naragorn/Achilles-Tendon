using System.Collections.Generic;
using AchillesTendon.Logic;
using ThunderRoad;

namespace AchillesTendon
{
    /// <summary>
    /// The NPC cries out with its own death sound when its tendon is cut and it goes down
    /// (Nadi, 2026-11-24: always, no option; the dialog is picked in CollapseVoiceRules).
    ///
    /// Decided at the cutting hit's start (Queue), asked for at that hit's end (OnHitEnd,
    /// CollapseVoiceRules.CryActionFor): in game 1.4.0 BrainModuleSpeak.Play loads the dialog in a
    /// coroutine first, and the game's own pain sound for that hit ("hit", BrainModuleSpeak
    /// .OnDamageEvent at the hit's end) stopped a cry asked for at the start. Once the cry plays,
    /// the game skips its pain sounds for later hits while the voice is playing; the first
    /// ground-fight scream waits one Scream Interval (GroundFightController.Start).
    ///
    /// With Debug Logging on, every line the voice tries to play in the next few seconds is logged
    /// (VOICE lines, from BrainModuleSpeak.OnTrySpeak), so a log shows what was heard after the cut.
    /// </summary>
    internal sealed class CollapseCry
    {
        private const float WatchSeconds = 4f;

        private sealed class Watch
        {
            public BrainModuleSpeak Speak;
            public BrainModuleSpeak.TrySpeak Handler;
            public float Until;
        }

        private readonly Dictionary<Creature, Watch> watches = new Dictionary<Creature, Watch>();
        private readonly HashSet<Creature> queued = new HashSet<Creature>();
        private readonly List<Creature> scratch = new List<Creature>();

        /// <summary>At the cutting hit's start: the cry waits for the end of that hit.</summary>
        public void Queue(Creature creature, float time)
        {
            if (CollapseVoiceRules.CryActionFor(CryMoment.CutStart, queued.Contains(creature), creature.isKilled) != CryAction.Queue)
            {
                return;
            }
            queued.Add(creature);
            var speak = Speak(creature);
            if (speak != null && ModOptions.DebugLogging)
            {
                // From the cut on, so the log also shows what the game asks for in that hit.
                StartWatch(creature, speak, time);
            }
        }

        /// <summary>At the end of any hit (onCreatureHit OnEnd): a queued cry is asked for now.</summary>
        public void OnHitEnd(Creature creature)
        {
            Act(creature, CryMoment.HitEnd, "hit end");
        }

        public void Update(float time)
        {
            if (queued.Count > 0)
            {
                scratch.Clear();
                scratch.AddRange(queued);
                foreach (var creature in scratch)
                {
                    Act(creature, CryMoment.Frame, "frame, the hit's end did not come");
                }
            }
            if (watches.Count == 0)
            {
                return;
            }
            scratch.Clear();
            foreach (var pair in watches)
            {
                if (pair.Key == null || time >= pair.Value.Until)
                {
                    scratch.Add(pair.Key);
                }
            }
            foreach (var creature in scratch)
            {
                StopWatch(creature);
            }
        }

        public void Clear()
        {
            queued.Clear();
            scratch.Clear();
            scratch.AddRange(watches.Keys);
            foreach (var creature in scratch)
            {
                StopWatch(creature);
            }
            watches.Clear();
        }

        private void Act(Creature creature, CryMoment moment, string via)
        {
            if (creature == null)
            {
                // Destroyed while its cry waited.
                queued.Remove(creature);
                return;
            }
            var action = CollapseVoiceRules.CryActionFor(moment, queued.Contains(creature), creature.isKilled);
            if (action == CryAction.None)
            {
                return;
            }
            queued.Remove(creature);
            if (action == CryAction.Drop)
            {
                ModLog.Verbose("COLLAPSE CRY | " + GameAdapters.Label(creature) + " | dropped, killed (the game's own death sound plays)");
                return;
            }
            Play(creature, via);
        }

        private static BrainModuleSpeak Speak(Creature creature)
        {
            return creature.brain != null && creature.brain.instance != null
                ? creature.brain.instance.GetModule<BrainModuleSpeak>(autoAddModuleIfMissing: false)
                : null;
        }

        private static void Play(Creature creature, string via)
        {
            var speak = Speak(creature);
            if (speak == null)
            {
                ModLog.Verbose("COLLAPSE CRY | " + GameAdapters.Label(creature) + " | no voice");
                return;
            }
            var line = CollapseVoiceRules.CryFor(creature.brain.isMuffled);
            speak.Play(line.DialogId, line.AbnormalNoise, line.CheckMuffled);
            ModLog.Verbose("COLLAPSE CRY | " + GameAdapters.Label(creature) + " | dialog=" + line.DialogId + " | at the " + via);
        }

        private void StartWatch(Creature creature, BrainModuleSpeak speak, float time)
        {
            if (watches.TryGetValue(creature, out var running))
            {
                running.Until = time + WatchSeconds;
                return;
            }
            var label = GameAdapters.Label(creature);
            BrainModuleSpeak.TrySpeak handler = (abnormal, dialogHash, dialog, clip, clipHash, status) =>
                ModLog.Verbose("VOICE | " + label + " | dialog=" + (dialog != null ? dialog.id : dialogHash.ToString())
                    + " | " + status + " | clip=" + (clip != null ? clip.name + " (" + clip.length.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s)" : "-"));
            speak.OnTrySpeak += handler;
            watches[creature] = new Watch { Speak = speak, Handler = handler, Until = time + WatchSeconds };
        }

        private void StopWatch(Creature creature)
        {
            if (watches.TryGetValue(creature, out var watch))
            {
                if (watch.Speak != null)
                {
                    watch.Speak.OnTrySpeak -= watch.Handler;
                }
                watches.Remove(creature);
            }
        }
    }
}
