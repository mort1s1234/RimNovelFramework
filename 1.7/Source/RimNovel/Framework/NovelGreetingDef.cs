using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Verse;

namespace RimNovelFramework
{
    public class NovelGreetingDef : Def, IExposable
    {
        public string storyDefName = string.Empty;
        public List<NovelGreetingEntry> greetings = new List<NovelGreetingEntry>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref defName, "defName");
            Scribe_Values.Look(ref storyDefName, "storyDefName", string.Empty);
            Scribe_Collections.Look(ref greetings, "greetings", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
                greetings ??= new List<NovelGreetingEntry>();
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string err in base.ConfigErrors())
                yield return err;

            if (storyDefName.NullOrEmpty())
                yield return $"[RimNovelFramework] NovelGreetingDef '{defName}' has empty <storyDefName>.";
            else if (DefDatabase<NovelStoryDef>.GetNamedSilentFail(storyDefName) == null)
                yield return $"[RimNovelFramework] NovelGreetingDef '{defName}' references missing NovelStoryDef '{storyDefName}'.";

            if (greetings == null) yield break;

            for (int i = 0; i < greetings.Count; i++)
            {
                NovelGreetingEntry entry = greetings[i];
                if (entry != null && entry.alignmentRange.min > entry.alignmentRange.max)
                    yield return $"[RimNovelFramework] NovelGreetingDef '{defName}' greeting[{i}] has invalid alignmentRange ({entry.alignmentRange}).";
            }
        }
    }

    public class NovelGreetingEntry : IExposable
    {
        public string textKey = string.Empty;
        public FloatRange alignmentRange = new FloatRange(-100f, 100f);

        public void ExposeData()
        {
            Scribe_Values.Look(ref textKey, "textKey", string.Empty);
            Scribe_Values.Look(ref alignmentRange, "alignmentRange", new FloatRange(-100f, 100f));
        }
    }

    public static class NovelGreetingResolver
    {
        private static readonly string[] DefaultFallbackGreetings =
        {
            "{TARGET} nods to {PAWN}.",
            "{TARGET} looks toward {PAWN} and waits.",
            "{PAWN} catches up with {TARGET}."
        };

        public static string PickGreeting(string storyDefName, float alignment, ref string lastPickedText)
        {
            List<string> candidates = CollectMatchingGreetings(storyDefName, alignment);
            if (candidates.Count == 0)
                candidates.AddRange(DefaultFallbackGreetings);

            // Avoid repeating the immediately preceding greeting when alternatives exist.
            string previousText = lastPickedText;
            List<string> filtered = candidates.Count > 1
                ? candidates.Where(c => c != previousText).ToList()
                : candidates;

            string chosen = (filtered.Count > 0 ? filtered : candidates).RandomElement();
            lastPickedText = chosen;
            return chosen;
        }

        private static List<string> CollectMatchingGreetings(string storyDefName, float alignment)
        {
            var candidates = new List<string>();
            if (storyDefName.NullOrEmpty()) return candidates;

            IEnumerable<NovelGreetingDef> allDefs =
                (GlobalNovelAuthoringStore.GreetingDefs ?? Enumerable.Empty<NovelGreetingDef>())
                .Concat(DefDatabase<NovelGreetingDef>.AllDefsListForReading ?? Enumerable.Empty<NovelGreetingDef>());

            foreach (NovelGreetingDef def in allDefs)
            {
                if (def?.greetings == null || def.storyDefName != storyDefName) continue;

                foreach (NovelGreetingEntry entry in def.greetings)
                {
                    if (entry != null && !entry.textKey.NullOrEmpty() && entry.alignmentRange.Includes(alignment))
                        candidates.Add(entry.textKey.CanTranslate() ? entry.textKey.Translate().ToString() : entry.textKey);
                }
            }

            return candidates;
        }
    }

    public static class NovelGreetingDefExporter
    {
        public static string GetGreetingDefsExportDirectory()
        {
            string dir = Path.Combine(NovelXmlExporter.GetExportDirectoryPath(), "GreetingDefs");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string ExportToFile(NovelGreetingDef def)
        {
            ArgumentNullException.ThrowIfNull(def);

            string safeDefName = NovelXmlExporter.SanitizeFileName(def.defName, "CustomGreetingDef");
            string filePath = Path.Combine(GetGreetingDefsExportDirectory(), $"{safeDefName}.xml");
            File.WriteAllText(filePath, BuildXmlForGreeting(def), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            return filePath;
        }

        public static int ExportAllToFiles(IEnumerable<NovelGreetingDef> defs)
        {
            if (defs == null) return 0;

            int count = 0;
            foreach (NovelGreetingDef def in defs)
            {
                if (def == null) continue;
                ExportToFile(def);
                count++;
            }
            return count;
        }

        public static string BuildXmlForGreeting(NovelGreetingDef def)
        {
            string effectiveDefName = string.IsNullOrWhiteSpace(def.defName) ? "CustomGreetingDef" : def.defName.Trim();
            string effectiveStoryDefName = string.IsNullOrWhiteSpace(def.storyDefName) ? string.Empty : def.storyDefName.Trim();

            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\" ?>");
            sb.AppendLine("<Defs>");
            sb.AppendLine("  <RimNovelFramework.NovelGreetingDef>");
            sb.AppendLine($"    <defName>{NovelXmlExporter.EscapeXml(effectiveDefName)}</defName>");
            sb.AppendLine($"    <storyDefName>{NovelXmlExporter.EscapeXml(effectiveStoryDefName)}</storyDefName>");
            AppendGreetingsXml(sb, def.greetings);
            sb.AppendLine("  </RimNovelFramework.NovelGreetingDef>");
            sb.AppendLine("</Defs>");
            return sb.ToString();
        }

        private static void AppendGreetingsXml(StringBuilder sb, List<NovelGreetingEntry> greetings)
        {
            if (greetings == null || greetings.Count == 0) return;

            sb.AppendLine("    <greetings>");
            foreach (NovelGreetingEntry entry in greetings)
            {
                if (entry == null) continue;
                sb.AppendLine("      <li>");
                sb.AppendLine($"        <textKey>{NovelXmlExporter.EscapeXml(entry.textKey ?? string.Empty)}</textKey>");
                sb.AppendLine($"        <alignmentRange>{entry.alignmentRange.min:0.##}~{entry.alignmentRange.max:0.##}</alignmentRange>");
                sb.AppendLine("      </li>");
            }
            sb.AppendLine("    </greetings>");
        }
    }
}
