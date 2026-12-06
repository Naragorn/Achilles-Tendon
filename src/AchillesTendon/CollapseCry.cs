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
    /// The AI's own Speak action cuts the cry off too ("enemyspotted" when a cut fighter spots the player,
    /// 0.04-0.17 s after the cry started, game 1.4.0). Until the cry's clip ends, the voice's reports are
    /// watched (CollapseVoiceRules.FollowUp): a line that stopped it asks for the cry once more, in the next frame.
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

        /// <summary>Gives up on a cry that never reports back.</summary>
        private const float PendingSeconds = 3f;

        private sealed class Pending
        {
            public BrainModuleSpeak Speak;
            public BrainModuleSpeak.TrySpeak Handler;
            public int CryHash;
            public int AsksLeft;
            public float Until;
            public bool AskAgain;
            public bool Done;
            public string StoppedBy;
        }

        private readonly Dictionary<Creature, Watch> watches = new Dictionary<Creature, Watch>();
        private readonly Dictionary<Creature, Pending> pending = new Dictionary<Creature, Pending>();
        private float now;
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
            now = time;
            if (pending.Count > 0)
            {
                UpdatePending(time);
            }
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
            scratch.AddRange(pending.Keys);
            foreach (var creature in scratch)
            {
                StopPending(creature);
            }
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

        private void Play(Creature creature, string via)
        {
            var speak = Speak(creature);
            if (speak == null)
            {
                ModLog.Verbose("COLLAPSE CRY | " + GameAdapters.Label(creature) + " | no voice");
                return;
            }
            var line = CollapseVoiceRules.CryFor(creature.brain.isMuffled);
            StartPending(creature, speak, line.DialogId);
            speak.Play(line.DialogId, line.AbnormalNoise, line.CheckMuffled);
            ModLog.Verbose("COLLAPSE CRY | " + GameAdapters.Label(creature) + " | dialog=" + line.DialogId + " | at the " + via);
        }

        private void StartPending(Creature creature, BrainModuleSpeak speak, string dialogId)
        {
            StopPending(creature);
            var entry = new Pending
            {
                Speak = speak,
                CryHash = UnityEngine.Animator.StringToHash(dialogId.ToLower()),
                AsksLeft = CollapseVoiceRules.AsksAgain,
                Until = now + PendingSeconds,
            };
            entry.Handler = (abnormal, dialogHash, dialog, clip, clipHash, status) =>
            {
                if (entry.Done || entry.AskAgain)
                {
                    return;
                }
                var followUp = CollapseVoiceRules.FollowUp(dialogHash == entry.CryHash, Outcome(status), entry.AsksLeft,
                    creature == null || creature.isKilled);
                if (followUp == CryFollowUp.AskAgain)
                {
                    // Not from inside the other line's report: asked in the next frame (UpdatePending).
                    entry.AskAgain = true;
                    entry.StoppedBy = dialog != null ? dialog.id : dialogHash.ToString();
                }
                else if (followUp == CryFollowUp.Playing)
                {
                    // Watched until its clip ends: a line that starts meanwhile cuts it off.
                    entry.Until = UnityEngine.Time.time + (clip != null ? clip.length : PendingSeconds);
                }
                else if (followUp == CryFollowUp.GiveUp)
                {
                    entry.Done = true;
                }
            };
            speak.OnTrySpeak += entry.Handler;
            pending[creature] = entry;
        }

        private void UpdatePending(float time)
        {
            scratch.Clear();
            scratch.AddRange(pending.Keys);
            foreach (var creature in scratch)
            {
                var entry = pending[creature];
                if (creature == null || entry.Done || time >= entry.Until)
                {
                    StopPending(creature);
                    continue;
                }
                if (!entry.AskAgain)
                {
                    continue;
                }
                entry.AskAgain = false;
                entry.AsksLeft--;
                var line = CollapseVoiceRules.CryFor(creature.brain.isMuffled);
                entry.CryHash = UnityEngine.Animator.StringToHash(line.DialogId.ToLower());
                entry.Until = time + PendingSeconds;
                entry.Speak.Play(line.DialogId, line.AbnormalNoise, line.CheckMuffled);
                ModLog.Verbose("COLLAPSE CRY | " + GameAdapters.Label(creature) + " | dialog=" + line.DialogId
                    + " | asked again, " + entry.StoppedBy + " cut it off");
            }
        }

        private void StopPending(Creature creature)
        {
            if (pending.TryGetValue(creature, out var entry))
            {
                if (entry.Speak != null)
                {
                    entry.Speak.OnTrySpeak -= entry.Handler;
                }
                pending.Remove(creature);
            }
        }

        private static VoiceOutcome Outcome(BrainModuleSpeak.VoiceStatus status)
        {
            switch (status)
            {
                case BrainModuleSpeak.VoiceStatus.Success:
                    return VoiceOutcome.Played;
                case BrainModuleSpeak.VoiceStatus.AudioDisabled:
                case BrainModuleSpeak.VoiceStatus.CantSpeak:
                case BrainModuleSpeak.VoiceStatus.DialogMissing:
                    return VoiceOutcome.Refused;
                default:
                    return VoiceOutcome.Failed;
            }
        }

        private void StartWatch(Creature creature, BrainModuleSpeak speak, float time)
        {
            if (watches.TryGetValue(creature, out var running))
            {
                if (running.Speak == speak)
                {
                    running.Until = time + WatchSeconds;
                    return;
                }
                // The game reuses creatures from its pool: a new life has a new voice module.
                StopWatch(creature);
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
