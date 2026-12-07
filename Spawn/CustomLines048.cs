using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using DooDesch.Compat;
using DooDesch.Localization;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Personnel.Model;
using UnityEngine;
using S1DialogueHandler = Il2CppScheduleOne.Dialogue.DialogueHandler;
using NativeLines = Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Collections.Generic.List<string>>;

namespace Personnel.Spawn
{
    /// <summary>
    /// Game 0.4.8 path of <see cref="CustomLines"/>. The game has no dialogue databases any more: a handler reads
    /// every line by key (<c>Customer/deal_request</c>) from its runtime collection, a map from the lowercased key to
    /// the variants. The own lines are written into that map of the NPC's own handler, so no other NPC sees them.
    /// <c>DialogueHandler.Initialize</c> builds a new collection each time the NPC is initialised, which drops the
    /// lines; <see cref="InitializeReapply"/> writes them again. The 0.4.8-only members are reached through
    /// <see cref="GameCompat"/>, because the dll is compiled against the 0.4.7 references.
    /// A pack names a line by its 0.4.7 module and key; <see cref="MapKey"/> turns that into the 0.4.8 key.
    /// </summary>
    internal static class CustomLines048
    {
        // Handler pointer -> the lines this mod owns for it (lowercased 0.4.8 key -> variants).
        private static readonly Dictionary<IntPtr, Dictionary<string, string[]>> Lines = new Dictionary<IntPtr, Dictionary<string, string[]>>();

        // Handler pointer -> pointer of the collection the lines were last written into.
        private static readonly Dictionary<IntPtr, IntPtr> AppliedTo = new Dictionary<IntPtr, IntPtr>();

        private static readonly HashSet<string> WarnedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 0.4.7 "module/key" (lowercase) -> 0.4.8 key. Keys not listed keep their name under the 0.4.8 prefix of the
        // module (see MapKey).
        private static readonly Dictionary<string, string> KeyMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["customer/contract_request"] = "Customer/deal_request",
            ["customer/contract_accepted"] = "Customer/deal_confirm",
            ["customer/offer_expired"] = "Customer/deal_request_expired",
            ["customer/counteroffer_accepted"] = "Customer/deal_counteroffer_accepted",
            ["customer/counteroffer_rejected"] = "Customer/deal_counteroffer_reject",
            ["customer/late_deal"] = "Customer/awaiting_deal_impatient",
            ["customer/customer_rejected_deal"] = "Customer/deal_rejected",
            ["customer/post_deal_recommend"] = "Customer/post_deal_recommend_supplier",
            ["customer/sample_insufficient"] = "Customer/sample_unsuccessful",
            ["customer/sample_sufficient"] = "Customer/sample_success",
            ["customer/sample_offer_rejected_police"] = "Customer/sample_rejected_call_police",
            ["customer/request_product_after_follow"] = "Customer/request_product_followup",
            ["dealer/dealer_rob_defended"] = "Dealer/fully_defended_against_robbery",
            ["dealer/dealer_rob_partially_defended"] = "Dealer/partially_defended_against_robbery",
            ["dealer/dealer_rob_loss"] = "Dealer/failed_to_defend_against_robbery",
            ["supplier/deaddrop_requested"] = "Supplier/dead_drop_requested",
            ["supplier/deaddrop_ready"] = "Supplier/dead_drop_ready",
            ["supplier/supplier_request_repayment"] = "Supplier/request_repayment",
            ["generic/supplier_unlocked"] = "Supplier/unlocked",
            ["generic/supplier_meetings_unlocked"] = "Supplier/meetings_unlocked",
            ["generic/supplier_deliveries_unlocked"] = "Supplier/deliveries_unlocked",
            ["generic/supplier_meeting_greeting"] = "Supplier/meeting_greeting",
            ["generic/supplier_meet_confirm"] = "Supplier/agree_to_meeting",
        };

