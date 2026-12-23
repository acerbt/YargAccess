# YargAccess

YargAccess is a screen reader mod for [YARG](https://yarg.in), the free rhythm game. Your screen
reader reads every menu, and you can play songs by ear: each note, pad or key makes its own sound
just before you need to hit it. Five-fret guitar and bass, drums, pro keys and vocals all work.

You don't have to set any of this up by hand. The YARG Access launcher installs YARG, MelonLoader,
the mod and its speech files, keeps them up to date, and downloads songs for you. This read me
covers both. The mod's code is in `acerbt/YargAccess` and the launcher's in
`acerbt/YargAccessLauncher`, Acer's builds of Michael Johann's `MichaelJohann1/YargAccess` and
`MichaelJohann1/YargAccessLauncher`.

## About this fork

This copy of YargAccess is Acer's fork (`acerbt/YargAccess`) of `MichaelJohann1/YargAccess`, the original. Its `acer-build` branch is the fork's build: YargAccess 0.1.10 plus settings for how the cues are presented, a key change editor, and accessibility presets that each profile can use. Michael's repository is the official mod, and this fork is a separate build of it; if you want the official one, use his.

What it adds, listed in full in the changelog:

- Accessibility Presets: a complete set of the mod's sound and speech settings that you choose for each profile, with Copy, Rename and Delete, a built-in Original YargAccess preset, and Use Preset as Global with a backup. Visible Cues, a third Play Style, is for playing by sight and turns off the mod's sounds and speech in the song.
- Look-ahead Multiplier and Drums Look-ahead Multiplier, for a wider look-ahead window.
- A hold's sound stops one look-ahead early, so its end is cued ahead of time like every other note (always on in Play What You Hear).
- Hit Bar Cue, with a lane lead-in for every note.
- A Sound Design page of advanced settings for the waveforms, decay, glide, taps and drums.
- Bar, a Look-ahead choice for songs that change time signature, with Larger Bar Handling.
- Accessibility Modifiers on the difficulty screen, with a per-song Call Length and Tone Key, and the key change editor (advanced) for setting where a song's note sounds change key.
- Three accessibility settings that remove one barrier each from a guitar, bass or keys part: Reduced Note Frequency, No Simultaneous Notes and No Holds.
- Drum Hit Bar Sounds and a Drum Hit Bar Cue (a lane lead-in for drums), with the Expert Plus kick split between the feet.
- Beat Tick Interval, to tick on every count of the time signature, and Cue Loudness Balance, to even out how loud the pitched cues seem.
- Options that 0.1.10 took away, back as settings with 0.1.10's behavior as the default: Note Sound Key (the same key for every song, or the song's own key), Held Note Sound (noise or tone), Beat Ticks, and a Look-ahead in milliseconds or as a note value.

The launcher installs this build by default from version 0.1.11.1. With an older launcher, open the launcher's Settings tab, enter `acerbt/YargAccess` in Mod GitHub repository, choose Save settings, then update the mod on the Game tab. To go back to the official mod, enter `MichaelJohann1/YargAccess` there and update again. The launcher's Documents tab shows this fork's changelog, and Refresh documents fetches the newest copies.

## Using the launcher

1. Download `YargAccessLauncher-<version>.zip` from the launcher's latest release and unzip it
   wherever you like.
2. Run `YargAccessLauncher.exe`. It talks through your screen reader.
3. On the Game tab, choose Install or update YARG and the accessibility mod, then Play YARG.

The launcher has seven tabs. Control+Tab and Control+Shift+Tab move between them, and the launcher
says the name of each tab as you get there.

- Game: choose the Stable or Nightly build of YARG, then install, update or play it. Use Stable.
  The mod is built and tested against Stable, and Nightly changes often, so the mod will most
  likely not work with it. You can also repair the mod (this puts MelonLoader, the mod and the
  speech files back), reinstall YARG, open the game folder or the logs folder, or uninstall.
- News: YARG's news articles.
- DLC: YARG's official setlists and venues. Install, update or delete them here.
- Download songs through Chorus: search or browse Chorus Encore for charts, hear a preview played
  with the mod's note sounds, and download a chart into your songs folder.
- Chart editor: make your own charts by ear, or open charts you downloaded or copied in. See The
  chart editor below.
