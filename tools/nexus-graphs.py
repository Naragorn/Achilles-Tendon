#!/usr/bin/env python3
"""Charts for the Nexus page, 1920x1080 PNG in release/media/.
    tools/nexus-graphs.py fates                   # what a heel cut does, from the default chances
    tools/nexus-graphs.py bleed <Player.log>      # one bleed-out, measured from a Debug Logging log
The fates chart is derived from the defaults (README Mod Menu table); the bleed chart is measured.
"""
import re
import sys
from datetime import datetime
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402

OUT = Path(__file__).resolve().parent.parent / "release" / "media"
BG, FG, DIM, LINE = "#15110d", "#eadfcd", "#b3a48d", "#3a2f24"
BLOOD, SAND, DUSK, ASH = "#c8372d", "#d7b47a", "#8a6f4d", "#6b6259"


def figure():
    fig = plt.figure(figsize=(19.2, 10.8), dpi=100, facecolor=BG)
    plt.rcParams.update({"font.family": "DejaVu Sans", "text.color": FG, "axes.labelcolor": DIM,
                         "xtick.color": DIM, "ytick.color": DIM})
    return fig


def fates(instant=0.25, lie_flat=0.05, clutch=0.5, fight=0.75):
    rest = 1 - instant
    parts = [
        ("Dies on the spot", instant, BLOOD),
        ("Sits, clutching the chest", rest * (1 - lie_flat) * clutch, SAND),
        ("Sits, lying back", rest * (1 - lie_flat) * (1 - clutch), DUSK),
        ("Falls flat, lies still", rest * lie_flat, ASH),
    ]
    fig = figure()
    fig.text(0.06, 0.86, "What one heel cut does", fontsize=54, fontweight="bold")
    fig.text(0.06, 0.79, "Share of enemies cut at the heel, with the default settings", fontsize=26, color=DIM)
    ax = fig.add_axes([0.06, 0.48, 0.88, 0.18])
    ax.set_axis_off()
    left = 0
    for name, share, colour in parts:
        ax.barh(0, share, left=left, color=colour, edgecolor=BG, linewidth=4, height=1)
        if share >= 0.08:
            ax.text(left + share / 2, 0, f"{share * 100:.0f}", ha="center", va="center", fontsize=54,
                    fontweight="bold", color=BG)
        left += share
    ax.set_xlim(0, 1)
    ax.set_ylim(-0.5, 0.5)
    y = 0.36
    for name, share, colour in parts:
        fig.patches.append(matplotlib.patches.Rectangle((0.06, y - 0.012), 0.02, 0.035, color=colour,
                                                        transform=fig.transFigure, figure=fig))
        fig.text(0.095, y, f"{name}", fontsize=28, va="bottom")
        fig.text(0.42, y, f"{share * 100:.0f} %", fontsize=28, va="bottom", color=DIM)
        y -= 0.07
    fig.text(0.62, 0.40, f"{fight * 100:.0f} % of the sitters\nswing at you when you\nget close.",
             fontsize=28, va="top", color=FG, linespacing=1.4)
    fig.text(0.06, 0.05, "Every chance is a slider in the Mod Menu.", fontsize=22, color=DIM)
    path = OUT / "graph-fates.png"
    fig.savefig(path, facecolor=BG)
    print(path)


LINE_RE = re.compile(r"^(\d{4}-\d\d-\d\dT[\d:.]+) .*\[AchillesTendon\] (\w[\w ]*?) \|(.*)$")


def bleed(log):
    """Reads BLEED START, BLEED (health per pulse), SCREAM, GASP and BLED OUT of the first NPC that bled out."""
    events = []
    for line in Path(log).read_text(errors="replace").splitlines():
        m = LINE_RE.match(line)
        if m:
            events.append((datetime.fromisoformat(m.group(1)), m.group(2), m.group(3)))
    start = next(e for e in events if e[1] == "BLEED START")
    npc = start[2].split("|")[0].strip()
    t0 = start[0]
    mine = [(int((t - t0).total_seconds() * 1000) / 1000, kind, rest) for t, kind, rest in events
            if t >= t0 and rest.strip().startswith(npc)]
    return t0, npc, mine


def bleed_chart(log):
    _, npc, mine = bleed(log)
    health, crawl, marks = [], [], {"Cry": [], "Scream": [], "Gasp": [], "Swing": []}
    end = None
    for t, kind, rest in mine:
        if kind == "BLEED":
            h = re.search(r"health=([\d.]+)/([\d.]+)", rest)
            c = re.search(r"crawl=x([\d.]+)", rest)
            health.append((t, 100 * float(h.group(1)) / float(h.group(2))))
            crawl.append((t, 100 * float(c.group(1))))
        elif kind == "SCREAM":
            marks["Scream"].append(t)
        elif kind == "GASP":
            marks["Gasp"].append(t)
        elif kind == "GROUND ATTACK" and "upper body" in rest:
            marks["Swing"].append(t)
        elif kind == "BLED OUT":
            end = t
    marks["Cry"].append(0.0)
    health.append((end, 0.0))
    fig = figure()
    fig.text(0.06, 0.88, "Bleeding out", fontsize=54, fontweight="bold")
    fig.text(0.06, 0.82, f"One crawler from the cut to its death, measured in the game",
             fontsize=24, color=DIM)
    ax = fig.add_axes([0.08, 0.36, 0.86, 0.40], facecolor=BG)
    for side in ("top", "right"):
        ax.spines[side].set_visible(False)
    for side in ("left", "bottom"):
        ax.spines[side].set_color(LINE)
    ax.plot(*zip(*health), color=BLOOD, linewidth=6)
    ax.plot(*zip(*crawl), color=SAND, linewidth=6)
    ax.text(22, 22, "Health", color=BLOOD, fontsize=28)
    ax.text(24, 66, "Crawl speed", color=SAND, fontsize=28)
    ax.set_xlim(-0.8, end + 0.5)
    ax.set_ylim(0, 105)
    ax.set_yticks([0, 50, 100], ["0 %", "50 %", "100 %"], fontsize=20)
    ax.set_xticks(range(0, int(end) + 1, 10), [f"{x} s" for x in range(0, int(end) + 1, 10)], fontsize=20)
    ax.grid(axis="y", color=LINE, linewidth=1)
    rows = fig.add_axes([0.08, 0.10, 0.86, 0.17], facecolor=BG, sharex=ax)
    rows.set_axis_off()
    colours = {"Cry": BLOOD, "Scream": FG, "Gasp": DIM, "Swing": SAND}
    for i, (name, times) in enumerate(marks.items()):
        y = 3 - i
        rows.text(-0.6, y, name, ha="right", va="center", fontsize=22, color=colours[name])
        rows.scatter(times, [y] * len(times), s=260, color=colours[name], marker="|" if name == "Swing" else "o",
                     linewidths=5)
    rows.set_ylim(-0.6, 3.6)
    fig.text(0.08, 0.04, "This run: 40 s bleed-out and a swing every 2 s. Defaults: 45 s and 3 s. Both are sliders.",
             fontsize=20, color=DIM)
    path = OUT / "graph-bleed.png"
    fig.savefig(path, facecolor=BG)
    print(path)
    print(f"{npc}: {len(marks['Swing'])} swings, screams at {marks['Scream']}, gasp at {marks['Gasp']}, end {end}")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    what = sys.argv[1] if len(sys.argv) > 1 else "fates"
    if what == "fates":
        fates()
    elif what == "bleed":
        bleed_chart(sys.argv[2])
    else:
        sys.exit(__doc__)
