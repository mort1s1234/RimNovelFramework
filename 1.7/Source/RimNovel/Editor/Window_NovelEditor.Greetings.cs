using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    // Greetings tab: edits NovelGreetingDef entries with collapsible, draggable greeting line cards.
    public partial class Window_NovelEditor
    {
        private const float GreetingListRowHeight = DefaultRowHeight * 2f;
        private const float GreetingListRowStride = GreetingListRowHeight + DefaultVerticalSpacing;
        private const float GreetingLineAreaHeight = DefaultRowHeight * 2f;

        private readonly HashSet<int> expandedGreetingIndices = [];

        private NovelGreetingDef trackedGreetingDef;
        private int draggingGreetingIndex = -1;
        private int draggingGreetingDropIndex = -1;
        private Vector2 draggingGreetingPointerOffset;

        private void DrawGreetingsTab(Rect rect)
        {
            Rect leftRect = new Rect(rect.x, rect.y, 280f, rect.height);
            Rect rightRect = new Rect(rect.x + 280f + DefaultVerticalSpacing * 4f, rect.y, rect.width - (280f + DefaultVerticalSpacing * 4f), rect.height);

            Widgets.DrawBoxSolidWithOutline(leftRect, PanelBgColor, PanelBorderColor, 1);
            Widgets.DrawBoxSolidWithOutline(rightRect, PanelBgColor, PanelBorderColor, 1);

            List<NovelGreetingDef> defs = GlobalNovelAuthoringStore.GreetingDefs;
            DrawGreetingLeftPanel(leftRect, defs);

            if (defs.Count == 0) return;
            selectedGreetingDefIndex = Mathf.Clamp(selectedGreetingDefIndex, 0, defs.Count - 1);
            NovelGreetingDef currentDef = defs[selectedGreetingDefIndex];
            if (currentDef == null) return;
            currentDef.greetings ??= [];

            DrawGreetingRightPanel(rightRect, currentDef);
        }

        private void DrawGreetingLeftPanel(Rect leftRect, List<NovelGreetingDef> defs)
        {
            const float pad = 10f;
            float btnW = Mathf.Max(0f, leftRect.width - pad * 2f);
            var flow = new VerticalFlow(leftRect.x + pad, btnW, leftRect.y + pad, defaultSpacing: DefaultVerticalSpacing);

            Rect addButtonRow = flow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButton(new Vector2(addButtonRow.x, addButtonRow.y), "RimNovel.Editor.Common.Add", out _, height: addButtonRow.height, minWidth: btnW, maxWidth: btnW))
            {
                string storyName = !activeStoryDefName.NullOrEmpty()
                    ? activeStoryDefName
                    : (GlobalNovelAuthoringStore.StoryDefs.FirstOrDefault()?.defName ?? string.Empty);

                NovelGreetingDef created = CreateGreetingDef(storyName);
                selectedGreetingDefIndex = Mathf.Max(0, defs.IndexOf(created));
                ClearGreetingCardState();
                lastGreetingsFormHeight = 0f;
                GlobalNovelAuthoringStore.SaveToDisk();
            }

            Rect listOut = new Rect(leftRect.x + pad, flow.CurrentY, btnW, Mathf.Max(DefaultRowHeight, leftRect.yMax - flow.CurrentY - pad));
            Rect listView = new Rect(0f, 0f, listOut.width - 18f, Mathf.Max(listOut.height, defs.Count * GreetingListRowStride));
            Widgets.BeginScrollView(listOut, ref leftListScroll, listView);
            var listFlow = new VerticalFlow(0f, listView.width, startY: 0f, defaultSpacing: DefaultVerticalSpacing);

            string selectGreetingTip = "RimNovel.Editor.Greeting.SelectGreeting".Translate();
            for (int i = 0; i < defs.Count; i++)
            {
                NovelGreetingDef item = defs[i];
                if (item == null) continue;
                Rect row = listFlow.Next(GreetingListRowHeight);
                if (i == selectedGreetingDefIndex) Widgets.DrawBoxSolid(row, SelectedListItemBgColor);
                string defTitle = item.defName.NullOrEmpty() ? "Unnamed" : item.defName;
                string storyTitle = item.storyDefName.NullOrEmpty() ? "None" : item.storyDefName;
                if (Widgets.ButtonText(row, $"{defTitle} [{storyTitle}]", drawBackground: false))
                {
                    selectedGreetingDefIndex = i;
                    ClearGreetingCardState();
                    lastGreetingsFormHeight = 0f;
                }
                string summaryTip = "RimNovel.Editor.Greeting.GreetingSummary".Translate(
                    defTitle,
                    storyTitle,
                    (item.greetings?.Count ?? 0).ToString());
                TooltipHandler.TipRegion(row, summaryTip.NullOrEmpty() ? selectGreetingTip : summaryTip);
            }

            Widgets.EndScrollView();
        }

        private void DrawGreetingRightPanel(Rect rightRect, NovelGreetingDef def)
        {
            if (!ReferenceEquals(trackedGreetingDef, def))
            {
                trackedGreetingDef = def;
                ClearGreetingCardState();
                lastGreetingsFormHeight = 0f;
            }

            if (draggingGreetingIndex >= def.greetings.Count)
                draggingGreetingIndex = draggingGreetingDropIndex = -1;

            const float pad = 10f;
            Rect formOut = new Rect(rightRect.x + pad, rightRect.y + pad, rightRect.width - pad * 2f, rightRect.height - pad * 2f);
            Rect formView = new Rect(0f, 0f, formOut.width - 18f, Mathf.Max(formOut.height, lastGreetingsFormHeight));
            Widgets.BeginScrollView(formOut, ref rightFormScroll, formView);

            var flow = new VerticalFlow(0f, formView.width, startY: 0f, defaultSpacing: DefaultVerticalSpacing);

            Rect defRow = flow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButtonRight(formView.width, defRow.y, "RimNovel.Editor.Common.Delete", out Rect delRect, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Greeting.DeleteGreeting"))
            {
                GlobalNovelAuthoringStore.GreetingDefs.RemoveAt(selectedGreetingDefIndex);
                selectedGreetingDefIndex = Mathf.Clamp(selectedGreetingDefIndex, 0, Math.Max(0, GlobalNovelAuthoringStore.GreetingDefs.Count - 1));
                ClearGreetingCardState();
                lastGreetingsFormHeight = 0f;
                GlobalNovelAuthoringStore.SaveToDisk();
                Widgets.EndScrollView();
                return;
            }

            if (AutoSizedWidgets.LocButtonRight(delRect.x - DefaultVerticalSpacing * 2f, defRow.y, "RimNovel.Editor.Greeting.ExportGreeting", out Rect expRect, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Greeting.ExportGreeting"))
                ExportGreetingAndNotify(def);

            Rect defLabel = AutoSizedWidgets.LocLabel(new Vector2(0f, defRow.y), "RimNovel.Editor.Greeting.DefName", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Greeting.DefName", isInlineLabel: true);
            Rect defFieldRect = new Rect(defLabel.xMax + DefaultVerticalSpacing * 2f, defRow.y, Mathf.Max(0f, expRect.x - DefaultVerticalSpacing * 3f - defLabel.xMax), DefaultRowHeight);
            def.defName = Widgets.TextField(defFieldRect, def.defName ?? string.Empty);
            TooltipHandler.TipRegion(defFieldRect, "RimNovel.Editor.Greeting.DefName".Translate());

            Rect metaRow = flow.Next(DefaultRowHeight);
            Rect storyLabel = AutoSizedWidgets.LocLabel(new Vector2(0f, metaRow.y), "RimNovel.Editor.Greeting.Story", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Greeting.Story", isInlineLabel: true);
            DrawStoryDefDropdown(new Vector2(storyLabel.xMax + DefaultVerticalSpacing * 2f, metaRow.y), def.storyDefName, "RimNovel.Editor.Greeting.Story", d => def.storyDefName = d);

            DrawGreetingEntryCards(ref flow, def);

            if (Event.current.type == EventType.Repaint)
                lastGreetingsFormHeight = flow.CurrentY;

            Widgets.EndScrollView();
        }

        private void DrawGreetingEntryCards(ref VerticalFlow flow, NovelGreetingDef def)
        {
            List<NovelGreetingEntry> greetings = def.greetings;
            for (int i = greetings.Count - 1; i >= 0; i--)
                if (greetings[i] == null) greetings.RemoveAt(i);

            Rect headerRow = flow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButtonRight(headerRow.xMax, headerRow.y, "RimNovel.Editor.Common.Add", out Rect addBtnRect, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Greeting.Text"))
            {
                greetings.Add(new NovelGreetingEntry
                {
                    textKey = string.Empty,
                    alignmentRange = new FloatRange(-100f, 100f)
                });
                expandedGreetingIndices.Add(greetings.Count - 1);
                draggingGreetingIndex = draggingGreetingDropIndex = -1;
            }

            AutoSizedWidgets.LocLabel(
                new Vector2(headerRow.x, headerRow.y),
                "RimNovel.Editor.Greeting.Defs",
                height: DefaultRowHeight,
                tipLocKey: "RimNovel.Editor.Greeting.Defs",
                maxWidth: Mathf.Max(0f, addBtnRect.x - DefaultVerticalSpacing * 3f));

            float cardsStartY = flow.CurrentY;
            var cardBoxes = new List<Rect>(greetings.Count);
            for (int i = 0; i < greetings.Count; i++)
                cardBoxes.Add(flow.Next(GetGreetingCardHeight(expandedGreetingIndices.Contains(i))));

            UpdateDragReorder(greetings, cardBoxes, ref draggingGreetingIndex, ref draggingGreetingDropIndex, MoveGreeting);

            for (int i = 0; i < greetings.Count; i++)
                if (!DrawGreetingEntryCard(greetings, i, cardBoxes[i])) break;

            if (draggingGreetingIndex >= 0 && draggingGreetingIndex < greetings.Count)
            {
                string previewText = greetings[draggingGreetingIndex]?.textKey ?? string.Empty;
                if (previewText.Length > 48) previewText = previewText[..48] + "...";
                FloatRange range = greetings[draggingGreetingIndex].alignmentRange;
                DrawDragOverlay(
                    flow.Width,
                    cardsStartY,
                    cardBoxes,
                    draggingGreetingIndex,
                    draggingGreetingDropIndex,
                    draggingGreetingPointerOffset.y,
                    $"#{draggingGreetingIndex + 1}  ({range.min:0.##}~{range.max:0.##})  {previewText}",
                    DefaultRowHeight + DefaultVerticalSpacing * 2f);
            }
        }

        private bool DrawGreetingEntryCard(List<NovelGreetingEntry> greetings, int i, Rect cardRect)
        {
            NovelGreetingEntry entry = greetings[i];
            bool isExpanded = expandedGreetingIndices.Contains(i);
            bool isDraggingThis = i == draggingGreetingIndex;
            Event ev = Event.current;

            Widgets.DrawBoxSolidWithOutline(
                cardRect,
                isDraggingThis ? DragCardBgColor : CardBgColor,
                isDraggingThis ? DragCardBorderColor : CardBorderColor,
                isDraggingThis ? 2 : 1);

            float cx = cardRect.x + DefaultVerticalSpacing * 4f;
            float cw = cardRect.width - DefaultVerticalSpacing * 8f;
            var cardFlow = new VerticalFlow(cx, cw, cardRect.y + CardPaddingTop, defaultSpacing: DefaultVerticalSpacing);

            Rect headerRect = cardFlow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButtonRight(headerRect.xMax, headerRect.y, "RimNovel.Editor.Common.Remove", out Rect rmBtnRect, height: DefaultRowHeight))
            {
                if (draggingGreetingIndex == i) draggingGreetingIndex = draggingGreetingDropIndex = -1;
                greetings.RemoveAt(i);
                expandedGreetingIndices.Clear();
                return false;
            }

            Rect dragHandleRect = new Rect(headerRect.x, headerRect.y, DefaultRowHeight, DefaultRowHeight);
            Widgets.DrawBoxSolidWithOutline(dragHandleRect, DragHandleBgColor, DragHandleBorderColor, 1);
            AutoSizedWidgets.LocLabel(new Vector2(dragHandleRect.x + DefaultVerticalSpacing * 2f, dragHandleRect.y), "≡", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.LineDrag", maxWidth: DefaultRowHeight);
            if (ev.type == EventType.MouseDown && ev.button == 0 && dragHandleRect.Contains(ev.mousePosition))
            {
                draggingGreetingIndex = draggingGreetingDropIndex = i;
                draggingGreetingPointerOffset = ev.mousePosition - cardRect.position;
                ev.Use();
            }

            string idxText = $"#{i + 1}";
            float idxLblW = AutoSizedWidgets.MeasureWidth(idxText, hasArrowOrSymbol: true);
            float idxX = dragHandleRect.xMax + DefaultVerticalSpacing * 2f;
            AutoSizedWidgets.LabelWithWidth(new Vector2(idxX, headerRect.y), idxText, idxLblW, height: DefaultRowHeight);

            string foldLabel = isExpanded ? "▾ Details" : "▸ Details";
            float foldX = idxX + idxLblW + DefaultVerticalSpacing * 2f;
            float foldW = Mathf.Max(0f, Mathf.Min(AutoSizedWidgets.MeasureWidth(foldLabel, hasArrowOrSymbol: true), rmBtnRect.x - DefaultVerticalSpacing * 2f - foldX));
            if (AutoSizedWidgets.ButtonWithWidth(new Vector2(foldX, headerRect.y), foldLabel, foldW, DefaultRowHeight, out _))
            {
                if (isExpanded) expandedGreetingIndices.Remove(i);
                else expandedGreetingIndices.Add(i);
            }

            string metaSummary = $"({entry.alignmentRange.min:0.##}~{entry.alignmentRange.max:0.##})";
            float metaX = foldX + foldW + DefaultVerticalSpacing * 3f;
            float metaW = Mathf.Max(0f, rmBtnRect.x - DefaultVerticalSpacing * 2f - metaX);
            if (metaW > 20f)
                AutoSizedWidgets.LabelWithWidth(new Vector2(metaX, headerRect.y), metaSummary, metaW, height: DefaultRowHeight);

            Rect lineTextRect = cardFlow.Next(isExpanded ? GreetingLineAreaHeight : DefaultRowHeight);
            entry.textKey = isExpanded
                ? Widgets.TextArea(lineTextRect, entry.textKey ?? string.Empty)
                : Widgets.TextField(lineTextRect, entry.textKey ?? string.Empty);
            ApplyOptionalTip(lineTextRect, "RimNovel.Editor.Greeting.Text");

            if (isExpanded)
            {
                Rect rangeRow = cardFlow.Next(DefaultRowHeight);
                Rect rangeLbl = AutoSizedWidgets.LocLabel(new Vector2(rangeRow.x, rangeRow.y), "RimNovel.Editor.Greeting.AlignmentRange", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Greeting.AlignmentRange", isInlineLabel: true);
                entry.alignmentRange = DrawFloatRangeRow(rangeLbl.xMax + DefaultVerticalSpacing * 2f, rangeRow.y, 0f, string.Empty, entry.alignmentRange);
            }

            return true;
        }

        private void ClearGreetingCardState()
        {
            expandedGreetingIndices.Clear();
            draggingGreetingIndex = draggingGreetingDropIndex = -1;
        }

        private void MoveGreeting(List<NovelGreetingEntry> greetings, int fromIndex, int toIndex)
        {
            if (greetings == null || fromIndex < 0 || fromIndex >= greetings.Count) return;
            int target = Mathf.Clamp(toIndex, 0, greetings.Count - 1);
            if (fromIndex == target) return;
            MoveItem(greetings, fromIndex, target);

            if (expandedGreetingIndices.Count == 0) return;
            List<int> remapped = expandedGreetingIndices
                .Where(oldIdx => oldIdx >= 0 && oldIdx < greetings.Count)
                .Select(oldIdx => oldIdx == fromIndex ? target
                    : fromIndex < target && oldIdx > fromIndex && oldIdx <= target ? oldIdx - 1
                    : target < fromIndex && oldIdx >= target && oldIdx < fromIndex ? oldIdx + 1
                    : oldIdx)
                .Distinct()
                .ToList();
            expandedGreetingIndices.Clear();
            foreach (int idx in remapped) expandedGreetingIndices.Add(idx);
        }

        private static float GetGreetingCardHeight(bool isExpanded)
        {
            if (!isExpanded)
                return CardPaddingTop + DefaultRowHeight * 2f + DefaultVerticalSpacing + CardPaddingBottom;

            return CardPaddingTop
                + DefaultRowHeight // header
                + DefaultVerticalSpacing + GreetingLineAreaHeight
                + DefaultVerticalSpacing + DefaultRowHeight // alignment range
                + CardPaddingBottom;
        }

        private static NovelGreetingDef CreateGreetingDef(string rawStoryDefName)
        {
            string cleanStoryDef = rawStoryDefName?.Trim() ?? string.Empty;
            string baseName = $"{(cleanStoryDef.NullOrEmpty() ? "Story" : cleanStoryDef)}_GreetingDef_{GlobalNovelAuthoringStore.GreetingDefs.Count + 1}";

            string uniqueDefName = baseName;
            int suffix = 1;
            while (GlobalNovelAuthoringStore.GreetingDefs.Any(p => p != null && string.Equals(p.defName, uniqueDefName, StringComparison.OrdinalIgnoreCase)) ||
                   DefDatabase<NovelGreetingDef>.GetNamedSilentFail(uniqueDefName) != null)
                uniqueDefName = $"{baseName}_{suffix++}";

            var greeting = new NovelGreetingDef
            {
                defName = uniqueDefName,
                label = uniqueDefName,
                storyDefName = cleanStoryDef,
                greetings =
                [
                    new NovelGreetingEntry
                    {
                        textKey = "{TARGET} greets {PAWN}. Weather: {Settlement_Weather}, Temp: {Settlement_Tmp}°C.",
                        alignmentRange = new FloatRange(-100f, 100f)
                    }
                ]
            };

            GlobalNovelAuthoringStore.GreetingDefs.Add(greeting);
            if (!cleanStoryDef.NullOrEmpty()) GlobalNovelAuthoringStore.GetOrCreateStoryDef(cleanStoryDef);
            return greeting;
        }

        private static void ExportGreetingAndNotify(NovelGreetingDef greeting)
        {
            string exportedPath = NovelGreetingDefExporter.ExportToFile(greeting);
            GlobalNovelAuthoringStore.SaveToDisk();
            Messages.Message("RimNovel.Editor.Greeting.ExportedMessage".Translate(greeting?.defName ?? string.Empty, exportedPath), MessageTypeDefOf.TaskCompletion, false);
        }
    }
}
