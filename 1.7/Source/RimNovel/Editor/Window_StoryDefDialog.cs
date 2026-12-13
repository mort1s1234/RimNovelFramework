using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    // --- Modal Dialogs ---
    public class Window_StoryDefNameInputDialog : Window
    {
        private readonly string promptTitle;
        private readonly string promptTipKey;
        private readonly Action<string> onConfirm;
        private string inputBuffer;
        private bool submitted;
        private bool focusedInitially;

        public override Vector2 InitialSize => new Vector2(420f, 175f);

        public Window_StoryDefNameInputDialog(string promptTitle, string initialValue, Action<string> onConfirm, string promptTipKey = "RimNovel.Editor.Dialog.CreateStory")
        {
            this.promptTitle = promptTitle;
            this.promptTipKey = promptTipKey;
            inputBuffer = initialValue ?? string.Empty;
            this.onConfirm = onConfirm;
            Window_NovelEditor.ConfigureModalWindow(this);
        }

        public override void DoWindowContents(Rect inRect)
        {
            AutoSizedWidgets.LocLabel(new Vector2(inRect.x, inRect.y + 4f), promptTitle, height: 26f, tipLocKey: promptTipKey, maxWidth: inRect.width);
            GUI.SetNextControlName("StoryDefNameInputField");
            Rect inputRect = new Rect(inRect.x, inRect.y + 38f, inRect.width, 30f);
            inputBuffer = Widgets.TextField(inputRect, inputBuffer);
            Window_NovelEditor.ApplyOptionalTip(inputRect, promptTipKey);
            if (!focusedInitially)
            {
                focusedInitially = true;
                UI.FocusControl("StoryDefNameInputField", this);
            }
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
            {
                Event.current.Use();
                ConfirmAndClose();
                return;
            }
            DrawDialogCancelConfirmRow(inRect, () => Close(), "RimNovel.Editor.Common.Confirm", promptTipKey, ConfirmAndClose);
        }

        private void ConfirmAndClose()
        {
            if (submitted) return;
            string trimmed = inputBuffer?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                Messages.Message("RimNovel.Editor.Dialog.EmptyStoryWarning".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            submitted = true;
            onConfirm?.Invoke(trimmed);
            Close();
        }

        private static void DrawDialogCancelConfirmRow(Rect inRect, Action onCancel, string confirmKey, string confirmTipKey, Action onConfirm)
        {
            float y = inRect.yMax - 34f;
            if (AutoSizedWidgets.LocButtonRight(inRect.xMax, y, "RimNovel.Editor.Common.Cancel", out Rect cancelRect, height: 30f, tipLocKey: "RimNovel.Editor.Common.Cancel"))
                onCancel?.Invoke();
            if (AutoSizedWidgets.LocButtonRight(cancelRect.x - 10f, y, confirmKey, out _, height: 30f, tipLocKey: confirmTipKey))
                onConfirm?.Invoke();
        }
    }

    public class Window_StoryDefDeleteDialog : Window
    {
        private readonly string storyDefName;
        private readonly int nodeCount;
        private readonly int storyCount;
        private readonly int ruleCount;
        private readonly Action onConfirmed;

        public override Vector2 InitialSize => new Vector2(450f, 210f);

        public Window_StoryDefDeleteDialog(string storyDefName, int nodeCount, int storyCount, int ruleCount, Action onConfirmed)
        {
            this.storyDefName = storyDefName;
            this.nodeCount = nodeCount;
            this.storyCount = storyCount;
            this.ruleCount = ruleCount;
            this.onConfirmed = onConfirmed;
            Window_NovelEditor.ConfigureModalWindow(this);
        }

        public override void DoWindowContents(Rect inRect)
        {
            string safeName = storyDefName ?? string.Empty;
            AutoSizedWidgets.LocLabel(new Vector2(inRect.x, inRect.y + 4f), "RimNovel.Editor.Dialog.ConfirmDeleteTitle", height: 28f, tipLocKey: "RimNovel.Editor.Dialog.DeleteStory", maxWidth: inRect.width, args: [safeName]);
            AutoSizedWidgets.LocLabel(new Vector2(inRect.x, inRect.y + 38f), "RimNovel.Editor.Dialog.ConfirmDeleteBody", height: 72f, tipLocKey: "RimNovel.Editor.Dialog.DeleteStory", maxWidth: inRect.width, args: [safeName, nodeCount.ToString(), storyCount.ToString(), ruleCount.ToString()]);
            DrawDialogCancelConfirmRow(inRect, () => Close(), "RimNovel.Editor.Common.Delete", "RimNovel.Editor.Dialog.DeleteStory", () =>
            {
                Close();
                onConfirmed?.Invoke();
            });
        }

        private static void DrawDialogCancelConfirmRow(Rect inRect, Action onCancel, string confirmKey, string confirmTipKey, Action onConfirm)
        {
            float y = inRect.yMax - 34f;
            if (AutoSizedWidgets.LocButtonRight(inRect.xMax, y, "RimNovel.Editor.Common.Cancel", out Rect cancelRect, height: 30f, tipLocKey: "RimNovel.Editor.Common.Cancel"))
                onCancel?.Invoke();
            if (AutoSizedWidgets.LocButtonRight(cancelRect.x - 10f, y, confirmKey, out _, height: 30f, tipLocKey: confirmTipKey))
                onConfirm?.Invoke();
        }
    }
}
