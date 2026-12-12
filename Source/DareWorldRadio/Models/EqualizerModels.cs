// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Text.Json.Serialization;

namespace DareWorldRadio.Models;

public enum FavoriteSortMode
{
    AddedNewestFirst,
    AddedOldestFirst,
    NameAsc,
    NameDesc,
    Manual
}

public enum AudioOutputMode
{
    Stereo,
    Mono
}

public sealed record EqualizerPresetDefinition(
    string Name,
    float[] BandsDb,
    float PreampDb = 0f);

public static class EqualizerPresets
{
    public static readonly string[] BandLabels =
    [
        "31 Hz", "62 Hz", "125 Hz", "250 Hz", "500 Hz",
        "1 kHz", "2 kHz", "4 kHz", "8 kHz", "16 kHz"
    ];

    public static readonly float[] BandFrequenciesHz =
    [
        31f, 62f, 125f, 250f, 500f,
        1000f, 2000f, 4000f, 8000f, 16000f
    ];

    public const int BandCount = 10;
    public const float MinGainDb = -12f;
    public const float MaxGainDb = 12f;

    public static readonly IReadOnlyList<EqualizerPresetDefinition> BuiltIn =
    [
        new("Normal",       [ 0,  0,  0,  0,  0,  0,  0,  0,  0,  0],  0f),
        new("Pop",          [-1,  1,  3,  4,  3,  0, -1,  1,  2,  3],  0f),
        new("Rock",         [ 4,  3,  2,  0, -1,  0,  2,  3,  4,  4],  0f),
        new("Jazz",         [ 3,  2,  1,  2, -1, -1,  0,  1,  2,  3],  0f),
        new("Classical",    [ 3,  2,  1,  0,  0,  0,  1,  2,  3,  4],  0f),
        new("Dance",        [ 5,  4,  2,  0,  0,  1,  3,  3,  2,  1],  0f),
        new("Electronic",   [ 5,  4,  1,  0, -2,  1,  2,  3,  4,  4],  0f),
        new("Hip-Hop",      [ 6,  5,  3,  1, -1, -1,  1,  1,  2,  3],  0f),
        new("Bass Boost",   [ 7,  6,  4,  2,  0,  0,  0,  0,  0,  0], -1f),
        new("Deep Bass",    [ 9,  7,  5,  2,  0, -1, -1,  0,  0,  1], -2f),
        new("Vocal",        [-2, -2, -1,  2,  4,  4,  3,  1,  0, -1],  1f),
        new("Treble Boost", [ 0,  0,  0,  0,  0,  1,  3,  5,  7,  8], -1f),
        new("Acoustic",     [ 3,  2,  1,  1,  2,  1,  2,  3,  2,  1],  0f),
        new("Podcast",      [-3, -2,  0,  2,  4,  4,  3,  2,  0, -2],  1f),
        new("Speech",       [-4, -3, -1,  2,  5,  5,  4,  2, -1, -3],  2f),
        new("Radio",        [-1,  1,  2,  2,  1,  1,  2,  2,  1,  0],  0f),
        new("Soft",         [ 2,  1,  0, -1,  0,  1,  2,  1,  0, -1],  0f),
        new("Loudness",     [ 5,  4,  1,  0, -1,  0,  1,  3,  5,  4],  1f)
    ];

