using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    public enum QuestEntryState { None, Ongoing, Ended }

    public class NovelPortraitOverrideSet : IExposable
    {
        public string defaultPortraitPath;
        public string lowAlignmentPortraitPath;
        public string highAlignmentPortraitPath;

        public NovelPortraitOverrideSet() { }

        public NovelPortraitOverrideSet(NovelPortraitOverrideSet other)
        {
            if (other == null) return;
            defaultPortraitPath = other.defaultPortraitPath;
            lowAlignmentPortraitPath = other.lowAlignmentPortraitPath;
            highAlignmentPortraitPath = other.highAlignmentPortraitPath;
        }

        public bool HasAnyPath =>
            !defaultPortraitPath.NullOrEmpty()
            || !lowAlignmentPortraitPath.NullOrEmpty()
            || !highAlignmentPortraitPath.NullOrEmpty();

        public string GetPathForTier(AlignmentTier tier) => tier switch
        {
            AlignmentTier.Low   => !lowAlignmentPortraitPath.NullOrEmpty() ? lowAlignmentPortraitPath : defaultPortraitPath,
            AlignmentTier.High  => !highAlignmentPortraitPath.NullOrEmpty() ? highAlignmentPortraitPath : defaultPortraitPath,
            _                   => defaultPortraitPath
        };

        public void ExposeData()
        {
            Scribe_Values.Look(ref defaultPortraitPath, "defaultPortraitPath");
            Scribe_Values.Look(ref lowAlignmentPortraitPath, "lowAlignmentPortraitPath");
            Scribe_Values.Look(ref highAlignmentPortraitPath, "highAlignmentPortraitPath");
        }
    }

    public class NovelHistoryEntry : IExposable
    {
        public string targetThingID;
        public int daysPassed;
        public string dateLabel;
        public string speaker;
        public string text;
        public bool isChoice;

        public void ExposeData()
        {
            Scribe_Values.Look(ref targetThingID, "targetThingID");
            Scribe_Values.Look(ref daysPassed, "daysPassed");
            Scribe_Values.Look(ref dateLabel, "dateLabel");
            Scribe_Values.Look(ref speaker, "speaker");
            Scribe_Values.Look(ref text, "text");
            Scribe_Values.Look(ref isChoice, "isChoice");
        }
    }

    public class NovelDailyRandomCache : IExposable
    {
        public int day = -1;
        public string dialogueDefName;

        public void ExposeData()
        {
            Scribe_Values.Look(ref day, "day", -1);
            Scribe_Values.Look(ref dialogueDefName, "dialogueDefName");
        }
    }

    public class NovelQuestCompletionRecord : IExposable
    {
        public string questScriptDefName = string.Empty;
        public int succeededAtTick = -1;
        public int failedAtTick = -1;
        public bool everSucceeded;
        public bool everFailed;

        public void ExposeData()
        {
            Scribe_Values.Look(ref questScriptDefName, "questScriptDefName", string.Empty);
            Scribe_Values.Look(ref succeededAtTick, "succeededAtTick", -1);
            Scribe_Values.Look(ref failedAtTick, "failedAtTick", -1);
            Scribe_Values.Look(ref everSucceeded, "everSucceeded");
            Scribe_Values.Look(ref everFailed, "everFailed");
        }
    }

    public class WorldComponent_NovelTracker : WorldComponent
    {
        private const int QuestCheckIntervalTicks = GenDate.TicksPerHour * 3;

        // --- Persisted State & Runtime Stores ---
        public List<NovelHistoryEntry> historyEntries = new List<NovelHistoryEntry>();
        public NovelEditorRuntimeStore EditorStore { get; private set; } = new NovelEditorRuntimeStore();
        internal Dictionary<string, int> reactionCooldownTicks = new Dictionary<string, int>();

        private Dictionary<string, float> alignments = new Dictionary<string, float>();
        private Dictionary<string, string> overrideFixedNames = new Dictionary<string, string>();
        private Dictionary<string, NovelPortraitOverrideSet> overridePortraitSets = new Dictionary<string, NovelPortraitOverrideSet>();
        private Dictionary<string, int> lastCasualDays = new Dictionary<string, int>();
        private Dictionary<string, NovelDailyRandomCache> dailyCasualCache = new Dictionary<string, NovelDailyRandomCache>();
        private Dictionary<string, List<string>> scopeFlags = new Dictionary<string, List<string>>();
        private Dictionary<string, NovelQuestCompletionRecord> questRecords = new Dictionary<string, NovelQuestCompletionRecord>();
        private Dictionary<string, List<string>> trackedNodeQuests = new Dictionary<string, List<string>>();
        private Dictionary<string, QuestEntryState> questEntryStates = new Dictionary<string, QuestEntryState>();
        private Dictionary<int, NovelDialogueDef> pendingJobDialogues = new Dictionary<int, NovelDialogueDef>();

        // --- Transient Caches ---
        private readonly Dictionary<string, float> regrantCooldownDaysCache = new Dictionary<string, float>();
        private readonly Dictionary<string, List<NovelDialogueDef>> unlockedQuestCacheByScope = new Dictionary<string, List<NovelDialogueDef>>();
        private int lastQuestCheckTick = int.MinValue;

        public WorldComponent_NovelTracker(World world) : base(world) { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref alignments, "alignments", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref overrideFixedNames, "overrideFixedNames", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref overridePortraitSets, "overridePortraitSets", LookMode.Value, LookMode.Deep);
            Scribe_Collections.Look(ref lastCasualDays, "lastCasualDays", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref dailyCasualCache, "dailyCasualCache", LookMode.Value, LookMode.Deep);
            Scribe_Collections.Look(ref scopeFlags, "scopeFlags", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref questRecords, "questRecords", LookMode.Value, LookMode.Deep);
            Scribe_Collections.Look(ref trackedNodeQuests, "trackedNodeQuests", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref questEntryStates, "questEntryStates", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref pendingJobDialogues, "pendingJobDialogues", LookMode.Value, LookMode.Def);
            Scribe_Collections.Look(ref historyEntries, "historyEntries", LookMode.Deep);
            Scribe_Collections.Look(ref reactionCooldownTicks, "reactionCooldownTicks", LookMode.Value, LookMode.Value);

            NovelEditorRuntimeStore store = EditorStore;
            Scribe_Deep.Look(ref store, "editorStore");
            EditorStore = store ?? new NovelEditorRuntimeStore();

            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                historyEntries          ??= new List<NovelHistoryEntry>();
                reactionCooldownTicks   ??= new Dictionary<string, int>();
                alignments              ??= new Dictionary<string, float>();
                overrideFixedNames      ??= new Dictionary<string, string>();
                overridePortraitSets    ??= new Dictionary<string, NovelPortraitOverrideSet>();
                lastCasualDays          ??= new Dictionary<string, int>();
                dailyCasualCache        ??= new Dictionary<string, NovelDailyRandomCache>();
                scopeFlags              ??= new Dictionary<string, List<string>>();
                questRecords            ??= new Dictionary<string, NovelQuestCompletionRecord>();
                trackedNodeQuests       ??= new Dictionary<string, List<string>>();
                questEntryStates        ??= new Dictionary<string, QuestEntryState>();
                pendingJobDialogues     ??= new Dictionary<int, NovelDialogueDef>();
            }
        }

        public override void WorldComponentTick()
        {
            base.WorldComponentTick();
            ReactionHud.Tick(this);
            int nowTick = Find.TickManager?.TicksGame ?? 0;
            if (lastQuestCheckTick == int.MinValue || (nowTick - lastQuestCheckTick) >= QuestCheckIntervalTicks)
            {
                RefreshQuestEvaluations(nowTick);
                foreach (string key in reactionCooldownTicks.Where(kv => (nowTick - kv.Value) > GenDate.TicksPerDay * 7).Select(kv => kv.Key).ToList())
                    reactionCooldownTicks.Remove(key);
            }
        }

        // --- Story Scope & Overrides ---

        public NovelStoryDef FindStoryDef(Pawn pawn, NovelDialogueDef activeDialogue = null)
        {
            if (!activeDialogue?.storyDefName.NullOrEmpty() == true)
            {
                NovelStoryDef byName = EditorStore?.GetCompiledStoryDef(activeDialogue.storyDefName);
                if (byName != null) return byName;
            }

            if (pawn == null) return null;
            var merged = new Dictionary<string, NovelStoryDef>();
            foreach (NovelStoryDef def in DefDatabase<NovelStoryDef>.AllDefsListForReading)
                if (!def?.defName.NullOrEmpty() == true) merged[def.defName] = def;
            foreach (NovelStoryDef story in GlobalNovelAuthoringStore.StoryDefs)
                if (!story?.defName.NullOrEmpty() == true) merged[story.defName] = story;

            return merged.Values.FirstOrDefault(s => s.MatchesPawn(pawn));
        }

        public string GetStoryScopeKey(Pawn pawn)
        {
            if (pawn == null) return string.Empty;
            NovelStoryDef story = FindStoryDef(pawn);
            if (story == null || story.defName.NullOrEmpty()) return pawn.ThingID ?? string.Empty;
            return story.syncAcrossPawns ? $"Story:{story.defName}" : (pawn.ThingID ?? string.Empty);
        }

        public string GetOverrideFixedName(Pawn pawn, NovelDialogueDef activeDialogue = null, bool fallbackToStoryFixedName = true)
        {
            string key = GetStoryScopeKey(pawn);
            if (!key.NullOrEmpty() && overrideFixedNames.TryGetValue(key, out string name) && !name.NullOrEmpty())
                return name;

            return fallbackToStoryFixedName ? FindStoryDef(pawn, activeDialogue)?.fixedName : null;
        }

        public void SetOverrideFixedName(Pawn pawn, string name)
        {
            string key = GetStoryScopeKey(pawn);
            if (key.NullOrEmpty()) return;
            if (name.NullOrEmpty()) overrideFixedNames.Remove(key);
            else overrideFixedNames[key] = name;
        }

        public NovelPortraitOverrideSet GetOverridePortrait(Pawn pawn)
        {
            string key = GetStoryScopeKey(pawn);
            if (key.NullOrEmpty() || !overridePortraitSets.TryGetValue(key, out NovelPortraitOverrideSet set) || set == null)
                return null;
            return new NovelPortraitOverrideSet(set);
        }

        public void SetOverridePortrait(Pawn pawn, NovelPortraitOverrideSet overrideSet)
        {
            string key = GetStoryScopeKey(pawn);
            if (key.NullOrEmpty()) return;
            if (overrideSet == null || !overrideSet.HasAnyPath) overridePortraitSets.Remove(key);
            else overridePortraitSets[key] = new NovelPortraitOverrideSet(overrideSet);
        }

        public string ResolveDefaultPortraitPath(Pawn pawn, AlignmentTier tier, NovelDialogueDef activeDialogue = null)
        {
            NovelStoryDef story = FindStoryDef(pawn, activeDialogue);
            NovelPortraitOverrideSet storedSet = GetOverridePortrait(pawn);

            if (storedSet == null)
            {
                return tier switch
                {
                    AlignmentTier.Low   => !story?.lowAlignmentPortraitPath.NullOrEmpty() == true ? story.lowAlignmentPortraitPath : story?.defaultPortraitPath,
                    AlignmentTier.High  => !story?.highAlignmentPortraitPath.NullOrEmpty() == true ? story.highAlignmentPortraitPath : story?.defaultPortraitPath,
                    _                   => story?.defaultPortraitPath
                };
            }

            // Stored portrait overrides take priority per alignment tier before falling back to story defaults.
            string overriddenDefault = !storedSet.defaultPortraitPath.NullOrEmpty() ? storedSet.defaultPortraitPath : story?.defaultPortraitPath;
            return tier switch
            {
                AlignmentTier.Low => !storedSet.lowAlignmentPortraitPath.NullOrEmpty()
                    ? storedSet.lowAlignmentPortraitPath
                    : (!story?.lowAlignmentPortraitPath.NullOrEmpty() == true ? story.lowAlignmentPortraitPath : overriddenDefault),
                AlignmentTier.High => !storedSet.highAlignmentPortraitPath.NullOrEmpty()
                    ? storedSet.highAlignmentPortraitPath
                    : (!story?.highAlignmentPortraitPath.NullOrEmpty() == true ? story.highAlignmentPortraitPath : overriddenDefault),
                _ => overriddenDefault
            };
        }

        public string GetStoryTargetDisplayName(Pawn pawn, NovelDialogueDef activeDialogue = null)
        {
            string overridden = GetOverrideFixedName(pawn, activeDialogue);
            if (!overridden.NullOrEmpty()) return overridden;
            return !pawn?.LabelShort.NullOrEmpty() == true ? pawn.LabelShort : "RimNovel.UI_DefaultTarget".Translate().ToString();
        }

        internal static bool MatchesStoryDef(NovelDialogueDef def, string storyDefName) =>
            def != null && !storyDefName.NullOrEmpty() && def.storyDefName == storyDefName;

        // --- Alignment & Flags ---

        public float GetAlignment(Pawn pawn, float defaultValue = 0f)
        {
            string key = GetStoryScopeKey(pawn);
            if (key.NullOrEmpty()) return defaultValue;
            if (!alignments.TryGetValue(key, out float val))
            {
                val = FindStoryDef(pawn)?.initialAlignment ?? defaultValue;
                alignments[key] = val;
            }
            return val;
        }

        public void ModifyAlignment(Pawn pawn, float delta)
        {
            if (Mathf.Approximately(delta, 0f)) return;
            string key = GetStoryScopeKey(pawn);
            if (!key.NullOrEmpty()) alignments[key] = Mathf.Clamp(GetAlignment(pawn) + delta, -100f, 100f);
        }

        public AlignmentTier GetAlignmentTier(Pawn pawn)
        {
            float val = GetAlignment(pawn);
            NovelStoryDef story = FindStoryDef(pawn);
            if (val < (story?.lowAlignmentMax ?? -30f)) return AlignmentTier.Low;
            if (val > (story?.highAlignmentMin ?? 30f)) return AlignmentTier.High;
            return AlignmentTier.Mid;
        }

        public string GetStoryAlignmentLabel(Pawn pawn, NovelDialogueDef activeDialogue = null)
        {
            string key = FindStoryDef(pawn, activeDialogue)?.alignmentLabel;
            if (!key.NullOrEmpty()) return key.CanTranslate() ? key.Translate().ToString() : key;
            return ("RimNovel.UI_AlignmentName".CanTranslate() ? "RimNovel.UI_AlignmentName" : "RimNovel.UI_AlignmentLabel").Translate().ToString();
        }

        public string GetStoryAlignmentTierLabel(Pawn pawn, AlignmentTier tier, NovelDialogueDef activeDialogue = null)
        {
            if (tier == AlignmentTier.Any) return "RimNovel.Alignment_Any".Translate().ToString();
            NovelStoryDef story = FindStoryDef(pawn, activeDialogue);
            string label = tier switch
            {
                AlignmentTier.Low => story?.lowAlignmentLabel,
                AlignmentTier.Mid => story?.midAlignmentLabel,
                AlignmentTier.High => story?.highAlignmentLabel,
                _ => null
            };
            if (!label.NullOrEmpty()) return label.CanTranslate() ? label.Translate().ToString() : label;
            return (tier switch
            {
                AlignmentTier.Low => "RimNovel.Alignment_Low",
                AlignmentTier.Mid => "RimNovel.Alignment_Mid",
                AlignmentTier.High => "RimNovel.Alignment_High",
                _ => "RimNovel.Tier_Any"
            }).Translate().ToString();
        }

        public bool HasDialogueFlag(Pawn pawn, string flag) =>
            !flag.NullOrEmpty() && (GetOrInitFlags(pawn)?.Contains(flag) ?? false);

        public bool SetDialogueFlag(Pawn pawn, string flag, bool enabled = true)
        {
            if (flag.NullOrEmpty()) return false;
            List<string> list = GetOrInitFlags(pawn);
            if (list == null) return false;
            if (enabled)
            {
                if (list.Contains(flag)) return false;
                list.Add(flag);
                return true;
            }
            return list.Remove(flag);
        }

        // --- Casual Chat & Dialogue Lookup ---

        public bool CanCasualChatToday(Pawn pawn)
        {
            string key = GetStoryScopeKey(pawn);
            if (key.NullOrEmpty()) return false;
            int cooldown = FindStoryDef(pawn)?.casualCooldownDays ?? 1;
            if (cooldown <= 0 || !lastCasualDays.TryGetValue(key, out int lastDay)) return true;
            return (GenDate.DaysPassed - lastDay) >= cooldown;
        }

        public void RecordCasualChat(Pawn pawn)
        {
            string key = GetStoryScopeKey(pawn);
            if (!key.NullOrEmpty()) lastCasualDays[key] = GenDate.DaysPassed;
        }

        public NovelOverheadState GetOverheadState(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned)
                return NovelOverheadState.None;

            NovelStoryDef story = FindStoryDef(pawn);
            if (story == null)
                return NovelOverheadState.None;

            if (GetUnlockedQuestEntriesForPawn(pawn).Count > 0)
                return NovelOverheadState.MainStory;

            return CanCasualChatToday(pawn)
                ? NovelOverheadState.CasualOrSide
                : NovelOverheadState.None;
        }

        public NovelDialogueDef GetStartDialogueForPawn(Pawn pawn)
        {
            string storyName = FindStoryDef(pawn)?.defName;
            return storyName.NullOrEmpty()
                ? null
                : EditorStore.GetAllEffectiveDefs().FirstOrDefault(d => MatchesStoryDef(d, storyName) && d.nodeKind is RootHub);
        }

        public NovelDialogueDef GetRandomCasualDialogue(Pawn pawn, string topicFilter)
        {
            if (pawn == null) return null;
            string storyName = FindStoryDef(pawn)?.defName;
            if (storyName.NullOrEmpty()) return null;

            string normTopic = topicFilter == null ? null : TopicCategoryHelper.Normalize(topicFilter);
            if (normTopic != null && string.IsNullOrWhiteSpace(normTopic)) return null;

            string scope = GetStoryScopeKey(pawn);
            string cacheKey = normTopic == null ? $"{scope}_CasualPool_{storyName}" : $"{scope}_Topic_{storyName}_{normTopic}";

            bool MatchesCasual(NovelDialogueDef d) =>
                d?.nodeKind is CasualEntryNode casual &&
                casual.Matches(GetAlignment(pawn), normTopic, flag => HasDialogueFlag(pawn, flag));

            if (dailyCasualCache.TryGetValue(cacheKey, out NovelDailyRandomCache cached) &&
                cached?.day == GenDate.DaysPassed && !cached.dialogueDefName.NullOrEmpty())
            {
                NovelDialogueDef cachedDef = EditorStore.GetCompiledDialogueDef(cached.dialogueDefName);
                if (MatchesStoryDef(cachedDef, storyName) && MatchesCasual(cachedDef))
                    return cachedDef;
            }

            List<NovelDialogueDef> candidates = EditorStore.GetAllEffectiveDefs()
                .Where(d => MatchesStoryDef(d, storyName) && MatchesCasual(d))
                .ToList();
            if (candidates.NullOrEmpty()) return null;

            NovelDialogueDef picked = candidates.RandomElement();
            dailyCasualCache[cacheKey] = new NovelDailyRandomCache { day = GenDate.DaysPassed, dialogueDefName = picked.defName };
            return picked;
        }

        // --- Quest Entries & Regrant Cooldowns ---

        public void RefreshQuestEvaluations(int? currentTick = null)
        {
            int nowTick = currentTick ?? (Find.TickManager?.TicksGame ?? 0);
            lastQuestCheckTick = nowTick;
            unlockedQuestCacheByScope.Clear();
            if (Find.Maps == null) return;

            var visitedScopes = new HashSet<string>();
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn pawn in map.mapPawns?.AllPawnsSpawned ?? Enumerable.Empty<Pawn>())
                {
                    if (pawn == null || pawn.Dead || pawn.Downed) continue;
                    string storyName = FindStoryDef(pawn)?.defName;
                    if (storyName.NullOrEmpty()) continue;
                    string scope = GetStoryScopeKey(pawn);
                    if (visitedScopes.Add(scope))
                        unlockedQuestCacheByScope[scope] = EvaluateMatchesQuestEntry(pawn, storyName, nowTick);
                }
            }
        }

        public QuestEntryState GetQuestEntryState(Pawn pawn, string dialogueDefName)
        {
            string key = GetScopedDialogueKey(pawn, dialogueDefName);
            return !key.NullOrEmpty() && questEntryStates.TryGetValue(key, out QuestEntryState st) ? st : QuestEntryState.None;
        }

        public void SetQuestEntryState(Pawn pawn, string dialogueDefName, QuestEntryState state)
        {
            string key = GetScopedDialogueKey(pawn, dialogueDefName);
            if (!key.NullOrEmpty()) questEntryStates[key] = state;
        }

        public void TrackNodeQuest(Pawn pawn, string dialogueDefName, string questScriptDefName)
        {
            string key = GetScopedDialogueKey(pawn, dialogueDefName);
            if (key.NullOrEmpty() || questScriptDefName.NullOrEmpty()) return;
            if (!trackedNodeQuests.TryGetValue(key, out List<string> list))
            {
                list = new List<string>();
                trackedNodeQuests[key] = list;
            }
            if (!list.Contains(questScriptDefName)) list.Add(questScriptDefName);
        }

        public HashSet<string> GetBlockingQuests(Pawn pawn, NovelDialogueDef def)
        {
            var result = new HashSet<string>();
            if (def == null) return result;

            if (def.nodeKind is QuestEntryNode { blockIfActiveQuests: { } blocked })
                foreach (QuestScriptDef q in blocked)
                    if (!q?.defName.NullOrEmpty() == true) result.Add(q.defName);

            if (def.options != null)
                foreach (NovelDialogueOption opt in def.options)
                    if (opt?.questScriptDefName != null && !opt.questScriptDefName.defName.NullOrEmpty())
                        result.Add(opt.questScriptDefName.defName);

            string key = GetScopedDialogueKey(pawn, def.defName);
            if (!key.NullOrEmpty() && trackedNodeQuests.TryGetValue(key, out List<string> list))
                foreach (string q in list)
                    if (!q.NullOrEmpty()) result.Add(q);

            return result;
        }

        public static bool HasActiveQuest(IEnumerable<string> questScriptDefNames)
        {
            if (questScriptDefNames == null || Find.QuestManager?.QuestsListForReading == null) return false;
            var activeSet = new HashSet<string>(questScriptDefNames.Where(q => !q.NullOrEmpty()));
            return activeSet.Count > 0 && Find.QuestManager.QuestsListForReading.Any(q =>
                q != null && !q.Historical && q.root != null && activeSet.Contains(q.root.defName));
        }

        public void RecordQuestOutcome(Quest quest, QuestEndOutcome outcome)
        {
            string questName = quest?.root?.defName;
            if (questName.NullOrEmpty()) return;
            bool isSuccess = outcome == QuestEndOutcome.Success;
            bool isFail = outcome == QuestEndOutcome.Fail || outcome == QuestEndOutcome.InvalidPreAcceptance;
            if (!isSuccess && !isFail) return;

            int nowTick = Find.TickManager?.TicksGame ?? 0;
            if (!questRecords.TryGetValue(questName, out NovelQuestCompletionRecord rec))
            {
                rec = new NovelQuestCompletionRecord { questScriptDefName = questName };
                questRecords[questName] = rec;
            }
            if (isSuccess) { rec.everSucceeded = true; rec.succeededAtTick = nowTick; }
            else { rec.everFailed = true; rec.failedAtTick = nowTick; }

            foreach (var kv in trackedNodeQuests)
                if (kv.Value.Contains(questName) && !HasActiveQuest(kv.Value))
                    questEntryStates[kv.Key] = QuestEntryState.Ended;

            unlockedQuestCacheByScope.Clear();
        }

        public bool MatchesQuestEntry(Pawn pawn, NovelDialogueDef def, int? currentTick = null)
        {
            if (pawn == null || def?.nodeKind is not QuestEntryNode questNode) return false;

            int nowTick = currentTick ?? (Find.TickManager?.TicksGame ?? 0);
            HashSet<string> blocking = GetBlockingQuests(pawn, def);
            bool hasActiveBlockingQuest = blocking.Count > 0 && HasActiveQuest(blocking);

            return questNode.Matches(
                daysPassed: GenDate.DaysPassed,
                nowTick: nowTick,
                alignment: GetAlignment(pawn),
                hasActiveBlockingQuest: hasActiveBlockingQuest,
                hasFlag: flag => HasDialogueFlag(pawn, flag),
                tryGetQuestEndedTick: TryGetQuestEndedTick,
                isBlockingQuestCooldownSatisfied: IsRegrantCooldownSatisfied(GetStoryScopeKey(pawn), questNode, blocking, hasActiveBlockingQuest, nowTick));
        }

        public List<NovelDialogueDef> GetUnlockedQuestEntriesForPawn(Pawn pawn)
        {
            if (pawn == null) return new List<NovelDialogueDef>();
            string storyName = FindStoryDef(pawn)?.defName;
            if (storyName.NullOrEmpty()) return new List<NovelDialogueDef>();

            int nowTick = Find.TickManager?.TicksGame ?? 0;
            if (lastQuestCheckTick == int.MinValue || (nowTick - lastQuestCheckTick) >= QuestCheckIntervalTicks)
                RefreshQuestEvaluations(nowTick);

            string scope = GetStoryScopeKey(pawn);
            if (!unlockedQuestCacheByScope.TryGetValue(scope, out List<NovelDialogueDef> evaluated))
            {
                evaluated = EvaluateMatchesQuestEntry(pawn, storyName, nowTick);
                unlockedQuestCacheByScope[scope] = evaluated;
            }
            return evaluated;
        }

        // --- Job Handoff & Dialogue History ---

        public void RegisterJobTalk(int jobLoadID, NovelDialogueDef dialogue)
        {
            if (jobLoadID >= 0 && dialogue != null) pendingJobDialogues[jobLoadID] = dialogue;
        }

        public NovelDialogueDef ConsumeJobDialogue(int jobLoadID)
        {
            if (!pendingJobDialogues.TryGetValue(jobLoadID, out NovelDialogueDef dialogue)) return null;
            pendingJobDialogues.Remove(jobLoadID);
            return dialogue;
        }

        public List<NovelHistoryEntry> GetHistoryEntries(Pawn pawnFilter = null) =>
            pawnFilter == null ? historyEntries : historyEntries.Where(e => e.targetThingID == pawnFilter.ThingID).ToList();

        public NovelHistoryEntry RecordHistoryEntry(Pawn pawn, string speaker, string text)
        {
            if (text.NullOrEmpty()) return null;
            string targetId = pawn?.ThingID ?? string.Empty;
            string safeSpeaker = speaker ?? string.Empty;

            NovelHistoryEntry last = historyEntries.LastOrDefault();
            if (last != null && !last.isChoice && last.targetThingID == targetId &&
                last.daysPassed == GenDate.DaysPassed && last.speaker == safeSpeaker && last.text == text)
                return null;

            return AppendHistoryEntry(targetId, safeSpeaker, text, isChoice: false, pawn);
        }

        public NovelHistoryEntry RecordChoiceEntry(Pawn pawn, string initiatorName, string optionLabel) =>
            optionLabel.NullOrEmpty()
                ? null
                : AppendHistoryEntry(pawn?.ThingID ?? string.Empty, initiatorName.NullOrEmpty() ? "Player" : initiatorName, $"▶ {optionLabel}", isChoice: true, pawn);

        public void TrimHistoryToCount(int targetCount)
        {
            int clamped = Mathf.Max(0, targetCount);
            if (clamped < historyEntries.Count)
                historyEntries.RemoveRange(clamped, historyEntries.Count - clamped);
        }

        public void RemoveHistoryEntries(IEnumerable<NovelHistoryEntry> entriesToRemove)
        {
            if (entriesToRemove == null) return;
            var removeSet = new HashSet<NovelHistoryEntry>(entriesToRemove);
            if (removeSet.Count > 0) historyEntries.RemoveAll(e => removeSet.Contains(e));
        }

        // --- Private Helpers ---

        private string GetScopedDialogueKey(Pawn pawn, string dialogueDefName) =>
            (pawn == null || dialogueDefName.NullOrEmpty()) ? string.Empty : $"{GetStoryScopeKey(pawn)}::{dialogueDefName}";

        private List<string> GetOrInitFlags(Pawn pawn)
        {
            string key = GetStoryScopeKey(pawn);
            if (key.NullOrEmpty()) return null;
            if (!scopeFlags.TryGetValue(key, out List<string> list))
            {
                list = new List<string>();
                if (FindStoryDef(pawn)?.initialFlags is { } initFlags)
                    foreach (string f in initFlags)
                        if (!f.NullOrEmpty() && !list.Contains(f)) list.Add(f);
                scopeFlags[key] = list;
            }
            return list;
        }

        private List<NovelDialogueDef> EvaluateMatchesQuestEntry(Pawn pawn, string storyDefName, int nowTick) =>
            EditorStore.GetAllEffectiveDefs()
                .Where(d => MatchesStoryDef(d, storyDefName) && d.nodeKind is QuestEntryNode && MatchesQuestEntry(pawn, d, nowTick))
                .ToList();

        private bool IsRegrantCooldownSatisfied(
            string scopeKey,
            QuestEntryNode questNode,
            IEnumerable<string> blockingQuestDefNames,
            bool hasActiveBlockingQuest,
            int nowTick)
        {
            if (questNode == null || blockingQuestDefNames == null || hasActiveBlockingQuest) return true;

            foreach (string qDefName in blockingQuestDefNames)
            {
                if (qDefName.NullOrEmpty() || !questRecords.TryGetValue(qDefName, out NovelQuestCompletionRecord rec))
                    continue;

                bool hasSucc = rec.everSucceeded && rec.succeededAtTick >= 0;
                bool hasFail = rec.everFailed && rec.failedAtTick >= 0;
                if (!hasSucc && !hasFail) continue;

                bool latestIsSuccess = !hasFail || (hasSucc && rec.succeededAtTick >= rec.failedAtTick);
                if (!(latestIsSuccess ? questNode.grantAgainIfActiveQuestsOnSuccess : questNode.grantAgainIfActiveQuestsOnFailure))
                    return false;

                int endedTick = latestIsSuccess ? rec.succeededAtTick : rec.failedAtTick;
                FloatRange range = latestIsSuccess ? questNode.daysUntilGrantAgainOnSuccess : questNode.daysUntilGrantAgainOnFailure;
                string outcomeTag = latestIsSuccess ? "Succ" : "Fail";

                float min = Mathf.Max(0f, range.min);
                float max = Mathf.Max(min, range.max);
                float rolledDays;
                if (Mathf.Approximately(min, max))
                {
                    rolledDays = min;
                }
                else
                {
                    string cacheKey = $"{scopeKey}::{qDefName}::{outcomeTag}::{endedTick}";
                    if (!regrantCooldownDaysCache.TryGetValue(cacheKey, out rolledDays))
                    {
                        rolledDays = Rand.RangeInclusive(Mathf.FloorToInt(min), Mathf.CeilToInt(max));
                        regrantCooldownDaysCache[cacheKey] = rolledDays;
                    }
                }

                if ((nowTick - endedTick) < Mathf.RoundToInt(rolledDays * GenDate.TicksPerDay))
                    return false;
            }

            return true;
        }

        private (bool found, int endedTick) TryGetQuestEndedTick(string questScriptDefName, bool requireSuccess)
        {
            if (questScriptDefName.NullOrEmpty()) return (false, -1);

            if (questRecords.TryGetValue(questScriptDefName, out NovelQuestCompletionRecord rec))
            {
                if (requireSuccess && rec.everSucceeded && rec.succeededAtTick >= 0) return (true, rec.succeededAtTick);
                if (!requireSuccess && rec.everFailed && rec.failedAtTick >= 0) return (true, rec.failedAtTick);
            }

            QuestState targetState = requireSuccess ? QuestState.EndedSuccess : QuestState.EndedFailed;
            Quest q = Find.QuestManager?.QuestsListForReading?.FirstOrDefault(x => x?.root?.defName == questScriptDefName && x.State == targetState);
            if (q == null) return (false, -1);

            int endedTick = q.cleanupTick > 0 ? q.cleanupTick : (Find.TickManager?.TicksGame ?? 0);
            questRecords[questScriptDefName] = new NovelQuestCompletionRecord
            {
                questScriptDefName = questScriptDefName,
                everSucceeded = requireSuccess,
                succeededAtTick = requireSuccess ? endedTick : -1,
                everFailed = !requireSuccess,
                failedAtTick = !requireSuccess ? endedTick : -1
            };
            return (true, endedTick);
        }

        private NovelHistoryEntry AppendHistoryEntry(string targetId, string speaker, string text, bool isChoice, Pawn pawn)
        {
            Map map = pawn?.Map ?? Find.CurrentMap;
            Vector2 coords = map != null && Find.WorldGrid != null ? Find.WorldGrid.LongLatOf(map.Tile) : Vector2.zero;
            historyEntries.Add(new NovelHistoryEntry
            {
                targetThingID = targetId,
                daysPassed = GenDate.DaysPassed,
                dateLabel = GenDate.DateReadoutStringAt(Find.TickManager?.TicksAbs ?? 0L, coords),
                speaker = speaker,
                text = text,
                isChoice = isChoice
            });
            return historyEntries[historyEntries.Count - 1];
        }
    }
}
