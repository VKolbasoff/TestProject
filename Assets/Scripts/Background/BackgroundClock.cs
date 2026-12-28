using UnityEngine;

namespace AstraBricks
{
    /// <summary>
    /// Travel phase shared by the background layers. It lives in a static instead of the layer component,
    /// so the picture keeps drifting across scene reloads (next level, restart) and does not depend on
    /// when the level has started. Both phases are wrapped into 0..1 texture repeats.
    /// </summary>
    public static class BackgroundClock
    {
        static Vector2 farPhase;
        static Vector2 nearPhase;
        static Vector2 near2Phase;
        static Vector2 near3Phase;

        /// <summary>Play mode runs with domain reload disabled: statics are reset so every run starts the picture from the same place.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            farPhase = Vector2.zero;
            nearPhase = Vector2.zero;
            near2Phase = Vector2.zero;
            near3Phase = Vector2.zero;
        }

        /// <summary>Current travel of the layer in texture repeats, 0..1.</summary>
        public static Vector2 Read(BackgroundSlot slot)
        {
            if (slot == BackgroundSlot.Near) return nearPhase;
            if (slot == BackgroundSlot.Near2) return near2Phase;
            if (slot == BackgroundSlot.Near3) return near3Phase;
            return farPhase;
        }

        /// <summary>Adds one step of travel to the layer, wrapped into 0..1.</summary>
        public static void Advance(BackgroundSlot slot, Vector2 step)
        {
            if (slot == BackgroundSlot.Near)
                nearPhase = Wrap(nearPhase + step);
            else if (slot == BackgroundSlot.Near2)
                near2Phase = Wrap(near2Phase + step);
            else if (slot == BackgroundSlot.Near3)
                near3Phase = Wrap(near3Phase + step);
            else
                farPhase = Wrap(farPhase + step);
        }

        static Vector2 Wrap(Vector2 phase)
        {
            return new Vector2(Mathf.Repeat(phase.x, 1f), Mathf.Repeat(phase.y, 1f));
        }
    }
}
