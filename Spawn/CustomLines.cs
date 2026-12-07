using System.Collections;
using System.Runtime.CompilerServices;
using DooDesch.Compat;
using MelonLoader;
using Personnel.Model;
using UnityEngine;

namespace Personnel.Spawn
{
    /// <summary>
    /// Puts an NPC's own lines in front of the vanilla ones. Game 0.4.7 keeps lines in dialogue databases and modules
    /// (<see cref="LegacyCustomLines"/>); game 0.4.8 removed them and reads lines by key from a per-NPC collection
    /// (<see cref="CustomLines048"/>). One dll serves both, so the version decides which path is loaded.
    /// </summary>
    internal static class CustomLines
    {
        internal static void Apply(GameObject npc, NpcDef def)
        {
            if (def?.Lines == null || def.Lines.Entries.Count == 0) return;
            MelonCoroutines.Start(GameCompat.Is048 ? StartKeyed(npc, def) : StartLegacy(npc, def));
        }

        // Each path sits in its own non-inlined method: the runtime resolves the dialogue types of a path only when
        // the method naming them is first compiled, so the path of the other game version is never loaded.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IEnumerator StartLegacy(GameObject npc, NpcDef def) => LegacyCustomLines.ApplyWhenReady(npc, def);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IEnumerator StartKeyed(GameObject npc, NpcDef def) => CustomLines048.ApplyWhenReady(npc, def);
    }
}
