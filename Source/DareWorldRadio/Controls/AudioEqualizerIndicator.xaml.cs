// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DareWorldRadio.Controls;

/// <summary>
/// Lightweight, strictly decorative 5-bar animated audio equalizer indicator.
/// Uses a low-CPU 140ms timer that runs ONLY while audio is actively playing,
/// animations are enabled in user settings, and OS reduced-motion allows animations.
/// Screen readers never announce this decorative control; playback state is always exposed via text/UIA.
/// </summary>
public partial class AudioEqualizerIndicator : System.Windows.Controls.UserControl
{
    private static readonly double[][] Frames =
    [
        [6, 14, 20, 12, 8],
        [12, 20, 10, 18, 14],
        [18, 9, 16, 21, 9],
        [9, 17, 22, 8, 16],
        [15, 11, 13, 19, 11],
        [7, 19, 15, 11, 18]
    ];

    private readonly DispatcherTimer _timer;
    private int _frameIndex;

    public static readonly DependencyProperty IsActiveProperty =
        DependencyProperty.Register(nameof(IsActive), typeof(bool), typeof(AudioEqualizerIndicator),
            new PropertyMetadata(false, OnStateChanged));

    public static readonly DependencyProperty AnimationsEnabledProperty =
        DependencyProperty.Register(nameof(AnimationsEnabled), typeof(bool), typeof(AudioEqualizerIndicator),
            new PropertyMetadata(true, OnStateChanged));

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public bool AnimationsEnabled
    {
        get => (bool)GetValue(AnimationsEnabledProperty);
        set => SetValue(AnimationsEnabledProperty, value);
    }

    public AudioEqualizerIndicator()
    {
        InitializeComponent();
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(140)
        };
        _timer.Tick += OnTick;
        Loaded += (_, _) => UpdateTimerState();
        Unloaded += (_, _) => _timer.Stop();
        IsVisibleChanged += (_, _) => UpdateTimerState();
    }

    private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AudioEqualizerIndicator eq)
            eq.UpdateTimerState();
    }

    private void UpdateTimerState()
    {
        var allowMotion = AnimationsEnabled && SystemParameters.ClientAreaAnimation;
        if (IsActive && allowMotion && IsLoaded && IsVisible)
        {
            Opacity = 1.0;
            if (!_timer.IsEnabled)
                _timer.Start();
        }
        else
        {
            _timer.Stop();
            if (IsActive)
            {
                // Static calm equalizer profile when playing with reduced motion / animations off
                ApplyHeights(8, 14, 18, 13, 9);
                Opacity = 0.85;
            }
            else
            {
                // Idle resting baseline
                ApplyHeights(4, 6, 8, 6, 4);
                Opacity = 0.35;
            }
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var f = Frames[_frameIndex % Frames.Length];
        _frameIndex++;
        ApplyHeights(f[0], f[1], f[2], f[3], f[4]);
    }

    private void ApplyHeights(double h1, double h2, double h3, double h4, double h5)
    {
        Bar1.Height = h1;
        Bar2.Height = h2;
        Bar3.Height = h3;
        Bar4.Height = h4;
        Bar5.Height = h5;
    }
}
