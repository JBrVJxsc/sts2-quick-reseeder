using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;

namespace QuickReseed;

/// <summary>
/// Every call into game internals whose signature has changed, or plausibly could change, between the Steam
/// public and public-beta branches goes through here. Members are resolved by name at runtime and invoked with
/// arguments matched by parameter name, so one compiled DLL binds to whichever overload the running build has.
/// </summary>
internal static class Compat
{
    private static readonly PropertyInfo? RunManagerState =
        AccessTools.Property(typeof(RunManager), "State");

    private static readonly MethodInfo? StartNewSingleplayerRunMethod =
        AccessTools.GetDeclaredMethods(typeof(NGame))
            .Where(m => m.Name == "StartNewSingleplayerRun")
            .OrderByDescending(m => m.GetParameters().Length)
            .FirstOrDefault();

    private static readonly MethodInfo? GetRandomActListMethod =
        AccessTools.GetDeclaredMethods(typeof(ActModel))
            .Where(m => m.Name == "GetRandomList" && m.IsStatic)
            .OrderByDescending(m => m.GetParameters().Length)
            .FirstOrDefault();

    public static RunState? CurrentRunState() => RunManagerState?.GetValue(RunManager.Instance) as RunState;

    /// <summary>
    /// Names every member this mod depends on that could not be resolved on the running game build. Empty
    /// means the mod is fully functional; non-empty means the Reseed button must stay hidden.
    /// </summary>
    public static IReadOnlyList<string> MissingMembers()
    {
        var missing = new List<string>();
        if (RunManagerState == null) missing.Add("RunManager.State");
        if (StartNewSingleplayerRunMethod == null) missing.Add("NGame.StartNewSingleplayerRun");
        if (GetRandomActListMethod == null) missing.Add("ActModel.GetRandomList");
        return missing;
    }

    public static List<ActModel> GetRandomActList(object rng, UnlockState unlockState)
    {
        var args = BindArguments(GetRandomActListMethod!, new Dictionary<string, object?>
        {
            ["rng"] = rng,
            ["unlockState"] = unlockState,
            ["isMultiplayer"] = false,
        });
        var result = (IEnumerable<ActModel>)GetRandomActListMethod!.Invoke(null, args)!;
        return result.ToList();
    }

    /// <summary>
    /// Binds the arguments for NGame.StartNewSingleplayerRun and returns a closure that starts the run. Binding
    /// is split from invoking so a signature mismatch on this build throws while the current run is still intact,
    /// before the caller tears it down.
    /// </summary>
    public static Func<Task> BindStartNewSingleplayerRun(
        NGame game,
        Player player,
        IReadOnlyList<ActModel> acts,
        IReadOnlyList<ModifierModel> modifiers,
        string seed,
        GameMode gameMode,
        bool isCustomGame,
        int ascensionLevel)
    {
        var method = StartNewSingleplayerRunMethod!;
        var args = BindArguments(method, new Dictionary<string, object?>
        {
            ["player"] = player,
            ["shouldSave"] = true,
            ["acts"] = acts,
            ["modifiers"] = modifiers,
            ["seed"] = seed,
            ["gameMode"] = gameMode,
            ["isCustomGame"] = isCustomGame,
            ["ascensionLevel"] = ascensionLevel,
            ["dailyTime"] = null,
        });
        return () => (Task)method.Invoke(game, args)!;
    }

    /// <summary>
    /// Builds an argument array for <paramref name="method"/> by parameter name. Parameters we have no value for
    /// fall back to their declared default; a required parameter with neither is a hard failure, because guessing
    /// a value for an unknown game parameter could silently start the wrong kind of run.
    /// </summary>
    private static object?[] BindArguments(MethodInfo method, IReadOnlyDictionary<string, object?> values)
    {
        var parameters = method.GetParameters();
        var args = new object?[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
        {
            var p = parameters[i];
            if (p.Name != null && values.TryGetValue(p.Name, out var value))
            {
                args[i] = value;
            }
            else if (p.HasDefaultValue)
            {
                args[i] = p.DefaultValue;
            }
            else
            {
                throw new MissingMemberException(
                    $"{method.DeclaringType?.Name}.{method.Name} has required parameter '{p.Name}' ({p.ParameterType.Name}) this mod does not know how to fill.");
            }
        }
        return args;
    }
}