        // 0.4.7 lines the 0.4.8 game no longer has a key for. They are still stored under their own name, but
        // nothing reads them.
        private static readonly HashSet<string> NoCounterpart = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "customer/contract_rejected", "customer/offer_reject", "customer/sample_offer_rejected",
            "customer/request_product_rejected", "customer/sample_consume_wait",
        };

        // 0.4.7 placeholder -> 0.4.8 placeholder name. 0.4.7 wrote <NAME>, 0.4.8 writes {Name}.
        private static readonly Dictionary<string, string> Placeholders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["NAME"] = "Name", ["PRICE"] = "Price", ["TIME"] = "Time", ["DEBT"] = "Amount", ["AMOUNT"] = "Amount",
            ["LOCATION"] = "LocationDescription", ["WINDOW_START"] = "StartTime", ["WINDOW_END"] = "EndTime",
        };

        private static readonly Regex LegacyPlaceholder = new Regex("<([A-Z_]+)>", RegexOptions.Compiled);

        // The dialogue handler builds its collection in NPC initialisation, which can run after OnCreated. Wait for
        // it, write the lines, then look again once later in case the game initialised the NPC again.
        internal static IEnumerator ApplyWhenReady(GameObject npc, NpcDef def)
        {
            float until = Time.realtimeSinceStartup + 30f;
            S1DialogueHandler handler = null;
            while (Time.realtimeSinceStartup < until)
            {
                if (npc == null) { Core.Log?.Warning($"'{def.Id}': NPC object gone before its own lines were set."); yield break; }
                handler = npc.GetComponentInChildren<S1DialogueHandler>(true);
                if (handler != null && GetCollection(handler) != null) break;
                handler = null;
                yield return new WaitForSeconds(0.5f);
            }
            if (handler == null) { Core.Log?.Error($"'{def.Id}': no initialised dialogue handler after 30 s - own lines not set."); yield break; }
            Install(handler, def);

            yield return new WaitForSeconds(10f);
            if (handler != null && !StillApplied(handler))
            {
                Core.Log?.Msg($"'{def.Id}': the game rebuilt the dialogue lines - own lines set again.");
                WriteAll(handler, def.Id);
            }
        }

        private static void Install(S1DialogueHandler handler, NpcDef def)
        {
            var own = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var e in def.Lines.Entries)
            {
                string key = MapKey(e.Module, e.Key);
                string legacy = e.Module + "/" + e.Key;
                if (NoCounterpart.Contains(legacy))
                    Core.Log?.Warning($"'{def.Id}': line '{legacy}' has no key in game 0.4.8 - the game does not read it.");

                var texts = new List<string>();
                foreach (var variant in e.Variants)
                {
                    // A 0.4.7 variant could be several messages in a row; a 0.4.8 variant is one text.
                    // A line a mod registered through the API is worded by that mod's own translations; pack lines stay as written.
                    string text = ConvertPlaceholders(key, string.Join(" ", variant.ConvertAll(m => def.Owner != null ? L10n.TFor(def.Owner, m) : m)));
                    if (!string.IsNullOrWhiteSpace(text)) texts.Add(text);
                    if (variant.Count > 1 && WarnedKeys.Add(def.Id + "|" + key))
                        Core.Log?.Warning($"'{def.Id}': line '{legacy}' has variants with several messages - game 0.4.8 sends one text per variant, so each is joined with a space.");
                }
                if (texts.Count > 0) own[key.ToLowerInvariant()] = texts.ToArray();
            }

            if (own.Count == 0) { Core.Log?.Warning($"'{def.Id}': no usable own lines - the vanilla lines stay."); return; }
            Lines[handler.Pointer] = own;
            WriteAll(handler, def.Id);
        }

        /// <summary>0.4.8 dialogue key of a 0.4.7 module and key.</summary>
        internal static string MapKey(string module, string key)
        {
            if (KeyMap.TryGetValue(module + "/" + key, out string mapped)) return mapped;
            if (module.Equals("Generic", StringComparison.OrdinalIgnoreCase)) return key;
            if (module.Equals("Greetings", StringComparison.OrdinalIgnoreCase)) return "Greeting/" + key;
            if (module.Equals("Reactions", StringComparison.OrdinalIgnoreCase)) return "Reaction/" + key;
            return module + "/" + key;
        }

        private static string ConvertPlaceholders(string key048, string text)
        {
            if (text.IndexOf('<') < 0) return text;
            return LegacyPlaceholder.Replace(text, m =>
            {
                string name = m.Groups[1].Value;
                if (name == "PRODUCT") return key048.Equals("Customer/deal_request", StringComparison.OrdinalIgnoreCase) ? "{Item}" : "{Product}";
                return Placeholders.TryGetValue(name, out string p) ? "{" + p + "}" : m.Value;
            });
        }

        private static object GetCollection(object handler) => GameCompat.Get<object>(handler, "_runtimeDialogueCollection");

        private static bool StillApplied(S1DialogueHandler handler)
        {
            object collection = GetCollection(handler);
            return collection is Il2CppObjectBase c && AppliedTo.TryGetValue(handler.Pointer, out IntPtr applied) && applied == c.Pointer;
        }

        // Writes every own line of the handler into its current collection and remembers which collection that was.
        private static void WriteAll(object handlerObject, string id)
        {
            var handler = (Il2CppObjectBase)handlerObject;
            if (!Lines.TryGetValue(handler.Pointer, out var own)) return;
            object collection = GetCollection(handlerObject);
            if (!(collection is Il2CppObjectBase c)) { Core.Log?.Warning($"'{id}': dialogue handler has no line collection yet - own lines not written."); return; }
            if (!(GameCompat.Get<object>(collection, "_dialogueLines") is NativeLines map))
            {
                Core.Log?.Error($"'{id}': the dialogue line map of game 0.4.8 could not be read - own lines not set.");
                return;
            }

            try
            {
                foreach (var kv in own)
                {
                    var list = new Il2CppSystem.Collections.Generic.List<string>();
                    foreach (string line in kv.Value) list.Add(line);
                    map[kv.Key] = list;
                }
                AppliedTo[handler.Pointer] = c.Pointer;
                Core.Log?.Msg($"'{id}': own lines set ({own.Count} key(s)).");
            }
            catch (Exception ex)
            {
                Core.Log?.Error($"'{id}': own lines could not be written ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        /// <summary>
        /// DialogueHandler.Initialize replaces the line collection. Writes the own lines of that handler again.
        /// The target does not exist on 0.4.7, where the patch stays off.
        /// </summary>
        [HarmonyPatch]
        internal static class InitializeReapply
        {
            private static MethodBase TargetMethod() => GameCompat.FindMethod(typeof(S1DialogueHandler), new[] { "Initialize" }, 1, BindingFlags.Instance | BindingFlags.Public);

            private static bool Prepare()
            {
                if (!GameCompat.Is048) return false;
                if (TargetMethod() != null) return true;
                string line = "Dialogue lines: DialogueHandler.Initialize not found - own lines are not restored after the game rebuilds them.";
                if (Core.Log != null) Core.Log.Warning(line);
                else MelonLoader.MelonLogger.Warning("[Personnel] " + line);
                return false;
            }

            private static void Postfix(object __instance)
            {
                if (Lines.Count == 0) return;
                try { WriteAll(__instance, "dialogue handler"); }
                catch (Exception ex) { Core.Log?.Error($"Dialogue lines: writing own lines after Initialize failed ({ex.GetType().Name}: {ex.Message})."); }
            }
        }
    }
}
