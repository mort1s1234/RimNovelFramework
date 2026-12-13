using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace RimNovelFramework
{
    // Walks initiator pawn next to target pawn and opens the visual novel window
    public class JobDriver_TalkWithPawn : JobDriver
    {
        private Pawn TargetPawn => job.GetTarget(TargetIndex.A).Thing as Pawn;

        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => TargetPawn == null || TargetPawn.Dead || TargetPawn.Downed);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            Toil talk = ToilMaker.MakeToil("MakeNewToils");
            talk.initAction = () =>
            {
                if (talk.actor == null || TargetPawn == null) return;

                WorldComponent_NovelTracker tracker = Find.World?.GetComponent<WorldComponent_NovelTracker>();
                NovelDialogueDef dialogue = tracker?.ConsumeJobDialogue(job.loadID) ?? tracker?.GetStartDialogueForPawn(TargetPawn);
                if (dialogue != null)
                {
                    Find.WindowStack?.Add(new Window_NovelDialogue(talk.actor, TargetPawn, dialogue));
                    return;
                }
                Log.Error($"[RimNovelFramework] No start dialogue found for story '{tracker?.FindStoryDef(TargetPawn)?.defName ?? "<none>"}' on pawn '{tracker?.GetStoryTargetDisplayName(TargetPawn) ?? TargetPawn.LabelShort}'.");
            };
            yield return talk;
        }
    }
}
