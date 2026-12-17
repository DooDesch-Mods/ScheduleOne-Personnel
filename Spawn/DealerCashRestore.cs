using System;
using System.Collections;
using HarmonyLib;
using MelonLoader;
using Personnel.Registration;
using UnityEngine;
using S1Dealer = Il2CppScheduleOne.Economy.Dealer;

namespace Personnel.Spawn
{
    /// <summary>
    /// Keeps the saved cash of a pack dealer across a reload (Personify#101).
    /// S1API restores dealer cash in its <c>Dealer.Load</c> prefix through <c>Dealer.SetCash</c>, a server RPC without
    /// RunLocally. A pack dealer is loaded before its NetworkObject is spawned, so FishNet drops that call with only the
    /// warning "Cannot complete action because client is not active" and the dealer starts the session with 0.
    /// For a pack dealer that is not client-initialized yet, this prefix writes the value locally through the RPC body
    /// and sends it again once the dealer is client-initialized (SetCash is dropped before that), unless the dealer holds cash by then.
    /// Belongs in S1API: https://github.com/ifBars/S1API/pull/459 (issue https://github.com/ifBars/S1API/issues/458).
    /// The patch switches itself off when the loaded S1API has that fix; remove it once an S1API release carries it.
    /// </summary>
    [HarmonyPatch(typeof(S1Dealer), nameof(S1Dealer.SetCash))]
    internal static class DealerCashRestore
    {
        private const float EmptyCash = 0.01f;
        private const float SpawnWaitSeconds = 60f;

        /// <summary>Debug switch for reproducing the S1API bug; the patch itself stays installed.</summary>
        internal static bool Enabled = true;

        private static bool _preparedLogged;

        private static bool Prepare()
        {
            // S1API's fix adds this policy type and restores the cash itself without a dropped RPC.
            // The lookup must stay silent: Harmony's AccessTools.TypeByName logs a warning for a missing type,
            // and mod health checks report that warning as a broken mod.
            bool fixedInS1Api;
            try
            {
                fixedInS1Api = typeof(S1API.Entities.NPC).Assembly
                    .GetType("S1API.Internal.Entities.DealerCashRestorePolicy", false) != null;
            }
            catch (Exception e)
            {
                MelonLogger.Warning($"[Personnel] Dealer cash restore: S1API probe failed ({e.GetType().Name}: {e.Message}); assuming no S1API fix.");
                fixedInS1Api = false;
            }
            if (!_preparedLogged)
            {
                _preparedLogged = true;
                string line = fixedInS1Api
                    ? "Dealer cash restore: the loaded S1API restores dealer cash before spawn itself; patch not applied."
                    : "Dealer cash restore: patching Dealer.SetCash for pack dealers loaded before spawn (Personify#101).";
                // MelonLoader's own PatchAll runs before OnInitializeMelon has set Core.Log.
                if (Core.Log != null) Core.Log.Msg(line);
                else MelonLogger.Msg("[Personnel] " + line);
            }
            return !fixedInS1Api;
        }

        private static bool Prefix(S1Dealer __instance, float cash)
        {
            if (__instance == null) return true;
            string id;
            bool initialized;
            try
            {
                initialized = __instance.IsClientInitialized;
                id = __instance.ID;
            }
            catch (Exception e)
            {
                Core.Log?.Warning($"Dealer cash restore: dealer state unreadable ({e.GetType().Name}: {e.Message}); SetCash runs unchanged.");
                return true;
            }
            // A spawned dealer sends the RPC normally; vanilla and other mods' dealers are not ours to change.
            if (initialized || !NpcRegistry.TryGet(id, out _)) return true;
            if (!Enabled)
            {
                Core.Log?.Warning($"Dealer cash restore: '{id}' SetCash({cash:0.##}) before spawn passed through (debug switch off).");
                return true;
            }

            try
            {
                __instance.RpcLogic___SetCash_431000436(cash);
            }
            catch (Exception e)
            {
                // The RPC body sets the synced value first, then refreshes the collect-cash dialogue, which throws
                // before spawn. The send after spawn refreshes the dialogue.
                float current = SafeCash(__instance);
                if (Math.Abs(current - cash) < EmptyCash)
                    Core.Log?.Msg($"Dealer cash restore: '{id}' cash {cash:0.##} written before spawn; the dialogue refresh threw ({e.GetType().Name}) and runs after spawn.");
                else
                    Core.Log?.Warning($"Dealer cash restore: writing cash {cash:0.##} for '{id}' before spawn failed ({e.GetType().Name}: {e.Message}); cash is {current:0.##} until the send after spawn.");
            }

            if (cash < EmptyCash)
            {
                Core.Log?.Msg($"Dealer cash restore: '{id}' not spawned yet, cash {cash:0.##} written locally.");
                return false;
            }
            if (!Pending.Add(id))
            {
                Core.Log?.Msg($"Dealer cash restore: '{id}' not spawned yet, cash {cash:0.##} written locally; a send after spawn is already queued.");
                return false;
            }
            Core.Log?.Msg($"Dealer cash restore: '{id}' not spawned yet, cash {cash:0.##} written locally; sending it again after spawn.");
            MelonCoroutines.Start(ReapplyAfterSpawn(__instance, cash, id));
            return false;
        }

        /// <summary>Dealers with a queued send after spawn, so repeated pre-spawn calls queue only one.</summary>
        private static readonly System.Collections.Generic.HashSet<string> Pending = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);

        private static IEnumerator ReapplyAfterSpawn(S1Dealer dealer, float saved, string id)
        {
            try
            {
                var inner = SendAfterSpawn(dealer, saved, id);
                while (inner.MoveNext()) yield return inner.Current;
            }
            finally { Pending.Remove(id); }
        }

        // Waits for client initialization: SetCash's RPC writer drops the call until then, also on a dealer that is
        // already server-initialized.
        private static IEnumerator SendAfterSpawn(S1Dealer dealer, float saved, string id)
        {
            float deadline = Time.realtimeSinceStartup + SpawnWaitSeconds;
            while (dealer != null && !dealer.IsClientInitialized && Time.realtimeSinceStartup < deadline)
                yield return null;

            if (dealer == null)
            {
                Core.Log?.Warning($"Dealer cash restore: '{id}' was destroyed before its cash could be sent after spawn.");
                yield break;
            }
            if (!dealer.IsClientInitialized)
            {
                Core.Log?.Warning($"Dealer cash restore: '{id}' was not client-initialized within {SpawnWaitSeconds:0} s; cash {saved:0.##} stays local only.");
                yield break;
            }

            // Cash the dealer holds by then (the local write or earnings) is sent as it is, which also refreshes the
            // collect-cash dialogue; an empty dealer gets the saved value.
            float current = SafeCash(dealer);
            float send = current >= EmptyCash ? current : saved;
            try
            {
                dealer.SetCash(send);
                Core.Log?.Msg($"Dealer cash restore: '{id}' spawned with cash {current:0.##}; sent {send:0.##} (saved {saved:0.##}).");
            }
            catch (Exception e)
            {
                Core.Log?.Error($"Dealer cash restore: sending cash {send:0.##} for '{id}' after spawn failed ({e.GetType().Name}: {e.Message}).");
            }
        }

        private static float SafeCash(S1Dealer dealer)
        {
            try { return dealer.Cash; }
            catch (Exception e)
            {
                Core.Log?.Warning($"Dealer cash restore: reading the dealer cash failed ({e.GetType().Name}: {e.Message}).");
                return -1f;
            }
        }
    }
}
