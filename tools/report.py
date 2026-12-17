"""Validate paired benchmark exports and build the offline cloud report."""
import csv
import json
import math
from pathlib import Path

root = Path(__file__).resolve().parents[1]
results = root / "results"


def read(directory, count):
    data = json.loads((directory / "baseline.json").read_text())
    with (directory / "baseline.csv").open() as stream:
        rows = list(csv.DictReader(stream))
    assert len(data["rows"]) == len(rows) == count
    keys = set()
    for row, csv_row in zip(data["rows"], rows):
        assert row.keys() == csv_row.keys()
        for key, value in row.items():
            assert value == type(value)(csv_row[key]), key
        assert row["mode"] == "A-CLR" and row["ticks"] >= 128
        assert 0 < row["medianMs"] <= row["p95Ms"] <= row["p99Ms"]
        assert math.isclose(row["meanMs"] * row["unitsPerSecond"], 1000 * row["count"])
        keys.add(tuple(row[k] for k in ("workload", "count", "nodes", "window")))
    assert len(keys) == count
    return data


runs = [read(results, 17), read(results / "stress", 21)]
template = (root / "tools/report.template").read_text()
payload = json.dumps(runs, ensure_ascii=False).replace("<", r"\u003c")
(results / "dashboard.html").write_text(template.replace("/*DATA*/", payload))
print("Validated 38 paired measurements")