- Documents: this read me, the changelogs, the contributing guide and the licences.
- Settings: your folders, which YARG install to manage, the language YARG starts in, where the mod
  is downloaded from, and whether download progress is spoken.

Anywhere in the launcher, F1 lists the keys and F2 reads how far a download has got. F3 turns
spoken progress on or off. Escape cancels a download or stops a preview.

The launcher keeps its settings and log in `%APPDATA%\YARG Access` (`config.json` and
`launcher.log`).

YARG has its own updater, and when it replaces the game folder the mod goes with it. Choose Repair
the accessibility mod on the Game tab to get it back.

## Languages

YARG comes in nine languages: English, Spanish (Spain), French, Italian, Japanese, Korean, Polish,
and Portuguese (Brazil and Portugal). It has no language setting of its own; it starts in the
language it is given when it launches. Choose one with YARG language on the launcher's Settings
tab, choose Save settings, then Play YARG.

The mod speaks the same language as YARG: its menus, help, tutorials, practice and messages are
translated into each of the nine. Your screen reader speaks the text, so set its voice to one that
speaks that language.

Some things stay in English or as they are:

- Parts of YARG itself. YARG's own translations leave some screens in English, such as the pause
  menu (Resume, Restart, Save Replay, Back To Library), the profile settings (Lefty Flip, Note
  Speed, Instrument Select and the rest) and the preset names. The mod says those names in English
  too, so what you hear matches the screen. YARG's Korean translation is mostly unfinished, so in
  Korean most menu and setting names are in English.
- A few YARG messages that YARG only writes in English, such as "Device added". The mod speaks
  them in your language, but the screen still shows them in English.
- Songs, artists, anything a chart's author wrote, and the names of your devices, microphones and
  controls.
- Controller buttons (A, B, X, Y, LB, RB, LT, RT, View, Start), letter keys and F keys.
- Numbers with a decimal point are said with a dot, for example 0.15 seconds.

Grammar has limits too: a name or number dropped into a sentence can't change its ending to fit,
so a few lines are worded a little stiffly, and in Polish some counts are read as "label: number".

YARG also starts in a language from the command line, for example `YARG.exe -lang fr-FR`, and the
mod follows that too.

These translations were made and checked with AI.

## Get some songs first

YARG doesn't come with any songs. Until you download at least one setlist there is nothing to
play, and the menus are silent too, because the menu music comes from your own songs.

The launcher can get them for you. The DLC tab has YARG's official setlists, and the Download
songs through Chorus tab finds single charts made by the community. If YARG was open while you
downloaded, choose Scan Songs on the Songs tab of YARG's Settings, or restart the game.

Songs you already have go in a song folder you add in YARG's
Settings. The Getting Started tutorial in the game explains adding, scanning and removing
folders, and how that differs from what the launcher does.

## The chart editor

The launcher's Chart editor tab lets you chart songs without seeing a highway. Every note is
spoken and played with the mod's own sounds.

- Existing charts lists the charts you downloaded through Chorus or copied into your song folders,
  including `.chart` songs and Rock Band songs, packed or extracted. A Rock Band song whose audio is
  encrypted opens without audio. YARG's official setlists and other DLC can't be opened. Open a song
  to move through it and listen, or copy it into a project to change it.
- Projects holds the songs you're charting. Each one is a single `.sng` file in the
  `Chart Projects` folder next to the launcher. Saving copies it into the Chorus song folder
  for YARG, replacing the copy from the last save. If another chart with the same name is
  already in that folder, saving asks whether to replace it.
- You can chart guitar, bass, rhythm, keys, drums, pro keys, vocals and harmonies. You can also
  tap the tempo, play along with your chart in play mode with the mod's Play Styles, and make the
  easier difficulties from Expert. If hits in play mode land late, Calibrate timing in the
  editor settings (F3) measures your delay and takes it off.
- Import score turns a MIDI or MusicXML file into a project, with audio made from the score:
  either instrument sounds downloaded once (215 MB) or built-in sounds (piano, choir, guitars,
  basses and drums) that need no download.
  In the editor, Control+O imports a score into the open chart. If the song already has audio,
  you choose between keeping it, to line the chart up with it, and using the score's sounds.
