using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Unlocks;

namespace QuickReseed;

/// <summary>Whether a restart keeps the current seed or rolls a new one.</summary>
internal enum RestartMode
{
    /// <summary>Reseed: same character and mode, brand-new random seed.</summary>
    NewSeed,

    /// <summary>Replay Seed: the same run again from the start, on the same seed.</summary>
    SameSeed,
}

/// <summary>
/// Everything needed to start the restarted run, snapshotted from the live RunState before it is torn down.
///
/// For <see cref="RestartMode.SameSeed"/> the seed, act list and unlock state are the ones the current run started
/// with. Re-deriving them would not reproduce the run: acts are rolled against current progress (an act that was
/// undiscovered at the start is force-picked, and is discovered by now), and pools depend on unlocks, which may
/// have grown since. The player's UnlockState is the snapshot taken at run start ("the unlocks are saved into the
/// run save file"), so reusing it reproduces the original pools exactly.
/// </summary>
internal sealed record ReseedPlan(
    RestartMode Mode,
    CharacterModel Character,
    bool IsPlayingRotatingCharacter,
    GameMode GameMode,
    bool IsCustomGame,
    int AscensionLevel,
    IReadOnlyList<SerializableModifier> Modifiers,
    string OriginalSeed,
    IReadOnlyList<ActModel> OriginalActs,
    SerializableUnlockState OriginalUnlockState);

internal static class Reseeder
{
    private const ulong SingleplayerNetId = NetSingleplayerGameService.defaultNetId;

    private static bool _isReseeding;

    /// <summary>
    /// True only between our wipe to black finishing and the new run's first act being entered. Read by
    /// SkipRedundantRoomFadeOutPatch: inside this window a room fade-out would animate an already-black screen.
    /// </summary>
    public static bool IsScreenAlreadyBlack { get; private set; }

    public static bool IsReseeding => _isReseeding;

    /// <summary>
    /// Why the current run can't be reseeded, or null if it can.
    /// </summary>
    public static string? WhyCannotReseed()
    {
        if (_isReseeding) return "a reseed is already in progress";

        var missing = Compat.MissingMembers();
        if (missing.Count > 0) return "unsupported game build, missing: " + string.Join(", ", missing);

        var runManager = RunManager.Instance;
        if (runManager == null || !runManager.IsInProgress) return "no run in progress";
        if (runManager.NetService?.Type != NetGameType.Singleplayer) return "not a singleplayer run";

        var state = Compat.CurrentRunState();
        if (state == null) return "run state unavailable";
        if (state.IsGameOver) return "run is already over";
        if (state.Players.Count != 1) return "expected exactly one player";

        // A daily run's seed *is* the daily: it fixes the acts, modifiers and leaderboard date shared by every
        // player. A different seed is no longer that daily, and its score must not be uploaded to that board.
        if (state.GameMode == GameMode.Daily) return "daily runs are defined by their seed";

        return null;
    }

    public static ReseedPlan CapturePlan(RunState state, RestartMode mode)
    {
        var player = state.Players[0];
        return new ReseedPlan(
            Mode: mode,
            Character: player.Character,
            IsPlayingRotatingCharacter: player.ExtraFields.IsPlayingRotatingCharacter,
            GameMode: state.GameMode,
            IsCustomGame: state.IsCustomGame,
            AscensionLevel: state.AscensionLevel,
            // The live modifiers are mutable and OnRunCreated has already run on them. Round-tripping through the
            // serializable form yields fresh mutable copies, the same path lobby network messages use.
            Modifiers: state.Modifiers.Select(m => m.ToSerializable()).ToList(),
            OriginalSeed: state.Rng.StringSeed,
            // The run holds mutable act instances; map each back to its canonical model, as ActModel.FromSave does.
            OriginalActs: state.Acts.Select(a => ModelDb.GetById<ActModel>(a.Id)).ToList(),
            // Serialized now so the new run gets its own copy, never a reference into the run being torn down.
            OriginalUnlockState: player.UnlockState.ToSerializable());
    }

    /// <summary>
    /// Mirrors StartRunLobby.BeginRunLocally + the per-mode StartNewSingleplayerRun screens: acts are rolled from
    /// an RNG keyed on the new seed, so reusing the old act list would leak the old seed into the new run.
    /// </summary>
    public static List<ActModel> RollActs(string seed, UnlockState unlockState)
    {
        var rng = new Rng(StringHelper.GetDeterministicHashCode(seed), "act_selection");
        return Compat.GetRandomActList(rng, unlockState);
    }

