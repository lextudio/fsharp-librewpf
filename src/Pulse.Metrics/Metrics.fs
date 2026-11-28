namespace Pulse.Metrics

open System
open System.Globalization

[<Measure>]
type pct

[<Measure>]
type B

type CpuSample =
    { Total: float<pct>
      PerCore: float<pct>[] }

type CpuTopology =
    { PerformanceCores: int
      EfficiencyCores: int }

type NetworkSample =
    { ReceiveBytesPerSecond: float
      TransmitBytesPerSecond: float
      InterfaceCount: int }

type StorageSample =
    { TotalBytes: int64<B>
      FreeBytes: int64<B> }

type MemorySample =
    { TotalBytes: int64<B>
      FreeBytes: int64<B>
      ActiveBytes: int64<B>
      InactiveBytes: int64<B>
      WiredBytes: int64<B>
      CompressedBytes: int64<B> }

type Snapshot =
    { CapturedAt: DateTimeOffset
      Cpu: CpuSample
      Topology: CpuTopology
      Memory: MemorySample
      Network: NetworkSample
      Storage: StorageSample
      Load1: float
      Load5: float
      Load15: float
      ProcessRssBytes: int64<B> }

type IMetricsSource =
    abstract member Read: unit -> Snapshot

module Format =
    let percent (value: float<pct>) =
        String.Format(CultureInfo.InvariantCulture, "{0:F0}%", float value)

    let bytes (value: int64<B>) =
        let bytes = float value

        if abs bytes >= 1024.0 * 1024.0 * 1024.0 then
            String.Format(CultureInfo.InvariantCulture, "{0:F1} GB", bytes / (1024.0 * 1024.0 * 1024.0))
        elif abs bytes >= 1024.0 * 1024.0 then
            String.Format(CultureInfo.InvariantCulture, "{0:F1} MB", bytes / (1024.0 * 1024.0))
        elif abs bytes >= 1024.0 then
            String.Format(CultureInfo.InvariantCulture, "{0:F1} KB", bytes / 1024.0)
        else
            String.Format(CultureInfo.InvariantCulture, "{0:F0} B", bytes)

    let rate (value: float) =
        String.Format(CultureInfo.InvariantCulture, "{0}/s", bytes (int64 value * 1L<B>))
