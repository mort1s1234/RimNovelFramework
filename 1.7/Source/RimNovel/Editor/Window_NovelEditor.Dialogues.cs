using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    // Dialogues tab (Core): tab layout, node list, node metadata inspector, quest entry gates, and layout helpers.
    public partial class Window_NovelEditor
    {
        private const float DialogueListRowHeight = DefaultRowHeight * 2f;
        private const float DialogueListRowStride = DialogueListRowHeight + DefaultVerticalSpacing;
        private const float CardPaddingTop = DefaultVerticalSpacing * 2f;
        private const float CardPaddingBottom = DefaultVerticalSpacing * 2f;
        private const float OptionIconRowHeight = DefaultRowHeight * 2f;

        private enum EditorOptionActionKind { GoToNode, StartTopic, Back }
        private enum EditorLineConditionKind { None, AlignmentRange, AlignmentTier }

        private readonly HashSet<int> expandedLineIndices = [];
        private NovelEditorNode trackedLinesNode;

        private int draggingLineIndex = -1;
        private int draggingLineDropIndex = -1;
        private Vector2 draggingLinePointerOffset;

        private int draggingOptionIndex = -1;
        private int draggingOptionDropIndex = -1;
        private Vector2 draggingOptionPointerOffset;

        private void DrawDialoguesTab(Rect rect)
        {
            Rect leftRect = new Rect(rect.x, rect.y, 290f, rect.height);
            Rect rightRect = new Rect(rect.x + 292f + DefaultVerticalSpacing * 3f, rect.y, rect.width - (292f + DefaultVerticalSpacing * 3f), rect.height);

            Widgets.DrawBoxSolidWithOutline(leftRect, PanelBgColor, PanelBorderColor, 1);
            Widgets.DrawBoxSolidWithOutline(rightRect, PanelBgColor, PanelBorderColor, 1);

            List<NovelEditorNode> allStoryNodes = GetActiveStoryNodes();
            List<NovelEditorNode> filteredNodes = DrawDialogueLeftPanel(leftRect, allStoryNodes);

            if (filteredNodes.Count == 0)
            {
                AutoSizedWidgets.LocLabel(new Vector2(rightRect.x + 20f, rightRect.y + 20f), "RimNovel.Editor.Dialogue.NoMatchingNodes", height: DefaultRowHeight * 2f, tipLocKey: "RimNovel.Editor.Dialogue.NoMatchingNodes", maxWidth: rightRect.width - 40f, args: [activeStoryDefName ?? string.Empty]);
                return;
            }

            DrawDialogueRightPanel(rightRect, filteredNodes);
        }

        private List<NovelEditorNode> DrawDialogueLeftPanel(Rect leftRect, List<NovelEditorNode> allStoryNodes)
        {
            const float pad = 10f;
            float innerW = Mathf.Max(0f, leftRect.width - pad * 2f);
            var flow = new VerticalFlow(leftRect.x + pad, innerW, leftRect.y + pad, defaultSpacing: DefaultVerticalSpacing);

            Rect storyLblRow = flow.Next(DefaultRowHeight);
            AutoSizedWidgets.LocLabel(new Vector2(storyLblRow.x, storyLblRow.y), "RimNovel.Editor.Dialogue.ActiveStory", height: storyLblRow.height, tipLocKey: "RimNovel.Editor.Dialogue.ActiveStory", maxWidth: innerW, args: [activeStoryDefName ?? string.Empty]);

            Rect newNodeRow = flow.Next(DefaultRowHeight);
            NovelNodeKind defaultNewKind = dialogueNodeKindFilter ?? (allStoryNodes.Count == 0 ? NovelNodeKind.RootHub : NovelNodeKind.SubNode);
            if (AutoSizedWidgets.LocButton(new Vector2(newNodeRow.x, newNodeRow.y), "RimNovel.Editor.Dialogue.NewNode", out _, height: newNodeRow.height, tipLocKey: "RimNovel.Editor.Dialogue.NewNode", minWidth: innerW, maxWidth: innerW, args: [activeStoryDefName ?? string.Empty, defaultNewKind.ToString()]))
            {
                NovelEditorNode created = CreateStoryNode(activeStoryDefName, $"{(activeStoryDefName.NullOrEmpty() ? "Story" : activeStoryDefName)}_Dialogue_{allStoryNodes.Count + 1}", defaultNewKind, allStoryNodes, colStep: 278f);
                selectedNodeIndex = Mathf.Max(0, GetFilteredDialogueNodes().IndexOf(created));
                ClearDialogueDragState();
                expandedLineIndices.Clear();
                lastDialogueFormHeight = 0f;
            }

            Rect filterRow = flow.Next(DefaultRowHeight);
            var nodeKindMenu = new List<FloatMenuOption> { new FloatMenuOption("RimNovel.Editor.Dialogue.NodeKindAllTypes".Translate(), () => { dialogueNodeKindFilter = null; selectedNodeIndex = 0; lastDialogueFormHeight = 0f; }) };
            foreach (NovelNodeKind kindVal in Enum.GetValues<NovelNodeKind>())
                nodeKindMenu.Add(new FloatMenuOption(kindVal.ToString(), () => { dialogueNodeKindFilter = kindVal; selectedNodeIndex = 0; lastDialogueFormHeight = 0f; }));

            AutoSizedWidgets.LocDropdownButton(
                new Vector2(filterRow.x, filterRow.y), "RimNovel.Editor.Dialogue.KindFilter", nodeKindMenu,
                height: filterRow.height, tipLocKey: "RimNovel.Editor.Dialogue.KindFilter", minWidth: innerW, maxWidth: innerW,
                args: [dialogueNodeKindFilter.HasValue ? dialogueNodeKindFilter.Value.ToString() : "RimNovel.Editor.Dialogue.NodeKindAllTypes".Translate().ToString()]);

            Rect searchRow = flow.Next(DefaultRowHeight);
            bool hasSearchQuery = !dialogueSearchQuery.NullOrEmpty();
            float searchMaxX = searchRow.xMax;
            Rect clearRect = default;
            if (hasSearchQuery && AutoSizedWidgets.LocButtonRight(searchRow.xMax, searchRow.y, "RimNovel.Editor.Common.Clear", out clearRect, height: searchRow.height, tipLocKey: "RimNovel.Editor.Dialogue.ClearSearch"))
            {
                dialogueSearchQuery = string.Empty;
                selectedNodeIndex = 0;
                lastDialogueFormHeight = 0f;
            }
            else if (hasSearchQuery)
            {
                searchMaxX = clearRect.x - DefaultVerticalSpacing * 2f;
            }

            Rect searchRect = new Rect(searchRow.x, searchRow.y, Mathf.Max(0f, searchMaxX - searchRow.x), searchRow.height);
            string updatedSearch = Widgets.TextField(searchRect, dialogueSearchQuery ?? string.Empty);
            ApplyOptionalTip(searchRect, "RimNovel.Editor.Dialogue.Search");
            if (updatedSearch != dialogueSearchQuery) { dialogueSearchQuery = updatedSearch; selectedNodeIndex = 0; lastDialogueFormHeight = 0f; }

            List<NovelEditorNode> filteredNodes = GetFilteredDialogueNodes();
            Rect listOut = new Rect(leftRect.x + pad, flow.CurrentY, innerW, Mathf.Max(DefaultRowHeight, leftRect.yMax - flow.CurrentY - pad));
            Rect listView = new Rect(0f, 0f, listOut.width - 18f, Mathf.Max(listOut.height, filteredNodes.Count * DialogueListRowStride));
            Widgets.BeginScrollView(listOut, ref leftListScroll, listView);
            var listFlow = new VerticalFlow(0f, listView.width, startY: 0f, defaultSpacing: DefaultVerticalSpacing);
            for (int i = 0; i < filteredNodes.Count; i++)
            {
                NovelDialogueDef dlg = filteredNodes[i].dialogue;
                Rect row = listFlow.Next(DialogueListRowHeight);
                if (i == selectedNodeIndex) Widgets.DrawBoxSolid(row, SelectedListItemBgColor);
                NovelNodeKind k = dlg.nodeKind?.Kind ?? NovelNodeKind.SubNode;
                if (Widgets.ButtonText(row, $"{dlg.defName} [{k}]", drawBackground: false))
                {
                    selectedNodeIndex = i;
                    ClearDialogueDragState();
                    lastDialogueFormHeight = 0f;
                }
                ApplyOptionalTip(row, "RimNovel.Editor.Dialogue.NodeItem");
            }
            Widgets.EndScrollView();
            return filteredNodes;
        }

        private void DrawDialogueRightPanel(Rect rightRect, List<NovelEditorNode> filteredNodes)
        {
            selectedNodeIndex = Mathf.Clamp(selectedNodeIndex, 0, filteredNodes.Count - 1);
            NovelEditorNode node = filteredNodes[selectedNodeIndex];
            NovelDialogueDef dlg = node.dialogue ??= new NovelDialogueDef();
            dlg.nodeKind ??= new SubNode();
            dlg.options ??= [];
            List<NovelDialogueLine> lines = EnsureNodeLines(node);

            if (!ReferenceEquals(trackedLinesNode, node))
            {
                trackedLinesNode = node;
                expandedLineIndices.Clear();
                ClearDialogueDragState();
                lastDialogueFormHeight = 0f;
            }

            if (draggingOptionIndex >= dlg.options.Count) draggingOptionIndex = draggingOptionDropIndex = -1;
            if (draggingLineIndex >= lines.Count) draggingLineIndex = draggingLineDropIndex = -1;

            const float pad = 10f;
            Rect formOut = new Rect(rightRect.x + pad, rightRect.y + pad, rightRect.width - pad * 2f, rightRect.height - pad * 2f);
            Rect formView = new Rect(0f, 0f, formOut.width - 18f, Mathf.Max(formOut.height, lastDialogueFormHeight));
            Widgets.BeginScrollView(formOut, ref rightFormScroll, formView);

            var flow = new VerticalFlow(0f, formView.width, startY: 0f, defaultSpacing: DefaultVerticalSpacing);
            if (!DrawInspectorHeaderRow(ref flow, formView.width, node, filteredNodes)) { Widgets.EndScrollView(); return; }

            flow.LabeledTextField("RimNovel.Editor.Dialogue.DefName", "RimNovel.Editor.Dialogue.DefName", ref dlg.defName);
            if (dlg.label.NullOrEmpty()) dlg.label = dlg.defName;

            DrawNodeKindBlock(ref flow, dlg, dlg.storyDefName.NullOrEmpty() ? (activeStoryDefName ?? string.Empty) : dlg.storyDefName);
            DrawDialogueLinesList(ref flow, lines, GlobalNovelAuthoringStore.StoryDefs.FirstOrDefault(s => s?.defName == activeStoryDefName));

            Rect optActionRow = flow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButton(new Vector2(0f, optActionRow.y), "RimNovel.Editor.Dialogue.AddOption", out _, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.AddOption"))
                dlg.options.Add(new NovelDialogueOption { textKey = "RimNovel.Editor.Dialogue.DefaultOptionText".Translate(), action = new GoToNodeAction() });

            DrawDialogueOptionsList(ref flow, dlg);

            if (Event.current.type == EventType.Repaint)
                lastDialogueFormHeight = flow.CurrentY;

            Widgets.EndScrollView();
        }

        private List<NovelEditorNode> GetFilteredDialogueNodes()
        {
            IEnumerable<NovelEditorNode> query = GetActiveStoryNodes();
            if (dialogueNodeKindFilter.HasValue)
                query = query.Where(n => (n.dialogue.nodeKind?.Kind ?? NovelNodeKind.SubNode) == dialogueNodeKindFilter.Value);

            if (!dialogueSearchQuery.NullOrEmpty())
            {
                string kw = dialogueSearchQuery.Trim();
                query = query.Where(n =>
                    (!n.dialogue.defName.NullOrEmpty() && n.dialogue.defName.Contains(kw, StringComparison.OrdinalIgnoreCase)) ||
                    NodeLinesContain(n, kw) ||
                    (n.dialogue.nodeKind?.Kind ?? NovelNodeKind.SubNode).ToString().Contains(kw, StringComparison.OrdinalIgnoreCase));
            }
            return query.ToList();
        }

        private bool DrawInspectorHeaderRow(ref VerticalFlow flow, float formWidth, NovelEditorNode node, List<NovelEditorNode> filteredNodes)
        {
            Rect storyRow = flow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButtonRight(formWidth, storyRow.y, "RimNovel.Editor.Dialogue.DeleteNode", out Rect delNodeRect, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.DeleteNode"))
            {
                GlobalNovelAuthoringStore.Nodes.Remove(node);
                selectedNodeIndex = Mathf.Clamp(selectedNodeIndex, 0, Math.Max(0, filteredNodes.Count - 2));
                ClearDialogueDragState();
                expandedLineIndices.Clear();
                lastDialogueFormHeight = 0f;
                GlobalNovelAuthoringStore.SaveToDisk();
                return false;
            }

            if (AutoSizedWidgets.LocButtonRight(delNodeRect.x - DefaultVerticalSpacing * 3f, storyRow.y, "RimNovel.Editor.Dialogue.ChangeDefInWeb", out Rect changeStoryRect, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.ChangeDefInWeb"))
                activeTab = NovelEditorTab.StoryWeb;

            AutoSizedWidgets.LocLabel(new Vector2(storyRow.x, storyRow.y), "RimNovel.Editor.Dialogue.LockedStory", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.LockedStory", maxWidth: Mathf.Max(0f, changeStoryRect.x - DefaultVerticalSpacing * 3f), args: [activeStoryDefName ?? string.Empty]);
            return true;
        }

        private void DrawNodeKindBlock(ref VerticalFlow flow, NovelDialogueDef dlg, string nodeStoryDef)
        {
            Rect kindRow = flow.Next(DefaultRowHeight);
            NovelNodeKind currentNodeKind = dlg.nodeKind.Kind;
            Rect nodeKindBtnRect = AutoSizedWidgets.LocDropdownButton(
                new Vector2(kindRow.x, kindRow.y), "RimNovel.Editor.Dialogue.NodeKindValue",
                Enum.GetValues<NovelNodeKind>().Select(val => new FloatMenuOption("RimNovel.Editor.Dialogue.NodeKindValue".Translate(val.ToString()), () =>
                {
                    if (dlg.nodeKind.Kind != val) dlg.nodeKind = CreateNodeKind(val);
                })),
                height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.NodeKind", args: [currentNodeKind.ToString()]);

            if (dlg.nodeKind is CasualEntryNode casualNodeKind)
            {
                List<string> knownTopics = CollectKnownTopicCategories(nodeStoryDef);
                Rect topicMenuRect = AutoSizedWidgets.LocDropdownButtonRight(
                    kindRow.xMax, kindRow.y, "RimNovel.Editor.Dialogue.TopicsMenu",
                    knownTopics.Count == 0
                        ? [new FloatMenuOption("RimNovel.Editor.Dialogue.NoExistingTopics".Translate(), null)]
                        : knownTopics.Select(topic => new FloatMenuOption(topic, () => casualNodeKind.topicCategory = topic)),
                    height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.TopicsMenu");

                Rect topicLbl = AutoSizedWidgets.LocLabel(new Vector2(nodeKindBtnRect.xMax + DefaultVerticalSpacing * 3f, kindRow.y), "RimNovel.Editor.Dialogue.Topic", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.Topic", isInlineLabel: true);
                Rect topicInputRect = new Rect(topicLbl.xMax + DefaultVerticalSpacing * 2f, kindRow.y, Mathf.Max(0f, topicMenuRect.x - DefaultVerticalSpacing * 2f - (topicLbl.xMax + DefaultVerticalSpacing * 2f)), DefaultRowHeight);
                casualNodeKind.topicCategory = Widgets.TextField(topicInputRect, casualNodeKind.topicCategory ?? string.Empty);
                TooltipHandler.TipRegion(topicInputRect, "RimNovel.Editor.Dialogue.Topic".Translate());

                Rect rangeRow = flow.Next(DefaultRowHeight);
                casualNodeKind.alignmentRange = DrawFloatRangeRow(rangeRow.x, rangeRow.y, 0f, "RimNovel.Editor.Dialogue.EntryRange", casualNodeKind.alignmentRange);
                ApplyOptionalTip(rangeRow, "RimNovel.Editor.Dialogue.EntryRange");

                DrawEntryFlagRow(flow.Next(DefaultRowHeight), ref casualNodeKind.requiredDialogueFlag, ref casualNodeKind.forbiddenDialogueFlag);
            }
            else if (dlg.nodeKind is QuestEntryNode questNodeKind)
            {
                Rect rangeRow = flow.Next(DefaultRowHeight);
                questNodeKind.alignmentRange = DrawFloatRangeRow(rangeRow.x, rangeRow.y, 0f, "RimNovel.Editor.Dialogue.EntryRange", questNodeKind.alignmentRange);
                ApplyOptionalTip(rangeRow, "RimNovel.Editor.Dialogue.EntryRange");

                DrawEntryFlagRow(flow.Next(DefaultRowHeight), ref questNodeKind.requiredDialogueFlag, ref questNodeKind.forbiddenDialogueFlag);
                DrawQuestEntryGateBox(ref flow, questNodeKind);
            }
        }

        private float lastQuestGateBoxHeight;

        private void DrawQuestEntryGateBox(ref VerticalFlow flow, QuestEntryNode entryCfg)
        {
            entryCfg.prerequisiteSucceedQuests ??= [];
            entryCfg.prerequisiteFailQuests ??= [];
            entryCfg.blockIfActiveQuests ??= [];

            float boxStartY = flow.CurrentY;
            if (lastQuestGateBoxHeight > 0f)
                Widgets.DrawBoxSolidWithOutline(new Rect(flow.X, boxStartY, flow.Width, lastQuestGateBoxHeight), new Color(0.11f, 0.15f, 0.20f, 0.92f), new Color(0.32f, 0.52f, 0.72f), 1);

            float gx = flow.X + DefaultVerticalSpacing * 4f;
            float gw = Mathf.Max(0f, flow.Width - DefaultVerticalSpacing * 8f);
            var gateFlow = new VerticalFlow(gx, gw, boxStartY + DefaultVerticalSpacing * 3f, defaultSpacing: DefaultVerticalSpacing);
            float sharedPrereqLabelW = Mathf.Max(
                Mathf.Min(gw * 0.55f, AutoSizedWidgets.MeasureLocWidth("RimNovel.Editor.Dialogue.PrereqSucceedQuests", isInlineLabel: true)),
                Mathf.Min(gw * 0.55f, AutoSizedWidgets.MeasureLocWidth("RimNovel.Editor.Dialogue.PrereqFailQuests", isInlineLabel: true)));

            DrawQuestLogicHeaderAndList(ref gateFlow, "RimNovel.Editor.Dialogue.PrereqSucceedQuests", ref prereqSucceedQuestBuf, entryCfg.prerequisiteSucceedQuests, sharedPrereqLabelW, DefaultVerticalSpacing * 3f, entryCfg.prerequisiteSucceedQuestsLogic, val => entryCfg.prerequisiteSucceedQuestsLogic = val);
            DrawQuestLogicHeaderAndList(ref gateFlow, "RimNovel.Editor.Dialogue.PrereqFailQuests", ref prereqFailQuestBuf, entryCfg.prerequisiteFailQuests, sharedPrereqLabelW, DefaultVerticalSpacing * 3f, entryCfg.prerequisiteFailQuestsLogic, val => entryCfg.prerequisiteFailQuestsLogic = val);

            Rect candidateHeader = gateFlow.Next(DefaultRowHeight, 0f);
            AutoSizedWidgets.LocLabel(new Vector2(candidateHeader.x, candidateHeader.y), "RimNovel.Editor.Dialogue.CandidateQuests", height: candidateHeader.height, tipLocKey: "RimNovel.Editor.Dialogue.CandidateQuests", isInlineLabel: false, maxWidth: gw);
            gateFlow.CurrentY = DrawDefList(gx, gw, gateFlow.CurrentY, "RimNovel.Editor.Dialogue.CandidateQuests", ref blockQuestBuf, entryCfg.blockIfActiveQuests, "RimNovel.Editor.Common.SelectQuest", layout: DialogueQuestListBodyLayout);

            DrawQuestGateTimingAndRegrantRows(ref gateFlow, entryCfg);

            float actualBoxH = (gateFlow.CurrentY - DefaultVerticalSpacing + DefaultVerticalSpacing * 3f) - boxStartY;
            if (Event.current.type == EventType.Repaint)
                lastQuestGateBoxHeight = actualBoxH;

            flow.CurrentY = boxStartY + actualBoxH + flow.DefaultSpacing;
        }

        private static void DrawQuestLogicHeaderAndList(
            ref VerticalFlow flow, string tipKey,
            ref string buffer, List<QuestScriptDef> items,
            float logicLabelWidth, float logicGap,
            QuestEntryNodePrerequisiteLogic logicValue,
            Action<QuestEntryNodePrerequisiteLogic> setLogicValue)
        {
            Rect headerRow = flow.Next(DefaultRowHeight, 0f);
            AutoSizedWidgets.LocLabel(new Vector2(headerRow.x, headerRow.y), tipKey, height: headerRow.height, tipLocKey: tipKey, maxWidth: logicLabelWidth);
            AutoSizedWidgets.LocDropdownButton(
                new Vector2(headerRow.x + logicLabelWidth + logicGap, headerRow.y),
                logicValue == QuestEntryNodePrerequisiteLogic.Or ? "RimNovel.Editor.Dialogue.LogicOr" : "RimNovel.Editor.Dialogue.LogicAnd",
                [
                    new FloatMenuOption("RimNovel.Editor.Dialogue.LogicAnd".Translate(), () => setLogicValue?.Invoke(QuestEntryNodePrerequisiteLogic.And)),
                    new FloatMenuOption("RimNovel.Editor.Dialogue.LogicOr".Translate(), () => setLogicValue?.Invoke(QuestEntryNodePrerequisiteLogic.Or))
                ],
                height: headerRow.height, tipLocKey: "RimNovel.Editor.Dialogue.PrereqLogic", maxWidth: Mathf.Max(0f, headerRow.width - logicLabelWidth - logicGap));

            flow.CurrentY = DrawDefList(flow.X, flow.Width, flow.CurrentY, tipKey, ref buffer, items, "RimNovel.Editor.Common.SelectQuest", layout: DialogueQuestListBodyLayout);
        }

        private static void DrawQuestGateTimingAndRegrantRows(ref VerticalFlow flow, QuestEntryNode entryCfg)
        {
            const float daysFieldW = 70f;
            float colGap = DefaultVerticalSpacing * 4f;

            Rect timingRow = flow.Next(DefaultRowHeight);
            Rect startDaysLbl = AutoSizedWidgets.LocLabel(new Vector2(timingRow.x, timingRow.y), "RimNovel.Editor.Dialogue.MinDaysSinceStart", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.MinDaysSinceStart", isInlineLabel: true);
            float startFieldX = startDaysLbl.xMax + DefaultVerticalSpacing * 2f;
            entryCfg.conditionMinDaysSinceStart = DrawClampedFloatField(new Rect(startFieldX, timingRow.y, daysFieldW, DefaultRowHeight), entryCfg.conditionMinDaysSinceStart, "RimNovel.Editor.Dialogue.MinDaysSinceStart", 0f);

            float endX = startFieldX + daysFieldW + colGap;
            Rect endDaysLbl = AutoSizedWidgets.LocLabel(new Vector2(endX, timingRow.y), "RimNovel.Editor.Dialogue.MinDaysSinceQuestEnd", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.MinDaysSinceQuestEnd", isInlineLabel: true);
            entryCfg.conditionMinDaysSincePreQuestsEnd = DrawClampedFloatField(new Rect(endDaysLbl.xMax + DefaultVerticalSpacing * 2f, timingRow.y, daysFieldW, DefaultRowHeight), entryCfg.conditionMinDaysSincePreQuestsEnd, "RimNovel.Editor.Dialogue.MinDaysSinceQuestEnd", 0f);

            float unifiedGrantChkW = Mathf.Max(AutoSizedWidgets.MeasureLocCheckboxWidth("RimNovel.Editor.Dialogue.GrantAgainOnFailure"), AutoSizedWidgets.MeasureLocCheckboxWidth("RimNovel.Editor.Dialogue.GrantAgainOnSuccess"));
            float inputStartX = flow.X + unifiedGrantChkW + DefaultVerticalSpacing * 3f;

            Rect failRegrantRow = flow.Next(DefaultRowHeight);
            AutoSizedWidgets.LocCheckbox(new Vector2(failRegrantRow.x, failRegrantRow.y), "RimNovel.Editor.Dialogue.GrantAgainOnFailure", ref entryCfg.grantAgainIfActiveQuestsOnFailure, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.GrantAgainOnFailure", maxWidth: unifiedGrantChkW);
            if (entryCfg.grantAgainIfActiveQuestsOnFailure)
                entryCfg.daysUntilGrantAgainOnFailure = DrawFloatRangeRow(inputStartX, failRegrantRow.y, 0f, "RimNovel.Editor.Dialogue.DaysUntilGrantAgain", entryCfg.daysUntilGrantAgainOnFailure);

            Rect succeedRegrantRow = flow.Next(DefaultRowHeight);
            AutoSizedWidgets.LocCheckbox(new Vector2(succeedRegrantRow.x, succeedRegrantRow.y), "RimNovel.Editor.Dialogue.GrantAgainOnSuccess", ref entryCfg.grantAgainIfActiveQuestsOnSuccess, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.GrantAgainOnSuccess", maxWidth: unifiedGrantChkW);
            if (entryCfg.grantAgainIfActiveQuestsOnSuccess)
                entryCfg.daysUntilGrantAgainOnSuccess = DrawFloatRangeRow(inputStartX, succeedRegrantRow.y, 0f, "RimNovel.Editor.Dialogue.DaysUntilGrantAgain", entryCfg.daysUntilGrantAgainOnSuccess);
        }

        private void ClearDialogueDragState() =>
            draggingOptionIndex = draggingOptionDropIndex = draggingLineIndex = draggingLineDropIndex = -1;

        private static FloatRange DrawFloatRangeRow(float x, float y, float labelWidth, string labelText, FloatRange range, float minLabelWidth = AutoSizedWidgets.DefaultMinWidth)
        {
            float minVal = Mathf.Clamp(range.min, -100f, 100f);
            float maxVal = Mathf.Clamp(range.max, minVal, 100f);

            float minX = !labelText.NullOrEmpty()
                ? AutoSizedWidgets.LocLabel(new Vector2(x, y), labelText, height: DefaultRowHeight, isInlineLabel: true, minWidth: minLabelWidth).xMax + DefaultVerticalSpacing * 2f
                : labelWidth > 0f ? x + labelWidth + DefaultVerticalSpacing * 2f : x;

            const float fieldW = 58f, tildeW = 16f;
            minVal = DrawClampedFloatField(new Rect(minX, y, fieldW, DefaultRowHeight), minVal, "RimNovel.Editor.Common.RangeMin", -100f, maxVal);
            AutoSizedWidgets.LabelWithWidth(new Vector2(minX + fieldW + DefaultVerticalSpacing, y), "~", tildeW, height: DefaultRowHeight);
            maxVal = DrawClampedFloatField(new Rect(minX + fieldW + tildeW, y, fieldW, DefaultRowHeight), maxVal, "RimNovel.Editor.Common.RangeMax", minVal, 100f);
            return new FloatRange(minVal, maxVal);
        }

        private static void DrawEntryFlagRow(Rect rowRect, ref string requiredFlag, ref string forbiddenFlag)
        {
            float colGap = DefaultVerticalSpacing * 4f;
            float halfW = (rowRect.width - colGap) * 0.5f;
            Rect reqLbl = AutoSizedWidgets.LocLabel(new Vector2(rowRect.x, rowRect.y), "RimNovel.Editor.Dialogue.EntryReqFlag", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.EntryReqFlag", isInlineLabel: true);
            Rect reqFlagRect = new Rect(reqLbl.xMax + DefaultVerticalSpacing * 2f, rowRect.y, Mathf.Max(0f, rowRect.x + halfW - (reqLbl.xMax + DefaultVerticalSpacing * 2f)), DefaultRowHeight);
            requiredFlag = Widgets.TextField(reqFlagRect, requiredFlag ?? string.Empty);
            TooltipHandler.TipRegion(reqFlagRect, "RimNovel.Editor.Dialogue.EntryReqFlag".Translate());

            float rightColX = rowRect.x + halfW + colGap;
            Rect forbLbl = AutoSizedWidgets.LocLabel(new Vector2(rightColX, rowRect.y), "RimNovel.Editor.Dialogue.EntryForbiddenFlag", height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Dialogue.EntryForbiddenFlag", isInlineLabel: true);
            Rect forbFlagRect = new Rect(forbLbl.xMax + DefaultVerticalSpacing * 2f, rowRect.y, Mathf.Max(0f, rowRect.xMax - (forbLbl.xMax + DefaultVerticalSpacing * 2f)), DefaultRowHeight);
            forbiddenFlag = Widgets.TextField(forbFlagRect, forbiddenFlag ?? string.Empty);
            TooltipHandler.TipRegion(forbFlagRect, "RimNovel.Editor.Dialogue.EntryForbiddenFlag".Translate());
        }

        private static void AddNormalizedTopic(ISet<string> target, string rawTopic)
        {
            string normalized = TopicCategoryHelper.Normalize(rawTopic);
            if (!string.IsNullOrEmpty(normalized)) target.Add(normalized);
        }

        private static List<string> CollectKnownTopicCategories(string storyDefName)
        {
            var topics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool filterByStory = !storyDefName.NullOrEmpty();

            foreach (NovelDialogueDef dlg in GlobalNovelAuthoringStore.Nodes.Select(n => n?.dialogue).Concat(DefDatabase<NovelDialogueDef>.AllDefsListForReading))
            {
                if (dlg == null) continue;
                if (filterByStory && !string.Equals(dlg.storyDefName?.Trim(), storyDefName.Trim(), StringComparison.OrdinalIgnoreCase)) continue;

                if (dlg.nodeKind is CasualEntryNode casual) AddNormalizedTopic(topics, casual.topicCategory);
                foreach (NovelDialogueOption opt in dlg.options ?? [])
                    if (opt?.action is StartTopicAction st) AddNormalizedTopic(topics, st.topicCategory);
            }

            return topics.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static NovelNode CreateNodeKind(NovelNodeKind kind) => kind switch
        {
            NovelNodeKind.RootHub => new RootHub(),
            NovelNodeKind.CasualEntryNode => new CasualEntryNode(),
            NovelNodeKind.QuestEntryNode => new QuestEntryNode(),
            _ => new SubNode()
        };

        private static EditorOptionActionKind GetOptionActionKind(NovelOptionAction action) => action switch
        {
            StartTopicAction => EditorOptionActionKind.StartTopic,
            BackAction => EditorOptionActionKind.Back,
            _ => EditorOptionActionKind.GoToNode
        };

        private static void ApplyOptionActionKind(NovelDialogueOption opt, EditorOptionActionKind kind)
        {
            if (opt == null || GetOptionActionKind(opt.action) == kind) return;
            opt.action = kind switch
            {
                EditorOptionActionKind.StartTopic => new StartTopicAction { topicCategory = opt.action is StartTopicAction prevTopic ? TopicCategoryHelper.Normalize(prevTopic.topicCategory) : string.Empty },
                EditorOptionActionKind.Back => new BackAction(),
                _ => new GoToNodeAction { nextDialogueDefName = opt.action is GoToNodeAction prevGoTo ? (prevGoTo.nextDialogueDefName ?? string.Empty) : string.Empty }
            };
            if (kind == EditorOptionActionKind.Back)
            {
                opt.requiredDialogueFlag = opt.forbiddenDialogueFlag = opt.setDialogueFlag = opt.clearDialogueFlag = string.Empty;
                opt.incidentDefName = null;
                opt.questScriptDefName = null;
                opt.consumeCasualCooldown = false;
            }
        }

        private static EditorLineConditionKind GetLineConditionKind(NovelLineCondition condition) => condition switch
        {
            LineAlignmentRange => EditorLineConditionKind.AlignmentRange,
            LineAlignmentTier => EditorLineConditionKind.AlignmentTier,
            _ => EditorLineConditionKind.None
        };

        private static NovelLineCondition CreateLineCondition(EditorLineConditionKind kind, NovelLineCondition previous) => kind switch
        {
            EditorLineConditionKind.AlignmentRange => new LineAlignmentRange { range = previous is LineAlignmentRange prevRange ? prevRange.range : new FloatRange(-100f, 100f) },
            EditorLineConditionKind.AlignmentTier => new LineAlignmentTier { tier = previous is LineAlignmentTier prevTier ? prevTier.tier : default },
            _ => null
        };

        private static List<NovelDialogueLine> EnsureNodeLines(NovelEditorNode node)
        {
            node.dialogue ??= new NovelDialogueDef();
            node.dialogue.lines ??= [];
            for (int i = 0; i < node.dialogue.lines.Count; i++)
                node.dialogue.lines[i] ??= new NovelDialogueLine();
            return node.dialogue.lines;
        }

        private static string GetFirstLinePreview(NovelEditorNode node)
        {
            string text = node?.dialogue?.lines?.FirstOrDefault()?.textKey ?? string.Empty;
            return text.Length > 52 ? string.Concat(text.AsSpan(0, 52), "...") : text;
        }

        private static bool NodeLinesContain(NovelEditorNode node, string keyword)
        {
            if (node?.dialogue?.lines == null || keyword.NullOrEmpty()) return false;
            return node.dialogue.lines.Any(line => line != null && new[]
            {
                line.textKey, line.fixedName, line.voiceClipPath, line.portraitPath, line.lowAlignmentPortraitPath, line.highAlignmentPortraitPath
            }.Any(s => !s.NullOrEmpty() && s.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
        }

        private static float GetLineCardHeight(NovelDialogueLine line, bool isExpanded)
        {
            int rowCount = 2;
            if (isExpanded && line != null)
            {
                rowCount += 4;
                if (!line.hidePortrait)
                    return CardPaddingTop + rowCount * (DefaultRowHeight + DefaultVerticalSpacing) + TwoRowBlockHeight + DefaultVerticalSpacing + PortraitRowBlockHeight * 3f + DefaultVerticalSpacing * 2f + CardPaddingBottom;
            }
            return CardPaddingTop + rowCount * DefaultRowHeight + (rowCount - 1) * DefaultVerticalSpacing + CardPaddingBottom;
        }

        private static float GetOptionCardHeight(NovelDialogueOption opt)
        {
            bool isBack = GetOptionActionKind(opt?.action) == EditorOptionActionKind.Back;
            if (isBack)
                return CardPaddingTop + DefaultRowHeight * 2f + OptionIconRowHeight + DefaultVerticalSpacing * 2f + CardPaddingBottom;

            return CardPaddingTop
                + DefaultRowHeight * 5f
                + TwoRowBlockHeight * 2f
                + OptionIconRowHeight
                + DefaultVerticalSpacing * 7f
                + CardPaddingBottom;
        }
    }
}
