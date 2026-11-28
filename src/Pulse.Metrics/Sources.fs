namespace Pulse.Metrics

open System
open System.Collections.Generic

/// Records every snapshot read from another source.
type RecordingSource(inner: IMetricsSource) =
    let snapshots = ResizeArray<Snapshot>()

    member _.Snapshots = List.ofSeq snapshots

    interface IMetricsSource with
        member _.Read() =
            let snapshot = inner.Read()
            snapshots.Add snapshot
            snapshot

/// Replays recorded snapshots in order, holding the last one after exhaustion.
type ReplaySource(snapshots: Snapshot[]) =
    let mutable index = 0

    member _.Count = snapshots.Length
    member _.Exhausted = index >= snapshots.Length

    interface IMetricsSource with
        member _.Read() =
            if snapshots.Length = 0 then
                invalidArg "snapshots" "a replay needs at least one snapshot"

            let current = min index (snapshots.Length - 1)

            if index < snapshots.Length then
                index <- index + 1

            snapshots[current]
