using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;

namespace RimNovelFramework.Quests
{
    public class QuestNode_Root_BossBattle : QuestNode_Root_Site
    {
        private SlateRef<SitePartDef> sitePartDef;
		private SlateRef<WorldObjectDef> worldObjectDef;
        private SlateRef<FactionDef> factionDef;
        private ThingDef rewardThingDef;
        private int timeoutTicks = 900000;

        protected override void RunInt()
        {
            Slate slate = QuestGen.slate;
            Quest quest = QuestGen.quest;
            if (!TryFindSiteTile(slate, out PlanetTile tile))
            {
                Log.Error("[RimNovelFramework] Could not find valid site tile for BossBattle quest.");
                return;
            }
            Faction faction = (factionDef != null) ? Find.FactionManager.FirstFactionOfDef(factionDef.GetValue(slate)) : Faction.OfAncientsHostile;
            Site site = QuestGen_Sites.GenerateSite(new SitePartDefWithParams[]
			{
				new(sitePartDef.GetValue(slate), new SitePartParams
				{
					points = slate.Get("points", 0f),
					threatPoints = slate.Get("points", 0f)
				})
			}, tile, faction, hiddenSitePartsPossible: false, null, worldObjectDef.GetValue(slate));
            quest.SpawnWorldObject(site);
            slate.Set("site", site);
    		string inSignalEnable = QuestGenUtility.HardcodedSignalWithQuestID("site.MapGenerated");
    		string inSignal = QuestGenUtility.HardcodedSignalWithQuestID("site.NoActiveThreats");
    		string inSignal2 = QuestGenUtility.HardcodedSignalWithQuestID("site.MapRemoved");
            if (rewardThingDef != null)
            {
                QuestPart_Choice.Choice choice = new();
                choice.rewards.Add(new Reward_DefinedThingDef(rewardThingDef));
                quest.RewardChoice().choices.Add(choice);
            }
            else
            {
    		    QuestPart_Choice.Choice choice = new QuestPart_Choice.Choice
    		    {
    		    	rewards = { new Reward_CampLoot() }
    		    };
                quest.RewardChoice().choices.Add(choice);
            }
    		quest.WorldObjectTimeout(site, timeoutTicks);
    		quest.Delay(timeoutTicks, delegate
    		{
    			QuestGen_End.End(quest, QuestEndOutcome.Fail);
    		});
    		quest.End(QuestEndOutcome.Success, 0, null, inSignal);
    		quest.End(QuestEndOutcome.Fail, 0, null, inSignal2);
        }
    }
}
