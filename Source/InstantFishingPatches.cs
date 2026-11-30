using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using UnityEngine;

namespace Lilly.CheatWork
{
    // WaterBodyTracker increases WaterBody.Population during its native regeneration
    // cycle. React to that change instead of polling every fishing zone every N ticks.
    [HarmonyPatch(typeof(WaterBody), "set_Population")]
    internal static class WaterBody_Population_InstantFishing_Patch
    {
        [HarmonyPrefix]
        private static void Prefix(WaterBody __instance, out float __state)
        {
            __state = __instance != null ? __instance.Population : 0f;
        }

        [HarmonyPostfix]
        private static void Postfix(WaterBody __instance, float __state)
        {
            if (!InstantFishingProcessor.CanRun(__instance?.map))
                return;

            float newPopulation = __instance.Population;
            if (newPopulation <= __state)
                return;

            InstantFishingProcessor.ProcessPopulationIncrease(__instance, __state);
        }
    }

    // If the feature is enabled after a map is already running (or a saved game
    // is loaded), perform one initial pass only. Normal operation is event-driven.
    [HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.GameComponentTick))]
    internal static class InstantFishingEnableTransition_Patch
    {
        private static bool wasEnabled;

        [HarmonyPostfix]
        private static void Postfix()
        {
            bool enabled = CheatWorkMod.InstantFishing &&
                Scribe.mode == LoadSaveMode.Inactive &&
                Current.ProgramState == ProgramState.Playing;

            if (enabled && !wasEnabled)
                InstantFishingProcessor.ProcessExistingZones();

            wasEnabled = enabled;
        }
    }

    // Fish already present when a new zone is drawn won't cause a population
    // increase event. Process the available surplus once when the zone gets its
    // first cell.
    [HarmonyPatch(typeof(Zone), nameof(Zone.AddCell))]
    internal static class Zone_AddCell_InstantFishing_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(Zone __instance)
        {
            Zone_Fishing fishingZone = __instance as Zone_Fishing;
            if (fishingZone == null || fishingZone.Cells.Count != 1 ||
                !InstantFishingProcessor.CanRun(fishingZone.Map))
                return;

            InstantFishingProcessor.ProcessExistingStock(fishingZone);
        }
    }

    internal static class InstantFishingProcessor
    {
        internal static bool CanRun(Map map)
        {
            return CheatWorkMod.InstantFishing &&
                map != null &&
                map.waterBodyTracker != null &&
                map.zoneManager != null &&
                Scribe.mode == LoadSaveMode.Inactive &&
                Current.ProgramState == ProgramState.Playing;
        }

        internal static void ProcessExistingZones()
        {
            if (Find.Maps == null)
                return;

            foreach (Map map in Find.Maps)
            {
                if (!CanRun(map))
                    continue;

                List<Zone> zones = map.zoneManager.AllZones;
                for (int i = 0; i < zones.Count; i++)
                {
                    Zone_Fishing fishingZone = zones[i] as Zone_Fishing;
                    if (fishingZone != null)
                        ProcessExistingStock(fishingZone);
                }
            }
        }

        internal static void ProcessExistingStock(Zone_Fishing zone)
        {
            if (zone == null || zone.Cells.Count == 0 || !CanRun(zone.Map))
                return;

            // A single fishing zone can cover disconnected lakes of the same
            // water type. Process each actual WaterBody separately.
            List<IntVec3> allFishableCells = new List<IntVec3>(zone.FishbleCells);
            Dictionary<WaterBody, List<IntVec3>> cellsByBody =
                new Dictionary<WaterBody, List<IntVec3>>();

            for (int i = 0; i < allFishableCells.Count; i++)
            {
                IntVec3 cell = allFishableCells[i];
                WaterBody body = cell.GetWaterBody(zone.Map);
                if (body == null)
                    continue;

                List<IntVec3> bodyCells;
                if (!cellsByBody.TryGetValue(body, out bodyCells))
                {
                    bodyCells = new List<IntVec3>();
                    cellsByBody.Add(body, bodyCells);
                }
                bodyCells.Add(cell);
            }

            foreach (KeyValuePair<WaterBody, List<IntVec3>> entry in cellsByBody)
            {
                WaterBody body = entry.Key;
                float populationFloor = body.MaxPopulation *
                    Mathf.Clamp01(zone.targetPopulationPct);
                ProcessZone(zone, body, populationFloor, entry.Value);
            }
        }

        internal static void ProcessPopulationIncrease(WaterBody body, float previousPopulation)
        {
            if (body == null || !CanRun(body.map))
                return;

            List<Zone> zones = body.map.zoneManager.AllZones;
            for (int i = 0; i < zones.Count; i++)
            {
                Zone_Fishing fishingZone = zones[i] as Zone_Fishing;
                if (fishingZone == null || fishingZone.Cells.Count == 0)
                    continue;

                List<IntVec3> zoneFishableCells =
                    new List<IntVec3>(fishingZone.FishbleCells);
                List<IntVec3> cellsInThisBody = new List<IntVec3>();
                for (int j = 0; j < zoneFishableCells.Count; j++)
                {
                    if (zoneFishableCells[j].GetWaterBody(body.map) == body)
                        cellsInThisBody.Add(zoneFishableCells[j]);
                }

                if (cellsInThisBody.Count == 0)
                    continue;

                // Catch only the newly regenerated amount, not the whole lake.
                ProcessZone(fishingZone, body, previousPopulation, cellsInThisBody);
                if (body.Population <= previousPopulation)
                    return;
            }
        }

        private static void ProcessZone(
            Zone_Fishing zone,
            WaterBody body,
            float populationFloor,
            List<IntVec3> fishableCells)
        {
            if (zone == null || body == null || !ReferenceEquals(zone.Map, body.map) ||
                fishableCells == null || fishableCells.Count == 0 ||
                !zone.ShouldFishNow || zone.AllFishableCellsFrozen)
                return;

            Pawn fisher = FindFisher(body.map);
            if (fisher == null)
                return;

            // Each iteration represents one vanilla fishing result. This loop runs
            // only when a water body gains fish (or once when the zone is initialized).
            int safetyLimit = 10000;
            while (safetyLimit-- > 0 &&
                body.Population > populationFloor &&
                zone.ShouldFishNow)
            {
                IntVec3 cell = fishableCells[Rand.Range(0, fishableCells.Count)];

                List<NegativeFishingOutcomeDef> negativeOutcomes =
                    FishingUtility.GetNegativeFishingOutcomes(fisher, cell);
                if (negativeOutcomes != null && negativeOutcomes.Count > 0)
                {
                    // Keep the vanilla cooldown and repeat-count behavior, but do
                    // not apply damage or hediffs in automatic mode.
                    body.map.waterBodyTracker.lastNegativeCatchTick = Find.TickManager.TicksGame;
                    zone.Notify_Fished();
                    return;
                }

                bool rareCatch;
                List<Thing> catches = FishingUtility.GetCatchesFor(fisher, cell, false, out rareCatch);
                if (catches == null || catches.Count == 0)
                {
                    zone.Notify_Fished();
                    return;
                }

                if (rareCatch)
                {
                    if (!PlaceCatches(catches, cell, fisher, body.map, int.MaxValue, out _))
                        return;

                    body.map.waterBodyTracker.lastRareCatchTick = Find.TickManager.TicksGame;
                    Find.LetterStack.ReceiveLetter(
                        "LetterLabelRareCatch".Translate(),
                        "LetterTextRareCatch".Translate(fisher.Named("PAWN")) + ":\n" +
                            catches.Where(x => x != null).Select(x => x.LabelCap).ToLineList("  - ", false),
                        LetterDefOf.PositiveEvent,
                        catches,
                        null, null, null, null, 0, true);
                    zone.Notify_Fished();
                    return;
                }

                int remainingPopulation = Mathf.Max(
                    1,
                    Mathf.CeilToInt(body.Population - populationFloor));
                if (!PlaceCatches(catches, cell, fisher, body.map,
                    remainingPopulation, out int placedCount) || placedCount <= 0)
                    return;

                body.map.waterBodyTracker.Notify_Fished(cell, placedCount);
                Find.HistoryEventsManager.RecordEvent(
                    new HistoryEvent(
                        HistoryEventDefOf.SlaughteredFish,
                        fisher.Named(HistoryEventArgsNames.Doer)),
                    true);
                zone.Notify_Fished();
            }
        }

        private static bool PlaceCatches(
            List<Thing> catches,
            IntVec3 fishCell,
            Pawn fisher,
            Map map,
            int maxCount,
            out int placedCount)
        {
            placedCount = 0;
            int remaining = maxCount;

            for (int i = 0; i < catches.Count && remaining > 0; i++)
            {
                Thing catchThing = catches[i];
                if (catchThing == null || catchThing.Destroyed)
                    continue;

                if (catchThing.stackCount > remaining)
                    catchThing.stackCount = remaining;

                int stackCount = catchThing.stackCount;
                bool placed =
                    GenPlace.TryPlaceThing(catchThing, fishCell, map, ThingPlaceMode.Near) ||
                    GenPlace.TryPlaceThing(catchThing, fisher.Position, map, ThingPlaceMode.Near);

                if (placed)
                {
                    placedCount += stackCount;
                    remaining -= stackCount;
                }
            }

            return placedCount > 0;
        }

        private static Pawn FindFisher(Map map)
        {
            List<Pawn> pawns = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn != null && !pawn.Dead && !pawn.Downed &&
                    pawn.Faction == Faction.OfPlayer)
                    return pawn;
            }

            return null;
        }
    }

    // Keep the separate option that shortens a pawn's normal fishing job.
    [HarmonyPatch(typeof(JobDriver_Fish), "MakeNewToils")]
    internal static class JobDriver_Fish_InstantCompletion_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(ref IEnumerable<Toil> __result)
        {
            if (!CheatWorkMod.InstantFishingWork || __result == null)
                return;

            List<Toil> toils = __result.ToList();
            for (int i = 0; i < toils.Count; i++)
            {
                Toil toil = toils[i];
                if (toil != null &&
                    toil.defaultCompleteMode == ToilCompleteMode.Delay &&
                    toil.defaultDuration > 1)
                {
                    toil.defaultDuration = 1;
                }
            }

            __result = toils;
        }
    }
}
