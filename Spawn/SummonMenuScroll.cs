using System;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;
using S1NPC = Il2CppScheduleOne.NPCs.NPC;
using NPCSummonMenu = Il2CppScheduleOne.UI.NPCSummonMenu;

namespace Personnel.Spawn
{
    /// <summary>
    /// The knock menu (vanilla <c>NPCSummonMenu</c>) lists who is inside a building. The scene holds a fixed set of
    /// entry rows and <c>Open</c> fills only those, so a building with more residents than rows drops the rest
    /// silently. Packs put many NPCs into one home, so before each open this adds rows up to the resident count and
    /// wraps the row container in a scroll view. The panel grows with the rows up to <see cref="MaxVisibleRows"/>,
    /// then the list scrolls.
    /// </summary>
    [HarmonyPatch(typeof(NPCSummonMenu), nameof(NPCSummonMenu.Open))]
    internal static class SummonMenuScroll
    {
        private const string ViewportName = "PersonnelScrollViewport";
        private const string BarName = "PersonnelScrollbar";
        private const float BarWidth = 8f;
        private const float BarGap = 6f;

        /// <summary>Rows shown at once before the list scrolls. The panel grows from the vanilla row count up to this.</summary>
        private const int MaxVisibleRows = 10;

        private static int _vanillaRows = -1;
        private static float _vanillaHeight = -1f;
        private static float _rowStep;
        private static RectTransform _panel;
        private static float _panelHeight;
        private static ScrollRect _scroll;
        private static LayoutElement _viewLayout;
        private static Scrollbar _bar;

        private static void Prefix(NPCSummonMenu __instance, Il2CppSystem.Collections.Generic.List<S1NPC> npcs)
        {
            try
            {
                if (__instance == null) { Core.Log?.Warning("[knock] Open on a null menu - nothing to grow."); return; }
                if (npcs == null) { Core.Log?.Warning("[knock] Open without a resident list - nothing to grow."); return; }
                Grow(__instance, npcs.Count);
                EnsureScroll(__instance);
            }
            catch (Exception e)
            {
                Core.Log?.Error("[knock] preparing the knock menu failed, it shows only the vanilla rows: " + e);
            }
        }

        private static void Postfix(NPCSummonMenu __instance, Il2CppSystem.Collections.Generic.List<S1NPC> npcs)
        {
            try
            {
                if (__instance == null || npcs == null || _scroll == null) return;
                Fit(__instance, npcs.Count);
            }
            catch (Exception e)
            {
                Core.Log?.Error("[knock] sizing the knock menu's scroll view failed: " + e);
            }
        }

        /// <summary>Clones the last row until there is one row per resident.</summary>
        private static void Grow(NPCSummonMenu menu, int needed)
        {
            var rows = menu.Entries;
            if (rows == null || rows.Length == 0) { Core.Log?.Warning("[knock] the knock menu has no entry rows - nothing to clone."); return; }
            if (_vanillaRows < 0) _vanillaRows = rows.Length;
            if (needed <= rows.Length) return;

            RectTransform template = rows[rows.Length - 1];
            if (template == null) { Core.Log?.Warning("[knock] the last knock menu row is gone - nothing to clone."); return; }
            Transform parent = template.parent;
            var grown = new Il2CppReferenceArray<RectTransform>(needed);
            for (int i = 0; i < rows.Length; i++) grown[i] = rows[i];
            for (int i = rows.Length; i < needed; i++)
            {
                GameObject copy = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
                copy.name = template.gameObject.name + " (Personnel " + i + ")";
                grown[i] = copy.GetComponent<RectTransform>();
            }
            menu.Entries = grown;
            Core.Log?.Msg($"[knock] knock menu rows grown from {rows.Length} to {needed} ({_vanillaRows} in the scene).");
        }

