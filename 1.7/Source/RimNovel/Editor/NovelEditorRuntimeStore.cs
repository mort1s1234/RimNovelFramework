using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    public class NovelEditorRuntimeStore : IExposable
    {
        public void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                GlobalNovelAuthoringStore.EnsureStoryDefsForAllNodes();
                ApplyTargetsToWorldPawns();
            }
        }

        // --- Def Lookup & Pawn Sync ---

        public NovelStoryDef GetCompiledStoryDef(string storyDefName) =>
            storyDefName.NullOrEmpty()
                ? null
                : (GlobalNovelAuthoringStore.StoryDefs.FirstOrDefault(s => s != null && s.defName == storyDefName)
                    ?? DefDatabase<NovelStoryDef>.GetNamedSilentFail(storyDefName));

        public NovelDialogueDef GetCompiledDialogueDef(string defName) =>
            defName.NullOrEmpty()
                ? null
                : (GlobalNovelAuthoringStore.Nodes.FirstOrDefault(n => n?.dialogue?.defName == defName)?.dialogue
                    ?? DefDatabase<NovelDialogueDef>.GetNamedSilentFail(defName));

        public IEnumerable<NovelDialogueDef> GetAllEffectiveDefs()
        {
            var merged = new Dictionary<string, NovelDialogueDef>();
            foreach (NovelDialogueDef def in DefDatabase<NovelDialogueDef>.AllDefsListForReading)
                if (def != null && !def.defName.NullOrEmpty()) merged[def.defName] = def;
            foreach (NovelEditorNode node in GlobalNovelAuthoringStore.Nodes)
            {
                NovelDialogueDef def = node?.dialogue;
                if (def != null && !def.defName.NullOrEmpty()) merged[def.defName] = def;
            }
            return merged.Values;
        }

        public void ApplyTargetsToWorldPawns(WorldComponent_NovelTracker tracker = null)
        {
            tracker ??= Find.World?.GetComponent<WorldComponent_NovelTracker>();
            if (tracker == null || Find.Maps == null) return;
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn pawn in map.mapPawns?.AllPawnsSpawned ?? Enumerable.Empty<Pawn>())
                {
                    NovelStoryDef story = tracker.FindStoryDef(pawn);
                    if (story == null) continue;

                    float storyDefault = GetCompiledStoryDef(story.defName)?.initialAlignment ?? story.initialAlignment;
                    tracker.GetAlignment(pawn, storyDefault);
                }
            }
        }

        // --- XML Def Importer ---

        public void ImportExistingDefsIntoEditor(string filterStoryDefName = null, bool overwriteExisting = true)
        {
            string filter = filterStoryDefName?.Trim();

            foreach (NovelStoryDef s in DefDatabase<NovelStoryDef>.AllDefsListForReading)
            {
                if (s == null || s.defName.NullOrEmpty() || !MatchesFilter(s.defName, filter)) continue;
                UpsertImportedItem(GlobalNovelAuthoringStore.StoryDefs, s, x => x?.defName, overwriteExisting);
            }

            foreach (NovelDialogueDef d in DefDatabase<NovelDialogueDef>.AllDefsListForReading)
            {
                if (d == null || d.defName.NullOrEmpty() || d.storyDefName.NullOrEmpty() || !MatchesFilter(d.storyDefName, filter)) continue;
                NovelEditorNode existingNode = GlobalNovelAuthoringStore.Nodes.FirstOrDefault(n => n?.dialogue?.defName == d.defName);
                if (existingNode != null)
                {
                    if (overwriteExisting) existingNode.dialogue = d;
                    continue;
                }
                GlobalNovelAuthoringStore.GetOrCreateStoryDef(d.storyDefName);
                int count = GlobalNovelAuthoringStore.Nodes.Count(n => n?.dialogue?.storyDefName == d.storyDefName);
                GlobalNovelAuthoringStore.Nodes.Add(new NovelEditorNode
                {
                    webPosition = new Vector2(48f + count * 275f, 48f),
                    dialogue = d
                });
            }

            ImportSimpleDefs(GlobalNovelAuthoringStore.GreetingDefs, DefDatabase<NovelGreetingDef>.AllDefsListForReading, g => g?.defName, g => g?.storyDefName, filter, overwriteExisting);
            ImportSimpleDefs(GlobalNovelAuthoringStore.ReactionDefs, DefDatabase<NovelReactionDef>.AllDefsListForReading, r => r?.defName, r => r?.storyDefName, filter, overwriteExisting);
        }

        private static void ImportSimpleDefs<TDef>(
            List<TDef> targetList,
            IEnumerable<TDef> sourceDefs,
            Func<TDef, string> getDefName,
            Func<TDef, string> getStoryDefName,
            string filter,
            bool overwriteExisting) where TDef : Def
        {
            foreach (TDef item in sourceDefs)
            {
                string defName = getDefName(item);
                string storyName = getStoryDefName(item);
                if (item == null || defName.NullOrEmpty() || storyName.NullOrEmpty() || !MatchesFilter(storyName, filter)) continue;

                GlobalNovelAuthoringStore.GetOrCreateStoryDef(storyName);
                UpsertImportedItem(targetList, item, getDefName, overwriteExisting);
            }
        }

        private static bool MatchesFilter(string candidate, string filter) =>
            filter.NullOrEmpty() || string.Equals(candidate, filter, StringComparison.Ordinal);

        private static void UpsertImportedItem<T>(List<T> list, T item, Func<T, string> getKey, bool overwriteExisting)
        {
            string key = getKey(item);
            int idx = list.FindIndex(x => x != null && getKey(x) == key);
            if (idx >= 0)
            {
                if (overwriteExisting) list[idx] = item;
            }
            else
            {
                list.Add(item);
            }
        }
    }
}
