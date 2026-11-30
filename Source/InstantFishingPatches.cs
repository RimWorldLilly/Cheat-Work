using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Lilly.CheatWork
{
    [HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.GameComponentTick))]
    internal static class InstantFishingTickPatch
    {
        private static int lastCheckTick = -1;

        [HarmonyPostfix]
        private static void Postfix()
        {
            if (!CheatWorkMod.InstantFishing || Scribe.mode != LoadSaveMode.Inactive ||
                Current.ProgramState != ProgramState.Playing)
                return;

            int ticks = Find.TickManager.TicksGame;
            if (ticks % CheatWorkMod.InstantFishingInterval != 0 || ticks == lastCheckTick)
                return;
            lastCheckTick = ticks;

            foreach (Map map in Find.Maps)
            {
                if (map == null || map.zoneManager == null)
                    continue;
                foreach (Zone zone in map.zoneManager.AllZones)
                {
                    Zone_Fishing fishingZone = zone as Zone_Fishing;
                    if (fishingZone != null)
                        TryFish(map, fishingZone);
                }
            }
        }

        private static void TryFish(Map map, Zone_Fishing zone)
        {
            if (!zone.ShouldFishNow || zone.AllFishableCellsFrozen || !zone.HasAnyFishableCells)
                return;

            Pawn fisher = FindFisher(map);
            if (fisher == null)
                return;

            IntVec3 cell = zone.RandomFishableCell;
            if (!cell.IsValid || !zone.IsFishable(cell))
                return;

            // GetNegativeFishingOutcomes can return null when Odyssey is unavailable.
            // Do not attempt to reproduce harmful outcomes in this automatic helper.
            List<NegativeFishingOutcomeDef> negativeOutcomes =
                FishingUtility.GetNegativeFishingOutcomes(fisher, cell);
            if (negativeOutcomes != null && negativeOutcomes.Count > 0)
            {
                // Consume this fishing attempt and apply vanilla's cooldown without
                // inflicting the negative effect in automatic zone mode.
                map.waterBodyTracker.lastNegativeCatchTick = Find.TickManager.TicksGame;
                zone.Notify_Fished();
                return;
            }

            bool rareCatch;
            List<Thing> catches = FishingUtility.GetCatchesFor(fisher, cell, false, out rareCatch);
            if (catches == null || catches.Count == 0)
                return;

            bool placedAny = false;
            int count = catches.Sum(t => t != null ? t.stackCount : 0);
            foreach (Thing catchThing in catches)
            {
                if (catchThing == null)
                    continue;

                // Fish should appear beside the fishing spot, not beside an unrelated
                // colonist who may be on the other side of the map.
                if (GenPlace.TryPlaceThing(catchThing, cell, map, ThingPlaceMode.Near) ||
                    GenPlace.TryPlaceThing(catchThing, fisher.Position, map, ThingPlaceMode.Near))
                {
                    placedAny = true;
                }
            }

            if (!placedAny)
                return;

            if (rareCatch)
            {
                map.waterBodyTracker.lastRareCatchTick = Find.TickManager.TicksGame;
                Find.LetterStack.ReceiveLetter("LetterLabelRareCatch".Translate(),
                    "LetterTextRareCatch".Translate(fisher.Named("PAWN")) + ":\n" +
                    catches.Select(x => x.LabelCap).ToLineList("  - ", false),
                    LetterDefOf.PositiveEvent, catches, null, null, null, null, 0, true);
            }
            else
            {
                map.waterBodyTracker.Notify_Fished(cell, count);
                Find.HistoryEventsManager.RecordEvent(
                    new HistoryEvent(HistoryEventDefOf.SlaughteredFish,
                        fisher.Named(HistoryEventArgsNames.Doer)), true);
            }

            zone.Notify_Fished();
        }

        private static Pawn FindFisher(Map map)
        {
            List<Pawn> pawns = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn != null && !pawn.Dead && !pawn.Downed && pawn.Faction == Faction.OfPlayer)
                    return pawn;
            }
            return null;
        }
    }

    [HarmonyPatch(typeof(JobDriver_Fish), "MakeNewToils")]
    internal static class JobDriver_Fish_InstantCompletion_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(ref IEnumerable<Toil> __result)
        {
            if (!CheatWorkMod.InstantFishingWork || __result == null)
                return;

            // Materialize the iterator once so the job receives the modified toils.
            List<Toil> toils = __result.ToList();
            for (int i = 0; i < toils.Count; i++)
            {
                Toil toil = toils[i];
                // Shorten only timed toils; keep instant and indefinite toils unchanged.
                if (toil != null && toil.defaultCompleteMode == ToilCompleteMode.Delay &&
                    toil.defaultDuration > 1)
                {
                    toil.defaultDuration = 1;
                }
            }

            __result = toils;
        }
    }
}
