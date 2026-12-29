// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media.Animation;
using DareWorldRadio.Controls;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

/// <summary>
/// Fast, non-blocking startup splash screen that respects user animation preferences
/// and Windows reduced-motion settings without slowing down application launch.
/// Hidden from UI Automation so screen readers (NVDA, JAWS, Narrator) never stall on it.
/// </summary>
public partial class SplashWindow : Window
{
    private readonly bool _allowFade;

    public SplashWindow(string version, string subtitle, bool animationsEnabled)
    {
        InitializeComponent();
        VersionText.Text = $"v{version}";
        SubtitleText.Text = subtitle;
        _allowFade = animationsEnabled && SystemParameters.ClientAreaAnimation && !AudioEqualizerIndicator.IsScreenReaderActive();
        if (_allowFade)
        {
            Opacity = 0.0;
            Loaded += (_, _) =>
            {
                var fadeIn = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(160));
                BeginAnimation(OpacityProperty, fadeIn);
            };
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new SilentSplashAutomationPeer(this);

    private sealed class SilentSplashAutomationPeer(Window owner) : WindowAutomationPeer(owner)
    {
        protected override bool IsControlElementCore() => false;
        protected override bool IsContentElementCore() => false;
        protected override List<AutomationPeer> GetChildrenCore() => [];
    }

    public void CloseGracefully()
    {
        if (!IsVisible)
        {
            try { Close(); } catch { }
            return;
        }

        if (!_allowFade)
        {
            try { Close(); } catch { }
            return;
        }

        var fadeOut = new DoubleAnimation(Opacity, 0.0, TimeSpan.FromMilliseconds(150));
        fadeOut.Completed += (_, _) => { try { Close(); } catch { } };
        BeginAnimation(OpacityProperty, fadeOut);
    }
}
