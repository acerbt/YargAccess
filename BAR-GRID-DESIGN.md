# Bar grid overrides (idea, 2026-12-17)

Not started. Written down so the decisions are not lost. Do it after multi-device output.

**Why.** Some charts have a time signature or beat map that does not match the song (found on Smoke on the Water, Hard: a time
signature change put bar look-ahead and bar clips in the wrong places). Fixing the chart means unpacking the .sng and editing the
MIDI. The mod only needs to know where the beats and bars fall, so the fix can live in the mod and leave the chart alone.

**Seconds, not ticks.** The grid is a list of beat markers. Each has a time in seconds from the song start and a flag for "first
beat of a bar". Changing the tempo is adding or removing markers, since the tempo is the spacing of the markers. The chart's own tempo
map is never changed, so YARG's highway, scoring and beat lines are unaffected, and no other marker moves when one is edited.

**A BeatGrid class** converts between (bar, beat) and seconds in both directions, and answers "what bar and beat is this time?".
The editor speaks only in bars and beats. Seconds are how the grid is stored and used.

**Edits** are in bar and beat terms and are the saved form: "bar 12 has 7 beats" (respace: the bar's start and end stay fixed and the
beats are spread evenly inside), "split beat 3 of bar 12", "remove beat 3 of bar 12", "move this beat by a step". Saved per song, keyed
by the song's hash, as readable text, and applied in order to the chart's own grid when the song loads. Each edit's numbers are relative
to the grid as it stands after the earlier edits, and the editor announces renumbering after an insert or delete.

**The editor** is a sibling of the key change editor (`src/Menus/KeyEditor.cs`), which already has what it needs: step by beat and bar,
go to a bar and beat, undo and redo, play the song's audio from the cursor on a mixer of its own, and saving per song to UserData
(`KeyOverrides`, `YargAccessKeys.txt`). It adds the grid's edit commands and plays the corrected beat and bar ticks over the song.

**Consumers to move onto the grid** (they read `SyncTrack` and ticks today): `CueLead` (bar look-ahead, `BarBefore`, `BarClips`),
`ListenRepeat` (`BarTicks`, `PlanBars`), `TimeSignatureSpeech`, `BeatTicks`, `BarrierRemoval`. A replacement `SyncTrack` cannot stand
in for the grid, because the chart's ticks would then map to different times.

**Limits.** Evenly spaced beats within a bar are exact. Uneven spacing (a ritardando) needs the audio to place markers by ear, or a typed
time. If a chart's whole beat map is off, the grid is the way to fix it, and that is the case this design is for.
