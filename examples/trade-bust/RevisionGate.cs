// Copyright (c) 2026 Pouria Jamali. SPDX-License-Identifier: MIT
using System.Text.Json.Serialization;

record RevisionEvent([property: JsonRequired] string Id, [property: JsonRequired] string Execution,
    [property: JsonRequired] int Revision, [property: JsonRequired] string Kind,
    [property: JsonRequired] int Quantity);

record PendingRevision(string Id, string Execution, int Revision, int WaitingFor);
record RevisionDecision(long? Position, long? Reserved, string State, string Reason, string[] Applied,
    PendingRevision[] Pending);

sealed class RevisionGate
{
    private const int OpeningPosition = 2;
    private const int WorkingQuantity = 12;
    private readonly Dictionary<string, RevisionEvent> seen = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, ExecutionHistory> executions = new(StringComparer.Ordinal);
    private bool invalidStream;

    public RevisionDecision Apply(RevisionEvent entry)
    {
        if (invalidStream)
            return Report("invalid-stream");
        if (string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Execution) || !IsValid(entry))
            return Reject("invalid-revision");
        if (seen.TryGetValue(entry.Id, out var prior))
            return prior == entry ? Report("duplicate") : Reject("conflicting-message");

        if (!executions.TryGetValue(entry.Execution, out var history))
        {
            history = new ExecutionHistory();
            executions.Add(entry.Execution, history);
        }
        if (entry.Revision <= history.Revision || !history.Pending.TryAdd(entry.Revision, entry))
            return Reject("conflicting-revision");
        seen.Add(entry.Id, entry);

        var applied = new List<string>();
        while (history.Pending.Remove(history.Revision + 1, out var next))
        {
            history.Revision = next.Revision;
            history.Quantity = next.Quantity;
            applied.Add(next.Id);
        }
        return applied.Count == 0 ? Report("deferred") : Report("applied", applied.ToArray());
    }

    private static bool IsValid(RevisionEvent entry) => entry.Revision switch
    {
        1 => entry.Kind == "fill" && entry.Quantity is > 0 and <= WorkingQuantity,
        2 => entry.Kind == "bust" && entry.Quantity == 0,
        3 or 4 => entry.Kind == "correct" && entry.Quantity is > 0 and <= WorkingQuantity,
        _ => false
    };

    private RevisionDecision Reject(string reason)
    {
        invalidStream = true;
        return Report(reason);
    }

    private RevisionDecision Report(string reason, string[]? applied = null)
    {
        var pending = executions
            .SelectMany(pair => pair.Value.Pending.Values.Select(entry =>
                new PendingRevision(entry.Id, entry.Execution, entry.Revision, pair.Value.Revision + 1)))
            .ToArray();
        long filled = executions.Values.Sum(history => (long)history.Quantity);
        bool overfilled = filled > WorkingQuantity;
        string state = invalidStream ? "invalid" : overfilled ? "overfilled" : pending.Length > 0 ? "pending" : "settled";
        return new(overfilled ? null : OpeningPosition + filled, overfilled ? null : WorkingQuantity - filled,
            state, reason, applied ?? [], pending);
    }

    private sealed class ExecutionHistory
    {
        public int Revision { get; set; }
        public int Quantity { get; set; }
        public SortedDictionary<int, RevisionEvent> Pending { get; } = new();
    }
}
