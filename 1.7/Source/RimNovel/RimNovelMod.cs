using HarmonyLib;
using LudeonTK;
using UnityEngine;
using Verse;

namespace RimNovelFramework
{
    public class RimNovel_ModSettings : ModSettings
    {
        public override void ExposeData()
        {
            base.ExposeData();
        }
    }

    public class RimNovel_Mod : Mod
    {
        public static RimNovel_ModSettings Settings { get; private set; }

        public RimNovel_Mod(ModContentPack content) : base(content)
        {
            var harmony = new Harmony("RimNovelFramework");
            harmony.PatchAll();
            Settings = GetSettings<RimNovel_ModSettings>();
            LongEventHandler.ExecuteWhenFinished(EnsureAuthoringLibraryReady);
        }

        public override string SettingsCategory() => "RimNovel Framework";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            base.DoSettingsWindowContents(inRect);
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);
            listing.Label("RimNovel Framework - Visual Novel & Story Editor");
            listing.GapLine();
            listing.Label("Author and manage story graphs, dialogue nodes, character profiles, target bindings, greetings, and HUD reaction rules globally across saves—loading a world first is recommended for full functionality.");
            listing.Gap(12f);
            Rect btnRect = listing.GetRect(38f);
            btnRect.width = Mathf.Min(280f, inRect.width);
            if (Widgets.ButtonText(btnRect, "Open Ingame Editor"))
            {
                OpenIngameEditor();
            }
            DrawRuntimeModeStatus(listing);
            listing.End();
        }

        internal static void OpenIngameEditor()
        {
            EnsureAuthoringLibraryReady();
            Find.WindowStack.Add(new Window_NovelEditor());
        }

        // Loads the global story library and seeds default entries when empty
        private static void EnsureAuthoringLibraryReady()
        {
            GlobalNovelAuthoringStore.LoadFromDisk();
            GlobalNovelAuthoringStore.SeedDefaultsIfEmpty();
        }

        // Displays whether live world tracker synchronization is currently available
        private static void DrawRuntimeModeStatus(Listing_Standard listing)
        {
            bool inActiveWorld = Current.ProgramState == ProgramState.Playing &&
                                 Find.World?.GetComponent<WorldComponent_NovelTracker>() != null;

            listing.Gap(6f);
            GUI.color = inActiveWorld ? new Color(0.65f, 0.85f, 0.65f) : Color.gray;
            listing.Label(inActiveWorld
                ? "Status: Active World — Global authoring library loaded and synced with WorldComponent_NovelTracker."
                : "Status: Outside Active World — Opening after loading a world is recommended so map pawns, defs, and live sync work as expected.");
            GUI.color = Color.white;
        }
    }

    public static class DebugActions_NovelEditor
    {
        [DebugAction(
            category = "RimNovel",
            name = "Open Ingame Editor",
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void OpenIngameEditor()
        {
            RimNovel_Mod.OpenIngameEditor();
        }
    }
}
