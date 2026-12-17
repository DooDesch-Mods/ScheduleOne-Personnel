using System;
using System.Collections;
using System.Collections.Generic;
using Il2CppScheduleOne.Persistence;
using MelonLoader;
using Personnel.Model;
using UnityEngine;
using NPCManager = Il2CppScheduleOne.NPCs.NPCManager;
using S1NPC = Il2CppScheduleOne.NPCs.NPC;

namespace Personnel.Spawn
{
    /// <summary>
    /// Warns about a pack connection that crosses regions. The Contacts map draws a line only between two NPCs of the
    /// same region, so such a connection stays in the game but is never drawn and the NPC can show a lock with no line.
    /// The check runs once per pair after the save is loaded and the NPC has settled, when every region is final.
    /// </summary>
    internal static class RegionLinkGuard
    {
        private const float SettleSeconds = 3f;
        private static readonly HashSet<string> Reported = new HashSet<string>();


        /// <summary>Queues the check for one spawned pack NPC.</summary>
        internal static void Watch(GameObject npc, NpcDef def)
        {
            if (npc == null || def == null) return;
            List<string> ids = def.Relationships?.Connections;
            if (ids == null || ids.Count == 0) return;
            MelonCoroutines.Start(CheckWhenSettled(npc, def, ids));
        }

        private static IEnumerator CheckWhenSettled(GameObject go, NpcDef def, List<string> ids)
        {
            float until = Time.realtimeSinceStartup + 180f;
            while (Time.realtimeSinceStartup < until && !(LoadManager.InstanceExists && LoadManager.Instance.IsGameLoaded))
                yield return new WaitForSeconds(0.5f);
            if (!(LoadManager.InstanceExists && LoadManager.Instance.IsGameLoaded))
            {
                Core.Log?.Warning($"[region-link] '{def.Id}': the save did not finish loading within 180 s - its connections were not checked.");
                yield break;
            }
            yield return new WaitForSeconds(SettleSeconds);
            if (go == null) { Core.Log?.Msg($"[region-link] '{def.Id}': gone before its connections were checked - skipped."); yield break; }
            try { Check(go, def, ids); }
            catch (Exception ex) { Core.Log?.Error($"[region-link] '{def.Id}': checking its connections failed ({ex.GetType().Name}: {ex.Message})."); }
        }

        private static void Check(GameObject go, NpcDef def, List<string> ids)
        {
            S1NPC npc = go.GetComponent<S1NPC>();
            if (npc == null) { Core.Log?.Warning($"[region-link] '{def.Id}': no NPC component - skipped."); return; }
            foreach (string raw in ids)
            {
                string id = raw?.Trim();
                if (string.IsNullOrEmpty(id)) continue;
                S1NPC other;
                try { other = NPCManager.GetNPC(id); }
                catch (Exception e) { Core.Log?.Warning($"[region-link] looking up '{id}' failed ({e.GetType().Name}: {e.Message})."); continue; }
                if (other == null || other.Region == npc.Region) continue;

                string a = npc.ID, b = other.ID;
                string key = string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;
                if (!Reported.Add(key)) continue;
                Core.Log?.Warning($"[region-link] '{a}' ({npc.Region}, pack '{def.Source}') is connected to '{b}' ({other.Region}). The Contacts map draws a line only inside one region, so this connection is not drawn. Put both NPCs in one region in the pack (spawn.region) - report it to the pack author.");
            }
        }
    }
}
