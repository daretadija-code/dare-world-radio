// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

namespace DareWorldRadio.Models;

public enum VoiceCommandAction
{
    Unknown,
    PlayRadio,
    StopRadio,
    PausePlayback,
    VolumeUp,
    VolumeDown,
    Mute,
    Unmute,
    NextStation,
    PreviousStation,
    PlayNamedStation,
    OpenFavorites,
    OpenSettings,
    CloseApplication
}

public enum VoiceRecognitionStatus
{
    Off,
    DownloadingModel,
    Initializing,
    Listening,
    Processing,
    Unavailable,
    Error
}

public sealed record VoiceLanguageOption(string Code, string WhisperLanguageCode, string DisplayName)
{
    public override string ToString() => DisplayName;
}

public sealed record VoiceCommandParseResult(
    VoiceCommandAction Action,
    string RawText,
    string? TargetStationQuery = null);