        /// <summary>Puts a scroll view where the row container was and moves the container into it, once.</summary>
        private static void EnsureScroll(NPCSummonMenu menu)
        {
            if (_scroll != null) return;
            RectTransform content = menu.EntryContainer;
            if (content == null) { Core.Log?.Warning("[knock] the knock menu has no EntryContainer - no scroll view."); return; }
            RectTransform parent = content.parent as RectTransform ?? content.parent?.GetComponent<RectTransform>();
            if (parent == null) { Core.Log?.Warning("[knock] the knock menu's row container has no parent - no scroll view."); return; }

            MeasureVanilla(menu, content);
            // The panel behind title, rows and "Nevermind" has a fixed size; it grows with the view below.
            _panel = parent;
            _panelHeight = parent.rect.height;

            var vpGo = new GameObject(ViewportName);
            vpGo.layer = content.gameObject.layer;
            var vp = vpGo.AddComponent<RectTransform>();
            vp.SetParent(parent, false);
            vp.SetSiblingIndex(content.GetSiblingIndex());
            vp.anchorMin = content.anchorMin;
            vp.anchorMax = content.anchorMax;
            vp.pivot = content.pivot;
            vp.anchoredPosition = content.anchoredPosition;
            vp.sizeDelta = content.sizeDelta;
            vp.localScale = content.localScale;
            // A taller view grows downwards from its top edge, so the title above it stays clear.
            Vector2 size = content.rect.size;
            vp.pivot = new Vector2(content.pivot.x, 1f);
            vp.anchoredPosition += new Vector2(0f, (1f - content.pivot.y) * size.y);

            // A parent layout group sizes its children from their layout values; the viewport takes the row container's place there.
            _viewLayout = vpGo.AddComponent<LayoutElement>();
            var oldLayout = content.GetComponent<LayoutElement>();
            if (oldLayout != null)
            {
                _viewLayout.minWidth = oldLayout.minWidth;
                _viewLayout.preferredWidth = oldLayout.preferredWidth;
                _viewLayout.flexibleWidth = oldLayout.flexibleWidth;
                _viewLayout.flexibleHeight = oldLayout.flexibleHeight;
            }
            else _viewLayout.preferredWidth = content.rect.width;

            // Wheel and drag land on the gaps between rows too.
            var hit = vpGo.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            vpGo.AddComponent<RectMask2D>();

            content.SetParent(vp, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, Mathf.Max(content.rect.height, _vanillaHeight));
            if (content.GetComponent<LayoutGroup>() != null && content.GetComponent<ContentSizeFitter>() == null)
            {
                var fit = content.gameObject.AddComponent<ContentSizeFitter>();
                fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            }

            _scroll = vpGo.AddComponent<ScrollRect>();
            _scroll.content = content;
            _scroll.viewport = vp;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.inertia = true;
            _scroll.scrollSensitivity = 30f;

            _bar = BuildBar(vp);
            _scroll.verticalScrollbar = _bar;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            Core.Log?.Msg($"[knock] knock menu scroll view set up: {_vanillaRows} vanilla row(s), {_vanillaHeight:0} px tall, container '{content.name}' under '{parent.name}' (parent layout: {(parent.GetComponent<LayoutGroup>() != null ? parent.GetComponent<LayoutGroup>().GetIl2CppType().Name : "none")}, row layout: {(content.GetComponent<LayoutGroup>() != null ? content.GetComponent<LayoutGroup>().GetIl2CppType().Name : "none")}).");
        }

        /// <summary>The height of the row container with every vanilla row shown: the most the viewport shows at once.</summary>
        private static void MeasureVanilla(NPCSummonMenu menu, RectTransform content)
        {
            var rows = menu.Entries;
            int count = Math.Min(_vanillaRows < 0 ? rows.Length : _vanillaRows, rows.Length);
            var was = new bool[count];
            for (int i = 0; i < count; i++)
            {
                if (rows[i] == null) continue;
                was[i] = rows[i].gameObject.activeSelf;
                rows[i].gameObject.SetActive(true);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float preferred = LayoutUtility.GetPreferredHeight(content);
            float spanned = RowsSpan(rows, count, content);
            for (int i = 0; i < count; i++) if (rows[i] != null) rows[i].gameObject.SetActive(was[i]);

            _vanillaHeight = preferred > 1f ? preferred : spanned > 1f ? spanned : content.rect.height;
            float spacing = content.GetComponent<VerticalLayoutGroup>()?.spacing ?? 0f;
            float rowHeight = count > 0 && rows[0] != null ? rows[0].rect.height : 0f;
            _rowStep = rowHeight > 1f ? rowHeight + spacing : count > 0 ? (_vanillaHeight + spacing) / count : 0f;
            Core.Log?.Msg($"[knock] vanilla knock menu: {count} row(s), preferred {preferred:0} px, rows span {spanned:0} px, container {content.rect.width:0}x{content.rect.height:0} px -> view height {_vanillaHeight:0} px, {_rowStep:0} px per row.");
        }

        /// <summary>From the top of the container to the bottom of the lowest row, for a container without a layout group.</summary>
        private static float RowsSpan(Il2CppReferenceArray<RectTransform> rows, int count, RectTransform content)
        {
            var corners = new Il2CppStructArray<Vector3>(4);
            content.GetWorldCorners(corners);
            float top = content.InverseTransformPoint(corners[1]).y;
            float bottom = top;
            for (int i = 0; i < count; i++)
            {
                if (rows[i] == null) continue;
                rows[i].GetWorldCorners(corners);
                bottom = Mathf.Min(bottom, content.InverseTransformPoint(corners[0]).y);
            }
            return top - bottom;
        }

        /// <summary>Sizes the viewport to the rows shown, at most the vanilla height, and starts at the top.</summary>
        private static void Fit(NPCSummonMenu menu, int residents)
        {
            RectTransform content = menu.EntryContainer;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float full = LayoutUtility.GetPreferredHeight(content);
            if (full <= 1f) full = RowsSpan(menu.Entries, Math.Min(residents, menu.Entries.Length), content);
            if (content.GetComponent<ContentSizeFitter>() == null) content.sizeDelta = new Vector2(content.sizeDelta.x, full);

            float cap = _vanillaHeight + Math.Max(0, MaxVisibleRows - _vanillaRows) * _rowStep;
            float view = Mathf.Max(_vanillaHeight, Mathf.Min(full, cap));
            bool scrolls = full > cap + 1f;
            _viewLayout.preferredHeight = view;
            _viewLayout.minHeight = view;
            var vp = (RectTransform)_scroll.transform;
            if (Mathf.Approximately(vp.anchorMin.y, vp.anchorMax.y)) vp.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, view);
            if (_panel != null && _panelHeight > 1f) _panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _panelHeight + (view - _vanillaHeight));
            // The bar sits beside the rows, not over their names.
            content.offsetMax = new Vector2(scrolls ? -(BarWidth + BarGap) : 0f, content.offsetMax.y);

