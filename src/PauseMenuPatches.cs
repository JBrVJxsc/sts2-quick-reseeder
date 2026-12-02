using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;
using MegaCrit.Sts2.addons.mega_text;

namespace QuickReseed;

/// <summary>
/// Each Harmony entry point is a guarded shell around a [NoInlining] worker. If the running game build lacks a
/// member a worker references, the JIT throws MissingMethodException / MissingFieldException when compiling
/// that worker, which happens on the call inside the try below. The vanilla pause menu is never affected; the
/// Reseed button just stays disabled.
/// </summary>
[HarmonyPatch]
internal static class PauseMenuPatches
{
    // Both buttons sit directly above Give Up, in this order.
    private static readonly RestartMode[] Modes = { RestartMode.NewSeed, RestartMode.SameSeed };

    private static string ButtonName(RestartMode mode) =>
        mode == RestartMode.SameSeed ? "QuickReplaySeedButton" : "QuickReseedButton";

    private static string LabelKey(RestartMode mode) =>
        mode == RestartMode.SameSeed ? Strings.ReplayButtonKey : Strings.ButtonKey;

    [HarmonyPatch(typeof(NPauseMenu), "_Ready")]
    [HarmonyPostfix]
    private static void ReadyPostfix(
        Control ____buttonContainer,
        NPauseMenuButton ____settingsButton,
        NPauseMenuButton ____giveUpButton)
    {
        foreach (var mode in Modes)
        {
            try
            {
                AddButton(mode, ____buttonContainer, ____settingsButton, ____giveUpButton);
            }
            catch (Exception e)
            {
                Log.Error($"[QuickReseed] Failed to create {mode} pause menu button: {e}");
            }
        }
    }

    [HarmonyPatch(typeof(NPauseMenu), "Initialize")]
    [HarmonyPostfix]
    private static void InitializePostfix(Control ____buttonContainer)
    {
        try
        {
            RefreshButtons(____buttonContainer);
        }
        catch (Exception e)
        {
            Log.Error($"[QuickReseed] Failed to refresh pause menu buttons: {e}");
            TryDisable(____buttonContainer);
        }
    }

