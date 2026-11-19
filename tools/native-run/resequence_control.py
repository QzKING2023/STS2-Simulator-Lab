"""Update trace seq and footer counts on a mutated test copy (no hash chains)."""
from collections import Counter
from pathlib import Path
import json, sys


def resequence(directory: Path) -> None:
    trace_path = directory / "trace.jsonl"
    rows = [json.loads(line) for line in trace_path.read_text(encoding="utf-8-sig").splitlines() if line.strip()]
    if not rows:
        return
    counts = Counter(r["payload"]["kind"] for r in rows[:-1])
    footer = rows[-1]["payload"]["detail"]
    footer["priorCount"] = len(rows) - 1
    footer["counts"] = dict(counts)
    for i, row in enumerate(rows, 1):
        row["seq"] = i
        row.pop("prev", None)
        row.pop("hash", None)
    text = "\n".join(json.dumps(r, ensure_ascii=False) for r in rows) + "\n"
    trace_path.write_text(text, encoding="utf-8")
    seal_path = directory / "trace-seal.json"
    if seal_path.exists():
        seal = json.loads(seal_path.read_text(encoding="utf-8-sig"))
        seal["count"] = len(rows)
        seal["chain"] = ""
        seal["bytes"] = len(text.encode("utf-8"))
        seal_path.write_text(json.dumps(seal), encoding="utf-8")
        result_path = directory / "result.json"
        if result_path.exists():
            result = json.loads(result_path.read_text(encoding="utf-8-sig"))
            result["trace"] = seal
            result_path.write_text(json.dumps(result), encoding="utf-8")


if __name__ == "__main__":
    resequence(Path(sys.argv[1]).resolve())
