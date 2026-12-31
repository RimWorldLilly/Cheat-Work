using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Lilly.CheatWork
{
    // Experimental: transfer the already-selected ingredients into the bill job's
    // placedThings list. Toils_Recipe.CalculateIngredients consumes this list
    // directly, so the pawn does not need to walk to each ingredient stack.
    // The pawn still travels to and reserves the bill giver/worktable.
    [HarmonyPatch(typeof(WorkGiver_DoBill), nameof(WorkGiver_DoBill.TryStartNewDoBillJob))]
    internal static class WorkGiver_DoBill_RemoteIngredients_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(
            Pawn pawn,
            Bill bill,
            IBillGiver giver,
            List<ThingCount> chosenIngThings,
            ref Job __result)
        {
            if (!CheatWorkMod.RemoteRecipeWork ||
                pawn == null ||
                bill == null ||
                giver == null ||
                __result == null ||
                __result.def != JobDefOf.DoBill ||
                !(bill is Bill_Production) ||
                bill is Bill_ProductionWithUft ||
                bill.xenogerm != null ||
                chosenIngThings == null ||
                chosenIngThings.Count == 0)
            {
                return;
            }

            Thing billGiverThing = giver as Thing;
            if (billGiverThing == null || billGiverThing.Map != pawn.Map)
                return;

            List<ThingCountClass> placedThings = new List<ThingCountClass>(chosenIngThings.Count);
            for (int i = 0; i < chosenIngThings.Count; i++)
            {
                ThingCount ingredient = chosenIngThings[i];
                Thing thing = ingredient.Thing;
                if (thing == null ||
                    thing.Destroyed ||
                    !thing.Spawned ||
                    thing.Map != pawn.Map ||
                    ingredient.Count <= 0 ||
                    ingredient.Count > thing.stackCount)
                {
                    return;
                }

                placedThings.Add(new ThingCountClass(thing, ingredient.Count));
            }

            // Vanilla recipe finalization consumes placedThings through
            // Toils_Recipe.CalculateIngredients; an empty B queue skips hauling.
            __result.placedThings = placedThings;
            __result.targetQueueB?.Clear();
            __result.countQueue?.Clear();
        }
    }
    // Keep the selected stacks reserved while the pawn walks to the bill giver.
    [HarmonyPatch(typeof(JobDriver_DoBill), nameof(JobDriver_DoBill.TryMakePreToilReservations))]
    internal static class JobDriver_DoBill_RemoteIngredientsReservation_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(JobDriver_DoBill __instance, ref bool __result)
        {
            if (!__result || !CheatWorkMod.RemoteRecipeWork ||
                __instance == null || __instance.job == null ||
                __instance.job.placedThings == null)
            {
                return;
            }

            Pawn pawn = __instance.pawn;
            for (int i = 0; i < __instance.job.placedThings.Count; i++)
            {
                ThingCountClass ingredient = __instance.job.placedThings[i];
                if (ingredient == null || ingredient.thing == null ||
                    !pawn.Reserve(ingredient.thing, __instance.job, 1, -1, null, false, false))
                {
                    __result = false;
                    return;
                }
            }
        }
    }

    // The vanilla ingredient finder normally limits candidates to the bill's
    // ingredientSearchRadius. In remote mode, allow ingredients anywhere on the
    // same map; vanilla still applies ingredient filters, forbidden checks,
    // reachability and reservation checks.
    [HarmonyPatch]
    internal static class WorkGiver_DoBill_RemoteIngredientSearchRadius_Patch
    {
        private static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(
                typeof(WorkGiver_DoBill),
                "TryFindBestBillIngredients");
        }

        [HarmonyPrefix]
        private static void Prefix(Bill bill, out float __state)
        {
            __state = bill != null ? bill.ingredientSearchRadius : 999f;
            if (CheatWorkMod.RemoteRecipeWork && bill != null)
                bill.ingredientSearchRadius = CheatWorkMod.RemoteIngredientSearchRadius;
        }

        [HarmonyPostfix]
        private static void Postfix(Bill bill, float __state)
        {
            if (bill != null)
                bill.ingredientSearchRadius = __state;
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Bill bill, float __state, Exception __exception)
        {
            if (bill != null)
                bill.ingredientSearchRadius = __state;
            return __exception;
        }
    }

}
