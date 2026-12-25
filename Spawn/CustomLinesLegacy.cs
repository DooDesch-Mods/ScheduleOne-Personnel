using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using DooDesch.Localization;
using MelonLoader;
using Personnel.Model;
using UnityEngine;
using S1DialogueHandler = Il2CppScheduleOne.Dialogue.DialogueHandler;
using S1EDialogueModule = Il2CppScheduleOne.Dialogue.EDialogueModule;

namespace Personnel.Spawn
{
    /// <summary>
    /// Game 0.4.7 path of <see cref="CustomLines"/>: puts an NPC's own lines in front of the vanilla ones. The game
    /// reads a line from the first dialogue module of a type in the handler's RuntimeModules, and a key missing from
    /// that module has no fallback. So for every module type the NPC overrides, a new module is built from a copy of
    /// the module that would have answered, with the own keys replaced, and inserted at the front. Shared database
    /// assets are never changed.
    /// The dialogue types used here exist only in game 0.4.7, so they are looked up by name at run time (see
    /// <see cref="Legacy"/>). The DLL then holds no reference that game 0.4.8 cannot resolve.
    /// </summary>
    internal static class LegacyCustomLines
    {
        // Handlers that already carry our modules, so a second install only happens when the game rebuilt the list.
        private static readonly Dictionary<IntPtr, List<object>> Installed = new Dictionary<IntPtr, List<object>>();

        // Database copies made here; they belong to one NPC and are never copied again.
        private static readonly HashSet<IntPtr> OwnDatabases = new HashSet<IntPtr>();

        /// <summary>The 0.4.7 dialogue types and members, read from the game's interop assembly by name.</summary>
        private static class Legacy
        {
            private static readonly Assembly Game = typeof(S1DialogueHandler).Assembly;

            internal static Type Type(string name) =>
                Game.GetType("Il2CppScheduleOne.Dialogue." + name)
                ?? throw new TypeLoadException("this game version has no dialogue type " + name);

            private static PropertyInfo Property(object target, string name) =>
                target.GetType().GetProperty(name)
                ?? throw new MissingMemberException(target.GetType().Name, name);

            internal static object Get(object target, string name) => Property(target, name).GetValue(target);

            internal static void Set(object target, string name, object value) => Property(target, name).SetValue(target, value);

            internal static object Call(object target, string name, params object[] args)
            {
                foreach (var method in target.GetType().GetMethods())
                    if (method.Name == name && method.GetParameters().Length == args.Length)
                        return method.Invoke(target, args);
                throw new MissingMethodException(target.GetType().Name, name);
            }

            internal static IntPtr Pointer(object wrapper) => ((Il2CppObjectBase)wrapper).Pointer;

            internal static object Wrap(Type type, IntPtr pointer) => Activator.CreateInstance(type, new object[] { pointer });

            internal static object New(Type type) => Activator.CreateInstance(type);

            // Il2Cpp lists are not managed enumerables, so they are walked by index.
            internal static IEnumerable<object> Items(object list)
            {
                if (list == null) yield break;
                int count = (int)Get(list, "Count");
                var item = Property(list, "Item");
                for (int i = 0; i < count; i++) yield return item.GetValue(list, new object[] { i });
            }
        }

        // The dialogue handler fills RuntimeModules in NPC initialisation, which can run after OnCreated. Wait for
        // it, install, then look again once later in case the game re-initialised the NPC.
        internal static IEnumerator ApplyWhenReady(GameObject npc, NpcDef def)
        {
            float until = Time.realtimeSinceStartup + 30f;
            S1DialogueHandler handler = null;
            while (Time.realtimeSinceStartup < until)
            {
                if (npc == null) { Core.Log?.Warning($"'{def.Id}': NPC object gone before its own lines were set."); yield break; }
                handler = npc.GetComponentInChildren<S1DialogueHandler>(true);
                if (handler != null)
                {
                    bool ready;
                    try { ready = HasModules(handler); }
                    catch (Exception ex)
                    {
                        Core.Log?.Error($"'{def.Id}': the 0.4.7 dialogue modules could not be read ({ex.GetType().Name}: {ex.Message}) - own lines not set.");
                        yield break;
                    }
                    if (ready) break;
                }
                handler = null;
                yield return new WaitForSeconds(0.5f);
            }
            if (handler == null) { Core.Log?.Error($"'{def.Id}': no initialised dialogue handler after 30 s - own lines not set."); yield break; }
            Install(handler, def);

            yield return new WaitForSeconds(10f);
            if (handler != null && !StillInFront(handler))
            {
                Core.Log?.Msg($"'{def.Id}': dialogue modules were rebuilt by the game - own lines set again.");
                Install(handler, def);
            }
        }

