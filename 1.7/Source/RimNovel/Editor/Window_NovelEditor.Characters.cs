using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    // Characters tab: edits NovelStoryDef entries, flags, and portraits.
    public partial class Window_NovelEditor
    {
        private const float CharacterListRowHeight = DefaultRowHeight * 2f;
        private const float CharacterListRowStride = CharacterListRowHeight + DefaultVerticalSpacing;

        private string specificPawnThingIdBuf = string.Empty;
        private string raceThingDefInputBuf = string.Empty;
        private string pawnKindDefInputBuf = string.Empty;
        private string flagInputBuf = string.Empty;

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
            const float pad = 10f;
            float btnW = Mathf.Max(0f, leftRect.width - pad * 2f);
            var flow = new VerticalFlow(leftRect.x + pad, btnW, leftRect.y + pad, defaultSpacing: DefaultVerticalSpacing);

            Rect newBtnRow = flow.Next(DefaultRowHeight);
            if (AutoSizedWidgets.LocButton(new Vector2(newBtnRow.x, newBtnRow.y), "RimNovel.Editor.Character.NewProfile", out _, height: newBtnRow.height, tipLocKey: "RimNovel.Editor.Character.NewProfile", minWidth: btnW, maxWidth: btnW))
            {
                string nextName = $"CustomStory_{stories.Count + 1}";
                stories.Add(new NovelStoryDef { defName = nextName, label = nextName, fixedName = "RimNovel.Editor.Character.DefaultDisplayName".Translate() });
                selectedStoryIndex = stories.Count - 1;
                SwitchActiveStoryDefName(nextName);
                GlobalNovelAuthoringStore.SaveToDisk();
            }

            Rect listOut = new Rect(leftRect.x + pad, flow.CurrentY, btnW, Mathf.Max(DefaultRowHeight, leftRect.yMax - flow.CurrentY - pad));
            Rect listView = new Rect(0f, 0f, listOut.width - 18f, Mathf.Max(listOut.height, stories.Count * CharacterListRowStride));
            Widgets.BeginScrollView(listOut, ref leftListScroll, listView);
            var listFlow = new VerticalFlow(0f, listView.width, startY: 0f, defaultSpacing: DefaultVerticalSpacing);
            for (int i = 0; i < stories.Count; i++)
            {
                NovelStoryDef s = stories[i];
                if (s == null) continue;
                Rect row = listFlow.Next(CharacterListRowHeight);
                if (i == selectedStoryIndex) Widgets.DrawBoxSolid(row, SelectedListItemBgColor);
                string labelName = s.fixedName.NullOrEmpty() ? "RimNovel.Editor.Character.UnnamedTag".Translate().ToString() : s.fixedName;
                if (Widgets.ButtonText(row, string.IsNullOrEmpty(s.defName) ? labelName : $"{labelName} [{s.defName}]", drawBackground: false))
                {
                    selectedStoryIndex = i;
                    lastCharactersFormHeight = 0f;
                    if (!s.defName.NullOrEmpty()) SwitchActiveStoryDefName(s.defName);
                }
                ApplyOptionalTip(row, "RimNovel.Editor.Character.ProfileItem");
            }
            Widgets.EndScrollView();
        }

        private void DrawCharacterRightPanel(Rect rightRect, List<NovelStoryDef> stories, NovelStoryDef story)
        {
            const float pad = 10f;
            Rect formOut = new Rect(rightRect.x + pad, rightRect.y + pad, rightRect.width - pad * 2f, rightRect.height - pad * 2f);
            Rect formView = new Rect(0f, 0f, formOut.width - 18f, Mathf.Max(formOut.height, lastCharactersFormHeight));
            Widgets.BeginScrollView(formOut, ref rightFormScroll, formView);

            var flow = new VerticalFlow(0f, formView.width, startY: 0f, defaultSpacing: DefaultVerticalSpacing);
            if (!DrawProfileTopStoryRow(ref flow, stories, story)) { Widgets.EndScrollView(); return; }

            flow.LabeledTextField("RimNovel.Editor.Character.FixedName", "RimNovel.Editor.Character.FixedName", ref story.fixedName);

            Rect specificHeader = flow.Next(gapAfter: 0f);
            AutoSizedWidgets.LocLabel(new Vector2(specificHeader.x, specificHeader.y), "RimNovel.Editor.Character.SpecificPawnThingID", height: specificHeader.height, tipLocKey: "RimNovel.Editor.Character.SpecificPawnThingID", isInlineLabel: false, maxWidth: formView.width);
            flow.CurrentY = DrawStringList(
                0f, formView.width, flow.CurrentY, "RimNovel.Editor.Character.SpecificPawnThingID",
                ref specificPawnThingIdBuf, story.specificPawnThingID,
                pickMenuLabel: "RimNovel.Editor.Common.SelectPawn",
                buildPickOptions: onPicked => BuildSpecificPawnThingIdOptions(id =>
                {
                    if (!story.specificPawnThingID.Contains(id)) story.specificPawnThingID.Add(id);
                    onPicked?.Invoke();
                }),
                layout: CharacterListBodyLayout);

            Rect raceHeader = flow.Next(gapAfter: 0f);
            AutoSizedWidgets.LocLabel(new Vector2(raceHeader.x, raceHeader.y), "RimNovel.Editor.Character.RaceThingDefs", height: raceHeader.height, tipLocKey: "RimNovel.Editor.Character.RaceThingDefs", isInlineLabel: false, maxWidth: formView.width);
            flow.CurrentY = DrawDefList(
                0f, formView.width, flow.CurrentY, "RimNovel.Editor.Character.RaceThingDefs",
                ref raceThingDefInputBuf, story.raceThingDefs, "RimNovel.Editor.Common.SelectRace", d => d.race != null);

            Rect kindHeader = flow.Next(gapAfter: 0f);
            AutoSizedWidgets.LocLabel(new Vector2(kindHeader.x, kindHeader.y), "RimNovel.Editor.Character.PawnKindDefs", height: kindHeader.height, tipLocKey: "RimNovel.Editor.Character.PawnKindDefs", isInlineLabel: false, maxWidth: formView.width);
            flow.CurrentY = DrawDefList(
                0f, formView.width, flow.CurrentY, "RimNovel.Editor.Character.PawnKindDefs",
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
                flow.LabeledTextField(key, key, ref val);
                SetStoryAlignmentLabel(story, key, val);
            }

            DrawAlignmentAndCooldownRows(ref flow, story);

            Rect flagsHeader = flow.Next(gapAfter: 0f);
            AutoSizedWidgets.LocLabel(new Vector2(flagsHeader.x, flagsHeader.y), "RimNovel.Editor.Character.InitialFlags", height: flagsHeader.height, tipLocKey: "RimNovel.Editor.Character.InitialFlags", isInlineLabel: false, maxWidth: formView.width);
            flow.CurrentY = DrawStringList(
                0f, formView.width, flow.CurrentY, "RimNovel.Editor.Character.InitialFlags",
                ref flagInputBuf, story.initialFlags,
                layout: CharacterListBodyLayout);

            Rect poolHeader = flow.Next(gapAfter: 0f);
            AutoSizedWidgets.LocLabel(new Vector2(poolHeader.x, poolHeader.y), "RimNovel.Editor.Character.PortraitPool", height: poolHeader.height, tipLocKey: "RimNovel.Editor.Character.PortraitPool", isInlineLabel: true);

            foreach (var (key, path, setter) in new (string, string, Action<string>)[]
            {
                ("RimNovel.Editor.Character.PortraitDefault", story.defaultPortraitPath, v => story.defaultPortraitPath = v),
                ("RimNovel.Editor.Character.PortraitLow", story.lowAlignmentPortraitPath, v => story.lowAlignmentPortraitPath = v),
                ("RimNovel.Editor.Character.PortraitHigh", story.highAlignmentPortraitPath, v => story.highAlignmentPortraitPath = v)
            })
            {
                Rect portraitSlot = flow.Next(PortraitRowBlockHeight);
                DrawPortraitAssetRow(0f, formView.width, portraitSlot.y, key, key, path, null, setter);
            }

            if (Event.current.type == EventType.Repaint)
                lastCharactersFormHeight = flow.CurrentY;

            Widgets.EndScrollView();
        }

        private bool DrawProfileTopStoryRow(ref VerticalFlow flow, List<NovelStoryDef> stories, NovelStoryDef story)
        {
            Rect labelSlot = flow.Next(DefaultRowHeight);
            AutoSizedWidgets.LocLabel(new Vector2(labelSlot.x, labelSlot.y), "RimNovel.Editor.Character.Story", height: labelSlot.height, tipLocKey: "RimNovel.Editor.Character.Story", isInlineLabel: true);

            Rect controlSlot = flow.Next(DefaultRowHeight);
            Rect storyDropdownRect = DrawStoryDefDropdown(new Vector2(controlSlot.x, controlSlot.y), story.defName, "RimNovel.Editor.Character.Story", d =>
            {
                story.defName = d;
                SwitchActiveStoryDefName(d);
            });

            if (stories.Count > 1 && AutoSizedWidgets.LocButton(new Vector2(storyDropdownRect.xMax + DefaultVerticalSpacing * 3f, controlSlot.y), "RimNovel.Editor.Character.DeleteProfile", out _, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Character.DeleteProfile"))
            {
                string removedDefName = story.defName;
                stories.RemoveAt(selectedStoryIndex);
                selectedStoryIndex = Mathf.Clamp(selectedStoryIndex, 0, Math.Max(0, stories.Count - 1));
                if (!removedDefName.NullOrEmpty() && activeStoryDefName == removedDefName) activeStoryDefName = string.Empty;
                EnsureActiveStoryDefName();
                GlobalNovelAuthoringStore.SaveToDisk();
                return false;
            }

            return true;
        }

        private static void DrawAlignmentAndCooldownRows(ref VerticalFlow flow, NovelStoryDef story)
        {
            const float numFieldW = 72f;
            float colGap = DefaultVerticalSpacing * 4f;

            Rect alignRow = flow.Next(DefaultRowHeight);
            Rect initLbl = AutoSizedWidgets.LocLabel(new Vector2(alignRow.x, alignRow.y), "RimNovel.Editor.Character.InitialAlignment", height: DefaultRowHeight, isInlineLabel: true);
            story.initialAlignment = DrawClampedFloatField(new Rect(initLbl.xMax + DefaultVerticalSpacing * 2f, alignRow.y, numFieldW, DefaultRowHeight), story.initialAlignment, "RimNovel.Editor.Character.InitialAlignment", -100f, 100f);

            Rect lowLbl = AutoSizedWidgets.LocLabel(new Vector2(initLbl.xMax + DefaultVerticalSpacing * 2f + numFieldW + colGap, alignRow.y), "RimNovel.Editor.Character.LowAlignmentMax", height: DefaultRowHeight, isInlineLabel: true);
            float nextLowMax = DrawClampedFloatField(new Rect(lowLbl.xMax + DefaultVerticalSpacing * 2f, alignRow.y, numFieldW, DefaultRowHeight), story.lowAlignmentMax, "RimNovel.Editor.Character.LowAlignmentMax", -100f, 100f);

            Rect highLbl = AutoSizedWidgets.LocLabel(new Vector2(lowLbl.xMax + DefaultVerticalSpacing * 2f + numFieldW + colGap, alignRow.y), "RimNovel.Editor.Character.HighAlignmentMin", height: DefaultRowHeight, isInlineLabel: true);
            float nextHighMin = DrawClampedFloatField(new Rect(highLbl.xMax + DefaultVerticalSpacing * 2f, alignRow.y, numFieldW, DefaultRowHeight), story.highAlignmentMin, "RimNovel.Editor.Character.HighAlignmentMin", -100f, 100f);

            if (!Mathf.Approximately(nextLowMax, story.lowAlignmentMax) && nextLowMax > nextHighMin) nextHighMin = nextLowMax;
            else if (!Mathf.Approximately(nextHighMin, story.highAlignmentMin) && nextHighMin < nextLowMax) nextLowMax = nextHighMin;

            story.lowAlignmentMax = nextLowMax;
            story.highAlignmentMin = nextHighMin;

            Rect cdRow = flow.Next(DefaultRowHeight);
            Rect cdLbl = AutoSizedWidgets.LocLabel(new Vector2(cdRow.x, cdRow.y), "RimNovel.Editor.Character.CasualCooldown", height: DefaultRowHeight, isInlineLabel: true);
            float cdFieldX = cdLbl.xMax + DefaultVerticalSpacing * 2f;
            if (int.TryParse(Widgets.TextField(new Rect(cdFieldX, cdRow.y, numFieldW, DefaultRowHeight), Math.Max(0, story.casualCooldownDays).ToString())?.Trim(), out int parsedCd))
                story.casualCooldownDays = Math.Max(0, parsedCd);

            AutoSizedWidgets.LocCheckbox(new Vector2(cdFieldX + numFieldW + colGap, cdRow.y), "RimNovel.Editor.Character.SyncAcrossPawns", ref story.syncAcrossPawns, height: DefaultRowHeight, tipLocKey: "RimNovel.Editor.Character.SyncAcrossPawns");
        }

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

        private static Rect DrawStoryDefDropdown(Vector2 pos, string currentDefName, string tipKey, Action<string> onSelect, bool rightAligned = false, float height = DefaultRowHeight)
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
    }
}
