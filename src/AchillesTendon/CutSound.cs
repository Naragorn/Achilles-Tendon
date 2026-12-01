using AchillesTendon.Logic;
using ThunderRoad;
using UnityEngine;

namespace AchillesTendon
{
    /// <summary>Plays the game's melee kill effect when a tendon is cut (<see cref="CutSoundRules"/>).</summary>
    internal static class CutSound
    {
        private static bool missingLogged;

        public static void Play(Creature creature)
        {
            var data = Catalog.GetData<EffectData>(CutSoundRules.EffectId, false);
            if (data == null)
            {
                if (!missingLogged)
                {
                    missingLogged = true;
                    ModLog.Warn("Cut Sound: the game's effect " + CutSoundRules.EffectId + " is missing; no sound");
                }
                return;
            }
            var effect = data.Spawn(creature.transform.position, Quaternion.identity, null, null, true, null, false, 1f, 1f);
            if (effect == null)
            {
                ModLog.Verbose("CUT SOUND | " + GameAdapters.Label(creature) + " | the effect did not spawn");
                return;
            }
            effect.Play();
            ModLog.Verbose("CUT SOUND | " + GameAdapters.Label(creature) + " | " + CutSoundRules.EffectId);
        }
    }
}
