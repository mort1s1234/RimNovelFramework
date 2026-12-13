using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Verse;

namespace RimNovelFramework
{
    // Session cache and editor state store; XML Defs remain the authoritative schema.
    public static class GlobalNovelAuthoringStore
    {
        public static List<NovelStoryDef> StoryDefs = new List<NovelStoryDef>();
        public static List<NovelEditorNode> Nodes = new List<NovelEditorNode>();
        public static List<NovelGreetingDef> GreetingDefs = new List<NovelGreetingDef>();
        public static List<NovelReactionDef> ReactionDefs = new List<NovelReactionDef>();

        // --- Persistence & Seeding ---

        public static void LoadFromDisk()
        {
            if (Scribe.mode != LoadSaveMode.Inactive) return;
            string path = GetStorageFilePath();
            if (File.Exists(path))
            {
                try
                {
                    Scribe.loader.InitLoading(path);
                    try { LookCollections(); }
                    finally { Scribe.loader.FinalizeLoading(); }
                }
                catch (Exception ex)
                {
                    Log.Warning($"[RimNovelFramework] Failed loading global story library: {ex.Message}");
                }
            }

            Normalize();
            SeedDefaultsIfEmpty();
            EnsureStoryDefsForAllNodes();
        }

        public static void SaveToDisk()
        {
            if (Scribe.mode != LoadSaveMode.Inactive) return;
            try
            {
                Normalize();
                EnsureStoryDefsForAllNodes();

                string path = GetStorageFilePath();
                Scribe.saver.InitSaving(path, "RimNovelGlobalLibrary");
                try { LookCollections(); }
                finally { Scribe.saver.FinalizeSaving(); }
            }
            catch (Exception ex)
            {
                Log.Error($"[RimNovelFramework] Failed saving global story library: {ex.Message}");
            }
        }

        public static void SeedDefaultsIfEmpty()
        {
            Normalize();
            const string defaultStory = "DefaultStory";
            if (StoryDefs.Count == 0)
            {
                StoryDefs.Add(new NovelStoryDef
                {
                    defName             = defaultStory,
                    alignmentLabel      = "RimNovel.Alignment_Label",
                    lowAlignmentLabel   = "RimNovel.Alignment_Low",
                    midAlignmentLabel   = "RimNovel.Alignment_Mid",
                    highAlignmentLabel  = "RimNovel.Alignment_High",
                    lowAlignmentMax     = -30f,
                    highAlignmentMin    = 30f,
                    casualCooldownDays  = 1
                });
            }
            if (GreetingDefs.Count == 0)
            {
                GreetingDefs.Add(new NovelGreetingDef
                {
                    defName         = $"{defaultStory}_DefaultGreetings",
                    storyDefName    = defaultStory,
                    greetings       = new List<NovelGreetingEntry>
                    {
                        new NovelGreetingEntry
                        {
                            textKey = "{TARGET} observes {PAWN} calmly under {Settlement_Weather} ({Settlement_Tmp}°C).",
                            alignmentRange = new FloatRange(-100f, 100f)
                        }
                    }
                });
            }
            if (ReactionDefs.Count == 0)
            {
                ReactionDefs.Add(new NovelReactionDef
                {
                    defName         = $"{defaultStory}_Reaction",
                    storyDefName    = defaultStory,
                    reactions       = new List<NovelReactionEntry>
                    {
                        new NovelReactionEntry
                        {
                            triggerType = NovelReactionTriggerType.ColonistInjured,
                            cooldownTicks = 2500
                        }
                    }
                });
            }
        }

        private static string GetStorageFilePath()
        {
            string dir = Path.Combine(GenFilePaths.SaveDataFolderPath, "RimNovelFramework", "GlobalStories");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "GlobalStoryLibrary.xml");
        }