    public static async Task ReseedAsync(ReseedPlan plan, Action lockUi, Action unlockUi)
    {
        if (_isReseeding)
        {
            Log.Info("[QuickReseed] Reseed already in progress, ignoring request");
            return;
        }

        var game = NGame.Instance;
        if (game == null)
        {
            Log.Error("[QuickReseed] NGame.Instance is null, cannot reseed");
            return;
        }

        _isReseeding = true;
        var uiLocked = false;
        var tornDown = false;
        try
        {
            // Everything that can fail on bad input runs before CleanUp(): until then the current run is untouched
            // and an exception just leaves the player where they were.
            string seed;
            UnlockState unlockState;
            List<ActModel> acts;
            if (plan.Mode == RestartMode.SameSeed)
            {
                seed = plan.OriginalSeed;
                unlockState = UnlockState.FromSerializable(plan.OriginalUnlockState);
                acts = plan.OriginalActs.ToList();
            }
            else
            {
                seed = SeedHelper.GetRandomSeed();
                // Same source every lobby screen uses for the local host player.
                unlockState = new UnlockState(SaveManager.Instance.Progress);
                acts = RollActs(seed, unlockState);
            }
            var modifiers = plan.Modifiers.Select(ModifierModel.FromSerializable).ToList();
            var player = Player.CreateForNewRun(plan.Character, unlockState, SingleplayerNetId);
            player.ExtraFields.IsPlayingRotatingCharacter = plan.IsPlayingRotatingCharacter;
            var startRun = Compat.BindStartNewSingleplayerRun(
                game, player, acts, modifiers, seed, plan.GameMode, plan.IsCustomGame, plan.AscensionLevel);

            Log.Info(
                $"[QuickReseed] {(plan.Mode == RestartMode.SameSeed ? "Replaying seed" : "Reseeding")}: " +
                $"character={plan.Character.Id.Entry} mode={plan.GameMode} custom={plan.IsCustomGame} " +
                $"ascension={plan.AscensionLevel} modifiers={modifiers.Count} acts={string.Join(",", acts.Select(a => a.Id.Entry))} " +
                $"seed={seed}");

            // The transition only swallows input once its fade has finished, and not at all in Instant fast
            // mode, so the old pause menu stays clickable through the load. Lock it first: a Give Up click
            // landing here would otherwise abandon the run that is being created.
            lockUi();
            uiLocked = true;

            // Fade, then tear down: the same order NGame.ReturnToMainMenu uses. Music stops only once the
            // screen is dark, so a failed fade leaves the current run exactly as it was.
            SfxCmd.Play(player.Character.CharacterTransitionSfx);
            await game.Transition.FadeOut(0.8f, player.Character.CharacterSelectTransitionPath);

            tornDown = true;
            NRunMusicController.Instance?.StopMusic();
            RunManager.Instance.CleanUp();
            game.ReactionContainer.InitializeNetworking(new NetSingleplayerGameService());
            IsScreenAlreadyBlack = true;
            await startRun();

            Log.Info($"[QuickReseed] {(plan.Mode == RestartMode.SameSeed ? "Replay" : "Reseed")} complete, seed {seed}");
        }
        catch (Exception e)
        {
            Log.Error($"[QuickReseed] Reseed failed (uiLocked={uiLocked}, tornDown={tornDown}): {e}");
            if (tornDown)
            {
                try
                {
                    RunManager.Instance.CleanUp();
                }
                catch (Exception cleanupError)
                {
                    Log.Error($"[QuickReseed] Cleanup after failed reseed also failed: {cleanupError}");
                }
                await game.ReturnToMainMenuWithInternalError(e);
            }
            else if (uiLocked)
            {
                // The run was never touched; undo the lock and any partial fade so the player can carry on.
                unlockUi();
                await game.Transition.FadeIn();
            }
        }
        finally
        {
            IsScreenAlreadyBlack = false;
            _isReseeding = false;
        }
    }

    /// <summary>
    /// Localized "{character}" and "{mode}" fragments for the confirmation body, built from the game's own loc
    /// tables so they read exactly like the rest of the UI in every language.
    /// </summary>
    public static (string Character, string Mode) DescribeForUi(ReseedPlan plan)
    {
        var character = plan.Character.Title.GetFormattedText();
        var modeKey = plan.IsCustomGame
            ? "GAME_MODE.custom"
            : plan.GameMode switch
            {
                GameMode.Standard => "GAME_MODE.standard",
                GameMode.Daily => "GAME_MODE.daily",
                GameMode.Blitz => "GAME_MODE.blitz",
                GameMode.Dread => "GAME_MODE.dread",
                _ => "GAME_MODE.unknown",
            };
        var mode = LocString.GetIfExists("run_history", modeKey)?.GetFormattedText() ?? plan.GameMode.ToString();
        return (character, mode);
    }
}
