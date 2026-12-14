#if DEBUG
using System;
using S1Dealer = Il2CppScheduleOne.Economy.Dealer;

namespace Personnel.Tools
{
    /// <summary>
    /// Debug-only console probe for dealer NPCs:
    /// <c>personnel dealer &lt;id&gt; [dump|recruit|cash &lt;amount&gt;]</c> and <c>personnel dealer stopgap on|off</c>.
    /// <c>dump</c> logs recruitment, cash and network state; <c>cash</c> sets the cash through <c>SetCash</c>, the RPC
    /// the game and S1API use. <c>stopgap off</c> lets pre-spawn <c>SetCash</c> calls pass unchanged, which reproduces
    /// Personify#101 with an S1API that lacks the fix.
    /// </summary>
    internal static class DealerProbe
    {
        internal static void Run(string filter, string action, string arg)
        {
            if (string.Equals(filter, "stopgap", StringComparison.OrdinalIgnoreCase))
            {
                if (action == "on" || action == "off") Spawn.DealerCashRestore.Enabled = action == "on";
                Log($"dealer stopgap: {(Spawn.DealerCashRestore.Enabled ? "on" : "off")}");
                return;
            }
            if (string.IsNullOrWhiteSpace(filter)) { Log("usage: personnel dealer <id> [dump|recruit|cash <amount>] | personnel dealer stopgap on|off"); return; }
            var npc = CustomerProbe.Find(filter, out string id);
            if (npc == null) { Log($"dealer: no live NPC matches '{filter}'."); return; }
            S1Dealer d = npc.TryCast<S1Dealer>() ?? npc.GetComponent<S1Dealer>();
            if (d == null) { Log($"dealer {id}: no Dealer component."); return; }

            switch ((action ?? "dump").ToLowerInvariant())
            {
                case "recruit":
                    try { d.SetIsRecruited(null); }
                    catch (Exception e) { Log($"dealer {id}: SetIsRecruited threw {e.GetType().Name}: {e.Message}"); return; }
                    break;
                case "cash":
                    if (!float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cash))
                    { Log("usage: personnel dealer <id> cash <amount>"); return; }
                    try { d.SetCash(cash); }
                    catch (Exception e) { Log($"dealer {id}: SetCash threw {e.GetType().Name}: {e.Message}"); return; }
                    break;
            }
            Log($"dealer dump {id}: recruited={CustomerProbe.Safe(() => d.IsRecruited)} cash={CustomerProbe.Safe(() => d.Cash)} " +
                $"clientInit={CustomerProbe.Safe(() => d.IsClientInitialized)} serverInit={CustomerProbe.Safe(() => d.IsServerInitialized)} " +
                $"customers={CustomerProbe.Safe(() => d.AssignedCustomers.Count)}");
        }

        private static void Log(string msg) => Core.Log?.Msg(msg);
    }
}
#endif
