using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppScheduleOne.Messaging;
using S1NPC = Il2CppScheduleOne.NPCs.NPC;

namespace Personnel.Spawn
{
    /// <summary>
    /// Keeps a custom NPC's contact name alive in its text conversation.
    /// S1API's <c>NPC.RefreshMessagingIcons</c> writes the conversation's contact (<c>MSGConversation._sender</c>, a
    /// struct with the name, NPC id and icon) through Il2CppInterop's generated setter, a raw memory copy without the
    /// garbage collector's write barrier. While an incremental collection is running, the new name string can be
    /// freed although the conversation still points at it; its memory is reused, and the game dies natively in
    /// coreclr when the Messages app reads the name (first text, opening the chat).
    /// After S1API's write, this postfix stores the same contact again through IL2CPP's own <c>FieldInfo.SetValue</c>,
    /// which runs the write barrier for the struct's references.
    /// Belongs in S1API: https://github.com/ifBars/S1API/issues/427 (fixed by PR #428). The patch switches itself off
    /// when the loaded S1API has that fix; remove it once an S1API release carries it.
    /// </summary>
    [HarmonyPatch(typeof(S1API.Entities.NPC), nameof(S1API.Entities.NPC.RefreshMessagingIcons))]
    internal static class ConversationSenderBarrier
    {
        private static Il2CppSystem.Reflection.FieldInfo _senderField;
        private static bool _preparedLogged, _fieldMissingLogged, _noConversationLogged;
        private static readonly HashSet<string> _logged = new HashSet<string>(StringComparer.Ordinal);

        private static bool Prepare()
        {
            // S1API's fix adds TrySetConversationSender and writes the contact with the barrier itself.
            bool fixedInS1Api = AccessTools.Method(typeof(S1API.Entities.NPC), "TrySetConversationSender") != null;
            if (!_preparedLogged)
            {
                _preparedLogged = true;
                string line = fixedInS1Api
                    ? "Conversation sender barrier: the loaded S1API writes contacts with the write barrier; patch not applied."
                    : "Conversation sender barrier: patching S1API NPC.RefreshMessagingIcons (S1API#427).";
                // MelonLoader's own PatchAll runs before OnInitializeMelon has set Core.Log.
                if (Core.Log != null) Core.Log.Msg(line);
                else MelonLoader.MelonLogger.Msg("[Personnel] " + line);
            }
            return !fixedInS1Api;
        }

        private static void Postfix(S1API.Entities.NPC __instance, S1NPC ___S1NPC)
        {
            string npcId = SafeId(__instance);
            MSGConversation convo;
            try { convo = ___S1NPC?.MSGConversation; }
            catch (Exception e)
            {
                Core.Log?.Warning($"Conversation sender barrier: conversation of '{npcId}' unreadable ({e.GetType().Name}: {e.Message}).");
                return;
            }
            if (convo == null)
            {
                // S1API returned before writing anything; there is no contact to protect.
                if (!_noConversationLogged)
                {
                    _noConversationLogged = true;
                    Core.Log?.Msg($"Conversation sender barrier: '{npcId}' has no conversation yet; nothing to store again.");
                }
                return;
            }

            try
            {
                _senderField ??= Il2CppType.Of<MSGConversation>().GetField("_sender",
                    Il2CppSystem.Reflection.BindingFlags.Instance |
                    Il2CppSystem.Reflection.BindingFlags.NonPublic |
                    Il2CppSystem.Reflection.BindingFlags.Public);
                if (_senderField == null)
                {
                    if (!_fieldMissingLogged)
                    {
                        _fieldMissingLogged = true;
                        Core.Log?.Error("Conversation sender barrier: MSGConversation._sender not found; custom contact names stay unprotected.");
                    }
                    return;
                }

                // The getter boxes a copy of the struct S1API just wrote; SetValue copies it back with the barrier.
                MessageContactInfo sender = convo._sender;
                _senderField.SetValue(convo, sender);
                if (_logged.Add(npcId))
                    Core.Log?.Msg($"Conversation sender barrier: contact of '{npcId}' stored with the write barrier.");
            }
            catch (Exception e)
            {
                Core.Log?.Error($"Conversation sender barrier: storing the contact of '{npcId}' failed: {e.GetType().Name}: {e.Message}");
            }
        }

        private static string SafeId(S1API.Entities.NPC npc)
        {
            try { return npc?.ID ?? "?"; }
            catch (Exception e) { return "? (" + e.GetType().Name + ")"; }
        }
    }
}
