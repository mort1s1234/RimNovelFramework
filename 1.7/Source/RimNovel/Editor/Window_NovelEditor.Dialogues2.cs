using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    // Dialogues tab (Cards): collapsible dialogue line cards, dialogue option cards, and drag-reorder helpers.
    public partial class Window_NovelEditor
    {
        private void DrawDialogueLinesList(ref VerticalFlow flow, List<NovelDialogueLine> lines, NovelStoryDef matchingStory)
        {
            Rect headerRow = flow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButtonRight(headerRow.xMax, headerRow.y, "RimNovel.Editor.Common.Add", out Rect addBtnRect, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.Line"))
            {
                lines.Add(new NovelDialogueLine());
                draggingLineIndex = draggingLineDropIndex = -1;
            }

            AutoSizedWidgets.LocLabel(new Vector2(headerRow.x, headerRow.y), "RimNovel.Editor.Dialogue.Line", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.Line", maxWidth: Mathf.Max(0f, addBtnRect.x - DefaultVerticalSpacing * 3f));

            float cardsStartY = flow.CurrentY;
            var lineBoxes = new List<Rect>(lines.Count);
            for (int i = 0; i < lines.Count; i++)
                lineBoxes.Add(flow.Next(GetLineCardHeight(lines[i], expandedLineIndices.Contains(i))));
            UpdateDragReorder(lines, lineBoxes, ref draggingLineIndex, ref draggingLineDropIndex, MoveLine);

            for (int i = 0; i < lines.Count; i++)
                if (!DrawDialogueLineCard(lines, matchingStory, i, lineBoxes[i])) break;

            if (draggingLineIndex >= 0 && draggingLineIndex < lines.Count)
            {
                string previewText = lines[draggingLineIndex]?.textKey ?? string.Empty;
                if (previewText.Length > 48) previewText = previewText[..48] + "...";
                DrawDragOverlay(flow.Width, cardsStartY, lineBoxes, draggingLineIndex, draggingLineDropIndex, draggingLinePointerOffset.y, $"#{draggingLineIndex + 1}  {previewText}", DefaultRowHeight + DefaultVerticalSpacing * 2f);
            }
        }

        private bool DrawDialogueLineCard(List<NovelDialogueLine> lines, NovelStoryDef matchingStory, int i, Rect cardRect)
        {
            NovelDialogueLine line = lines[i];
            bool isExpanded = expandedLineIndices.Contains(i);
            bool isDraggingThis = i == draggingLineIndex;
            Event ev = Event.current;

            Widgets.DrawBoxSolidWithOutline(cardRect, isDraggingThis ? DragCardBgColor : CardBgColor, isDraggingThis ? DragCardBorderColor : CardBorderColor, isDraggingThis ? 2 : 1);

            float cx = cardRect.x + DefaultVerticalSpacing * 4f;
            float cw = cardRect.width - DefaultVerticalSpacing * 8f;
            var cardFlow = new VerticalFlow(cx, cw, cardRect.y + CardPaddingTop, defaultSpacing: DefaultVerticalSpacing);

            Rect headerRect = cardFlow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButtonRight(headerRect.xMax, headerRect.y, "RimNovel.Editor.Common.Remove", out Rect rmBtnRect, height: DefaultRowHeight))
            {
                if (draggingLineIndex == i) draggingLineIndex = draggingLineDropIndex = -1;
                lines.RemoveAt(i);
                expandedLineIndices.Clear();
                return false;
            }

            Rect dragHandleRect = new Rect(headerRect.x, headerRect.y, DefaultRowHeight, DefaultRowHeight);
            Widgets.DrawBoxSolidWithOutline(dragHandleRect, DragHandleBgColor, DragHandleBorderColor, 1);
            AutoSizedWidgets.LocLabel(new Vector2(dragHandleRect.x + DefaultVerticalSpacing * 2f, dragHandleRect.y), "≡", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.LineDrag", maxWidth: DefaultRowHeight);
            if (ev.type == EventType.MouseDown && ev.button == 0 && dragHandleRect.Contains(ev.mousePosition))
            {
                draggingLineIndex = draggingLineDropIndex = i;
                draggingLinePointerOffset = ev.mousePosition - cardRect.position;
                ev.Use();
            }

            string idxText = $"#{i + 1}";
            float idxLblW = AutoSizedWidgets.MeasureWidth(idxText, hasArrowOrSymbol: true);
            float idxX = dragHandleRect.xMax + DefaultVerticalSpacing * 2f;
            AutoSizedWidgets.LabelWithWidth(new Vector2(idxX, headerRect.y), idxText, idxLblW, height: DefaultRowHeight);

            string foldLabel = isExpanded ? "▾ Details" : "▸ Details";
            float foldX = idxX + idxLblW + DefaultVerticalSpacing * 2f;
            if (AutoSizedWidgets.ButtonWithWidth(new Vector2(foldX, headerRect.y), foldLabel, Mathf.Max(0f, Mathf.Min(AutoSizedWidgets.MeasureWidth(foldLabel, hasArrowOrSymbol: true), rmBtnRect.x - DefaultVerticalSpacing * 2f - foldX)), DefaultRowHeight, out _))
            {
                if (isExpanded) expandedLineIndices.Remove(i);
                else expandedLineIndices.Add(i);
            }

            Rect lineTextRect = cardFlow.Next(DefaultRowHeight);
            line.textKey = Widgets.TextField(lineTextRect, line.textKey ?? string.Empty);
            ApplyOptionalTip(lineTextRect, "RimNovel.Editor.Dialogue.LineText");

            if (isExpanded) DrawExpandedLineDetails(ref cardFlow, cx, cw, line, matchingStory);
            return true;
        }

        private void DrawExpandedLineDetails(ref VerticalFlow cardFlow, float cx, float cw, NovelDialogueLine line, NovelStoryDef matchingStory)
        {
            Rect speakerOverrideRow = cardFlow.Next(DefaultRowHeight);
            float overrideFixedChkW = AutoSizedWidgets.MeasureLocCheckboxWidth("RimNovel.Editor.Dialogue.OverrideFixedName");
            float overrideFixedX = speakerOverrideRow.xMax - overrideFixedChkW;
            AutoSizedWidgets.LocCheckbox(new Vector2(overrideFixedX, speakerOverrideRow.y), "RimNovel.Editor.Dialogue.OverrideFixedName", ref line.overrideFixedName, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.OverrideFixedName", maxWidth: overrideFixedChkW);

            Rect fixedLbl = AutoSizedWidgets.LocLabel(new Vector2(speakerOverrideRow.x, speakerOverrideRow.y), "RimNovel.Editor.Dialogue.FixedName", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.FixedName", isInlineLabel: true);
            Rect fixedFieldRect = new Rect(fixedLbl.xMax + DefaultVerticalSpacing * 2f, speakerOverrideRow.y, Mathf.Max(0f, overrideFixedX - DefaultVerticalSpacing * 3f - (fixedLbl.xMax + DefaultVerticalSpacing * 2f)), DefaultRowHeight);
            line.fixedName = Widgets.TextField(fixedFieldRect, line.fixedName ?? string.Empty);
            TooltipHandler.TipRegion(fixedFieldRect, "RimNovel.Editor.Dialogue.FixedName".Translate());

            Rect condRow = cardFlow.Next(DefaultRowHeight);
            EditorLineConditionKind condKind = GetLineConditionKind(line.condition);
            Rect condLbl = AutoSizedWidgets.LocLabel(new Vector2(condRow.x, condRow.y), "RimNovel.Editor.Dialogue.LineCondition", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.LineCondition", isInlineLabel: true);
            Rect condBtnRect = AutoSizedWidgets.LocDropdownButton(
                new Vector2(condLbl.xMax + DefaultVerticalSpacing * 2f, condRow.y),
                "RimNovel.Editor.Dialogue.LineConditionValue",
                Enum.GetValues<EditorLineConditionKind>().Select(val => new FloatMenuOption("RimNovel.Editor.Dialogue.LineConditionValue".Translate(val.ToString()), () =>
                {
                    if (GetLineConditionKind(line.condition) != val) line.condition = CreateLineCondition(val, line.condition);
                })),
                height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.LineCondition", args: [condKind.ToString()]);

            float detailX = condBtnRect.xMax + DefaultVerticalSpacing * 4f;
            if (line.condition is LineAlignmentRange rangeCond)
            {
                Rect rangeRect = new Rect(detailX, condRow.y, Mathf.Max(0f, condRow.xMax - detailX), DefaultRowHeight);
                rangeCond.range = DrawFloatRangeRow(detailX, condRow.y, 0f, "RimNovel.Editor.Dialogue.ReqRange", rangeCond.range);
                ApplyOptionalTip(rangeRect, "RimNovel.Editor.Dialogue.LineAlignmentRange");
            }
            else if (line.condition is LineAlignmentTier tierCond)
            {
                Rect tierLbl = AutoSizedWidgets.LocLabel(new Vector2(detailX, condRow.y), "RimNovel.Editor.Dialogue.LineTier", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.LineTier", isInlineLabel: true);
                AutoSizedWidgets.LocDropdownButton(
                    new Vector2(tierLbl.xMax + DefaultVerticalSpacing * 2f, condRow.y), tierCond.tier.ToString(),
                    Enum.GetValues<AlignmentTier>().Select(t => new FloatMenuOption(t.ToString(), () => tierCond.tier = t)),
                    height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.LineTier", maxWidth: Mathf.Max(0f, condRow.xMax - (tierLbl.xMax + DefaultVerticalSpacing * 2f)));
            }

            DrawVoiceClipControlRow(cardFlow.Next(DefaultRowHeight), "RimNovel.Editor.Dialogue.VoiceClip", line.voiceClipPath, val => line.voiceClipPath = val);

            Rect portraitFlagsRow = cardFlow.Next(DefaultRowHeight);
            float hideChkW = Mathf.Min(cw, AutoSizedWidgets.MeasureLocCheckboxWidth("RimNovel.Editor.Dialogue.HidePortrait", maxWidth: cw));
            AutoSizedWidgets.LocCheckbox(new Vector2(cx, portraitFlagsRow.y), "RimNovel.Editor.Dialogue.HidePortrait", ref line.hidePortrait, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.HidePortrait");
            if (line.hidePortrait) return;

            float overrideX = cx + hideChkW + DefaultVerticalSpacing * 4f;
            if (portraitFlagsRow.xMax > overrideX)
                AutoSizedWidgets.LocCheckbox(new Vector2(overrideX, portraitFlagsRow.y), "RimNovel.Editor.Dialogue.OverridePortraitPath", ref line.overridePortraitPath, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.OverridePortraitPath");

            Rect shakeBlock = cardFlow.Next(TwoRowBlockHeight);
            var shakeFlow = new VerticalFlow(shakeBlock.x, shakeBlock.width, shakeBlock.y, defaultSpacing: DefaultVerticalSpacing);
            Rect shakeLblRow = shakeFlow.Next(DefaultRowHeight);
            Rect shakeValRow = shakeFlow.Next(DefaultRowHeight);

            float shakeColW = (cw - DefaultVerticalSpacing * 4f) * 0.5f;
            AutoSizedWidgets.LocLabel(new Vector2(shakeLblRow.x, shakeLblRow.y), "RimNovel.Editor.Dialogue.ShakeIntensity", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.ShakeIntensity", maxWidth: shakeColW);
            line.portraitShakeIntensity = DrawClampedFloatField(new Rect(shakeValRow.x, shakeValRow.y, shakeColW, DefaultRowHeight), line.portraitShakeIntensity, "RimNovel.Editor.Dialogue.ShakeIntensity", 0f);

            float rightShakeX = shakeLblRow.x + shakeColW + DefaultVerticalSpacing * 4f;
            AutoSizedWidgets.LocLabel(new Vector2(rightShakeX, shakeLblRow.y), "RimNovel.Editor.Dialogue.ShakeDuration", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.ShakeDuration", maxWidth: shakeColW);
            line.portraitShakeDuration = DrawClampedFloatField(new Rect(rightShakeX, shakeValRow.y, shakeColW, DefaultRowHeight), line.portraitShakeDuration, "RimNovel.Editor.Dialogue.ShakeDuration", 0f);

            DrawPortraitAssetRow(cx, cw, cardFlow.Next(PortraitRowBlockHeight).y, "RimNovel.Editor.Dialogue.PortraitDefault", "RimNovel.Editor.Dialogue.PortraitDefault", line.portraitPath, matchingStory, val => line.portraitPath = val);
            DrawPortraitAssetRow(cx, cw, cardFlow.Next(PortraitRowBlockHeight).y, "RimNovel.Editor.Dialogue.PortraitLow", "RimNovel.Editor.Dialogue.PortraitLow", line.lowAlignmentPortraitPath, matchingStory, val => line.lowAlignmentPortraitPath = val);
            DrawPortraitAssetRow(cx, cw, cardFlow.Next(PortraitRowBlockHeight).y, "RimNovel.Editor.Dialogue.PortraitHigh", "RimNovel.Editor.Dialogue.PortraitHigh", line.highAlignmentPortraitPath, matchingStory, val => line.highAlignmentPortraitPath = val);
        }

        private void DrawDialogueOptionsList(ref VerticalFlow flow, NovelDialogueDef dlg)
        {
            List<NovelDialogueOption> options = dlg.options;
            float optionsStartY = flow.CurrentY;
            var optBoxes = new List<Rect>(options.Count);
            foreach (NovelDialogueOption opt in options)
                optBoxes.Add(flow.Next(GetOptionCardHeight(opt)));
            UpdateDragReorder(options, optBoxes, ref draggingOptionIndex, ref draggingOptionDropIndex, MoveItem);

            for (int i = 0; i < options.Count; i++)
                if (!DrawDialogueOptionCard(options, i, optBoxes[i])) break;

            if (draggingOptionIndex >= 0 && draggingOptionIndex < options.Count)
            {
                string optTitle = "RimNovel.Editor.Dialogue.MovingOption".Translate((draggingOptionIndex + 1).ToString(), options[draggingOptionIndex]?.textKey ?? string.Empty).ToString();
                DrawDragOverlay(flow.Width, optionsStartY, optBoxes, draggingOptionIndex, draggingOptionDropIndex, draggingOptionPointerOffset.y, optTitle, DefaultRowHeight + DefaultVerticalSpacing * 2f);
            }
        }

        private bool DrawDialogueOptionCard(List<NovelDialogueOption> options, int i, Rect optBox)
        {
            NovelDialogueOption opt = options[i];
            EditorOptionActionKind currentActionKind = GetOptionActionKind(opt.action);
            bool isDraggingThis = i == draggingOptionIndex;
            Event ev = Event.current;

            Widgets.DrawBoxSolidWithOutline(optBox, isDraggingThis ? DragCardBgColor : CardBgColor, isDraggingThis ? DragCardBorderColor : CardBorderColor, isDraggingThis ? 2 : 1);

            float cx = optBox.x + DefaultVerticalSpacing * 4f;
            float cw = optBox.width - DefaultVerticalSpacing * 8f;
            var optFlow = new VerticalFlow(cx, cw, optBox.y + CardPaddingTop, defaultSpacing: DefaultVerticalSpacing);

            // Row 1: Drag handle + Option label + Text + Remove
            Rect row1 = optFlow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButtonRight(row1.xMax, row1.y, "RimNovel.Editor.Common.Remove", out Rect optRmBtnRect, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.RemoveOption"))
            {
                if (draggingOptionIndex == i) draggingOptionIndex = draggingOptionDropIndex = -1;
                options.RemoveAt(i);
                return false;
            }

            Rect dragHandleRect = new Rect(row1.x, row1.y, DefaultRowHeight, DefaultRowHeight);
            Widgets.DrawBoxSolidWithOutline(dragHandleRect, DragHandleBgColor, DragHandleBorderColor, 1);
            AutoSizedWidgets.LocLabel(new Vector2(dragHandleRect.x + DefaultVerticalSpacing * 2f, row1.y), "≡", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.OptionDrag", maxWidth: DefaultRowHeight);
            if (ev.type == EventType.MouseDown && ev.button == 0 && dragHandleRect.Contains(ev.mousePosition))
            {
                draggingOptionIndex = draggingOptionDropIndex = i;
                draggingOptionPointerOffset = ev.mousePosition - optBox.position;
                ev.Use();
            }

            string idxArg = (i + 1).ToString();
            Rect optLbl = AutoSizedWidgets.LocLabel(new Vector2(dragHandleRect.xMax + DefaultVerticalSpacing * 2f, row1.y), "RimNovel.Editor.Dialogue.OptionLabel", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.OptionLabel", isInlineLabel: true, args: [idxArg]);
            Rect optTextRect = new Rect(optLbl.xMax + DefaultVerticalSpacing * 2f, row1.y, Mathf.Max(0f, optRmBtnRect.x - DefaultVerticalSpacing * 2f - (optLbl.xMax + DefaultVerticalSpacing * 2f)), DefaultRowHeight);
            opt.textKey = Widgets.TextField(optTextRect, opt.textKey);
            TooltipHandler.TipRegion(optTextRect, "RimNovel.Editor.Dialogue.OptionLabel".Translate(idxArg));

            // Row 2: Alignment delta + Action dropdown + Action target
            Rect row2 = optFlow.Next(DefaultRowHeight);
            float alignLblMinW = AutoSizedWidgets.MeasureMaxLocWidth(["RimNovel.Editor.Dialogue.AlignmentDelta", "RimNovel.Editor.Dialogue.ReqRange"], isInlineLabel: true);
            const float deltaFieldW = 70f;
            Rect deltaLbl = AutoSizedWidgets.LocLabel(new Vector2(row2.x, row2.y), "RimNovel.Editor.Dialogue.AlignmentDelta", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.AlignmentDelta", isInlineLabel: true, minWidth: alignLblMinW);
            float deltaFieldX = deltaLbl.xMax + DefaultVerticalSpacing * 2f;
            opt.alignmentChange = DrawClampedFloatField(new Rect(deltaFieldX, row2.y, deltaFieldW, DefaultRowHeight), opt.alignmentChange, "RimNovel.Editor.Dialogue.AlignmentDelta", -100f, 100f);

            Rect actionBtnRect = AutoSizedWidgets.LocDropdownButton(
                new Vector2(deltaFieldX + deltaFieldW + DefaultVerticalSpacing * 4f, row2.y),
                "RimNovel.Editor.Dialogue.ActionValue",
                Enum.GetValues<EditorOptionActionKind>().Select(val => new FloatMenuOption("RimNovel.Editor.Dialogue.ActionValue".Translate(val.ToString()), () => ApplyOptionActionKind(opt, val))),
                height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.Action", args: [currentActionKind.ToString()]);

            if (currentActionKind == EditorOptionActionKind.Back)
            {
                DrawDialogueOptionIconRow(optFlow.Next(OptionIconRowHeight), ref opt.iconPath);
                return true;
            }

            DrawDialogueOptionActionTarget(row2, actionBtnRect.xMax + DefaultVerticalSpacing * 4f, opt);

            // Row 3: Required range + Consume daily chat
            Rect row3 = optFlow.Next(DefaultRowHeight);
            const float rangeFieldW = 58f, rangeTildeW = 16f;
            float rangeSpanW = alignLblMinW + DefaultVerticalSpacing * 2f + rangeFieldW + rangeTildeW + rangeFieldW;
            Rect reqRangeRect = new Rect(row3.x, row3.y, rangeSpanW, DefaultRowHeight);
            opt.alignmentRange = DrawFloatRangeRow(row3.x, row3.y, 0f, "RimNovel.Editor.Dialogue.ReqRange", opt.alignmentRange, alignLblMinW);
            ApplyOptionalTip(reqRangeRect, "RimNovel.Editor.Dialogue.ReqRange");

            float dailyChkX = reqRangeRect.xMax + DefaultVerticalSpacing * 4f;
            AutoSizedWidgets.LocCheckbox(new Vector2(dailyChkX, row3.y), "RimNovel.Editor.Dialogue.ConsumeDailyChat", ref opt.consumeCasualCooldown, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.ConsumeDailyChat", maxWidth: Mathf.Max(0f, row3.xMax - dailyChkX));

            // Row 4 & 5: Flag pairs (each is TwoRowBlockHeight = Label row + gap + Field row)
            DrawDialogueOptionFlagPairBlock(optFlow.Next(TwoRowBlockHeight), "RimNovel.Editor.Dialogue.ReqFlag", ref opt.requiredDialogueFlag, "RimNovel.Editor.Dialogue.ForbiddenFlag", ref opt.forbiddenDialogueFlag);
            DrawDialogueOptionFlagPairBlock(optFlow.Next(TwoRowBlockHeight), "RimNovel.Editor.Dialogue.SetFlag", ref opt.setDialogueFlag, "RimNovel.Editor.Dialogue.ClearFlag", ref opt.clearDialogueFlag);

            // Row 6: Option icon
            DrawDialogueOptionIconRow(optFlow.Next(OptionIconRowHeight), ref opt.iconPath);

            // Row 7 & 8: Incident & Quest defs
            float incQuestLblMinW = AutoSizedWidgets.MeasureMaxLocWidth(["RimNovel.Editor.Dialogue.IncidentDef", "RimNovel.Editor.Dialogue.QuestDef"], isInlineLabel: true);
            float incQuestBtnMinW = AutoSizedWidgets.MeasureMaxLocWidth(["RimNovel.Editor.Common.SelectIncident", "RimNovel.Editor.Common.SelectQuest"], hasArrowOrSymbol: true);

            DrawDialogueOptionDefField(optFlow.Next(DefaultRowHeight), incQuestLblMinW, incQuestBtnMinW, "RimNovel.Editor.Dialogue.IncidentDef", "RimNovel.Editor.Common.SelectIncident", opt, opt.incidentDefName, (o, d) => o.incidentDefName = d);
            DrawDialogueOptionDefField(optFlow.Next(DefaultRowHeight), incQuestLblMinW, incQuestBtnMinW, "RimNovel.Editor.Dialogue.QuestDef", "RimNovel.Editor.Common.SelectQuest", opt, opt.questScriptDefName, (o, d) => o.questScriptDefName = d);

            return true;
        }

        private void DrawDialogueOptionActionTarget(Rect rowRect, float afterActionX, NovelDialogueOption opt)
        {
            if (opt.action is GoToNodeAction goToAction)
            {
                Rect nextLbl = AutoSizedWidgets.LocLabel(new Vector2(afterActionX, rowRect.y), "RimNovel.Editor.Dialogue.NextNode", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.NextNode", isInlineLabel: true);
                List<FloatMenuOption> options = new List<FloatMenuOption> { new FloatMenuOption("RimNovel.Editor.Common.None".Translate(), () => goToAction.nextDialogueDefName = string.Empty) }
                    .Concat(GlobalNovelAuthoringStore.Nodes
                        .Where(n => n?.dialogue != null && !n.dialogue.defName.NullOrEmpty() && (activeStoryDefName.NullOrEmpty() || n.dialogue.storyDefName == activeStoryDefName))
                        .Select(n => n.dialogue.defName).Distinct().OrderBy(d => d)
                        .Select(def => new FloatMenuOption(def, () => goToAction.nextDialogueDefName = def)))
                    .ToList();

                AutoSizedWidgets.LocDropdownButton(
                    new Vector2(nextLbl.xMax + DefaultVerticalSpacing * 2f, rowRect.y),
                    goToAction.nextDialogueDefName.NullOrEmpty() ? "RimNovel.Editor.Common.None" : goToAction.nextDialogueDefName,
                    options, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.NextNode", maxWidth: Mathf.Max(0f, rowRect.xMax - (nextLbl.xMax + DefaultVerticalSpacing * 2f)));
            }
            else if (opt.action is StartTopicAction startTopicAction)
            {
                List<string> knownTopics = CollectKnownTopicCategories(activeStoryDefName);
                Rect topicMenuRect = AutoSizedWidgets.LocDropdownButtonRight(
                    rowRect.xMax, rowRect.y, "RimNovel.Editor.Dialogue.TopicsMenu",
                    knownTopics.Count == 0
                        ? [new FloatMenuOption("RimNovel.Editor.Dialogue.NoExistingTopics".Translate(), null)]
                        : knownTopics.Select(topic => new FloatMenuOption(topic, () => startTopicAction.topicCategory = topic)),
                    height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.TopicsMenu");

                Rect topicLbl = AutoSizedWidgets.LocLabel(new Vector2(afterActionX, rowRect.y), "RimNovel.Editor.Dialogue.StartTopic", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.StartTopic", isInlineLabel: true);
                Rect optTopicFieldRect = new Rect(topicLbl.xMax + DefaultVerticalSpacing * 2f, rowRect.y, Mathf.Max(0f, topicMenuRect.x - DefaultVerticalSpacing * 2f - (topicLbl.xMax + DefaultVerticalSpacing * 2f)), DefaultRowHeight);
                startTopicAction.topicCategory = Widgets.TextField(optTopicFieldRect, startTopicAction.topicCategory ?? string.Empty);
                TooltipHandler.TipRegion(optTopicFieldRect, "RimNovel.Editor.Dialogue.StartTopic".Translate());
            }
        }

        private static void DrawDialogueOptionFlagPairBlock(Rect blockRect, string leftKey, ref string leftFlag, string rightKey, ref string rightFlag)
        {
            var pairFlow = new VerticalFlow(blockRect.x, blockRect.width, blockRect.y, defaultSpacing: DefaultVerticalSpacing);
            Rect labelRow = pairFlow.Next(DefaultRowHeight, 0f);
            Rect fieldRow = pairFlow.Next(DefaultRowHeight, 0f);

            float colGap = DefaultVerticalSpacing * 4f;
            float colW = (blockRect.width - colGap) * 0.5f;
            float rightX = blockRect.x + colW + colGap;

            AutoSizedWidgets.LocLabel(new Vector2(labelRow.x, labelRow.y), leftKey, height: DefaultRowHeight, tipLocKey: leftKey, maxWidth: colW);
            Rect leftRect = new Rect(fieldRow.x, fieldRow.y, colW, DefaultRowHeight);
            leftFlag = Widgets.TextField(leftRect, leftFlag ?? string.Empty);
            TooltipHandler.TipRegion(leftRect, leftKey.Translate());

            AutoSizedWidgets.LocLabel(new Vector2(rightX, labelRow.y), rightKey, height: DefaultRowHeight, tipLocKey: rightKey, maxWidth: colW);
            Rect rightRect = new Rect(rightX, fieldRow.y, colW, DefaultRowHeight);
            rightFlag = Widgets.TextField(rightRect, rightFlag ?? string.Empty);
            TooltipHandler.TipRegion(rightRect, rightKey.Translate());
        }

        private static void DrawDialogueOptionIconRow(Rect rowRect, ref string iconPath)
        {
            const float thumbSize = OptionIconRowHeight;
            Rect thumbRect = new Rect(rowRect.x, rowRect.y + (rowRect.height - thumbSize) * 0.5f, thumbSize, thumbSize);
            string currentPath = iconPath ?? string.Empty;
            Texture2D tex = currentPath.NullOrEmpty() ? null : ContentFinder<Texture2D>.Get(currentPath, false);
            if (tex != null) GUI.DrawTexture(thumbRect, tex, ScaleMode.ScaleToFit);
            else Widgets.DrawBoxSolidWithOutline(thumbRect, new Color(0.07f, 0.09f, 0.12f, 0.9f), new Color(0.24f, 0.30f, 0.36f, 0.85f), 1);

            float fieldY = rowRect.y + (rowRect.height - DefaultRowHeight) * 0.5f;
            Rect iconLbl = AutoSizedWidgets.LocLabel(new Vector2(thumbRect.xMax + DefaultVerticalSpacing * 3f, fieldY), "RimNovel.Editor.Dialogue.IconPath", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.IconPath", isInlineLabel: true);
            Rect iconFieldRect = new Rect(iconLbl.xMax + DefaultVerticalSpacing * 2f, fieldY, Mathf.Max(0f, rowRect.xMax - (iconLbl.xMax + DefaultVerticalSpacing * 2f)), DefaultRowHeight);
            iconPath = Widgets.TextField(iconFieldRect, currentPath);
            TooltipHandler.TipRegion(iconFieldRect, "RimNovel.Editor.Dialogue.IconPath".Translate());
        }

        private static void DrawDialogueOptionDefField<TDef>(
            Rect rowRect, float labelMinW, float btnMinW,
            string labelKey, string placeholderKey, NovelDialogueOption opt,
            TDef currentDef, Action<NovelDialogueOption, TDef> setDef, bool includeNoneOption = true) where TDef : Def
        {
            string currentName = currentDef?.defName ?? string.Empty;
            var menuOptions = new List<FloatMenuOption>();
            if (includeNoneOption)
                menuOptions.Add(new FloatMenuOption("RimNovel.Editor.Common.None".Translate(), () => setDef?.Invoke(opt, null)));

            foreach (TDef def in DefDatabase<TDef>.AllDefsListForReading
                .Where(d => d != null && !d.defName.NullOrEmpty())
                .OrderBy(d => d.defName, StringComparer.Ordinal))
            {
                TDef captured = def;
                string text = captured.label.NullOrEmpty() ? captured.defName : $"{captured.defName} ({captured.label})";
                menuOptions.Add(new FloatMenuOption(text, () => setDef?.Invoke(opt, captured)));
            }

            bool empty = currentName.NullOrEmpty();
            string btnLabel = empty ? placeholderKey.Translate().ToString() : currentName;
            string btnText = $"{btnLabel} ▾";
            float btnW = empty ? btnMinW : Mathf.Max(btnMinW, AutoSizedWidgets.MeasureWidth(btnText, hasArrowOrSymbol: true, minWidth: btnMinW));
            string tipKey = (placeholderKey + ".Tip").CanTranslate() ? (placeholderKey + ".Tip") : placeholderKey;
            string tip = tipKey.CanTranslate() ? tipKey.Translate().ToString() : null;

            if (AutoSizedWidgets.ButtonWithWidth(new Vector2(rowRect.xMax - btnW, rowRect.y), btnText, btnW, DefaultRowHeight, out Rect btnRect, tip) && menuOptions.Count > 0)
                Find.WindowStack.Add(new FloatMenu(menuOptions));

            Rect lbl = AutoSizedWidgets.LocLabel(new Vector2(rowRect.x, rowRect.y), labelKey, height: DefaultRowHeight, tipLocKey: labelKey, isInlineLabel: true, minWidth: labelMinW);
            Rect fieldRect = new Rect(lbl.xMax + DefaultVerticalSpacing * 2f, rowRect.y, Mathf.Max(0f, btnRect.x - DefaultVerticalSpacing * 2f - (lbl.xMax + DefaultVerticalSpacing * 2f)), DefaultRowHeight);
            string editedName = Widgets.TextField(fieldRect, currentName);
            TooltipHandler.TipRegion(fieldRect, labelKey.Translate());

            if (!string.Equals(editedName, currentName, StringComparison.Ordinal))
            {
                string trimmed = editedName?.Trim() ?? string.Empty;
                setDef?.Invoke(opt, trimmed.NullOrEmpty() ? null : DefDatabase<TDef>.GetNamedSilentFail(trimmed));
            }
        }

        private static void DrawDragOverlay(float formWidth, float fallbackY, List<Rect> boxes, int dragIdx, int dropIdx, float pointerOffsetY, string ghostText, float ghostHeight)
        {
            if (dragIdx < 0 || dropIdx < 0) return;
            float indicatorY = dropIdx < boxes.Count ? boxes[dropIdx].y - DefaultVerticalSpacing : (boxes.Count > 0 ? boxes[boxes.Count - 1].yMax + DefaultVerticalSpacing : fallbackY);
            Widgets.DrawBoxSolid(new Rect(0f, indicatorY, formWidth, DefaultVerticalSpacing * 2f), DragInsertLineColor);

            Rect ghostRect = new Rect(0f, Event.current.mousePosition.y - pointerOffsetY, formWidth, ghostHeight);
            Widgets.DrawBoxSolidWithOutline(ghostRect, DragGhostBgColor, DragGhostBorderColor, 1);
            AutoSizedWidgets.LabelWithWidth(new Vector2(ghostRect.x + DefaultVerticalSpacing * 4f, ghostRect.y + (ghostHeight - DefaultRowHeight) * 0.5f), ghostText, Mathf.Max(0f, ghostRect.width - DefaultVerticalSpacing * 8f), height: DefaultRowHeight);
        }

        private static void UpdateDragReorder<T>(List<T> items, List<Rect> boxes, ref int draggingIndex, ref int draggingDropIndex, Action<List<T>, int, int> onMove)
        {
            if (draggingIndex < 0 || draggingIndex >= items.Count) return;

            Event ev = Event.current;
            int dropIdx = items.Count;
            for (int i = 0; i < boxes.Count; i++)
                if (ev.mousePosition.y < boxes[i].center.y) { dropIdx = i; break; }
            draggingDropIndex = dropIdx;

            if (ev.type == EventType.MouseDrag && ev.button == 0) { ev.Use(); return; }
            if (ev.type == EventType.MouseUp && ev.button == 0)
            {
                int sourceIdx = draggingIndex;
                int targetIdx = draggingDropIndex > sourceIdx ? draggingDropIndex - 1 : draggingDropIndex;
                draggingIndex = draggingDropIndex = -1;
                ev.Use();
                if (sourceIdx != targetIdx) onMove(items, sourceIdx, targetIdx);
            }
        }

        private void MoveLine(List<NovelDialogueLine> lines, int fromIndex, int toIndex)
        {
            if (lines == null || fromIndex < 0 || fromIndex >= lines.Count) return;
            int target = Mathf.Clamp(toIndex, 0, lines.Count - 1);
            if (fromIndex == target) return;
            MoveItem(lines, fromIndex, target);

            if (expandedLineIndices.Count == 0) return;
            List<int> remapped = expandedLineIndices
                .Where(oldIdx => oldIdx >= 0 && oldIdx <= lines.Count)
                .Select(oldIdx => oldIdx == fromIndex ? target
                    : fromIndex < target && oldIdx > fromIndex && oldIdx <= target ? oldIdx - 1
                    : target < fromIndex && oldIdx >= target && oldIdx < fromIndex ? oldIdx + 1
                    : oldIdx)
                .Distinct()
                .ToList();
            expandedLineIndices.Clear();
            foreach (int idx in remapped) expandedLineIndices.Add(idx);
        }

        private static void MoveItem<T>(List<T> items, int fromIndex, int toIndex)
        {
            if (items == null || fromIndex < 0 || fromIndex >= items.Count) return;
            int target = Mathf.Clamp(toIndex, 0, items.Count - 1);
            if (fromIndex == target) return;
            T item = items[fromIndex];
            items.RemoveAt(fromIndex);
            items.Insert(target, item);
        }
    }
}
