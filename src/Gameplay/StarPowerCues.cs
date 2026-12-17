using UnityEngine;

namespace YargAccess
{
    // The star power ready cue and the star power on and off speech for one cue layer.
    public sealed class StarPowerCues
    {
        readonly CueLayer _layer;
        bool? _last;
        float _lastAt = -10f;
        float _readyAt = -10f;

        public StarPowerCues(CueLayer layer) { _layer = layer; }

        public void OnReady()
        {
            float now = Time.unscaledTime;
            if (now - _readyAt < 1f) return;
            _readyAt = now;
            if (_layer.Settings.AudioOn) _layer.Bank.Play("spready", 0.8f);
        }

        public void OnStatus(bool active)
        {
            if (!_layer.Speaks || _layer.Settings.InSongSpeech == "off") return;
            float now = Time.unscaledTime;
            if (_last == active && now - _lastAt < 1f) return;
            _last = active;
            _lastAt = now;
            Captions.Say(active ? Loc.T("Star power on") : Loc.T("Star power off"), false, _layer);
        }
    }
}
