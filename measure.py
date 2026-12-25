"""Export independent Unity measurements and compare alternating steps."""
import csv
import re
import sys
from pathlib import Path
from statistics import mean

versions = {"Baseline":"2.4.4","Candidate":"1.0.0"}
lines = Path(sys.argv[1]).read_text(encoding="utf-8", errors="replace").splitlines()
if any("error CS" in line for line in lines):
    raise SystemExit("C# compiler error in Unity log")
if "RIG_COMPLETE" not in lines:
    raise SystemExit("Unity run incomplete")
rows = []
observed = {}
for line in lines:
    if line.startswith("Gait observed:"):
        if observed:
            raise SystemExit("Duplicate observation")
        observed = dict(re.findall(r"(\w+)=(\S+)", line.replace(", ", " ").replace(",", ".")))
    if not line.startswith("RIG "):
        continue
    fields = dict(re.findall(r"(\w+)=(\S+)", line.replace(",", ".")))
    if observed and (observed["id"] != fields["seed"] or observed["n"] != fields["starts"] or
                     fields["reason"] != "yield" or not -1 <= float(observed["contact"]) <= .10):
        raise SystemExit("Unmatched or late observation")
    for key in ("n", "cause", "result", "contact", "height"):
        fields["observed"+key.title()] = observed.get(key, "")
    observed = {}
    rows.append(dict(version=versions[line.split()[1]], **fields))
if observed:
    raise SystemExit("Orphan observation")
if not rows:
    raise SystemExit("No RIG measurements")

