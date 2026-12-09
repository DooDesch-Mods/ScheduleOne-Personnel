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
    /// and sends it again once the dealer is server-initialized, unless the dealer holds cash by then.
    /// Belongs in S1API: https://github.com/ifBars/S1API/pull/450. The patch switches itself off when the loaded
    /// S1API has that fix; remove it once an S1API release carries it.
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
            bool fixedInS1Api = AccessTools.TypeByName("S1API.Internal.Entities.DealerCashRestorePolicy") != null;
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
                Core.Log?.Error($"Dealer cash restore: writing cash {cash:0.##} for '{id}' failed ({e.GetType().Name}: {e.Message}).");
                return true;
            }

            if (cash < EmptyCash)
            {
                Core.Log?.Msg($"Dealer cash restore: '{id}' not spawned yet, cash {cash:0.##} written locally.");
                return false;
            }
            Core.Log?.Msg($"Dealer cash restore: '{id}' not spawned yet, cash {cash:0.##} written locally; sending it again after spawn.");
            MelonCoroutines.Start(ReapplyAfterSpawn(__instance, cash, id));
            return false;
        }

        private static IEnumerator ReapplyAfterSpawn(S1Dealer dealer, float saved, string id)
        {
            float deadline = Time.realtimeSinceStartup + SpawnWaitSeconds;
            while (dealer != null && !dealer.IsServerInitialized && Time.realtimeSinceStartup < deadline)
                yield return null;

            if (dealer == null)
            {
                Core.Log?.Warning($"Dealer cash restore: '{id}' was destroyed before its cash could be sent after spawn.");
                yield break;
            }
            if (!dealer.IsServerInitialized)
            {
                Core.Log?.Warning($"Dealer cash restore: '{id}' was not server-initialized within {SpawnWaitSeconds:0} s; cash {saved:0.##} stays local only.");
                yield break;
            }

            float current = dealer.Cash;
            if (current >= EmptyCash)
            {
                Core.Log?.Msg($"Dealer cash restore: '{id}' spawned with cash {current:0.##}; saved cash {saved:0.##} kept.");
                yield break;
            }
            try
            {
                dealer.SetCash(saved);
                Core.Log?.Msg($"Dealer cash restore: '{id}' cash {saved:0.##} sent again after spawn.");
            }
            catch (Exception e)
            {
                Core.Log?.Error($"Dealer cash restore: sending cash {saved:0.##} for '{id}' after spawn failed ({e.GetType().Name}: {e.Message}).");
            }
        }
    }
}
