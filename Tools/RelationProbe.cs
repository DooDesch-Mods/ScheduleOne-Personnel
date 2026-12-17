#if DEBUG
using System;
using System.Text;
using S1Customer = Il2CppScheduleOne.Economy.Customer;
using S1NPC = Il2CppScheduleOne.NPCs.NPC;
using S1UnlockType = Il2CppScheduleOne.NPCs.Relation.NPCRelationData.EUnlockType;

namespace Personnel.Tools
{
    /// <summary>
    /// Debug-only console probe for relationship data of any live NPC (vanilla, Personnel or another mod):
    /// <c>personnel rel &lt;id&gt; [dump|unlock]</c>. <c>dump</c> logs unlock state, delta and the resolved connection
    /// ids in both directions, plus the vanilla sample gate (<c>IsMutuallyKnown</c>, <c>SampleOptionValid</c>) that a
    /// working connection opens. <c>unlock</c> unlocks the NPC the way a recommendation does.
    /// </summary>
    internal static class RelationProbe
    {
        internal static void Run(string filter, string action)
        {
            if (string.Equals(filter, "all", StringComparison.OrdinalIgnoreCase)) { DumpAll(); return; }
            if (string.Equals(filter, "lines", StringComparison.OrdinalIgnoreCase)) { DumpLines(); return; }
            if (string.IsNullOrWhiteSpace(filter)) { Log("usage: personnel rel <id|all> [dump|unlock|direct|save]"); return; }
            S1NPC npc = FindExact(filter) ?? CustomerProbe.Find(filter, out _);
            if (npc == null) { Log($"rel: no live NPC matches '{filter}'."); return; }

            bool direct = string.Equals(action, "direct", StringComparison.OrdinalIgnoreCase);
            if (direct || string.Equals(action, "unlock", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    // "direct" is the unlock an accepted sample gives (Customer.SampleWasSufficient).
                    npc.RelationData.Unlock(direct ? S1UnlockType.DirectApproach : S1UnlockType.Recommendation, true);
                    Log($"rel {action} {npc.ID}: unlocked={CustomerProbe.Safe(() => npc.RelationData.Unlocked)}");
                }
                catch (Exception e) { Log($"rel {action} {npc.ID}: Unlock threw {e.GetType().Name}: {e.Message}"); }
                return;
            }
            if (string.Equals(action, "save", StringComparison.OrdinalIgnoreCase)) { SaveCheck(npc); return; }
            Dump(npc);
        }

        /// <summary>
        /// <c>personnel rel &lt;id&gt; save</c>: whether the NPC reaches the game's NPCs.json - in the registry,
        /// ShouldSave, GetSaveData, and its id in the string NPCManager.GetSaveString writes.
        /// </summary>
        private static void SaveCheck(S1NPC npc)
        {
            bool inRegistry = FindExact(npc.ID) != null;
            string should = CustomerProbe.Safe(() => npc.ShouldSave());
            string rel = CustomerProbe.Safe(() => npc.ShouldSaveRelationshipData());
            string native = CustomerProbe.Safe(() => npc.GetIl2CppType().FullName);
            string data = CustomerProbe.Safe(() => npc.GetSaveData() != null);
            string inString;
            try
            {
                var mgr = Il2CppScheduleOne.NPCs.NPCManager.Instance;
                string json = mgr == null ? null : mgr.GetSaveString();
                inString = json == null ? "no NPCManager" : json.Contains("\\\"" + npc.ID + "\\\"").ToString();
            }
            catch (Exception e) { inString = "ERR(" + e.GetType().Name + ": " + e.Message + ")"; }
            Log($"rel save {npc.ID}: inRegistry={inRegistry} class={native} shouldSave={should} shouldSaveRelation={rel} saveData={data} inSaveString={inString}");
        }