- Control+K, or Song details (Alt+Enter), adds one or two bars of count-in or removes it, and
  Control+Shift+Delete deletes a stem. Undo takes both back. Your audio files are never changed:
  only the copy saved for YARG has the count-in put in and the deleted stems left out.
- Keyboards, guitars, drum kits, gamepads and MIDI keyboards and drum kits all work.

**Read the help first.** The Chart editor help button on the Chart editor tab (Alt+H) explains
how to start a song, which names your audio files need, how to save and get the song into YARG,
and lists every key. In the editor itself, F1 lists the keys for the part you're on.

The same tab has buttons for the Chorus Encore application guide and the Chorus Encore Discord,
for sharing a finished chart. Read the guide before you submit a song. Chorus is run by its own
team, so ask them on their Discord about problems with submitting.

## The tutorials in the game

Once you're in YARG, the mod can teach you the rest. The first time the main menu comes up, it
asks whether you want the tutorials. You can open them later from Tutorials on the main menu,
just below Practice.

Getting Started comes first: how the mod works, getting songs, profiles, how these games work,
the play styles, setting your timing with YARG's calibrator, and the song library. Then a
Settings tutorial covers the mod's own tab in YARG's Settings, and the rest cover each
instrument, difficulties, scoring, star power, replays and practice mode. Each instrument
tutorial ends with a practice: you hear every kind of note, then play it back yourself. When
more than one device could be played on, such as the computer keyboard and a controller, it asks
which one to use. The same list has a Sound Glossary, where you can hear every sound the mod
makes, and Practice The Buttons. In any menu, F1 tells you the keys.

## Getting help

This is a fork with changes of its own, so please don't ask about it on the official mod's Discord server.

If something doesn't work, or you're stuck, email jacerbt@gmail.com. If it is a bug or a suggestion, open an
issue on this repository: https://github.com/acerbt/YargAccess/issues

You must attach the mod's log to your email or issue. Without it, it is very difficult to help you.

### Where the logs are

Choose Open the logs folder on the launcher's Game tab. It opens the `MelonLoader` folder inside
the game folder, which holds:

- `Latest.log`: the log of the last time you played, or of the game that is running now. It is
  replaced every time YARG starts.
- A `Logs` folder with a copy of every earlier log. Each file is named after the date and time
  the game started, year first: `26-11-16_15-57-52.log` is from 16 November 2026 at 15:57.

### Sending the log

1. Close YARG, so the log is complete.
2. Choose Open the logs folder on the launcher's Game tab.
3. If you haven't started YARG since the problem, send `Latest.log`. If you have, open the `Logs`
   folder and send the file whose date and time match the game where it happened.
4. Attach the file to your email, or to your issue on GitHub, and say what you were doing and what went wrong.

## Contributing

To build the mod or the launcher yourself, or to send a change, read `CONTRIBUTING.md` (on the
launcher's Documents tab, Contributing).

## Licence

The mod and the launcher are free software under the GNU General Public License version 3 or later.
An extra permission lets them run alongside YARG, Unity, BASS, MelonLoader and the speech
libraries. The licence text is in `LICENSE` in each repository. The extra permission and the
licences of the parts they use are in `THIRD-PARTY-LICENSES.md`. YARG itself is a separate project
by YARC, with its own licence.

Copyright (C) 2026 Michael Johann

## Made with AI

Claude, Anthropic's AI model, wrote these with Claude Code:

- All the source code of the mod and the launcher, and their build scripts.
- Everything the mod says and shows: the tutorials, the help, the descriptions and the messages.
- `README.md`, `CONTRIBUTING.md` and `CHANGELOG.md` in both repositories.
- `THIRD-PARTY-LICENSES.md` in both repositories. The extra permission in it follows the Free
  Software Foundation's standard wording for a GPL section 7 exception.

`LICENSE` is the GNU General Public License as published by the Free Software Foundation, unchanged;
it was not written by AI.

Michael Johann directs the work on the official mod, plays and tests every change there by ear with a
screen reader, and decides what ships. Acer (acerbt) directs the work on this fork and plays and tests its
changes by ear with a screen reader. There will be the odd mistake, so please report any you find in this
fork by email to jacerbt@gmail.com or as an issue on this repository.
