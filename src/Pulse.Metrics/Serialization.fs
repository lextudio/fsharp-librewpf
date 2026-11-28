namespace Pulse.Metrics

open System
open System.Globalization
open System.IO
open System.Text.Json

module SnapshotCodec =
    let save (path: string) (snapshots: Snapshot list) =
        use stream = File.Create path
        use writer = new Utf8JsonWriter(stream)
        writer.WriteStartObject()
        writer.WriteNumber("version", 1)
        writer.WriteStartArray("snapshots")

        for snapshot in snapshots do
            writer.WriteStartObject()
            writer.WriteString("capturedAt", snapshot.CapturedAt.ToString("O", CultureInfo.InvariantCulture))

            writer.WriteStartObject("cpu")
            writer.WriteNumber("total", float snapshot.Cpu.Total)
            writer.WriteStartArray("perCore")
            for value in snapshot.Cpu.PerCore do
                writer.WriteNumberValue(float value)
            writer.WriteEndArray()
            writer.WriteEndObject()

            writer.WriteStartObject("topology")
            writer.WriteNumber("performance", snapshot.Topology.PerformanceCores)
            writer.WriteNumber("efficiency", snapshot.Topology.EfficiencyCores)
            writer.WriteEndObject()

            writer.WriteStartObject("memory")
            writer.WriteNumber("total", int64 snapshot.Memory.TotalBytes)
            writer.WriteNumber("free", int64 snapshot.Memory.FreeBytes)
            writer.WriteNumber("active", int64 snapshot.Memory.ActiveBytes)
            writer.WriteNumber("inactive", int64 snapshot.Memory.InactiveBytes)
            writer.WriteNumber("wired", int64 snapshot.Memory.WiredBytes)
            writer.WriteNumber("compressed", int64 snapshot.Memory.CompressedBytes)
            writer.WriteEndObject()

            writer.WriteStartObject("network")
            writer.WriteNumber("receive", snapshot.Network.ReceiveBytesPerSecond)
            writer.WriteNumber("transmit", snapshot.Network.TransmitBytesPerSecond)
            writer.WriteNumber("interfaces", snapshot.Network.InterfaceCount)
            writer.WriteEndObject()

            writer.WriteStartObject("storage")
            writer.WriteNumber("total", int64 snapshot.Storage.TotalBytes)
            writer.WriteNumber("free", int64 snapshot.Storage.FreeBytes)
            writer.WriteEndObject()

            writer.WriteNumber("load1", snapshot.Load1)
            writer.WriteNumber("load5", snapshot.Load5)
            writer.WriteNumber("load15", snapshot.Load15)
            writer.WriteNumber("rss", int64 snapshot.ProcessRssBytes)
            writer.WriteEndObject()

        writer.WriteEndArray()
        writer.WriteEndObject()
        writer.Flush()

    let load (path: string) : Snapshot list =
        use document = JsonDocument.Parse(File.ReadAllText path)
        let root = document.RootElement
        let version = root.GetProperty("version").GetInt32()

        if version <> 1 then
            raise (InvalidDataException(String.Format(CultureInfo.InvariantCulture, "unsupported recording version {0}", version)))

        root.GetProperty("snapshots").EnumerateArray()
        |> Seq.map (fun element ->
            let cpu = element.GetProperty("cpu")
            let perCore =
                cpu.GetProperty("perCore").EnumerateArray()
                |> Seq.map (fun value -> value.GetDouble() * 1.0<pct>)
                |> Seq.toArray

            let topology = element.GetProperty("topology")
            let memory = element.GetProperty("memory")
            let network = element.GetProperty("network")
            let storage = element.GetProperty("storage")

            { CapturedAt =
                DateTimeOffset.Parse(
                    element.GetProperty("capturedAt").GetString(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind
                )
              Cpu = { Total = cpu.GetProperty("total").GetDouble() * 1.0<pct>; PerCore = perCore }
              Topology =
                { PerformanceCores = topology.GetProperty("performance").GetInt32()
                  EfficiencyCores = topology.GetProperty("efficiency").GetInt32() }
              Memory =
                { TotalBytes = memory.GetProperty("total").GetInt64() * 1L<B>
                  FreeBytes = memory.GetProperty("free").GetInt64() * 1L<B>
                  ActiveBytes = memory.GetProperty("active").GetInt64() * 1L<B>
                  InactiveBytes = memory.GetProperty("inactive").GetInt64() * 1L<B>
                  WiredBytes = memory.GetProperty("wired").GetInt64() * 1L<B>
                  CompressedBytes = memory.GetProperty("compressed").GetInt64() * 1L<B> }
              Network =
                { ReceiveBytesPerSecond = network.GetProperty("receive").GetDouble()
                  TransmitBytesPerSecond = network.GetProperty("transmit").GetDouble()
                  InterfaceCount = network.GetProperty("interfaces").GetInt32() }
              Storage =
                { TotalBytes = storage.GetProperty("total").GetInt64() * 1L<B>
                  FreeBytes = storage.GetProperty("free").GetInt64() * 1L<B> }
              Load1 = element.GetProperty("load1").GetDouble()
              Load5 = element.GetProperty("load5").GetDouble()
              Load15 = element.GetProperty("load15").GetDouble()
              ProcessRssBytes = element.GetProperty("rss").GetInt64() * 1L<B> })
        |> Seq.toList
