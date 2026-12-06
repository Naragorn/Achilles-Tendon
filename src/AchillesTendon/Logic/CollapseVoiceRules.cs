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

    /// <summary>How a line the voice tried to play ended (BrainModuleSpeak.OnTrySpeak's VoiceStatus, sorted).</summary>
    public enum VoiceOutcome
    {
        /// <summary>Success: the clip started.</summary>
        Played,
        /// <summary>AudioDisabled, CantSpeak, DialogMissing: Play returned before it stopped the line that was loading.</summary>
        Refused,
        /// <summary>AudioContainerMissing, AudioClipMissing, NoAudioSource: Play had already stopped the loading line.</summary>
        Failed,
    }

    /// <summary>What a pending cry does when the voice reports a line (CollapseVoiceRules.FollowUp).</summary>
    public enum CryFollowUp
    {
        /// <summary>Keep waiting for the cry.</summary>
        Wait,
        /// <summary>The cry started: keep watching until its clip ends.</summary>
        Playing,
        /// <summary>Another line stopped the cry, loading or playing: ask for it again.</summary>
        AskAgain,
        /// <summary>Stop waiting without asking again.</summary>
        GiveUp,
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

        /// <summary>How often a stopped cry is asked for again.</summary>
        public const int AsksAgain = 1;

        /// <summary>
        /// A cry was asked for and is loading or playing; the voice reports a line. In game 1.4.0 the AI's Speak action
        /// (ThunderRoad.AI.Action.Speak, "enemyspotted" when a cut fighter spots the player) calls BrainModuleSpeak.Play
        /// on the same voice 0.04-0.17 s after the cry started; Play stops the cry's coroutine and the new line releases
        /// the cry's audio source when it starts. Any other line that got past Play's early checks has stopped the cry,
        /// so the cry is asked for again, once. A killed NPC gets the game's own death sound instead.
        /// </summary>
        public static CryFollowUp FollowUp(bool isCry, VoiceOutcome outcome, int asksLeft, bool killed)
        {
            if (isCry)
            {
                return outcome == VoiceOutcome.Played ? CryFollowUp.Playing : CryFollowUp.GiveUp;
            }
            if (outcome == VoiceOutcome.Refused)
            {
                return CryFollowUp.Wait;
            }
            return asksLeft > 0 && !killed ? CryFollowUp.AskAgain : CryFollowUp.GiveUp;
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
