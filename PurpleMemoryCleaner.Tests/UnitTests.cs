using System;
using System.IO;
using System.Threading;
using PurpleMemoryCleaner.Audio;
using PurpleMemoryCleaner.Models;
using PurpleMemoryCleaner.Native;
using PurpleMemoryCleaner.Services;
using PurpleMemoryCleaner.Simulation;
using PurpleMemoryCleaner.ViewModels;
using Xunit;

namespace PurpleMemoryCleaner.Tests
{
    public class ProcessItemTests
    {
        [Fact]
        public void MemoryFormatted_FormatsMbAndGbCorrectly()
        {
            var item = new ProcessItem { MemoryMb = 512.4 };
            Assert.Equal("512.4 MB", item.MemoryFormatted);

            item.MemoryMb = 2048.0;
            Assert.Equal("2.00 GB", item.MemoryFormatted);
        }

        [Fact]
        public void IsQuenching_TogglesCanQuenchAndRaisesPropertyChanged()
        {
            var item = new ProcessItem();
            Assert.True(item.CanQuench);

            bool canQuenchChanged = false;
            item.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ProcessItem.CanQuench))
                {
                    canQuenchChanged = true;
                }
            };

            item.IsQuenching = true;
            Assert.False(item.CanQuench);
            Assert.True(canQuenchChanged);
        }
    }

    public class Win32MemoryTests
    {
        [Fact]
        public void MemorySnapshot_UnitConversionsAreAccurate()
        {
            var snap = new MemorySnapshot
            {
                TotalPhysicalBytes = 16UL * 1024 * 1024 * 1024,
                AvailablePhysicalBytes = 6UL * 1024 * 1024 * 1024,
                UsedPhysicalBytes = 10UL * 1024 * 1024 * 1024,
                KernelPagedPoolBytes = 512UL * 1024 * 1024,
                KernelNonPagedPoolBytes = 256UL * 1024 * 1024
            };

            Assert.Equal(16.0, snap.TotalGb, 3);
            Assert.Equal(6.0, snap.FreeGb, 3);
            Assert.Equal(10.0, snap.UsedGb, 3);
            Assert.Equal(512.0, snap.KernelPagedMb, 3);
            Assert.Equal(256.0, snap.KernelNonPagedMb, 3);
        }

        [Fact]
        public void GetCurrentMemorySnapshot_ReturnsValidPhysicalMemory()
        {
            var snap = Win32Memory.GetCurrentMemorySnapshot();
            Assert.True(snap.TotalPhysicalBytes > 0);
            Assert.True(snap.MemoryLoadPercent >= 0 && snap.MemoryLoadPercent <= 100);
        }
    }

    public class SettingsServiceTests
    {
        [Fact]
        public void SaveAndLoad_RoundTripsAllProperties()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), $"pmc_test_{Guid.NewGuid():N}.json");
            try
            {
                var original = new AppSettings
                {
                    PurgeWorkingSets = false,
                    PurgeStandby = true,
                    FlushModified = false,
                    PurgeFileCache = true,
                    FlushSystemSets = false,
                    SentinelEnabled = true,
                    SentinelThreshold = 85,
                    SentinelInterval = 15,
                    IsAudioMuted = true,
                    IsPinned = true,
                    ExcludedProcesses = new() { "dwm", "code" }
                };

                SettingsService.Save(original, tempFile);
                var loaded = SettingsService.Load(tempFile);

                Assert.Equal(original.PurgeWorkingSets, loaded.PurgeWorkingSets);
                Assert.Equal(original.SentinelEnabled, loaded.SentinelEnabled);
                Assert.Equal(85, loaded.SentinelThreshold);
                Assert.Equal(15, loaded.SentinelInterval);
                Assert.True(loaded.IsAudioMuted);
                Assert.True(loaded.IsPinned);
                Assert.Equal(new[] { "dwm", "code" }, loaded.ExcludedProcesses);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public void Load_ReturnsDefaultsWhenFileIsCorrupt()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), $"pmc_corrupt_{Guid.NewGuid():N}.json");
            try
            {
                File.WriteAllText(tempFile, "{ invalid json !!!");
                var loaded = SettingsService.Load(tempFile);
                Assert.Equal(80, loaded.SentinelThreshold);
                Assert.True(loaded.PurgeWorkingSets);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }
    }

    public class QuantumAudioEngineTests
    {
        [Fact]
        public void AudioCalls_DoNotThrowWhenMuted()
        {
            bool prev = QuantumAudioEngine.IsMuted;
            try
            {
                QuantumAudioEngine.IsMuted = true;
                QuantumAudioEngine.PlayButtonClick();
                QuantumAudioEngine.PlayPurgeInitiate();
                QuantumAudioEngine.PlayPurgeComplete();
                QuantumAudioEngine.PlayTargetQuench();
            }
            finally
            {
                QuantumAudioEngine.IsMuted = prev;
            }
        }
    }

    public class QuantumCleanerViewModelTests
    {
        [Fact]
        public void ParseExcludedProcesses_ParsesAndDeduplicatesCaseInsensitively()
        {
            var result = QuantumCleanerViewModel.ParseExcludedProcesses("dwm, csrss; DWM\nSystem\r\n ");
            Assert.Equal(new[] { "dwm", "csrss", "System" }, result);
        }

        [Fact]
        public void GenerateGraphPoints_PopulatesLineAndPolygonCollections()
        {
            using var vm = new QuantumCleanerViewModel();
            vm.UpdateGraphDimensions(300, 80);

            Assert.Equal(60, vm.GraphLinePoints.Count);
            Assert.Equal(62, vm.GraphPolygonPoints.Count);
        }
    }

    public class QuantumParticleHostTests
    {
        [Fact]
        public void StateTransitions_AndPauseToggle_WorkCorrectly()
        {
            Exception? threadException = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var host = new QuantumParticleHost();
                    Assert.Equal(ParticleState.Normal, host.CurrentState);

                    host.TriggerPurgeAnimation();
                    Assert.Equal(ParticleState.Charging, host.CurrentState);

                    host.TriggerShockwave();
                    Assert.Equal(ParticleState.Shockwave, host.CurrentState);

                    host.IsPaused = true;
                    Assert.True(host.IsPaused);
                    host.IsPaused = false;
                    Assert.False(host.IsPaused);
                }
                catch (Exception ex)
                {
                    threadException = ex;
                }
            });

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (threadException != null)
            {
                throw threadException;
            }
        }
    }
}
