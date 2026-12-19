# Accessibility presets: design notes (draft)

Status: findings and a proposal, no behavior changed. Branch `preset-registry`.

## What a preset is

A preset is a complete snapshot of every per-player accessibility setting. It is made by copying the current Global
settings or another preset. Stock presets are read-only; custom ones are files. Global is not a file: it is the live
YargAccess settings, behind the same interface.

Gameplay code reads settings from a preset it is given. It never asks which player it is for. A player's profile is
mapped to a preset once, when the song or the player's session starts: the profile's bound preset, or Global.

A preset that lacks a key (it was saved by an older version) takes that setting's own default, never Global's value.

Where a player's cues play is not in the preset. It is a per-session routing choice: main output, off, and later a
device. Turning cues off hands the guitar to a sighted player without touching the preset.

## What the code looks like today (checked on acer-build)

- 83 public members on `ModSettings`, read 150 times from other files: Gameplay 86, Core 32, Audio 20, Menus 8,
  Patches 4. Reading settings through a preset is a small change.
- The cue layers are static classes with static state: `HighwaySound`, `ProKeysSound`, `DrumSound`, `VocalSound`,
  `BeatTicks`, `CueLead`, `CueBank`, `CuePlayer`. `HighwaySound` holds one engine (`_engine ?? _keysEngine`) and
  static lists of events, holds and releases. They serve one player. For several players each needs to become an
  instance with its own state, built from the player's preset. This is the large part of the work, not the settings.
- `CuePlayer` calls ManagedBass directly: `Bass.SampleLoad`, `SampleGetChannel`, `ChannelPlay`, on
  `Bass.CurrentDevice`. A BASS sample belongs to the device that was current when it was loaded, so a second device
  needs its own copy of every cue sample, and its own channels.
- `CueBank` renders the sounds from the Sound Design settings and the key (`Rebuild`, `SetKey`). It will be built per
  preset, and per device.

## Which settings go in a preset

Preset (the player hears or plays differently):
PlayStyle, CallLength, DuckMusic, DuckAmount, LookAhead, LookAheadCount, DrumLookAhead, DrumLookAheadCount,
LargerBars, NoHolds, NoSimultaneous, ReducedFrequency, NoteSounds, CueRepeats, CueKey, HoldSound, LoudnessBalance,
BeatTicks, BeatInterval, Beat Tick Sound (profile name), MonoCues, CueVolume, HitBarCue, DrumHitBar, DrumHitBarCue,
all LeadIn and DrumLeadIn settings, LeadInClick, DefaultWave and each per-instrument waveform, NoteDecay, Glide
distance and time, TapGap, PreemptiveTaps, DrumDecay, CymbalShimmer, PitchGuide, PitchFeedback.

Decided: the in-song speech method is one global setting, Screen reader (the default, as now) or SAPI multi-out, and
is not in a preset. InSongSpeech, TimeSignatureSpeech and the other spoken announcement settings are in every preset,
but a player's own values apply only in SAPI multi-out mode. In Screen reader mode everyone uses Global's values, since
there is one screen reader and it is not multi-output. The preset's speech rows stay listed and are disabled with the
reason in their name, "only with SAPI multi-out speech", as the mod does for other settings that do nothing.

To decide: SongModifiers (per profile in practice, and it changes the chart).

Not in a preset (machine-wide, menus, or data): ReadDescriptions, ReadPosition, ReadRoles, AnnounceMusic,
AnnounceSections, BumpersSwitchTabs, SoundPreview, GlossaryPage, TutorialsOffered, MainKeys, ListenRepeatBest.

## Speech modes and voice settings

There are two speech modes, menu speech and in-song speech. Each has its own method, a global setting: Screen reader
(the default, as now) or SAPI. In-song SAPI is the multi-out mode below; menu SAPI means the mod speaks its menus
itself, with a small render delay for each phrase because menu text is made at the moment it is spoken.

Menu speech is global: its method and its voice set (voice, rate, pitch and volume) are global settings, because the
menus have one navigator. A menu never uses a player's voice. Each preset holds the in-song voice set, and a preset
setting, "use the menu voice for in-song speech", makes that player's in-song announcements use the global menu voice
set, played on their device. It is available only while menu speech is on SAPI, since otherwise there is no menu voice to
use; the row is disabled with the reason in its name, "only with SAPI menu speech". It matters only while in-song speech
is on SAPI too. When it is on, the preset's own in-song voice rows are disabled with the reason in their name. A saved
voice that is no longer installed falls back to the system default voice.

Pitch: SAPI has no pitch property on the voice itself; it goes through the speech markup, which engines honor to
different degrees. Since phrases are rendered to memory, pitch could instead be shifted in the audio afterward, the same
for every voice. Both are to be tried with the installed voices.

Decided: the voice settings are edited in the game's settings pages.

## Settings menu layout

Today the YargAccess tab is one flat list of about 35 rows, and five of them open a page of their own (the four volume
pages, Sound Design, and the Sound Glossary). That is one level.

