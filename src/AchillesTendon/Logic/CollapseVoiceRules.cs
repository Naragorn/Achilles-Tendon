namespace AchillesTendon.Logic
{
    /// <summary>One line of an NPC's voice, as BrainModuleSpeak.Play takes it.</summary>
    public struct VoiceLine
    {
        public string DialogId;
        public bool AbnormalNoise;
        public bool CheckMuffled;
    }

    /// <summary>When the cry is looked at (CollapseVoiceRules.CryActionFor).</summary>
    public enum CryMoment
    {
        /// <summary>The start of the cutting hit (onCreatureHit OnStart), where the cut is decided.</summary>
        CutStart,

        /// <summary>The end of a hit (onCreatureHit OnEnd), right after the game's own sound for it was asked for.</summary>
        HitEnd,

        /// <summary>A frame update (ScriptUpdate).</summary>
        Frame,
    }

    /// <summary>What happens to the cry (CollapseVoiceRules.CryActionFor).</summary>
    public enum CryAction
    {
        None,

        /// <summary>Kept for the end of the hit.</summary>
        Queue,

        /// <summary>Asked for now (BrainModuleSpeak.Play).</summary>
        Play,

        /// <summary>Forgotten: the NPC died, the game plays its own death sound.</summary>
        Drop,
    }

    /// <summary>
    /// The cry when the tendon is cut and the NPC goes down (Nadi, 2026-11-24: always the NPC's own
    /// death sound, no option; the pain scream "hit" sounded like any hit, the fall scream "falling"
    /// was too long and too loud). Picked as the game's BrainModuleSpeak.OnKillEvent picks a death
    /// sound for a cut (1.3.2): "muffleddeath" while a hand covers the mouth (played quietly and
    /// past the muffle), else "death". Every human voice in the 1.3.2 catalog has both
    /// (Voices/Voice_Human*.json, 16 voices).
    /// </summary>
    public static class CollapseVoiceRules
    {
        /// <summary>
        /// When the cry is asked for. In game 1.4.0 BrainModuleSpeak.Play loads the dialog in a coroutine before it plays,
        /// and the next Play on the same voice stops that coroutine. The game asks for its own pain sound ("hit",
        /// BrainModuleSpeak.OnDamageEvent) at the end of the cutting hit; a cry asked for at the hit's start was still
        /// loading then and never played. Asked for at the hit's end instead (Creature.Damage raises the voice's damage
        /// event, then onCreatureHit), it stops the game's sound, which is still loading itself. A queued cry whose hit
        /// end never comes is asked for in the next frame; a killed NPC gets the game's own death sound.
        /// </summary>
        public static CryAction CryActionFor(CryMoment moment, bool queued, bool killed)
        {
            if (moment == CryMoment.CutStart)
            {
                return CryAction.Queue;
            }
            if (!queued)
            {
                return CryAction.None;
            }
            return killed ? CryAction.Drop : CryAction.Play;
        }

        public const string DeathDialogId = "death";
        public const string MuffledDeathDialogId = "muffleddeath";

        public static VoiceLine CryFor(bool isMuffled)
        {
            return isMuffled
                ? new VoiceLine { DialogId = MuffledDeathDialogId, AbnormalNoise = false, CheckMuffled = false }
                : new VoiceLine { DialogId = DeathDialogId, AbnormalNoise = true, CheckMuffled = true };
        }
    }
}
