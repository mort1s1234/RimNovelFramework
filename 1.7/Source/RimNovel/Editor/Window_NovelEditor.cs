using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    public enum NovelEditorTab { StoryWeb, Dialogues, Characters, Reactions }

    // --- Main Editor Window ---
    public partial class Window_NovelEditor : Window
    {
        internal static readonly Color PanelBgColor = new Color(0.09f, 0.11f, 0.14f, 0.9f);
        internal static readonly Color PanelBorderColor = new Color(0.22f, 0.28f, 0.35f);
        internal static readonly Color CardBgColor = new Color(0.12f, 0.15f, 0.19f, 0.9f);
        internal static readonly Color CardBorderColor = new Color(0.26f, 0.33f, 0.41f, 1f);
        internal static readonly Color SelectedListItemBgColor = new Color(0.18f, 0.30f, 0.42f, 0.85f);
        internal static readonly Color SubRowBgColor = new Color(0.12f, 0.15f, 0.19f, 0.85f);
        internal static readonly Color DarkNestedRowBgColor = new Color(0.08f, 0.10f, 0.13f, 0.85f);
        internal static readonly Color DragHandleBgColor = new Color(0.18f, 0.22f, 0.28f, 0.95f);
        internal static readonly Color DragHandleBorderColor = new Color(0.35f, 0.43f, 0.52f);
        internal static readonly Color DragCardBgColor = new Color(0.16f, 0.24f, 0.34f, 0.65f);
        internal static readonly Color DragCardBorderColor = new Color(0.45f, 0.72f, 0.98f, 0.95f);
        internal static readonly Color DragInsertLineColor = new Color(0.45f, 0.80f, 1f, 0.95f);
        internal static readonly Color DragGhostBgColor = new Color(0.20f, 0.34f, 0.48f, 0.92f);
        internal static readonly Color DragGhostBorderColor = new Color(0.60f, 0.85f, 1f, 1f);
        internal static readonly Color InvalidFieldBorderColor = new Color(0.90f, 0.25f, 0.25f, 0.95f);

        internal const float UniformFieldHeight = 26f;
        internal const float UniformControlHeight = 28f;
        internal const float UniformRowStride = 34f;
        internal const float UniformFieldSpacing = 8f;
        internal const float UniformSectionGap = 6f;
        internal const float UniformCardRowGap = 4f;
        internal const float LabeledFieldLabelHeight = 20f;
        internal const float PortraitImportFieldOffsetY = 20f;
        internal const float PortraitRowBlockHeight = 54f;
        internal const float PortraitThumbSize = 48f;
        internal const float LabeledFieldBlockHeight = LabeledFieldLabelHeight + UniformFieldHeight;
        internal const float PortraitImportBlockHeight = PortraitImportFieldOffsetY + UniformFieldHeight;

        private static readonly string[] AudioExtensions = [".ogg", ".wav", ".mp3", ".aiff", ".aif"];
        private static readonly (NovelEditorTab Tab, string Key)[] EditorTabs =
        [
            (NovelEditorTab.StoryWeb, "RimNovel.Editor.Tab.Web"),
            (NovelEditorTab.Dialogues, "RimNovel.Editor.Tab.Dialogues"),
            (NovelEditorTab.Characters, "RimNovel.Editor.Tab.Characters"),
            (NovelEditorTab.Reactions, "RimNovel.Editor.Tab.Reactions")
        ];

        private readonly WorldComponent_NovelTracker tracker;

        private NovelEditorTab activeTab = NovelEditorTab.StoryWeb;
        private string activeStoryDefName = string.Empty;

        private int selectedStoryIndex;
        private int selectedNodeIndex;
        private int selectedRuleIndex;

        private NovelNodeKind? dialogueNodeKindFilter;
        private string dialogueSearchQuery = string.Empty;

        private string prereqSucceedQuestBuf = string.Empty;
        private string prereqFailQuestBuf = string.Empty;
        private string blockQuestBuf = string.Empty;

        private Vector2 leftListScroll;
        private Vector2 rightFormScroll;

        private GameObject previewAudioObject;
        private AudioSource previewAudioSource;
        private string previewPlayingPath;
        private AudioClip cachedPreviewClip;
        private string cachedPreviewKey;

        public override Vector2 InitialSize => new Vector2(1260f, 780f);

        public Window_NovelEditor()
        {
            tracker = Find.World?.GetComponent<WorldComponent_NovelTracker>();
            GlobalNovelAuthoringStore.LoadFromDisk();
            GlobalNovelAuthoringStore.SeedDefaultsIfEmpty();
            EnsureActiveStoryDefName();
            ConfigureModalWindow(this);
            closeOnClickedOutside = false;
        }

        public override void PreClose()
        {
            DestroyPreviewAudio();
            base.PreClose();
        }

        public override void DoWindowContents(Rect inRect)
        {
            GlobalNovelAuthoringStore.SeedDefaultsIfEmpty();
            EnsureActiveStoryDefName();
            DrawTopBar(new Rect(inRect.x, inRect.y, inRect.width, 34f));

            Rect bodyRect = new Rect(inRect.x, inRect.y + 42f, inRect.width, inRect.height - 44f);
            switch (activeTab)
            {
                case NovelEditorTab.StoryWeb: DrawStoryWebTab(bodyRect); break;
                case NovelEditorTab.Dialogues: DrawDialoguesTab(bodyRect); break;
                case NovelEditorTab.Characters: DrawCharactersTab(bodyRect); break;
                case NovelEditorTab.Reactions: DrawReactionsTab(bodyRect); break;
            }
        }

        private void DrawTopBar(Rect rect)
        {
            const float tabBarHeight = 32f;
            float baseLineY = rect.y + tabBarHeight;
            Widgets.DrawLineHorizontal(rect.x, baseLineY - 1f, rect.width);

            float minTabWidth = AutoSizedWidgets.MeasureMaxLocWidth(EditorTabs.Select(t => t.Key), font: GameFont.Small);
            float curX = rect.x;
            TextAnchor prevAnchor = Text.Anchor;
            GameFont prevFont = Text.Font;
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Small;

            foreach (var (tab, key) in EditorTabs)
            {
                bool isSel = activeTab == tab;
                Rect tabRect = isSel
                    ? new Rect(curX, rect.y - 2f, minTabWidth, tabBarHeight + 2f)
                    : new Rect(curX, rect.y + 2f, minTabWidth, tabBarHeight - 2f);

                Color fillColor = isSel
                    ? new Color(0.15f, 0.20f, 0.25f, 1f)
                    : Mouse.IsOver(tabRect) ? new Color(0.15f, 0.15f, 0.20f, 0.9f) : new Color(0.10f, 0.10f, 0.15f, 0.75f);
                Color borderColor = isSel
                    ? new Color(0.45f, 0.55f, 0.70f, 1f)
                    : new Color(0.25f, 0.30f, 0.35f, 0.85f);

                Widgets.DrawBoxSolidWithOutline(tabRect, fillColor, borderColor, 1);
                if (isSel) Widgets.DrawBoxSolid(new Rect(tabRect.x + 1f, baseLineY - 2f, tabRect.width - 2f, 3f), fillColor);

                Widgets.Label(tabRect, key.Translate());
                ApplyOptionalTip(tabRect, key);
                if (Widgets.ButtonInvisible(tabRect)) activeTab = tab;
                curX += minTabWidth + 2f;
            }

            Text.Font = prevFont;
            Text.Anchor = prevAnchor;
            DrawShellActions(rect.xMax, rect.y + 2f);
        }

        private void DrawShellActions(float rightX, float actionY)
        {
            float minShellWidth = AutoSizedWidgets.MeasureMaxLocWidth(["RimNovel.Editor.Shell.ExportXml", "RimNovel.Editor.Shell.SaveAndSync", "RimNovel.Editor.Shell.ImportXml"]);

            if (AutoSizedWidgets.LocButtonRight(rightX, actionY, "RimNovel.Editor.Shell.ExportXml", out Rect exportRect, height: UniformControlHeight, tipLocKey: "RimNovel.Editor.Shell.ExportXml", minWidth: minShellWidth) && !activeStoryDefName.NullOrEmpty())
            {
                string exportedPath = GlobalNovelAuthoringStore.ExportStoryPackageToXml(activeStoryDefName, includeGreetingDefs: true);
                GlobalNovelAuthoringStore.SaveToDisk();
                Messages.Message($"Exported {GlobalNovelAuthoringStore.GetNodesForStory(activeStoryDefName).Count} node(s) for '{activeStoryDefName}' to:\n{exportedPath}", MessageTypeDefOf.TaskCompletion, false);
            }

            if (AutoSizedWidgets.LocButtonRight(exportRect.x - 6f, actionY, "RimNovel.Editor.Shell.SaveAndSync", out Rect saveRect, height: UniformControlHeight, tipLocKey: "RimNovel.Editor.Shell.SaveAndSync", minWidth: minShellWidth))
            {
                GlobalNovelAuthoringStore.SaveToDisk();
                string msgKey = tracker?.EditorStore != null ? "RimNovel.Editor.Shell.SavedAndSyncedMessage" : "RimNovel.Editor.Shell.SavedGlobalMessage";
                tracker?.EditorStore?.ApplyTargetsToWorldPawns(tracker);
                Messages.Message(msgKey.Translate(), MessageTypeDefOf.PositiveEvent, false);
            }

            if (AutoSizedWidgets.LocButtonRight(saveRect.x - 6f, actionY, "RimNovel.Editor.Shell.ImportXml", out _, height: UniformControlHeight, tipLocKey: "RimNovel.Editor.Shell.ImportXml", minWidth: minShellWidth))
            {
                int beforeNodes = GlobalNovelAuthoringStore.Nodes.Count;
                int beforeStories = GlobalNovelAuthoringStore.StoryDefs.Count;

                (tracker?.EditorStore ?? new NovelEditorRuntimeStore()).ImportExistingDefsIntoEditor(filterStoryDefName: null, overwriteExisting: true);
                GlobalNovelAuthoringStore.EnsureStoryDefsForAllNodes();
                GlobalNovelAuthoringStore.SaveToDisk();

                if (activeStoryDefName.NullOrEmpty())
                {
                    string firstStory = GlobalNovelAuthoringStore.GetAllStoryDefNames().FirstOrDefault();
                    if (!firstStory.NullOrEmpty()) SwitchActiveStoryDefName(firstStory);
                }

                EnsureActiveStoryDefName();
                foreach (string storyId in GlobalNovelAuthoringStore.GetAllStoryDefNames())
                    StoryWebUtility.ApplyFlowLayout(storyId);

                Messages.Message($"{ "RimNovel.Editor.Shell.ImportedDefsMessage".Translate() } (+{Math.Max(0, GlobalNovelAuthoringStore.StoryDefs.Count - beforeStories)} Stories, +{Math.Max(0, GlobalNovelAuthoringStore.Nodes.Count - beforeNodes)} Nodes)", MessageTypeDefOf.NeutralEvent, false);
            }
        }

        private void EnsureActiveStoryDefName()
        {
            GlobalNovelAuthoringStore.SeedDefaultsIfEmpty();
            GlobalNovelAuthoringStore.EnsureStoryDefsForAllNodes();

            List<string> allStoryDefs = GlobalNovelAuthoringStore.GetAllStoryDefNames();
            if (activeStoryDefName.NullOrEmpty() || !allStoryDefs.Contains(activeStoryDefName))
            {
                activeStoryDefName = allStoryDefs.FirstOrDefault() ?? string.Empty;
                if (!activeStoryDefName.NullOrEmpty()) GlobalNovelAuthoringStore.GetOrCreateStoryDef(activeStoryDefName);
                draggingNodeGlobalIndex = -1;
                linkingFromNodeGlobalIndex = -1;
                selectedNodeIndex = 0;
            }
        }

        private void SwitchActiveStoryDefName(string storyDefName)
        {
            if (storyDefName.NullOrEmpty()) return;
            GlobalNovelAuthoringStore.GetOrCreateStoryDef(storyDefName);
            activeStoryDefName = storyDefName;
            selectedNodeIndex = 0;
            dialogueNodeKindFilter = null;
            dialogueSearchQuery = string.Empty;
            draggingNodeGlobalIndex = -1;
            linkingFromNodeGlobalIndex = -1;

            int foundStoryIdx = GlobalNovelAuthoringStore.StoryDefs.FindIndex(s => s?.defName == storyDefName);
            if (foundStoryIdx >= 0) selectedStoryIndex = foundStoryIdx;
        }

        private List<NovelEditorNode> GetActiveStoryNodes()
        {
            EnsureActiveStoryDefName();
            return activeStoryDefName.NullOrEmpty()
                ? []
                : GlobalNovelAuthoringStore.Nodes.Where(n => n?.dialogue?.storyDefName == activeStoryDefName).ToList();
        }

        // --- Layout & List Helpers ---

        internal struct VerticalFlow
        {
            public float X { get; }
            public float Width { get; }
            public float CurrentY { get; set; }
            public float DefaultSpacing { get; }

            public VerticalFlow(float x, float width, float startY = 0f, float defaultSpacing = 6f)
            {
                X = x;
                Width = width;
                CurrentY = startY;
                DefaultSpacing = defaultSpacing;
            }

            public Rect Next(float height, float? spacingAfter = null)
            {
                float safeHeight = Mathf.Max(0f, height);
                var rect = new Rect(X, CurrentY, Width, safeHeight);
                CurrentY += safeHeight + Mathf.Max(0f, spacingAfter ?? DefaultSpacing);
                return rect;
            }

            public void Space(float height) { if (height > 0f) CurrentY += height; }

            public void LabeledTextField(string labelKey, string tipKey, ref string value, float fieldHeight = UniformFieldHeight, float? spacingAfter = null)
            {
                Rect labelSlot = Next(LabeledFieldLabelHeight, 0f);
                AutoSizedWidgets.LocLabel(new Vector2(labelSlot.x, labelSlot.y), labelKey, height: labelSlot.height, tipLocKey: tipKey, maxWidth: labelSlot.width);
                Rect fieldRect = Next(fieldHeight, spacingAfter ?? UniformFieldSpacing);
                value = Widgets.TextField(fieldRect, value ?? string.Empty);
                if (!tipKey.NullOrEmpty()) TooltipHandler.TipRegion(fieldRect, tipKey.Translate());
            }
        }

        internal sealed class ListBodyLayout
        {
            public float InputRowStride { get; init; } = CharacterInputRowHeight;
            public float ItemRowStride { get; init; } = CharacterListItemHeight;
            public float ItemRowHeight { get; init; } = UniformFieldHeight;
            public float RemoveButtonHeight { get; init; } = 24f;
            public Color? RowBgColor { get; init; }
            public float TrailingSpace { get; init; } = 4f;
            public float InputRightGap { get; init; } = 6f;
            public float ItemTextOffsetY { get; init; } = 3f;
            public float ItemTextHeight { get; init; } = 20f;
        }

        internal static readonly ListBodyLayout DialogueQuestListBodyLayout = new()
        {
            InputRowStride = DialogueRowStride,
            ItemRowStride = DialogueRowStride,
            ItemRowHeight = UniformFieldHeight,
            RemoveButtonHeight = UniformFieldHeight - 2f,
            RowBgColor = DarkNestedRowBgColor,
            TrailingSpace = 0f
        };

        internal static readonly ListBodyLayout CharacterListBodyLayout = new()
        {
            InputRowStride = CharacterInputRowHeight,
            ItemRowStride = CharacterListItemHeight,
            ItemRowHeight = UniformFieldHeight,
            RemoveButtonHeight = 24f,
            RowBgColor = SubRowBgColor,
            TrailingSpace = 4f
        };

        internal static readonly ListBodyLayout ReactionTriggerListBodyLayout = new()
        {
            InputRowStride = 32f,
            ItemRowStride = 30f,
            ItemRowHeight = UniformFieldHeight,
            RemoveButtonHeight = 24f,
            RowBgColor = SubRowBgColor,
            TrailingSpace = UniformFieldSpacing
        };

        internal static float MeasureStackHeight(IEnumerable<float> itemHeights, float spacing = 0f, float extraHeight = 0f)
        {
            float total = Mathf.Max(0f, extraHeight);
            if (itemHeights == null) return total;
            int count = 0;
            foreach (float h in itemHeights)
            {
                if (h <= 0f) continue;
                if (count++ > 0) total += Mathf.Max(0f, spacing);
                total += h;
            }
            return Mathf.Max(0f, total);
        }

        internal static float MeasureListHeight(int itemCount, ListBodyLayout layout = null, float headerHeight = 0f)
        {
            ListBodyLayout cfg = layout ?? CharacterListBodyLayout;
            return Mathf.Max(0f, headerHeight) + cfg.InputRowStride + Mathf.Max(0, itemCount) * cfg.ItemRowStride + cfg.TrailingSpace;
        }

        internal static float DrawGenericList<TItem>(
            float x,
            float width,
            float y,
            string tipKey,
            ref string inputBuffer,
            IEnumerable<TItem> items,
            Func<TItem, string> getDisplayText,
            Action<string> onAddFromInput,
            Action<TItem> onRemove,
            string pickMenuLabel = null,
            string pickMenuTipKey = null,
            Func<Action, IEnumerable<FloatMenuOption>> buildPickOptions = null,
            ListBodyLayout layout = null)
        {
            ListBodyLayout cfg = layout ?? CharacterListBodyLayout;
            string currentBuf = inputBuffer ?? string.Empty;
            var bodyFlow = new VerticalFlow(x, width, y, defaultSpacing: 0f);

            Action clearInput = () =>
            {
                currentBuf = string.Empty;
                GUIUtility.keyboardControl = 0;
                GUI.changed = true;
            };

            Rect inputRow = bodyFlow.Next(cfg.InputRowStride);
            float rightCursor = x + width;

            if (AutoSizedWidgets.LocButtonRight(rightCursor, inputRow.y, "RimNovel.Editor.Common.Add", out Rect addBtnRect, height: UniformFieldHeight, tipLocKey: tipKey))
            {
                string trimmed = currentBuf?.Trim();
                if (!trimmed.NullOrEmpty())
                {
                    onAddFromInput?.Invoke(trimmed);
                    clearInput();
                }
            }
            rightCursor = addBtnRect.x - cfg.InputRightGap;

            IEnumerable<FloatMenuOption> pickOptions = buildPickOptions?.Invoke(clearInput);
            if (pickOptions != null)
            {
                Rect pickBtnRect = AutoSizedWidgets.LocDropdownButtonRight(
                    rightCursor,
                    inputRow.y,
                    pickMenuLabel ?? "RimNovel.Editor.Common.None",
                    pickOptions,
                    height: UniformFieldHeight,
                    tipLocKey: pickMenuTipKey ?? pickMenuLabel);
                rightCursor = pickBtnRect.x - cfg.InputRightGap;
            }

            Rect inpRect = new Rect(x, inputRow.y, Mathf.Max(0f, rightCursor - x), UniformFieldHeight);
            currentBuf = Widgets.TextField(inpRect, currentBuf);
            if (!tipKey.NullOrEmpty()) TooltipHandler.TipRegion(inpRect, tipKey.Translate());

            Color effectiveRowBg = cfg.RowBgColor ?? SubRowBgColor;
            foreach (TItem item in (items ?? []).Reverse().ToList())
            {
                Rect itemSlot = bodyFlow.Next(cfg.ItemRowStride);
                Rect row = new Rect(x, itemSlot.y, width, cfg.ItemRowHeight);
                Widgets.DrawBoxSolid(row, effectiveRowBg);

                float rmY = row.y + Mathf.Max(0f, (row.height - cfg.RemoveButtonHeight) * 0.5f);
                bool removed = AutoSizedWidgets.LocButtonRight(row.xMax - 4f, rmY, "RimNovel.Editor.Common.Remove", out Rect rmRect, height: cfg.RemoveButtonHeight);
                AutoSizedWidgets.LabelWithWidth(
                    new Vector2(row.x + 8f, row.y + cfg.ItemTextOffsetY),
                    getDisplayText?.Invoke(item) ?? string.Empty,
                    Mathf.Max(0f, rmRect.x - 4f - (row.x + 8f)),
                    height: cfg.ItemTextHeight);

                if (removed) onRemove?.Invoke(item);
            }

            inputBuffer = currentBuf;
            bodyFlow.Space(cfg.TrailingSpace);
            return bodyFlow.CurrentY;
        }

        internal static float DrawStringList(
            float x,
            float width,
            float y,
            string tipKey,
            ref string inputBuffer,
            List<string> targetList,
            string pickMenuLabel = null,
            string pickMenuTipKey = null,
            Func<Action, IEnumerable<FloatMenuOption>> buildPickOptions = null,
            ListBodyLayout layout = null)
        {
            targetList ??= [];
            return DrawGenericList(
                x, width, y, tipKey, ref inputBuffer,
                targetList,
                s => s,
                onAddFromInput: val => { if (!targetList.Contains(val)) targetList.Add(val); },
                onRemove: item => targetList.Remove(item),
                pickMenuLabel: pickMenuLabel,
                pickMenuTipKey: pickMenuTipKey,
                buildPickOptions: buildPickOptions,
                layout: layout ?? CharacterListBodyLayout);
        }

        internal static float DrawDefList<TDef>(
            float x,
            float width,
            float y,
            string tipKey,
            ref string buffer,
            List<TDef> targetList,
            string pickMenuLabel,
            Func<TDef, bool> filter = null,
            ListBodyLayout layout = null) where TDef : Def
        {
            targetList ??= [];
            return DrawGenericList(
                x, width, y, tipKey, ref buffer,
                targetList.Where(d => d != null && !d.defName.NullOrEmpty()),
                d => d.defName,
                onAddFromInput: name =>
                {
                    TDef def = DefDatabase<TDef>.GetNamedSilentFail(name);
                    if (def != null && !targetList.Contains(def)) targetList.Add(def);
                },
                onRemove: def => targetList.Remove(def),
                pickMenuLabel: pickMenuLabel,
                pickMenuTipKey: tipKey,
                buildPickOptions: onPicked => DefDatabase<TDef>.AllDefsListForReading
                    .Where(d => d != null && !d.defName.NullOrEmpty() && (filter == null || filter(d)))
                    .OrderBy(d => d.defName, StringComparer.Ordinal)
                    .Select(def => new FloatMenuOption(
                        def.label.NullOrEmpty() ? def.defName : $"{def.defName} ({def.label})",
                        () =>
                        {
                            if (!targetList.Contains(def)) targetList.Add(def);
                            onPicked?.Invoke();
                        })),
                layout: layout ?? CharacterListBodyLayout);
        }

        internal static float DrawLabeledTextField(float x, float width, float y, string labelKey, string tipKey, ref string value)
        {
            var flow = new VerticalFlow(x, width, y, defaultSpacing: 0f);
            flow.LabeledTextField(labelKey, tipKey, ref value, UniformFieldHeight, UniformFieldSpacing);
            return flow.CurrentY;
        }

        private static float DrawClampedFloatField(Rect rect, float current, string tipKey, float minBound = float.NegativeInfinity, float maxBound = float.PositiveInfinity)
        {
            string raw = Widgets.TextField(rect, current.ToString("0.##", CultureInfo.InvariantCulture))?.Trim();
            ApplyOptionalTip(rect, tipKey);
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ||
                float.TryParse(raw, NumberStyles.Float, CultureInfo.CurrentCulture, out v))
                return Mathf.Clamp(v, minBound, maxBound);
            return current;
        }

        // --- Shared Asset, Audio & Portrait Helpers ---

        internal static void ConfigureModalWindow(Window window)
        {
            window.forcePause = true;
            window.absorbInputAroundWindow = true;
            window.closeOnClickedOutside = true;
            window.doCloseX = true;
            window.doWindowBackground = true;
            window.drawShadow = true;
        }

        internal static void ApplyOptionalTip(Rect rect, string tipKey)
        {
            if (tipKey.NullOrEmpty()) return;
            string resolved = tipKey.EndsWith(".Tip", StringComparison.Ordinal) ? tipKey : tipKey + ".Tip";
            if (!resolved.Translate().NullOrEmpty()) TooltipHandler.TipRegion(rect, resolved.Translate());
        }

        internal static string SanitizeSegment(string raw, string fallback = "Item")
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            string cleaned = new string(raw.Trim().Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray());
            return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
        }

        private static string NormalizeAssetRelativePath(string rawPath, string folderPrefix = null)
        {
            if (rawPath.NullOrEmpty()) return string.Empty;
            string p = rawPath.Trim().Replace('\\', '/').TrimStart('/');
            if (!folderPrefix.NullOrEmpty() && p.StartsWith(folderPrefix, StringComparison.OrdinalIgnoreCase))
                p = p.Substring(folderPrefix.Length);
            return Path.ChangeExtension(p, null) ?? string.Empty;
        }

        private static IEnumerable<string> EnumerateModSubfolderFiles(string subFolder, Func<string, bool> fileFilter = null)
        {
            foreach (ModContentPack mod in LoadedModManager.RunningMods)
            {
                if (mod?.RootDir.NullOrEmpty() != false) continue;
                string root = Path.Combine(mod.RootDir, subFolder);
                if (!Directory.Exists(root)) continue;

                string normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                foreach (string file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
                {
                    if (fileFilter != null && !fileFilter(file)) continue;
                    string fullFile = Path.GetFullPath(file);
                    if (!fullFile.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase)) continue;
                    string rel = fullFile.Substring(normalizedRoot.Length).Replace('\\', '/');
                    if (!rel.NullOrEmpty()) yield return rel;
                }
            }
        }

        private static Rect DrawAssetDropdownRight(float rightX, float y, float height, string labelKey, List<FloatMenuOption> options, float gapAfter = 0f)
        {
            Rect btnRect = AutoSizedWidgets.LocDropdownButtonRight(rightX, y, labelKey, options, height: height, tipLocKey: labelKey);
            return gapAfter > 0f ? new Rect(btnRect.x - gapAfter, btnRect.y, btnRect.width, btnRect.height) : btnRect;
        }

        private void DestroyPreviewAudio()
        {
            StopEditorVoicePreview();
            if (cachedPreviewClip != null)
            {
                UnityEngine.Object.Destroy(cachedPreviewClip);
                cachedPreviewClip = null;
                cachedPreviewKey = null;
            }
            if (previewAudioObject != null)
            {
                UnityEngine.Object.Destroy(previewAudioObject);
                previewAudioObject = null;
                previewAudioSource = null;
            }
        }

        private void StopEditorVoicePreview()
        {
            previewPlayingPath = null;
            if (previewAudioSource == null) return;
            if (previewAudioSource.isPlaying) previewAudioSource.Stop();
            previewAudioSource.clip = null;
        }

        private bool IsPreviewingPath(string path) =>
            !path.NullOrEmpty() && previewAudioSource != null && previewAudioSource.isPlaying
            && string.Equals(previewPlayingPath, path, StringComparison.OrdinalIgnoreCase);

        private AudioClip ResolvePreviewAudioClip(string voiceClipPath)
        {
            AudioClip directClip = ContentFinder<AudioClip>.Get(voiceClipPath, false);
            if (directClip != null) return directClip;

            string relNoExt = NormalizeAssetRelativePath(voiceClipPath, "Voice/");
            if (relNoExt.NullOrEmpty()) return null;

            string cacheKey = $"Voice:{relNoExt}";
            if (cachedPreviewClip != null && string.Equals(cachedPreviewKey, cacheKey, StringComparison.OrdinalIgnoreCase))
                return cachedPreviewClip;

            string relOs = relNoExt.Replace('/', Path.DirectorySeparatorChar);
            foreach (ModContentPack mod in LoadedModManager.RunningMods)
            {
                if (mod?.RootDir.NullOrEmpty() != false) continue;
                string voiceBase = Path.Combine(mod.RootDir, "Voice", relOs);
                foreach (string ext in AudioExtensions)
                {
                    string fullPath = voiceBase + ext;
                    if (!File.Exists(fullPath)) continue;

                    using var req = UnityEngine.Networking.UnityWebRequestMultimedia.GetAudioClip(new Uri(fullPath).AbsoluteUri, AudioType.UNKNOWN);
                    req.SendWebRequest();
                    while (!req.isDone) { }
                    if (req.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                    {
                        if (cachedPreviewClip != null) UnityEngine.Object.Destroy(cachedPreviewClip);
                        cachedPreviewClip = UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(req);
                        cachedPreviewKey = cacheKey;
                        if (cachedPreviewClip != null) return cachedPreviewClip;
                    }
                }
            }

            return ContentFinder<AudioClip>.Get(relNoExt, false);
        }

        private void ToggleEditorVoicePreview(string voiceClipPath)
        {
            if (voiceClipPath.NullOrEmpty())
            {
                Messages.Message("Voice path is empty.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (IsPreviewingPath(voiceClipPath)) { StopEditorVoicePreview(); return; }

            StopEditorVoicePreview();
            if (previewAudioSource == null)
            {
                previewAudioObject = new GameObject("RimNovel_EditorVoicePreview") { hideFlags = HideFlags.HideAndDontSave };
                previewAudioSource = previewAudioObject.AddComponent<AudioSource>();
                previewAudioSource.playOnAwake = false;
                previewAudioSource.loop = false;
                previewAudioSource.spatialBlend = 0f;
            }

            AudioClip clip = ResolvePreviewAudioClip(voiceClipPath);
            if (clip == null)
            {
                Messages.Message($"AudioClip not found: '{voiceClipPath}'", MessageTypeDefOf.RejectInput, false);
                return;
            }

            previewAudioSource.clip = clip;
            previewAudioSource.Play();
            previewPlayingPath = voiceClipPath;
        }

        private static List<FloatMenuOption> BuildVoiceClipOptions(Action<string> onSelected)
        {
            List<string> sorted = EnumerateModSubfolderFiles("Sounds", f => AudioExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .Where(rel => (Path.ChangeExtension(rel.Trim('/'), null) ?? rel)
                    .Split(['/'], StringSplitOptions.RemoveEmptyEntries)
                    .Any(seg => string.Equals(seg, "Voice", StringComparison.OrdinalIgnoreCase)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return sorted.Count == 0
                ? [new FloatMenuOption("(No audio files found in Voice folders under Sounds/)", null)]
                : sorted.Select(soundPath => new FloatMenuOption(soundPath, () => onSelected?.Invoke(Path.ChangeExtension(soundPath, null)?.Replace('\\', '/') ?? soundPath))).ToList();
        }

        internal void DrawVoiceClipControlRow(Rect rowRect, string labelKey, string voiceClipPath, Action<string> onSelected)
        {
            string current = voiceClipPath ?? string.Empty;
            const float previewBtnW = 68f, itemGap = 6f;

            if (AutoSizedWidgets.ButtonWithWidth(new Vector2(rowRect.x, rowRect.y), IsPreviewingPath(current) ? "■ Stop" : "▶ Play", previewBtnW, UniformFieldHeight, out _))
                ToggleEditorVoicePreview(current);

            Rect soundsBtnRect = DrawAssetDropdownRight(rowRect.xMax, rowRect.y, UniformFieldHeight, "Voice", BuildVoiceClipOptions(chosenPath => onSelected?.Invoke(chosenPath ?? string.Empty)));

            Rect voiceLbl = AutoSizedWidgets.LocLabel(new Vector2(rowRect.x + previewBtnW + itemGap, rowRect.y + 3f), labelKey, height: 20f, tipLocKey: labelKey, isInlineLabel: true);
            float voiceFieldX = voiceLbl.xMax + 4f;
            Rect voiceFieldRect = new Rect(voiceFieldX, rowRect.y, Mathf.Max(0f, soundsBtnRect.x - itemGap - voiceFieldX), UniformFieldHeight);
            string edited = Widgets.TextField(voiceFieldRect, current);
            TooltipHandler.TipRegion(voiceFieldRect, labelKey.Translate());

            if (!string.Equals(edited, current, StringComparison.Ordinal)) onSelected?.Invoke(edited);
        }

        private static List<FloatMenuOption> BuildHeroArtOptions(Action<string> onAssign)
        {
            List<string> heroArtPaths = EnumerateModSubfolderFiles("Textures")
                .Select(rel => Path.ChangeExtension(rel, null)?.Replace('\\', '/'))
                .Where(relNoExt => !relNoExt.NullOrEmpty() && relNoExt.Split(['/'], StringSplitOptions.RemoveEmptyEntries).Any(seg => string.Equals(seg, "HeroArt", StringComparison.OrdinalIgnoreCase)))
                .Where(texPath => ContentFinder<Texture2D>.Get(texPath, false) != null)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(texPath => texPath, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return heroArtPaths.Count == 0
                ? [new FloatMenuOption("(No images found in HeroArt folders under Textures/)", null)]
                : heroArtPaths.Select(artPath => new FloatMenuOption(artPath, () => onAssign?.Invoke(artPath))).ToList();
        }

        private static List<FloatMenuOption> BuildPortraitPoolOptions(NovelStoryDef matchingStory, Action<string> onAssign)
        {
            if (matchingStory == null) return [];
            return new[]
            {
                ("Default", matchingStory.defaultPortraitPath),
                ("Low", matchingStory.lowAlignmentPortraitPath),
                ("High", matchingStory.highAlignmentPortraitPath)
            }
            .Where(v => !v.Item2.NullOrEmpty())
            .Select(v => new FloatMenuOption($"[{v.Item1}] {v.Item2}", () => onAssign?.Invoke(v.Item2)))
            .ToList();
        }

        private static void DrawPortraitAssetRow(float x, float width, float y, string labelKey, string tipKey, string currentPortraitPath, NovelStoryDef matchingStory, Action<string> onAssign)
        {
            const float thumbGap = 8f, buttonGap = 6f;
            Rect thumbRect = new Rect(x, y + (PortraitRowBlockHeight - PortraitThumbSize) * 0.5f, PortraitThumbSize, PortraitThumbSize);
            string activeTexPath = currentPortraitPath ?? string.Empty;
            Texture2D tex = activeTexPath.NullOrEmpty() ? null : ContentFinder<Texture2D>.Get(activeTexPath, false);
            if (tex != null) GUI.DrawTexture(thumbRect, tex, ScaleMode.ScaleToFit);
            else Widgets.DrawBoxSolidWithOutline(thumbRect, new Color(0.05f, 0.10f, 0.10f, 0.9f), new Color(0.25f, 0.30f, 0.35f, 0.85f), 1);

            float contentX = thumbRect.xMax + thumbGap;
            float rowRightX = x + width;
            float fieldY = y + PortraitImportFieldOffsetY;

            AutoSizedWidgets.LocLabel(new Vector2(contentX, y), labelKey, height: PortraitImportFieldOffsetY, tipLocKey: tipKey, isInlineLabel: false, maxWidth: Mathf.Max(0f, rowRightX - contentX));

            float rightCursor = DrawAssetDropdownRight(rowRightX, fieldY, UniformFieldHeight, "HeroArt", BuildHeroArtOptions(onAssign), buttonGap).x;

            List<FloatMenuOption> poolOptions = BuildPortraitPoolOptions(matchingStory, onAssign);
            if (poolOptions.Count > 0)
                rightCursor = DrawAssetDropdownRight(rightCursor, fieldY, UniformFieldHeight, "RimNovel.Editor.Common.FromPortraitPool", poolOptions, buttonGap).x;

            Rect fieldRect = new Rect(contentX, fieldY, Mathf.Max(0f, rightCursor - contentX), UniformFieldHeight);
            string edited = Widgets.TextField(fieldRect, activeTexPath);

            string normPortrait = NormalizeAssetRelativePath(activeTexPath, "HeroArt/");
            bool isValid = activeTexPath.NullOrEmpty() || (!normPortrait.NullOrEmpty() && ContentFinder<Texture2D>.Get(normPortrait, false) != null);
            if (!isValid) Widgets.DrawBoxSolidWithOutline(fieldRect, Color.clear, InvalidFieldBorderColor, 1);

            TooltipHandler.TipRegion(fieldRect, tipKey.Translate());
            if (!string.Equals(edited, activeTexPath, StringComparison.Ordinal)) onAssign?.Invoke(edited);
        }
    }
}