The mod already has its own settings list, `SettingsPanel` (F3, and Start on a controller). It is mod-drawn, with its own
list of row keys, its own movement and its own Back (one `_page`, no stack), so it does not depend on YARG's Settings menu
and is not limited to YARG's one level of tabs. Headings to move between were considered and dropped: in the
music library Left and Right jump between headings because nothing else there uses them, but in the panel they change
values. Instead the groups are nested submenus: Enter (or the
confirm button) opens a group, Back leaves it, a stack remembers the row at each level so Back lands where you were, and
Left and Right only change values. The groups come from the registry, and a group can hold its own submenus. If a group ever gets long, jumping through it would use LB and RB, or Page Up and Page Down, never Left and Right.

The YargAccess tab in YARG's Settings is to have the same groups and the same layout (Acer, 2026-12-16), so the two stay
equivalent. The tab already has the means for one level: each of the mod's pages is a hidden `MetadataTab` added to
`SettingsManager.AllSettingsTabs`, and a row on the main tab opens it (`SelectTabByName`). A group is a page in that sense, and a
group inside a group is a page opened from a page. What has to be checked in the game is Back from a page two levels deep
(a stack of tabs, as the panel has a stack of rows) and whether YARG's tab-switching keys step through hidden pages. Both
front ends are generated from the same registry groups, so a row cannot appear in one and not the other, and the startup check
compares them.

Decided (Acer, 2026-12-16): the top of the list copies YARG's own preset tab, whose layout is a preset dropdown, then a row
of actions (Rename, Copy, Delete, Import, Export), then, for presets that hold settings for several game modes, a sub-section
dropdown that changes which settings are listed below it. Ours is: preset dropdown, actions, then a Category dropdown, then
that category's rows.
The preset dropdown lists, in this order: Global (the live settings, editable), the built-in presets (read-only, for example
Plain), then the custom presets. Choosing an entry chooses which preset the rows below read and change; binding a preset to a
profile is a separate action.

Copy works on every entry, Global and the built-in presets included. A copy of Global is a snapshot of the live settings at that
moment, with every preset key written. The copy is named "Copy of <source name>", as YARG names a copied engine preset (its
code uses that text, and copying a copy gives "Copy of Copy of ..."), becomes the chosen entry, and a name already taken gets a
number added, because a custom preset is a file named after it. The Category dropdown replaces the nested group rows tried first (those worked, and the stack stays for
pages such as the volume pages). Left and Right on it, or Page Up and Page Down or the bumpers from any row, change category.

Built so far (panel only): `SettingsGroups.Categories` makes the categories from the registry table and the rows ModSettings
registered: Gameplay, Cue sounds, Hit bars and lead-ins, Beat ticks, Speech, Vocals, Help, Menus and announcements (Output
when it has rows). A category with no shown rows is not listed. The panel's top list is the Category row and then its category's
rows. The preset dropdown and the actions row, and the YargAccess tab's matching Category dropdown, are not built yet. In the
tab it is a `MetadataTab` subclass that draws the dropdown and then builds the chosen category's page, refreshing with
`SettingsMenu.Instance.Refresh()` as YARG's PresetActions does.

Built (YargAccess tab): `AccessTab`, a `MetadataTab` subclass, still holds every row for the settings search, and builds on screen only
the Category dropdown and the chosen category's rows. The dropdown is a setting the tab resolves by name (`YargAccessCategory`), made
again at each build because the categories listed depend on show-advanced; changing it refreshes the tab. The panel and the tab share
one choice (`SettingsGroups.CurrentId`). If building the chosen category throws, the tab falls back to listing every row.

