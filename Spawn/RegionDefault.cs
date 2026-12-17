using System;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.NPCs.Schedules;
using Personnel.Model;
using Personnel.Util;
using UnityEngine;
using GameMap = Il2CppScheduleOne.Map.Map;

namespace Personnel.Spawn
{
    /// <summary>
    /// Region of an NPC whose pack sets no spawn.region. Vanilla's NPC.Region field defaults to Downtown, and the free
    /// sample asks for the NPC's region to be unlocked (Customer.SampleOptionValid), so a customer who lives in
    /// Northtown would show "'Downtown' region must be unlocked" until the player reaches Downtown. The region is taken
    /// from where the NPC lives instead (<see cref="Spawn.HomePoint.FromDef"/>), else the first stay-in-building event's
    /// building on the NPC. The buildings only exist in the Main scene, so this runs per NPC instance.
    /// </summary>
    internal static class RegionDefault
    {
        /// <summary>The region at the NPC's home point, or null when the def gives no point or the map is missing.</summary>
        public static S1API.Map.Region? Resolve(GameObject npc, NpcDef def)
        {
            string source;
            Vector3? point = HomePoint(npc, def, out source);
            if (point == null)
            {
                S1API.Map.Region? linked = FromConnections(def);
                if (linked != null) return linked;
                Core.Log?.Msg($"'{def.Id}': no spawn.region, no position in spawn or schedule and no connection with a known region - the region stays at the game's default.");
                return null;
            }
            if (!Singleton<GameMap>.InstanceExists)
            {
                Core.Log?.Warning($"'{def.Id}': no spawn.region and the map is not loaded yet - the region stays at the game's default.");
                return null;
            }
            var region = (S1API.Map.Region)(int)Singleton<GameMap>.Instance.GetRegionFromPosition(point.Value);
            Core.Log?.Msg($"'{def.Id}': no spawn.region - region {region} taken from the {source} at {point.Value}.");
            return region;
        }

        /// <summary>
        /// The most common region among the NPC's connections, or null when none of them has a known region. The Contacts
        /// map only draws a line between two NPCs of the same region, so an NPC with no region of its own joins the
        /// region of the people it knows. A connection counts with its pack's spawn.region or, for a game NPC, its live
        /// region. Ties go to the lower region value so the result does not depend on list order.
        /// </summary>
        internal static S1API.Map.Region? FromConnections(NpcDef def)
        {
            var ids = def?.Relationships?.Connections;
            if (ids == null || ids.Count == 0) return null;
            var counts = new System.Collections.Generic.Dictionary<S1API.Map.Region, int>();
            foreach (string raw in ids)
            {
                S1API.Map.Region? r = RegionOf(raw?.Trim());
                if (r == null) continue;
                counts[r.Value] = counts.TryGetValue(r.Value, out int n) ? n + 1 : 1;
            }
            if (counts.Count == 0) return null;
            S1API.Map.Region best = default;
            int bestCount = 0;
            foreach (var kv in counts)
            {
                if (kv.Value > bestCount || (kv.Value == bestCount && (int)kv.Key < (int)best)) { best = kv.Key; bestCount = kv.Value; }
            }
            Core.Log?.Msg($"'{def.Id}': no spawn.region and no position - region {best} taken from {bestCount} of its {ids.Count} connection(s).");
            return best;
        }

        /// <summary>The region of a connection id: a pack NPC with a spawn.region, else the live game NPC, else null.</summary>
        internal static S1API.Map.Region? RegionOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (Registration.NpcRegistry.TryGet(id, out NpcDef other))
            {
                if (!string.IsNullOrWhiteSpace(other.Spawn?.Region) && Parse.TryParseEnum(other.Spawn.Region, out S1API.Map.Region r)) return r;
                return null;
            }
            try
            {
                var npc = Il2CppScheduleOne.NPCs.NPCManager.GetNPC(id);
                return npc == null ? (S1API.Map.Region?)null : (S1API.Map.Region)(int)npc.Region;
            }
            catch (Exception e)
            {
                Core.Log?.Warning($"looking up the region of '{id}' failed ({e.GetType().Name}: {e.Message}).");
                return null;
            }
        }

        private static Vector3? HomePoint(GameObject npc, NpcDef def, out string source)
        {
            if (Spawn.HomePoint.FromDef(def, out source) is Vector3 home) return home;
            foreach (NPCEvent_StayInBuilding stay in npc.GetComponentsInChildren<NPCEvent_StayInBuilding>(true))
            {
                if (stay == null || !stay.gameObject.activeSelf || stay.Building == null) continue;
                source = $"building '{BuildingNames.Of(stay.Building)}'";
                return stay.Building.transform.position;
            }
            source = null;
            return null;
        }
    }
}
