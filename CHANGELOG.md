# Changelog

12/25/2026 (0.1.11.5, the build from the acerbt/YargAccess fork):

- Fixed: in a chart whose tempo map runs at half the song's speed, as I'm Looking Through You (Harmonix), a Bar Look-ahead now uses the chart's own shorter bars, and note value Look-aheads are halved to match. Look-ahead Bar Source on Time signatures keeps the old timing.
- New: in the Beat editor, D and H switch to double or half time (beat ticks alone, or with the bar lines), and T sets the time signature, which writes the markers and is saved so your sound's pattern for it is used. All three are in the editor menu too.
- New: in the Beat editor, the Left and Right Bracket keys set the start and end of a selection for D, H and T (Comma and Period still move a marker). F4 opens the editor menu, and Escape clears a selection first. T can change the click and the bar look-ahead together or each on its own, over any stretch. T can also fit one or two bars of a signature into each chart bar, such as two bars of 6/8 for a slow 4/4 with a triplet feel.
- New: Long Holds, in Cue sounds, off at first. Start only fades a long held tone to a lower level after a few seconds. Bookend also fades it back up as the hold's tone ends. Long Hold Fades After, Long Hold Level and Long Hold Fade Time set it.
- New: Key Change Timing, in Cue sounds. With the note, the default, works as before: each note's sound ahead is in that note's key. At the hit bar changes key when the song does, so a long Look-ahead such as a bar no longer brings the new key in early.
- Fixed: the lane lead-in, the hit bar sound and the sound of a note you hit are now in their own note's key. Near a key change they could take the key of a note a Look-ahead later.

12/24/2026 (0.1.11.4, the build from the acerbt/YargAccess fork):

Beat tick sounds

- New: a resonant click for beat tick profiles, a click that rings at a note's pitch and dies away, made in the launcher's Logic style editor mode. Tone, from 0 to 1, sets how long it rings, and a higher note dies away sooner. The default, 0.35, is short and barely tonal.
- New: Voices for a resonant profile. Mono plays one note on each count. Poly plays the beat note (tick B) on every count, under the down beat and the semi-strong notes, so the down beat has two notes, or three if you choose.
- New: in a Logic style profile, a time signature with no pattern of its own plays 6/8, 9/8 and 12/8 in groups of three, so 6/8 is ABBCBB. Every other time signature is an A and then B on every other count, as before.
- Changed: the sine, square, triangle and triangle plus square ticks no longer fade out. They play at full level for their length and stop, as REAPER's metronome does.

Beat editor

- New: Fix bar lines that differ from the time signatures, in the editor's menu. It lists each place where the bar lines and the chart's time signatures disagree. Up and Down move between them, Enter fixes one, A fixes all, Space plays it and Control Z undoes. A difference can be what the charter meant, so listen before fixing everything.
- New: Start over from the time signatures, in the editor's menu, replaces every marker with ones made from the chart's time signatures.
- Fixed: in a song with saved beat edits, the game now carries the bar lines on to the end of the song where the chart's beat track stops early, as the editor does.

12/23/2026 (0.1.11.3, the build from the acerbt/YargAccess fork):

