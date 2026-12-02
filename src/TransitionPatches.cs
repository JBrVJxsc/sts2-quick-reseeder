using System;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes;

namespace QuickReseed;

/// <summary>
/// Starting a run calls RunManager.EnterAct, which begins with NTransition.RoomFadeOut: a 0.5 s delay plus a
/// 0.6 s fade to black (0.3 + 0.3 s on Fast). During a reseed the screen is already fully black from the
/// character wipe, so that fade animates nothing and only adds about a second before the new run fades in.
///
/// Skipping it is state-neutral: Reseeder's NTransition.FadeOut has already set InTransition = true and
/// blocked mouse input, which is exactly what RoomFadeOut would leave behind, and the RoomFadeIn that EnterAct
/// runs at the end clears both as usual. Every other room transition is untouched.
///
/// Applied on its own (not by PatchAll) and only if the target exists: it is a nicety, and a build without
/// RoomFadeOut must not take the Reseed button down with it.
/// </summary>
internal static class SkipRedundantRoomFadeOutPatch
{
    public static void TryApply(Harmony harmony)
    {
        try
        {
            var target = AccessTools.DeclaredMethod(typeof(NTransition), "RoomFadeOut", Type.EmptyTypes);
            if (target == null || target.ReturnType != typeof(Task))
            {
                Log.Warn("[QuickReseed] NTransition.RoomFadeOut not found on this build; reseed keeps the vanilla fade");
                return;
            }
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(SkipRedundantRoomFadeOutPatch), nameof(Prefix)));
        }
        catch (Exception e)
        {
            Log.Error($"[QuickReseed] Could not patch NTransition.RoomFadeOut; reseed keeps the vanilla fade: {e}");
        }
    }

    private static bool Prefix(ref Task __result)
    {
        try
        {
            if (!Reseeder.IsScreenAlreadyBlack) return true;

            __result = Task.CompletedTask;
            Log.Info("[QuickReseed] Skipped redundant room fade-out");
            return false;
        }
        catch (Exception e)
        {
            Log.Error($"[QuickReseed] Room fade-out patch failed, running vanilla fade: {e}");
            return true;
        }
    }
}
