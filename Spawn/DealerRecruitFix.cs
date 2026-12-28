using System;
using Personnel.Model;
using UnityEngine;
using DialogueController_Dealer = Il2CppScheduleOne.Dialogue.DialogueController_Dealer;
using S1Dealer = Il2CppScheduleOne.Economy.Dealer;

namespace Personnel.Spawn
{
    /// <summary>
    /// Makes the recruit dialogue of a pack dealer fill in its fee and cut, and makes the "Deal" choice work.
    ///
    /// Vanilla <c>DialogueController_Dealer</c> only replaces &lt;SIGNING_FEE&gt; / &lt;CUT&gt;, charges the fee and
    /// recruits the dealer while <c>DialogueHandler.ActiveDialogue == _recruitConversation</c>. On a vanilla dealer that
    /// serialized field points at the same asset as <c>DealerData.RecruitDialogue</c>. A dealer built at runtime gets
    /// its controller via AddComponent, so <c>_recruitConversation</c> stays null: the placeholders are shown as typed
    /// and the Deal choice neither charges nor recruits. Dealers unlocked from the start skip that dialogue, which is
    /// why only locked ones were affected. The field is pointed at the dealer's own recruit dialogue here, and the
    /// fee and cut from the definition are written to the runtime dealer data so the dialogue shows the pack values.
    /// Needed until ifBars/S1API#448 (https://github.com/ifBars/S1API/issues/448) is merged.
    /// </summary>
    internal static class DealerRecruitFix
    {
        internal static void Apply(GameObject npcObject, NpcDef def)
        {
            if (npcObject == null || def == null)
            {
                Core.Log?.Warning("[dealer] recruit fix skipped: no NPC object or definition.");
                return;
            }
            if (def.Dealer == null && API.ResolveRole(def) != "dealer") return;

            try
            {
                var dealer = npcObject.GetComponentInChildren<S1Dealer>(true);
                if (dealer == null)
                {
                    Core.Log?.Warning($"'{def.Id}': dealer recruit fix skipped - no Dealer component on the NPC.");
                    return;
                }
                var data = dealer.DealerData;
                if (data == null)
                {
                    Core.Log?.Warning($"'{def.Id}': dealer recruit fix skipped - the dealer has no dealer data.");
                    return;
                }

                if (def.Dealer?.Cut != null) data.SalesCutPercentage = Mathf.Clamp01(def.Dealer.Cut.Value);
                if (def.Dealer?.SigningFee != null) data.SigningFee = Mathf.Clamp(def.Dealer.SigningFee.Value, 0f, 10000f);

                var controller = npcObject.GetComponentInChildren<DialogueController_Dealer>(true);
                if (controller == null)
                {
                    Core.Log?.Warning($"'{def.Id}': dealer recruit fix skipped - no dealer dialogue controller on the NPC.");
                    return;
                }
                DropEmployeeGreeting(controller, def.Id);
                if (data.RecruitDialogue == null)
                {
                    Core.Log?.Warning($"'{def.Id}': dealer has no recruit dialogue - fee placeholders will not be filled.");
                    return;
                }

                bool linked = controller._recruitConversation != null &&
                    controller._recruitConversation.Pointer == data.RecruitDialogue.Pointer;
                if (!linked) controller._recruitConversation = data.RecruitDialogue;

                Core.Log?.Msg($"[dealer] '{def.Id}' ({DooDesch.Compat.GameCompat.NpcFullName(dealer)}): signing fee {data.SigningFee:0}, cut {data.SalesCutPercentage:0.##}, " +
                    $"recruit dialogue {(linked ? "already linked" : "linked to the dealer controller")}.");
            }
            catch (Exception ex)
            {
                Core.Log?.Error($"'{def.Id}': applying the dealer fee and recruit dialogue failed ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        /// <summary>
        /// Removes the greeting a custom dealer inherits on game 0.4.8 and later. S1API builds the dealer from the
        /// game's employee prefab and keeps that prefab's active greeting override, so the dealer says "Hello boss"
        /// before he is hired, and the pack's own greeting and the hired-dealer greeting never show.
        /// Only the prefab's override is a localized text; the game and mods add theirs as plain text.
        /// Needed until ifBars/S1API#557 (https://github.com/ifBars/S1API/issues/557), item 4, is fixed.
        /// </summary>
        private static void DropEmployeeGreeting(DialogueController_Dealer controller, string id)
        {
            if (!DooDesch.Compat.GameCompat.Is048) return;
            var greetings = controller.GreetingOverrides;
            if (greetings == null)
            {
                Core.Log?.Warning($"[dealer] '{id}': no greeting list on the dialogue controller - employee greeting not checked.");
                return;
            }

            int removed = 0;
            for (int i = greetings.Count - 1; i >= 0; i--)
            {
                var greeting = greetings[i];
                if (greeting == null || !(DooDesch.Compat.GameCompat.Call(greeting, new[] { "IsLocalized" }) is true)) continue;
                greetings.RemoveAt(i);
                removed++;
            }
            Core.Log?.Msg($"[dealer] '{id}': {removed} inherited employee greeting(s) removed, {greetings.Count} greeting override(s) left.");
        }
    }
}
