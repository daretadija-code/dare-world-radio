// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Windows;
using System.Windows.Media.Animation;
using DareWorldRadio.Services;

namespace DareWorldRadio.Views;

/// <summary>
/// Fast, non-blocking startup splash screen that respects user animation preferences
/// and Windows reduced-motion settings without slowing down application launch.
/// </summary>
public partial class SplashWindow : Window
{
    private readonly bool _allowFade;

    public SplashWindow(string version, string subtitle, bool animationsEnabled)
    {
        InitializeComponent();
        VersionText.Text = $"v{version}";
        SubtitleText.Text = subtitle;
        _allowFade = animationsEnabled && SystemParameters.ClientAreaAnimation;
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