        /// <summary>
        /// <c>personnel rel all</c>: one line per live NPC with region, unlock state and the number of connections in
        /// each direction, so NPCs that the contacts map draws without a line stand out (conns=0 listedBy=0).
        /// </summary>
        private static void DumpAll()
        {
            int total = 0, lonely = 0;
            foreach (var npc in Il2CppScheduleOne.NPCs.NPCManager.NPCRegistry)
            {
                if (npc == null) continue;
                total++;
                int conns = 0, listedBy = 0;
                try { var l = npc.RelationData?.Connections; for (int i = 0; l != null && i < l.Count; i++) if (l[i] != null) conns++; }
                catch (Exception e) { Log($"rel all: reading connections of {npc.ID} threw {e.GetType().Name}"); }
                foreach (var other in Il2CppScheduleOne.NPCs.NPCManager.NPCRegistry)
                {
                    try
                    {
                        var l = other?.RelationData?.Connections;
                        for (int i = 0; l != null && i < l.Count; i++)
                            if (l[i] != null && l[i].ID == npc.ID) { listedBy++; break; }
                    }
                    catch (Exception e) { Log($"rel all: reading connections of {other?.ID} threw {e.GetType().Name}"); }
                }
                bool alone = conns == 0 && listedBy == 0;
                if (alone) lonely++;
                Log($"relall {npc.ID} region={CustomerProbe.Safe(() => npc.Region)} unlocked={CustomerProbe.Safe(() => npc.RelationData.Unlocked)} conns={conns} listedBy={listedBy}{(alone ? " ALONE" : "")}");
            }
            Log($"relall done: {total} NPCs, {lonely} without any connection.");
        }

        /// <summary>
        /// <c>personnel rel lines</c>: compares what the Contacts map draws with the NPCs' connection lists. Every circle
        /// whose NPC has a connection in its own region but no drawn line is logged as NOLINE, every circle whose NPC has
        /// no connection at all as NOCONN.
        /// </summary>
        private static void DumpLines()
        {
            var app = UnityEngine.Object.FindObjectOfType<Il2CppScheduleOne.UI.Phone.ContactsApp.ContactsApp>(true);
            if (app == null) { Log("rel lines: no ContactsApp in the scene."); return; }

            var lineNames = new System.Collections.Generic.List<string>();
            var containers = new System.Collections.Generic.List<UnityEngine.RectTransform>();
            if (app.ConnectionsContainer != null) containers.Add(app.ConnectionsContainer);
            foreach (var ui in app.RegionUIs)
                if (ui?.ConnectionsContainer != null && !containers.Contains(ui.ConnectionsContainer)) containers.Add(ui.ConnectionsContainer);
            foreach (var c in containers)
                for (int i = 0; i < c.childCount; i++)
                {
                    string n = c.GetChild(i).name;
                    if (n.Contains(" -> ")) lineNames.Add(n);
                }

            var circles = UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.UI.Relations.RelationCircle>(true);
            int noLine = 0, noConn = 0;
            foreach (var circle in circles)
            {
                var npc = circle.AssignedNPC;
                if (npc == null) { Log($"rel lines: circle '{circle.name}' has no NPC assigned."); continue; }
                string id = npc.ID;
                int expected = 0;
                try
                {
                    var l = npc.RelationData?.Connections;
                    for (int i = 0; l != null && i < l.Count; i++)
                        if (l[i] != null && l[i].Region == npc.Region) expected++;
                }
                catch (Exception e) { Log($"rel lines: reading connections of {id} threw {e.GetType().Name}"); }
                int drawn = 0;
                foreach (string n in lineNames)
                {
                    int sep = n.IndexOf(" -> ", StringComparison.Ordinal);
                    if (n.Substring(0, sep) == id || n.Substring(sep + 4) == id) drawn++;
                }
                string tag = expected == 0 ? "NOCONN" : drawn == 0 ? "NOLINE" : "ok";
                if (tag == "NOCONN") noConn++;
                if (tag == "NOLINE") noLine++;
                if (tag != "ok")
                    Log($"rellines {id} region={CustomerProbe.Safe(() => npc.Region)} unlocked={CustomerProbe.Safe(() => npc.RelationData.Unlocked)} expected={expected} drawn={drawn} {tag}");
            }
            Log($"rellines done: {circles.Length} circles, {lineNames.Count} lines, {noConn} without any connection, {noLine} with connections but no drawn line.");
        }

