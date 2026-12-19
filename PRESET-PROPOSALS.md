# Proposing a stock accessibility preset

YargAccess ships very few built-in presets on purpose. Today there are five. **Original YargAccess** is the settings as the upstream mod
(MichaelJohann1/YargAccess) has them in its latest release merged here (0.1.11), with every setting upstream does not have set to off or neutral. **Default**, **Follow the
Music**, **One Ear** and **Karaoke** are upstream 0.1.11's volume presets, written as presets: Default is every setting as 0.1.11 starts it,
and the others change only the Hit volume, Mono Sound, or the vocal volumes.

Anyone can make their own presets (Copy Preset in the Accessibility Settings panel, or the YargAccess tab in YARG's Settings). A preset
is worth building in when many players would pick it for a clear need. Proposals are welcome, and most should start as an **issue**
rather than a pull request.

## To propose a preset

1. Make it in the mod: choose Global or another preset, press Copy Preset, and set every setting the way the preset should be.
2. Use it for a few songs, in more than one instrument, and with the screen reader you would use.
3. Open an issue with the "Preset proposal" template. Give the preset a name, say who it is for, and list what it changes from
   Original YargAccess and why. Attach the preset file (it is a text file in `UserData\YargAccessPresets`; rename it to end in `.txt`
   if GitHub will not take `.accpreset`).
4. If the preset is accepted, it is added to `PresetStore.Stock()` with every setting written out, so a later change to a default
   does not change it. A pull request that does this is welcome after the issue is agreed.

## What makes a good stock preset

- It has one clear purpose that its name says. "Quiet cues for screen reader users who play by sight" is a purpose; "my settings" is not.
- It lists every setting. A stock preset never depends on what a default happens to be today. (A cue volume left out is at full.)
- It is read-only for players, who copy it to change it.
- It does not need a setting that does not exist yet. A preset for play by sight needs the Visible cues play style, which is not built.

Presets are read by whoever uses them, so the name, and the description in the issue, are what the player has to go on.