- New: the Beat editor, for songs whose bar lines or beats do not match the music, such as a count-in written at double speed. It edits where one chart's bar lines and beats fall, without changing the chart, and saves the edits by the song's hash in UserData\YargAccessBeats.txt. Open it with Control F10 in a song's pause menu, or from Beat editor (advanced) on a song's difficulty screen. B drops a bar line and N a beat marker, the comma and period keys (or the brackets) move the marker at the cursor, Delete removes it, Control Z and Control Y undo and redo, Control S saves, and Escape opens a menu with quick play, save, exit and "Start over from the chart's own beats". Space and Control Space play, and playback follows the cursor.
- New: the Beat editor's keys follow Reaper with the OSARA keymap. Left and Right move by a pixel (Shift: a tenth of a pixel), Equals and Minus change the pixel's size, Control Page Up and Page Down move by beat and Page Up and Page Down by bar, to the same place in the next one, Alt Shift Left and Right move by a musical unit that Control Shift and the number keys set (whole, half, thirty-second, quarter, quarter triplet, sixteenth, sixteenth triplet, eighth, eighth triplet, thirty-second triplet), Alt Home and Alt End go to the start of the current and next bar (Alt Home on a bar line goes to the bar line before it), Semicolon and Apostrophe go to the previous and next section of the song, the number keys go straight to that section, Shift Semicolon and Shift Apostrophe go between markers, and Control G goes to a bar and beat, a time or a tick. The key change editor gets the same section keys, and in both editors the movement keys repeat while held.
- New: the Beat editor speaks like Reaper. After a move it says only what changed (bar, beat, whole percent through the beat) and nothing when none of them did; moving by beat or bar lands on a whole percent. The pixel is a fraction of a beat, said as pixels per beat (Equals raises the number, up to the MIDI's 480 ticks to a beat; Minus lowers it; 100 to start). The grid is announced as Grid and the note, such as Grid 8th triplet, and Alt Shift Left and Right step through it inside a beat reliably. C turns on a click that ticks on every marker while playing, higher on bar lines.
- New: answer marks for Listen and Repeat. In the Beat editor, R puts a mark on the bar at the cursor (R again takes it off), and Control S saves it with the song's edits (as a reset line in YargAccessBeats.txt). Listen and Repeat then answers on the marked bar and on every second bar after it (every 2 times Call Length bars for longer calls), so you choose which bars of a section you play. An answer that would run into the listen before a mark gives way to it, and the notes in between are taken out. Marks work on songs with no beat edits too. The log says "ListenRepeat: using N answer marks from the beat edits."
- New: the bar Look-ahead, the beat ticks (also when they follow the time signature) and the time signature announcements use a song's beat edits: the sounds fall by time inside the bar, so a count-in at the wrong speed no longer squeezes the first cues together, a bar's beats are counted from its bar line, a Look-ahead sound sits the same number of beats into the earlier bar by the markers, and a time signature change is where the edited bars' number of beats changes. The log says "Beat edits: using N edited markers" when a song's edits are in use.
- New: Listen and Repeat uses a song's beat edits too, so a phrase of bars is cut at the edited bars, and the call of a group is placed by beats inside them, not by ticks. A chart whose tempo map is wrong (Twist and Shout's opening) no longer has its pickup called in double time. The log says "Bars: using the beat edits' N bars for this song."
- New: a chart whose beat track ends before the music (Smoke on the Water's ends about a minute early) has its bars carried on by the time signature and the tempo map, for the beat ticks, the Look-ahead and the editor, instead of a fixed two seconds a bar. The carried-on bars keep the last bar's length and follow a later time signature change. The game's own filler lines after the last real beat, which restarted the bar there and gave a weak and a strong tick together, are ignored.
- New: bar lines the chart forgot are filled in from the time signatures. Where two bar lines are far apart, well past two and a half bars and past three and a half times the song's usual space between lines, and the time signatures' bars land exactly on the next line, the bars between them are filled in, for the beat ticks, the Bar Look-ahead and Listen and Repeat. YYZ, which has beats but no bar lines for six bars after its 5/4 section, is the case. The log says how many were filled.
- New: Cut Holds at the End of the Answer, a Listen and Repeat setting with three states, Off at first. A held note that runs past the end of your turn is made to end there (a sixteenth of a beat before the next bar), and so are drum rolls, swells and glissandos that start in your turn. Always does it to every one. When Something Is Cued does it only when the next pattern's listen would start while the hold is still held, and leaves a long hold with nothing after it alone. The cue then matches the hold, and the next pattern can start on time instead of after the hold, so an answer mark on a bar after a hold works. Off keeps the whole hold. The log says how many were cut.
- New: Beat Ticks Stop After Last Note (off by default): the beat ticks stop after the last note of the song is hit, or released if it is a hold.
- New: Time Signature Announcements (Full or Brief), in the presets. Brief says "7 4 next" or "7 4 in 2".
- New, advanced: Time Signature Source. Beat Ticks take a bar's time signature from the chart's own (default), or count the beats between bar lines, each falling back to the other when it has nothing to go on.
- New, advanced: Look-ahead Bar Source. A Bar Look-ahead takes its bars from the chart's bar lines, or works them out from the chart's time signatures. The default, Automatic, uses the bar lines unless more than three in ten of them are off the time signatures' bars, as in The Spirit of Radio (Live); bar lines on every second bar, a half time feel as in Are You Gonna Be My Girl, are kept.
- New: with Beat Ticks on, the log also gets a CueTrace table of where each guitar and keys cue sits against the beat ticks, for checking a cue that feels early.

12/20/2026 (0.1.11.2, the build from the acerbt/YargAccess fork):

- New: Smart Bar Handling, a setting for a Bar Look-ahead, Broad at first. It does not squeeze or clip the sounds around a single odd bar in a steady song, such as one bar of 3/4 or 5/4 among bars of 4/4: the sounds in that bar and in the bars just after it play one main bar ahead, keeping their spacing, so every note keeps its sound, in order, and no notes are taken out with Clip. Strict applies it only when the odd bar has the same denominator as the bars around it; Broad also when its time signature can be written with that denominator without a fraction (6/8 in 4/4 counts as 3/4; 7/8 and 15/16 do not). It applies only to a single bar: two bars or more in the new time signature are handled by Larger Bar Handling, as before. It is a preset setting, Off in Original YargAccess. A replay of a Clip run saved before this setting existed is analysed as it was then.
- New: Beat Tick Sound, a preset setting for Beat Ticks, the stock woodblock at first. A beat tick sound has four sounds, A to D, each a frequency or a WAV sample, as in a DAW's metronome settings; every frequency has the same wave, a woodblock, sine, square, triangle or triangle plus square, and the same length, and a metronome has one volume plus one relative volume for B, C and D, so they are always that much quieter than A. For each time signature it has a pattern of letters that says which of them plays on each count of a bar: ABBB for 4/4, ABCBCBC for 7/8, and a dash for a count with no tick. A time signature with no pattern of its own uses the default, an A and then B on every other count, as Beat Ticks always sounded. A sound is a small text file in UserData\YargAccessBeatTicks, and a preset holds only its name, so any number of presets can use the same one. A name with no file is the woodblock. Choosing a sound plays its four sounds in turn, and it takes effect from the next song.
- New: the start of a drum roll, tremolo or swell has the hit bar cues a note has. It gets the drum lane lead-in of its first pad swelling in to its start, and the drum hit bar sound there when Drum Hit Bar is on. A roll or tremolo also plays its first pad's note sound once as it is cued, so it always begins on a clear hit: the roll loop no longer fades in over its first strikes.
- New: hopefully glissandos in Pro Keys now have hit bar cues. A glissando's first note gets the Hit Bar Cue you chose (lane lead-in and click, or the classic sweep, with a click when notes are too close for it); the rest of the glissando is only its sweep as before.
- New: a drum roll, tremolo or swell now stops one look-ahead before its end, as a held note's tone does, so it is cued as far ahead as the notes are. A new Roll End Sound setting marks the end itself: Rattle and pop, a rattle that gets faster and louder and ends in a pop at the moment the roll ends, or the classic Let go chime from guitar, bass and keys, or Off. It is Rattle and pop by default, and Off in the Original YargAccess preset. Its volume is the new Roll end cue on the Drum Volumes page.

12/19/2026 (0.1.11.1, the build from the acerbt/YargAccess fork, with upstream 0.1.11 merged in):

- Fixed: the drum lane lead-ins kept the pitch of the song before when the next song was in another key, so a song in C could use the lead-ins of the one before in D sharp minor. They now follow the key.
- New, from upstream 0.1.11: Speak Stage Events. When a chart has stage events, it says them as they happen: lighting changes, camera shots, effects such as fog, spotlights, the crowd singing along, and what each band member is doing, for example "Lighting: chorus" or "Guitarist: solo". It is off at first, because it talks over the note sounds, and it stays quiet when Speech During Songs is Off. In this build it is part of a preset, so each profile's preset decides it. Each player who has it on and speaks through SAPI hears it on their own device, in their own voice; player one hears it through their screen reader or SAPI, as their profile says. The Settings tutorial has a Stage events page.
- Changed, from upstream 0.1.11: Cue Repeated Notes now starts on, so every note plays its sound. If you already have it set, you keep your choice. The Original YargAccess preset has it on too, as upstream 0.1.11 does. The tutorial pages on repeated notes say so.
- Not taken from upstream 0.1.11: its volume-only Accessibility Preset row. Its presets are built-in presets in this build instead, so a profile can use each one: Follow the Music (the Hit sound silent), One Ear (Mono Sound on) and Karaoke (the vocal sounds at half volume), each being Original YargAccess with that change, and Original YargAccess itself, upstream 0.1.11's own settings, listed first, right after Global. Each can be copied and changed. Karaoke does not lower YARG's own vocals volume as upstream's did; turn that down in YARG's Sound settings. There is a new Built-in presets page in the Settings tutorial.

12/17/2026 (0.1.10.5, the build from the acerbt/YargAccess fork):

- Fixed: choosing a SAPI voice and then Default Voice again, as when trying the first voice in the list, could leave SAPI silent until the game was restarted. Default Voice is now the voice the system had when the game started, and the mod no longer remakes its speech engine.
- Fixed: in SAPI mode, menu lines were sometimes cut off at the start or the end. The main output is now spoken by Prism directly. Lines for a player on another device are played from audio, and stay up until the voice has gone quiet.
- Fixed: changing the Category on the YargAccess tab no longer jumps to the top; the Category row stays selected.
- New: a Playing Together tutorial and a Speech modes page in the Settings tutorial. The Playing with others and Using a preset pages now describe several players correctly.

12/17/2026 (0.1.10.4, the build from the acerbt/YargAccess fork):

- New: several players with audio cues can each have their own output device. Every player in an audio cue mode gets a cue layer with their own settings and their own device (Cue Output on the ready menu); the song and everything else YARG plays go to every device, and a player's cues go only to their own. No two audio players share a device, and player one is not special. Players other than player one start on Visible Cues until they pick a device. Picks and "Play Style, this run" are kept through Restart, the score screen and the next songs of a show or setlist, and forgotten when the song library or a new ready menu opens. Tested with two guitar players on two devices; three or more, and a drum pad's own headphone output, are not tested yet.
- New: the sounds YARG plays besides the song (crowd, clap, star power, misses, overstrums, the drum kit, vocal samples and the metronome) are copied to every cue device. The device's sounds load as soon as you pick it, and a crowd that is already playing joins in step with the song.
- New: speech modes. Menu Speech Mode (Auto or SAPI) is a global setting. In-game Speech Mode is part of each preset: Auto speaks through the screen reader as before; SAPI makes the mod speak with a Windows voice on that player's own device. Voice, rate, pitch and volume are set for the menu and for each preset, and In-game Voice Uses Menu Settings makes a preset follow the menu's mode and voice. Players on Visible Cues get no in-game speech unless the preset turns on Speak in Songs with Visible Cues (one player only). SAPI speaks on the main output unless several people play and some preset's in-song speech is on Auto, so a line is never said twice. Star power and time signature lines, and the game's pop-ups, are spoken for the player they belong to. It needs prism.dll next to YARG.exe, which the mod package and the launcher (0.1.11.2) install; without it the screen reader speaks everything.
- Fixed: stale device picks after a song, Main's own output being listed again, and cues landing on the wrong device after a device opened.
- Rename Preset: B on a gamepad, or the red fret on a guitar, now backs out of typing the name, like Escape on a keyboard, so a player without a keyboard to hand is never stuck. Typing the name still needs a keyboard, and Windows' on-screen keyboard counts.
- Wording: the 0.1.10.3 notes and the tutorial said Rename "cannot be used from a gamepad or a guitar". The truer statement is that it needs a keyboard, and the on-screen keyboard counts.

12/16/2026 (0.1.10.3, the build from the acerbt/YargAccess fork):

- Based on YargAccess 0.1.10. The mod still reports its version as 0.1.10. Nothing changes until you choose a preset: every profile starts on Global, which is your settings on the YargAccess tab as they have always been.
- New: Accessibility Presets. A preset is a complete set of the mod's sound and speech settings, so each profile can play with its own: one for drums by ear, another for guitar with Listen and Repeat, and a third for a player who plays by sight.
  - Why: it makes the mod more flexible, since one set of settings no longer has to suit every instrument and every player. It also works the way YARG already does, where a profile picks its own highway, rock meter and engine presets. And it is the groundwork for playing with several players and several sound outputs, where each player needs a set of settings of their own.
  - The Preset row at the top of the YargAccess tab, and of the settings F3 opens, chooses which preset the rows below show and change. Editing a preset never changes Global.
  - Global is your settings as they stand on the YargAccess tab; it is not a file. Original YargAccess is built in: the mod's settings as the first version had them. Built-in presets cannot be changed, but you can copy one.
  - Copy Preset, Rename Preset and Delete Preset. Rename needs a keyboard to type the name, and Windows' on-screen keyboard counts. Delete needs two presses, and a profile that used the preset goes back to Global.
  - Use Preset as Global makes your Global settings match a preset. It needs two presses and saves Global first as a backup; Restore Global Backup, which appears once there is one, puts it back. Restoring swaps the two, so doing it again undoes it.
  - A preset is a text file in UserData\YargAccessPresets, so presets can be copied between computers. Which preset a profile uses is saved in UserData\YargAccessProfiles.txt.
- New: Accessibility Preset on the Profile Settings of the Profiles screen, after Engine Preset. It starts with the next song. For now the first player's preset is the one the mod plays; other players still get no accessibility sounds.
- New: Visible Cues, a third Play Style, for playing by sight. It turns off everything the mod presents by sound or speech in the song for that player: note, hit and miss sounds, the hit bar, lane lead-ins, beat ticks, pitch guide, star power sounds and in-song speech. Chart changes such as Reduced Note Frequency, No Simultaneous Notes and No Holds still apply. Menus and the screen reader are not affected.
- The tutorials have new pages: Accessibility Presets and Using a preset in the Settings tutorial, and a line about Accessibility Preset in the Profile Settings page.
- New text is translated into the eight languages. The translations have not been reviewed by native speakers.
- The contributing guide and read me now name this fork's repositories, `acerbt/YargAccess` and `acerbt/YargAccessLauncher`, as where changes are sent. Acer decides on each pull request here, and may ask questions before accepting one. Michael Johann's originals are named as separate projects with their own rules.
- Not in this build: playing with presets for players two and beyond, and choosing a preset for a chart preview in the launcher (the preview follows Global).

12/14/2026 (0.1.10.2, the build from the acerbt/YargAccess fork):

- Based on YargAccess 0.1.10. The mod still reports its version as 0.1.10. Everything new is off at first, except that Beat Tick Interval starts on Chart based, which is as before.
- New: Beat Tick Interval, for Beat Ticks. Chart based, the default, follows the chart's own beat lines as before. Time signature based ticks on every count of the time signature's bottom number, so a bar of 7/8 has seven ticks and a bar of 6/8 has six, which makes odd-time passages easier to follow. It never ticks slower than a quarter note, and it follows each time signature as the song changes. The first tick of each bar is still the higher one. The Beat Tick Interval row says "disabled" when Beat Ticks is off.
- New: Drum Hit Bar Sounds, for drums. Drums had a sound ahead of each note but nothing at the moment to hit; this adds a short sound at that exact moment, after the note's own sound. Off is the default. Click is the same click for every pad, in the pad's lane. Per pad gives each pad its own short sound, with the cymbals like the pads but slightly duller, as a thin cymbal pad on a rod is, and the kick a punchy drum-machine kick with a sharp click at the start. Pads hit together are spread 3 milliseconds apart from left to right so their sounds do not smear together. On Expert Plus the kick is split between your feet: the main pedal on the right and the second pedal on the left, swapped if Lefty Flip is on in your profile. Its volume, Drum hit bar Volume, is on the Drum Volumes page, and the Accessibility Cues Master Volume scales it. Listen and Repeat does not use it. The Drums tutorial has a page about it.
- New: Drum Hit Bar Cue, with Off at first and Lane lead-in. A lane lead-in is each pad's own sound, an octave up, fading in from just before the hit in the pad's lane and cut off by the drum hit bar sound, as on guitar, bass and keys; if Drum Hit Bar Sounds is Off, a click cuts it off. Drum Lane Lead-in Length, Start Volume and Noise are advanced settings of their own, separate from the guitar ones. Notes too close together get a shorter lead-in, or none. Play What You Hear only; the rows say "disabled" in Listen and Repeat. The Drums tutorial has a page about it.
- New: three accessibility settings that remove one barrier each from your guitar, bass or keys part, in either play style, so you can stay on a harder difficulty for its rhythms and use of every button instead of dropping to an easier one. They are for players who can't hold a button down or need that time to move between fret positions (No Holds), who can't easily press several buttons at once or have trouble hearing chord combinations (No Simultaneous Notes), or who can't play notes that quickly (Reduced Note Frequency). They change the chart the way Clip mode does, so the part cannot be a full combo and its score is lower; a replay keeps what it was played with. They take effect from the next song and apply to player one.
  - Reduced Note Frequency: Off, Light, Medium or Heavy. It trims runs of three or more notes in a row that are each no further apart than an eighth, a quarter or half a second (the sixteenth, eighth and quarter notes of a 120 BPM song). Two close notes are left alone. In a run the first note stays and notes too close to the last one kept are taken out, except that a note moving to a different button is kept over a repeat of the same button. The gap is in time, not in note lengths, so a 200 BPM song is thinned as much as a 120 BPM one. Star power phrases and solos keep going, and a phrase left with no notes is dropped.
  - No Simultaneous Notes: Off, Highest priority or Lowest priority. Each chord becomes one button. The button that is also in the chord before or after is dropped and the one that moves is kept, so 5 and 4, then 5 and 3, becomes 4, then 3. Where more than one button moves, or none does, the highest or lowest is kept.
  - No Holds: every held note is as short as a tap. No notes are taken out, but the sustain points are gone.
  - Pro keys, drums and vocals are not covered yet. The Settings tutorial has a "Removing barriers" page about them.
- New: the Sound Glossary has an entry for each Per pad hit bar sound: the kick, the red, yellow, blue and green pads, and the yellow, blue and green cymbals. Each one plays when you move to it.
- New: Cue Loudness Balance, Off at first, with Gentle and Strong. It evens out how loud the pitched cues seem across the range: low tones, which sound quieter at the same level, are raised, and very high ones, which sound sharp and loud (the lane lead-ins and cymbal sounds an octave up can get very high), are softened. It works on the note sounds, lane lead-ins, drum and pro keys sounds and the vocal pitch guide. Gentle does half as much as Strong.

12/14/2026 (0.1.10.1, the build from the acerbt/YargAccess fork):

- Based on YargAccess 0.1.10. The mod still reports its version as 0.1.10.
- Where 0.1.10 took a choice away, this build keeps it as a setting, and the default is 0.1.10's:
  - New: Note Sound Key. Same key for every song is 0.1.10's: A minor pentatonic always. Follow the song's key works the key out from the chart and follows its key changes, as 0.1.9 did. A change starts with the next song.
  - New: Held Note Sound. Noise is 0.1.10's soft hiss with no pitch. Tone holds the note's own pitch, as before 0.1.10.
  - Beat Ticks is back, on at first, with the same setting to turn it off. The beat and bar sounds are back in the Sound Glossary and the volume pages.
  - Look-ahead and Drums Look-ahead take 150, 200, 250 or 300 milliseconds, as in 0.1.10 (300 for guitar, bass and keys and 200 for drums at first), or a sixteenth, eighth or quarter note, as in 0.1.8 and 0.1.9. A look-ahead you saved as a note value is kept.
  - Look-ahead Count is now Look-ahead Multiplier (and Drums Look-ahead Multiplier), 1 to 8. It multiplies whichever you chose: 300 milliseconds with a multiplier of 3 is 900 milliseconds, and a quarter note with a multiplier of 2 is two quarter notes. Your saved count carries over.
  - New: Bar, a Look-ahead choice for songs that change time signature. Each note's sound plays the same way along the bar that many bars before (the multiplier counts bars). When a bar is longer than the bar its sounds fall in, as a 4/4 bar after a 7/8 bar, the sounds are squeezed to fit, so they never run into the next bar's; otherwise nothing changes. Very short bars are tallied until they add up to three quarter notes, so a 7/16 bar and a 3/8 bar are one bar of 13 sixteenths. The tutorials have a page about it.
  - New: Larger Bar Handling, for a Bar Look-ahead. Compress (the default) squeezes the sounds and keeps every note. Clip keeps the sounds' spacing and takes out of the chart the notes at the end of a longer bar that do not fit. A part played with notes taken out gets no full combo, as in Listen and Repeat, and a replay of it is clipped the same way (the bar count is saved in a .yargaccess.clip file next to the replay).
- Accessibility Modifiers are back on the difficulty screen, under Modifiers: a Call Length for that song alone (Listen and Repeat) and a Tone Key for that song alone (Follow the song, or one of the 24 keys; the song's detected key changes move with it, keeping each key's major or minor, or taking the picked one when it differs from the song's first key; key changes you set yourself in the key change editor are used as you set them). A Tone Key you pick applies whatever Note Sound Key is.
- New: the key change editor, Key change editor (advanced), in Accessibility Modifiers on the difficulty screen (or F10 in a song's pause menu). It sets, by bar and beat, where the note sounds change key in that chart, starting from the keys the mod detected. Your changes replace detection for that chart, whatever Note Sound Key is, and are kept by chart in UserData\YargAccessKeys.txt. A key change is a standard key (a root such as C sharp or D flat, and major or minor) or a custom scale of five tones with its hold and star power sounds. It has its own playback, undo and redo, Go to, Quick play (save and restart the song with the changes), and an Escape menu. F1 lists its keys.
- Hold Releases Follow Look-ahead is no longer a setting: a held note's sound always stops one look-ahead before the end of the hold, as it started one look-ahead before the note, in Play What You Hear. Holds that ran on to the real end blurred together, which was a fault. The Let go chimes still play at the real end of the hold. The Hold Releases tutorial page is folded into the held note pages.
- The tutorials follow these settings: the Look-ahead pages name your look-ahead in milliseconds or as a note value, and How the notes sound follows Note Sound Key. The Settings tutorial has a page for Note Sound Key and Held Note Sound.

12/13/2026 (0.1.10):

- Every song now plays its note sounds in the same key, so the sounds are easy to follow from song to song. The mod no longer works out each song's key or changes key with it.
- Held notes and held pro keys now sound as a soft hiss with no pitch, so they never clash with the song. There is no pitched tone for held notes any more.
- Beat Ticks is removed, along with the beat and bar sounds.
- Look-ahead and Drums Look-ahead are in milliseconds again: 150, 200, 250 or 300. 300 is recommended for guitar, bass and keys, and 200 for drums. The note values are gone. Nothing goes above 300, so a note's sound never runs into the next one, and a longer saved value becomes 300.
- Play What You Hear is now the default Play Style. If you already picked one, you keep it.
- Accessibility Modifiers is removed from the difficulty screen, and with it the per-song Call Length and Tone Key. Call Length is the setting on the YargAccess tab, which F3 opens from any menu.
- F3 now opens the YargAccess settings as the mod's own list, read and shown like the F1 help, instead of opening the game's Settings menu. Up and Down move, Left and Right change a value, Enter turns a checkbox on or off or opens a volume page, Escape or Backspace go back, and F3 closes it, saying "Closed" and then the menu item you were on. Changes save at once. It also opens from the pause menu, and closing it there with Escape leaves the song paused.
- In the practice pause menu, Set A Position, Set B Position and Clear A/B now say the new position when you press them. Before, they changed it silently. The Practice Mode tutorial has a page about them.
- The tutorials are updated to match.

12/12/2026 (0.1.9.1, the presentation build from the acerbt/YargAccess fork):

- Based on YargAccess 0.1.9. The mod still reports its version as 0.1.9.
- New: Look-ahead Count and Drums Look-ahead Count, 1 to 8. The look-ahead is that many of its note value (a sixteenth, eighth or quarter note), so a quarter note with a count of 4 is one bar of 4/4, whatever the tempo. The count is 1 at first, which is exactly the 0.1.9 look-ahead.
- New: Hold Releases Follow Look-ahead, on at first. A held note's tone stops one look-ahead before the end of the hold, just as it started one look-ahead before the note, so the end of a hold is cued ahead of time like every note and holds on one fret don't pile up and mask each other. The Let go chime still plays at the real end of the hold: that is when to let go. With Cue Repeated Notes off, a run of one fret held as one tone lasts until its last note. Play What You Hear only.
- New: Hit Bar Cue, with Lane lead-in on at first and Classic sweep as the other choice. A lane lead-in is each note's hit sound, an octave up, fading in from just before the hit in the note's own lane and cut off by a click at the moment to hit. Every note gets one, including in fast passages, where it is shortened to fit between notes. Lane Lead-in Length, Start Volume, Noise and Click Position are advanced settings. Play What You Hear only; Listen and Repeat keeps the classic sweep.
- The hit bar click is louder, with the same sound.
- New: a Sound Design page of advanced settings: a waveform for each group of sounds with a default, note decay, glide distance and time, preemptive taps and the tap knock gap, drum pad decay and cymbal shimmer level, with Restore Defaults at the bottom.
- The new settings that do nothing in Listen and Repeat say "disabled" and why, like the other settings.
- The tutorials explain Hit Bar Cue, Hold Releases Follow Look-ahead, the count and the Sound Design page.

12/12/2026 (0.1.9):

- Improved logging for profiles. The log lists every profile when the game starts, each profile's binds when it connects, the controller type picked for a gamepad, binds added or removed in the binding editor, and how many times each button was pressed in a song. This helps find out why a controller isn't working.

12/12/2026 (0.1.8):

- Look-ahead and Drums Look-ahead are now note values: a sixteenth, eighth or quarter note at the song's tempo, so the time follows the song, longer when it is slow and shorter when it is fast. An eighth note is recommended. The millisecond choices are gone, and everyone starts on an eighth note.
- The accessibility cues keep their own volume when you turn YARG's master music volume down. Only the Accessibility Cues volumes change them.
- Settings that do nothing in the mode you play, or with your other settings, stay in the list and say "disabled" and why after their name, for example "Call Length, disabled, only for Listen and Repeat". They can't be changed until they apply.
- Accessibility Modifiers shows Call Length with Play What You Hear as disabled, instead of leaving it out.
- The tutorials name your look-ahead as a note value, and the Look-ahead page explains it.
- New: F3 opens the YargAccess settings from any menu. F1 help and the Getting Started tutorial list it.

12/9/2026 (0.1.7):

- New on the difficulty screen: Accessibility Modifiers, under Modifiers. Enter opens it. Call Length sets how many bars each Listen and Repeat pattern lasts in that song, and Tone Key sets the key its note sounds play in. Both are kept for the song.
- The note sounds follow a song's key changes. With Play What You Hear the new key starts with the first note after the change. With Listen and Repeat a pattern you hear before the change stays in the old key, and the new key starts at the change.
- A key you choose with Tone Key replaces the song's first key, and later keys move by the same step.
- The Difficulties tutorial has a new page, Accessibility Modifiers, and the Getting Started and Settings tutorials point to it.
- The menu music keys are on the computer keyboard only: F5 names the song, F6 pauses or plays it, F7 goes back and F8 skips. The controller's stick clicks and the guitar's Select with Red or Orange no longer control the music.

12/3/2026 (0.1.6):

- Listen and Repeat with other players cuts only player one's part. Friends and bots play the whole chart. Before, every player's part was cut.

11/30/2026 (0.1.5):

- Listen and Repeat at time signature changes works as it did in 0.1.1 again: the 0.1.2 change that matched each listen bar to the bar you answer is undone.
- New on the YargAccess tab: Announce Time Signatures says a change before it comes, for example "7 4 time next bar", or "in 2 bars" when one bar is too short to say it in time. It is on at first, and silent when Speech During Songs is Off.
- Beat Ticks is now a woodblock, higher and louder on the first beat of each bar, so it no longer sounds like the hit sounds.
- PlayStation controllers (PS3, PS4 and PS5) hear their own button names: Cross, Circle, Square, Triangle, L1, R1, L2, R2, Create or Share, and Options.
- Start on a controller pauses a song again when its profile also has the keyboard or another device.
- The Vocals tutorial calls the percussion cue a hard double knock, so it is not mixed up with the Beat Ticks woodblock. The Settings tutorial and Sound Glossary cover the new options.

11/27/2026 (0.1.4):

- Tutorial practice and Practice The Buttons list the computer keyboard as a device. When more than one device could be played on, such as the keyboard and a controller, they ask which one to use instead of picking the controller. The device you pressed last is first in the list.
- The read me and the Getting Started tutorial say how the device is chosen.

11/27/2026 (0.1.3):

- The calibrator works with a controller or guitar that has no profile. Every button counts as a tap except B, Red and View or Select, and the prompt now says which button to avoid.
- Back while the calibrator waits for your first press no longer starts the clicks for a moment, and stopping the clicks early turns YARG's Whammy FX setting back on.
- Strum, the d-pad and the arrow keys no longer read the help list while the clicks play. The calibration result is spoken in your language.
- The Getting Started tutorial has a new page, Setting your timing, before the song library, that walks you through the calibrator. The Settings tutorial now points to it.

11/27/2026 (0.1.2):

- Listen and Repeat handles time signature changes. Each listen bar is now as long as the bar you answer, so the calls stay on the beat in songs with time signature changes. Where the bar length changes, a pattern gets shorter or starts a bar later.
- New on the YargAccess tab: Mono Sound plays every cue from the centre, for players who hear with one ear or use one speaker. Pitch still tells the lanes apart. The Settings tutorial has a page on it.

11/20/2026 (0.1.1):

- Listen and Repeat patterns are now whole bars of music and always start on a bar line, instead of a number of notes. Call Length is 1, 2 or 4 bars. 2 bars is the new default and recommended, and a length you saved before this update goes back to 2 once.
- New on the YargAccess tab: Duck Music During Listen makes the song quieter while a Listen and Repeat pattern plays, and Ducking Amount sets how much quieter. It is off at first.
- The Getting Started tutorial was rewritten as one walk-through in a clearer order: the basics, getting songs, profiles and game modes, how a song works, the play styles, the song library, and playing with others or with bots.
- Drums: if YARG gives no lane positions, the pads now play from fixed places, left to right, instead of all from the centre.
- Replays and Listen and Repeat best scores from before this update keep their old note groups. History reads them as notes and new ones as bars.

11/17/2026 (0.1.0):

- Initial test release of YargAccess.
