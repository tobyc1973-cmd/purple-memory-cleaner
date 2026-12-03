using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace PurpleMemoryCleaner.Services
{
    public class AppSettings
    {
        public bool PurgeWorkingSets { get; set; } = true;
        public bool PurgeStandby { get; set; } = true;
        public bool FlushModified { get; set; } = true;
        public bool PurgeFileCache { get; set; } = true;
        public bool FlushSystemSets { get; set; } = true;

        public bool SentinelEnabled { get; set; } = false;
        public int SentinelThreshold { get; set; } = 80;
        public int SentinelInterval { get; set; } = 30;

        public bool IsAudioMuted { get; set; } = false;
        public bool IsPinned { get; set; } = false;

        public List<string> ExcludedProcesses { get; set; } = new()
        {
            "Idle",
            "System",
            "Registry",
            "Memory Compression",
            "dwm",
            "csrss"
        };
    }

    public static class SettingsService
    {
        private static readonly string DefaultSettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PurpleMemoryCleaner",
            "settings.json");

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        public static AppSettings Load(string? path = null)
        {
            string targetPath = path ?? DefaultSettingsPath;
            try
            {
                if (!File.Exists(targetPath))
                {
                    return new AppSettings();
                }

                string json = File.ReadAllText(targetPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                return loaded ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        public static void Save(AppSettings settings, string? path = null)
        {
            string targetPath = path ?? DefaultSettingsPath;
            try
            {
                string? dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonSerializer.Serialize(settings, JsonOptions);
                File.WriteAllText(targetPath, json);
            }
            catch
            {
                // Ignore non-fatal settings write errors
            }
        }
    }
}
