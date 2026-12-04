#!/usr/bin/env python3
"""Did a crawler stand up when it was hit, made to cower or stunned? Reads the Achilles FRAME lines (Debug Logging) of a
Player.log from harness/probe/crawler-reactions.txt, harness/probe/crawler-stun.txt or harness/compat/dmcs-cower.txt
and prints, per event (each hit on a crawler, each DMCS cower, each wake-up from a stun: BRAIN ON): the animated hips
before it, the highest animated and physical hips in the 1.5 s after it (cut short by the next event), how many frames
the animated hips were more than 0.15 m above before, the guard's STAGGER/COWER/STUN/BRAIN lines, the FullBody layer's
clips (fb=) and when the FRAME lines first show the stagger back at None. A wake-up has no frames before it (its pose
window starts with it): its first frame is the reference, marked *. Then, from the harness steps, how long each stagger lasted:
from a hit-npc step to the next "expect-npc stagger None" step (v0.8.22 probes; the game's own stagger on a standing NPC
is probe D). A crawler sits or kneels with animated hips at
0.1-0.4 m; standing is about 0.9 m. The "hit Head" rows are the probes' kills (the dying clip rises too) and the
"hit LeftFoot" rows the next cut (creature labels are reused by the game's pool).

Then, per GAIT line (a crawler starts crawling, pauses or sits; harness/probe/crawl-pauses.txt): the animated hips just
before it, the highest and the mean in the second after it (cut short by its next GAIT line), how many frames were above
0.25 m, and the animator's Speed/Strafe in its first frame. Reference values from the Windows run of 2026-12-03 (v0.8.24):
sitting 0.09-0.13 m, crawling backward 0.07-0.15 m, forward on all fours 0.27-0.31 m, the upright kneel (Crouch_Idle at
Speed 0) 0.41 m; the old pause hold at Speed 0.12 0.25-0.41 m for the whole pause.

Usage: tools/crawler-reactions.py artifacts/harness/<run>/<scenario>/Player.log [...]"""
import re
import sys
from datetime import datetime

TS = re.compile(r"^(\S+) ")
FRAME = re.compile(r"FRAME \| (\S+ #-?\d+) \| (.*?) t=([\d.]+) f=(\d+) \| state=(\w+) ragdoll=(\w+) up=(\w+)(?: grab=\S+)? \| hips=([\d.\-]+) anim=([\d.\-]+)(.*)$")
HIT = re.compile(r"\[AchillesTendon\] (?:miss \([^)]*\)|HEEL HIT) \| target=(\S+ #-?\d+) \| part=\S+ type=(\w+)")
COWER = re.compile(r"\[DMCS\]\[Disarm Strike\] (\S+) cowers now")
GUARD = re.compile(r"\[AchillesTendon\] (LEFTOVER CLIP STOPPED|STAGGER STOPPED|STAGGER CLIP STOPPED|STAGGER ENDS|COWER STOPPED|STUN CLIP STOPPED|BRAIN OFF|BRAIN ON) \| (\S+ #-?\d+) \| (.*)$")
STEP = re.compile(r"\[BasHarness\] STEP \d+/\d+ PASS line (\d+): (.*?) -- ")
EXTRA = re.compile(r"stagger=(\w+) hit=(\w+) busy=(\w+) cower=(\w+)")
SPEED = re.compile(r"speed=([\-\d.]+)")
FB = re.compile(r"fb=(\S+)")
GAIT = re.compile(r"\[AchillesTendon\] GAIT \| (\S+ #-?\d+) \| (.*?) \| raw")
INPUT = re.compile(r"speed=([\-\d.]+) strafe=([\-\d.]+)")


def ts(line):
    m = TS.match(line)
    if not m:
        return None
    try:
        return datetime.fromisoformat(m.group(1)).timestamp()
    except ValueError:
        return None


