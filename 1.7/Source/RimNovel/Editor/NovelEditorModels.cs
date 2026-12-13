using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    public class NovelEditorNode : IExposable
    {
        public Vector2 webPosition = new Vector2(48f, 48f);
        public NovelDialogueDef dialogue = new NovelDialogueDef();

        public void SyncDialogueReference(NovelDialogueDef resolvedDialogue)
        {
            dialogue = resolvedDialogue ?? dialogue ?? new NovelDialogueDef();
            dialogue.EnsureDefaults();
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref webPosition, "webPosition", new Vector2(48f, 48f));
            Scribe_Deep.Look(ref dialogue, "dialogue");

            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
                SyncDialogueReference(dialogue);
        }
    }
}