Layout, as in games with many accessibility settings: preset management first, then the settings in groups.
Preset management at the top shows which preset is being edited and offers switching, making one from the current
settings or from another preset, renaming, deleting, and binding a preset to a profile. Below it the groups: Playing
(play style, call length, look-ahead, larger bars, and the chart-changing options); Cue sounds (key, held notes, loudness
balance, mono, repeats, with Volumes, Sound Design, Hit Bars and Lead-ins, and Beat Ticks inside); Speech (the two
methods, their voices, and the reading and announcement options); Vocals; Output (each player's cue destination and
device); Help (Sound Glossary, tutorials, What's New).

Fixed on this branch: the F3 panel opened from anywhere, but a controller could not move in it. `InputDriver` returns at
`SettingsPanel.Tick()` while the panel is open, and the gamepad polling comes after that line, so no controller input
reached it. `SoundGlossaryPage` is not a pattern for this: it reuses YARG's own Settings rows and only pushes a
`NavigationScheme` for them. The panel is mod-drawn like the F1 help list, which reads gamepads and guitars itself, so the
panel now does the same (Up and Down, Left and Right to change a value, the confirm button, B or Red to go back, Start or
View to close). No `NavigationScheme` is needed, so it cannot clash with YARG's own menu input.

Advanced rows: YARG's own tab hides the rows marked advanced until its show-advanced flag is on, toggled with fret 4 (Blue).
The panel follows that same flag (`SettingsManager.Settings.ShowAdvancedSettings`), set the way YARG's SettingsMenu sets it
and saved with `SettingsManager.SaveSettings()`, so the two always agree. Fret 4 (the 4 key, X on an Xbox-style pad, the blue
fret on a guitar) toggles it and the panel says the label YARG gives that button ("Show Advanced" or "Hide Advanced", from the
game's own language files).

Entry points, decided (Acer, 2026-12-16): F3 and Start open the mod's panel everywhere, in the menus and in a song's pause
menu. A first version of F3 opened YARG's own Settings on the YargAccess tab; it left the song library's preview looping while
the main menu music player cued another song, and release 0.1.10 replaced it with the panel. The panel never leaves the screen,
so it cannot cause that. The YargAccess tab in YARG's Settings is the second front end, with the same groups (hidden pages).

In a song's pause menu Start pauses and resumes the song, so Start does not open the panel there. Instead the pause menus that
have YARG's Settings row (quick play, practice, replay, setlist) get an "Accessibility settings" row under it, copied from that
row the way the Tutorials row is copied on the main menu, for controller and instrument players. The menu after failing a song
has no Settings row and gets none. While the panel is open it switches YARG's own menu input off (`Navigator.DisableMenuInputs`),
and gives it back two frames after closing, so Back does not also resume the song and Select does not press the pause row again.

Opening from a controller: the mod does not use Start in menus today (only to pause in gameplay when YARG has no Start
bind on that device), though YARG does in some screens (the replay menu's help says "B or Start"). `InputDriver` already
polls gamepads and other devices directly, and `ContextHelp.HasSchemeAction` says whether the current screen's scheme uses
an action. So Start opens the panel on screens whose scheme does not use it, for gamepads and guitars (built, `SettingsPanel.PollStart`);
F3 stays for the keyboard. In a song's pause menu Start probably resumes, so the panel is opened from a row there instead. To be tried on
the real controllers.

Because a preset is a complete snapshot, the same grouped list edits a preset: it is generated from the settings registry
and pointed at a preset's values instead of the live Global ones, and says which preset is being edited.

## One model, two entry points

The accessibility UI must be the same whether it is opened from anywhere (F3, Start, a pause menu row) or reached through
YARG's Settings. So it is built from one settings registry, not two lists: each setting is declared once, with its
group, whether it is in a preset, its default, and its rule for being disabled and why. The panel and the YargAccess tab
both read it, so a new setting appears in both. Preset management is an interactive flow and lives in the panel; the
tab's first row, "Accessibility presets", opens that same panel, as `SoundGlossaryPage` already pushes a
`NavigationScheme` from inside the Settings menu. A startup check logs a warning for any registered setting a front end
does not show.

## Each player's play style and cue output

Play Style (today a global setting: Listen and Repeat or Play What You Hear; with several players only player one's part
is cut) becomes a per-player choice, and gains Visible cues: no cue layers, no speech and no beat ticks for that player.
The preset holds the default. In each player's difficulty menu (the extras zone `DifficultySelectExtras` already adds)
a Play style row offers "Profile default" (what the preset says) first, then the explicit values. A Cue output row sits
beside it and appears only when the chosen style makes sound: the free devices plus Main output, under the claim rules
below. Visible cues hides it. A device the profile used last is offered as a suggestion if it is still there and free.

Decided (Acer, 2026-12-16): Visible cues is a switch that turns off everything that presents the song by audio or speech for that
player: the cue layers, hit bar and lead-ins, beat ticks, pitch guide and feedback, and in-song speech (time signature, star power and
the rest). The chart-changing settings of their preset (No Holds, No Simultaneous Notes, Reduced Note Frequency) still apply, since a
sighted player may need them too. It is also the plain chart option; there is no fourth value. Players two and beyond already get no
accessibility feedback today; Visible cues makes that a choice per player. `AccessSettings` should therefore answer "audio presentation
on?" in one place (`!VisibleCues`), so every sound and speech path checks that and not each setting. A player with no bound preset uses
Global's values, so a built-in preset for play by sight (a quiet master volume, speech off, Visible cues) can be bound to a profile
for handing the guitar to a sighted player; it waits for the play style to exist.

A device belongs to one player at a time. Choosing Main output claims whichever device is the default at that moment, so
Main output and that device are one claim: once either is taken, neither is offered to later players. Visible cues only
claims nothing, and any number of players can use it. A claim is released when its player leaves or switches to
visible cues only. A player on Main output stays on the device it resolved to if the default changes during the
session, so two players never land on one device. If a claimed device disappears mid-song, the game pauses, as it
does when an input device such as a guitar disconnects (YARG's own mechanism is to be checked and reused), and says
whose device it was. To resume, that player's device comes back, or they pick another unclaimed device, or they switch
to visible cues only. They are never moved to another player's device, and nobody else's cues change.

## In-song speech: shared or per player

Only the timed announcements of the song itself move to the pre-rendered speech mode. Each one is tagged with a scope:

- Shared, heard on every active player's device: time signature changes, section announcements, song info.
- Per player, heard only on that player's device: star power on and off, pitch feedback.

A timed announcement can be rendered ahead because its text is known from the chart (time signatures, section names)
or comes from a small fixed set (star power). Each phrase is rendered once per voice and rate, cached, and cued at its
time through the player's output. Feedback from controls, such as the practice and replay keys (speed, A and B
positions, pause, seek), is a user command with text made at that moment, so it stays on the screen reader.

Current in-song speech, from `Speech.Say` and `Captions.Say` in Gameplay and Patches: StarPowerSpeech (per player),
TimeSignatureSpeech (shared), PracticeAssist sections (shared) and its controls (screen reader), ReplayControls
(screen reader), SongInfoPatch, NotificationPatch and ToastPatch (shared or screen reader).

## Order of work

1. Multi-device spike: a diagnostic that opens a second BASS device, loads a cue sample there, plays it, and
   reports the latency. This decides how far steps 4 and 5 can go. Needs Acer's machine.
2. Preset interface and a settings registry (key, type, range, default, in a preset or not). Global implements it over
   the live settings. No behavior change.
3. Preset files and bindings: stock, custom, bound per profile, with a slot for Global.
4. Cue layers as instances built from a preset. Single device first, so it can be tested with one player.
5. Routing: per player, main output, off or a device. Each player's device gets the song, the game audio and
   that player's cues, with the player's settings.
6. Later, an optional in-song speech mode that does not use the screen reader. SAPI5 voices render each phrase to
   memory and it is played through BASS on the player's device, so speech follows the same routing as the cues and
   can be per player. It would also stop a keyboard part silencing the screen reader's speech (NVDA cancels its own
   speech on a key press), so sleep mode would not be needed in a song. Not checked against NVDA yet.
7. Launcher: edit presets with the same profile manager as the beat tick editor.

## Open questions

- Per-device latency offset and drift when the same song plays on several devices.
- Whether YARG's stem mixer can feed a second device, or the mod has to make its own streams.
- How a preset is chosen in the profile menus (the profile navigators are the likely place).

## Files (decided with Acer, 2026-12-16)

The mod's other data follows one habit: everything is in `UserData\`, named `YargAccess` and a PascalCase word, a single file straight
in `UserData` (`YargAccessKeys.txt`), a family of files in a `YargAccess<Things>` folder (`YargAccessBeatTicks\<name>.txt`), and the
files are plain text, a word and the rest of the line, with `#` comment lines at the top, so they can be read and edited by hand and
the launcher can parse them. The preset files follow it.

Custom presets: `UserData\YargAccessPresets\<name>.txt`, one each, named after the preset:

    # comments start with #
    format 1
    name Copy of Global
    DuckMusic false
    CallLength 2

`format` and `name` are the file's own; any other word is a setting's id and the rest of the line is its value, as text ("true",
"false", a number in invariant culture, or a dropdown choice's id). A setting not listed takes its own default, never Global's. The
file name is the preset's id; a name already taken gets a number added. Stock presets are made in code (id `stock:plain`) and are
read-only; Global is not a file. An exported preset has the same text under the extension `.accpreset`, so a file meant for sharing
is not taken for one the game reads from its own folder (a preset is exported and imported with `PresetStore.Export` and `Import`).

Which preset each profile uses is `UserData\YargAccessProfiles.txt`, straight in `UserData` like `YargAccessKeys.txt`:

    # comments start with #
    format 1
    profile <profile guid> <profile name>
    preset <preset id>

A profile is found by its id (YARG's profile `Id`); its name is only to read the file by. The preset is `Global`, a stock id or a custom
file name. A profile not in the file uses Global, so every profile that exists before the file does keeps working as it did, and a preset
that no longer exists reads as Global. Renaming or deleting a preset updates the bindings that name it.

## The editor and the settings reader (built, 2026-12-16)

**Rows.** Above the Category row, in the panel and the YargAccess tab alike: Preset (Global, built-in presets, then yours), Copy Preset,
Delete Preset (press twice), Use Preset as Global (press twice) and, once a backup exists, Restore Global Backup (press twice). A Profiles
category holds Profile (which profile) and Accessibility Preset (the preset it plays with). The Preset dropdown only chooses what the rows
below edit; it does not bind anything. Rename, Import and Export are not built yet: they need a text entry and a file chooser the panel
does not have (PresetStore already has Rename, Export and Import).

**Stock presets.** Original YargAccess (`stock:original`) is the upstream mod's settings as its latest merged release has them (updated with each upstream merge), plus Follow the Music, One Ear and Karaoke from 0.1.11, each Original with a few changes (there is no separate Default preset: Original is it). Original is with every setting upstream lacks set to
off or neutral (classic sweep as the hit bar, no lane lead-ins, no drum hit bar, no beat ticks). All settings are written out. New ones
are proposed as issues (PRESET-PROPOSALS.md). The Visible Cues play style now exists (built 2026-12-16), so a play-by-sight preset can be proposed.

**Use as Global.** Writes the current Global to `UserData\YargAccessGlobalBackup.txt` (the text of a preset), then sets each setting to the
preset's value (its own default where the preset lacks it), through the settings' change handlers with saving and previews held back, and
saves once. Restore Global Backup swaps: the Global you have becomes the backup, so doing it again undoes it. If the backup cannot be
written, nothing changes.

**Editing.** Global shows the live settings. A preset shows a shadow of each setting (`PresetView`): the same kind and choices, holding the
preset's value, writing to its file when changed. The live settings are never touched while editing a preset. A built-in preset refuses a
change and says to copy it. A row's "disabled" reason (it looks at Global) is not shown while a preset is edited.

**Reading settings (`AccessSettings`).** Code that plays or speaks does not read the live settings. It reads an `AccessSettings`: an
immutable snapshot with typed members (`PlayStyle`, `LookAhead(drums)`, `Volume(cue)`, `WaveFor(group)` and so on).
`AccessSettings.Global` reads the live settings; `ForId(presetId)` and `For(YargProfile)` read a preset (a profile's binding is looked up
in `ProfilePresets`); a setting a preset lacks takes its own default (`PresetDefaults`), never Global's. `Current` is player one's in a
song and Global elsewhere; `ForPlayerOne()` is player one's from the profile list, which works in menus. Chart-time code (the Listen and
Repeat cut, barrier removal) is given the profile being made ready and reads `For(profile)`. Nothing is swapped into the live settings, so
there is nothing to restore, and editing Global during a song cannot disturb the song.

`AccessSettings.Tick` (from `InputDriver`) notices when `Current` changes, logs it ("AccessSettings: <id> in effect (was <id>), N settings
differ") and runs `ModSettings.ApplyEffects` for the settings that differ (cue volumes, key mode, sound rebuilds, lead-in caches).
`Invalidate` is called whenever a preset or a binding is saved or deleted. Multi-player and multi-output come next by giving each player or
cue layer its own `AccessSettings.For(profile)`; the 130 reads already take one.

**Visible Cues (built).** `AccessSettings.VisibleCues` / `AudioOn`. `NoteSoundsOn` (used by every note, hit and miss sound path) is false for it; the sound ticks in `InputDriver` are skipped and the note sounds silenced; beat ticks, lead-ins, hit bar, pitch guide and feedback, in-song speech and time signature speech read as off. Chart changes still apply. Per-player cue destination is not built.

**Not yet:** Beat Tick Sound in the registry (`beat-tick-sound` is not merged), Note Sounds (Global only, no
row), previews of a preset's sounds while editing it (they play with the live values), profiles other than player one reading their own
preset (needs the cue layers).

Built: `AccPreset`, `PresetStore`, `ProfilePresets`, `PresetDefaults`, `AccessSettings`, `PresetView` in `src/Presets`, and start-up
self-tests in the log ("PresetStore: self-test ok", "PresetDefaults: N settings checked, 0 problems").

## Instancing the cue handlers (plan, 2026-12-16)

**Why.** Local multiplayer with a cue layer and speech voice per player, each possibly on its own output device, needs the sound and speech
code to be objects that belong to one player. Today it is static: `HighwaySound`, `DrumSound`, `ProKeysSound`, `VocalSound`,
`BeatTicks`, `TimeSignatureSpeech`, `StarPowerSpeech` hold one song's state in static fields (about 80 between them), `CueBank` holds the
samples, the key and the scale (`Mirror` and `MasterVolume` too), and `SoundOwner.Skip` keeps everyone but player one out. Reads of
settings already go through `AccessSettings`, so the settings side is done.

**Shape.**
- `CueDevice`: one BASS output. The main one is the device YARG opened (the mod never calls `Bass.Init` for it). Any other is opened by the
  mod with `Bass.Init(id)` and freed when no layer uses it. `Bass.CurrentDevice` belongs to the calling thread, so every call that loads or
  plays brackets `device.Use()`. Samples and the channels made from them live on the device that loaded them, so a sample set cannot move.
- Sound data and device handles are split (Acer, 2026-12-16). `SoundSet`: the WAV bytes of every sound, made once by `Synth` for one
  sound design, with no device involved. The sound design is the part of `AccessSettings` that changes the samples (waves, note decay,
  glide, shimmer, loudness balance, mono, key mode, lead-in shapes); layers with the same design share one `SoundSet`. `DeviceSamples`:
  one table per `CueDevice`, from sound id to BASS handle, filled the first time that device plays the sound by `SampleLoad` of the
  set's bytes with that device current. A second device costs a fast load of bytes already in memory, not a second synthesis, and only
  the sounds its layers use. A change to the sound design makes a new `SoundSet` once; the handles of the old one are freed on every
  device and reloaded on demand. `CueBank` (today one static class doing both) becomes these two plus the play functions on the layer.
- Sharing is the default and explicit copies are an option (Acer, 2026-12-16). A machine setting, Sound Memory (Machine group, not in
  presets, since it is about the computer and not the player): "Share sounds" (default) or "Separate sounds for each player", for
  machines with the memory to spare. It changes only the key a `SoundSet` is found by: the sound design alone when sharing, the design plus
  the layer when separate, so one code path serves both. Separate sets rebuild independently, so one player's change never frees another's
  handles, and nothing is shared between layers. A later "Preload every sound" choice could load a set's handles on a device at song start
  instead of on first use, for the lowest first-play delay; it belongs under the same setting if first-play delay turns out to matter.
- `CueLayer`: one player's cues. It holds that player's `AccessSettings` (`For(profile)`), a bank, and one instance of each handler it needs
  for the player's instrument: the five-fret, drum, pro keys or vocal handler, beat ticks and the speech helpers. The handlers' static fields
  become instance fields; their engine event handlers (`OnHit`, `OnMiss`, ...) subscribe per layer.
- Speech keeps one entry point (Acer, 2026-12-16). The rule that all speech goes through the one speech handler stays as this fork's own
  design rule (it is where ordering, interruption, de-duplication, logging, Loc keys and the in-song speech levels live), not as a
  condition of an upstream pull request, which is not planned. `Speech.Say` and `Captions.SayIn` gain a target: a player or the screen
  reader. A SAPI voice is a backend behind that entry, owned by a player's `CueLayer` and bound to that player's device; the screen reader is
  the default backend. Menu and navigation speech stays on the screen reader. The first version keeps all speech on the screen reader.
- Not per layer: `SongKey` (one song), `ListenRepeat`'s chart cut (already per profile), `GuidedPractice` and the menus (player one or Global).

**Order.** Each step keeps one-player behaviour identical, builds on its own, and is tested by playing a song as before.
1. Branch `cue-layers` from `preset-registry`. Add `CueLayer` holding player one's handlers, with the static classes kept as thin
   forwarders (`HighwaySound.Tick()` calls the layer) so callers do not move yet.
2. Convert the small handlers: `StarPowerSpeech`, `TimeSignatureSpeech`, `BeatTicks`. Then `VocalSound`, `ProKeysSound`, `HighwaySound`,
   `DrumSound`, smallest first.
3. `CueBank` to an instance; the 69 `CueBank.Play` calls take the layer's bank.
4. Create a layer for every human player (not just player one) when the song starts; `SoundOwner.Skip` goes away. All layers on Main
   output first: this proves two layers mix and keep separate state, and gives players their own preset and pan.
5. `CueDevice` and a second device: a spike on Acer's machine (open a second BASS device, load a bank on it, play a cue on each), then the
   per-player Cue output row, the claim rules and pause on device loss as designed above.

**Risks.** Event subscription per layer must be undone per layer (the handlers' `Detach`). Two layers must not share a hold's channel or
a last-cue time. Memory is the bytes once plus BASS's copy on each device that plays them (measure it). BASS calls from the game's audio
thread versus Unity's main thread need the per-thread device bracket. `AccessSettings.Current` ("player one in a song") stays for the
menus and for code that has no layer.

## Speech backends and Prism (decided 2026-12-16)

The speech layer (`Speech`) is rebuilt around Prism (ethindp/prism, MPL-2.0) in place of UniversalSpeech, and the mod wraps the library
itself: the .NET binding (Prismatoid) lists net8.0 and net10.0, not net472, so `PrismNative` P/Invokes the native DLL as `Speech` does
UniversalSpeech now. A backend is chosen by id (Sapi, NVDA, ...) or "best available". `Speech` keeps its public surface (`Say`,
`Stop`, `Busy`, `History`) and gains a backend interface: `ISpeechBackend` with a Prism implementation (and the UniversalSpeech one while
the wrapper is built). New machine setting, Menu Text Output: Automatic (best available, as now) or SAPI. In-song per-player speech is a
separate backend: SAPI rendered to bytes, played through BASS on the player's device (see the cue layers), behind the same `Speech`
entry. Open: the Prism C header and Windows DLL (the repo shows no release; the header is under `include/`), whether any backend can render
to audio or choose a device (the wiki does not say), and the exact bundling terms of MPL-2.0 with the mod.

## Output devices and claims (decided 2026-12-17)

- Every player who plays in an audio cue mode (not Visible Cues) chooses an output device for the song. Player one is not special and
  neither is the device YARG plays on: it is one choice among the others.
- A device a player has chosen becomes unavailable to the other players once that player presses Ready, and is free again when the song
  ends or the player leaves or un-readies. A claimed device is not in another player's list.
- The choice is not part of a preset (a preset is a snapshot of settings that can be copied between computers, a device is hardware on one
  computer). It belongs with the player's profile or a small machine table, to be decided; it may remember the last choice as the default.
- A device that disappears mid-song pauses the song (as designed above).
- The layer's device is therefore set per song when a layer is made, not fixed in advance, and "main output" is just the device YARG
  opened (the mod never calls `Bass.Init` for it).

Open, to ask before building:
- With only one device and two players in audio cue modes: the second cannot claim one. Should they be refused, or share it?
- The song's own audio plays on YARG's device. Should a player on another device hear only their cues there, or the song too?
- Where in YARG's screens the Cue Output row goes, so that it comes before Ready (Profile Settings, or the difficulty select).


### Who gets a layer and a device row (decided 2026-12-17, later)

- A player on a Visible Cues mode has no cue layer and no device: for audio, the mod does not exist for them. Anyone who cannot get a
  device, or does not need one, plays on Visible Cues.
- A device can be held by one player only. Only players in an audio cue mode can claim one, so with one player there is exactly one
  active layer, and it plays on the default output.
- The Cue Output row appears in a player's difficulty select only when more than one profile is connected. With one profile there is
  nothing to choose.
- Every player's difficulty select also gets a row that overrides the play mode for that player for this run only (audio cues or
  visible cues). A sighted family member can then play on a blind player's profile without changing the Visible Cues setting of the
  preset that profile uses. The override is not saved to the profile or the preset.
- This answers the open question about a free device: a second audio-cue player with no free device is not refused a layer, they are
  told to switch to Visible Cues for the run (the override row), since devices are never shared.


### What each device plays (decided 2026-12-17, later)

- The song's own audio (YARG's music and game sounds, not the mod's) goes to every device in the session. Main always gets it.
- Cues go only to the device their player chose. Main gets cues only when a player has chosen Main.
- So with one audio-cue player there are at most two devices: their cue device, and Main for everyone else (music only). Or that
  player's cues can play out of Main too, which is the one-device case.
- How YARG's music is built (read from the YARG source, 2026-12-17; YARG f5bfbe6, YARG.Core 143cf57): the stems go into a decode
  mixer (`BassMix.CreateMixerStream`, with a compressor), and `BassStemMixer` wraps it in a tempo stream (`BassFx.TempoCreate`, kept in the
  private field `_tempoStreamHandle`). That tempo stream is the one that plays, on one device (`BassOutputDevice`, set with
  `Bass.ChannelSetDevice`); speed, pause, volume and position are all set on it. The song's own `StemMixer` is
  `GameManager._mixer`.
- Plan for each extra device: a DSP on the tempo stream (`Bass.ChannelSetDSP`) copies what it plays into a push stream on that
  device (`StreamPutData`), which is cleared on pause and seek and follows speed because it copies the already-stretched output. The mod
  calls `Bass.Init` for each extra device (`Already` is harmless). Open: how far behind the copy runs per device (a push stream needs
  a small buffer, and each device has its own latency, `BassInfo.Latency`), so the cues of a layer on that device can be moved to
  match; and drift between two sound cards' clocks over a long song. This is what the spike on Acer's machine measures.
- Cue layers have no such problem: a layer's samples live on its device (`Bass.CurrentDevice` is per thread), so each layer is
  loaded and played on the device it was given.

- What the music copy carries and what it does not (2026-12-17, from the YARG source): the song's stems, the crowd stem among them,
  all play through the one tempo stream, so the copy has them and starts when the song's stream does. The sound effects do not: the
  crowd cheers and claps, star power and note miss sounds, overstrum sounds and the drum and vocal sample channels are
  `BassSampleChannel`s (`Bass.SampleLoad` and `SampleGetChannel`) on the main device. To reach the other devices they have to be
  played there too: load the same files on each extra device, and repeat each `BassSampleChannel.Play_Internal` on them with a Harmony
  patch (guarded with `PatchGuard`). Not done yet; the order is music copy, then sound effects, then cues.

### YARG's other sounds (SfxMirror)

YARG plays its sound effects, the drum kit and vocal samples and the metronome as separate samples on its own device, not inside the
song stream. The mod patches the public Play, Stop, Pause and Resume of YARG's sample channels (YARG.Core's SampleChannel,
DrumSampleChannel, VoxSampleChannel, MetronomeSampleChannel) and plays the same file on every device a layer uses. The files are
loaded on those devices in the background when the first layer appears and are given back when the song ends. When the song hands
off to another scene (the score screen, the menu, a restart), the music copy, the mirror and the cues stop at once.

### In-game speech through SAPI (planned, after the multi-device work)

Decided with Acer, 2026-12-17:

- In-game speech mode is a per-profile setting that goes in the preset: "Screen reader" (as now) or "SAPI". Menu speech mode is not part
  of presets and stays global.
- SAPI mode adds a SAPI settings group in Accessibility settings, also in the preset: voice, rate, pitch and volume. Using that profile
  (alone or in multiplayer) uses its own speech settings.
- SAPI mode is what makes per-player routing possible: the line is rendered to audio (Prism's speak_to_memory, which its SAPI and
  OneCore backends offer; screen readers cannot render to audio) and played on that player's cue device, the same way the cues are.
  It also stops the screen reader's own habit of cutting an announcement short when a key is pressed.
- Each line goes to the player it concerns. Player events (star power ready, on, off, full combo, new high score, streaks, hot start,
  vocal phrase results) go to their player. Song events (time signature, key change) go to every player in SAPI mode, each on their
  own device, but only when that player's own settings allow it (Speech During Songs, Announce Time Signatures); a player whose
  settings are off hears nothing of them. Players on the screen reader hear them once through it, under the same settings.
- Where it stands in the code: the mod's own speech (StarPowerCues, TimeSignatureCues) already lives in each CueLayer and is gated by
  CueLayer.Speaks, so it only needs a per-layer speaker. YARG's pop-ups arrive through TextNotificationQueue.Enqueue, which does not
  say which player it is for; each player's TextNotifications component owns its queue, so the owner has to be found from there
  (to verify on the v0.15 build).
- Open: Prism's audio callback thread, how fast the first sound comes, loading Prism's Windows DLL inside MelonLoader, and getting that
  DLL. A small test file (render one line with SAPI and play it on a chosen device, log the time) answers these before any settings are
  built.

#### Speech modes and routing (decided 2026-12-17, after the Prism test worked)

- The Prism test worked on Acer's machine: SAPI audio was ready in about 23 ms and played on the chosen device.
- Two mode settings, each Auto or SAPI. Auto is what the mod does today (the running screen reader, or the Windows voice when there is
  none). SAPI means the mod speaks itself through Prism.
  - Menu speech mode: global only, not in presets. SAPI speaks on the main output.
  - In-game speech mode: per profile, in the preset. SAPI speaks on that player's cue device.
- Voice, rate, pitch and volume exist twice: one global menu SAPI config, and one per profile. The menu config rows are shown even when
  the menu mode is Auto, because profiles can use them.
- Per profile toggle "In-game voice uses menu settings". On, the profile follows the menu setting for both mode and voice. Menu mode
  SAPI: the player's lines go through SAPI on the player's device, with the menu voice, rate, pitch and volume. Menu mode Auto: all
  lines for that profile go to the screen reader, whatever the profile's own mode says. The profile's own mode and voice rows are
  disabled with the reason "follows the menu setting". Useful for managing one voice.
- Routing stays inside `Speech.Say`: one optional player argument. No player means the menu mode decides. A player in SAPI mode with a
  cue device gets Prism on that device. Everything else takes the existing path. Menus, `Captions.Say` and `MenuAnnouncer` need no change.
- Song-wide lines (time signature, key change) are said once by the menu mode, then once more with a player for each SAPI player whose
  own Speech During Songs and Announce Time Signatures settings allow it. The main copy is skipped when every player is on SAPI.
- A missing `prism.dll` logs a warning and falls back to Auto, so packaging can be decided later.
- Visible Cues players get no in-game speech. They have no cue layer, so no device, and nothing for SAPI to route to. That covers their
  per-player events and the song-wide lines.
- Planned preset toggle for single player only: "Speak in song with Visible Cues", for someone who watches the notes but still wants
  spoken status messages. It is disabled with the reason "only with one player" when more than one human plays. With one player there is
  only the main output, so the lines go to the screen reader (Auto) or to SAPI on the main output, by that profile's in-game speech mode.
  Default off, because the common case is someone playing entirely visually. Turning it on only makes the profile honor its own speech
  settings in song. Decided 2026-12-17: an existing Visible Cues profile goes silent in song until the toggle is turned on.
- SAPI speaks in a song on the main output, except when several people play and some profile's in-song speech is on Auto
  (`CueLayer.MainSapiAllowed`). That line goes to a screen reader, which may be speaking on the main output too, and nothing can tell
  which output a screen reader uses, so the same line could be heard twice. Then a SAPI line meant for main is spoken by the screen
  reader instead. One player, or everyone on SAPI, has nothing to clash with. This replaced a setting "Allow SAPI Speech in Songs on the
  Main Output" (off by default), which sent every main-output line to the screen reader; Acer's test on 2026-12-17 showed that was too
  strict. Menu speech in SAPI mode is the player's own choice and speaks on the main output.
- Built (settings rows tested by Acer on 2026-12-17; routing partly): `Audio\Sapi.cs` (one speaker thread per output device), the 12 settings rows in the
  Speech category, `Speech.Say(text, interrupt, layer)` with the routing in `Speech.ViaSapi`. Only player one's layer speaks for now
  (`CueLayer.Speaks`); telling which player a YARG pop-up or song-wide line is for comes later.
- Decided 2026-12-17: song-wide lines (time signature) are read on every SAPI player's own non-main device, by that player's own
  settings, as well as by the screen reader for a player on Auto. Built: another player's layer `Speaks` when its profile is on SAPI,
  SAPI is there, and its device is not main (or main is allowed). Star power for another player already comes from that player's own
  engine. Not built: YARG's pop-ups (streaks, Hot Start, full combo) for players other than player one.
- The Prism test file (PrismSpike, `UserData\YargAccessSpeechTest.txt`) was removed on 2026-12-17. It made its own Prism context and shut it
  down about two seconds after start; the next SAPI line from the real speech code then crashed the game (log ended mid-menu, no error).
  Prism is started once by `Audio\Sapi.cs` and never shut down. Do not call `prism_shutdown` anywhere else while that is in use.

#### Mirror timing (2026-12-17)

- Late crowd loop on the second device: its sounds were loaded only after the song started, and thrown away at every song end. Now a
  device's sounds are loaded as soon as it is picked in Cue Output (`SfxMirror.Prepare`), kept through restarts and later songs
  (`SfxMirror.Clear` only stops them), and given back when the library is shown or a new ready menu opens (`SfxMirror.Forget`).
- A loop that still starts late (the device was picked just before the song) begins at YARG's place in the loop: the time since YARG
  started it, modulo the file's length.
