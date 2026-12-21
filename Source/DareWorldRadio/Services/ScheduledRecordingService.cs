// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text.Json;
using DareWorldRadio.Models;

namespace DareWorldRadio.Services;

public enum ScheduledRecordingStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled
}

public sealed class ScheduledRecordingJob
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string StationUuid { get; set; } = string.Empty;
    public string StationName { get; set; } = string.Empty;
    public string StationUrl { get; set; } = string.Empty;
    public string BackupUrl1 { get; set; } = string.Empty;
    public DateTime StartLocal { get; set; }
    public DateTime EndLocal { get; set; }
    public RecordingFormat Format { get; set; } = RecordingFormat.Mp3;
    public int BitrateKbps { get; set; } = 128;
    public ScheduleRecurrence Recurrence { get; set; } = ScheduleRecurrence.OneTime;
    public bool MuteDuringRecording { get; set; } = false;
    public TimerEndAction EndAction { get; set; } = TimerEndAction.StopRecording;
    public bool Enabled { get; set; } = true;
    public ScheduledRecordingStatus Status { get; set; } = ScheduledRecordingStatus.Pending;
    public string OutputFilePath { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;

    public string TimeWindowDisplay => $"{StartLocal:dd.MM.yyyy. HH:mm} – {EndLocal:HH:mm}";
    public string AccessibleLabel => $"{StationName}, {TimeWindowDisplay}, {Recurrence}, {Format} {BitrateKbps} kbps, {Status}";
    public override string ToString() => AccessibleLabel;

    public bool TryAdvanceRecurrence()
    {
        if (Recurrence == ScheduleRecurrence.OneTime) return false;
        var duration = EndLocal - StartLocal;
        StartLocal = Recurrence switch
        {
            ScheduleRecurrence.Daily => StartLocal.AddDays(1),
            ScheduleRecurrence.Weekly => StartLocal.AddDays(7),
            ScheduleRecurrence.Monthly => StartLocal.AddMonths(1),
            _ => StartLocal
        };
        EndLocal = StartLocal + duration;
        Status = ScheduledRecordingStatus.Pending;
        ErrorMessage = string.Empty;
        return true;
    }
}

