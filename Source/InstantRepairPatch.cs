using HarmonyLib;
using RimWorld;
using Verse;

namespace Lilly.CheatWork
{
    [HarmonyPatch(typeof(JobDriver_Repair), nameof(JobDriver_Repair.TryMakePreToilReservations))]
    internal static class JobDriver_Repair_TryMakePreToilReservations_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(JobDriver_Repair __instance, bool __result)
        {
            if (!__result || !CheatWorkMod.InstantRepair)
                return;

            Building building = __instance.job.targetA.Thing as Building;
            if (building == null || building.Destroyed || !building.Spawned ||
                building.HitPoints >= building.MaxHitPoints)
                return;

            building.HitPoints = building.MaxHitPoints;
            building.Map?.listerBuildingsRepairable.Notify_BuildingRepaired(building);
        }
    }
}
