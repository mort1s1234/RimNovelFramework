using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimNovelFramework.Quests
{
    public class GenStep_Boss : GenStep
	{
        private PawnKindDef bossKind;
        private PawnKindDef nearPawnKind;
		public IntRange nearPawnCountRange = new(3, 5);
		private int MinRoomCells = 225;
		private static readonly FloatRange ExcludeBiologicalAgeRange = new(0f, 15f);
		public override int SeedPart => 792525500;

		public override void Generate(Map map, GenStepParams parms)
        {
            if (bossKind == null)
            {
                Log.Error("[RimNovelFramework] bossKind is null.");
                return;
            }
            Faction faction = map.ParentFaction ?? Faction.OfAncientsHostile;
            TraverseParms traverseParams = TraverseParms.For(TraverseMode.NoPassClosedDoors).WithFenceblocked(forceFenceblocked: true);
            List<CellRect> usedRects = MapGenerator.GetOrGenerateVar<List<CellRect>>("UsedRects");
            if (RCellFinder.TryFindRandomCellNearTheCenterOfTheMapWith(x => x.Standable(map) && !x.Fogged(map) && map.reachability.CanReachMapEdge(x, traverseParams) && x.GetRoom(map).CellCount >= MinRoomCells && !usedRects.Any(ur => ur.Contains(x)), map, out var result))
            {
                List<Pawn> list = [];
                PawnGenerationRequest request = new(bossKind, faction, PawnGenerationContext.NonPlayer, map.Tile)
                {
                    ExcludeBiologicalAgeRange = ExcludeBiologicalAgeRange
                };
                Pawn item = PawnGenerator.GeneratePawn(request);
                list.Add(item);
                int randomInRange = nearPawnCountRange.RandomInRange;
                if (nearPawnKind != null)
                {
                    for (int num = 0; num < randomInRange; num++)
                    {
                        request = new PawnGenerationRequest(nearPawnKind, faction, PawnGenerationContext.NonPlayer, map.Tile);
                        item = PawnGenerator.GeneratePawn(request);
                        list.Add(item);
                    }
                }
                for (int num2 = 0; num2 < list.Count; num2++)
                {
                    IntVec3 loc = CellFinder.RandomSpawnCellForPawnNear(result, map, 10);
                    GenSpawn.Spawn(list[num2], loc, map, Rot4.Random);
                }
            }
        }
    }
}
