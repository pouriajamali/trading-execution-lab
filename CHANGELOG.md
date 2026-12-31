# Changes

## v0.6.0-preview.4 — Trade Bust and Risk Replay

- Bring the standalone trade-bust example into the default branch. Add revision replay for a partially filled synthetic order, with deferred corrections, exact duplicate handling and restart from a flushed journal.
- Add a numeric fixture and a verifier for 120 equivalent arrival orders, invalid streams, forced process stops and journal mismatch or truncation.
- Retain the earlier position-only input and output. See the [example and upgrade guide](examples/trade-bust/README.md).

## Source regression M1 — 10 November 2026 (source only)

- Add one actual-API TestServer case that withholds a completed response after
  observing its committed SQLite rows. Fresh read-only SQL checks the literal
  state/receipt/audit oracle, later state, reopen without reseed, three historical
  replays and two valid changed-intent conflicts without repeated effects.
- Strengthen the existing pre-commit rollback/retry case with target-key receipt,
  outbox and stored-decision checks; no production failpoint or behavior change.
- Local Windows SDK 10.0.404 / actual runtime 10.0.15: 57 C# cases pass, zero
  failed/skipped. Three intentionally failing counterexamples were rejected and
  restored before the full suite passed again.
- [Automatic exact-source CI](https://github.com/pouriajamali/trading-execution-lab/actions/runs/42876813842)
  for `90a608bba69608b6a1ab819d8b5e7ed296e238c5` passed on Windows x64 and
  Ubuntu 24.04 x64: each ran 57 C# cases, 11 protocol tests, 16 controlled launcher
  cases and 22 extracted-package HTTP/SQLite checks. Proof manifests record SDK
  10.0.403; unit-runner logs report runtime 10.0.15. Temporary CI packages were
  validated; the release job and large native-archive upload were skipped.
- Preserve runtime/API/UI, project/package/lock/CI/scripts/provenance, historical
  evidence and v0.5.2-preview.1 binaries. CI retains SDK 10.0.403. Historical
  runtime-tag counts remain 56; no new runtime version, tag or published binary package.

## v0.5.1-preview.1 — 5 November 2026

- Label failed fetches stale; preserve unknown request/key across relogin;
  block new reservations in the button and form handler until safe to send.
- Verify bounded session/state/receipt DTOs, safe integer/exposure invariants
  and known reasons. Never render raw malformed responses.
- Reject signed operator JWTs with blank subjects and configured Kestrel
  endpoints before DB creation; loopback/Host guards cover API-only mode too.
- Propagate launcher child exit, restore environment and clean only its own
  temporary data. Forced termination/cleanup failure remain explicit limits.
- 56 C# cases, 11 protocol tests, launcher cases and 22 real HTTP/SQLite checks.
- Matching Windows/Linux x64 framework-dependent packages, manifests,
  dependency licenses and source/checksums, aggregated without rebuilding
  tested archives. Installed ASP.NET Core 10.0.14+ (10.0 patch) and pwsh 7 required.
- Add quickstart and claim/test case study. Preserve old tags and historical
  measurement bytes; remove fresh profiling from correctness CI.
## Documentation onboarding — 5 November 2026 (9a9b494)

- Clarify the source quick start and expected result, and link focused contribution guidance. Runtime behavior, release assets and recorded measurements are unchanged.


## Documentation — 5 November 2026

- Lead with a one-minute browser walkthrough and distinguish its JavaScript model from the downloadable .NET/SQLite operator panel.
- Add the owner's approved MIT license for original public sample material and a contribution guide for synthetic, reproducible reports.
- Application code, tests and existing release archives are unchanged.

## v0.5.0-preview.1 — 4 November 2026

- Optional loopback React/TypeScript operator panel over the existing reservation API.
- Rate-limited local operator sign-in, short-lived JWT, read-only exposure/order status and explicit exact-request replay.
- Windows launcher with a fresh synthetic database. Static assets are built into the .NET publish bundle.
- 43 .NET cases and two UI protocol tests. Browser checks cover login rejection, acceptance, replay and limit denial.

## v0.4.0 — 3 November 2026

- Actual file-backed SQLite state, receipt and audit-outbox atomic commit.
- Content-checked idempotency, persistent limit guard and transactional inbox/counter.
- ASP.NET Core reservation endpoint with JWT validation and operator-role policy.
- Nine integration cases: reopen, historical replay, rollback, competing connections, duplicate-key
  races, redelivery, configuration guard and actual HTTP authentication/authorization.
- Existing 24 core and 9 host cases retained; 42 total. Synthetic control-plane
  code, no broker/cloud deployment or employer/HFT performance claim.

## v0.3.0

Bounded single-writer host, nine hosting cases and reproducible finite measurements.
Existing source release and raw measurements remain available.

## v0.2.0 / v0.1.0

Typed immutable order/risk model and 24 cases; v0.2.0 moved the public target to
.NET10. Older source tags remain unchanged.

## 0.6.0-preview.1 — .NET11 preview,18 November 2026

- SDK 11.0.100/net11.0/C# 15/runtime 11.0.0; preserve SQLite/frontend pins and synthetic behavior.
- Both local platforms: Release Measurements build,59 C# cases,11 protocol cases,
  TypeScript/Vite build and 16 controlled launcher scenarios passed.
- Independently qualified Windows/Linux SDK/runtime and 33-package/14-command
  locked two-RID restore/current advisory audit. No performance claim added.
- Two literal compatibility cases cover persisted/wire/schema behavior in addition
  to the original 57 tests. No production or broker integration is introduced.
- Windows 26H2/build 26300 remains experimental, official support unconfirmed.
- Native package/runtime checks, known-key signatures and direct release evidence:
  [release notes](docs/RELEASE-v0.6.0-preview.1.md). GitHub Actions was not run.
