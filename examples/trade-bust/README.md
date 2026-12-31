# Trade Bust and Risk Replay

[Pouria Jamali](https://github.com/pouriajamali) · [MIT](../../LICENSE) · .NET 10 source preview

Start with two lots of inventory and a working buy order for twelve lots. Execution A fills seven lots and execution B fills three. Busting A reverses the seven lots and restores the corresponding reservation. The two corrections for A replace its quantity with five and then four. When correction two arrives early, the replay waits for the missing revisions.

```mermaid
flowchart LR
    A["A fills 7 • B fills 3"] --> B["A is busted • position 5 • reserved 9"]
    B --> C["A is corrected to 5"]
    C --> D["A is corrected to 4 • position 9 • reserved 5"]
    E["Second correction arrives early"] -. "defer until correction one applies" .-> D
```

## Quickstart

Install .NET SDK 10.0.303 and a .NET 10 runtime. The example pins the SDK and uses only the framework. From the checkout root, or from the extracted example source package, run the following in PowerShell (skip the first line if you are already in the example directory).

```pwsh
Set-Location examples/trade-bust
dotnet restore TradeBust.csproj --locked-mode
dotnet build TradeBust.csproj -c Release --no-restore
$journal = Join-Path ([IO.Path]::GetTempPath()) ("bust-" + [guid]::NewGuid() + ".jsonl")
dotnet bin/Release/net10.0/TradeBust.dll --revisions fixtures/revisions.json $journal
```

The final JSON object reports `Position: 9`, `Reserved: 5`, `State: "settled"` and no pending revisions. See the [input fixture](fixtures/revisions.json) and [expected decisions](fixtures/revisions-expected.json). Reuse the same input and journal to continue a stopped run or to read its completed decisions again.

With Python 3.13, run both verifiers from the example directory:

```pwsh
python -B verify.py bin/Release/net10.0/TradeBust.dll
python -B verify_revisions.py bin/Release/net10.0/TradeBust.dll
```

## Input, output, and recovery

In revision mode each record has an `Id`, `Execution`, `Revision`, `Kind`, and `Quantity` in whole lots. An execution has a fill (revision 1), an optional bust (revision 2, quantity zero), then up to two corrections (revisions 3 and 4, replacement quantities). The reservation is for an order that stays open; the example has no cancellation events.

The JSON array contains one decision per delivered record. `Applied` lists the revisions advanced by that delivery. `Pending` lists deferred records and the next missing revision for their execution. Exact redeliveries have no quantity effect. Reuse of an ID with changed content, competing claims to a revision, or a revision with the wrong kind closes the stream to further updates.

| State | Interpretation |
| --- | --- |
| `settled` | All received revisions are accounted for. |
| `pending` | The figures reflect the contiguous revisions so far. A missing predecessor keeps those figures provisional. |
| `overfilled` | Contiguous revisions exceed the working quantity. Position and reserve are null until a later revision restores the bound. |
| `invalid` | A structural or identity conflict has stopped updates. Affected figures need review. |

The process exits 0 when it evaluates the input, including outcomes that require review. Inspect the JSON state before consuming the figures. Exit 2 indicates a command, input, or journal error. This mode does not accept orders.

One writer appends each delivered record, flushes it, and reconstructs the decisions from the journal on restart. Keep the committed prefix intact if you append more deliveries. A changed prefix or incomplete final line fails closed without rewriting the journal. The verifier kills the process after a flushed checkpoint and checks that the resumed output and journal match a continuous run.

## Upgrade from v0.6.0-preview.3

Extract the new source into a separate directory and rebuild. To replay the earlier position-only scenario and its Operations review hold, omit `--revisions` and use [fixtures/events.json](fixtures/events.json) with the corresponding journal. Its JSON fields and [expected decisions](fixtures/expected.json) are unchanged. Start a new journal for the revision fixture. The two input and journal schemas differ.

This preview uses one synthetic account, instrument and working order. Its process-stop test covers a flushed local checkpoint. Storage failure, power loss, exchange sequencing and production risk controls are outside the exercise.

[Original risk hold and journal decision](ADR.md)
