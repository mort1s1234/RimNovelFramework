using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    public sealed class QueuedReaction
    {
        public NovelReactionDef reactionDef;
        public NovelReactionEntry entry;
        public int entryIndex;
        public Pawn targetPawn;
        public Pawn initiatorPawn;
        public string speakerName;
        public string resolvedText;
        public Texture2D portrait;
        public AudioClip voiceClip;
    }

    public static class ReactionHud
    {
        private enum Phase { Idle, Playing, Holding }

        private const int ImmediateWindowId = 39994;
        private const float OuterMargin = 10f;
        private const float PortraitBoxWidth = 216f;
        private const float HudWidth = 538f;
        private const float CharsPerSecond = 33f;
        private const float HoldSeconds = 1.0f;
        private const float HudAlpha = 0.80f;

        private static readonly TypewriterVoiceController Playback = new TypewriterVoiceController("RimNovel_CodecVoicePlayer");

        private static Phase phase = Phase.Idle;
        private static QueuedReaction active;
        private static float holdStartRealtime;
        private static readonly Action CachedWindowGui = DrawWindowContents;

        public static void ClearQueueAndStop()
        {
            Playback.Stop();
            active = null;
            phase = Phase.Idle;
            DialogueAssets.ApplyThemeColor(DialogueAssets.TopAccentColor);
        }

        public static bool IsOnCooldown(NovelReactionDef def, NovelReactionEntry entry, Pawn target, int nowTick, int entryIndex = -1)
        {
            if (def == null || entry == null || entry.cooldownTicks <= 0) return false;
            WorldComponent_NovelTracker tracker = Find.World?.GetComponent<WorldComponent_NovelTracker>();
            if (tracker == null) return false;

            string key = BuildCooldownKey(def, entry, target, entryIndex, tracker);
            if (!tracker.reactionCooldownTicks.TryGetValue(key, out int lastTick)) return false;

            int elapsed = nowTick - lastTick;
            if (elapsed >= 0) return elapsed < entry.cooldownTicks;

            tracker.reactionCooldownTicks.Remove(key);
            return false;
        }

        public static void MarkTriggered(NovelReactionDef def, NovelReactionEntry entry, Pawn target, int nowTick, int entryIndex = -1)
        {
            if (def == null || entry == null) return;
            WorldComponent_NovelTracker tracker = Find.World?.GetComponent<WorldComponent_NovelTracker>();
            if (tracker != null)
                tracker.reactionCooldownTicks[BuildCooldownKey(def, entry, target, entryIndex, tracker)] = nowTick;
        }

        public static void EnqueueReaction(NovelReactionDef def, NovelReactionEntry entry, Pawn target, Pawn initiator = null, int entryIndex = -1)
        {
            if (def == null || entry == null) return;
            if (phase != Phase.Idle && active != null && active.reactionDef == def && active.entry.triggerType == entry.triggerType)
                return;

            WorldComponent_NovelTracker tracker = Find.World?.GetComponent<WorldComponent_NovelTracker>();
            NovelStoryDef story = DefDatabase<NovelStoryDef>.GetNamedSilentFail(def.storyDefName) ?? tracker?.FindStoryDef(target);

            string speaker = !def.fixedName.NullOrEmpty()
                ? def.fixedName
                : (tracker != null && target != null
                    ? tracker.GetStoryTargetDisplayName(target)
                    : (!target?.LabelShort.NullOrEmpty() == true ? target.LabelShort : "RimNovel.UI_DefaultTarget".Translate().ToString()));

            string resolvedText = ApplyPlaceholders(
                entry.textKey.CanTranslate() ? entry.textKey.Translate().ToString() : (entry.textKey ?? string.Empty),
                speaker,
                initiator,
                target);

            Texture2D portrait = DialogueAssets.LoadTextureOrNull(entry.portraitPath)
                ?? (tracker != null && target != null ? DialogueAssets.LoadTextureOrNull(tracker.ResolveDefaultPortraitPath(target, tracker.GetAlignmentTier(target))) : null)
                ?? story?.GetPortrait();

            AudioClip clip = null;
            if (!entry.voiceClipPath.NullOrEmpty())
            {
                clip = ContentFinder<AudioClip>.Get(entry.voiceClipPath, false);
                if (clip == null)
                    Log.Warning($"[RimNovelFramework] Voice AudioClip not found at '{entry.voiceClipPath}'.");
            }

            StartReaction(new QueuedReaction
            {
                reactionDef = def,
                entry = entry,
                entryIndex = entryIndex,
                targetPawn = target,
                initiatorPawn = initiator,
                speakerName = speaker,
                resolvedText = resolvedText,
                portrait = portrait,
                voiceClip = clip
            });
        }

        public static void NotifyIncidentFired(string incidentCategoryDefName, Pawn target = null, Pawn initiator = null) =>
            NotifyTrigger(
                NovelReactionTriggerType.OnIncidentFired,
                target,
                initiator,
                entry => entry.incidentCategoryDef == null
                    || entry.incidentCategoryDef.Count == 0
                    || entry.incidentCategoryDef.Any(d => d != null && d.defName == incidentCategoryDefName));

        public static void NotifyQuestEvent(NovelReactionTriggerType triggerType, string questScriptDefName, Pawn target = null, Pawn initiator = null)
        {
            if (questScriptDefName.NullOrEmpty()) return;
            NotifyTrigger(
                triggerType,
                target,
                initiator,
                entry => entry.questScriptDefName == null
                    || entry.questScriptDefName.Count == 0
                    || entry.questScriptDefName.Any(d => d != null && d.defName == questScriptDefName));
        }

        public static void NotifyTrigger(
            NovelReactionTriggerType triggerType,
            Pawn eventTarget = null,
            Pawn initiator = null,
            Func<NovelReactionEntry, bool> extraFilter = null)
        {
            if (Current.ProgramState != ProgramState.Playing) return;
            WorldComponent_NovelTracker tracker = Find.World?.GetComponent<WorldComponent_NovelTracker>();
            if (tracker == null) return;

            int nowTick = Find.TickManager?.TicksGame ?? 0;

            foreach (NovelReactionDef def in DefDatabase<NovelReactionDef>.AllDefsListForReading)
            {
                if (def?.reactions == null || def.reactions.Count == 0) continue;
                if (phase != Phase.Idle && active != null && active.reactionDef == def && active.entry.triggerType == triggerType)
                    continue;

                bool hasLivingStoryPawn = HasLivingStoryPawn(tracker, def.storyDefName);
                if (def.requireStoryPawn && !hasLivingStoryPawn)
                    continue;

                Pawn target = hasLivingStoryPawn ? ResolveTargetForStory(tracker, def.storyDefName, eventTarget) : eventTarget;
                float alignment = target != null ? tracker.GetAlignment(target) : 0f;

                for (int i = 0; i < def.reactions.Count; i++)
                {
                    NovelReactionEntry entry = def.reactions[i];
                    if (entry == null || entry.triggerType != triggerType) continue;
                    if (!entry.alignmentRange.Includes(alignment)) continue;
                    if (extraFilter != null && !extraFilter(entry)) continue;
                    if (IsOnCooldown(def, entry, target, nowTick, i)) continue;

                    MarkTriggered(def, entry, target, nowTick, i);
                    EnqueueReaction(def, entry, target, initiator, i);
                    break;
                }
            }
        }

        public static void Tick(WorldComponent_NovelTracker tracker = null)
        {
            if (Find.World == null || Current.ProgramState != ProgramState.Playing)
                ClearQueueAndStop();
        }

        public static void DrawOnGUI()
        {
            if (Current.ProgramState != ProgramState.Playing || Find.World == null) return;
            if (Find.WindowStack == null || Find.WindowStack.IsOpen<Screen_Credits>()) return;

            UpdatePhase();
            if (phase == Phase.Idle || active == null) return;

            float textHeight = ComputeTextHeight(active.resolvedText);
            float windowHeight = Mathf.Max(textHeight, PortraitBoxWidth);

            Find.WindowStack.ImmediateWindow(
                ImmediateWindowId,
                new Rect(UI.screenWidth - OuterMargin - HudWidth, ComputeTopOffsetY(), HudWidth, windowHeight),
                WindowLayer.Super,
                CachedWindowGui,
                doBackground: false,
                shadowAlpha: 0f);
        }

        private static bool HasLivingStoryPawn(WorldComponent_NovelTracker tracker, string storyDefName)
        {
            if (storyDefName.NullOrEmpty() || Find.Maps == null) return false;
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn pawn in map.mapPawns?.AllPawnsSpawned ?? Enumerable.Empty<Pawn>())
                {
                    if (pawn != null && !pawn.Dead && tracker.FindStoryDef(pawn)?.defName == storyDefName)
                        return true;
                }
            }
            return false;
        }

        private static Pawn ResolveTargetForStory(WorldComponent_NovelTracker tracker, string storyDefName, Pawn fallback)
        {
            if (!storyDefName.NullOrEmpty() && Find.Maps != null)
            {
                foreach (Map map in Find.Maps)
                {
                    foreach (Pawn pawn in map.mapPawns?.AllPawnsSpawned ?? Enumerable.Empty<Pawn>())
                    {
                        if (!pawn.Dead && tracker.FindStoryDef(pawn)?.defName == storyDefName)
                            return pawn;
                    }
                }
            }
            return fallback;
        }

        private static string BuildCooldownKey(NovelReactionDef def, NovelReactionEntry entry, Pawn target, int entryIndex, WorldComponent_NovelTracker tracker)
        {
            string scope = tracker.GetStoryScopeKey(target);
            if (scope.NullOrEmpty()) scope = target?.ThingID ?? "Global";
            return $"{def.defName}::{entry.triggerType}::{scope}::{(entryIndex >= 0 ? entryIndex.ToString() : entry.GetHashCode().ToString())}::{entry.textKey}";
        }

        private static void StartReaction(QueuedReaction next)
        {
            Playback.Stop();
            active = next;
            DialogueAssets.ApplyThemeColor(DialogueAssets.TopAccentColor, alphaScale: HudAlpha);
            Playback.Begin(active.resolvedText, active.voiceClip, CharsPerSecond);
            if (Playback.IsCompleted && !Playback.IsVoicePlaying)
            {
                holdStartRealtime = Time.realtimeSinceStartup;
                phase = Phase.Holding;
            }
            else
            {
                phase = Phase.Playing;
            }
        }

        private static void UpdatePhase()
        {
            if (active == null)
            {
                phase = Phase.Idle;
                return;
            }

            Playback.Update(active.resolvedText ?? string.Empty);
            float now = Time.realtimeSinceStartup;

            if (phase == Phase.Playing && Playback.IsCompleted && !Playback.IsVoicePlaying)
            {
                holdStartRealtime = now;
                phase = Phase.Holding;
            }
            else if (phase == Phase.Holding && (now - holdStartRealtime) >= HoldSeconds)
            {
                ClearQueueAndStop();
            }
        }

        private static float ComputeTopOffsetY()
        {
            LearningReadout readout = Find.Tutor?.learningReadout;
            if (readout == null || TutorSystem.TutorialMode || !TutorSystem.AdaptiveTrainingEnabled ||
                (Find.PlaySettings?.showLearningHelper != true && readout.ActiveConceptsCount <= 0))
                return OuterMargin;

            return OuterMargin + Mathf.Min(UI.screenHeight * 0.5f, 160f) + 8f;
        }

        private static float ComputeTextHeight(string fullText)
        {
            GameFont prevFont = Text.Font;
            Text.Font = GameFont.Small;
            float measured = Text.CalcHeight(string.IsNullOrEmpty(fullText) ? " " : fullText, Mathf.Max(80f, HudWidth - PortraitBoxWidth - 36f));
            Text.Font = prevFont;
            return Mathf.Clamp(measured + 54f, 112f, 220f);
        }

        private static Color WithAlpha(Color color)
        {
            color.a *= HudAlpha;
            return color;
        }

        private static void DrawWindowContents()
        {
            if (active == null) return;

            float textHeight = ComputeTextHeight(active.resolvedText);
            Rect textPanel = new Rect(0f, 0f, Mathf.Max(140f, HudWidth - PortraitBoxWidth - 8f), textHeight);
            Rect portraitPanel = new Rect(textPanel.xMax + 8f, 0f, PortraitBoxWidth, PortraitBoxWidth);

            Widgets.DrawBoxSolid(textPanel, WithAlpha(DialogueAssets.BoxTopBgColor));
            Widgets.DrawBoxSolid(new Rect(textPanel.x, textPanel.y, textPanel.width, 3f), WithAlpha(DialogueAssets.TopAccentColor));

            Color prevColor = GUI.color;
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;

            GUI.color = WithAlpha(DialogueAssets.FrameBorderColor);
            Widgets.DrawBox(textPanel, thickness: 1);

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = WithAlpha(DialogueAssets.ActiveButtonTextColor);
            Rect headerRect = new Rect(textPanel.x + 12f, textPanel.y + 8f, textPanel.width - 24f, 20f);
            Widgets.Label(headerRect, $"<b>{active.speakerName}</b>");

            GUI.color = WithAlpha(Color.white);
            Widgets.Label(new Rect(textPanel.x + 12f, headerRect.yMax + 4f, textPanel.width - 24f, textPanel.height - 54f), Playback.GetVisibleText(active.resolvedText));

            DrawWaveformBar(new Rect(textPanel.x + 12f, textPanel.yMax - 20f, textPanel.width - 24f, 12f));

            Widgets.DrawBoxSolid(portraitPanel, WithAlpha(DialogueAssets.NameBoxBgColor));
            GUI.color = WithAlpha(DialogueAssets.FrameBorderColor);
            Widgets.DrawBox(portraitPanel, thickness: 1);

            if (active.portrait != null)
            {
                Texture2D fadedPortrait = DialogueAssets.GetBottomFadedPortrait(active.portrait);
                GUI.color = WithAlpha(Color.white);
                GUI.DrawTexture(portraitPanel.ContractedBy(4f), fadedPortrait, ScaleMode.ScaleToFit);
            }

            GUI.color = prevColor;
            Text.Font = prevFont;
            Text.Anchor = prevAnchor;
        }

        private static void DrawWaveformBar(Rect barRect)
        {
            const int bars = 18;
            const float gap = 2f;
            float barW = Mathf.Max(2f, (barRect.width - gap * (bars - 1)) / bars);
            bool activeSignal = Playback.IsVoicePlaying || !Playback.IsCompleted;
            float phaseOffset = Time.realtimeSinceStartup * (Playback.IsVoicePlaying ? 14f : 7f);

            for (int i = 0; i < bars; i++)
            {
                float h = Mathf.Max(2f, barRect.height * (activeSignal ? Mathf.Clamp01(0.25f + 0.75f * Mathf.Abs(Mathf.Sin(phaseOffset + i * 0.65f))) : 0.15f));
                Widgets.DrawBoxSolid(
                    new Rect(barRect.x + i * (barW + gap), barRect.y + (barRect.height - h) * 0.5f, barW, h),
                    WithAlpha(activeSignal ? DialogueAssets.ActiveButtonTextColor : DialogueAssets.DisabledTextColor));
            }
        }

        private static string ApplyPlaceholders(string text, string speaker, Pawn initiator, Pawn target)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            Map map = target?.MapHeld ?? Find.CurrentMap;
            IntVec3 cell = (target != null && target.Spawned && target.Map == map) ? target.Position : (map?.Center ?? IntVec3.Zero);

            return text
                .Replace("{PAWN}", initiator?.LabelShort ?? "RimNovel.UI_DefaultInitiator".Translate().ToString())
                .Replace("{TARGET}", speaker ?? string.Empty)
                .Replace("{Settlement_Weather}", map?.weatherManager?.curWeather?.LabelCap.ToString() ?? "None")
                .Replace("{Settlement_Tmp}", (map != null ? GenTemperature.GetTemperatureForCell(cell, map) : 0f).ToString("0.#"))
                .Replace("{Settlement_Steel}", (map?.resourceCounter?.GetCount(ThingDefOf.Steel) ?? 0).ToString())
                .Replace("{Settlement_Foods}", (map?.resourceCounter?.TotalHumanEdibleNutrition ?? 0f).ToString("0.#"));
        }
    }
}
