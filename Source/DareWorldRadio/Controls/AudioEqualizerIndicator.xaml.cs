// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DareWorldRadio.Controls;

/// <summary>
/// Lightweight, strictly decorative 5-bar animated audio equalizer indicator.
/// Uses GPU/compositor ScaleTransform.ScaleY (zero WPF layout invalidation) and is excluded
/// from the UI Automation tree so screen readers (NVDA, JAWS, Narrator) never see or stall on it.
/// Automatically stays in calm static mode when a Windows screen reader is active or reduced motion is enabled.
/// </summary>
public partial class AudioEqualizerIndicator : System.Windows.Controls.UserControl
{
    private const uint SPI_GETSCREENREADER = 0x0046;
    private const double MaxBarHeight = 22.0;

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

    /// <summary>
    /// Completely hides this purely decorative indicator and all of its child bars from the WPF
    /// UI Automation control &amp; content views so NVDA, JAWS, and Narrator never traverse it.
    /// </summary>
    protected override AutomationPeer OnCreateAutomationPeer() => new SilentDecorativeAutomationPeer(this);

    private sealed class SilentDecorativeAutomationPeer(FrameworkElement owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override bool IsControlElementCore() => false;
        protected override bool IsContentElementCore() => false;
        protected override System.Collections.Generic.List<AutomationPeer> GetChildrenCore() => [];
    }

    public static bool IsScreenReaderActive()
    {
        try
        {
            return SystemParametersInfo(SPI_GETSCREENREADER, 0, out var active, 0) && active;
        }
        catch
        {
            return false;
        }
    }

    private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AudioEqualizerIndicator eq)
            eq.UpdateTimerState();
    }

    private void UpdateTimerState()
    {
        var allowMotion = AnimationsEnabled && SystemParameters.ClientAreaAnimation && !IsScreenReaderActive();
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
                // Static calm equalizer profile when playing with screen reader / reduced motion / animations off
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
        Bar1Scale.ScaleY = Math.Clamp(h1 / MaxBarHeight, 0.1, 1.0);
        Bar2Scale.ScaleY = Math.Clamp(h2 / MaxBarHeight, 0.1, 1.0);
        Bar3Scale.ScaleY = Math.Clamp(h3 / MaxBarHeight, 0.1, 1.0);
        Bar4Scale.ScaleY = Math.Clamp(h4 / MaxBarHeight, 0.1, 1.0);
        Bar5Scale.ScaleY = Math.Clamp(h5 / MaxBarHeight, 0.1, 1.0);
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, [MarshalAs(UnmanagedType.Bool)] out bool pvParam, uint fWinIni);
}
