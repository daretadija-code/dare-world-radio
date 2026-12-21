// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Diagnostics;
using System.Windows;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

/// <summary>
/// Executes Sleep Timer and Scheduled Recording end actions safely.
/// System power actions (Sleep / Shutdown) ALWAYS require explicit user confirmation
/// with a clear Cancel option so the computer is never powered off unexpectedly.
/// </summary>
public static class PowerAndEndActionService
{
    public static bool RequiresUserConfirmation(TimerEndAction action) =>
        action is TimerEndAction.SleepComputer or TimerEndAction.ShutdownComputer;

    public static void ExecutePowerAction(TimerEndAction action, LogService log, Func<TimerEndAction, bool>? confirmCallback = null)
    {
        if (!RequiresUserConfirmation(action)) return;

        var confirmed = confirmCallback is not null && confirmCallback(action);
        if (!confirmed)
        {
            log.Info($"Power end action '{action}' cancelled by user.");
            return;
        }

        try
        {
            if (action == TimerEndAction.ShutdownComputer)
            {
                log.Info("Executing confirmed computer shutdown (30s grace period via shutdown.exe).");
                Process.Start(new ProcessStartInfo
                {
                    FileName = "shutdown.exe",
                    Arguments = "/s /t 30 /c \"Dare World Radio scheduled shutdown\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            else if (action == TimerEndAction.SleepComputer)
            {
                log.Info("Executing confirmed computer sleep.");
                Process.Start(new ProcessStartInfo
                {
                    FileName = "rundll32.exe",
                    Arguments = "powrprof.dll,SetSuspendState 0,1,0",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
        }
        catch (Exception ex)
        {
            log.Error($"Failed to execute power action '{action}'.", ex);
        }
    }

    public static bool ShowPowerConfirmationDialog(TimerEndAction action, LocalizationService loc, AccessibilityService a11y)
    {
        var title = action == TimerEndAction.ShutdownComputer
            ? loc["Power_ShutdownTitle"]
            : loc["Power_SleepTitle"];
        var msg = action == TimerEndAction.ShutdownComputer
            ? loc["Power_ShutdownConfirm"]
            : loc["Power_SleepConfirm"];

        a11y.Announce(msg, assertive: true);
        var result = System.Windows.MessageBox.Show(
            msg,
            title,
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        return result == MessageBoxResult.Yes;
    }
}
