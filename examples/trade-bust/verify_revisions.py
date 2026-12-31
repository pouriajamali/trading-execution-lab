# Copyright (c) 2026 Pouria Jamali. SPDX-License-Identifier: MIT
from itertools import permutations
import json
from pathlib import Path
from queue import Queue
import subprocess
import sys
import tempfile
from threading import Thread


FIXTURES = Path(__file__).resolve().parent / "fixtures"
EVENTS = json.loads((FIXTURES / "revisions.json").read_bytes())
EXPECTED = json.loads((FIXTURES / "revisions-expected.json").read_bytes())
A4, B1, A1, A2, _, A3 = EVENTS


def invoke(command, source, journal):
    return subprocess.run([*command, str(source), str(journal)], capture_output=True, timeout=30)


def decisions(result):
    assert result.returncode == 0, result.stderr.decode()
    return json.loads(result.stdout)


def checkpoint(command, source, journal, count, expected_prefix):
    with subprocess.Popen([*command, str(source), str(journal), "--pause-after", str(count)],
                          stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True) as process:
        ready = Queue()
        listener = Thread(target=lambda: ready.put(process.stdout.readline()), daemon=True)
        listener.start()
        try:
            assert ready.get(timeout=15).strip() == "CHECKPOINT"
            assert process.poll() is None
            assert [json.loads(row) for row in journal.read_bytes().splitlines()] == expected_prefix
            locked = invoke(command, source, journal)
            assert locked.returncode == 2 and not locked.stdout
        finally:
            if process.poll() is None:
                process.kill()
            process.wait(timeout=15)
            listener.join(timeout=15)
        assert process.returncode != 0


def view(result):
    return [(row["Position"], row["Reserved"], row["State"]) for row in result]


def main(command, directory):
    def replay(name, entries):
        source = directory / (name + ".json")
        journal = directory / (name + ".jsonl")
        source.write_text(json.dumps(entries), encoding="utf-8")
        result = invoke(command, source, journal)
        return source, journal, result

    source, steady, normal = replay("sample", EVENTS)
    assert decisions(normal) == EXPECTED
    for cut in (1, 4):
        stopped = directory / f"stopped-{cut}.jsonl"
        checkpoint(command, source, stopped, cut, EVENTS[:cut])
        assert invoke(command, source, stopped).stdout == normal.stdout
        assert stopped.read_bytes() == steady.read_bytes()
        assert invoke(command, source, stopped).stdout == normal.stdout

    ordered = [A1, B1, A2, A3, A4, A4]
    source, steady, normal = replay("ordered", ordered)
    assert view(decisions(normal)) == [
        (9, 5, "settled"), (12, 2, "settled"), (5, 9, "settled"),
        (10, 4, "settled"), (9, 5, "settled"), (9, 5, "settled"),
    ]
    assert decisions(normal)[-1]["Reason"] == "duplicate"
    stopped = directory / "stopped-ordered.jsonl"
    checkpoint(command, source, stopped, 4, ordered[:4])
    assert invoke(command, source, stopped).stdout == normal.stdout
    assert stopped.read_bytes() == steady.read_bytes()

    for index, ordering in enumerate(permutations((A1, A2, A3, A4, B1))):
        _, _, result = replay(f"ordering-{index}", ordering)
        result = decisions(result)
        # Both active fills are 4 + 3; opening inventory is 2; the order has 12 lots.
        assert view(result)[-1] == (9, 5, "settled"), (ordering, result)
        assert sum(len(row["Applied"]) for row in result) == 5
        assert result[-1]["Pending"] == []
        for row in result:
            assert row["Position"] + row["Reserved"] == 14

    pending_source, pending_journal, result = replay("missing-parent", [A4, A2, B1])
    assert view(decisions(result)) == [(2, 12, "pending"), (2, 12, "pending"), (5, 9, "pending")]
    assert decisions(result)[-1]["Pending"] == [
        {"Id": "a2", "Execution": "A", "Revision": 2, "WaitingFor": 1},
        {"Id": "a4", "Execution": "A", "Revision": 4, "WaitingFor": 1},
    ]
    assert invoke(command, pending_source, pending_journal).stdout == result.stdout
    pending_source.write_text(json.dumps([A4, A2, B1, A1, A3]), encoding="utf-8")
    assert view(decisions(invoke(command, pending_source, pending_journal)))[-1] == (9, 5, "settled")

    for name, bad, reason in (
        ("wrong-kind-order", A2 | {"Kind": "correct", "Quantity": 6}, "invalid-revision"),
        ("same-id-changed-body", A4 | {"Quantity": 6}, "conflicting-message"),
        ("same-revision-new-id", A4 | {"Id": "fork"}, "conflicting-revision"),
    ):
        source, steady, normal = replay(name, [A4, B1, bad, A1, A2, A3])
        result = decisions(normal)
        assert view(result) == [(2, 12, "pending"), (5, 9, "pending"), *[(5, 9, "invalid")] * 4]
        assert result[2]["Reason"] == reason and result[3]["Reason"] == "invalid-stream"
        stopped = directory / f"stopped-{name}.jsonl"
        checkpoint(command, source, stopped, 3, [A4, B1, bad])
        assert invoke(command, source, stopped).stdout == normal.stdout
        assert stopped.read_bytes() == steady.read_bytes()

    _, _, result = replay("temporarily-overfilled", [B1 | {"Quantity": 6}, A1, A2, A3, A4])
    assert view(decisions(result)) == [
        (8, 6, "settled"), (None, None, "overfilled"), (8, 6, "settled"),
        (13, 1, "settled"), (12, 2, "settled"),
    ]

    source, journal, _ = replay("journal-checks", EVENTS)
    complete = journal.read_bytes()
    source.write_text(json.dumps(ordered), encoding="utf-8")
    mismatch = invoke(command, source, journal)
    assert mismatch.returncode == 2 and b"Journal does not match" in mismatch.stderr
    assert journal.read_bytes() == complete
    source.write_text(json.dumps(EVENTS), encoding="utf-8")
    journal.write_bytes(complete + b'{"Id":')
    torn = invoke(command, source, journal)
    assert torn.returncode == 2 and b"Incomplete journal line" in torn.stderr
    assert journal.read_bytes() == complete + b'{"Id":'
    source.write_text(json.dumps([A1, None]), encoding="utf-8")
    journal = directory / "unused.jsonl"
    malformed = invoke(command, source, journal)
    assert malformed.returncode == 2 and not journal.exists()

    print("PASS: 120 orderings, six forced stops, pending and invalid streams, duplicate and overfill checks, journal validation.")


if __name__ == "__main__":
    if not __debug__:
        raise RuntimeError("Run this verifier with assertions enabled.")
    with tempfile.TemporaryDirectory(prefix="trade-bust-") as scratch:
        main(["dotnet", str(Path(sys.argv[1]).resolve()), "--revisions"], Path(scratch))
