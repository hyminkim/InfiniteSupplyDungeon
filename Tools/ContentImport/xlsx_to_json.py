#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
콘텐츠 표(사건 / 사건 효과 / 소문 xlsx) -> content.json 변환기.

사람이 손으로 옮기면 281건 중 어딘가가 틀린다. xlsx가 원본이고 이 스크립트가 JSON을 만들며,
Unity 에디터 임포터(ISD/Content/Import content.json)가 JSON을 ContentTable 에셋으로 옮긴다.
낮음 우선순위 데이터도 전부 담는다 — 어떤 우선순위를 게임에 통과시킬지는 JSON이 아니라
App의 ContentTableConverter가 정한다.

필요: pip install openpyxl
사용: python Tools/ContentImport/xlsx_to_json.py [입력_폴더] [출력_json]
      (기본값: Docs/콘텐츠테이블, Docs/콘텐츠테이블/content.json)
검증에 실패하면 메시지를 찍고 종료 코드 1로 끝난다(JSON은 쓰지 않는다).
"""
import json
import os
import re
import sys

import openpyxl

EXPECTED_EVENTS = 281
EXPECTED_HIGH = 171
EXPECTED_EFFECTS = 281
EXPECTED_RUMOURS = 49


def rows_of(path):
    ws = openpyxl.load_workbook(path, data_only=True).active
    rows = list(ws.iter_rows(values_only=True))
    return rows[1:]  # 1행은 헤더


def s(v):
    return "" if v is None else str(v).strip()


def parse_duration(v):
    t = s(v)
    if t == "즉시":
        return 0
    if t in ("-", ""):
        return -1
    return int(round(float(t)))


def parse_value(v):
    if isinstance(v, (int, float)):
        return float(v)
    t = s(v)
    if t in ("-", ""):
        return 0.0
    if t.endswith("%"):
        return float(t[:-1].replace("+", "")) / 100.0
    return float(t)


def expand_ids(text, errors, rum_id):
    ids = []
    for part in [p.strip() for p in text.split(",") if p.strip()]:
        m = re.fullmatch(r"EVT-(\d+)~(\d+)", part)
        if m:
            a, b = int(m.group(1)), int(m.group(2))
            ids.extend("EVT-%03d" % n for n in range(a, b + 1))
        elif re.fullmatch(r"EVT-\d+", part):
            ids.append(part)
        else:
            errors.append("%s: 연결 사건 ID를 해석할 수 없다: '%s'" % (rum_id, part))
    return ids


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else "Docs/콘텐츠테이블"
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(root, "content.json")
    errors = []

    events = [
        {"id": s(r[0]), "name": s(r[1]), "category": s(r[2]), "condition": s(r[3]),
         "priority": s(r[4]), "note": s(r[5])}
        for r in rows_of(os.path.join(root, "사건.xlsx")) if s(r[0])
    ]
    effects = [
        {"eventId": s(r[0]), "kind": s(r[1]), "target": s(r[2]), "direction": s(r[3]),
         "durationDays": parse_duration(r[4]), "value": parse_value(r[5]), "special": s(r[6])}
        for r in rows_of(os.path.join(root, "사건 효과.xlsx")) if s(r[0])
    ]
    rumours = []
    for r in rows_of(os.path.join(root, "소문.xlsx")):
        if not s(r[0]):
            continue
        rumours.append({"id": s(r[0]), "title": s(r[1]), "text": s(r[2]), "kind": s(r[4]),
                        "linkedEventIds": expand_ids(s(r[3]), errors, s(r[0]))})

    # ---- 검증 ----
    def dups(items, key):
        seen, bad = set(), set()
        for it in items:
            k = it[key]
            (bad if k in seen else seen).add(k)
        return sorted(bad)

    for name, items, key in (("사건", events, "id"), ("소문", rumours, "id")):
        for d in dups(items, key):
            errors.append("%s ID 중복: %s" % (name, d))
    for d in dups(effects, "eventId"):
        errors.append("사건 효과가 사건당 1행이 아니다: %s" % d)

    event_ids = {e["id"] for e in events}
    for e in events:
        if e["priority"] not in ("높음", "낮음"):
            errors.append("%s: 우선순위가 높음/낮음이 아니다: '%s'" % (e["id"], e["priority"]))
    for f in effects:
        if f["eventId"] not in event_ids:
            errors.append("사건 효과의 사건 ID가 없다: %s" % f["eventId"])
    linked = set()
    for r in rumours:
        for i in r["linkedEventIds"]:
            if i not in event_ids:
                errors.append("%s: 존재하지 않는 연결 사건 %s" % (r["id"], i))
            linked.add(i)
    for e in events:
        if e["priority"] == "높음" and e["id"] not in linked:
            errors.append("높음 사건이 어떤 소문에도 연결되지 않았다: %s" % e["id"])

    high = sum(1 for e in events if e["priority"] == "높음")
    print("events  %d (높음 %d)  expected %d (높음 %d)" % (len(events), high, EXPECTED_EVENTS, EXPECTED_HIGH))
    print("effects %d  expected %d" % (len(effects), EXPECTED_EFFECTS))
    print("rumours %d  expected %d" % (len(rumours), EXPECTED_RUMOURS))
    if (len(events), high, len(effects), len(rumours)) != (EXPECTED_EVENTS, EXPECTED_HIGH, EXPECTED_EFFECTS, EXPECTED_RUMOURS):
        errors.append("건수가 기대와 다르다 (표가 바뀌었다면 이 스크립트의 EXPECTED_* 상수를 갱신).")

    if errors:
        print("검증 실패 (%d건):" % len(errors), file=sys.stderr)
        for e in errors[:50]:
            print("  - " + e, file=sys.stderr)
        sys.exit(1)

    with open(out, "w", encoding="utf-8", newline="\n") as fp:
        json.dump({"events": events, "effects": effects, "rumours": rumours}, fp, ensure_ascii=False, indent=2)
        fp.write("\n")
    print("wrote " + out)


if __name__ == "__main__":
    main()
