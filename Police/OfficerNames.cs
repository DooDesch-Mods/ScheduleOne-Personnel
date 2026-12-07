using System;
using System.Collections.Generic;
using System.Reflection;
using DooDesch.Compat;
using HarmonyLib;
using S1NPC = Il2CppScheduleOne.NPCs.NPC;

namespace Personnel.Police
{
    /// <summary>
    /// Names of the extra police officers on game 0.4.8. 0.4.7 read an officer's name from plain strings in its
    /// <c>BasicInfo</c>; 0.4.8 reads localized references there and copies them into the NPC's <c>FirstName</c> and
    /// <c>LastName</c> when the NPC is initialised, and shows a last name only when the localized reference exists.
    /// The names are kept here by NPC id, written into the NPC after each initialisation, and the long and two-line
    /// display names read them directly. Nothing here runs on 0.4.7.
    /// </summary>
    internal static class OfficerNames
    {
        private static readonly Dictionary<string, (string First, string Last)> ById = new Dictionary<string, (string, string)>(StringComparer.Ordinal);

        internal static void Register(string id, string first, string last) => ById[id] = (first, last);

        private static bool TryGet(S1NPC npc, out string first, out string last)
        {
            first = last = string.Empty;
            if (npc == null || ById.Count == 0) return false;
            string id = npc.ID;
            if (string.IsNullOrEmpty(id) || !ById.TryGetValue(id, out var names)) return false;
            first = names.First;
            last = names.Last;
            return true;
        }

        private static MethodBase Resolve(string method, string patch)
        {
            if (!GameCompat.Is048) return null;
            var m = GameCompat.FindMethod(typeof(S1NPC), new[] { method }, method == "ApplyNPCData" ? 1 : 0);
            if (m == null)
            {
                string line = $"Officer names: NPC.{method} not found - {patch} not applied, extra officers may show a wrong name.";
                if (Core.Log != null) Core.Log.Warning(line);
                else MelonLoader.MelonLogger.Warning("[Personnel] " + line);
            }
            return m;
        }

        /// <summary>Writes the stored name into the NPC after the game copied its localized names.</summary>
        [HarmonyPatch]
        internal static class ApplyPatch
        {
            private static MethodBase TargetMethod() => Resolve("ApplyNPCData", "name write");
            private static bool Prepare() => Resolve("ApplyNPCData", "name write") != null;

            private static void Postfix(S1NPC __instance)
            {
                try
                {
                    if (!TryGet(__instance, out string first, out string last)) return;
                    bool ok = GameCompat.Set(__instance, first, "FirstName") & GameCompat.Set(__instance, last, "LastName");
                    if (ok) Core.Log?.Msg($"Officer names: '{__instance.ID}' named '{first} {last}'.");
                    else Core.Log?.Error($"Officer names: '{__instance.ID}' could not be named.");
                }
                catch (Exception ex) { Core.Log?.Error($"Officer names: naming failed ({ex.GetType().Name}: {ex.Message})."); }
            }
        }

        [HarmonyPatch]
        internal static class LongNamePatch
        {
            private static MethodBase TargetMethod() => Resolve("GetLongDisplayName", "long name");
            private static bool Prepare() => Resolve("GetLongDisplayName", "long name") != null;

            private static bool Prefix(S1NPC __instance, ref string __result)
            {
                if (!TryGet(__instance, out string first, out string last)) return true;
                __result = last.Length > 0 ? first + " " + last : first;
                return false;
            }
        }

        [HarmonyPatch]
        internal static class TwoLineNamePatch
        {
            private static MethodBase TargetMethod() => Resolve("GetTwoLineDisplayName", "two-line name");
            private static bool Prepare() => Resolve("GetTwoLineDisplayName", "two-line name") != null;

            private static bool Prefix(S1NPC __instance, ref string __result)
            {
                if (!TryGet(__instance, out string first, out string last)) return true;
                __result = last.Length > 0 ? first + "\n" + last : first;
                return false;
            }
        }
    }
}