        private static void LookCollections()
        {
            Scribe_Collections.Look(ref StoryDefs, "storyDefs", LookMode.Deep);
            Scribe_Collections.Look(ref Nodes, "nodes", LookMode.Deep);
            Scribe_Collections.Look(ref GreetingDefs, "greetingDefs", LookMode.Deep);
            Scribe_Collections.Look(ref ReactionDefs, "reactionDefs", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
                ResolveLoadedReferences();
        }

        private static void ResolveLoadedReferences()
        {
            CleanList(ref StoryDefs, s => s.EnsureDefaults());

            Nodes ??= new List<NovelEditorNode>();
            foreach (NovelEditorNode node in Nodes)
            {
                if (node == null) continue;
                node.dialogue ??= new NovelDialogueDef();

                if (!node.dialogue.defName.NullOrEmpty())
                {
                    NovelDialogueDef dbDef = DefDatabase<NovelDialogueDef>.GetNamedSilentFail(node.dialogue.defName);
                    if (dbDef != null)
                    {
                        bool hasPersistedContent = !node.dialogue.storyDefName.NullOrEmpty()
                            || (node.dialogue.lines != null && node.dialogue.lines.Count > 0)
                            || (node.dialogue.options != null && node.dialogue.options.Count > 0);
                        if (!hasPersistedContent)
                            node.dialogue = dbDef;
                    }
                }

                node.SyncDialogueReference(node.dialogue);
            }

            CleanList(ref GreetingDefs, g => g.greetings ??= new List<NovelGreetingEntry>());
            CleanList(ref ReactionDefs, r => r.reactions ??= new List<NovelReactionEntry>());
        }

        // --- StoryDef & Node Management ---

        public static List<string> GetAllStoryDefNames() =>
            StoryDefs.Select(s => s?.defName)
                .Concat(Nodes.Select(n => n?.dialogue?.storyDefName))
                .Concat(GreetingDefs.Select(g => g?.storyDefName))
                .Concat(ReactionDefs.Select(r => r?.storyDefName))
                .Concat(DefDatabase<NovelStoryDef>.AllDefsListForReading.Select(s => s?.defName))
                .Where(d => !d.NullOrEmpty())
                .Distinct()
                .ToList();

        public static List<NovelEditorNode> GetNodesForStory(string storyDefName)
        {
            string target = storyDefName?.Trim();
            if (string.IsNullOrEmpty(target)) return new List<NovelEditorNode>();
            return Nodes
                .Where(n => n?.dialogue != null && string.Equals(n.dialogue.storyDefName?.Trim(), target, StringComparison.Ordinal))
                .ToList();
        }

        public static NovelStoryDef GetOrCreateStoryDef(string storyDefName)
        {
            string clean = storyDefName?.Trim();
            if (clean.NullOrEmpty()) return null;

            NovelStoryDef story = StoryDefs.FirstOrDefault(s => s != null && s.defName == clean);
            if (story == null)
            {
                story = DefDatabase<NovelStoryDef>.GetNamedSilentFail(clean)
                    ?? new NovelStoryDef { defName = clean, label = clean };
                StoryDefs.Add(story);
            }

            story.EnsureDefaults();
            return story;
        }

        public static void EnsureStoryDefsForAllNodes()
        {
            foreach (string storyName in Nodes.Select(n => n?.dialogue?.storyDefName).Where(s => !s.NullOrEmpty()).Distinct())
                if (!StoryDefs.Any(s => s != null && s.defName == storyName))
                    StoryDefs.Add(new NovelStoryDef { defName = storyName, label = storyName });
        }

        public static void RenameStoryDefName(string oldDefName, string rawNewDefName)
        {
            string newDefName = rawNewDefName?.Trim();
            if (oldDefName.NullOrEmpty() || string.IsNullOrEmpty(newDefName) || oldDefName == newDefName) return;

            bool targetExists = StoryDefs.Any(s => s != null && s.defName == newDefName);
            for (int i = StoryDefs.Count - 1; i >= 0; i--)
            {
                if (StoryDefs[i]?.defName != oldDefName) continue;
                if (targetExists) StoryDefs.RemoveAt(i);
                else
                {
                    StoryDefs[i].defName = newDefName;
                    if (StoryDefs[i].fixedName.NullOrEmpty())
                        StoryDefs[i].label = newDefName;
                }
            }

            foreach (NovelEditorNode n in Nodes.Where(x => x?.dialogue?.storyDefName == oldDefName))
                n.dialogue.storyDefName = newDefName;
            foreach (NovelGreetingDef g in GreetingDefs.Where(x => x != null && x.storyDefName == oldDefName))
                g.storyDefName = newDefName;
            foreach (NovelReactionDef r in ReactionDefs.Where(x => x != null && x.storyDefName == oldDefName))
                r.storyDefName = newDefName;
        }

        public static void DeleteStoryDefCompletely(string storyDefToDelete)
        {
            if (storyDefToDelete.NullOrEmpty()) return;

            StoryDefs.RemoveAll(s => s != null && s.defName == storyDefToDelete);
            Nodes.RemoveAll(n => n?.dialogue != null && n.dialogue.storyDefName == storyDefToDelete);
            GreetingDefs.RemoveAll(g => g != null && g.storyDefName == storyDefToDelete);
            ReactionDefs.RemoveAll(r => r != null && r.storyDefName == storyDefToDelete);

            SeedDefaultsIfEmpty();
            EnsureStoryDefsForAllNodes();
        }

        // --- XML Export ---

        public static string ExportStoryPackageToXml(string storyDefName, bool includeGreetingDefs = true, bool includeReactionDefs = true)
        {
            string target = storyDefName?.Trim();
            if (string.IsNullOrEmpty(target)) return string.Empty;

            Normalize();
            EnsureStoryDefsForAllNodes();

            NovelStoryDef story = StoryDefs.FirstOrDefault(s => s != null && s.defName == target)
                ?? DefDatabase<NovelStoryDef>.GetNamedSilentFail(target);
            List<NovelEditorNode> storyNodes = GetNodesForStory(target);

            string storyFilePath = Path.Combine(NovelXmlExporter.GetExportDirectoryPath(), $"{NovelXmlExporter.SanitizeFileName(target)}.xml");
            File.WriteAllText(storyFilePath, NovelXmlExporter.BuildXmlForNodes(storyNodes, story: story), new UTF8Encoding(true));

            if (includeGreetingDefs)
            {
                IEnumerable<NovelGreetingDef> matchedGreetings = GreetingDefs
                    .Where(p => p != null && string.Equals(p.storyDefName?.Trim(), target, StringComparison.Ordinal));
                NovelGreetingDefExporter.ExportAllToFiles(matchedGreetings);
            }

            if (includeReactionDefs)
            {
                IEnumerable<NovelReactionDef> matchedReactions = ReactionDefs
                    .Where(r => r != null && string.Equals(r.storyDefName?.Trim(), target, StringComparison.Ordinal));
                NovelReactionDefExporter.ExportAllToFiles(matchedReactions);
            }

            return storyFilePath;
        }

        private static void CleanList<T>(ref List<T> list, Action<T> onValid = null) where T : class
        {
            list ??= new List<T>();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] == null) list.RemoveAt(i);
                else onValid?.Invoke(list[i]);
            }
        }

        private static void Normalize()
        {
            CleanList(ref StoryDefs, NormalizeStory);

            Nodes ??= new List<NovelEditorNode>();
            foreach (NovelEditorNode n in Nodes)
            {
                if (n == null) continue;
                n.dialogue ??= new NovelDialogueDef();
                NormalizeDialogue(n.dialogue);
            }

            CleanList(ref GreetingDefs, g => g.greetings ??= new List<NovelGreetingEntry>());
            CleanList(ref ReactionDefs, r => r.reactions ??= new List<NovelReactionEntry>());
        }

        private static void NormalizeStory(NovelStoryDef story)
        {
            string trimmedName = story.defName?.Trim();
            if (!trimmedName.NullOrEmpty()) story.defName = trimmedName;
            story.fixedName = story.fixedName?.Trim();
            story.defaultPortraitPath = story.defaultPortraitPath?.Trim();
            story.lowAlignmentPortraitPath = story.lowAlignmentPortraitPath?.Trim();
            story.highAlignmentPortraitPath = story.highAlignmentPortraitPath?.Trim();
            story.casualCooldownDays = Math.Max(0, story.casualCooldownDays);
            story.EnsureDefaults();
        }

        private static void NormalizeDialogue(NovelDialogueDef dialogue)
        {
            dialogue.EnsureDefaults();
            foreach (NovelDialogueLine line in dialogue.lines)
            {
                if (line == null) continue;
                line.fixedName = line.fixedName?.Trim();
                line.portraitPath = line.portraitPath?.Trim();
                line.lowAlignmentPortraitPath = line.lowAlignmentPortraitPath?.Trim();
                line.highAlignmentPortraitPath = line.highAlignmentPortraitPath?.Trim();
            }
        }
    }
}
