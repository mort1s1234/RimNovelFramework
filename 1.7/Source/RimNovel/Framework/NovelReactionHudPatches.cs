using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace RimNovelFramework
{
    [HarmonyPatch(typeof(UIRoot_Play), nameof(UIRoot_Play.UIRootOnGUI))]
    public static class Patch_UIRoot_Play_UIRootOnGUI
    {
        public static void Postfix() => ReactionHud.DrawOnGUI();
    }

    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]
    public static class Patch_IncidentWorker_TryExecute
    {
        public static void Postfix(IncidentWorker __instance, IncidentParms parms, bool __result)
        {
            if (__result)
                ReactionHud.NotifyIncidentFired(__instance.def?.category?.defName, parms?.target as Pawn);
        }
    }

    [HarmonyPatch(typeof(QuestUtility), nameof(QuestUtility.GenerateQuestAndMakeAvailable), [typeof(QuestScriptDef), typeof(Slate)])]
    public static class Patch_QuestUtility_GenerateQuestAndMakeAvailable
    {
        public static void Postfix(Slate vars, Quest __result)
        {
            if (__result != null)
                ReactionHud.NotifyQuestEvent(
                    NovelReactionTriggerType.OnQuestFired,
                    __result.root?.defName,
                    vars?.Get<Pawn>("asker"));
        }
    }

    [HarmonyPatch(typeof(Quest), nameof(Quest.Accept))]
    public static class Patch_Quest_Accept
    {
        public static void Postfix(Quest __instance)
        {
            if (__instance.State == QuestState.Ongoing)
                ReactionHud.NotifyQuestEvent(NovelReactionTriggerType.OnQuestActive, __instance.root?.defName);
        }
    }

    [HarmonyPatch(typeof(Quest), nameof(Quest.End))]
    public static class Patch_Quest_End
    {
        public static void Postfix(Quest __instance)
        {
            NovelReactionTriggerType? trigger = __instance.State switch
            {
                QuestState.EndedSuccess => NovelReactionTriggerType.OnQuestSucceed,
                QuestState.EndedFailed or QuestState.EndedInvalid => NovelReactionTriggerType.OnQuestFail,
                _ => null
            };

            if (trigger.HasValue)
                ReactionHud.NotifyQuestEvent(trigger.Value, __instance.root?.defName);
        }
    }

    [HarmonyPatch(typeof(Hediff_Injury), nameof(Hediff_Injury.PostAdd))]
    public static class Patch_Hediff_Injury_PostAdd
    {
        public static void Postfix(Hediff_Injury __instance)
        {
            Pawn pawn = __instance.pawn;
            if (pawn != null && !__instance.IsTended() && pawn.IsColonist && !pawn.Dead)
                ReactionHud.NotifyTrigger(NovelReactionTriggerType.ColonistInjured, pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Pawn_Kill
    {
        public static void Postfix(Pawn __instance)
        {
            if (__instance?.IsColonist == true)
                ReactionHud.NotifyTrigger(NovelReactionTriggerType.ColonistDied, __instance);
        }
    }
}
