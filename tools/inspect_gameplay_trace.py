"""Read an actual Editor run. Uses only the Python standard library; does not modify the trace."""
import argparse
import json
from collections import Counter
from pathlib import Path


def read_events(path):
    events = []
    partial = False
    lines = path.read_text(encoding="utf-8-sig").splitlines()
    for index, line in enumerate(lines):
        try:
            events.append(json.loads(line))
        except json.JSONDecodeError:
            # The Editor may still be writing the final line. Never skip a malformed middle line.
            if index != len(lines) - 1:
                raise
            partial = True
    return events, partial


def zombie_state(event, key):
    value = event.get(key)
    # Unity serializes null nested classes as a default object with id=0.
    return value if value and value.get("id") else None


def summarize(events):
    drawings = {e["gestureId"]: e for e in events if e["kind"] == "recognition_result"}
    casts = {}
    shots = {}
    impacts = {}
    ignored_impacts = {}
    resolved = set()
    rows = []
    findings = []
    for e in events:
        kind = e["kind"]
        cast_id = e.get("castId", 0)
        if kind == "cast_received":
            casts[cast_id] = e
        elif kind in ("cast_matched", "cast_mismatch", "cast_ignored"):
            casts.setdefault(cast_id, {})["decision"] = kind
            casts[cast_id]["detail"] = e.get("detail")
            if kind == "cast_matched":
                for target in e.get("targets") or []:
                    if target and target.get("id") and (not target["alive"] or target["symbol"] != e["symbol"]):
                        findings.append({"sequence": e["sequence"], "issue": "Selected target does not match the cast symbol.", "event": e})
        elif kind == "projectile_launch":
            shots[e["projectileId"]] = e
        elif kind == "projectile_hit":
            impacts[e["projectileId"]] = e
        elif kind == "impact_ignored":
            ignored_impacts[e["projectileId"]] = e.get("detail")
        elif kind == "damage_applied":
            before, after = zombie_state(e, "before"), zombie_state(e, "after")
            if before and after and before.get("alive") and before["hp"] - after["hp"] != e["damage"]:
                findings.append({"sequence": e["sequence"], "issue": "Observed HP change differs from requested damage.", "event": e})
            if after and after.get("alive") and after.get("faceSymbol") and after["faceSymbol"] != after["symbol"]:
                findings.append({"sequence": e["sequence"], "issue": "Face view and current symbol disagree.", "event": e})
        elif kind == "projectile_resolved":
            pid = e["projectileId"]
            resolved.add(pid)
            shot, impact = shots.get(pid, {}), impacts.get(pid, {})
            before, after = zombie_state(impact, "before"), zombie_state(e, "after")
            cast = casts.get(cast_id, {})
            drawing = drawings.get(cast.get("gestureId"), {})
            row = {"cast_id": cast_id, "gesture_id": cast.get("gestureId", 0),
                   "projectile_id": pid, "recognized_symbol": drawing.get("symbol", cast.get("symbol")),
                   "confidence": drawing.get("confidence"), "target_id": before.get("id") if before else None,
                   "hp_before": before.get("hp") if before else None,
                   "hp_after": after.get("hp") if after else None,
                   "alive_after": after.get("alive") if after else None,
                   "symbol_before": before.get("symbol") if before else None,
                   "symbol_after": after.get("symbol") if after else None,
                   "damage_requested": shot.get("damage"),
                   "impact_ignored": ignored_impacts.get(pid),
                   "same_symbol_after_hit": bool(before and after and after.get("alive") and before.get("symbol") == after.get("symbol"))}
            rows.append(row)
    return {"event_counts": dict(Counter(e["kind"] for e in events)),
            "projectiles": rows, "casts": list(casts.values()), "findings": findings,
            "recognitions": [{key: e.get(key) for key in ("gestureId", "symbol", "accepted", "confidence", "oodDistance", "detail")} for e in drawings.values()],
            "pending_projectiles": [pid for pid in shots if pid not in resolved],
            "note": "No findings means no checked invariant failed in the recorded events. It does not prove AI read the user's intended shape correctly or that an incomplete trace is bug-free."}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("path", nargs="?", type=Path, help="events.jsonl or its session directory; defaults to latest local Editor run")
    args = parser.parse_args()
    path = args.path
    if path is None:
        pointer = Path(__file__).resolve().parents[1] / ".utmp/gameplay-traces/latest.txt"
        if not pointer.exists():
            parser.error("No local trace yet. Restart Play Mode in Gameplay and draw first.")
        path = Path(pointer.read_text(encoding="utf-8-sig").strip())
    if path.is_dir():
        path = path / "events.jsonl"
    events, partial = read_events(path)
    report = summarize(events)
    report["trace"] = str(path.resolve())
    report["partial_final_line"] = partial
    # ASCII JSON survives legacy Windows stdout code pages; strings retain their Unicode via escapes.
    print(json.dumps(report, ensure_ascii=True, indent=2))


if __name__ == "__main__":
    main()