def analyse(path):
    frames = []  # (time, label, frame, anim, hips, rest)
    events = []  # (time, kind, label)
    guards = []
    for line in open(path, encoding="utf-8", errors="replace"):
        t = ts(line)
        if t is None:
            continue
        m = FRAME.search(line)
        if m:
            frames.append((t, m.group(1), int(m.group(4)), float(m.group(9)), float(m.group(8)), m.group(10), m.group(6)))
            continue
        m = HIT.search(line)
        if m:
            events.append((t, "hit " + m.group(2), m.group(1)))
            continue
        m = COWER.search(line)
        if m:
            events.append((t, "cower", None))
            continue
        m = GUARD.search(line)
        if m:
            guards.append((t, m.group(1), m.group(2), m.group(3)))
            if m.group(1) == "BRAIN ON":
                events.append((t, "wake", m.group(2)))
    print(path)
    print("  event  | npc              | before anim | max anim after (frame +n) | max hips after | frames anim>+0.15 | guard")
    events.sort()
    for i, (t, kind, label) in enumerate(events):
        if label is None:
            # the cower names the creature by its game name; take the crawler with FRAME lines at that moment
            near = [f for f in frames if abs(f[0] - t) < 0.05]
            label = near[0][1] if near else "?"
        mine = [f for f in frames if f[1] == label]
        before = [f for f in mine if t - 0.3 <= f[0] < t]
        # up to 1.5 s, but not past the next hit or cower (a kill ends the comparison: its dying clip rises too)
        end = t + 1.5
        for t2, _, _ in events[i + 1:]:
            if t2 > t + 0.03:
                end = min(end, t2)
                break
        after = [f for f in mine if t <= f[0] < end]
        if not after:
            continue
        # a wake-up's pose window starts with it: no frames before, its first frame is the reference (marked *)
        base = sorted(f[3] for f in before)[len(before) // 2] if before else after[0][3]
        top = max(after, key=lambda f: f[3])
        tophips = max(f[4] for f in after)
        jumped = [f for f in after if f[3] > base + 0.15]
        g = [x for x in guards if x[2] == label and -0.1 < x[0] - t < 1.5]
        first = after[0][2]
        clips = []
        for f in after:
            m2 = FB.search(f[5])
            if m2 and m2.group(1) not in clips:
                clips.append(m2.group(1))
        print("  %-14s | %-20s | %11s | %.3f (f+%d)%s | %.3f | %d of %d%s | %s" % (
            kind, label, ("%.3f" % base) + ("" if before else "*"), top[3], top[2] - first,
            "" if not jumped else ", first f+%d" % (jumped[0][2] - first),
            tophips, len(jumped), len(after),
            "" if not jumped else " (%.2f s)" % (jumped[-1][0] - jumped[0][0]),
            "; ".join("%s %s" % (x[1], x[3]) for x in g) or "-"))
        if clips:
            print("  %14s   FullBody clips after it: %s" % ("", ", ".join(clips)))
        if kind.startswith("hit"):
            # the first FRAME line after the hit with the stagger back at None (the window ends with the next event)
            staggers = [(f[0], EXTRA.search(f[5])) for f in mine if t <= f[0] < (end if end > t + 1.5 else t + 1.5)]
            staggers = [(t2, m2.group(1)) for t2, m2 in staggers if m2]
            seen = [x for x in staggers if x[1] != "None"]
            back = [x for x in staggers if x[1] == "None" and seen and x[0] > seen[0][0]]
            if seen:
                print("  %14s   stagger %s, %s" % ("", seen[0][1], "None at +%.2f s" % (back[0][0] - t) if back
                      else "still %s at +%.2f s (end of its FRAME lines)" % (staggers[-1][1], staggers[-1][0] - t)))


def gait_switches(path):
    """Animated hips around every GAIT line: does a pause or a sit-down lift the crawler (the upright kneel)?"""
    frames = []
    gaits = []
    for line in open(path, encoding="utf-8", errors="replace"):
        t = ts(line)
        if t is None:
            continue
        m = FRAME.search(line)
        if m:
            frames.append((t, m.group(1), float(m.group(9)), m.group(10), int(m.group(4))))
            continue
        m = GAIT.search(line)
        if m:
            gaits.append((t, m.group(1), m.group(2), line[11:23]))
    if not gaits:
        return
    print("  gait switches: time | npc | shown | anim before | max / mean anim in 1 s | frames > 0.25 m | largest one-frame step"
          " | animator speed/strafe")
    for i, (t, label, shown, clock) in enumerate(gaits):
        end = next((g[0] for g in gaits[i + 1:] if g[1] == label), t + 1.0)
        mine = [f for f in frames if f[1] == label]
        before = [f for f in mine if t - 0.3 <= f[0] < t]
        after = [f for f in mine if t <= f[0] < min(end, t + 1.0)]
        if not after:
            print("    %s | %-20s | %-50s | no FRAME lines" % (clock, label, shown))
            continue
        anims = [f[2] for f in after]
        m2 = INPUT.search(after[0][3])
        seq = before[-1:] + after
        steps = [abs(b[2] - a[2]) for a, b in zip(seq, seq[1:]) if b[4] == a[4] + 1]
        print("    %s | %-20s | %-50s | %5s | %.2f / %.2f | %d of %d | %5s | %s" % (
            clock, label, shown, "%.2f" % before[-1][2] if before else "-", max(anims), sum(anims) / len(anims),
            sum(1 for a in anims if a > 0.25), len(anims), "%.3f" % max(steps) if steps else "-",
            "%s/%s" % m2.groups() if m2 else "-"))
    jumps = [line for line in open(path, encoding="utf-8", errors="replace") if "[AchillesTendon] POSE JUMP" in line]
    print("  POSE JUMP lines (animated hips more than 0.12 m in one frame): %d" % len(jumps))
    for line in jumps[:20]:
        print("    " + line[11:23] + " " + line.split("POSE JUMP | ", 1)[1].rstrip())


def stagger_times(path):
    """From each hit-npc step to the next "expect-npc stagger None" step (none in between: no row)."""
    hit = None
    rows = []
    with open(path, encoding="utf-8", errors="replace") as f:
        for line in f:
            m = STEP.search(line)
            if not m:
                continue
            step = m.group(2)
            if step.startswith("hit-npc "):
                hit = (ts(line), m.group(1), step.split(" ")[1])
            elif step.startswith("expect-npc stagger None") and hit:
                rows.append((hit[1], hit[2], ts(line) - hit[0]))
                hit = None
    if rows:
        print("  stagger lasted (hit-npc step -> stagger None step, log times):")
        for line, part, secs in rows:
            print("    script line %-4s hit %-10s %.3f s" % (line, part, secs))


for p in sys.argv[1:]:
    analyse(p)
    stagger_times(p)
    gait_switches(p)