        private static void Dump(S1NPC npc)
        {
            var rd = npc.RelationData;
            if (rd == null) { Log($"rel {npc.ID}: RelationData MISSING"); return; }

            var sb = new StringBuilder();
            sb.Append($"rel {npc.ID}: unlocked={CustomerProbe.Safe(() => rd.Unlocked)} type={CustomerProbe.Safe(() => rd.UnlockType)} ")
              .Append($"delta={CustomerProbe.Safe(() => rd.RelationDelta)} mutuallyKnown={CustomerProbe.Safe(() => rd.IsMutuallyKnown())} connections=[");
            try
            {
                var list = rd.Connections;
                for (int i = 0; list != null && i < list.Count; i++)
                {
                    S1NPC c = list[i];
                    if (i > 0) sb.Append(", ");
                    sb.Append(c == null ? "<null>" : c.ID + (CustomerProbe.Safe(() => c.RelationData.Unlocked) == "True" ? "*" : ""));
                }
            }
            catch (Exception e) { sb.Append("ERR(" + e.GetType().Name + ")"); }
            sb.Append("]");

            // Reverse direction: who lists this NPC as a connection.
            sb.Append(" listedBy=[");
            int n = 0;
            foreach (var other in Il2CppScheduleOne.NPCs.NPCManager.NPCRegistry)
            {
                try
                {
                    var l = other?.RelationData?.Connections;
                    if (l == null) continue;
                    foreach (var c in l)
                        if (c != null && c.ID == npc.ID) { sb.Append(n++ > 0 ? ", " : "").Append(other.ID); break; }
                }
                catch (Exception e) { Log($"rel {npc.ID}: reading connections of {other?.ID} threw {e.GetType().Name}"); }
            }
            sb.Append("]");

            S1Customer cust = npc.GetComponent<S1Customer>();
            if (cust != null)
                sb.Append(" sampleValid=").Append(CustomerProbe.Safe(() => { bool ok = cust.SampleOptionValid(out string why); return ok + (ok ? "" : "(" + why + ")"); }));
            Log(sb.ToString());
        }

        /// <summary><c>personnel line &lt;id&gt; &lt;Module&gt; &lt;key&gt;</c>: logs five draws of a line the way the game reads it.</summary>
        internal static void Line(string filter, string module, string key)
        {
            if (string.IsNullOrWhiteSpace(filter) || string.IsNullOrWhiteSpace(key)) { Log("usage: personnel line <id> <Module> <key>"); return; }
            S1NPC npc = FindExact(filter) ?? CustomerProbe.Find(filter, out _);
            if (npc == null) { Log($"line: no live NPC matches '{filter}'."); return; }
            if (!Enum.TryParse(module, true, out Il2CppScheduleOne.Dialogue.EDialogueModule type)) { Log($"line: unknown module '{module}'."); return; }
            var h = npc.GetComponentInChildren<Il2CppScheduleOne.Dialogue.DialogueHandler>(true);
            if (h?.Database == null) { Log($"line {npc.ID}: no dialogue database."); return; }
            var sb = new StringBuilder($"line {npc.ID} {type}/{key}:");
            for (int i = 0; i < 5; i++)
            {
                try
                {
                    var chain = h.Database.GetChain(type, key);
                    sb.Append(" [").Append(chain?.Lines == null ? "<none>" : string.Join(" | ", chain.Lines)).Append(']');
                }
                catch (Exception e) { sb.Append(" ERR(" + e.GetType().Name + ")"); }
            }
            Log(sb.ToString());
        }

        private static S1NPC FindExact(string id)
        {
            foreach (var n in Il2CppScheduleOne.NPCs.NPCManager.NPCRegistry)
                if (n != null && string.Equals(n.ID, id, StringComparison.OrdinalIgnoreCase)) return n;
            return null;
        }

        private static void Log(string msg) => Core.Log?.Msg(msg);
    }
}
#endif