for version in versions.values():
    subset = [r for r in rows if r["version"] == version]
    if not subset:
        continue
    if version=="1.0.0":
        for r in subset:
            if not (0 <= int(r["starts"]) <= 4 and abs(float(r["actualImpulse"]))<=3):
                raise SystemExit("Recovery or impact limit exceeded")
            if r["mode"] in ("slope","stairs") and (float(r["passive"])<0 or float(r["jointGap"])>.03):
                raise SystemExit("Post-shot settling or joint separation failed")
    for prefix in ("", "hz60"):
        for family, n in (("Sprint",36), ("Session",56)):
            cases=[r for r in subset if r["mode"] in (prefix+"raid"+family,
                    prefix+"raid"+family+("Long" if family=="Sprint" else "_"),
                    prefix+"raidWide"+family)]
            if not cases: continue
            if len(cases)!=n: raise SystemExit("Incomplete frequency group")
            exchanges=sum(int(r["exchanges"]) for r in cases)
            avg=sum(float(r["gapSum"]) for r in cases)/max(1,exchanges)
            triples=sum(int(r["alternation"])>=3 for r in cases)
            print(version, prefix or "hz50", family, "3+ alternating",triples,
                  "of", n, "mean interval", round(avg,3))
            if version=="1.0.0" and (not exchanges or not .08<=avg<=.34):
                raise SystemExit("Invalid transfer timing")
    latest=[r for r in subset if r["mode"].endswith("Log243")]
    if latest and (len(latest)!=7 or any(int(r["starts"]) for r in latest if float(r["speed"])==0)):
        raise SystemExit("Incomplete 2.4.3 set or stationary stride")
    current=[r for r in subset if r["mode"].endswith("Log242")]
    if current:
        if len(current)!=72 or any(int(r["starts"]) for r in current if float(r["speed"])<=.12):
            raise SystemExit("Incomplete 2.4.2 set or stationary gait")
        primary = [r for r in current if r["mode"] == "raidLog242"]
        fast = [r for r in primary if float(r["sampled"]) > 2]
        if len(primary) != 39 or len(fast) != 8:
            raise SystemExit("Incorrect raid or speed subset")
        if version == "1.0.0" and any(r["selected"] != "True" for r in current):
            raise SystemExit("Missed forward selection at 100%")
        print(version, "primary", len(primary), "chest down/up/unknown",
              sum(float(r["faceAtDrop"]) < -.55 for r in primary),
              sum(float(r["faceAtDrop"]) > .55 for r in primary),
              sum(float(r["impactTime"]) <= 0 for r in primary))
        print(version, "fast", len(fast), "3+ starts, 3+ credited, mean travel",
              sum(int(r["starts"]) >= 3 for r in fast),
              sum(int(r["marked"]) >= 3 for r in fast),
              round(mean(float(r["distance"]) for r in fast), 3))
        moving=[r for r in current if float(r["speed"])>.12]
        print(version, "242",len(current), "chosen",sum(r["selected"]=="True" for r in current),
            "chest ahead",sum(float(r["chestLead"])>0 for r in current),
            "face up",sum(float(r["faceAtDrop"])>.55 for r in current),
            "moving",len(moving),"3+ starts",sum(int(r["starts"])>=3 for r in moving),
            "distance", round(mean(float(r["distance"]) for r in moving),3))
    sprint = [r for r in subset if r["mode"].startswith("raidSprint")]
    if sprint:
        if len(sprint)!=36 or any(float(r["actualImpulse"])!=0 for r in sprint):
            raise SystemExit("Incorrect sprint sample or impulse")
        print(version, "sprint", len(sprint),
              "2+ starts", sum(int(r["starts"])>=2 for r in sprint),
              "3+ starts", sum(int(r["starts"])>=3 for r in sprint),
              "pairs", sum(int(r["firstPair"])>0 for r in sprint),
              {k:round(mean(float(r[k]) for r in sprint),3) for k in ("seconds","distance","leanSwing","peakLean","lowHold")})
    last = [r for r in subset if r["mode"].endswith("Log241")]
    if last:
        if len(last)!=62 or len(set((r["mode"], r["seed"]) for r in last))!=62:
            raise SystemExit("Incomplete 2.4.1 replay")
        still = [r for r in last if float(r["speed"])<=.12]
        if len(still)!=30 or any(int(r["starts"]) for r in still):
            raise SystemExit("Unexpected stationary steps")
        for label,check in [("back",lambda f:f<=-.72), ("front",lambda f:f>=.72), ("side",lambda f:abs(f)<.72)]:
            group=[r for r in last if float(r["speed"])>.12 and check(float(r["aimFront"]))]
            print(version,"241",label,len(group),"started",sum(int(r["starts"])>0 for r in group),
                "pairs",sum(int(r["firstPair"])>0 if label!="side" else int(r["sidePairs"])+int(r["closeOpen"])>0 for r in group),
                {k:round(mean(float(r[k]) for r in group),3) for k in ("starts","seconds","lowHold","distance","leanSwing","peakLean")})
    december = [r for r in subset if r["mode"].startswith(("raidDec","raidWideDec"))]
    if december:
        if len({(r["mode"], r["seed"]) for r in december}) != 23*2*4 or len(december) != 184:
            raise SystemExit("Incomplete 2.4.0 replay matrix")
        if any(float(r["actualImpulse"]) != 0 or abs(float(r["core"])-.55)>.001 for r in december):
            raise SystemExit("Unexpected replay impulse or trunk mass")
        for group in ("Dec","DecLong","DecFast","DecFastLong","all"):
            trials = [r for r in december if group=="all" or r["mode"].endswith(group)]
            back = [r for r in trials if float(r["aimFront"])<=-.72]
            side = [r for r in trials if abs(float(r["aimFront"]))<.72]
            def pairs_in(items,key):
                return sum(int(r[key])>0 for r in items)
            print(version,group, "back",pairs_in(back,"firstPair"),"/",len(back),
                  "open-close",pairs_in(side,"sidePairs"),"close-open",pairs_in(side,"closeOpen"),"/",len(side),
                  "lowHold",round(mean(float(r["lowHold"]) for r in trials),3))
    live=[r for r in subset if r["mode"] in ("raidSession","raidWideSession")]
    if live:
        print(version, "session",len(live),"3+ starts",sum(int(r["starts"])>2 for r in live),"mean",
            {k: round(mean(float(r[k]) for r in live),3) for k in ("starts","seconds","lowTime","lowHold","firstDrop","impactTime","distance","maxDrift")})
        for label,check in [("back",lambda f:f<=-.72), ("front",lambda f:f>=.72), ("side",lambda f:abs(f)<.72)]:
            group=[r for r in live if check(float(r["aimFront"]))]
            metric="sidePairs" if label=="side" else "firstPair"
            print(f"{version} session {label}: {metric} in {sum(int(r[metric])>0 for r in group)}/{len(group)}")
        if version=="1.0.0" and any(int(r["starts"])>4 or float(r["actualImpulse"])!=0 for r in live):
            raise SystemExit("Excess steps or impact")
    for suffix, modes in {
        "back": ("raidretreat","raidWideretreat"),
        "oblique": ("raidoblique","raidobliqueLong"),
        "logged": ("raidLogged","raidWideLogged"),
        "forward": ("raidforward","raidWideforward"),
        "recent": ("raidRecent","raidWideRecent"),
        "oblique with hit": ("raidobliqueHit",),
        "stationary": ("raidrest",),
        "stationary off": ("raidrestOff",),
        "stationary mass": ("raidrestMass",),
        "stationary mass max": ("raidrestMassMax",),
        "stationary max": ("raidrestMax",),
        "stationary mix": ("raidrestMix",),
        "stationary leaning": ("raidrestLean",),
        "stationary with hit": ("raidrestHit",),
        "side": ("raidleft","raidright","raidsideLong"),
        "side diagonal": ("raiddiagonal",),
    }.items():
        trials = [r for r in subset if r["mode"] in modes]
        if not trials:
            continue
        if version=="1.0.0" and any(abs(float(r["core"])-.55)>.001 or
                abs(float(r["actualImpulse"]))>3 for r in trials):
            raise SystemExit("Unbounded hit or unexpected trunk share")
        if suffix.startswith("stationary"):
            drift = mean(float(r["peakHipTravel"]) for r in trials)
            assert all(abs(float(r["aimFront"]))>.999 for r in trials)
            count=sum(float(r["aimFront"])*float(r["lean"])>0 for r in trials)
            print(f"{version} {suffix}: mean peak pelvis travel before landing {drift:.3f}m, chest forward {count}/{len(trials)}")
            if version=="1.0.0" and any(float(r["target"])>0 or int(r["plants"])!=0 or
                    r["reason"]!="rest" or float(r["impactTime"])<=0 for r in trials):
                raise SystemExit("Unexpected stationary gait or missed landing")
            continue
        metric = "sidePairs" if suffix.startswith("side") else "firstPair"
        pairs = sum(int(r[metric]) > 0 for r in trials)
        drift = mean(float(r["maxDrift"]) for r in trials)
        print(f"{version} {suffix}: {metric} in {pairs}/{len(trials)}, mean peak drift {drift:.3f}m")
        if suffix not in ("recent","oblique with hit") and any((float(r["distance"]) <= 0 and r["reason"]!="limp") or float(r["actualImpulse"]) != 0 for r in trials):
            raise SystemExit("Unexpected travel direction or bullet impulse in raid trials")

if len(sys.argv) > 2:
    with Path(sys.argv[2]).open("w", newline="", encoding="utf-8") as out:
        writer = csv.DictWriter(out, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)
    print(f"Exported {len(rows)} trials")