    public static EqualizerPresetDefinition? FindBuiltIn(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        return BuiltIn.FirstOrDefault(p => p.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class CustomEqualizerProfile
{
    public string Name { get; set; } = string.Empty;
    public float[] BandsDb { get; set; } = new float[EqualizerPresets.BandCount];
    public float PreampDb { get; set; }
    public float BassDb { get; set; }
    public float MidDb { get; set; }
    public float TrebleDb { get; set; }
    public bool BassBoostEnabled { get; set; }
    public int BassBoostStrength { get; set; } = 40;
    public bool VirtualSurroundEnabled { get; set; }
    public int VirtualSurroundStrength { get; set; } = 40;
    public bool LoudnessEnabled { get; set; }
    public int LoudnessStrength { get; set; } = 35;
    public int Balance { get; set; }
    public AudioOutputMode OutputMode { get; set; } = AudioOutputMode.Stereo;

    public CustomEqualizerProfile Clone() => new()
    {
        Name = Name,
        BandsDb = EnsureTenBands(BandsDb),
        PreampDb = Math.Clamp(PreampDb, EqualizerPresets.MinGainDb, EqualizerPresets.MaxGainDb),
        BassDb = Math.Clamp(BassDb, EqualizerPresets.MinGainDb, EqualizerPresets.MaxGainDb),
        MidDb = Math.Clamp(MidDb, EqualizerPresets.MinGainDb, EqualizerPresets.MaxGainDb),
        TrebleDb = Math.Clamp(TrebleDb, EqualizerPresets.MinGainDb, EqualizerPresets.MaxGainDb),
        BassBoostEnabled = BassBoostEnabled,
        BassBoostStrength = Math.Clamp(BassBoostStrength, 0, 100),
        VirtualSurroundEnabled = VirtualSurroundEnabled,
        VirtualSurroundStrength = Math.Clamp(VirtualSurroundStrength, 0, 100),
        LoudnessEnabled = LoudnessEnabled,
        LoudnessStrength = Math.Clamp(LoudnessStrength, 0, 100),
        Balance = Math.Clamp(Balance, -100, 100),
        OutputMode = OutputMode
    };

    public static float[] EnsureTenBands(float[]? source)
    {
        var result = new float[EqualizerPresets.BandCount];
        if (source is null) return result;
        for (var i = 0; i < Math.Min(source.Length, result.Length); i++)
        {
            result[i] = Math.Clamp(source[i], EqualizerPresets.MinGainDb, EqualizerPresets.MaxGainDb);
        }
        return result;
    }
}

public sealed class EqualizerSettings
{
    public bool Enabled { get; set; }
    public string ActivePresetName { get; set; } = "Normal";
    public bool IsCustomProfile { get; set; }
    public float[] BandsDb { get; set; } = new float[EqualizerPresets.BandCount];
    public float PreampDb { get; set; }
    public float BassDb { get; set; }
    public float MidDb { get; set; }
    public float TrebleDb { get; set; }
    public bool BassBoostEnabled { get; set; }
    public int BassBoostStrength { get; set; } = 40;
    public bool VirtualSurroundEnabled { get; set; }
    public int VirtualSurroundStrength { get; set; } = 40;
    public bool LoudnessEnabled { get; set; }
    public int LoudnessStrength { get; set; } = 35;
    public int Balance { get; set; }
    public AudioOutputMode OutputMode { get; set; } = AudioOutputMode.Stereo;
    public List<CustomEqualizerProfile> CustomProfiles { get; set; } = new();

    public void EnsureValidDefaults()
    {
        BandsDb = CustomEqualizerProfile.EnsureTenBands(BandsDb);
        PreampDb = Math.Clamp(PreampDb, EqualizerPresets.MinGainDb, EqualizerPresets.MaxGainDb);
        BassDb = Math.Clamp(BassDb, EqualizerPresets.MinGainDb, EqualizerPresets.MaxGainDb);
        MidDb = Math.Clamp(MidDb, EqualizerPresets.MinGainDb, EqualizerPresets.MaxGainDb);
        TrebleDb = Math.Clamp(TrebleDb, EqualizerPresets.MinGainDb, EqualizerPresets.MaxGainDb);
        BassBoostStrength = Math.Clamp(BassBoostStrength, 0, 100);
        VirtualSurroundStrength = Math.Clamp(VirtualSurroundStrength, 0, 100);
        LoudnessStrength = Math.Clamp(LoudnessStrength, 0, 100);
        Balance = Math.Clamp(Balance, -100, 100);
        if (string.IsNullOrWhiteSpace(ActivePresetName)) ActivePresetName = "Normal";
        CustomProfiles ??= new List<CustomEqualizerProfile>();
        CustomProfiles = CustomProfiles
            .Where(p => p is not null && !string.IsNullOrWhiteSpace(p.Name))
            .Select(p => p.Clone())
            .ToList();
    }

    public EqualizerSettings Clone()
    {
        EnsureValidDefaults();
        return new EqualizerSettings
        {
            Enabled = Enabled,
            ActivePresetName = ActivePresetName,
            IsCustomProfile = IsCustomProfile,
            BandsDb = CustomEqualizerProfile.EnsureTenBands(BandsDb),
            PreampDb = PreampDb,
            BassDb = BassDb,
            MidDb = MidDb,
            TrebleDb = TrebleDb,
            BassBoostEnabled = BassBoostEnabled,
            BassBoostStrength = BassBoostStrength,
            VirtualSurroundEnabled = VirtualSurroundEnabled,
            VirtualSurroundStrength = VirtualSurroundStrength,
            LoudnessEnabled = LoudnessEnabled,
            LoudnessStrength = LoudnessStrength,
            Balance = Balance,
            OutputMode = OutputMode,
            CustomProfiles = CustomProfiles.Select(p => p.Clone()).ToList()
        };
    }

    public void ApplyBuiltInPreset(EqualizerPresetDefinition preset)
    {
        ActivePresetName = preset.Name;
        IsCustomProfile = false;
        BandsDb = CustomEqualizerProfile.EnsureTenBands(preset.BandsDb);
        PreampDb = preset.PreampDb;
        BassDb = 0f;
        MidDb = 0f;
        TrebleDb = 0f;
    }

    public void ApplyCustomProfile(CustomEqualizerProfile profile)
    {
        var copy = profile.Clone();
        ActivePresetName = copy.Name;
        IsCustomProfile = true;
        BandsDb = copy.BandsDb;
        PreampDb = copy.PreampDb;
        BassDb = copy.BassDb;
        MidDb = copy.MidDb;
        TrebleDb = copy.TrebleDb;
        BassBoostEnabled = copy.BassBoostEnabled;
        BassBoostStrength = copy.BassBoostStrength;
        VirtualSurroundEnabled = copy.VirtualSurroundEnabled;
        VirtualSurroundStrength = copy.VirtualSurroundStrength;
        LoudnessEnabled = copy.LoudnessEnabled;
        LoudnessStrength = copy.LoudnessStrength;
        Balance = copy.Balance;
        OutputMode = copy.OutputMode;
    }

    public CustomEqualizerProfile ToCustomProfile(string profileName) => new()
    {
        Name = profileName.Trim(),
        BandsDb = CustomEqualizerProfile.EnsureTenBands(BandsDb),
        PreampDb = PreampDb,
        BassDb = BassDb,
        MidDb = MidDb,
        TrebleDb = TrebleDb,
        BassBoostEnabled = BassBoostEnabled,
        BassBoostStrength = BassBoostStrength,
        VirtualSurroundEnabled = VirtualSurroundEnabled,
        VirtualSurroundStrength = VirtualSurroundStrength,
        LoudnessEnabled = LoudnessEnabled,
        LoudnessStrength = LoudnessStrength,
        Balance = Balance,
        OutputMode = OutputMode
    };

    public void ResetToFactoryDefaults(bool preserveCustomProfiles = true)
    {
        var savedProfiles = preserveCustomProfiles
            ? CustomProfiles.Select(p => p.Clone()).ToList()
            : new List<CustomEqualizerProfile>();

        Enabled = false;
        ActivePresetName = "Normal";
        IsCustomProfile = false;
        BandsDb = new float[EqualizerPresets.BandCount];
        PreampDb = 0f;
        BassDb = 0f;
        MidDb = 0f;
        TrebleDb = 0f;
        BassBoostEnabled = false;
        BassBoostStrength = 40;
        VirtualSurroundEnabled = false;
        VirtualSurroundStrength = 40;
        LoudnessEnabled = false;
        LoudnessStrength = 35;
        Balance = 0;
        OutputMode = AudioOutputMode.Stereo;
        CustomProfiles = savedProfiles;
    }

    /// <summary>
    /// Computes the effective 10-band dB gains combining individual 10-band sliders,
    /// Bass/Mid/Treble quick tone controls, Bass Boost low-shelf, and Loudness contour.
    /// </summary>
    public float[] ComputeEffective10Bands()
    {
        var bands = CustomEqualizerProfile.EnsureTenBands(BandsDb);
        var effective = new float[EqualizerPresets.BandCount];

        // Bass Boost low-frequency shelf (+0..+8 dB across 31/62/125/250 Hz)
        var bbScale = BassBoostEnabled ? (BassBoostStrength / 100f) : 0f;
        float[] bbCurve = [8.0f, 6.5f, 4.0f, 1.5f, 0f, 0f, 0f, 0f, 0f, 0f];

        // Loudness Fletcher-Munson equal-loudness contour
        var loudScale = LoudnessEnabled ? (LoudnessStrength / 100f) : 0f;
        float[] loudCurve = [5.0f, 4.0f, 2.0f, 0.5f, 0f, 0.5f, 1.5f, 3.0f, 4.5f, 3.5f];

        for (var i = 0; i < EqualizerPresets.BandCount; i++)
        {
            var toneOffset = i switch
            {
                0 or 1 or 2 => BassDb,
                3 or 4 or 5 or 6 => MidDb,
                _ => TrebleDb
            };
            var combined = bands[i] + toneOffset + (bbCurve[i] * bbScale) + (loudCurve[i] * loudScale);
            effective[i] = Math.Clamp(combined, -18f, 18f);
        }
        return effective;
    }

    public float ComputeEffectivePreampDb()
    {
        var loudMakeup = LoudnessEnabled ? (LoudnessStrength / 100f) * 3.0f : 0f;
        return Math.Clamp(PreampDb + loudMakeup, -15f, 15f);
    }
}
