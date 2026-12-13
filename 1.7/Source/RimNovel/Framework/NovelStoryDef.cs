using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    public enum AlignmentTier { Any, Low, Mid, High }

    public class NovelStoryDef : Def, IExposable
    {
        public string fixedName;
        public List<string> specificPawnThingID = new List<string>();
        public List<ThingDef> raceThingDefs = new List<ThingDef>();
        public List<PawnKindDef> pawnKindDefs = new List<PawnKindDef>();

        public string alignmentLabel;
        public string lowAlignmentLabel;
        public string midAlignmentLabel;
        public string highAlignmentLabel;

        public float initialAlignment = 0f;
        public float lowAlignmentMax = -30f;
        public float highAlignmentMin = 30f;

        public bool syncAcrossPawns = false;
        public int casualCooldownDays = 1;
        public List<string> initialFlags = new List<string>();

        public string defaultPortraitPath;
        public string lowAlignmentPortraitPath;
        public string highAlignmentPortraitPath;

        [Unsaved] private Texture2D cachedDefaultPortrait;

        public void ExposeData()
        {
            Scribe_Values.Look(ref defName, "defName");
            Scribe_Values.Look(ref fixedName, "fixedName");
            Scribe_Collections.Look(ref specificPawnThingID, "specificPawnThingID", LookMode.Value);
            Scribe_Collections.Look(ref raceThingDefs, "raceThingDefs", LookMode.Def);
            Scribe_Collections.Look(ref pawnKindDefs, "pawnKindDefs", LookMode.Def);

            Scribe_Values.Look(ref alignmentLabel, "alignmentLabel");
            Scribe_Values.Look(ref lowAlignmentLabel, "lowAlignmentLabel");
            Scribe_Values.Look(ref midAlignmentLabel, "midAlignmentLabel");
            Scribe_Values.Look(ref highAlignmentLabel, "highAlignmentLabel");

            Scribe_Values.Look(ref initialAlignment, "initialAlignment", 0f);
            Scribe_Values.Look(ref lowAlignmentMax, "lowAlignmentMax", -30f);
            Scribe_Values.Look(ref highAlignmentMin, "highAlignmentMin", 30f);

            Scribe_Values.Look(ref syncAcrossPawns, "syncAcrossPawns", false);
            Scribe_Values.Look(ref casualCooldownDays, "casualCooldownDays", 1);
            Scribe_Collections.Look(ref initialFlags, "initialFlags", LookMode.Value);

            Scribe_Values.Look(ref defaultPortraitPath, "defaultPortraitPath");
            Scribe_Values.Look(ref lowAlignmentPortraitPath, "lowAlignmentPortraitPath");
            Scribe_Values.Look(ref highAlignmentPortraitPath, "highAlignmentPortraitPath");

            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
                EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            specificPawnThingID ??= new List<string>();
            raceThingDefs       ??= new List<ThingDef>();
            pawnKindDefs        ??= new List<PawnKindDef>();
            initialFlags        ??= new List<string>();
        }

        public Texture2D GetPortrait()
        {
            if (cachedDefaultPortrait == null && !defaultPortraitPath.NullOrEmpty())
                cachedDefaultPortrait = ContentFinder<Texture2D>.Get(defaultPortraitPath, false);
            return cachedDefaultPortrait;
        }

        public bool MatchesPawn(Pawn pawn) =>
            pawn != null && (
                (!specificPawnThingID.NullOrEmpty() && specificPawnThingID.Contains(pawn.ThingID)) ||
                (raceThingDefs != null && pawn.def != null && raceThingDefs.Contains(pawn.def)) ||
                (pawnKindDefs != null && pawn.kindDef != null && pawnKindDefs.Contains(pawn.kindDef))
            );

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string err in base.ConfigErrors())
                yield return err;

            if (defName.NullOrEmpty())
                yield return "[RimNovelFramework] NovelStoryDef is missing required <defName>.";

            if (defaultPortraitPath.NullOrEmpty())
                yield return $"[RimNovelFramework] NovelStoryDef '{defName}' is missing required <defaultPortraitPath>.";

            if (lowAlignmentMax >= highAlignmentMin)
                yield return $"[RimNovelFramework] NovelStoryDef '{defName}' has invalid thresholds ({lowAlignmentMax} >= {highAlignmentMin}).";

            if (casualCooldownDays < 0)
                yield return $"[RimNovelFramework] NovelStoryDef '{defName}' has negative casualCooldownDays ({casualCooldownDays}).";

            foreach (string err in ValidateDefList(raceThingDefs, "raceThingDef"))
                yield return err;

            foreach (string err in ValidateDefList(pawnKindDefs, "pawnKindDef"))
                yield return err;
        }

        private IEnumerable<string> ValidateDefList<TDef>(List<TDef> items, string fieldName) where TDef : Def
        {
            if (items == null) yield break;
            foreach (TDef item in items)
            {
                if (item != null && !item.defName.NullOrEmpty() && DefDatabase<TDef>.GetNamedSilentFail(item.defName) == null)
                    yield return $"[RimNovelFramework] NovelStoryDef '{defName}' references invalid {fieldName} '{item.defName}'.";
            }
        }
    }
}
