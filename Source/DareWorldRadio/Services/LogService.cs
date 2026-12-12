// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.IO;
using System.Text;

namespace DareWorldRadio.Services;

public sealed class LogService
{
    private readonly string _logsDirectory;
    private readonly object _syncLock = new();

    public LogService(AppPaths paths)
    {
        _logsDirectory = paths.LogsDirectory;
        Directory.CreateDirectory(_logsDirectory);
    }

    public string CurrentLogFilePath =>
        Path.Combine(_logsDirectory, $"dare_world_radio_{DateTime.Now:yyyy-MM-dd}.log");

    public void Info(string message) => WriteEntry("INFO", message, null);

    public void Warn(string message, Exception? ex = null) => WriteEntry("WARN", message, ex);

    public void Error(string message, Exception? ex = null) => WriteEntry("ERROR", message, ex);

    private void WriteEntry(string level, string message, Exception? ex)
    {
        try
        {
            var sb = new StringBuilder();
            sb.Append('[').Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append("] ");
            sb.Append('[').Append(level).Append("] ");
            sb.AppendLine(message);
            if (ex is not null)
            {
                sb.AppendLine($"    Exception: {ex.GetType().FullName}: {ex.Message}");
                if (!string.IsNullOrWhiteSpace(ex.StackTrace))
                {
                    sb.AppendLine(ex.StackTrace);
                }
                if (ex.InnerException is not null)
                {
                    sb.AppendLine($"    Inner: {ex.InnerException.GetType().FullName}: {ex.InnerException.Message}");
                }
            }

            lock (_syncLock)
            {
                File.AppendAllText(CurrentLogFilePath, sb.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // Logging must never crash the application
        }
    }
}
