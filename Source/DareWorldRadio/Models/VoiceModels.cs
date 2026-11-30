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
