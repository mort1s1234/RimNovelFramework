using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    public class Window_NovelDialogue : Window
    {
        private struct NavigationFrame
        {
            public NovelDialogueDef dialogueDef;
            public int lineIndexAtEntry;
            public int sessionHistoryCountAtEntry;
            public bool casualCooldownStateAtEntry;
            public string previousFixedNameAtEntry;
            public NovelPortraitOverrideSet previousPortraitSetAtEntry;
            public bool fixedNameOverriddenSinceEntry;
            public bool portraitSetOverriddenSinceEntry;
        }

        // TODO: Move playback timing constants to ModSettings in a future pass.
        private const float DefaultCharsPerSecond = 33f;
        private const float AutoAdvanceDelaySeconds = 1.0f;

        // --- Context & Initial Snapshots ---
        private readonly Pawn initiator;
        private readonly Pawn target;
        private readonly WorldComponent_NovelTracker tracker;
        private readonly int initialTrackerHistoryCount;
        private readonly string initialStoredFixedName;
        private readonly NovelPortraitOverrideSet initialStoredPortraitSet;

        // --- Navigation & History ---
        private readonly Stack<NavigationFrame> navigationStack = new Stack<NavigationFrame>();
        private readonly List<NovelHistoryEntry> sessionHistory = new List<NovelHistoryEntry>();
        private NovelDialogueDef activeQuestEntryNodeDef;

        // --- Active Line & Playback ---
        private readonly TypewriterVoiceController playback = new TypewriterVoiceController("RimNovel_VoicePlayer");
        private NovelDialogueDef currentDef;
        private List<NovelDialogueLine> activeLines = new List<NovelDialogueLine>();
        private int currentLineIndex;
        private float lineStartRealtime;
        private float lineCompletedRealtime;

        // --- UI & Mode Flags ---
        private bool skipModeEnabled;
        private bool autoModeEnabled;
        private bool showingOptions;
        private bool pendingCasualCooldownOnFinish;
        private bool worldStateDirty;
        private bool completedNormally;
        private bool isClosing;
        protected bool hasOverriddenFixedNameInWindow;
        protected bool hasOverriddenPortraitSetInWindow;

        // --- Scroll & Greeting Cache ---
        private Vector2 dialogueScrollPos;
        private Vector2 optionsScrollPos;
        private string cachedGreeting;
        private string lastGreetingText;

        private NovelDialogueLine CurrentLine =>
            (activeLines != null && activeLines.Count > 0)
                ? activeLines[Mathf.Clamp(currentLineIndex, 0, activeLines.Count - 1)]
                : null;

        private bool HasMoreLines =>
            activeLines != null && activeLines.Count > 0 && currentLineIndex < activeLines.Count - 1;

        public override Vector2 InitialSize => new Vector2(UI.screenWidth, UI.screenHeight);
        protected override float Margin => 0f;

        // --- Constructor & Window Lifecycle ---

        public Window_NovelDialogue(Pawn initiator, Pawn target, NovelDialogueDef startDef)
        {
            this.initiator = initiator;
            this.target = target;
            currentDef = startDef;
            tracker = Find.World?.GetComponent<WorldComponent_NovelTracker>();
            initialTrackerHistoryCount = tracker?.historyEntries.Count ?? 0;
            initialStoredFixedName = tracker?.GetOverrideFixedName(target, currentDef, fallbackToStoryFixedName: false);
            initialStoredPortraitSet = tracker?.GetOverridePortrait(target);

            if (startDef?.nodeKind is QuestEntryNode) activeQuestEntryNodeDef = startDef;

            tracker?.RefreshQuestEvaluations();
            cachedGreeting = ApplyContextPlaceholders(
                NovelGreetingResolver.PickGreeting(tracker?.FindStoryDef(target, currentDef)?.defName, tracker?.GetAlignment(target) ?? 0f, ref lastGreetingText),
                null);
            RebuildActiveLines(resetIndex: true, recordHistory: true);

            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            doCloseX = false;
            doWindowBackground = false;
            drawShadow = false;
            draggable = false;
            preventCameraMotion = true;
            HideOtherUiOnOpen();
        }

        protected override void SetInitialSizeAndPosition() =>
            windowRect = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight);

        public override void DoWindowContents(Rect inRect)
        {
            if (isClosing) return;

            NovelStoryDef story = tracker?.FindStoryDef(target, currentDef);
            if (story == null || currentDef == null || tracker == null) { BeginClose(false); return; }

            if (activeLines.Count == 0 && currentDef.lines?.Count > 0)
                RebuildActiveLines(resetIndex: true, recordHistory: false);

            float boxWidth = Mathf.Min(1320f, inRect.width * 0.80f);
            float boxHeight = Mathf.Clamp(inRect.height * 0.27f, 220f, 300f);
            Rect boxRect = new Rect(inRect.x + (inRect.width - boxWidth) * 0.5f, inRect.yMax - boxHeight - 44f, boxWidth, boxHeight);

            NovelDialogueLine line = CurrentLine;
            AlignmentTier tier = tracker.GetAlignmentTier(target);
            float alignment = tracker.GetAlignment(target);
            string speaker = ResolveSpeakerName(line);
            string fullText = ResolveLineText(line);

            if (playback.Update(fullText))
                lineCompletedRealtime = Time.realtimeSinceStartup;

            DrawPortrait(inRect, boxRect, ResolvePortrait(story, line, tier), line);
            DrawDialogueFrame(boxRect);
            DrawNameBoxAndAlignment(boxRect, speaker, alignment, tier);
            DrawTextBoxAndOptions(boxRect, fullText, playback.GetVisibleText(fullText), alignment, speaker, line);
            DrawClickToContinueIndicator(boxRect);
        }

        public override void PreClose()
        {
            isClosing = true;
            playback.Dispose();

            if (!completedNormally && tracker != null)
            {
                tracker.TrimHistoryToCount(initialTrackerHistoryCount);
                sessionHistory.Clear();
                tracker.SetOverrideFixedName(target, initialStoredFixedName);
                tracker.SetOverridePortrait(target, initialStoredPortraitSet);
                hasOverriddenFixedNameInWindow = false;
                hasOverriddenPortraitSetInWindow = false;
            }
            base.PreClose();
        }

        private void HideOtherUiOnOpen()
        {
            Find.MainTabsRoot?.EscapeCurrentTab(playSound: false);
            if (Find.WindowStack?.Windows == null) return;
            foreach (Window w in Find.WindowStack.Windows
                .Where(w => w != null && w != this && w is not EditWindow_Log
                    && w.GetType().Name.IndexOf("Letter", StringComparison.OrdinalIgnoreCase) < 0)
                .ToList())
                Find.WindowStack.TryRemove(w, doCloseSound: false);
        }

        private void BeginClose(bool finishedNormally)
        {
            completedNormally = finishedNormally;
            isClosing = true;
            playback.Stop();
            if (worldStateDirty || finishedNormally) tracker?.RefreshQuestEvaluations();
            Close(false);
        }

        // --- Visual & Layout Drawing ---

        private Texture2D ResolvePortrait(NovelStoryDef story, NovelDialogueLine line, AlignmentTier tier)
        {
            if (line?.hidePortrait == true) return null;
            string specificPath = tier switch
            {
                AlignmentTier.Low   => line?.lowAlignmentPortraitPath,
                AlignmentTier.High  => line?.highAlignmentPortraitPath,
                _                   => line?.portraitPath
            };
            return DialogueAssets.LoadTextureOrNull(specificPath)
                ?? DialogueAssets.LoadTextureOrNull(tracker?.ResolveDefaultPortraitPath(target, tier, currentDef))
                ?? line?.GetPortrait(tier)
                ?? story?.GetPortrait();
        }

        private void DrawPortrait(Rect inRect, Rect dialogueBoxRect, Texture2D activePortrait, NovelDialogueLine line)
        {
            if (line?.hidePortrait == true || activePortrait == null) return;
            Texture2D portraitTex = DialogueAssets.GetBottomFadedPortrait(activePortrait, 0.10f) ?? activePortrait;
            float height = inRect.height * 0.72f;
            float width = height * (portraitTex.height > 0f ? (float)portraitTex.width / portraitTex.height : 1f);
            Rect portraitRect = new Rect(inRect.x + (inRect.width - width) * 0.5f, dialogueBoxRect.y - height + 140f, width, height);

            if (line != null && line.portraitShakeIntensity > 0f)
            {
                float elapsed = Mathf.Max(0f, Time.realtimeSinceStartup - lineStartRealtime);
                if (line.portraitShakeDuration <= 0f || elapsed < line.portraitShakeDuration)
                {
                    float amp = line.portraitShakeIntensity * (line.portraitShakeDuration > 0f ? Mathf.Clamp01(1f - elapsed / line.portraitShakeDuration) : 1f);
                    portraitRect.x += (Mathf.PerlinNoise(elapsed * 28f, 1.37f) * 2f - 1f) * amp;
                    portraitRect.y += (Mathf.PerlinNoise(elapsed * 28f, 7.91f) * 2f - 1f) * amp;
                }
            }
            GUI.DrawTexture(portraitRect, portraitTex, ScaleMode.ScaleToFit);
        }

        private static void DrawDialogueFrame(Rect rect)
        {
            Widgets.DrawBoxSolid(new Rect(rect.x + 4f, rect.y + 4f, rect.width, rect.height), DialogueAssets.DropShadowColor);
            GUI.DrawTexture(rect, DialogueAssets.DialogueBoxGradientTex, ScaleMode.StretchToFill);
            Color prevColor = GUI.color;
            GUI.color = DialogueAssets.FrameBorderColor;
            Widgets.DrawBox(rect, thickness: 2);
            GUI.color = prevColor;
        }

        private void DrawNameBoxAndAlignment(Rect dialogueBoxRect, string speakerName, float alignment, AlignmentTier tier)
        {
            Widgets.DrawBoxSolid(new Rect(dialogueBoxRect.x, dialogueBoxRect.y, dialogueBoxRect.width, 5f), DialogueAssets.TopAccentColor);

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            bool prevWordWrap = Text.WordWrap;
            Color prevColor = GUI.color;

            string alignLabel = tracker.GetStoryAlignmentLabel(target, currentDef);
            string tierLabel = tracker.GetStoryAlignmentTierLabel(target, tier, currentDef);
            string badgeText = "RimNovel.UI_AlignmentLabeled".CanTranslate()
                ? "RimNovel.UI_AlignmentLabeled".Translate(alignLabel, alignment.ToString("F0"), tierLabel).ToString()
                : $"{alignLabel}: {alignment:F0} ({tierLabel})";

            Text.Font = GameFont.Small;
            Text.WordWrap = false;
            float alignmentWidth = AutoSizedWidgets.MeasureWidth(badgeText, isInlineLabel: true, minWidth: 100f, maxWidth: 500f, font: GameFont.Small);
            Rect alignmentRect = new Rect(dialogueBoxRect.xMax - alignmentWidth, dialogueBoxRect.y - 30f, alignmentWidth, 24f);

            Text.Font = GameFont.Medium;
            string safeSpeaker = speakerName ?? string.Empty;
            float nameBoxWidth = Mathf.Clamp(
                AutoSizedWidgets.MeasureWidth(safeSpeaker, isInlineLabel: true, maxWidth: float.MaxValue, font: GameFont.Medium) + 63f,
                250f,
                Mathf.Max(250f, alignmentRect.x - (dialogueBoxRect.x + 30f) - 15f));

            Rect plateRect = new Rect(dialogueBoxRect.x + 30f, dialogueBoxRect.y - 25f, nameBoxWidth, 45f);
            Widgets.DrawBoxSolid(new Rect(plateRect.x + 3f, plateRect.y + 3f, plateRect.width, plateRect.height), DialogueAssets.DropShadowColor);
            Widgets.DrawBoxSolid(plateRect, DialogueAssets.NameBoxBgColor);
            GUI.color = DialogueAssets.NameBoxBorderColor;
            Widgets.DrawBox(plateRect, thickness: 1);

            GUI.color = Color.white;
            Text.Anchor = TextAnchor.MiddleLeft;
            AutoSizedWidgets.LabelWithWidth(new Vector2(plateRect.x + 20f, plateRect.y + 1f), $"<b>{safeSpeaker}</b>", plateRect.width - 30f, height: plateRect.height - 2f, font: GameFont.Medium);

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleRight;
            GUI.color = DialogueAssets.GetAlignmentTierColor(tier);
            AutoSizedWidgets.LabelWithWidth(new Vector2(alignmentRect.x, alignmentRect.y), badgeText, alignmentRect.width, height: alignmentRect.height, font: GameFont.Small);

            GUI.color = prevColor;
            Text.WordWrap = prevWordWrap;
            Text.Anchor = prevAnchor;
            Text.Font = prevFont;
        }

        private void DrawTextBoxAndOptions(Rect dialogueBoxRect, string fullText, string visibleText, float alignment, string speakerName, NovelDialogueLine line)
        {
            const float innerTopPad = 30f, innerBottomPad = 14f, sidePad = 28f, footerHeight = 32f;
            float contentTop = dialogueBoxRect.y + innerTopPad;
            float contentHeight = dialogueBoxRect.height - innerTopPad - innerBottomPad;
            float usableWidth = dialogueBoxRect.width - sidePad * 2f;

            List<NovelDialogueOption> options = BuildActiveOptionsForCurrentNode();
            UpdateAutoAdvance(options.Count > 0);
            if (isClosing) return;

            Rect contentRect = new Rect(dialogueBoxRect.x + sidePad, contentTop, usableWidth, contentHeight);
            Rect mainAreaRect = new Rect(contentRect.x, contentRect.y, contentRect.width, Mathf.Max(40f, contentRect.height - footerHeight - 8f));

            if (showingOptions && options.Count > 0)
            {
                Text.Font = GameFont.Small;
                DrawScrollableOptionRows(mainAreaRect, options, alignment);
            }
            else
            {
                DrawScrollableTextbox(mainAreaRect, fullText, visibleText);

                if (Widgets.ButtonInvisible(mainAreaRect))
                {
                    if (!playback.IsCompleted)
                    {
                        playback.CompleteNow();
                        lineCompletedRealtime = Time.realtimeSinceStartup;
                        return;
                    }
                    if (HasMoreLines) { AdvanceToNextLine(); return; }
                    if (playback.IsVoicePlaying) return;
                    if (options.Count > 0)
                    {
                        showingOptions = true;
                        optionsScrollPos = Vector2.zero;
                        return;
                    }
                    if (pendingCasualCooldownOnFinish) { tracker?.RecordCasualChat(target); pendingCasualCooldownOnFinish = false; }
                    BeginClose(true);
                    return;
                }
            }
            DrawFooterControls(contentRect.x, contentRect.yMax - footerHeight, footerHeight, speakerName, line);
        }

        private void DrawScrollableTextbox(Rect scrollOutRect, string fullText, string visibleText)
        {
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;

            string layoutRef = fullText ?? string.Empty;
            float shrunkW = Mathf.Max(40f, scrollOutRect.width - 20f);
            float innerWidth = Text.CalcHeight(layoutRef, shrunkW) > scrollOutRect.height ? shrunkW : scrollOutRect.width;
            float contentHeight = Mathf.Max(scrollOutRect.height, Text.CalcHeight(layoutRef, innerWidth));

            Widgets.BeginScrollView(scrollOutRect, ref dialogueScrollPos, new Rect(0f, 0f, innerWidth, contentHeight));
            AutoSizedWidgets.LabelWithWidth(Vector2.zero, visibleText ?? string.Empty, innerWidth, height: contentHeight, font: GameFont.Medium);
            Widgets.EndScrollView();

            Text.Font = prevFont;
            Text.Anchor = prevAnchor;
        }

        private void DrawScrollableOptionRows(Rect listOutRect, List<NovelDialogueOption> options, float alignment)
        {
            const float minCardH = 42f, cardPadV = 14f, cardGap = 7f, padH = 14f, iconSize = 24f, iconGap = 12f, scrollPad = 20f;

            string GetOptionLabel(NovelDialogueOption o) =>
                o == null || o.textKey.NullOrEmpty()
                    ? "RimNovel.UI_Continue".Translate().ToString()
                    : (o.textKey.CanTranslate() ? o.textKey.Translate().ToString() : o.textKey);

            float estWidth = Mathf.Max(120f, listOutRect.width - scrollPad);
            float estTotalH = options.Sum(opt =>
            {
                float textW = Mathf.Max(40f, estWidth - padH * 2f - (opt.GetIcon() != null ? iconSize + iconGap : 0f));
                return Mathf.Max(minCardH, Text.CalcHeight(GetOptionLabel(opt), textW) + cardPadV) + cardGap;
            });

            float innerWidth = estTotalH > listOutRect.height ? listOutRect.width - scrollPad : listOutRect.width;
            Widgets.BeginScrollView(listOutRect, ref optionsScrollPos, new Rect(0f, 0f, innerWidth, Mathf.Max(estTotalH, listOutRect.height)));

            float curY = 0f;
            TextAnchor prevAnchor = Text.Anchor;
            Text.Anchor = TextAnchor.MiddleLeft;

            for (int i = 0; i < options.Count; i++)
            {
                NovelDialogueOption opt = options[i];
                bool available = IsOptionAvailable(opt, alignment);
                string label = GetOptionLabel(opt);
                Texture2D icon = opt.GetIcon();

                float textW = Mathf.Max(40f, innerWidth - padH * 2f - (icon != null ? iconSize + iconGap : 0f));
                float textH = Text.CalcHeight(label, textW);
                float cardH = Mathf.Max(minCardH, textH + cardPadV);

                Rect cardRect = new Rect(0f, curY, innerWidth, cardH);
                bool hovered = available && Mouse.IsOver(cardRect);
                (Color bgColor, Color borderColor, Color textColor) = DialogueAssets.GetOptionCardStyle(opt.action, available, hovered);
                Widgets.DrawBoxSolidWithOutline(cardRect, bgColor, borderColor, 1);

                float drawnH = Mathf.Max(22f, textH);
                GUI.color = textColor;
                AutoSizedWidgets.LabelWithWidth(new Vector2(cardRect.x + padH, cardRect.y + (cardH - drawnH) * 0.5f), label, textW, height: drawnH, font: GameFont.Small);

                if (icon != null)
                {
                    GUI.color = available ? Color.white : DialogueAssets.DisabledIconColor;
                    GUI.DrawTexture(new Rect(cardRect.xMax - padH - iconSize, cardRect.y + (cardH - iconSize) * 0.5f, iconSize, iconSize), icon, ScaleMode.ScaleToFit);
                }

                GUI.color = Color.white;
                if (available && Widgets.ButtonInvisible(cardRect)) { HandleOptionSelected(opt, label); break; }
                curY += cardH + cardGap;
            }

            Text.Anchor = prevAnchor;
            Widgets.EndScrollView();
        }

        private void DrawFooterControls(float startX, float footerY, float height, string speakerName, NovelDialogueLine line)
        {
            Text.Font = GameFont.Small;
            float curX = startX;

            string backlogLabel = "RimNovel.UI_Backlog".CanTranslate() ? "RimNovel.UI_Backlog".Translate().ToString() : "Backlog";
            Rect backlogRect = new Rect(curX, footerY, AutoSizedWidgets.MeasureWidth(backlogLabel, minWidth: 100f, font: GameFont.Small), height);
            curX = backlogRect.xMax + 10f;
            if (DialogueAssets.DrawActionButton(backlogRect, backlogLabel))
            {
                bool useStoryName = line != null && !line.fixedName.NullOrEmpty();
                Find.WindowStack.Add(new Window_NovelBacklog(
                    tracker.GetHistoryEntries(target),
                    target,
                    useStoryName ? tracker.GetStoryTargetDisplayName(target, currentDef) : speakerName));
            }

            string skipLabel = "RimNovel.UI_Skip".CanTranslate() ? "RimNovel.UI_Skip".Translate().ToString() : "Skip";
            Rect skipRect = new Rect(curX, footerY, AutoSizedWidgets.MeasureWidth(skipLabel, minWidth: 100f, font: GameFont.Small), height);
            curX = skipRect.xMax + 10f;
            if (DialogueAssets.DrawActionButton(skipRect, skipLabel, skipModeEnabled))
            {
                skipModeEnabled = !skipModeEnabled;
                if (skipModeEnabled && !playback.IsCompleted)
                {
                    playback.CompleteNow();
                    lineCompletedRealtime = Time.realtimeSinceStartup;
                }
            }

            string autoLabel = "RimNovel.UI_Auto".CanTranslate() ? "RimNovel.UI_Auto".Translate().ToString() : "Auto";
            Rect autoRect = new Rect(curX, footerY, AutoSizedWidgets.MeasureWidth(autoLabel, minWidth: 100f, font: GameFont.Small), height);
            curX = autoRect.xMax + 10f;
            if (DialogueAssets.DrawActionButton(autoRect, autoLabel, autoModeEnabled))
            {
                autoModeEnabled = !autoModeEnabled;
                if (autoModeEnabled && playback.IsCompleted && !playback.IsVoicePlaying)
                    lineCompletedRealtime = Time.realtimeSinceStartup;
            }

            string closeLabel = "CloseButton".Translate().ToString();
            Rect closeRect = new Rect(curX, footerY, AutoSizedWidgets.MeasureWidth(closeLabel, minWidth: 100f, font: GameFont.Small), height);
            if (DialogueAssets.DrawActionButton(closeRect, closeLabel))
                BeginClose(false);
        }

        private void DrawClickToContinueIndicator(Rect dialogueBoxRect)
        {
            if (!playback.IsCompleted || isClosing || showingOptions) return;
            if (!HasMoreLines && playback.IsVoicePlaying) return;

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;

            Text.Font = GameFont.Medium;
            float size = Mathf.Max(Text.LineHeight, AutoSizedWidgets.MeasureWidth("▾", isInlineLabel: true, maxWidth: float.MaxValue, font: GameFont.Medium));
            Rect indicatorRect = new Rect(
                dialogueBoxRect.xMax - size - 22f,
                dialogueBoxRect.yMax - size - 14f + Mathf.Sin(Time.realtimeSinceStartup * 6.5f) * 3.5f,
                size,
                size);

            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = new Color(0.85f, 0.95f, 1f, 0.95f);
            AutoSizedWidgets.LabelWithWidth(new Vector2(indicatorRect.x, indicatorRect.y), "▾", indicatorRect.width, height: indicatorRect.height, font: GameFont.Medium);

            GUI.color = prevColor;
            Text.Anchor = prevAnchor;
            Text.Font = prevFont;
        }

        // --- Line Progression & Auto-Advance ---

        private void RebuildActiveLines(bool resetIndex, bool recordHistory)
        {
            activeLines = currentDef?.GetMatchingLines(tracker?.GetAlignment(target) ?? 0f, tracker?.GetAlignmentTier(target) ?? AlignmentTier.Mid) ?? new List<NovelDialogueLine>();
            currentLineIndex = (resetIndex || activeLines.Count == 0) ? 0 : Mathf.Min(currentLineIndex, activeLines.Count - 1);
            ActivateCurrentLineState(recordHistory);
        }

        private void ActivateCurrentLineState(bool recordHistory)
        {
            showingOptions = false;
            ApplyCurrentLineGlobalOverrides();
            NovelDialogueLine line = CurrentLine;
            string fullText = ResolveLineText(line);

            float now = Time.realtimeSinceStartup;
            lineStartRealtime = now;
            playback.Begin(fullText, line?.voiceClipPath, DefaultCharsPerSecond);
            if (skipModeEnabled) playback.CompleteNow();
            lineCompletedRealtime = playback.IsCompleted ? now : 0f;

            if (recordHistory) RecordCurrentLineHistory(line);
        }

        private void AdvanceToNextLine()
        {
            if (!HasMoreLines) return;
            currentLineIndex++;
            dialogueScrollPos = Vector2.zero;
            ActivateCurrentLineState(recordHistory: true);
        }

        private void UpdateAutoAdvance(bool hasOptions)
        {
            if (!playback.IsCompleted || !autoModeEnabled || playback.IsVoicePlaying) return;
            if (Time.realtimeSinceStartup - lineCompletedRealtime < AutoAdvanceDelaySeconds) return;

            if (HasMoreLines) AdvanceToNextLine();
            else if (!showingOptions && hasOptions) { showingOptions = true; optionsScrollPos = Vector2.zero; }
        }

        // --- Navigation, Options & Side Effects ---

        private List<NovelDialogueOption> BuildActiveOptionsForCurrentNode()
        {
            var list = currentDef?.options?.Where(o => o != null).ToList() ?? new List<NovelDialogueOption>();
            if (currentDef?.nodeKind is RootHub && tracker != null)
            {
                var existingTargets = new HashSet<string>(
                    list.Select(o => o.action as GoToNodeAction)
                        .Where(a => a != null && !a.nextDialogueDefName.NullOrEmpty())
                        .Select(a => a.nextDialogueDefName));

                var questOptions = tracker.GetUnlockedQuestEntriesForPawn(target)
                    .Where(d => d?.nodeKind is QuestEntryNode && !d.defName.NullOrEmpty() && existingTargets.Add(d.defName))
                    .Select(d => ((QuestEntryNode)d.nodeKind).BuildRootHubOption(d))
                    .ToList();

                if (questOptions.Count > 0) list.InsertRange(0, questOptions);
            }
            return list;
        }

        private bool IsOptionAvailable(NovelDialogueOption opt, float alignment) =>
            opt.alignmentRange.Includes(alignment)
            && (opt.requiredDialogueFlag.NullOrEmpty() || tracker.HasDialogueFlag(target, opt.requiredDialogueFlag))
            && (opt.forbiddenDialogueFlag.NullOrEmpty() || !tracker.HasDialogueFlag(target, opt.forbiddenDialogueFlag));

        private void ResetViewAndPlayback()
        {
            playback.Stop();
            dialogueScrollPos = Vector2.zero;
            optionsScrollPos = Vector2.zero;
        }

        private void ApplyNodeState(NovelDialogueDef def, bool resetLinesIndex, bool recordHistory, int? restoreLineIndex = null, bool activateRestoredLine = false)
        {
            currentDef = def;
            dialogueScrollPos = Vector2.zero;
            optionsScrollPos = Vector2.zero;
            cachedGreeting = ApplyContextPlaceholders(
                NovelGreetingResolver.PickGreeting(tracker?.FindStoryDef(target, currentDef)?.defName, tracker?.GetAlignment(target) ?? 0f, ref lastGreetingText),
                null);
            RebuildActiveLines(resetIndex: resetLinesIndex, recordHistory: recordHistory);
            if (restoreLineIndex.HasValue)
            {
                currentLineIndex = Mathf.Clamp(restoreLineIndex.Value, 0, Mathf.Max(0, activeLines.Count - 1));
                if (activateRestoredLine) ActivateCurrentLineState(recordHistory: true);
            }
        }

        private void NavigateTo(NovelDialogueDef nextDef, int? snapshotCount = null)
        {
            if (nextDef == null) return;
            playback.Stop();
            if (nextDef.nodeKind is QuestEntryNode) activeQuestEntryNodeDef = nextDef;

            if (currentDef != null)
            {
                navigationStack.Push(new NavigationFrame
                {
                    dialogueDef = currentDef,
                    lineIndexAtEntry = currentLineIndex,
                    sessionHistoryCountAtEntry = snapshotCount ?? sessionHistory.Count,
                    casualCooldownStateAtEntry = pendingCasualCooldownOnFinish,
                    previousFixedNameAtEntry = tracker?.GetOverrideFixedName(target, currentDef, fallbackToStoryFixedName: false),
                    previousPortraitSetAtEntry = tracker?.GetOverridePortrait(target)
                });
            }

            ApplyNodeState(nextDef, resetLinesIndex: true, recordHistory: true);
        }

        private void HandleOptionSelected(NovelDialogueOption opt, string optionLabel)
        {
            ResetViewAndPlayback();

            if (opt.action is BackAction) { HandleBackOptionSelected(); return; }

            NovelStoryDef story = tracker?.FindStoryDef(target, currentDef);
            if (story == null) return;

            int historyIndexBeforeChoice = sessionHistory.Count;
            NovelHistoryEntry choiceEntry = tracker.RecordChoiceEntry(target, initiator?.LabelShort, optionLabel);
            if (choiceEntry != null) sessionHistory.Add(choiceEntry);

            if (opt.action is StartTopicAction startTopicAction)
            {
                if (!tracker.CanCasualChatToday(target))
                {
                    Messages.Message("RimNovel.Msg_CasualCooldownActive".Translate(), MessageTypeDefOf.RejectInput, false);
                    RestoreSessionHistoryTo(historyIndexBeforeChoice);
                    return;
                }

                string topicName = TopicCategoryHelper.Normalize(startTopicAction.topicCategory);
                NovelDialogueDef topicDialogue = tracker.GetRandomCasualDialogue(target, topicName) ?? tracker.GetRandomCasualDialogue(target, null);
                if (topicDialogue != null)
                {
                    ApplySideEffects(opt);
                    pendingCasualCooldownOnFinish = true;
                    NavigateTo(topicDialogue, historyIndexBeforeChoice);
                    return;
                }

                Log.Error($"[RimNovelFramework] StartTopicAction found no CasualEntry for story '{story.defName}' and category '{topicName}'.");
                RestoreSessionHistoryTo(historyIndexBeforeChoice);
                return;
            }

            ApplySideEffects(opt);

            if (opt.action is GoToNodeAction goToNodeAction && !goToNodeAction.nextDialogueDefName.NullOrEmpty())
            {
                NovelDialogueDef nextDef = tracker.EditorStore?.GetCompiledDialogueDef(goToNodeAction.nextDialogueDefName);
                if (nextDef != null) { NavigateTo(nextDef, historyIndexBeforeChoice); return; }
            }

            if (pendingCasualCooldownOnFinish || opt.consumeCasualCooldown) tracker.RecordCasualChat(target);
            pendingCasualCooldownOnFinish = false;
            BeginClose(true);
        }

        private void HandleBackOptionSelected()
        {
            ResetViewAndPlayback();

            if (navigationStack.Count == 0) { BeginClose(true); return; }

            NavigationFrame prevFrame = navigationStack.Pop();
            RestoreSessionHistoryTo(Mathf.Max(0, prevFrame.sessionHistoryCountAtEntry - 1));
            pendingCasualCooldownOnFinish = prevFrame.casualCooldownStateAtEntry;

            if (prevFrame.fixedNameOverriddenSinceEntry) tracker?.SetOverrideFixedName(target, prevFrame.previousFixedNameAtEntry);
            if (prevFrame.portraitSetOverriddenSinceEntry) tracker?.SetOverridePortrait(target, prevFrame.previousPortraitSetAtEntry);

            ApplyNodeState(
                prevFrame.dialogueDef,
                resetLinesIndex: false,
                recordHistory: false,
                restoreLineIndex: prevFrame.lineIndexAtEntry,
                activateRestoredLine: true);
        }

        private void ApplyCurrentLineGlobalOverrides()
        {
            NovelDialogueLine line = CurrentLine;
            if (line == null || tracker == null) return;

            bool nameOverridden = line.overrideFixedName && !line.fixedName.NullOrEmpty();
            if (nameOverridden)
            {
                tracker.SetOverrideFixedName(target, line.fixedName);
                hasOverriddenFixedNameInWindow = true;
                worldStateDirty = true;
            }

            bool portraitOverridden = line.overridePortraitPath
                && (!line.portraitPath.NullOrEmpty() || !line.lowAlignmentPortraitPath.NullOrEmpty() || !line.highAlignmentPortraitPath.NullOrEmpty());
            if (portraitOverridden)
            {
                NovelPortraitOverrideSet nextSet = tracker.GetOverridePortrait(target) ?? new NovelPortraitOverrideSet();
                if (!line.portraitPath.NullOrEmpty()) nextSet.defaultPortraitPath = line.portraitPath;
                if (!line.lowAlignmentPortraitPath.NullOrEmpty()) nextSet.lowAlignmentPortraitPath = line.lowAlignmentPortraitPath;
                if (!line.highAlignmentPortraitPath.NullOrEmpty()) nextSet.highAlignmentPortraitPath = line.highAlignmentPortraitPath;
                tracker.SetOverridePortrait(target, nextSet);
                hasOverriddenPortraitSetInWindow = true;
                worldStateDirty = true;
            }

            if ((nameOverridden || portraitOverridden) && navigationStack.Count > 0)
            {
                NavigationFrame top = navigationStack.Pop();
                if (nameOverridden) top.fixedNameOverriddenSinceEntry = true;
                if (portraitOverridden) top.portraitSetOverriddenSinceEntry = true;
                navigationStack.Push(top);
            }
        }

        private void ApplySideEffects(NovelDialogueOption opt)
        {
            string speakerName = tracker.GetStoryTargetDisplayName(target, currentDef);

            bool flagChanged = (!opt.setDialogueFlag.NullOrEmpty() && tracker.SetDialogueFlag(target, opt.setDialogueFlag, enabled: true))
                | (!opt.clearDialogueFlag.NullOrEmpty() && tracker.SetDialogueFlag(target, opt.clearDialogueFlag, enabled: false));

            if (flagChanged)
            {
                worldStateDirty = true;
                string msg = "RimNovel.Msg_ChoiceRemembered".CanTranslate()
                    ? "RimNovel.Msg_ChoiceRemembered".Translate(speakerName).ToString()
                    : $"{speakerName} remembered your choice.";
                Messages.Message(msg, target, MessageTypeDefOf.NeutralEvent, false);
            }

            if (opt.alignmentChange != 0f)
            {
                tracker.ModifyAlignment(target, opt.alignmentChange);
                worldStateDirty = true;
                Messages.Message(
                    "RimNovel.Msg_AlignmentChanged".Translate(
                        speakerName,
                        opt.alignmentChange > 0f ? $"+{opt.alignmentChange:0}" : $"{opt.alignmentChange:0}",
                        tracker.GetAlignment(target).ToString("F0")),
                    target,
                    opt.alignmentChange > 0f ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NeutralEvent,
                    false);
            }

            if (opt.incidentDefName != null) { TryFireIncident(opt.incidentDefName); worldStateDirty = true; }
            if (opt.questScriptDefName != null) { TryGenerateQuest(opt.questScriptDefName); worldStateDirty = true; }
        }

        private bool TryResolveIncidentTarget(string actionDescription, string defName, out IIncidentTarget incidentTarget)
        {
            incidentTarget = target?.MapHeld ?? initiator?.MapHeld ?? Find.CurrentMap ?? (IIncidentTarget)Find.World;
            if (incidentTarget != null) return true;
            Log.Error($"[RimNovelFramework] No valid IIncidentTarget found {actionDescription} '{defName}'.");
            return false;
        }

        private void TryFireIncident(IncidentDef incidentDef)
        {
            if (incidentDef == null) { Log.Error("[RimNovelFramework] IncidentDef is null."); return; }
            if (!TryResolveIncidentTarget("to fire incident", incidentDef.defName, out IIncidentTarget incidentTarget)) return;

            if (!incidentDef.Worker.TryExecute(StorytellerUtility.DefaultParmsNow(incidentDef.category, incidentTarget)))
                Log.Warning($"[RimNovelFramework] Incident '{incidentDef.defName}' TryExecute returned false.");
        }

        private void TryGenerateQuest(QuestScriptDef questScriptDef)
        {
            if (questScriptDef == null) { Log.Error("[RimNovelFramework] QuestScriptDef is null."); return; }

            NovelDialogueDef ownerEntry = activeQuestEntryNodeDef ?? (currentDef?.nodeKind is QuestEntryNode ? currentDef : null);
            if (ownerEntry != null) tracker?.TrackNodeQuest(target, ownerEntry.defName, questScriptDef.defName);

            if (Find.QuestManager == null) { Log.Error($"[RimNovelFramework] QuestManager unavailable when generating quest '{questScriptDef.defName}'."); return; }
            if (!TryResolveIncidentTarget("when generating quest", questScriptDef.defName, out IIncidentTarget incidentTarget)) return;

            Slate slate = new Slate();
            slate.Set("points", StorytellerUtility.DefaultThreatPointsNow(incidentTarget));
            if (target != null) slate.Set("asker", target);

            if (!questScriptDef.CanRun(slate, incidentTarget)) { Log.Warning($"[RimNovelFramework] QuestScriptDef '{questScriptDef.defName}' CanRun returned false."); return; }

            Quest quest = QuestUtility.GenerateQuestAndMakeAvailable(questScriptDef, slate);
            if (quest == null) { Log.Warning($"[RimNovelFramework] Failed to generate Quest for '{questScriptDef.defName}'."); return; }

            if (ownerEntry != null) tracker?.SetQuestEntryState(target, ownerEntry.defName, QuestEntryState.Ongoing);
            if (questScriptDef.sendAvailableLetter) QuestUtility.SendLetterQuestAvailable(quest);
        }

        // --- Session History ---

        private void RecordCurrentLineHistory(NovelDialogueLine line)
        {
            if (currentDef == null || tracker == null) return;
            NovelHistoryEntry recorded = tracker.RecordHistoryEntry(target, ResolveSpeakerName(line), ResolveLineText(line));
            if (recorded != null) sessionHistory.Add(recorded);
        }

        private void RestoreSessionHistoryTo(int targetCount)
        {
            targetCount = Mathf.Max(0, targetCount);
            if (targetCount >= sessionHistory.Count) return;

            var removedEntries = new List<NovelHistoryEntry>();
            for (int i = sessionHistory.Count - 1; i >= targetCount; i--)
            {
                removedEntries.Add(sessionHistory[i]);
                sessionHistory.RemoveAt(i);
            }
            tracker?.RemoveHistoryEntries(removedEntries);
        }

        // --- Text Formatting & Placeholders ---

        private string ResolveSpeakerName(NovelDialogueLine line) =>
            line != null && !line.fixedName.NullOrEmpty() ? line.fixedName
            : tracker != null ? tracker.GetStoryTargetDisplayName(target, currentDef)
            : !target?.LabelShort.NullOrEmpty() == true ? target.LabelShort
            : "RimNovel.UI_DefaultTarget".Translate().ToString();

        private string ResolveLineText(NovelDialogueLine line)
        {
            if (line == null) return string.Empty;
            cachedGreeting ??= ApplyContextPlaceholders(
                NovelGreetingResolver.PickGreeting(tracker?.FindStoryDef(target, currentDef)?.defName, tracker?.GetAlignment(target) ?? 0f, ref lastGreetingText),
                null);
            string raw = line.textKey.NullOrEmpty() ? string.Empty : line.textKey.Translate().ToString();
            return ApplyContextPlaceholders(raw.Replace("{GREETING}", cachedGreeting ?? string.Empty), line);
        }

        private string ApplyContextPlaceholders(string text, NovelDialogueLine line = null)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            Map map = target?.MapHeld ?? target?.Map ?? Find.CurrentMap;
            IntVec3 cell = (target != null && target.Spawned && target.Map == map) ? target.Position : (map?.Center ?? IntVec3.Zero);

            return text
                .Replace("{PAWN}", initiator?.LabelShort ?? "RimNovel.UI_DefaultInitiator".Translate().ToString())
                .Replace("{TARGET}", ResolveSpeakerName(line))
                .Replace("{Settlement_Weather}", map?.weatherManager?.curWeather?.LabelCap.ToString() ?? "None")
                .Replace("{Settlement_Tmp}", (map != null ? GenTemperature.GetTemperatureForCell(cell, map) : 0f).ToString("0.#"))
                .Replace("{Settlement_Steel}", (map?.resourceCounter?.GetCount(ThingDefOf.Steel) ?? 0).ToString())
                .Replace("{Settlement_Foods}", (map?.resourceCounter?.TotalHumanEdibleNutrition ?? 0f).ToString("0.#"));
        }
    }
}
