using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    // Reactions tab: edits NovelReactionDef entries, alignment ranges, cooldowns, and trigger types.
    public partial class Window_NovelEditor
    {
        private const float ReactionListRowHeight = 38f;
        private const float ReactionListRowStride = 42f;
        private const float ReactionDropdownSlotHeight = 36f;
        private const float ReactionLineLabelHeight = 24f;
        private const float ReactionLineAreaHeight = 72f;
        private const float ReactionEntryRowStride = 38f;
        private const float ReactionTriggerHeaderHeight = 24f;

        private string reactionTextKeyBuf = string.Empty;
        private FloatRange reactionAlignmentRangeBuf = new FloatRange(-100f, 100f);
        private string reactionPortraitPathBuf = string.Empty;
        private string reactionVoiceClipPathBuf = string.Empty;
        private int reactionCooldownTicksBuf = 2500;
        private NovelReactionTriggerType reactionTriggerTypeBuf = NovelReactionTriggerType.OnIncidentFired;
        private string reactionIncidentCategoryInputBuf = string.Empty;
        private readonly List<IncidentCategoryDef> reactionIncidentCategoryBuf = new List<IncidentCategoryDef>();
        private string reactionQuestScriptInputBuf = string.Empty;
        private readonly List<QuestScriptDef> reactionQuestScriptBuf = new List<QuestScriptDef>();

        private void DrawReactionsTab(Rect rect)
        {
            Rect leftRect = new Rect(rect.x, rect.y, 280f, rect.height);
            Rect rightRect = new Rect(rect.x + 292f, rect.y, rect.width - 292f, rect.height);

            Widgets.DrawBoxSolidWithOutline(leftRect, PanelBgColor, PanelBorderColor, 1);
            Widgets.DrawBoxSolidWithOutline(rightRect, PanelBgColor, PanelBorderColor, 1);

            List<NovelReactionDef> defs = GlobalNovelAuthoringStore.ReactionDefs;
            DrawReactionLeftPanel(leftRect, defs);

            if (defs.Count == 0) return;
            selectedRuleIndex = Mathf.Clamp(selectedRuleIndex, 0, defs.Count - 1);
            NovelReactionDef currentDef = defs[selectedRuleIndex];
            if (currentDef == null) return;
            currentDef.reactions ??= new List<NovelReactionEntry>();

            DrawReactionRightPanel(rightRect, currentDef);
        }

        private void DrawReactionLeftPanel(Rect leftRect, List<NovelReactionDef> defs)
        {
            float btnW = Mathf.Max(0f, leftRect.width - 20f);
            if (AutoSizedWidgets.LocButton(new Vector2(leftRect.x + 10f, leftRect.y + 10f), "RimNovel.Editor.Common.Add", out _, height: UniformControlHeight, minWidth: btnW, maxWidth: btnW))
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
                    reactions = new List<NovelReactionEntry>()
                });
                selectedRuleIndex = defs.Count - 1;
                GlobalNovelAuthoringStore.SaveToDisk();
            }

            Rect listOut = new Rect(leftRect.x + 8f, leftRect.y + 46f, leftRect.width - 16f, leftRect.height - 54f);
            Rect listView = new Rect(0f, 0f, listOut.width - 18f, Mathf.Max(listOut.height, defs.Count * ReactionListRowStride));
            Widgets.BeginScrollView(listOut, ref leftListScroll, listView);
            for (int i = 0; i < defs.Count; i++)
            {
                NovelReactionDef item = defs[i];
                if (item == null) continue;
                Rect row = new Rect(0f, i * ReactionListRowStride, listView.width, ReactionListRowHeight);
                if (i == selectedRuleIndex) Widgets.DrawBoxSolid(row, SelectedListItemBgColor);
                string defTitle = item.defName.NullOrEmpty() ? "Unnamed" : item.defName;
                string storyTitle = item.storyDefName.NullOrEmpty() ? "None" : item.storyDefName;
                if (Widgets.ButtonText(row, $"{defTitle}\n[{storyTitle}]", drawBackground: false))
                    selectedRuleIndex = i;
                string ruleTip = "RimNovel.Editor.Reaction.ReactionItem.Tip".Translate(defTitle, storyTitle, (item.reactions?.Count ?? 0).ToString());
                if (!ruleTip.NullOrEmpty()) TooltipHandler.TipRegion(row, ruleTip);
            }
            Widgets.EndScrollView();
        }

        private void DrawReactionRightPanel(Rect rightRect, NovelReactionDef def)
        {
            Rect formOut = new Rect(rightRect.x + 14f, rightRect.y + 12f, rightRect.width - 28f, rightRect.height - 24f);
            Rect formView = new Rect(0f, 0f, formOut.width - 18f, Mathf.Max(formOut.height, MeasureReactionInspectorHeight(def)));
            Widgets.BeginScrollView(formOut, ref rightFormScroll, formView);

            var flow = new VerticalFlow(0f, formView.width, startY: 0f, defaultSpacing: 0f);

            Rect defRow = flow.Next(UniformRowStride);
            if (AutoSizedWidgets.LocButtonRight(formView.width, defRow.y, "RimNovel.Editor.Common.Delete", out Rect delRect, height: UniformFieldHeight))
            {
                GlobalNovelAuthoringStore.ReactionDefs.RemoveAt(selectedRuleIndex);
                selectedRuleIndex = Mathf.Clamp(selectedRuleIndex, 0, Math.Max(0, GlobalNovelAuthoringStore.ReactionDefs.Count - 1));
                GlobalNovelAuthoringStore.SaveToDisk();
                Widgets.EndScrollView();
                return;
            }

            if (AutoSizedWidgets.LocButtonRight(delRect.x - 6f, defRow.y, "RimNovel.Editor.Reaction.ExportReaction", out Rect expRect, height: UniformFieldHeight, tipLocKey: "RimNovel.Editor.Reaction.ExportReaction"))
                ExportReactionAndNotify(def);

            Rect defLbl = AutoSizedWidgets.LocLabel(new Vector2(0f, defRow.y + 2f), "RimNovel.Editor.Reaction.DefName", height: 22f, tipLocKey: "RimNovel.Editor.Reaction.DefName", isInlineLabel: true);
            Rect defFieldRect = new Rect(defLbl.xMax + 4f, defRow.y, Mathf.Max(0f, expRect.x - 10f - defLbl.xMax), UniformFieldHeight);
            def.defName = Widgets.TextField(defFieldRect, def.defName ?? string.Empty);
            TooltipHandler.TipRegion(defFieldRect, "RimNovel.Editor.Reaction.DefName".Translate());

            Rect metaRow = flow.Next(UniformRowStride);
            Rect storyLbl = AutoSizedWidgets.LocLabel(new Vector2(0f, metaRow.y + 2f), "RimNovel.Editor.Reaction.Story", height: 22f, tipLocKey: "RimNovel.Editor.Reaction.Story", isInlineLabel: true);
            Rect storyMenuRect = DrawStoryDefDropdown(new Vector2(storyLbl.xMax + 4f, metaRow.y), def.storyDefName, "RimNovel.Editor.Reaction.Story", d => def.storyDefName = d);

            AutoSizedWidgets.LocCheckbox(
                new Vector2(storyMenuRect.xMax + 12f, metaRow.y),
                "RimNovel.Editor.Reaction.RequireStoryPawn",
                ref def.requireStoryPawn,
                height: UniformFieldHeight,
                tipLocKey: "RimNovel.Editor.Reaction.RequireStoryPawn");

            flow.CurrentY = DrawLabeledTextField(0f, formView.width, flow.CurrentY, "RimNovel.Editor.Reaction.FixedName", "RimNovel.Editor.Reaction.FixedName", ref def.fixedName);

            DrawReactionEntryComposerAndList(ref flow, def);

            Widgets.EndScrollView();
        }

        private void DrawReactionEntryComposerAndList(ref VerticalFlow flow, NovelReactionDef def)
        {
            Rect lineLabelSlot = flow.Next(ReactionLineLabelHeight);
            AutoSizedWidgets.LocLabel(new Vector2(lineLabelSlot.x, lineLabelSlot.y), "RimNovel.Editor.Reaction.Line", height: lineLabelSlot.height, tipLocKey: "RimNovel.Editor.Reaction.Line", maxWidth: lineLabelSlot.width);

            Rect lineAreaRect = flow.Next(ReactionLineAreaHeight, spacingAfter: UniformFieldSpacing);
            reactionTextKeyBuf = Widgets.TextArea(lineAreaRect, reactionTextKeyBuf ?? string.Empty);
            TooltipHandler.TipRegion(lineAreaRect, "RimNovel.Editor.Reaction.Line".Translate());

            Rect rangeRow = flow.Next(UniformRowStride);
            Rect rangeLbl = AutoSizedWidgets.LocLabel(new Vector2(0f, rangeRow.y + 2f), "RimNovel.Editor.Reaction.AlignmentRange", height: 22f, tipLocKey: "RimNovel.Editor.Reaction.AlignmentRange", isInlineLabel: true);
            reactionAlignmentRangeBuf = DrawFloatRangeRow(rangeLbl.xMax + 4f, rangeRow.y, 144f, string.Empty, reactionAlignmentRangeBuf);

            Rect portraitSlot = flow.Next(PortraitRowBlockHeight + UniformFieldSpacing);
            DrawPortraitAssetRow(0f, flow.Width, portraitSlot.y, "RimNovel.Editor.Reaction.PortraitPath", "RimNovel.Editor.Reaction.PortraitPath", reactionPortraitPathBuf, GlobalNovelAuthoringStore.StoryDefs.FirstOrDefault(s => s?.defName == def.storyDefName), val => reactionPortraitPathBuf = val);

            DrawVoiceClipControlRow(flow.Next(UniformRowStride), "RimNovel.Editor.Reaction.VoiceClip", reactionVoiceClipPathBuf, val => reactionVoiceClipPathBuf = val);

            Rect cdRow = flow.Next(UniformRowStride);
            Rect cdLbl = AutoSizedWidgets.LocLabel(new Vector2(0f, cdRow.y + 2f), "RimNovel.Editor.Reaction.CooldownTicks", height: 22f, tipLocKey: "RimNovel.Editor.Reaction.CooldownTicks", isInlineLabel: true);
            Rect cdFieldRect = new Rect(cdLbl.xMax + 4f, cdRow.y, 90f, UniformFieldHeight);
            if (int.TryParse(Widgets.TextField(cdFieldRect, reactionCooldownTicksBuf.ToString())?.Trim(), out int parsedCd))
                reactionCooldownTicksBuf = Math.Max(0, parsedCd);
            TooltipHandler.TipRegion(cdFieldRect, "RimNovel.Editor.Reaction.CooldownTicks".Translate());

            DrawEnumDropdown(ref flow, "RimNovel.Editor.Reaction.TriggerValue", "RimNovel.Editor.Reaction.Trigger", reactionTriggerTypeBuf, val => reactionTriggerTypeBuf = val);

            if (reactionTriggerTypeBuf == NovelReactionTriggerType.OnIncidentFired)
            {
                AutoSizedWidgets.LocLabel(new Vector2(0f, flow.CurrentY), "RimNovel.Editor.Reaction.IncidentCategory", height: ReactionTriggerHeaderHeight, tipLocKey: "RimNovel.Editor.Reaction.IncidentCategory", isInlineLabel: false, maxWidth: flow.Width);
                flow.CurrentY = DrawDefList(
                    0f, flow.Width, flow.CurrentY + ReactionTriggerHeaderHeight, "RimNovel.Editor.Reaction.IncidentCategory",
                    ref reactionIncidentCategoryInputBuf, reactionIncidentCategoryBuf, "RimNovel.Editor.Common.None",
                    layout: ReactionTriggerListBodyLayout);
            }

            if (IsQuestTrigger(reactionTriggerTypeBuf))
            {
                AutoSizedWidgets.LocLabel(new Vector2(0f, flow.CurrentY), "RimNovel.Editor.Reaction.QuestScript", height: ReactionTriggerHeaderHeight, tipLocKey: "RimNovel.Editor.Reaction.QuestScript", isInlineLabel: false, maxWidth: flow.Width);
                flow.CurrentY = DrawDefList(
                    0f, flow.Width, flow.CurrentY + ReactionTriggerHeaderHeight, "RimNovel.Editor.Reaction.QuestScript",
                    ref reactionQuestScriptInputBuf, reactionQuestScriptBuf, "RimNovel.Editor.Common.None",
                    layout: ReactionTriggerListBodyLayout);
            }

            Rect addRow = flow.Next(UniformRowStride);
            if (AutoSizedWidgets.LocButton(new Vector2(0f, addRow.y), "RimNovel.Editor.Common.Add", out _, height: UniformFieldHeight, tipLocKey: "RimNovel.Editor.Common.Add"))
            {
                def.reactions.Add(new NovelReactionEntry
                {
                    textKey = reactionTextKeyBuf ?? string.Empty,
                    alignmentRange = reactionAlignmentRangeBuf,
                    portraitPath = reactionPortraitPathBuf,
                    voiceClipPath = reactionVoiceClipPathBuf,
                    cooldownTicks = Math.Max(0, reactionCooldownTicksBuf),
                    triggerType = reactionTriggerTypeBuf,
                    incidentCategoryDef = reactionIncidentCategoryBuf.Where(d => d != null).Distinct().ToList(),
                    questScriptDefName = reactionQuestScriptBuf.Where(d => d != null).Distinct().ToList()
                });
                reactionTextKeyBuf = string.Empty;
            }

            for (int i = def.reactions.Count - 1; i >= 0; i--)
            {
                NovelReactionEntry entry = def.reactions[i];
                if (entry == null) { def.reactions.RemoveAt(i); continue; }
                Rect slot = flow.Next(ReactionEntryRowStride);
                Rect rowRect = new Rect(0f, slot.y, flow.Width, ReactionListRowHeight);
                Widgets.DrawBoxSolid(rowRect, SubRowBgColor);

                int capturedIdx = i;
                if (AutoSizedWidgets.LocButtonRight(rowRect.xMax - 4f, rowRect.y + 6f, "RimNovel.Editor.Common.Remove", out Rect rmRect, height: 24f))
                {
                    def.reactions.RemoveAt(capturedIdx);
                    continue;
                }

                string summary = $"[{entry.triggerType}] ({entry.alignmentRange.min:0.##}~{entry.alignmentRange.max:0.##}, cd:{entry.cooldownTicks}) {entry.textKey}";
                AutoSizedWidgets.LabelWithWidth(new Vector2(rowRect.x + 8f, rowRect.y + 8f), summary, Mathf.Max(0f, rmRect.x - 14f - rowRect.x), height: 22f);
            }
        }

        private float MeasureReactionInspectorHeight(NovelReactionDef def)
        {
            if (def == null) return 0f;
            float labeledH = LabeledFieldBlockHeight + UniformFieldSpacing;
            float portraitH = PortraitRowBlockHeight + UniformFieldSpacing;
            int entryCount = def.reactions?.Count(r => r != null) ?? 0;

            return MeasureStackHeight(
            [
                UniformRowStride,
                UniformRowStride,
                labeledH,
                ReactionLineLabelHeight,
                ReactionLineAreaHeight,
                UniformRowStride,
                portraitH,
                UniformRowStride,
                UniformRowStride,
                ReactionDropdownSlotHeight,
                reactionTriggerTypeBuf == NovelReactionTriggerType.OnIncidentFired ? MeasureListHeight(reactionIncidentCategoryBuf.Count, ReactionTriggerListBodyLayout, ReactionTriggerHeaderHeight) : 0f,
                IsQuestTrigger(reactionTriggerTypeBuf) ? MeasureListHeight(reactionQuestScriptBuf.Count, ReactionTriggerListBodyLayout, ReactionTriggerHeaderHeight) : 0f,
                UniformRowStride,
                entryCount * ReactionEntryRowStride,
                UniformFieldSpacing * 2f
            ]);
        }

        private static void ExportReactionAndNotify(NovelReactionDef def)
        {
            if (def == null) return;
            string exportedPath = NovelReactionDefExporter.ExportToFile(def);
            GlobalNovelAuthoringStore.SaveToDisk();
            Messages.Message("RimNovel.Editor.Reaction.ExportedMessage".Translate(def.defName ?? string.Empty, exportedPath), MessageTypeDefOf.TaskCompletion, false);
        }

        private static void DrawEnumDropdown<TEnum>(ref VerticalFlow flow, string valueKey, string tipKey, TEnum currentValue, Action<TEnum> onSelect) where TEnum : struct, Enum
        {
            Rect slot = flow.Next(ReactionDropdownSlotHeight);
            AutoSizedWidgets.LocDropdownButton(
                new Vector2(0f, slot.y), valueKey,
                Enum.GetValues<TEnum>().Select(val => new FloatMenuOption(valueKey.Translate(val.ToString()), () => onSelect(val))),
                height: UniformControlHeight, tipLocKey: tipKey, args: [currentValue.ToString()]);
        }

        private static bool IsQuestTrigger(NovelReactionTriggerType triggerType) =>
            triggerType is NovelReactionTriggerType.OnQuestFired
                or NovelReactionTriggerType.OnQuestActive
                or NovelReactionTriggerType.OnQuestSucceed
                or NovelReactionTriggerType.OnQuestFail;
    }
}
