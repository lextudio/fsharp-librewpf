#nowarn "9"

namespace Pulse.Metrics

open System
open System.Diagnostics
open System.Runtime.InteropServices
open Microsoft.FSharp.NativeInterop

module private Native =
    [<Literal>]
    let Kernel = "/usr/lib/system/libsystem_kernel.dylib"

    [<Literal>]
    let System = "/usr/lib/libSystem.B.dylib"

    [<DllImport(Kernel, CallingConvention = CallingConvention.Cdecl)>]
    extern uint mach_host_self()

    [<DllImport(Kernel, CallingConvention = CallingConvention.Cdecl)>]
    extern uint mach_task_self()

    [<DllImport(Kernel, CallingConvention = CallingConvention.Cdecl)>]
    extern int host_processor_info(uint host, int flavor, uint& processorCount, nativeint& processorInfo, uint& processorInfoCount)

    [<DllImport(Kernel, CallingConvention = CallingConvention.Cdecl)>]
    extern int vm_deallocate(uint targetTask, nativeint address, uint64 size)

    [<DllImport(Kernel, CallingConvention = CallingConvention.Cdecl)>]
    extern int host_statistics64(uint host, int flavor, nativeint hostInfo, uint& hostInfoCount)

    [<DllImport(System, CallingConvention = CallingConvention.Cdecl)>]
    extern int sysctlbyname(string name, nativeint oldp, uint64& oldlen, nativeint newp, uint64 newlen)

    [<DllImport(System, CallingConvention = CallingConvention.Cdecl)>]
    extern int getloadavg(double[] loadavg, int nelem)

    let private readSysctl (name: string) (size: int) (read: nativeint -> 'a) : 'a option =
        let buffer = Marshal.AllocHGlobal(size)

        try
            let mutable length = uint64 size
            let result = sysctlbyname (name, buffer, &length, 0n, 0UL)

            if result = 0 && int length >= size then Some(read buffer) else None
        finally
            Marshal.FreeHGlobal buffer

    let sysctlUInt64 name =
        readSysctl name 8 (fun buffer -> uint64 (Marshal.ReadInt64 buffer))

    let sysctlUInt32 name =
        readSysctl name 4 (fun buffer -> uint32 (Marshal.ReadInt32 buffer))

    let loadAverage () =
        let values = Array.zeroCreate<double> 3
        let count = getloadavg (values, 3)

        if count >= 3 then values else Array.zeroCreate<double> 3

/// Per-CPU tick counters from Mach. The first sample is a baseline and reports 0%.
type CpuSampler() =
    let mutable previous: uint32[] = Array.empty<uint32>

    member _.Sample() =
        let mutable processorCount = 0u
        let mutable info = 0n
        let mutable infoCount = 0u

        let result =
            Native.host_processor_info(
                Native.mach_host_self(),
                2, // PROCESSOR_CPU_LOAD_INFO
                &processorCount,
                &info,
                &infoCount
            )

        if result <> 0 || info = 0n || processorCount = 0u then
            { Total = 0.0<pct>
              PerCore = Array.empty<float<pct>> }
        else
            try
                let cores = int processorCount
                let ticks = Array.zeroCreate<uint32> (cores * 4)
                let pointer = NativePtr.ofNativeInt<uint32> info

                for index in 0 .. ticks.Length - 1 do
                    ticks[index] <- NativePtr.get pointer index

                let sample =
                    if previous.Length = ticks.Length then
                        let perCore = Array.zeroCreate<float<pct>> cores
                        let mutable busyTotal = 0.0
                        let mutable allTotal = 0.0

                        for core in 0 .. cores - 1 do
                            let offset = core * 4
                            let user = float (ticks[offset] - previous[offset])
                            let system = float (ticks[offset + 1] - previous[offset + 1])
                            let idle = float (ticks[offset + 2] - previous[offset + 2])
                            let nice = float (ticks[offset + 3] - previous[offset + 3])
                            let busy = user + system + nice
                            let total = busy + idle

                            perCore[core] <-
                                if total > 0.0 then 100.0 * busy / total * 1.0<pct> else 0.0<pct>

                            busyTotal <- busyTotal + busy
                            allTotal <- allTotal + total

                        { Total =
                            if allTotal > 0.0 then 100.0 * busyTotal / allTotal * 1.0<pct>
                            else 0.0<pct>
                          PerCore = perCore }
                    else
                        { Total = 0.0<pct>
                          PerCore = Array.zeroCreate<float<pct>> cores }

                previous <- ticks
                sample
            finally
                Native.vm_deallocate(Native.mach_task_self(), info, uint64 infoCount * 4UL)
                |> ignore

/// Virtual-memory counters from Mach plus physical memory from sysctl.
type MemorySampler() =
    // vm_statistics64_data_t is 416 bytes and HOST_VM_INFO64_COUNT is 104 on
    // the current macOS SDK. Only the page counters used by the panel are read.
    static let structureSize = 416
    static let structureCount = 104u

    static let totalBytes = lazy (Native.sysctlUInt64 "hw.memsize" |> Option.defaultValue 0UL)
    static let pageSize = lazy (Native.sysctlUInt32 "hw.pagesize" |> Option.defaultValue 4096u)

    member _.Sample() =
        let buffer = Marshal.AllocHGlobal(structureSize)

        try
            let mutable count = structureCount

            let result =
                Native.host_statistics64(
                    Native.mach_host_self(),
                    4, // HOST_VM_INFO64
                    buffer,
                    &count
                )

            let page = int64 pageSize.Value

            let pages offset =
                int64 (Marshal.ReadInt32(buffer, offset)) * page * 1L<B>

            if result <> 0 then
                { TotalBytes = int64 totalBytes.Value * 1L<B>
                  FreeBytes = 0L<B>
                  ActiveBytes = 0L<B>
                  InactiveBytes = 0L<B>
                  WiredBytes = 0L<B>
                  CompressedBytes = 0L<B> }
            else
                { TotalBytes = int64 totalBytes.Value * 1L<B>
                  FreeBytes = pages 0
                  ActiveBytes = pages 4
                  InactiveBytes = pages 8
                  WiredBytes = pages 12
                  CompressedBytes = pages 128 }
        finally
            Marshal.FreeHGlobal buffer

/// Reads one system snapshot. Safe to call on a timer thread; it does not touch WPF.
type MetricsReader() =
    let cpu = CpuSampler()
    let memory = MemorySampler()
    let proc = Process.GetCurrentProcess()

    let topology =
        let performance =
            Native.sysctlUInt32 "hw.perflevel0.logicalcpu" |> Option.defaultValue 0u

        let efficiency =
            Native.sysctlUInt32 "hw.perflevel1.logicalcpu" |> Option.defaultValue 0u

        { PerformanceCores = int performance
          EfficiencyCores = int efficiency }

    member _.Read() =
        let load = Native.loadAverage()

        try
            proc.Refresh()
        with _ ->
            ()

        let rss =
            try
                int64 proc.WorkingSet64 * 1L<B>
            with _ ->
                0L<B>

        { CapturedAt = DateTimeOffset.Now
          Cpu = cpu.Sample()
          Topology = topology
          Memory = memory.Sample()
          Load1 = load[0]
          Load5 = load[1]
          Load15 = load[2]
          ProcessRssBytes = rss }
