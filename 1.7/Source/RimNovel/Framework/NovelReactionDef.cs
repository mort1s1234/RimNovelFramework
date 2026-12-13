using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using Verse;

namespace RimNovelFramework
{
    public enum NovelReactionTriggerType { ColonistInjured, ColonistDied, OnIncidentFired, OnQuestFired, OnQuestActive, OnQuestSucceed, OnQuestFail }

    public class NovelReactionDef : Def, IExposable
    {
        public string storyDefName = string.Empty;
        public string fixedName = string.Empty;
        public bool requireStoryPawn = true;
        public List<NovelReactionEntry> reactions = new List<NovelReactionEntry>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref defName, "defName");
            Scribe_Values.Look(ref storyDefName, "storyDefName", string.Empty);
            Scribe_Values.Look(ref fixedName, "fixedName", string.Empty);
            Scribe_Values.Look(ref requireStoryPawn, "requireStoryPawn", true);
            Scribe_Collections.Look(ref reactions, "reactions", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                reactions ??= new List<NovelReactionEntry>();
                foreach (NovelReactionEntry entry in reactions)
                    entry?.EnsureDefaults();
            }
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string err in base.ConfigErrors())
                yield return err;

            if (storyDefName.NullOrEmpty())
                yield return $"[RimNovelFramework] NovelReactionDef '{defName}' has empty <storyDefName>.";
            else if (DefDatabase<NovelStoryDef>.GetNamedSilentFail(storyDefName) == null)
                yield return $"[RimNovelFramework] NovelReactionDef '{defName}' references missing NovelStoryDef '{storyDefName}'.";

            if (reactions == null) yield break;

            for (int i = 0; i < reactions.Count; i++)
            {
                NovelReactionEntry entry = reactions[i];
                if (entry == null) continue;

                if (entry.alignmentRange.min > entry.alignmentRange.max)
                    yield return $"[RimNovelFramework] NovelReactionDef '{defName}' reaction[{i}] has invalid alignmentRange ({entry.alignmentRange}).";

                if (entry.incidentCategoryDef != null)
                {
                    for (int j = 0; j < entry.incidentCategoryDef.Count; j++)
                    {
                        if (entry.incidentCategoryDef[j] == null)
                            yield return $"[RimNovelFramework] NovelReactionDef '{defName}' reaction[{i}] has null incidentCategoryDef[{j}].";
                    }
                }

                if (entry.questScriptDefName != null)
                {
                    for (int j = 0; j < entry.questScriptDefName.Count; j++)
                    {
                        if (entry.questScriptDefName[j] == null)
                            yield return $"[RimNovelFramework] NovelReactionDef '{defName}' reaction[{i}] has null questScriptDefName[{j}].";
                    }
                }

                if (entry.cooldownTicks < 0)
                    yield return $"[RimNovelFramework] NovelReactionDef '{defName}' reaction[{i}] has negative cooldownTicks ({entry.cooldownTicks}).";
            }
        }
    }

    public class NovelReactionEntry : IExposable
    {
        public string textKey = string.Empty;
        public FloatRange alignmentRange = new FloatRange(-100f, 100f);

        public string portraitPath;
        public string voiceClipPath;

        public int cooldownTicks = 2500;

        public NovelReactionTriggerType triggerType = NovelReactionTriggerType.OnIncidentFired;
        public List<IncidentCategoryDef> incidentCategoryDef = new List<IncidentCategoryDef>();
        public List<QuestScriptDef> questScriptDefName = new List<QuestScriptDef>();

        public void EnsureDefaults()
        {
            incidentCategoryDef ??= new List<IncidentCategoryDef>();
            questScriptDefName ??= new List<QuestScriptDef>();
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref textKey, "textKey", string.Empty);
            Scribe_Values.Look(ref alignmentRange, "alignmentRange", new FloatRange(-100f, 100f));
            Scribe_Values.Look(ref portraitPath, "portraitPath");
            Scribe_Values.Look(ref voiceClipPath, "voiceClipPath");
            Scribe_Values.Look(ref cooldownTicks, "cooldownTicks", 2500);
            Scribe_Values.Look(ref triggerType, "triggerType", NovelReactionTriggerType.OnIncidentFired);
            Scribe_Collections.Look(ref incidentCategoryDef, "incidentCategoryDef", LookMode.Def);
            Scribe_Collections.Look(ref questScriptDefName, "questScriptDefName", LookMode.Def);

            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
                EnsureDefaults();
        }
    }

    public static class NovelReactionDefExporter
    {
        public static string GetReactionDefsExportDirectory()
        {
            string dir = Path.Combine(NovelXmlExporter.GetExportDirectoryPath(), "ReactionDefs");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string ExportToFile(NovelReactionDef def)
        {
            ArgumentNullException.ThrowIfNull(def);

            string safeDefName = NovelXmlExporter.SanitizeFileName(def.defName, "CustomReactionDef");
            string filePath = Path.Combine(GetReactionDefsExportDirectory(), $"{safeDefName}.xml");
            File.WriteAllText(filePath, BuildXmlForReaction(def), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            return filePath;
        }

        public static int ExportAllToFiles(IEnumerable<NovelReactionDef> defs)
        {
            if (defs == null) return 0;

            int count = 0;
            foreach (NovelReactionDef def in defs)
            {
                if (def == null) continue;
                ExportToFile(def);
                count++;
            }
            return count;
        }

        public static string BuildXmlForReaction(NovelReactionDef def)
        {
            string effectiveDefName = string.IsNullOrWhiteSpace(def.defName) ? "CustomReactionDef" : def.defName.Trim();
            string effectiveStoryDefName = string.IsNullOrWhiteSpace(def.storyDefName) ? string.Empty : def.storyDefName.Trim();
            string effectiveFixedName = def.fixedName?.Trim();

            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\" ?>");
            sb.AppendLine("<Defs>");
            sb.AppendLine("  <RimNovelFramework.NovelReactionDef>");
            sb.AppendLine($"    <defName>{NovelXmlExporter.EscapeXml(effectiveDefName)}</defName>");
            sb.AppendLine($"    <storyDefName>{NovelXmlExporter.EscapeXml(effectiveStoryDefName)}</storyDefName>");
            if (!effectiveFixedName.NullOrEmpty())
                sb.AppendLine($"    <fixedName>{NovelXmlExporter.EscapeXml(effectiveFixedName)}</fixedName>");
            sb.AppendLine($"    <requireStoryPawn>{(def.requireStoryPawn ? "true" : "false")}</requireStoryPawn>");
            AppendReactionsXml(sb, def.reactions);
            sb.AppendLine("  </RimNovelFramework.NovelReactionDef>");
            sb.AppendLine("</Defs>");
            return sb.ToString();
        }

        private static void AppendReactionsXml(StringBuilder sb, List<NovelReactionEntry> reactions)
        {
            if (reactions == null || reactions.Count == 0) return;

            sb.AppendLine("    <reactions>");
            foreach (NovelReactionEntry entry in reactions)
            {
                if (entry == null) continue;
                bool questType = entry.triggerType == NovelReactionTriggerType.OnQuestFired || entry.triggerType == NovelReactionTriggerType.OnQuestActive ||
                                 entry.triggerType == NovelReactionTriggerType.OnQuestSucceed || entry.triggerType == NovelReactionTriggerType.OnQuestFail;

                sb.AppendLine("      <li>");
                sb.AppendLine($"        <textKey>{NovelXmlExporter.EscapeXml(entry.textKey ?? string.Empty)}</textKey>");
                sb.AppendLine($"        <alignmentRange>{entry.alignmentRange.min:0.##}~{entry.alignmentRange.max:0.##}</alignmentRange>");
                if (!entry.portraitPath.NullOrEmpty())
                    sb.AppendLine($"        <portraitPath>{NovelXmlExporter.EscapeXml(entry.portraitPath.Trim())}</portraitPath>");
                if (!entry.voiceClipPath.NullOrEmpty())
                    sb.AppendLine($"        <voiceClipPath>{NovelXmlExporter.EscapeXml(entry.voiceClipPath.Trim())}</voiceClipPath>");
                sb.AppendLine($"        <cooldownTicks>{Math.Max(0, entry.cooldownTicks)}</cooldownTicks>");
                sb.AppendLine($"        <triggerType>{NovelXmlExporter.EscapeXml(entry.triggerType.ToString())}</triggerType>");

                if (entry.triggerType == NovelReactionTriggerType.OnIncidentFired && entry.incidentCategoryDef != null)
                {
                    foreach (string defName in entry.incidentCategoryDef.Select(d => d?.defName).Where(n => !n.NullOrEmpty()))
                        sb.AppendLine($"        <incidentCategoryDef>{NovelXmlExporter.EscapeXml(defName.Trim())}</incidentCategoryDef>");
                }

                if (questType && entry.questScriptDefName != null)
                {
                    foreach (string defName in entry.questScriptDefName.Select(d => d?.defName).Where(n => !n.NullOrEmpty()))
                        sb.AppendLine($"        <questScriptDefName>{NovelXmlExporter.EscapeXml(defName.Trim())}</questScriptDefName>");
                }

                sb.AppendLine("      </li>");
            }
            sb.AppendLine("    </reactions>");
        }
    }
}
