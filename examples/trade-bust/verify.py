# Copyright (c) 2026 Pouria Jamali. SPDX-License-Identifier: MIT
import json
from pathlib import Path
from queue import Queue
import subprocess
import sys
import tempfile
from threading import Thread

fixture = Path("fixtures")
expected = json.loads((fixture / "expected.json").read_bytes())
events_path = fixture / "events.json"
events = json.loads(events_path.read_bytes())
base = ["dotnet", sys.argv[1], str(events_path)]

with tempfile.TemporaryDirectory() as scratch:
    directory = Path(scratch)
    continuous = directory / "continuous.jsonl"
    recovered = directory / "recovered.jsonl"
    normal = subprocess.check_output([*base, str(continuous)])
    assert json.loads(normal) == expected
    process = subprocess.Popen([*base, str(recovered), "--pause-after", "3"],
                               stdout=subprocess.PIPE, text=True)
    checkpoint = Queue()
    listener = Thread(target=lambda: checkpoint.put(process.stdout.readline()), daemon=True)
    listener.start()
    try:
        assert checkpoint.get(timeout=15).strip() == "CHECKPOINT"
        assert [json.loads(line) for line in recovered.read_bytes().splitlines()] == events[:3]
        assert process.poll() is None
    finally:
        if process.poll() is None:
            process.kill()
        process.wait(timeout=15)
        listener.join(timeout=15)
        process.stdout.close()
    assert process.returncode != 0
    resumed = subprocess.check_output([*base, str(recovered)])
    assert resumed == normal and recovered.read_bytes() == continuous.read_bytes()
    assert [json.loads(line) for line in recovered.read_bytes().splitlines()] == events
    assert subprocess.check_output([*base, str(recovered)]) == normal

    with recovered.open("ab") as stream:
        stream.write(b'{"Id":')
    before = recovered.read_bytes()
    error = subprocess.run([*base, str(recovered)], capture_output=True)
    assert error.returncode == 2 and b"Incomplete journal line" in error.stderr
    assert recovered.read_bytes() == before

print(normal.decode().strip())
print("PASS: 14 exact decisions, forced termination, restart, idempotent replay, torn-tail denial.",
      file=sys.stderr)
