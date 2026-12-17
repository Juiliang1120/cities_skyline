"""Compare a single complete Unity run. Never combine different machines or builds."""
import csv
import json
import sys
from pathlib import Path

report = json.loads(Path(sys.argv[1]).read_text())
if not report.get("unity"):
    raise SystemExit("A Unity export is required")
groups = {}
for row in report["rows"]:
    key = tuple(row[k] for k in ("workload", "count", "nodes", "window"))
    group = groups.setdefault(key, {})
    if row["mode"] in group or not row["meanMs"] > 0:
        raise SystemExit("Invalid or duplicate measurement")
    group[row["mode"]] = row["meanMs"]
modes = ["Managed", "BurstSerial", "Jobs", "BurstJobs", "EcsChunks"]
if len(groups) != 17 or any(set(group) != set(modes) for group in groups.values()):
    raise SystemExit("Incomplete suite")
writer = csv.writer(sys.stdout)
writer.writerow(["workload", "count", "nodes", "window", "A/B", "C/D", "A/C", "B/D", "E_ms"])
for key, values in groups.items():
    a, b, c, d, e = (values[m] for m in modes)
    writer.writerow([*key, a / b, c / d, a / c, b / d, e])
