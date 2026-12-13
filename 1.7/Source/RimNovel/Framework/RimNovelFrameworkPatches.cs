using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace RimNovelFramework
{
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetFloatMenuOptions))]
    public static class Patch_Pawn_GetFloatMenuOptions
    {
        public static void Postfix(Pawn __instance, Pawn selPawn, ref IEnumerable<FloatMenuOption> __result)
        {
            if (__instance == null || selPawn == null || selPawn == __instance || selPawn.Dead || selPawn.Downed)
                return;

            var tracker = Find.World?.GetComponent<WorldComponent_NovelTracker>();
            NovelDialogueDef startDef = tracker?.GetStartDialogueForPawn(__instance);
            if (startDef == null) return;

            string displayName = tracker.GetStoryTargetDisplayName(__instance, startDef);
            var options = new List<FloatMenuOption>
            {
                new FloatMenuOption("RimNovel.Float_StartDialogue".Translate(displayName),
                    () => GiveTalkJob(selPawn, __instance, startDef))
            };

            if (Prefs.DevMode && !startDef.storyDefName.NullOrEmpty())
            {
                options.Add(new FloatMenuOption(
                    $"[Dev] Open Node Graph ({displayName})",
                    () => Find.WindowStack.Add(new Window_DevStoryWeb(selPawn, __instance, startDef.storyDefName))));
            }

            __result = (__result ?? []).Concat(options);
        }

        public static void GiveTalkJob(Pawn actor, Pawn target, NovelDialogueDef dialogue)
        {
            if (actor?.jobs == null || target == null || dialogue == null || NovelJobDefOf.RimNovel_TalkWithPawn == null)
                return;

            Job job = JobMaker.MakeJob(NovelJobDefOf.RimNovel_TalkWithPawn, target);
            Find.World?.GetComponent<WorldComponent_NovelTracker>()?.RegisterJobTalk(job.loadID, dialogue);
            actor.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }
    }

    [HarmonyPatch(typeof(PawnHeadOverlays), nameof(PawnHeadOverlays.RenderStatusOverlays))]
    public static class Patch_PawnHeadOverlays_RenderStatusOverlays
    {
        private static readonly FieldInfo PawnField =
            AccessTools.Field(typeof(PawnHeadOverlays), "pawn");

        public static void Postfix(PawnHeadOverlays __instance)
        {
            if (PawnField?.GetValue(__instance) is not Pawn pawn || !pawn.Spawned)
                return;

            var tracker = Find.World?.GetComponent<WorldComponent_NovelTracker>();
            if (tracker == null) return;

            NovelPawnOverlayDrawer.RenderPawnOverlay(pawn, tracker.GetOverheadState(pawn));
        }
    }
}
