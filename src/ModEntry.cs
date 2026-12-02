using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace QuickReseed;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public const string ModId = "QuickReseed";

    public static void Initialize()
    {
        var missing = Compat.MissingMembers();
        if (missing.Count > 0)
        {
            // Patches still apply so the button appears, but WhyCannotReseed() keeps it disabled.
            Log.Error($"[{ModId}] This game build is missing members the mod needs: {string.Join(", ", missing)}");
        }

        var harmony = new Harmony(ModId);
        harmony.PatchAll(typeof(ModEntry).Assembly);
        SkipRedundantRoomFadeOutPatch.TryApply(harmony);
        Log.Info($"[{ModId}] Initialized");
    }
}
