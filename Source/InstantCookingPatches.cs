using System;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Lilly.CheatWork
{
    // Remote-recipe mode skips recipe work duration after the companion patch places
    // selected ingredients directly into the bill job. Vanilla's tick callback remains
    // untouched so bill completion and product finalization run through one path.
    [HarmonyPatch(typeof(Toils_Recipe), nameof(Toils_Recipe.DoRecipeWork))]
    internal static class Toils_Recipe_DoRecipeWork_InstantCooking_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(Toil __result)
        {
            if (__result == null || __result.initAction == null)
                return;

            // Do not wrap tickIntervalAction: that callback calls ReadyForNextToil(),
            // which can synchronously enter recipe finalization and third-party postfixes.
            // Setting workLeft once after vanilla initialization keeps the standard
            // completion callback intact and avoids re-entrant completion behavior.
            Action vanillaInitAction = __result.initAction;
            __result.initAction = () =>
            {
                vanillaInitAction();

                Pawn actor = __result.actor;
                if (!(CheatWorkMod.RemoteRecipeWork || CheatWorkMod.InstantCooking) ||
                    actor == null ||
                    actor.jobs == null ||
                    actor.jobs.curJob == null ||
                    actor.jobs.curJob.RecipeDef == null ||
                    !(CheatWorkMod.RemoteRecipeWork ||
                      actor.jobs.curJob.RecipeDef.workSkill == SkillDefOf.Cooking))
                {
                    return;
                }

                JobDriver_DoBill billDriver = actor.jobs.curDriver as JobDriver_DoBill;
                if (billDriver != null)
                    billDriver.workLeft = 0f;
            };
        }
    }
}