        private static bool HasModules(S1DialogueHandler handler)
        {
            var modules = Legacy.Get(handler, "RuntimeModules");
            return modules != null && (int)Legacy.Get(modules, "Count") > 0;
        }

        private static void Rebind(object shared, S1DialogueHandler mine, string id)
        {
            string sharedName = ((UnityEngine.Object)shared).name;
            foreach (var n in Il2CppScheduleOne.NPCs.NPCManager.NPCRegistry)
            {
                var h = n?.DialogueHandler;
                if (h == null || h.Pointer == mine.Pointer) continue;
                var database = Legacy.Get(h, "Database");
                if (database == null || Legacy.Pointer(database) != Legacy.Pointer(shared)) continue;
                Legacy.Call(shared, "Initialize", h);
                Core.Log?.Msg($"'{id}': shared dialogue database '{sharedName}' now bound to '{n.ID}'.");
                return;
            }
            Core.Log?.Msg($"'{id}': no other NPC uses dialogue database '{sharedName}' - left as it is.");
        }

        private static bool StillInFront(S1DialogueHandler handler)
        {
            if (!Installed.TryGetValue(handler.Pointer, out var mine)) return false;
            try
            {
                var present = new HashSet<IntPtr>();
                foreach (var m in Legacy.Items(Legacy.Get(handler, "RuntimeModules")))
                    if (m != null) present.Add(Legacy.Pointer(m));
                foreach (var m in mine)
                    if (!present.Contains(Legacy.Pointer(m))) return false;
                return true;
            }
            catch (Exception ex)
            {
                Core.Log?.Warning($"dialogue modules of '{handler.name}' could not be checked ({ex.GetType().Name}: {ex.Message}) - own lines left as they are.");
                return true;
            }
        }

        private static void Install(S1DialogueHandler handler, NpcDef def)
        {
            var byModule = new Dictionary<string, List<(string Key, List<List<string>> Variants)>>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in def.Lines.Entries)
            {
                if (!byModule.TryGetValue(e.Module, out var list)) byModule[e.Module] = list = new List<(string, List<List<string>>)>();
                list.Add((e.Key, e.Variants));
            }

            // Customers share one dialogue database asset, and a database resolves modules through the handler
            // that bound it last. Without an own copy the NPC's modules would either be ignored or answer for every
            // NPC on that asset. The copy is bound to this handler only.
            try
            {
                var shared = Legacy.Get(handler, "Database");
                if (shared != null && !OwnDatabases.Contains(Legacy.Pointer(shared)))
                {
                    var asset = (UnityEngine.Object)shared;
                    var own = Legacy.Wrap(Legacy.Type("DialogueDatabase"), UnityEngine.Object.Instantiate(asset).Pointer);
                    ((UnityEngine.Object)own).name = asset.name + " (" + def.Id + ")";
                    ((UnityEngine.Object)own).hideFlags = HideFlags.DontUnloadUnusedAsset;
                    Legacy.Call(own, "Initialize", handler);
                    Legacy.Set(handler, "_Database_k__BackingField", own);
                    OwnDatabases.Add(Legacy.Pointer(own));
                    // If the shared asset was bound to this handler, the NPCs still on it would read this NPC's
                    // modules. Bind it to another handler that uses it (all of them carry the same vanilla modules).
                    var bound = Legacy.Get(shared, "handler") as S1DialogueHandler;
                    if (bound != null && bound.Pointer == handler.Pointer) Rebind(shared, handler, def.Id);
                }
            }
            catch (Exception ex)
            {
                Core.Log?.Error($"'{def.Id}': own dialogue database could not be made ({ex.GetType().Name}: {ex.Message}) - own lines not set.");
                return;
            }

