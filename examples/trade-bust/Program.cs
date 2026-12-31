// Copyright (c) 2026 Pouria Jamali. SPDX-License-Identifier: MIT
using System.Text;
using System.Text.Json;

var json = new JsonSerializerOptions {
    AllowDuplicateProperties = false,
    UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
};
bool revisions = args.Length > 0 && args[0] == "--revisions";
if (revisions) args = args[1..];
int pauseAfter = 0;
if (args.Length is not (2 or 4) || args.Length == 4 &&
    (args[2] != "--pause-after" || !int.TryParse(args[3], out pauseAfter) || pauseAfter < 1))
    return 2;
try
{
    if (revisions)
        return Replay<RevisionEvent, RevisionDecision>(args[0], args[1], pauseAfter, new RevisionGate().Apply, json);
    return Replay<Event, Decision>(args[0], args[1], pauseAfter, new BustGate().Apply, json);
}
catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or OverflowException or DecoderFallbackException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}

static int Replay<TEvent, TDecision>(string inputPath, string journalPath, int pauseAfter,
    Func<TEvent, TDecision> apply, JsonSerializerOptions json) where TEvent : class
{
    var input = JsonSerializer.Deserialize<TEvent[]>(File.ReadAllBytes(inputPath), json)
        ?? throw new InvalidDataException("Missing stream.");
    if (input.Any(entry => entry is null)) throw new InvalidDataException("Null event in stream.");

    using var journal = new FileStream(journalPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
    using var reader = new StreamReader(journal, new UTF8Encoding(false, true), false, leaveOpen: true);
    var decisions = new List<TDecision>();
    if (journal.Length > 0)
    {
        journal.Seek(-1, SeekOrigin.End);
        if (journal.ReadByte() != '\n') throw new InvalidDataException("Incomplete journal line.");
        journal.Position = 0;
    }

    string? line;
    while ((line = reader.ReadLine()) is not null)
    {
        var entry = JsonSerializer.Deserialize<TEvent>(line, json);
        if (entry is null || decisions.Count >= input.Length || !entry.Equals(input[decisions.Count]))
            throw new InvalidDataException("Journal does not match the event stream.");
        decisions.Add(apply(entry));
    }
    for (int index = decisions.Count; index < input.Length; index++)
    {
        var entry = input[index];
        var decision = apply(entry);
        journal.Write(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entry) + "\n"));
        journal.Flush(flushToDisk: true);
        decisions.Add(decision);
        if (decisions.Count == pauseAfter)
        {
            Console.WriteLine("CHECKPOINT");
            Console.Out.Flush();
            Thread.Sleep(Timeout.Infinite);
        }
    }
    Console.WriteLine(JsonSerializer.Serialize(decisions, new JsonSerializerOptions { WriteIndented = true }));
    return 0;
}

record Event(string Id, string Kind, long Quantity, string? Execution);
record Decision(long Position, bool Held, string Reason);

sealed class BustGate
{
    private const long Cap = 12;
    private readonly Dictionary<string, Event> seen = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> fills = new(StringComparer.Ordinal);
    private readonly HashSet<string> busted = new(StringComparer.Ordinal);
    private long position;
    private bool held;
    private string? reconciliation;

    public Decision Apply(Event entry)
    {
        if (entry is null || string.IsNullOrWhiteSpace(entry.Id)) return Hold("invalid-event");
        if (seen.TryGetValue(entry.Id, out var prior))
            return prior == entry ? Report("duplicate") : Hold("conflicting-message");
        seen.Add(entry.Id, entry);
        var reference = entry.Execution;

        switch (entry.Kind)
        {
            case "fill":
                if (string.IsNullOrWhiteSpace(reference) || entry.Quantity == 0 ||
                    !fills.TryAdd(reference, entry.Quantity))
                    return Hold("invalid-or-conflicting-fill");
                position = checked(position + entry.Quantity);
                reconciliation = null;
                return Report("fill");

            case "bust":
                if (entry.Quantity != 0 || reference is null || !fills.TryGetValue(reference, out var quantity))
                    return Hold("unknown-execution");
                if (!busted.Add(reference)) return Hold("conflicting-bust-id");
                position = checked(position - quantity);
                return Hold("trade-busted");

            case "order":
                if (entry.Quantity == 0 || reference is not null) return Hold("invalid-order");
                long projected = checked(position + entry.Quantity);
                bool increases = Magnitude(projected) > Magnitude(position) ||
                    projected != 0 && position != 0 && Math.Sign(projected) != Math.Sign(position);
                bool exceeds = projected is > Cap or < -Cap;
                if (increases && held) return Report(exceeds ? "risk-cap-and-review" : "review-hold");
                if (exceeds) return Report("risk-cap");
                return Report(increases ? "accepted-risk-cap" : "accepted-risk-reducing");

            case "reconcile":
                if (!held || reference is not null || entry.Quantity != position)
                    return Hold("position-mismatch");
                reconciliation = entry.Id;
                return Report("reconciled");

            case "ops-approve":
                if (!held || entry.Quantity != 0 || reconciliation is null || reference != reconciliation)
                    return Hold("approval-needs-current-reconciliation");
                held = false;
                reconciliation = null;
                return Report("resumed");

            default:
                return Hold("unknown-event-kind");
        }
    }

    private static ulong Magnitude(long value) => value < 0 ? (ulong)(-(value + 1)) + 1 : (ulong)value;
    private Decision Report(string reason) => new(position, held, reason);
    private Decision Hold(string reason)
    {
        held = true;
        reconciliation = null;
        return Report(reason);
    }
}
