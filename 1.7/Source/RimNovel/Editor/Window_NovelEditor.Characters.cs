using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    // Characters tab: edits NovelStoryDef entries, flags, portraits, and greetings.
    public partial class Window_NovelEditor
    {
        private const float CharacterListRowHeight = 34f;
        private const float CharacterListRowStride = 38f;
        private const float CharacterPortraitSlotStride = 60f;
        private const float CharacterSectionHeaderHeight = 24f;
        private const float CharacterSubHeaderHeight = 22f;
        private const float CharacterInputRowHeight = 32f;
        private const float CharacterListItemHeight = 30f;
        private const float CharacterTopStoryBlockHeight = 56f;
        private const float GreetingDefBoxPadding = 10f;
        private const float GreetingDefRowHeight = 32f;
        private const float GreetingDefEntryStride = 38f;

        private string specificPawnThingIdBuf = string.Empty;
        private string raceThingDefInputBuf = string.Empty;
        private string pawnKindDefInputBuf = string.Empty;
        private string flagInputBuf = string.Empty;

        private int selectedGreetingDefIndex;
        private string greetingDefNameBuf = string.Empty;
        private string greetingStoryDefBuf = string.Empty;
        private string greetingTextBuf = string.Empty;
        private FloatRange greetingRangeBuf = new FloatRange(-100f, 100f);

        private void DrawCharactersTab(Rect rect)
        {
            Rect leftRect = new Rect(rect.x, rect.y, 280f, rect.height);
            Rect rightRect = new Rect(rect.x + 292f, rect.y, rect.width - 292f, rect.height);

            Widgets.DrawBoxSolidWithOutline(leftRect, PanelBgColor, PanelBorderColor, 1);
            Widgets.DrawBoxSolidWithOutline(rightRect, PanelBgColor, PanelBorderColor, 1);

            List<NovelStoryDef> stories = GlobalNovelAuthoringStore.StoryDefs;
            DrawCharacterLeftPanel(leftRect, stories);
            if (stories.Count == 0) return;

            selectedStoryIndex = Mathf.Clamp(selectedStoryIndex, 0, stories.Count - 1);
            NovelStoryDef story = stories[selectedStoryIndex];
            story.specificPawnThingID ??= [];
            story.raceThingDefs ??= [];
            story.pawnKindDefs ??= [];
            story.initialFlags ??= [];

            DrawCharacterRightPanel(rightRect, stories, story);
        }

        private void DrawCharacterLeftPanel(Rect leftRect, List<NovelStoryDef> stories)
        {
            float btnW = Mathf.Max(0f, leftRect.width - 20f);
            if (AutoSizedWidgets.LocButton(new Vector2(leftRect.x + 10f, leftRect.y + 10f), "RimNovel.Editor.Character.NewProfile", out _, height: UniformControlHeight, tipLocKey: "RimNovel.Editor.Character.NewProfile", minWidth: btnW, maxWidth: btnW))
            {
                string nextName = $"CustomStory_{stories.Count + 1}";
                stories.Add(new NovelStoryDef { defName = nextName, label = nextName, fixedName = "RimNovel.Editor.Character.DefaultDisplayName".Translate() });
                selectedStoryIndex = stories.Count - 1;
                greetingStoryDefBuf = nextName;
                SwitchActiveStoryDefName(nextName);
                GlobalNovelAuthoringStore.SaveToDisk();
            }

            Rect listOut = new Rect(leftRect.x + 8f, leftRect.y + 46f, leftRect.width - 16f, leftRect.height - 54f);
            Rect listView = new Rect(0f, 0f, listOut.width - 18f, Mathf.Max(listOut.height, stories.Count * CharacterListRowStride));
            Widgets.BeginScrollView(listOut, ref leftListScroll, listView);
            for (int i = 0; i < stories.Count; i++)
            {
                NovelStoryDef s = stories[i];
                if (s == null) continue;
                Rect row = new Rect(0f, i * CharacterListRowStride, listView.width, CharacterListRowHeight);
                if (i == selectedStoryIndex) Widgets.DrawBoxSolid(row, SelectedListItemBgColor);
                string labelName = s.fixedName.NullOrEmpty() ? "RimNovel.Editor.Character.UnnamedTag".Translate().ToString() : s.fixedName;
                if (Widgets.ButtonText(row, string.IsNullOrEmpty(s.defName) ? labelName : $"{labelName} [{s.defName}]", drawBackground: false))
                {
                    selectedStoryIndex = i;
                    if (!s.defName.NullOrEmpty()) { greetingStoryDefBuf = s.defName; SwitchActiveStoryDefName(s.defName); }
                }
                ApplyOptionalTip(row, "RimNovel.Editor.Character.ProfileItem");
            }
            Widgets.EndScrollView();
        }

        private void DrawCharacterRightPanel(Rect rightRect, List<NovelStoryDef> stories, NovelStoryDef story)
        {
            Rect formOut = new Rect(rightRect.x + 14f, rightRect.y + 12f, rightRect.width - 28f, rightRect.height - 24f);
            Rect formView = new Rect(0f, 0f, formOut.width - 18f, Mathf.Max(formOut.height, MeasureCharactersProfileHeight(story, GlobalNovelAuthoringStore.GreetingDefs)));
            Widgets.BeginScrollView(formOut, ref rightFormScroll, formView);

            var flow = new VerticalFlow(0f, formView.width, startY: 0f, defaultSpacing: 0f);
            if (!DrawProfileTopStoryRow(ref flow, stories, story)) { Widgets.EndScrollView(); return; }

            flow.CurrentY = DrawLabeledTextField(0f, formView.width, flow.CurrentY, "RimNovel.Editor.Character.FixedName", "RimNovel.Editor.Character.FixedName", ref story.fixedName);

            AutoSizedWidgets.LocLabel(new Vector2(0f, flow.CurrentY), "RimNovel.Editor.Character.SpecificPawnThingID", height: CharacterSectionHeaderHeight, tipLocKey: "RimNovel.Editor.Character.SpecificPawnThingID", isInlineLabel: false, maxWidth: formView.width);
            flow.CurrentY = DrawStringList(
                0f, formView.width, flow.CurrentY + CharacterSectionHeaderHeight, "RimNovel.Editor.Character.SpecificPawnThingID",
                ref specificPawnThingIdBuf, story.specificPawnThingID,
                pickMenuLabel: "RimNovel.Editor.Common.SelectPawn",
                buildPickOptions: onPicked => BuildSpecificPawnThingIdOptions(id =>
                {
                    if (!story.specificPawnThingID.Contains(id)) story.specificPawnThingID.Add(id);
                    onPicked?.Invoke();
                }),
                layout: CharacterListBodyLayout);

            AutoSizedWidgets.LocLabel(new Vector2(0f, flow.CurrentY), "RimNovel.Editor.Character.RaceThingDefs", height: CharacterSectionHeaderHeight, tipLocKey: "RimNovel.Editor.Character.RaceThingDefs", isInlineLabel: false, maxWidth: formView.width);
            flow.CurrentY = DrawDefList(
                0f, formView.width, flow.CurrentY + CharacterSectionHeaderHeight, "RimNovel.Editor.Character.RaceThingDefs",
                ref raceThingDefInputBuf, story.raceThingDefs, "RimNovel.Editor.Common.SelectRace", d => d.race != null);

            AutoSizedWidgets.LocLabel(new Vector2(0f, flow.CurrentY), "RimNovel.Editor.Character.PawnKindDefs", height: CharacterSectionHeaderHeight, tipLocKey: "RimNovel.Editor.Character.PawnKindDefs", isInlineLabel: false, maxWidth: formView.width);
            flow.CurrentY = DrawDefList(
                0f, formView.width, flow.CurrentY + CharacterSectionHeaderHeight, "RimNovel.Editor.Character.PawnKindDefs",
                ref pawnKindDefInputBuf, story.pawnKindDefs, "RimNovel.Editor.Common.SelectPawnKind", null);

            foreach (string key in new[]
            {
                "RimNovel.Editor.Character.AlignmentLabel",
                "RimNovel.Editor.Character.LowAlignmentLabel",
                "RimNovel.Editor.Character.MidAlignmentLabel",
                "RimNovel.Editor.Character.HighAlignmentLabel"
            })
            {
                string val = GetStoryAlignmentLabel(story, key);
                flow.CurrentY = DrawLabeledTextField(0f, formView.width, flow.CurrentY, key, key, ref val);
                SetStoryAlignmentLabel(story, key, val);
            }

            flow.CurrentY = DrawAlignmentAndCooldownRows(flow.CurrentY, story);

            AutoSizedWidgets.LocLabel(new Vector2(0f, flow.CurrentY), "RimNovel.Editor.Character.InitialFlags", height: CharacterSectionHeaderHeight, tipLocKey: "RimNovel.Editor.Character.InitialFlags", isInlineLabel: false, maxWidth: formView.width);
            flow.CurrentY = DrawStringList(
                0f, formView.width, flow.CurrentY + CharacterSectionHeaderHeight, "RimNovel.Editor.Character.InitialFlags",
                ref flagInputBuf, story.initialFlags,
                layout: CharacterListBodyLayout);

            flow.Space(10f);
            AutoSizedWidgets.LocLabel(new Vector2(0f, flow.CurrentY), "RimNovel.Editor.Character.PortraitPool", height: CharacterSectionHeaderHeight, tipLocKey: "RimNovel.Editor.Character.PortraitPool", isInlineLabel: true);
            flow.Space(CharacterSectionHeaderHeight + 2f);

            foreach (var (key, path, setter) in new (string, string, Action<string>)[]
            {
                ("RimNovel.Editor.Character.PortraitDefault", story.defaultPortraitPath, v => story.defaultPortraitPath = v),
                ("RimNovel.Editor.Character.PortraitLow", story.lowAlignmentPortraitPath, v => story.lowAlignmentPortraitPath = v),
                ("RimNovel.Editor.Character.PortraitHigh", story.highAlignmentPortraitPath, v => story.highAlignmentPortraitPath = v)
            })
            {
                DrawPortraitAssetRow(0f, formView.width, flow.CurrentY, key, key, path, null, setter);
                flow.Space(CharacterPortraitSlotStride);
            }

            flow.Space(14f);
            Widgets.DrawLineHorizontal(0f, flow.CurrentY, formView.width);
            flow.Space(12f);

            DrawGreetingDefsSection(formView.width, flow.CurrentY, story.defName);
            Widgets.EndScrollView();
        }

        private bool DrawProfileTopStoryRow(ref VerticalFlow flow, List<NovelStoryDef> stories, NovelStoryDef story)
        {
            Rect topStoryRow = flow.Next(52f);
            float controlY = topStoryRow.y + 20f;
            AutoSizedWidgets.LocLabel(new Vector2(0f, topStoryRow.y), "RimNovel.Editor.Character.Story", height: 20f, tipLocKey: "RimNovel.Editor.Character.Story", isInlineLabel: true);

            Rect storyDropdownRect = DrawStoryDefDropdown(new Vector2(0f, controlY), story.defName, "RimNovel.Editor.Character.Story", d =>
            {
                story.defName = d;
                greetingStoryDefBuf = d;
                SwitchActiveStoryDefName(d);
            });

            if (stories.Count > 1 && AutoSizedWidgets.LocButton(new Vector2(storyDropdownRect.xMax + 8f, controlY), "RimNovel.Editor.Character.DeleteProfile", out _, height: UniformFieldHeight, tipLocKey: "RimNovel.Editor.Character.DeleteProfile"))
            {
                string removedDefName = story.defName;
                stories.RemoveAt(selectedStoryIndex);
                selectedStoryIndex = Mathf.Clamp(selectedStoryIndex, 0, Math.Max(0, stories.Count - 1));
                if (!removedDefName.NullOrEmpty() && activeStoryDefName == removedDefName) activeStoryDefName = string.Empty;
                EnsureActiveStoryDefName();
                GlobalNovelAuthoringStore.SaveToDisk();
                return false;
            }

            flow.Space(4f);
            return true;
        }

        private static float DrawAlignmentAndCooldownRows(float y, NovelStoryDef story)
        {
            const float numFieldW = 72f;
            Rect initLbl = AutoSizedWidgets.LocLabel(new Vector2(0f, y + 2f), "RimNovel.Editor.Character.InitialAlignment", height: 22f, isInlineLabel: true);
            story.initialAlignment = DrawClampedFloatField(new Rect(initLbl.xMax + 4f, y, numFieldW, UniformFieldHeight), story.initialAlignment, "RimNovel.Editor.Character.InitialAlignment", -100f, 100f);

            Rect lowLbl = AutoSizedWidgets.LocLabel(new Vector2(initLbl.xMax + 4f + numFieldW + 14f, y + 2f), "RimNovel.Editor.Character.LowAlignmentMax", height: 22f, isInlineLabel: true);
            float nextLowMax = DrawClampedFloatField(new Rect(lowLbl.xMax + 4f, y, numFieldW, UniformFieldHeight), story.lowAlignmentMax, "RimNovel.Editor.Character.LowAlignmentMax", -100f, 100f);

            Rect highLbl = AutoSizedWidgets.LocLabel(new Vector2(lowLbl.xMax + 4f + numFieldW + 14f, y + 2f), "RimNovel.Editor.Character.HighAlignmentMin", height: 22f, isInlineLabel: true);
            float nextHighMin = DrawClampedFloatField(new Rect(highLbl.xMax + 4f, y, numFieldW, UniformFieldHeight), story.highAlignmentMin, "RimNovel.Editor.Character.HighAlignmentMin", -100f, 100f);

            if (!Mathf.Approximately(nextLowMax, story.lowAlignmentMax) && nextLowMax > nextHighMin) nextHighMin = nextLowMax;
            else if (!Mathf.Approximately(nextHighMin, story.highAlignmentMin) && nextHighMin < nextLowMax) nextLowMax = nextHighMin;

            story.lowAlignmentMax = nextLowMax;
            story.highAlignmentMin = nextHighMin;
            y += UniformRowStride;

            Rect cdLbl = AutoSizedWidgets.LocLabel(new Vector2(0f, y + 2f), "RimNovel.Editor.Character.CasualCooldown", height: 22f, isInlineLabel: true);
            float cdFieldX = cdLbl.xMax + 4f;
            if (int.TryParse(Widgets.TextField(new Rect(cdFieldX, y, numFieldW, UniformFieldHeight), Math.Max(0, story.casualCooldownDays).ToString())?.Trim(), out int parsedCd))
                story.casualCooldownDays = Math.Max(0, parsedCd);

            AutoSizedWidgets.LocCheckbox(new Vector2(cdFieldX + numFieldW + 14f, y), "RimNovel.Editor.Character.SyncAcrossPawns", ref story.syncAcrossPawns, height: UniformFieldHeight, tipLocKey: "RimNovel.Editor.Character.SyncAcrossPawns");
            return y + UniformRowStride;
        }

        private float DrawGreetingDefsSection(float width, float y, string profileStoryDefName)
        {
            List<NovelGreetingDef> greetings = GlobalNovelAuthoringStore.GreetingDefs;
            if (string.IsNullOrWhiteSpace(greetingStoryDefBuf)) greetingStoryDefBuf = profileStoryDefName?.Trim() ?? string.Empty;

            var secFlow = new VerticalFlow(0f, width, y, defaultSpacing: 0f);
            AutoSizedWidgets.LocLabel(new Vector2(0f, secFlow.CurrentY), "RimNovel.Editor.Character.GreetingDefs", height: 26f, tipLocKey: "RimNovel.Editor.Character.GreetingDefs", isInlineLabel: false, font: GameFont.Medium);
            secFlow.Space(30f);

            DrawCreateGreetingDefBar(ref secFlow, width, greetings);

            if (greetings.Count == 0)
            {
                AutoSizedWidgets.LocLabel(new Vector2(0f, secFlow.CurrentY), "RimNovel.Editor.Character.NoGreetings", height: CharacterSectionHeaderHeight, tipLocKey: "RimNovel.Editor.Character.CreateGreeting", isInlineLabel: true);
                secFlow.Space(30f);
                return secFlow.CurrentY;
            }

            DrawGreetingDefSelector(ref secFlow, width, greetings);
            NovelGreetingDef greeting = greetings[selectedGreetingDefIndex];
            if (greeting == null) return secFlow.CurrentY;
            greeting.greetings ??= [];

            secFlow.Space(6f);
            Rect boxRect = secFlow.Next(MeasureGreetingDefBoxHeight(greeting), spacingAfter: 8f);
            DrawActiveGreetingDefBox(boxRect, greetings, greeting);
            return boxRect.yMax + 8f;
        }

        private void DrawCreateGreetingDefBar(ref VerticalFlow secFlow, float width, List<NovelGreetingDef> greetings)
        {
            const float gap = 6f;
            Rect subHeaderSlot = secFlow.Next(CharacterSubHeaderHeight);
            AutoSizedWidgets.LocLabel(new Vector2(subHeaderSlot.x, subHeaderSlot.y), "RimNovel.Editor.Character.CreateGreeting", height: subHeaderSlot.height, tipLocKey: "RimNovel.Editor.Character.CreateGreeting", isInlineLabel: false);

            Rect createRow = secFlow.Next(36f);
            if (AutoSizedWidgets.LocButtonRight(width, createRow.y, "RimNovel.Editor.Character.CreateAndExportGreeting", out Rect createBtnRect, height: UniformControlHeight, tipLocKey: "RimNovel.Editor.Character.CreateAndExportGreeting"))
            {
                selectedGreetingDefIndex = Mathf.Max(0, greetings.IndexOf(CreateAndExportGreetingDef(greetingDefNameBuf, greetingStoryDefBuf)));
                greetingDefNameBuf = string.Empty;
            }

            Rect storyPickRect = DrawStoryDefDropdown(new Vector2(createBtnRect.x - gap, createRow.y), greetingStoryDefBuf, "RimNovel.Editor.Character.NewGreetingStory", d => greetingStoryDefBuf = d, rightAligned: true, height: UniformControlHeight);
            Rect newGreetingDefRect = new Rect(0f, createRow.y, Mathf.Max(0f, storyPickRect.x - gap), UniformControlHeight);
            greetingDefNameBuf = Widgets.TextField(newGreetingDefRect, greetingDefNameBuf);
            ApplyOptionalTip(newGreetingDefRect, "RimNovel.Editor.Character.NewGreetingDefName");
        }

        private void DrawGreetingDefSelector(ref VerticalFlow secFlow, float width, List<NovelGreetingDef> greetings)
        {
            selectedGreetingDefIndex = Mathf.Clamp(selectedGreetingDefIndex, 0, greetings.Count - 1);
            Rect subHeaderSlot = secFlow.Next(CharacterSubHeaderHeight);
            AutoSizedWidgets.LocLabel(new Vector2(subHeaderSlot.x, subHeaderSlot.y), "RimNovel.Editor.Character.SelectGreeting", height: subHeaderSlot.height, tipLocKey: "RimNovel.Editor.Character.SelectGreeting", isInlineLabel: false);

            string selectGreetingTip = "RimNovel.Editor.Character.SelectGreeting".Translate();
            for (int i = 0; i < greetings.Count; i++)
            {
                NovelGreetingDef p = greetings[i];
                if (p == null) continue;
                Rect selectorSlot = secFlow.Next(CharacterInputRowHeight);
                Rect selectorRect = new Rect(0f, selectorSlot.y, width, UniformControlHeight);
                if (i == selectedGreetingDefIndex) Widgets.DrawBoxSolid(selectorRect, SelectedListItemBgColor);
                if (Widgets.ButtonText(selectorRect, "RimNovel.Editor.Character.GreetingSummary".Translate(p.defName ?? string.Empty, p.storyDefName ?? string.Empty, (p.greetings?.Count ?? 0).ToString()), drawBackground: false))
                    selectedGreetingDefIndex = i;
                TooltipHandler.TipRegion(selectorRect, selectGreetingTip);
            }
        }

        private bool DrawActiveGreetingDefBox(Rect boxRect, List<NovelGreetingDef> greetings, NovelGreetingDef greeting)
        {
            Widgets.DrawBoxSolidWithOutline(boxRect, new Color(0.11f, 0.14f, 0.18f, 0.92f), new Color(0.26f, 0.34f, 0.42f), 1);

            float contentX = boxRect.x + GreetingDefBoxPadding;
            float contentW = Mathf.Max(0f, boxRect.width - GreetingDefBoxPadding * 2f);
            var boxFlow = new VerticalFlow(contentX, contentW, boxRect.y + GreetingDefBoxPadding, defaultSpacing: 0f);

            Rect defRow = boxFlow.Next(GreetingDefRowHeight);
            if (AutoSizedWidgets.LocButtonRight(contentX + contentW, defRow.y, "RimNovel.Editor.Common.Delete", out Rect delGreetingRect, height: 24f, tipLocKey: "RimNovel.Editor.Character.DeleteGreeting"))
            {
                greetings.RemoveAt(selectedGreetingDefIndex);
                selectedGreetingDefIndex = Mathf.Clamp(selectedGreetingDefIndex, 0, Math.Max(0, greetings.Count - 1));
                GlobalNovelAuthoringStore.SaveToDisk();
                return false;
            }

            if (AutoSizedWidgets.LocButtonRight(delGreetingRect.x - 6f, defRow.y, "RimNovel.Editor.Character.ExportGreeting", out Rect expGreetingRect, height: 24f, tipLocKey: "RimNovel.Editor.Character.ExportGreeting"))
                ExportGreetingAndNotify(greeting);

            Rect greetingDefLbl = AutoSizedWidgets.LocLabel(new Vector2(contentX, defRow.y), "RimNovel.Editor.Character.GreetingDefName", height: 24f, tipLocKey: "RimNovel.Editor.Character.GreetingDefName", isInlineLabel: true);
            Rect greetingDefFieldRect = new Rect(greetingDefLbl.xMax + 4f, defRow.y, Mathf.Max(0f, expGreetingRect.x - 10f - greetingDefLbl.xMax), 24f);
            greeting.defName = Widgets.TextField(greetingDefFieldRect, greeting.defName ?? string.Empty);
            TooltipHandler.TipRegion(greetingDefFieldRect, "RimNovel.Editor.Character.GreetingDefName".Translate());

            Rect metaRow = boxFlow.Next(UniformRowStride);
            Rect greetingStoryLbl = AutoSizedWidgets.LocLabel(new Vector2(contentX, metaRow.y + 2f), "RimNovel.Editor.Character.GreetingStory", height: 22f, tipLocKey: "RimNovel.Editor.Character.GreetingStory", isInlineLabel: true);
            DrawStoryDefDropdown(new Vector2(greetingStoryLbl.xMax + 4f, metaRow.y), greeting.storyDefName, "RimNovel.Editor.Character.GreetingStory", d => greeting.storyDefName = d);

            DrawGreetingRowControls(boxFlow.Next(UniformRowStride), ref greetingTextBuf, ref greetingRangeBuf, "RimNovel.Editor.Common.Add", () =>
            {
                string greetingText = greetingTextBuf?.Trim();
                if (!greetingText.NullOrEmpty())
                {
                    greeting.greetings.Add(new NovelGreetingEntry { textKey = greetingText, alignmentRange = greetingRangeBuf });
                    greetingTextBuf = string.Empty;
                }
            });

            for (int gIdx = greeting.greetings.Count - 1; gIdx >= 0; gIdx--)
            {
                if (greeting.greetings[gIdx] == null) { greeting.greetings.RemoveAt(gIdx); continue; }
                Rect entrySlot = boxFlow.Next(GreetingDefEntryStride);
                Rect rowRect = new Rect(contentX, entrySlot.y, contentW, GreetingDefRowHeight);
                Widgets.DrawBoxSolid(rowRect, DarkNestedRowBgColor);
                int capturedIdx = gIdx;
                DrawGreetingRowControls(rowRect, ref greeting.greetings[gIdx].textKey, ref greeting.greetings[gIdx].alignmentRange, "RimNovel.Editor.Common.Remove", () => greeting.greetings.RemoveAt(capturedIdx));
            }

            return true;
        }

        private float MeasureCharactersProfileHeight(NovelStoryDef story, List<NovelGreetingDef> greetings)
        {
            int greetingCount = greetings?.Count ?? 0;
            float labeledFieldH = LabeledFieldBlockHeight + UniformFieldSpacing;
            int activeGreetingIdx = Mathf.Clamp(selectedGreetingDefIndex, 0, Math.Max(0, greetingCount - 1));

            return MeasureStackHeight(
            [
                CharacterTopStoryBlockHeight,
                labeledFieldH,
                MeasureListHeight(story?.specificPawnThingID?.Count ?? 0, CharacterListBodyLayout, CharacterSectionHeaderHeight),
                MeasureListHeight(story?.raceThingDefs?.Count(r => r != null && !r.defName.NullOrEmpty()) ?? 0, CharacterListBodyLayout, CharacterSectionHeaderHeight),
                MeasureListHeight(story?.pawnKindDefs?.Count(k => k != null && !k.defName.NullOrEmpty()) ?? 0, CharacterListBodyLayout, CharacterSectionHeaderHeight),
                labeledFieldH * 4f,
                UniformRowStride * 2f,
                MeasureListHeight(story?.initialFlags?.Count ?? 0, CharacterListBodyLayout, CharacterSectionHeaderHeight),
                36f,
                CharacterPortraitSlotStride * 3f,
                114f,
                greetingCount > 0 ? CharacterSubHeaderHeight + greetingCount * CharacterInputRowHeight + 6f : CharacterInputRowHeight - 2f,
                greetingCount > 0 ? MeasureGreetingDefBoxHeight(greetings[activeGreetingIdx]) + 8f : 0f
            ]);
        }

        private static float MeasureGreetingDefBoxHeight(NovelGreetingDef greeting) =>
            greeting == null ? 0f : GreetingDefBoxPadding * 2f + GreetingDefRowHeight + UniformRowStride * 2f + (greeting.greetings?.Count ?? 0) * GreetingDefEntryStride;

        private static string GetStoryAlignmentLabel(NovelStoryDef s, string key) => key switch
        {
            "RimNovel.Editor.Character.AlignmentLabel" => s.alignmentLabel,
            "RimNovel.Editor.Character.LowAlignmentLabel" => s.lowAlignmentLabel,
            "RimNovel.Editor.Character.MidAlignmentLabel" => s.midAlignmentLabel,
            _ => s.highAlignmentLabel
        };

        private static void SetStoryAlignmentLabel(NovelStoryDef s, string key, string value)
        {
            switch (key)
            {
                case "RimNovel.Editor.Character.AlignmentLabel": s.alignmentLabel = value; break;
                case "RimNovel.Editor.Character.LowAlignmentLabel": s.lowAlignmentLabel = value; break;
                case "RimNovel.Editor.Character.MidAlignmentLabel": s.midAlignmentLabel = value; break;
                case "RimNovel.Editor.Character.HighAlignmentLabel": s.highAlignmentLabel = value; break;
            }
        }

        private static Rect DrawStoryDefDropdown(Vector2 pos, string currentDefName, string tipKey, Action<string> onSelect, bool rightAligned = false, float height = UniformFieldHeight)
        {
            List<string> allStoryDefs = GlobalNovelAuthoringStore.GetAllStoryDefNames();
            string label = currentDefName.NullOrEmpty() ? "RimNovel.Editor.Common.SelectStory" : currentDefName;
            IEnumerable<FloatMenuOption> opts = allStoryDefs.Count > 0
                ? allStoryDefs.Select(d => new FloatMenuOption(d, () => onSelect?.Invoke(d)))
                : [new FloatMenuOption("RimNovel.Editor.Common.None".Translate(), null)];

            return rightAligned
                ? AutoSizedWidgets.LocDropdownButtonRight(pos.x, pos.y, label, opts, height, tipKey)
                : AutoSizedWidgets.LocDropdownButton(pos, label, opts, height, tipKey);
        }

        private static IEnumerable<FloatMenuOption> BuildSpecificPawnThingIdOptions(Action<string> onPicked)
        {
            var seen = new HashSet<string>();
            var candidates = new List<Pawn>();
            void AddPawn(Pawn p) { if (p != null && !p.ThingID.NullOrEmpty() && seen.Add(p.ThingID)) candidates.Add(p); }

            if (Current.ProgramState == ProgramState.Playing && Find.Maps != null)
                foreach (Map map in Find.Maps)
                    foreach (Pawn p in map?.mapPawns?.AllPawnsSpawned ?? [])
                        AddPawn(p);

            if (Find.World?.worldPawns != null)
                foreach (Pawn p in Find.World.worldPawns.AllPawnsAliveOrDead)
                    AddPawn(p);

            return candidates.OrderBy(p => p.ThingID, StringComparer.Ordinal)
                .Select(p => new FloatMenuOption(p.LabelShort.NullOrEmpty() ? p.ThingID : $"{p.ThingID} ({p.LabelShort})", () => onPicked?.Invoke(p.ThingID)));
        }

        private static void DrawGreetingRowControls(Rect rowRect, ref string greetingText, ref FloatRange rangeValue, string actionLocKey, Action onAction)
        {
            const float rangeW = 144f, gap = 6f;
            if (AutoSizedWidgets.LocButtonRight(rowRect.xMax - 4f, rowRect.y + 4f, actionLocKey, out Rect actionRect, height: 24f, tipLocKey: actionLocKey))
                onAction?.Invoke();

            float rangeX = actionRect.x - gap - rangeW;
            Rect rangeRect = new Rect(rangeX, rowRect.y + 4f, rangeW, 24f);
            rangeValue = DrawFloatRangeRow(rangeX, rowRect.y + 4f, 0f, string.Empty, rangeValue);
            TooltipHandler.TipRegion(rangeRect, "RimNovel.Editor.Character.GreetingRange".Translate());

            float textX = rowRect.x + 6f;
            Rect textRect = new Rect(textX, rowRect.y + 3f, Mathf.Max(0f, rangeX - gap - textX), UniformFieldHeight);
            greetingText = Widgets.TextField(textRect, greetingText ?? string.Empty);
            ApplyOptionalTip(textRect, "RimNovel.Editor.Character.GreetingText");
        }

        private static NovelGreetingDef CreateAndExportGreetingDef(string rawDefName, string rawStoryDefName)
        {
            string cleanStoryDef = rawStoryDefName?.Trim() ?? string.Empty;
            string baseName = string.IsNullOrWhiteSpace(rawDefName)
                ? $"{(cleanStoryDef.NullOrEmpty() ? "Story" : cleanStoryDef)}_GreetingDef_{GlobalNovelAuthoringStore.GreetingDefs.Count + 1}"
                : SanitizeSegment(rawDefName.Trim());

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
            ExportGreetingAndNotify(greeting);
            return greeting;
        }

        private static void ExportGreetingAndNotify(NovelGreetingDef greeting)
        {
            string exportedPath = NovelGreetingDefExporter.ExportToFile(greeting);
            GlobalNovelAuthoringStore.SaveToDisk();
            Messages.Message("RimNovel.Editor.Character.GreetingExportedMessage".Translate(greeting?.defName ?? string.Empty, exportedPath), MessageTypeDefOf.TaskCompletion, false);
        }
    }
}
