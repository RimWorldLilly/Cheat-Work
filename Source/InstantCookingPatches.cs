using System;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Lilly.CheatWork
{
    // Remote-recipe mode skips recipe work duration after the companion patch places
    // selected ingredients directly into the bill job. Vanilla tick logic still
    // performs bill callbacks and normal product finalization. The pawn must still
    // reach and reserve the bill giver/worktable.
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