            var mine = new List<object>();
            int keys = 0;
            foreach (var kv in byModule)
            {
                if (!Enum.TryParse(kv.Key, true, out S1EDialogueModule type))
                {
                    Core.Log?.Warning($"'{def.Id}': unknown dialogue module '{kv.Key}' - {kv.Value.Count} line(s) skipped.");
                    continue;
                }
                try
                {
                    var module = Build(handler, type, kv.Value, def.Owner);
                    Legacy.Call(Legacy.Get(handler, "RuntimeModules"), "Insert", 0, module);
                    mine.Add(module);
                    keys += kv.Value.Count;
                }
                catch (Exception ex)
                {
                    Core.Log?.Error($"'{def.Id}': own {type} lines could not be set ({ex.GetType().Name}: {ex.Message}).");
                }
            }
            Installed[handler.Pointer] = mine;
            if (mine.Count > 0) Core.Log?.Msg($"'{def.Id}': own lines set ({keys} key(s) in {mine.Count} module(s)).");
        }

        private static object Build(S1DialogueHandler handler, S1EDialogueModule type, List<(string Key, List<List<string>> Variants)> own, Assembly owner)
        {
            var moduleType = Legacy.Type("DialogueModule");
            var entryType = Legacy.Type("Entry");
            var chainType = Legacy.Type("DialogueChain");

            // The module that answers today: the first of this type in the handler, else the database's fallback.
            object current = null;
            foreach (var m in Legacy.Items(Legacy.Get(handler, "RuntimeModules")))
                if (m != null && (S1EDialogueModule)Legacy.Get(m, "ModuleType") == type) { current = m; break; }
            var database = Legacy.Get(handler, "Database");
            if (current == null && database != null) current = Legacy.Call(database, "GetModule", type);

            var replaced = new HashSet<string>(StringComparer.Ordinal);
            foreach (var o in own) replaced.Add(o.Key);

            var component = handler.gameObject.AddComponent(Il2CppType.From(moduleType));
            var module = Legacy.Wrap(moduleType, component.Pointer);
            Legacy.Set(module, "ModuleType", type);
            var entries = Legacy.New(typeof(Il2CppSystem.Collections.Generic.List<>).MakeGenericType(entryType));
            if (current != null)
                foreach (var e in Legacy.Items(Legacy.Get(current, "Entries")))
                    if (!replaced.Contains((string)Legacy.Get(e, "Key"))) Legacy.Call(entries, "Add", e);
            foreach (var o in own)
            {
                var chains = Activator.CreateInstance(typeof(Il2CppReferenceArray<>).MakeGenericType(chainType), new object[] { (long)o.Variants.Count });
                var slot = chains.GetType().GetProperty("Item")
                    ?? throw new MissingMemberException("Il2CppReferenceArray", "Item");
                for (int i = 0; i < o.Variants.Count; i++)
                {
                    // A line a mod registered through the API is worded by that mod's own translations; pack lines stay as written.
                    string[] lines = o.Variants[i].ToArray();
                    if (owner != null) for (int l = 0; l < lines.Length; l++) lines[l] = L10n.TFor(owner, lines[l]);
                    var chain = Legacy.New(chainType);
                    Legacy.Set(chain, "Lines", new Il2CppStringArray(lines));
                    slot.SetValue(chains, chain, new object[] { i });
                }
                var entry = Legacy.New(entryType);
                Legacy.Set(entry, "Key", o.Key);
                Legacy.Set(entry, "Chains", chains);
                Legacy.Call(entries, "Add", entry);
            }
            Legacy.Set(module, "Entries", entries);
            return module;
        }
    }
}
