// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only

using DareWorldRadio.Models;
using Xunit;

namespace DareWorldRadio.Tests;

public sealed class Settings23CategoriesTests
{
    [Fact]
    public void AppSettings_New23CategoryFields_CloneAndValidateCleanly()
    {
        var original = new AppSettings
        {
            PlaybackBufferMs = 2500,
            AutoSkipBrokenStation = true,
            DefaultSleepTimerMinutes = 45,
            TrayNotificationsEnabled = false,
            ShowSongInTrayTooltip = false,
            StartupScreen = "Favorites"
        };

        var cloned = original.Clone();
        Assert.Equal(2500, cloned.PlaybackBufferMs);
        Assert.True(cloned.AutoSkipBrokenStation);
        Assert.Equal(45, cloned.DefaultSleepTimerMinutes);
        Assert.False(cloned.TrayNotificationsEnabled);
        Assert.False(cloned.ShowSongInTrayTooltip);
        Assert.Equal("Favorites", cloned.StartupScreen);

        // Invalid values fall back to safe defaults
        var invalid = new AppSettings
        {
            PlaybackBufferMs = 50,
            DefaultSleepTimerMinutes = 999,
            StartupScreen = "   "
        };
        invalid.EnsureValidDefaults();
        Assert.Equal(1500, invalid.PlaybackBufferMs);
        Assert.Equal(30, invalid.DefaultSleepTimerMinutes);
        Assert.Equal("Home", invalid.StartupScreen);
    }
}