            if (vp.parent is RectTransform parent) LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
            _scroll.verticalNormalizedPosition = 1f;
            Core.Log?.Msg($"[knock] knock menu opened with {residents} resident(s): rows {full:0} px, view {view:0} px, {(scrolls ? "scrolls" : "fits")}.");
        }

        private static Scrollbar BuildBar(RectTransform vp)
        {
            var go = new GameObject(BarName);
            go.layer = vp.gameObject.layer;
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(vp, false);
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(BarWidth, 0f);
            rt.anchoredPosition = Vector2.zero;
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            var track = go.AddComponent<Image>();
            track.color = new Color(1f, 1f, 1f, 0.08f);

            var area = new GameObject("Sliding Area").AddComponent<RectTransform>();
            area.gameObject.layer = go.layer;
            area.SetParent(rt, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.sizeDelta = Vector2.zero;

            var handle = new GameObject("Handle").AddComponent<RectTransform>();
            handle.gameObject.layer = go.layer;
            handle.SetParent(area, false);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            handle.sizeDelta = Vector2.zero;
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.color = new Color(1f, 1f, 1f, 0.45f);

            var bar = go.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = handleImg;
            bar.direction = Scrollbar.Direction.BottomToTop;
            return bar;
        }

#if DEBUG
        /// <summary>
        /// <c>personnel knock [n]</c>: opens the knock menu with the first <c>n</c> town NPCs (default 20), as a
        /// building with that many residents would, and logs the menu's hierarchy with rect sizes.
        /// </summary>
        internal static void Probe(string count, string extra, Action<string> log)
        {
            if (!Il2CppScheduleOne.DevUtilities.Singleton<NPCSummonMenu>.InstanceExists) { log("knock: no knock menu in this scene."); return; }
            var menu = Il2CppScheduleOne.DevUtilities.Singleton<NPCSummonMenu>.Instance;
            // personnel knock scroll <0..1>: move the open list (1 = top); personnel knock pick <row>: press that row's button.
            if (count == "scroll")
            {
                if (_scroll == null || !float.TryParse(extra, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float to)) { log("knock: usage personnel knock scroll <0..1> on an open menu."); return; }
                _scroll.verticalNormalizedPosition = to;
                log($"knock: scrolled to {to:0.00}.");
                return;
            }
            if (count == "pick")
            {
                if (!int.TryParse(extra, out int row) || row < 0 || row >= menu.Entries.Length || !menu.Entries[row].gameObject.activeSelf) { log("knock: usage personnel knock pick <shown row>."); return; }
                log($"knock: pressing row {row} '{menu.Entries[row].Find("Name")?.GetComponent<Il2CppTMPro.TextMeshProUGUI>()?.text}'.");
                menu.Entries[row].GetComponent<Button>().onClick.Invoke();
                return;
            }
            int n = int.TryParse(count, out int c) && c > 0 ? c : 20;
            var list = new Il2CppSystem.Collections.Generic.List<S1NPC>();
            var reg = Il2CppScheduleOne.NPCs.NPCManager.NPCRegistry;
            for (int i = 0; reg != null && i < reg.Count && list.Count < n; i++)
                if (reg[i] != null) list.Add(reg[i]);
            log($"knock: opening the knock menu with {list.Count} NPC(s).");
            menu.Open(list, (Il2CppSystem.Action<S1NPC>)new Action<S1NPC>(npc => Core.Log?.Msg("[knock] probe picked " + (npc != null ? npc.ID : "null"))));
            var sb = new System.Text.StringBuilder();
            Dump(menu.transform, 0, sb);
            Core.Log?.Msg("[knock] knock menu hierarchy:\n" + sb);
        }

        private static void Dump(Transform t, int depth, System.Text.StringBuilder sb)
        {
            if (t == null || depth > 6) return;
            var rt = t.GetComponent<RectTransform>();
            sb.Append(new string(' ', depth * 2)).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)");
            if (rt != null) sb.Append($" rect {rt.rect.width:0}x{rt.rect.height:0} anchors {rt.anchorMin}-{rt.anchorMax} pos {rt.anchoredPosition}");
            var comps = t.GetComponents<Component>();
            sb.Append(" [");
            for (int i = 0; i < comps.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(comps[i] != null ? comps[i].GetIl2CppType().Name : "null"); }
            sb.Append("]\n");
            if (t.name.Contains("(Personnel ")) return;
            for (int i = 0; i < t.childCount; i++) Dump(t.GetChild(i), depth + 1, sb);
        }
#endif
    }
}
