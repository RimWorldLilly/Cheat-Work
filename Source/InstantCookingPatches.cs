using System;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Lilly.CheatWork
{
    // Experimental remote-recipe mode skips the recipe work duration after vanilla
    // has collected ingredients. Vanilla tick logic still performs bill callbacks
    // and advances through the normal product-finalization toil. It does not yet
    // bypass ingredient hauling or bill-giver access.
    [HarmonyPatch(typeof(Toils_Recipe), nameof(Toils_Recipe.DoRecipeWork))]
    internal static class Toils_Recipe_DoRecipeWork_InstantCooking_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(Toil __result)
        {
            if (__result == null || __result.tickIntervalAction == null)
                return;

            Action<int> vanillaTickIntervalAction = __result.tickIntervalAction;
            __result.tickIntervalAction = delta =>
            {
                Pawn actor = __result.actor;
                if ((CheatWorkMod.RemoteRecipeWork || CheatWorkMod.InstantCooking) &&
                    actor != null &&
                    actor.jobs != null &&
                    actor.jobs.curJob != null &&
                    actor.jobs.curJob.RecipeDef != null &&
                    (CheatWorkMod.RemoteRecipeWork || actor.jobs.curJob.RecipeDef.workSkill == SkillDefOf.Cooking))
                {
                    JobDriver_DoBill billDriver = actor.jobs.curDriver as JobDriver_DoBill;
                    if (billDriver != null)
                    {
                        // Let the vanilla work tick handle Notify_PawnDidWork,
                        // Notify_BillWorkFinished and ReadyForNextToil.
                        billDriver.workLeft = 0f;
                    }
                }

                vanillaTickIntervalAction(delta);
            };
        }
    }
}
