using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    // Reactions tab: edits NovelReactionDef entries with collapsible, draggable reaction line cards.
    public partial class Window_NovelEditor
    {
        private const float ReactionListRowHeight = DefaultRowHeight * 2f;
        private const float ReactionListRowStride = ReactionListRowHeight + DefaultVerticalSpacing;
        private const float ReactionLineAreaHeight = DefaultRowHeight * 2f;

        private readonly HashSet<int> expandedReactionIndices = [];
        private readonly Dictionary<NovelReactionEntry, string> reactionIncidentCategoryInputBufs = [];
        private readonly Dictionary<NovelReactionEntry, string> reactionQuestScriptInputBufs = [];

        private NovelReactionDef trackedReactionDef;
        private int draggingReactionIndex = -1;
        private int draggingReactionDropIndex = -1;
        private Vector2 draggingReactionPointerOffset;

        private void DrawReactionsTab(Rect rect)
        {
            Rect leftRect = new Rect(rect.x, rect.y, 280f, rect.height);
            Rect rightRect = new Rect(rect.x + 280f + DefaultVerticalSpacing * 4f, rect.y, rect.width - (280f + DefaultVerticalSpacing * 4f), rect.height);

            Widgets.DrawBoxSolidWithOutline(leftRect, PanelBgColor, PanelBorderColor, 1);
            Widgets.DrawBoxSolidWithOutline(rightRect, PanelBgColor, PanelBorderColor, 1);

            List<NovelReactionDef> defs = GlobalNovelAuthoringStore.ReactionDefs;
            DrawReactionLeftPanel(leftRect, defs);

            if (defs.Count == 0) return;
            selectedReactionDefIndex = Mathf.Clamp(selectedReactionDefIndex, 0, defs.Count - 1);
            NovelReactionDef currentDef = defs[selectedReactionDefIndex];
            if (currentDef == null) return;
            currentDef.reactions ??= [];

            DrawReactionRightPanel(rightRect, currentDef);
        }

        private void DrawReactionLeftPanel(Rect leftRect, List<NovelReactionDef> defs)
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

                defs.Add(new NovelReactionDef
                {
                    defName = $"ReactionDef_{defs.Count + 1}",
                    storyDefName = storyName,
                    fixedName = storyName,
                    requireStoryPawn = true,
                    reactions = []
                });
                selectedReactionDefIndex = defs.Count - 1;
                ClearReactionCardState();
                lastReactionsFormHeight = 0f;
                GlobalNovelAuthoringStore.SaveToDisk();
            }

            Rect listOut = new Rect(leftRect.x + pad, flow.CurrentY, btnW, Mathf.Max(DefaultRowHeight, leftRect.yMax - flow.CurrentY - pad));
            Rect listView = new Rect(0f, 0f, listOut.width - 18f, Mathf.Max(listOut.height, defs.Count * ReactionListRowStride));
            Widgets.BeginScrollView(listOut, ref leftListScroll, listView);
            var listFlow = new VerticalFlow(0f, listView.width, startY: 0f, defaultSpacing: DefaultVerticalSpacing);
            for (int i = 0; i < defs.Count; i++)
            {
                NovelReactionDef item = defs[i];
                if (item == null) continue;
                Rect row = listFlow.Next(ReactionListRowHeight);
                if (i == selectedReactionDefIndex) Widgets.DrawBoxSolid(row, SelectedListItemBgColor);
                string defTitle = item.defName.NullOrEmpty() ? "Unnamed" : item.defName;
                string storyTitle = item.storyDefName.NullOrEmpty() ? "None" : item.storyDefName;
                if (Widgets.ButtonText(row, $"{defTitle} [{storyTitle}]", drawBackground: false))
                {
                    selectedReactionDefIndex = i;
                    ClearReactionCardState();
                    lastReactionsFormHeight = 0f;
                }
                string ruleTip = "RimNovel.Editor.Reaction.ReactionItem.Tip".Translate(defTitle, storyTitle, (item.reactions?.Count ?? 0).ToString());
                if (!ruleTip.NullOrEmpty()) TooltipHandler.TipRegion(row, ruleTip);
            }
            Widgets.EndScrollView();
        }

        private void DrawReactionRightPanel(Rect rightRect, NovelReactionDef def)
        {
            if (!ReferenceEquals(trackedReactionDef, def))
            {
                trackedReactionDef = def;
                ClearReactionCardState();
                lastReactionsFormHeight = 0f;
            }

            if (draggingReactionIndex >= def.reactions.Count)
                draggingReactionIndex = draggingReactionDropIndex = -1;

            const float pad = 10f;
            Rect formOut = new Rect(rightRect.x + pad, rightRect.y + pad, rightRect.width - pad * 2f, rightRect.height - pad * 2f);
            Rect formView = new Rect(0f, 0f, formOut.width - 18f, Mathf.Max(formOut.height, lastReactionsFormHeight));
            Widgets.BeginScrollView(formOut, ref rightFormScroll, formView);

            var flow = new VerticalFlow(0f, formView.width, startY: 0f, defaultSpacing: DefaultVerticalSpacing);

            Rect defRow = flow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButtonRight(formView.width, defRow.y, "RimNovel.Editor.Common.Delete", out Rect delRect, height: DefaultRowHeight))
            {
                GlobalNovelAuthoringStore.ReactionDefs.RemoveAt(selectedReactionDefIndex);
                selectedReactionDefIndex = Mathf.Clamp(selectedReactionDefIndex, 0, Math.Max(0, GlobalNovelAuthoringStore.ReactionDefs.Count - 1));
                ClearReactionCardState();
                lastReactionsFormHeight = 0f;
                GlobalNovelAuthoringStore.SaveToDisk();
                Widgets.EndScrollView();
                return;
            }

            if (AutoSizedWidgets.LocButtonRight(delRect.x - DefaultVerticalSpacing * 2f, defRow.y, "RimNovel.Editor.Reaction.ExportReaction", out Rect expRect, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Reaction.ExportReaction"))
                ExportReactionAndNotify(def);

            Rect defLabel = AutoSizedWidgets.LocLabel(new Vector2(0f, defRow.y), "RimNovel.Editor.Reaction.DefName", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Reaction.DefName", isInlineLabel: true);
            Rect defFieldRect = new Rect(defLabel.xMax + DefaultVerticalSpacing * 2f, defRow.y, Mathf.Max(0f, expRect.x - DefaultVerticalSpacing * 3f - defLabel.xMax), DefaultRowHeight);
            def.defName = Widgets.TextField(defFieldRect, def.defName ?? string.Empty);
            TooltipHandler.TipRegion(defFieldRect, "RimNovel.Editor.Reaction.DefName".Translate());

            Rect metaRow = flow.Next(DefaultRowHeight);
            Rect storyLabel = AutoSizedWidgets.LocLabel(new Vector2(0f, metaRow.y), "RimNovel.Editor.Reaction.Story", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Reaction.Story", isInlineLabel: true);
            Rect storyMenuRect = DrawStoryDefDropdown(new Vector2(storyLabel.xMax + DefaultVerticalSpacing * 2f, metaRow.y), def.storyDefName, "RimNovel.Editor.Reaction.Story", d => def.storyDefName = d);

            AutoSizedWidgets.LocCheckbox(
                new Vector2(storyMenuRect.xMax + DefaultVerticalSpacing * 4f, metaRow.y),
                "RimNovel.Editor.Reaction.RequireStoryPawn",
                ref def.requireStoryPawn,
                height: DefaultRowHeight,
                tipLocKey: "RimNovel.Editor.Reaction.RequireStoryPawn");

            flow.LabeledTextField("RimNovel.Editor.Reaction.FixedName", "RimNovel.Editor.Reaction.FixedName", ref def.fixedName);

            DrawReactionEntryCards(ref flow, def, GlobalNovelAuthoringStore.StoryDefs.FirstOrDefault(s => s?.defName == def.storyDefName));

            if (Event.current.type == EventType.Repaint)
                lastReactionsFormHeight = flow.CurrentY;

            Widgets.EndScrollView();
        }

        private void DrawReactionEntryCards(ref VerticalFlow flow, NovelReactionDef def, NovelStoryDef matchingStory)
        {
            List<NovelReactionEntry> reactions = def.reactions;
            for (int i = reactions.Count - 1; i >= 0; i--)
                if (reactions[i] == null) reactions.RemoveAt(i);

            Rect headerRow = flow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButtonRight(headerRow.xMax, headerRow.y, "RimNovel.Editor.Common.Add", out Rect addBtnRect, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Reaction.Line"))
            {
                reactions.Add(new NovelReactionEntry
                {
                    textKey = string.Empty,
                    alignmentRange = new FloatRange(-100f, 100f),
                    cooldownTicks = 2500,
                    triggerType = NovelReactionTriggerType.OnIncidentFired,
                    incidentCategoryDef = [],
                    questScriptDefName = []
                });
                expandedReactionIndices.Add(reactions.Count - 1);
                draggingReactionIndex = draggingReactionDropIndex = -1;
            }

            AutoSizedWidgets.LocLabel(
                new Vector2(headerRow.x, headerRow.y),
                "RimNovel.Editor.Reaction.Line",
                height: DefaultRowHeight,
                tipLocKey: "RimNovel.Editor.Reaction.Line",
                maxWidth: Mathf.Max(0f, addBtnRect.x - DefaultVerticalSpacing * 3f));

            float cardsStartY = flow.CurrentY;
            var cardBoxes = new List<Rect>(reactions.Count);
            for (int i = 0; i < reactions.Count; i++)
                cardBoxes.Add(flow.Next(GetReactionCardHeight(reactions[i], expandedReactionIndices.Contains(i))));

            UpdateDragReorder(reactions, cardBoxes, ref draggingReactionIndex, ref draggingReactionDropIndex, MoveReaction);

            for (int i = 0; i < reactions.Count; i++)
                if (!DrawReactionEntryCard(reactions, matchingStory, i, cardBoxes[i])) break;

            if (draggingReactionIndex >= 0 && draggingReactionIndex < reactions.Count)
            {
                string previewText = reactions[draggingReactionIndex]?.textKey ?? string.Empty;
                if (previewText.Length > 48) previewText = previewText[..48] + "...";
                DrawDragOverlay(
                    flow.Width,
                    cardsStartY,
                    cardBoxes,
                    draggingReactionIndex,
                    draggingReactionDropIndex,
                    draggingReactionPointerOffset.y,
                    $"#{draggingReactionIndex + 1}  [{reactions[draggingReactionIndex].triggerType}]  {previewText}",
                    DefaultRowHeight + DefaultVerticalSpacing * 2f);
            }
        }

        private bool DrawReactionEntryCard(List<NovelReactionEntry> reactions, NovelStoryDef matchingStory, int i, Rect cardRect)
        {
            NovelReactionEntry entry = reactions[i];
            bool isExpanded = expandedReactionIndices.Contains(i);
            bool isDraggingThis = i == draggingReactionIndex;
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
                if (draggingReactionIndex == i) draggingReactionIndex = draggingReactionDropIndex = -1;
                reactionIncidentCategoryInputBufs.Remove(entry);
                reactionQuestScriptInputBufs.Remove(entry);
                reactions.RemoveAt(i);
                expandedReactionIndices.Clear();
                return false;
            }

            Rect dragHandleRect = new Rect(headerRect.x, headerRect.y, DefaultRowHeight, DefaultRowHeight);
            Widgets.DrawBoxSolidWithOutline(dragHandleRect, DragHandleBgColor, DragHandleBorderColor, 1);
            AutoSizedWidgets.LocLabel(new Vector2(dragHandleRect.x + DefaultVerticalSpacing * 2f, dragHandleRect.y), "≡", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.LineDrag", maxWidth: DefaultRowHeight);
            if (ev.type == EventType.MouseDown && ev.button == 0 && dragHandleRect.Contains(ev.mousePosition))
            {
                draggingReactionIndex = draggingReactionDropIndex = i;
                draggingReactionPointerOffset = ev.mousePosition - cardRect.position;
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
                if (isExpanded) expandedReactionIndices.Remove(i);
                else expandedReactionIndices.Add(i);
            }

            string metaSummary = $"[{entry.triggerType}] ({entry.alignmentRange.min:0.##}~{entry.alignmentRange.max:0.##}, cd:{entry.cooldownTicks})";
            float metaX = foldX + foldW + DefaultVerticalSpacing * 3f;
            float metaW = Mathf.Max(0f, rmBtnRect.x - DefaultVerticalSpacing * 2f - metaX);
            if (metaW > 20f)
                AutoSizedWidgets.LabelWithWidth(new Vector2(metaX, headerRect.y), metaSummary, metaW, height: DefaultRowHeight);

            Rect lineTextRect = cardFlow.Next(isExpanded ? ReactionLineAreaHeight : DefaultRowHeight);
            entry.textKey = isExpanded
                ? Widgets.TextArea(lineTextRect, entry.textKey ?? string.Empty)
                : Widgets.TextField(lineTextRect, entry.textKey ?? string.Empty);
            TooltipHandler.TipRegion(lineTextRect, "RimNovel.Editor.Reaction.Line".Translate());

            if (isExpanded)
                DrawExpandedReactionDetails(ref cardFlow, entry, matchingStory);

            return true;
        }

        private void DrawExpandedReactionDetails(ref VerticalFlow cardFlow, NovelReactionEntry entry, NovelStoryDef matchingStory)
        {
            Rect rangeRow = cardFlow.Next(DefaultRowHeight);
            Rect rangeLbl = AutoSizedWidgets.LocLabel(new Vector2(rangeRow.x, rangeRow.y), "RimNovel.Editor.Reaction.AlignmentRange", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Reaction.AlignmentRange", isInlineLabel: true);
            entry.alignmentRange = DrawFloatRangeRow(rangeLbl.xMax + DefaultVerticalSpacing * 2f, rangeRow.y, 0f, string.Empty, entry.alignmentRange);

            Rect cdRow = cardFlow.Next(DefaultRowHeight);
            Rect cdLbl = AutoSizedWidgets.LocLabel(new Vector2(cdRow.x, cdRow.y), "RimNovel.Editor.Reaction.CooldownTicks", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Reaction.CooldownTicks", isInlineLabel: true);
            Rect cdFieldRect = new Rect(cdLbl.xMax + DefaultVerticalSpacing * 2f, cdRow.y, 90f, DefaultRowHeight);
            if (int.TryParse(Widgets.TextField(cdFieldRect, Math.Max(0, entry.cooldownTicks).ToString())?.Trim(), out int parsedCd))
                entry.cooldownTicks = Math.Max(0, parsedCd);
            TooltipHandler.TipRegion(cdFieldRect, "RimNovel.Editor.Reaction.CooldownTicks".Translate());

            Rect portraitSlot = cardFlow.Next(PortraitRowBlockHeight);
            DrawPortraitAssetRow(
                cardFlow.X,
                cardFlow.Width,
                portraitSlot.y,
                "RimNovel.Editor.Reaction.PortraitPath",
                "RimNovel.Editor.Reaction.PortraitPath",
                entry.portraitPath,
                matchingStory,
                val => entry.portraitPath = val);

            DrawVoiceClipControlRow(cardFlow.Next(DefaultRowHeight), "RimNovel.Editor.Reaction.VoiceClip", entry.voiceClipPath, val => entry.voiceClipPath = val);

            Rect triggerSlot = cardFlow.Next(DefaultRowHeight);
            AutoSizedWidgets.LocDropdownButton(
                new Vector2(triggerSlot.x, triggerSlot.y),
                "RimNovel.Editor.Reaction.TriggerValue",
                Enum.GetValues<NovelReactionTriggerType>().Select(val => new FloatMenuOption("RimNovel.Editor.Reaction.TriggerValue".Translate(val.ToString()), () => entry.triggerType = val)),
                height: DefaultRowHeight,
                tipLocKey: "RimNovel.Editor.Reaction.Trigger",
                args: [entry.triggerType.ToString()]);

            if (entry.triggerType == NovelReactionTriggerType.OnIncidentFired)
            {
                entry.incidentCategoryDef ??= [];
                string buf = reactionIncidentCategoryInputBufs.TryGetValue(entry, out string existingIncBuf) ? existingIncBuf : string.Empty;
                Rect incidentHeader = cardFlow.Next(DefaultRowHeight, 0f);
                AutoSizedWidgets.LocLabel(new Vector2(incidentHeader.x, incidentHeader.y), "RimNovel.Editor.Reaction.IncidentCategory", height: incidentHeader.height, tipLocKey: "RimNovel.Editor.Reaction.IncidentCategory", isInlineLabel: false, maxWidth: cardFlow.Width);
                cardFlow.CurrentY = DrawDefList(
                    cardFlow.X, cardFlow.Width, cardFlow.CurrentY, "RimNovel.Editor.Reaction.IncidentCategory",
                    ref buf, entry.incidentCategoryDef, "RimNovel.Editor.Common.None",
                    layout: ReactionTriggerListBodyLayout);
                reactionIncidentCategoryInputBufs[entry] = buf;
            }

            if (IsQuestTrigger(entry.triggerType))
            {
                entry.questScriptDefName ??= [];
                string buf = reactionQuestScriptInputBufs.TryGetValue(entry, out string existingQuestBuf) ? existingQuestBuf : string.Empty;
                Rect questHeader = cardFlow.Next(DefaultRowHeight, 0f);
                AutoSizedWidgets.LocLabel(new Vector2(questHeader.x, questHeader.y), "RimNovel.Editor.Reaction.QuestScript", height: questHeader.height, tipLocKey: "RimNovel.Editor.Reaction.QuestScript", isInlineLabel: false, maxWidth: cardFlow.Width);
                cardFlow.CurrentY = DrawDefList(
                    cardFlow.X, cardFlow.Width, cardFlow.CurrentY, "RimNovel.Editor.Reaction.QuestScript",
                    ref buf, entry.questScriptDefName, "RimNovel.Editor.Common.None",
                    layout: ReactionTriggerListBodyLayout);
                reactionQuestScriptInputBufs[entry] = buf;
            }
        }

        private void ClearReactionCardState()
        {
            expandedReactionIndices.Clear();
            reactionIncidentCategoryInputBufs.Clear();
            reactionQuestScriptInputBufs.Clear();
            draggingReactionIndex = draggingReactionDropIndex = -1;
        }

        private void MoveReaction(List<NovelReactionEntry> reactions, int fromIndex, int toIndex)
        {
            if (reactions == null || fromIndex < 0 || fromIndex >= reactions.Count) return;
            int target = Mathf.Clamp(toIndex, 0, reactions.Count - 1);
            if (fromIndex == target) return;
            MoveItem(reactions, fromIndex, target);

            if (expandedReactionIndices.Count == 0) return;
            List<int> remapped = expandedReactionIndices
                .Where(oldIdx => oldIdx >= 0 && oldIdx < reactions.Count)
                .Select(oldIdx => oldIdx == fromIndex ? target
                    : fromIndex < target && oldIdx > fromIndex && oldIdx <= target ? oldIdx - 1
                    : target < fromIndex && oldIdx >= target && oldIdx < fromIndex ? oldIdx + 1
                    : oldIdx)
                .Distinct()
                .ToList();
            expandedReactionIndices.Clear();
            foreach (int idx in remapped) expandedReactionIndices.Add(idx);
        }

        private static float GetReactionCardHeight(NovelReactionEntry entry, bool isExpanded)
        {
            if (!isExpanded || entry == null)
                return CardPaddingTop + DefaultRowHeight * 2f + DefaultVerticalSpacing + CardPaddingBottom;

            float height = CardPaddingTop
                + DefaultRowHeight // header
                + DefaultVerticalSpacing + ReactionLineAreaHeight
                + DefaultVerticalSpacing + DefaultRowHeight // range
                + DefaultVerticalSpacing + DefaultRowHeight // cooldown
                + DefaultVerticalSpacing + PortraitRowBlockHeight
                + DefaultVerticalSpacing + DefaultRowHeight // voice
                + DefaultVerticalSpacing + DefaultRowHeight // trigger dropdown
                + CardPaddingBottom;

            if (entry.triggerType == NovelReactionTriggerType.OnIncidentFired)
            {
                int count = entry.incidentCategoryDef?.Count(d => d != null && !d.defName.NullOrEmpty()) ?? 0;
                height += DefaultVerticalSpacing
                    + DefaultRowHeight // header (gapAfter: 0f)
                    + (DefaultRowHeight + DefaultVerticalSpacing) // input row
                    + count * (DefaultRowHeight + DefaultVerticalSpacing);
            }

            if (IsQuestTrigger(entry.triggerType))
            {
                int count = entry.questScriptDefName?.Count(d => d != null && !d.defName.NullOrEmpty()) ?? 0;
                height += DefaultVerticalSpacing
                    + DefaultRowHeight // header (gapAfter: 0f)
                    + (DefaultRowHeight + DefaultVerticalSpacing) // input row
                    + count * (DefaultRowHeight + DefaultVerticalSpacing);
            }

            return height;
        }

        private static void ExportReactionAndNotify(NovelReactionDef def)
        {
            if (def == null) return;
            string exportedPath = NovelReactionDefExporter.ExportToFile(def);
            GlobalNovelAuthoringStore.SaveToDisk();
            Messages.Message("RimNovel.Editor.Reaction.ExportedMessage".Translate(def.defName ?? string.Empty, exportedPath), MessageTypeDefOf.TaskCompletion, false);
        }

        private static bool IsQuestTrigger(NovelReactionTriggerType triggerType) =>
            triggerType is NovelReactionTriggerType.OnQuestFired
                or NovelReactionTriggerType.OnQuestActive
                or NovelReactionTriggerType.OnQuestSucceed
                or NovelReactionTriggerType.OnQuestFail;
    }
}
