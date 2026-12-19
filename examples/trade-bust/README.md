# Trade bust replay

Pouria Jamali · One synthetic account and instrument, offline

```text
BUY 10 → SELL 10 → flat → bust SELL-10 → +10 / held → BUY 3 denied
                                    → reconcile +10 → Operations approval
```

With .NET SDK 10.0.303 and Python 3.13, run from this directory:

```pwsh
dotnet build TradeBust.csproj -c Release -p:NuGetAudit=false
python -B verify.py bin/Release/net10.0/TradeBust.dll
```

For a single demo run use `dotnet bin/Release/net10.0/TradeBust.dll fixtures/events.json bust-run.jsonl` with a new path. This records each input event into that path. The same stream and journal can resume. Exit 0 means replay completed, even when individual orders were denied. Exit 2 means an input or journal error. The verifier kills a child process after its flushed checkpoint and compares recovery with a continuous run.

[Inputs](fixtures/events.json) · [Acceptance oracle](fixtures/expected.json) · [ADR](ADR.md) · [Article](ARTICLE.md)
