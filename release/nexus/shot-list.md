# Headset shots for the Nexus page

The harness films show the enemies but not your blade: the harness cuts without a real sword swing. For the thumbnail and the start of the video, a few real cuts filmed in the headset are better.

## Before you start

- Record the game's desktop window with OBS: 1920x1080, 60 fps, MP4, game sound on.
- Mod Menu: defaults (reset button), **Debug Logging** on. Then the log shows each cut.
- Arena, daylight. Enemies with one-handed swords read best.
- Keep your head steady while filming. The desktop view follows your head.

## Clips

Save each clip as `release/raw/<name>.mp4`. Several takes are fine (`cut-2.mp4`).

| File | What to show | Used for |
|---|---|---|
| `cut.mp4` | Step behind a fighter and slash the back of the heel. He cries out and drops. Blade and heel both in view. | Thumbnail, start of the video |
| `instant.mp4` | A cut that kills at once (turn Instant Death Chance to 100 % for this one). | Video |
| `crawl.mp4` | A crawler drags himself after you and swings when you step close. Circle around him. | Video |
| `finish.mp4` | Finish a crawler with a stab. | End of the video |
| `menu.mp4` | The Mod Menu page of the mod, scrolled once from top to bottom. | Mod Menu picture |

## After filming

1. `tools/nexus-media.sh sheet release/raw/cut.mp4 1` makes contact sheets with the time on every frame.
2. Put the times into `release/nexus/cuts.tsv`.
3. `tools/nexus-media.sh batch release/nexus/cuts.tsv` writes everything to `release/media/`.