    [HarmonyPatch(typeof(NPauseMenu), "CloseToMenu")]
    [HarmonyPrefix]
    private static void CloseToMenuPrefix(Control ____buttonContainer)
    {
        TryDisable(____buttonContainer);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddButton(RestartMode mode, Control container, NPauseMenuButton settingsButton, NPauseMenuButton giveUpButton)
    {
        if (container.GetNodeOrNull<NPauseMenuButton>(ButtonName(mode)) != null)
        {
            return;
        }

        var button = (NPauseMenuButton)settingsButton.Duplicate();
        button.Name = ButtonName(mode);

        // Duplicate() shares the ShaderMaterial with the source button, so hovering one would light up both.
        var image = button.GetNode<TextureRect>("ButtonImage");
        image.Material = (ShaderMaterial)image.Material.Duplicate();

        container.AddChild(button);
        // Inserting each one at Give Up's current index stacks them above it in creation order.
        container.MoveChild(button, giveUpButton.GetIndex());
        SetLabel(mode, button);
        button.Connect(NClickableControl.SignalName.Released, Callable.From<NButton>(_ => OnPressed(mode, container)));
        RebuildFocusChain(container);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RefreshButtons(Control container)
    {
        var reason = Reseeder.WhyCannotReseed();
        foreach (var mode in Modes)
        {
            var button = container.GetNodeOrNull<NPauseMenuButton>(ButtonName(mode));
            if (button == null) continue;

            // NPauseMenu only sets its labels in _Ready; re-applying ours each time the menu opens picks up a
            // language change made in Settings since then.
            SetLabel(mode, button);

            if (reason == null)
            {
                button.Enable();
            }
            else
            {
                button.Disable();
            }
        }
        if (reason != null) Log.Info($"[QuickReseed] Restart buttons disabled: {reason}");
    }

    private static void TryDisable(Control container)
    {
        foreach (var mode in Modes)
        {
            try
            {
                container.GetNodeOrNull<NPauseMenuButton>(ButtonName(mode))?.Disable();
            }
            catch (Exception e)
            {
                Log.Error($"[QuickReseed] Failed to disable {mode} pause menu button: {e}");
            }
        }
    }

    private static void SetLabel(RestartMode mode, NPauseMenuButton button)
    {
        button.GetNode<MegaLabel>("Label").SetTextAutoSize(Strings.Get(LabelKey(mode)));
    }

    private static void OnPressed(RestartMode mode, Control container)
    {
        _ = ConfirmAndReseedGuardedAsync(mode, container);
    }

    /// <summary>
    /// Swallows and logs everything instead of using TaskHelper.RunSafely, which rethrows and reports to the
    /// game's Sentry — a mod failure is not a game crash and should not be filed as one.
    /// </summary>
    private static async Task ConfirmAndReseedGuardedAsync(RestartMode mode, Control container)
    {
        try
        {
            await ConfirmAndReseedAsync(mode, container);
        }
        catch (Exception e)
        {
            Log.Error($"[QuickReseed] {mode} flow failed: {e}");
        }
    }

    /// <summary>
    /// Disables every pause-menu button, like NPauseMenu.CloseToMenu does before leaving the run, and returns an
    /// action that re-enables exactly the ones it disabled (Give Up, say, may already have been disabled).
    /// </summary>
    private static Action LockPauseMenu(Control container)
    {
        var locked = container.GetChildren().OfType<NPauseMenuButton>().Where(b => b.IsEnabled).ToList();
        foreach (var button in locked) button.Disable();
        return () =>
        {
            foreach (var button in locked)
            {
                if (GodotObject.IsInstanceValid(button)) button.Enable();
            }
        };
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task ConfirmAndReseedAsync(RestartMode restartMode, Control container)
    {
        if (Reseeder.WhyCannotReseed() is { } reason)
        {
            Log.Warn($"[QuickReseed] Ignoring press: {reason}");
            return;
        }

        var plan = Reseeder.CapturePlan(Compat.CurrentRunState()!, restartMode);
        var (character, mode) = Reseeder.DescribeForUi(plan);
        var sameSeed = restartMode == RestartMode.SameSeed;

        var modalContainer = NModalContainer.Instance;
        if (modalContainer == null || modalContainer.OpenModal != null)
        {
            // NModalContainer.Add silently refuses a second modal; showing ours would leave a detached popup
            // whose confirmation never completes.
            Log.Warn("[QuickReseed] Another modal is open, ignoring press");
            return;
        }
        var popup = NGenericPopup.Create();
        if (popup == null) return;
        modalContainer.Add(popup);

        // WaitForConfirmation only takes loc-table keys. It wires the buttons and sets placeholder text
        // synchronously before returning, so the raw-string SetText overload below overwrites it before the
        // first frame is drawn.
        var confirmation = popup.WaitForConfirmation(
            body: new LocString("main_menu_ui", "ABANDON_RUN_CONFIRMATION.body"),
            header: new LocString("main_menu_ui", "ABANDON_RUN_CONFIRMATION.header"),
            noButton: new LocString("main_menu_ui", "GENERIC_POPUP.cancel"),
            yesButton: new LocString("main_menu_ui", "GENERIC_POPUP.confirm"));
        popup.GetNode<NVerticalPopup>("VerticalPopup").SetText(
            Strings.Get(sameSeed ? Strings.ReplayHeaderKey : Strings.HeaderKey),
            string.Format(Strings.Get(sameSeed ? Strings.ReplayBodyKey : Strings.BodyKey), character, mode));

        var confirmed = await confirmation;
        if (!confirmed)
        {
            Log.Info($"[QuickReseed] {restartMode} cancelled");
            return;
        }

        // Re-check: the run may have ended (e.g. died to a delayed effect) while the popup was open.
        if (Reseeder.WhyCannotReseed() is { } lateReason)
        {
            Log.Warn($"[QuickReseed] {restartMode} aborted after confirm: {lateReason}");
            return;
        }

        Action? unlock = null;
        await Reseeder.ReseedAsync(
            plan,
            lockUi: () => unlock = LockPauseMenu(container),
            unlockUi: () => unlock?.Invoke());
    }

    private static void RebuildFocusChain(Control container)
    {
        List<NPauseMenuButton> buttons = container.GetChildren().OfType<NPauseMenuButton>().Where(b => b.Visible).ToList();
        for (var i = 0; i < buttons.Count; i++)
        {
            var self = buttons[i].GetPath();
            buttons[i].FocusNeighborLeft = self;
            buttons[i].FocusNeighborRight = self;
            buttons[i].FocusNeighborTop = buttons[i > 0 ? i - 1 : buttons.Count - 1].GetPath();
            buttons[i].FocusNeighborBottom = buttons[i < buttons.Count - 1 ? i + 1 : 0].GetPath();
        }
    }
}
