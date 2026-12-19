using System.Collections.Generic;
using YARG.Player;
using YargAccess.Audio;

namespace YargAccess
{
    // One player's cues: the settings that player hears with, their own sounds (Bank) and one instance of each cue
    // handler. Player one's layer (One) has no owner: it plays player one's part, whoever that is, and also serves the
    // menus and tools. In a song every other human player gets a layer of their own (SyncPlayers), with their own
    // preset and sounds. Still to do: a device per layer (see ACCESSIBILITY-PRESETS-DESIGN.md, "Instancing the cue
    // handlers" and "Output devices and claims").
    public sealed class CueLayer
    {
        // Player one's layer, the one the static forwarders and the menus use.
        public static readonly CueLayer One = new CueLayer(null, 0);

        static readonly List<CueLayer> _extra = new List<CueLayer>();
        static bool _oneSynced;
        static readonly HashSet<System.Guid> _noDevice = new HashSet<System.Guid>();
        static readonly List<CueLayer> _all = new List<CueLayer> { One };

        // Every layer in use: player one's first.
        public static IList<CueLayer> All { get { return _all; } }

        // The player this layer plays for; null for player one's layer.
        public readonly YargPlayer Owner;

        // The BASS device this layer's sounds play on, 0 for the one YARG plays on. Its sounds are loaded on that device, so
        // a layer that changes device makes them again (MoveTo).
        public int Device { get; private set; }

        // Moves the layer to another device: what it has loaded is let go and made again there when it is next needed.
        public void MoveTo(int device)
        {
            if (device == Device) return;
            Device = device;   // first: Rebuild may load again at once
            Bank.Rebuild();
        }

        // This layer's sounds.
        public readonly CueBank Bank;

        public readonly StarPowerCues StarPower;
        public readonly TimeSignatureCues TimeSignature;
        public readonly StageEventCues StageEvents;
        public readonly BeatTickCues BeatTicks;
        public readonly VocalCues Vocals;
        public readonly HighwayCues Highway;
        public readonly DrumCues Drums;
        public readonly ProKeysCues ProKeys;

        // Which key of the song this layer's bank is on, and whether it follows the song's keys at all.
        public int KeyIndex;
        public bool FollowingKey;

        public CueLayer(YargPlayer owner, int device)
        {
            Owner = owner;
            Device = device;
            Bank = new CueBank(this);
            StarPower = new StarPowerCues(this);
            TimeSignature = new TimeSignatureCues(this);
            StageEvents = new StageEventCues(this);
            BeatTicks = new BeatTickCues(this);
            Vocals = new VocalCues(this);
            Highway = new HighwayCues(this);
            Drums = new DrumCues(this);
            ProKeys = new ProKeysCues(this);
        }

        // The settings this layer's cues and speech read: its player's preset, or for player one's layer the settings in
        // force now (player one's in a song, Global anywhere else).
        public AccessSettings Settings
        {
            get { return Owner != null && Owner.Profile != null ? AccessSettings.For(Owner.Profile) : AccessSettings.Current; }
        }

        public bool NoteSoundsOn
        {
            get { return ModSettings.NoteSounds != null && ModSettings.NoteSounds.Value && Settings.AudioOn; }
        }

        // A crude test for two players on one device: when the file UserData\YargAccessSplitTest.txt exists, player one's layer plays
        // hard left and every other layer hard right, whatever the cue's own pan. Checked once a second at most.
        static bool _split;
        static int _splitChecked = -1000;

