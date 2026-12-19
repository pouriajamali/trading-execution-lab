# The Position Was Flat. Then the Exchange Busted a Fill.

In my replay, I bought ten and sold ten. The position was flat. Then a late trade cancel arrived for the sell execution `SELL-10`. After replaying that message, I was long ten again. The desk had a request to buy three more. It would take the position to thirteen against a cap of twelve, and I wanted the denial to record the active review hold as well.

I kept the original execution and appended the bust. CME’s Drop Copy trade-cancel description illustrates why the execution reference matters. The cancel notification has its own identity and refers to the original trade via `ExecRefID`. I modeled a normalized event record with those two concepts. I did not connect this example to a gateway. [CME Trade Cancel](https://cmegroupclientsite.atlassian.net/wiki/spaces/EPICSANDBOX/pages/665124962)

| Event | Replay position | Exposure decision |
| --- | ---: | --- |
| BUY 10, then SELL 10 | 0 | No review hold |
| Bust references SELL-10 | +10 | Review hold |
| Request BUY 3 | +10 | Denied, cap and review hold |
| Complete reconciliation and Operations approval | +10 | Hold cleared, cap still enforced |

The sell is useful evidence precisely because it once happened. Removing that row would hide how the desk reached flat before the late event. An exact retry of the bust did not change the position. An unknown reference or conflicting message kept the book under review. I cleared the hold only after the replayed position matched the external position in my fixture and simulated Operations approved that matching reconciliation. The cap still rejected BUY 3 afterwards. In this toy model, a risk-reducing order can pass the hold when its projected position stays within the cap.

I compared fourteen decisions against a written expectation. I also terminated a child process after its third durably appended record. Restart read that journal, replayed the remaining events, and produced the exact decision output and journal of the continuous run. A deliberately truncated record required review instead of continuing. The exercise covers a single simulated instrument and account with local process interruption. It does not model exchange routing, working-order exposure, multiple feeds, or power-loss recovery.

The [trade-bust demo](README.md) is a focused extension beside [Trading Execution Lab v0.6.0-preview.2](https://github.com/pouriajamali/trading-execution-lab/releases/tag/v0.6.0-preview.2). I treated execution correction and session recovery as different responsibilities. The account state and execution history belong here. Delivery, replay boundaries and session continuity belong to the related [FIX Session Recovery Harness contract](https://github.com/pouriajamali/fix-session-recovery-harness/blob/89e32d95a8c35dc4c508abbaba1f27b72b502ce2/docs/CONTRACT.md).
