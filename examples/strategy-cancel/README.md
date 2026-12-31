# Cancelling an order while the strategy is stuck

[Pouria Jamali](https://github.com/pouriajamali) · [MIT](../../LICENSE) · ASP.NET Core 10

Run five local cases with a separate worker process and a simulated venue. This standalone example uses synthetic data and a temporary IPv4 loopback port. Use an isolated development environment. It needs no account, third-party packages or external service.

## Run independently

Install the .NET 10 SDK with ASP.NET Core. Start in the repository root. The main project pins SDK 11 and shared build properties. Copy just the two source files into a fresh directory outside the checkout to run with SDK 10. The commands below use PowerShell and were tested with SDK 10.0.303.

```powershell
$work = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N')))
Copy-Item ./examples/strategy-cancel/Program.cs, ./examples/strategy-cancel/Trading.csproj -Destination $work.FullName
Set-Location $work.FullName
dotnet --version
dotnet run --project Trading.csproj -c Release
```

Use an SDK 10.x environment for this run. The command creates a local JSON report and replaces it on rerun. An unexpected result raises an exception and exits with an error.

## Reading the result

Three of ten contracts have filled. Can you safely release the other seven when the strategy stops reading commands?

| Case | Filled | Confirmed cancelled | Still reserved |
| --- | ---: | ---: | ---: |
| Normal worker | 3 | 7 | 0 |
| Blocked worker | 3 | 0 | 7 |
| Supervisor bypasses worker | 5 | 5 | 0 |
| Final acknowledgement missing | 5 | 0 | 5 |
| Control unavailable | 3 | 0 | 7 |

Each case starts a child process. The blocked worker stops before reading its input pipe. After 150 ms the parent checks whether a cancellation reached the mock venue. In the supervisor cases the parent sends the command directly. Two more contracts fill before cancellation is confirmed. HTTP 202 acknowledges the request. Only the final event releases the outstanding quantity.

ASP.NET Core 10 streams scripted events via `TypedResults.ServerSentEvents`. The client verifies the sequence and checks that filled, confirmed cancelled and reserved quantities still add up to ten. The parent hosts both the supervisor and the venue, so the exercise covers a stalled child on a working host. It does not test host loss, reconnection or an exchange connection. Timings are client observations.

Expected final line begins with `PASS 5/5`. Inspect `trading.json` for the event trace. In `lost-ack`, the five unconfirmed contracts stay reserved.