        static bool SplitTest
        {
            get
            {
                int now = System.Environment.TickCount;
                if (now - _splitChecked > 1000)
                {
                    _splitChecked = now;
                    try
                    {
                        string root = System.IO.Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? "";
                        _split = System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.Combine(root, "UserData"), "YargAccessSplitTest.txt"));
                    }
                    catch { _split = false; }
                }
                return _split;
            }
        }

        // The pan a cue plays at on this layer.
        public float PanFor(float pan)
        {
            if (!SplitTest || _all.Count < 2) return pan;
            return Owner == null ? -1f : 1f;
        }

        // Whether this layer says its player's in-song lines. Player one's layer always may: the line goes to the screen reader or to
        // SAPI by that profile's In-game Speech Mode. Another player's layer may only when its profile is on SAPI and SAPI can speak on
        // its own output (not the main output, unless that is allowed): with the screen reader it would be heard by player one as well.
        // Song-wide lines (a time signature) are said by each such layer on its own device, by that player's own settings.
        public bool Speaks
        {
            get
            {
                if (Owner == null) return true;
                var s = Settings;
                if (!s.SpeaksInSong || s.SpeechMode != "sapi" || !Sapi.Available) return false;
                return Device > 0 || MainSapiAllowed();
            }
        }

        // The layer of a player: player one's, or the one made for them. null for a player with no layer (Visible Cues, a bot).
        public static CueLayer For(YargPlayer player)
        {
            if (player == null) return null;
            if (ReferenceEquals(player, SoundOwner.PlayerOne())) return One;
            foreach (var l in _extra) if (ReferenceEquals(l.Owner, player)) return l;
            return null;
        }

        // SAPI may speak in a song on the main output, except when several people play and some profile's in-song speech is on Auto:
        // that line goes to a screen reader, which may be speaking on the main output too, and the same line would be heard twice. A
        // single player, or everyone on SAPI, has no screen reader in the in-song speech to clash with.
        public static bool MainSapiAllowed()
        {
            if (_all.Count < 2) return true;
            foreach (var l in _all)
            {
                var st = l.Settings;
                if (st.SpeaksInSong && st.SpeechMode != "sapi") return false;
            }
            return true;
        }

        public void Tick()
        {
            if (Settings.AudioOn) { Highway.Tick(); Drums.Tick(); ProKeys.Tick(); Vocals.Tick(); BeatTicks.Tick(); TimeSignature.Tick(); StageEvents.Tick(); }
            else
            {
                Silence();
                // Visible Cues speaks in a song only when the profile asks for it (and it is the only player).
                if (Settings.SpeaksInSong) { TimeSignature.Tick(); StageEvents.Tick(); }
            }
        }

        public void Silence() { Highway.Silence(); Drums.Silence(); ProKeys.Silence(); }

        public void Reset()
        {
            Highway.Reset(); Drums.Reset(); ProKeys.Reset(); Vocals.Reset(); BeatTicks.Reset(); TimeSignature.Reset(); StageEvents.Reset();
        }

        // In a song: makes a layer for each human player other than player one that has none yet.
        public static void SyncPlayers()
        {
            try
            {
                var gm = GameplayContext.Manager;
                if (gm == null) return;
                // GameManager's player list is not built yet while the song loads.
                var players = gm.Players;
                if (players == null) return;
                var one = SoundOwner.PlayerOne();
                // Player one's layer plays on the device player one picked (the main output when none).
                if (one != null && one.Profile != null && !_oneSynced)
                {
                    _oneSynced = true;
                    int want = CueDevices.DeviceFor(one.Profile);
                    if (want < 0) want = 0;
                    if (One.Device != want)
                    {
                        One.MoveTo(want);
                        MelonLoader.MelonLogger.Msg("CueLayer: player one's cues now play on " + (want > 0 ? "device " + want : "the main output"));
                    }
                }
                foreach (var bp in players)
                {
                    var q = bp != null ? bp.Player : null;
                    if (q == null || q.Profile == null || q.Profile.IsBot || ReferenceEquals(q, one)) continue;
                    // Visible Cues: no layer, so no sounds and no device; the mod is silent for that player.
                    if (!AccessSettings.For(q.Profile).AudioOn) continue;
                    bool has = false;
                    foreach (var l in _extra) if (ReferenceEquals(l.Owner, q)) { has = true; break; }
                    if (has) continue;
                    if (_noDevice.Contains(q.Profile.Id)) continue;
                    // The device the player chose in the menu (the test file no longer routes layers: Cue Output replaces it).
                    int device = CueDevices.DeviceFor(q.Profile);
                    if (device < 0)
                    {
                        // Audio cues but no device chosen by the time everyone is ready: Visible Cues for this run, and they are told.
                        _noDevice.Add(q.Profile.Id);
                        AccessSettings.SetRunStyle(q.Profile, "visible");
                        MelonLoader.MelonLogger.Msg("CueLayer: " + q.Profile.Name + " chose no cue output, so Visible Cues for this run");
                        continue;
                    }
                    var layer = new CueLayer(q, device);
                    _extra.Add(layer);
                    _all.Add(layer);
                    MelonLoader.MelonLogger.Msg("CueLayer: a layer for " + q.Profile.Name + " (" + q.Profile.CurrentInstrument + ")"
                        + (layer.Device > 0 ? " on device " + layer.Device : "")
                        + "; speech: in-song " + layer.Settings.InSongSpeech + ", mode " + layer.Settings.SpeechMode + ", SAPI there " + Sapi.Available
                        + ", speaks " + layer.Speaks);
                }
            }
            catch (System.Exception ex) { ModLog.Warn("CueLayer.SyncPlayers", ex); }
        }

        // A new song or scene: every handler forgets its song, and the layers of the other players are dropped with their sounds.
        public static void ResetAll()
        {
            foreach (var l in _all) l.Reset();
            foreach (var l in _extra) l.Bank.Rebuild();
            One.MoveTo(0);
            _oneSynced = false;
            _noDevice.Clear();
            _extra.Clear();
            _all.Clear();
            _all.Add(One);
        }

        // Silences every layer, as when the song is not playing or is paused.
        public static void SilenceAll() { foreach (var l in _all) l.Silence(); }
    }
}