/// <summary>
/// Manages scheduled radio recordings on Windows. Runs on a background timer so scheduled
/// recordings start and stop automatically even while Dare World Radio is minimized.
/// </summary>
public sealed class ScheduledRecordingService : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _storagePath;
    private readonly RecordingService _recorder;
    private readonly LogService _log;
    private readonly object _sync = new();
    private readonly List<ScheduledRecordingJob> _jobs = [];
    private System.Threading.Timer? _timer;
    private string? _runningJobId;
    private int _tickInFlight;
    private bool _disposed;

    public event EventHandler? SchedulesChanged;
    public event EventHandler<string>? StatusNotification;
    public event EventHandler<TimerEndAction>? EndActionRequested;

    public ScheduledRecordingService(AppPaths paths, RecordingService recorder, LogService log)
    {
        _storagePath = Path.Combine(paths.DataDirectory, "scheduled_recordings.json");
        _recorder = recorder;
        _log = log;
        LoadFromDisk();
    }

    public void Start()
    {
        if (_disposed) return;
        _timer?.Dispose();
        _timer = new System.Threading.Timer(_ => _ = CheckSchedulesAsync(), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5));
    }

    public IReadOnlyList<ScheduledRecordingJob> GetJobs()
    {
        lock (_sync)
        {
            return _jobs.OrderBy(j => j.StartLocal).ToList();
        }
    }

    public ScheduledRecordingJob AddSchedule(
        RadioStation station,
        DateTime startLocal,
        DateTime endLocal,
        RecordingFormat format,
        int bitrateKbps,
        ScheduleRecurrence recurrence = ScheduleRecurrence.OneTime,
        bool muteDuringRecording = false,
        TimerEndAction endAction = TimerEndAction.StopRecording)
    {
        if (station is null) throw new ArgumentNullException(nameof(station));
        if (endLocal <= startLocal) throw new ArgumentException("End time must be after start time.", nameof(endLocal));

        var job = new ScheduledRecordingJob
        {
            Id = Guid.NewGuid().ToString("N"),
            StationUuid = station.StationUuid,
            StationName = station.Name,
            StationUrl = station.EffectiveStreamUrl,
            BackupUrl1 = station.BackupUrl1 ?? string.Empty,
            StartLocal = startLocal,
            EndLocal = endLocal,
            Format = format,
            BitrateKbps = bitrateKbps,
            Recurrence = recurrence,
            MuteDuringRecording = muteDuringRecording,
            EndAction = endAction,
            Enabled = true,
            Status = ScheduledRecordingStatus.Pending
        };

        lock (_sync)
        {
            _jobs.Add(job);
            SaveToDiskUnlocked();
        }

        _log.Info($"Scheduled recording added: '{job.StationName}' ({job.TimeWindowDisplay}, {job.Format} {job.BitrateKbps}kbps)");
        SchedulesChanged?.Invoke(this, EventArgs.Empty);
        return job;
    }

    public bool RemoveSchedule(string jobId)
    {
        bool removed;
        lock (_sync)
        {
            var idx = _jobs.FindIndex(j => string.Equals(j.Id, jobId, StringComparison.OrdinalIgnoreCase));
            removed = idx >= 0;
            if (removed)
            {
                _jobs.RemoveAt(idx);
                SaveToDiskUnlocked();
            }
        }
        if (removed)
        {
            UnregisterWindowsTaskSchedulerJob(jobId);
            SchedulesChanged?.Invoke(this, EventArgs.Empty);
        }
        return removed;
    }

    public static string GetWindowsTaskName(string jobId) => $"DareWorldRadio_Sched_{jobId}";

    /// <summary>
    /// Registers a per-user Windows Task Scheduler task (schtasks.exe) that launches Dare World Radio
    /// minimized 1 minute before the scheduled recording starts. Works while logged in / waking from sleep
    /// (if wake timers are enabled in Windows), but cannot power on a completely shut-down computer.
    /// </summary>
    public bool RegisterWindowsTaskSchedulerJob(ScheduledRecordingJob job, out string detail)
    {
        detail = string.Empty;
        try
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            {
                detail = "Executable path not available.";
                return false;
            }
            var launchTime = job.StartLocal.AddMinutes(-1);
            if (launchTime < DateTime.Now.AddMinutes(1))
                launchTime = job.StartLocal;

            var scheduleFlag = job.Recurrence switch
            {
                ScheduleRecurrence.Daily => "DAILY",
                ScheduleRecurrence.Weekly => "WEEKLY",
                ScheduleRecurrence.Monthly => "MONTHLY",
                _ => "ONCE"
            };
            var taskName = GetWindowsTaskName(job.Id);
            var st = launchTime.ToString("HH:mm");
            var sd = launchTime.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
            var args = $"/Create /F /TN \"{taskName}\" /TR \"\\\"{exePath}\\\" --minimized\" /SC {scheduleFlag} /ST {st}";
            if (scheduleFlag == "ONCE")
                args += $" /SD {sd}";

            using var proc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            if (proc is null)
            {
                detail = "Could not start schtasks.exe.";
                return false;
            }
            proc.WaitForExit(6000);
            var stdout = proc.StandardOutput.ReadToEnd().Trim();
            var stderr = proc.StandardError.ReadToEnd().Trim();
            if (proc.ExitCode == 0)
            {
                detail = taskName;
                _log.Info($"Registered Windows Task Scheduler job '{taskName}' ({scheduleFlag} at {st}).");
                return true;
            }
            detail = !string.IsNullOrWhiteSpace(stderr) ? stderr : stdout;
            _log.Warn($"schtasks.exe failed ({proc.ExitCode}): {detail}");
            return false;
        }
        catch (Exception ex)
        {
            detail = ex.Message;
            _log.Warn("RegisterWindowsTaskSchedulerJob failed.", ex);
            return false;
        }
    }

    public void UnregisterWindowsTaskSchedulerJob(string jobId)
    {
        try
        {
            var taskName = GetWindowsTaskName(jobId);
            using var proc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = $"/Delete /F /TN \"{taskName}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            proc?.WaitForExit(4000);
        }
        catch { }
    }

    internal async Task CheckSchedulesAsync(DateTime? nowOverride = null)
    {
        if (_disposed || Interlocked.Exchange(ref _tickInFlight, 1) == 1) return;
        try
        {
            var now = nowOverride ?? DateTime.Now;
            ScheduledRecordingJob? jobToStart = null;
            ScheduledRecordingJob? jobToStop = null;
            bool changed = false;

            lock (_sync)
            {
                if (!string.IsNullOrWhiteSpace(_runningJobId))
                {
                    var active = _jobs.FirstOrDefault(j => j.Id == _runningJobId);
                    if (active is not null && now >= active.EndLocal)
                    {
                        jobToStop = active;
                    }
                }

                if (jobToStop is null && string.IsNullOrWhiteSpace(_runningJobId))
                {
                    foreach (var j in _jobs.Where(x => x.Enabled && x.Status == ScheduledRecordingStatus.Pending).OrderBy(x => x.StartLocal))
                    {
                        if (now >= j.EndLocal)
                        {
                            j.Status = ScheduledRecordingStatus.Cancelled;
                            j.ErrorMessage = "Missed window";
                            changed = true;
                        }
                        else if (now >= j.StartLocal && now < j.EndLocal)
                        {
                            jobToStart = j;
                            break;
                        }
                    }
                }

                if (changed) SaveToDiskUnlocked();
            }

            if (jobToStop is not null)
            {
                _log.Info($"Stopping scheduled recording '{jobToStop.StationName}' at {now:HH:mm:ss}.");
                var stopResult = await _recorder.StopRecordingAsync();
                var requestedEndAction = jobToStop.EndAction;
                lock (_sync)
                {
                    if (!string.IsNullOrWhiteSpace(stopResult.FilePath))
                        jobToStop.OutputFilePath = stopResult.FilePath;
                    if (!jobToStop.TryAdvanceRecurrence())
                    {
                        jobToStop.Status = stopResult.FileSaved ? ScheduledRecordingStatus.Completed : ScheduledRecordingStatus.Failed;
                    }
                    _runningJobId = null;
                    SaveToDiskUnlocked();
                }
                StatusNotification?.Invoke(this, $"Scheduled recording finished: {jobToStop.StationName}");
                SchedulesChanged?.Invoke(this, EventArgs.Empty);
                if (requestedEndAction != TimerEndAction.StopRecording)
                {
                    EndActionRequested?.Invoke(this, requestedEndAction);
                }
            }
            else if (jobToStart is not null && !_recorder.IsSessionActive)
            {
                var station = new RadioStation
                {
                    StationUuid = jobToStart.StationUuid,
                    Name = jobToStart.StationName,
                    Url = jobToStart.StationUrl,
                    UrlResolved = jobToStart.StationUrl,
                    BackupUrl1 = jobToStart.BackupUrl1
                };
                _log.Info($"Starting scheduled recording '{jobToStart.StationName}' ({jobToStart.TimeWindowDisplay}).");
                var result = await _recorder.StartRecordingAsync(
                    station,
                    jobToStart.Format,
                    jobToStart.BitrateKbps,
                    mode: RecordingMode.SingleFile);

                lock (_sync)
                {
                    if (result.Success)
                    {
                        jobToStart.Status = ScheduledRecordingStatus.Running;
                        jobToStart.OutputFilePath = result.FilePath;
                        _runningJobId = jobToStart.Id;
                    }
                    else
                    {
                        jobToStart.Status = ScheduledRecordingStatus.Failed;
                        jobToStart.ErrorMessage = result.ErrorDetail ?? result.ErrorKey ?? "Failed to start";
                    }
                    SaveToDiskUnlocked();
                }
                StatusNotification?.Invoke(this, result.Success
                    ? $"Scheduled recording started: {jobToStart.StationName}"
                    : $"Scheduled recording failed: {jobToStart.StationName}");
                SchedulesChanged?.Invoke(this, EventArgs.Empty);
            }
            else if (changed)
            {
                SchedulesChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception ex)
        {
            _log.Error("Error in scheduled recording tick.", ex);
        }
        finally
        {
            Interlocked.Exchange(ref _tickInFlight, 0);
        }
    }

    private void LoadFromDisk()
    {
        try
        {
            if (!File.Exists(_storagePath)) return;
            var json = File.ReadAllText(_storagePath);
            var loaded = JsonSerializer.Deserialize<List<ScheduledRecordingJob>>(json, JsonOptions);
            if (loaded is null) return;
            lock (_sync)
            {
                _jobs.Clear();
                foreach (var j in loaded)
                {
                    if (j.Status == ScheduledRecordingStatus.Running)
                        j.Status = DateTime.Now < j.EndLocal ? ScheduledRecordingStatus.Pending : ScheduledRecordingStatus.Completed;
                    _jobs.Add(j);
                }
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Could not load scheduled recordings.", ex);
        }
    }

    private void SaveToDiskUnlocked()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_storagePath)!);
            var json = JsonSerializer.Serialize(_jobs, JsonOptions);
            File.WriteAllText(_storagePath, json);
        }
        catch (Exception ex)
        {
            _log.Warn("Could not save scheduled recordings.", ex);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _timer?.Dispose(); } catch { }
        _timer = null;
    }
}
