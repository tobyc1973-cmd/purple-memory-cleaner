using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace PurpleMemoryCleaner.Native
{
    public static class Win32Memory
    {
        #region Win32 API Definitions

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;

            public MEMORYSTATUSEX()
            {
                dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PERFORMANCE_INFORMATION
        {
            public uint cb;
            public IntPtr CommitTotal;
            public IntPtr CommitLimit;
            public IntPtr CommitPeak;
            public IntPtr PhysicalTotal;
            public IntPtr PhysicalAvailable;
            public IntPtr SystemCache;
            public IntPtr KernelTotal;
            public IntPtr KernelPaged;
            public IntPtr KernelNonpaged;
            public IntPtr PageSize;
            public uint HandleCount;
            public uint ProcessCount;
            public uint ThreadCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_MEMORY_LIST_INFORMATION
        {
            public UIntPtr ZeroPageCount;
            public UIntPtr FreePageCount;
            public UIntPtr ModifiedPageCount;
            public UIntPtr ModifiedNoWritePageCount;
            public UIntPtr BadPageCount;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public UIntPtr[] PageCountByPriority;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public UIntPtr[] RepurposedPagesByPriority;
            public UIntPtr ModifiedPageCountPageFile;
        }

        public enum SystemMemoryListCommand
        {
            MemoryCaptureAccessedBits = 0,
            MemoryCaptureAndResetAccessedBits = 1,
            MemoryEmptyWorkingSets = 2,
            MemoryFlushModifiedList = 3,
            MemoryPurgeStandbyList = 4,
            MemoryPurgeLowPriorityStandbyList = 5,
            MemoryCommandMax = 6
        }

        private const int SystemMemoryListInformation = 80;
        private const uint PROCESS_QUERY_INFORMATION = 0x0400;
        private const uint PROCESS_SET_QUOTA = 0x0100;
        private const int SE_INCREASE_QUOTA_PRIVILEGE = 19;
        private const int SE_PROFILE_SINGLE_PROCESS_PRIVILEGE = 20;
        private const int SE_DEBUG_PRIVILEGE = 24;

        private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        private const uint TOKEN_QUERY = 0x0008;
        private const uint SE_PRIVILEGE_ENABLED = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct TOKEN_PRIVILEGES
        {
            public int PrivilegeCount;
            public LUID Luid;
            public uint Attributes;
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, [MarshalAs(UnmanagedType.Bool)] bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState, uint BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("psapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetPerformanceInfo(out PERFORMANCE_INFORMATION pPerformanceInformation, uint cb);

        [DllImport("psapi.dll", SetLastError = true)]
        public static extern int EmptyWorkingSet(IntPtr hwProc);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("ntdll.dll")]
        public static extern uint RtlAdjustPrivilege(int privilege, bool bEnablePrivilege, bool isThreadPrivilege, out bool previousValue);

        [DllImport("ntdll.dll")]
        public static extern uint NtSetSystemInformation(int SystemInformationClass, ref int SystemInformation, int SystemInformationLength);

        [DllImport("ntdll.dll")]
        public static extern uint NtQuerySystemInformation(int SystemInformationClass, IntPtr SystemInformation, int SystemInformationLength, out int ReturnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetSystemFileCacheSize(IntPtr MinimumFileCacheSize, IntPtr MaximumFileCacheSize, int Flags);

        #endregion

        public static bool IsAdmin()
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public static void AcquirePrivileges()
        {
            // 1. Direct NT fast-path adjustments
            try
            {
                RtlAdjustPrivilege(SE_INCREASE_QUOTA_PRIVILEGE, true, false, out _);
                RtlAdjustPrivilege(SE_PROFILE_SINGLE_PROCESS_PRIVILEGE, true, false, out _);
                RtlAdjustPrivilege(SE_DEBUG_PRIVILEGE, true, false, out _);
            }
            catch { }

            // 2. Standard Win32 Token Privilege adjustment (ensures SeDebugPrivilege across background processes)
            try
            {
                EnableTokenPrivilege("SeDebugPrivilege");
                EnableTokenPrivilege("SeIncreaseQuotaPrivilege");
                EnableTokenPrivilege("SeProfileSingleProcessPrivilege");
            }
            catch { }
        }

        private static bool EnableTokenPrivilege(string privilegeName)
        {
            try
            {
                using var currentProcess = Process.GetCurrentProcess();
                if (!OpenProcessToken(currentProcess.Handle, TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out IntPtr tokenHandle))
                {
                    return false;
                }

                try
                {
                    if (!LookupPrivilegeValue(null, privilegeName, out LUID luid))
                    {
                        return false;
                    }

                    var tp = new TOKEN_PRIVILEGES
                    {
                        PrivilegeCount = 1,
                        Luid = luid,
                        Attributes = SE_PRIVILEGE_ENABLED
                    };

                    if (!AdjustTokenPrivileges(tokenHandle, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero))
                    {
                        return false;
                    }
                    return Marshal.GetLastWin32Error() == 0;
                }
                finally
                {
                    CloseHandle(tokenHandle);
                }
            }
            catch
            {
                return false;
            }
        }

        public static MemorySnapshot GetCurrentMemorySnapshot()
        {
            var memStatus = new MEMORYSTATUSEX();
            GlobalMemoryStatusEx(memStatus);

            ulong totalPhys = memStatus.ullTotalPhys;
            ulong availPhys = memStatus.ullAvailPhys;
            ulong usedPhys = totalPhys > availPhys ? totalPhys - availPhys : 0;
            double loadPercent = memStatus.dwMemoryLoad;

            ulong standbyBytes = 0;
            ulong commitTotal = 0;
            ulong commitLimit = 0;
            ulong pagedPool = 0;
            ulong nonPagedPool = 0;
            uint procCount = 0;

            var perfInfo = new PERFORMANCE_INFORMATION();
            perfInfo.cb = (uint)Marshal.SizeOf(typeof(PERFORMANCE_INFORMATION));
            if (GetPerformanceInfo(out perfInfo, perfInfo.cb))
            {
                ulong pageSize = (ulong)perfInfo.PageSize.ToInt64();
                commitTotal = (ulong)perfInfo.CommitTotal.ToInt64() * pageSize;
                commitLimit = (ulong)perfInfo.CommitLimit.ToInt64() * pageSize;
                pagedPool = (ulong)perfInfo.KernelPaged.ToInt64() * pageSize;
                nonPagedPool = (ulong)perfInfo.KernelNonpaged.ToInt64() * pageSize;
                procCount = perfInfo.ProcessCount;

                if (!TryGetStandbyBytes(pageSize, out standbyBytes))
                {
                    standbyBytes = (ulong)perfInfo.SystemCache.ToInt64() * pageSize;
                }
            }

            return new MemorySnapshot
            {
                TotalPhysicalBytes = totalPhys,
                AvailablePhysicalBytes = availPhys,
                UsedPhysicalBytes = usedPhys,
                MemoryLoadPercent = loadPercent,
                StandbyBytes = standbyBytes,
                CommitTotalBytes = commitTotal,
                CommitLimitBytes = commitLimit,
                KernelPagedPoolBytes = pagedPool,
                KernelNonPagedPoolBytes = nonPagedPool,
                ProcessCount = procCount
            };
        }

        private static bool TryGetStandbyBytes(ulong pageSize, out ulong standbyBytes)
        {
            standbyBytes = 0;
            int size = Marshal.SizeOf<SYSTEM_MEMORY_LIST_INFORMATION>();
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                uint status = NtQuerySystemInformation(SystemMemoryListInformation, buffer, size, out _);
                if (status != 0)
                {
                    return false;
                }

                var listInfo = Marshal.PtrToStructure<SYSTEM_MEMORY_LIST_INFORMATION>(buffer);
                if (listInfo.PageCountByPriority == null)
                {
                    return false;
                }

                ulong standbyPages = 0;
                foreach (var count in listInfo.PageCountByPriority)
                {
                    standbyPages += count.ToUInt64();
                }
                standbyBytes = standbyPages * pageSize;
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static IntPtr OpenProcessForTrim(int pid)
        {
            // Attempt with PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION (0x0100 | 0x1000)
            IntPtr handle = OpenProcess(0x0100 | 0x1000, false, pid);
            if (handle == IntPtr.Zero)
            {
                // Fallback to PROCESS_SET_QUOTA | PROCESS_QUERY_INFORMATION (0x0100 | 0x0400)
                handle = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_INFORMATION, false, pid);
            }
            return handle;
        }

        /// <summary>
        /// Vector 1: Vacuum working sets of accessible user and background processes.
        /// </summary>
        public static (int processesTrimmed, long bytesReclaimed) VacuumWorkingSets(IEnumerable<string>? excludedProcessNames = null)
        {
            int trimmed = 0;
            long beforeUsed = (long)GetCurrentMemorySnapshot().UsedPhysicalBytes;
            int currentPid = Environment.ProcessId;
            var excluded = excludedProcessNames != null
                ? new HashSet<string>(excludedProcessNames, StringComparer.OrdinalIgnoreCase)
                : null;

            // Trim current process first
            try
            {
                using var currentProc = Process.GetCurrentProcess();
                if (EmptyWorkingSet(currentProc.Handle) != 0)
                {
                    trimmed++;
                }
            }
            catch { }

            var processes = Process.GetProcesses();
            foreach (var proc in processes)
            {
                try
                {
                    if (proc.Id == 0 || proc.Id == 4 || proc.Id == currentPid)
                    {
                        continue;
                    }

                    if (excluded != null && excluded.Contains(proc.ProcessName))
                    {
                        continue;
                    }

                    IntPtr handle = OpenProcessForTrim(proc.Id);
                    if (handle != IntPtr.Zero)
                    {
                        try
                        {
                            if (EmptyWorkingSet(handle) != 0)
                            {
                                trimmed++;
                            }
                        }
                        finally
                        {
                            CloseHandle(handle);
                        }
                    }
                }
                catch
                {
                    // Ignore protected system processes
                }
                finally
                {
                    proc.Dispose();
                }
            }

            long afterUsed = (long)GetCurrentMemorySnapshot().UsedPhysicalBytes;
            long systemDelta = Math.Max(0, beforeUsed - afterUsed);
            return (trimmed, systemDelta);
        }

        /// <summary>
        /// Vector 2: Purge Windows Standby List cache (Requires elevation/privilege).
        /// </summary>
        public static bool PurgeStandbyList(bool acquirePrivileges = true)
        {
            try
            {
                if (acquirePrivileges) AcquirePrivileges();
                int command = (int)SystemMemoryListCommand.MemoryPurgeStandbyList;
                uint result1 = NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int));
                
                int lowPriorityCommand = (int)SystemMemoryListCommand.MemoryPurgeLowPriorityStandbyList;
                uint result2 = NtSetSystemInformation(SystemMemoryListInformation, ref lowPriorityCommand, sizeof(int));

                return result1 == 0 || result2 == 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Vector 3: Flush modified page list into standby list.
        /// </summary>
        public static bool FlushModifiedPageList(bool acquirePrivileges = true)
        {
            try
            {
                if (acquirePrivileges) AcquirePrivileges();
                int command = (int)SystemMemoryListCommand.MemoryFlushModifiedList;
                return NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int)) == 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Vector 4: Truncate System File Cache.
        /// </summary>
        public static bool PurgeSystemFileCache(bool acquirePrivileges = true)
        {
            try
            {
                if (acquirePrivileges) AcquirePrivileges();
                // Flushes file cache by passing -1 pointers
                return SetSystemFileCacheSize((IntPtr)(-1), (IntPtr)(-1), 0);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Vector 5: System-wide kernel working sets flush.
        /// </summary>
        public static bool FlushSystemWorkingSets(bool acquirePrivileges = true)
        {
            try
            {
                if (acquirePrivileges) AcquirePrivileges();
                int command = (int)SystemMemoryListCommand.MemoryEmptyWorkingSets;
                return NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int)) == 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Surgical Quench: Trim working set of an individual targeted process.
        /// </summary>
        public static bool QuenchProcess(int pid, out long bytesReclaimed)
        {
            bytesReclaimed = 0;
            try
            {
                AcquirePrivileges();
                using var proc = Process.GetProcessById(pid);
                long before = proc.WorkingSet64;

                IntPtr handle = OpenProcessForTrim(pid);
                if (handle != IntPtr.Zero)
                {
                    try
                    {
                        if (EmptyWorkingSet(handle) != 0)
                        {
                            proc.Refresh();
                            long after = proc.WorkingSet64;
                            bytesReclaimed = Math.Max(0, before - after);
                            return true;
                        }
                    }
                    finally
                    {
                        CloseHandle(handle);
                    }
                }
            }
            catch
            {
                // Process may have exited or is protected
            }
            return false;
        }

        /// <summary>
        /// Executes a comprehensive multi-vector memory purge based on user selection.
        /// </summary>
        public static PurgeResult ExecuteComprehensivePurge(
            bool purgeWorkingSets = true,
            bool purgeStandby = true,
            bool flushModified = true,
            bool purgeSystemFileCache = true,
            bool flushSystemSets = true,
            IEnumerable<string>? excludedProcessNames = null)
        {
            var stopwatch = Stopwatch.StartNew();
            AcquirePrivileges();

            long initialUsed = (long)GetCurrentMemorySnapshot().UsedPhysicalBytes;
            int processesTrimmed = 0;
            bool workingSetsOk = false;
            bool modifiedOk = false;
            bool fileCacheOk = false;
            bool systemSetsOk = false;
            bool standbyOk = false;

            // 1. Process Working Sets
            if (purgeWorkingSets)
            {
                var wsResult = VacuumWorkingSets(excludedProcessNames);
                processesTrimmed += wsResult.processesTrimmed;
                workingSetsOk = processesTrimmed > 0;
            }

            // 2. Modified Page List
            if (flushModified)
            {
                modifiedOk = FlushModifiedPageList(acquirePrivileges: false);
            }

            // 3. System File Cache
            if (purgeSystemFileCache)
            {
                fileCacheOk = PurgeSystemFileCache(acquirePrivileges: false);
            }

            // 4. System Working Sets
            if (flushSystemSets)
            {
                systemSetsOk = FlushSystemWorkingSets(acquirePrivileges: false);
            }

            // 5. Standby List Purge
            if (purgeStandby)
            {
                standbyOk = PurgeStandbyList(acquirePrivileges: false);
            }

            // Force internal .NET runtime GC & Large Object Heap compaction
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);
            GC.WaitForPendingFinalizers();
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);

            stopwatch.Stop();
            long finalUsed = (long)GetCurrentMemorySnapshot().UsedPhysicalBytes;
            long totalReclaimed = Math.Max(0, initialUsed - finalUsed);

            return new PurgeResult
            {
                InitialUsedBytes = initialUsed,
                FinalUsedBytes = finalUsed,
                ReclaimedBytes = totalReclaimed,
                ProcessesTrimmed = processesTrimmed,
                ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                Timestamp = DateTime.Now,
                WorkingSetsTrimmedOk = workingSetsOk,
                ModifiedFlushedOk = modifiedOk,
                FileCachePurgedOk = fileCacheOk,
                SystemSetsFlushedOk = systemSetsOk,
                StandbyPurgedOk = standbyOk
            };
        }
    }

    public class MemorySnapshot
    {
        public ulong TotalPhysicalBytes { get; set; }
        public ulong AvailablePhysicalBytes { get; set; }
        public ulong UsedPhysicalBytes { get; set; }
        public double MemoryLoadPercent { get; set; }
        public ulong StandbyBytes { get; set; }
        public ulong CommitTotalBytes { get; set; }
        public ulong CommitLimitBytes { get; set; }
        public ulong KernelPagedPoolBytes { get; set; }
        public ulong KernelNonPagedPoolBytes { get; set; }
        public uint ProcessCount { get; set; }

        public double TotalGb => TotalPhysicalBytes / (1024.0 * 1024 * 1024);
        public double UsedGb => UsedPhysicalBytes / (1024.0 * 1024 * 1024);
        public double FreeGb => AvailablePhysicalBytes / (1024.0 * 1024 * 1024);
        public double StandbyGb => StandbyBytes / (1024.0 * 1024 * 1024);
        public double CommitTotalGb => CommitTotalBytes / (1024.0 * 1024 * 1024);
        public double CommitLimitGb => CommitLimitBytes / (1024.0 * 1024 * 1024);
        public double KernelPagedMb => KernelPagedPoolBytes / (1024.0 * 1024);
        public double KernelNonPagedMb => KernelNonPagedPoolBytes / (1024.0 * 1024);
    }

    public class PurgeResult
    {
        public long InitialUsedBytes { get; set; }
        public long FinalUsedBytes { get; set; }
        public long ReclaimedBytes { get; set; }
        public int ProcessesTrimmed { get; set; }
        public long ElapsedMilliseconds { get; set; }
        public DateTime Timestamp { get; set; }
        public bool WorkingSetsTrimmedOk { get; set; }
        public bool ModifiedFlushedOk { get; set; }
        public bool FileCachePurgedOk { get; set; }
        public bool SystemSetsFlushedOk { get; set; }
        public bool StandbyPurgedOk { get; set; }

        public double ReclaimedMb => ReclaimedBytes / (1024.0 * 1024);
        public double ReclaimedGb => ReclaimedBytes / (1024.0 * 1024 * 1024);
    }
}
