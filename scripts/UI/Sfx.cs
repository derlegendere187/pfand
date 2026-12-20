using System.Collections.Generic;
using Godot;
using Pfand.Core;

namespace Pfand.UI;

/// <summary>
/// Soundeffekte. Ein kleiner Pool von Playern, damit sich Sounds überlappen dürfen, und eine Sperre pro Sound,
/// damit z. B. beim Drüberwischen nicht zwanzig „Aufheben“ gleichzeitig losgehen.
/// Die Dateien liegen in assets/sounds (Liste und Herkunft in assets/sounds/Quellen.md).
/// </summary>
public partial class Sfx : Node
{
    // Name -> (Lautstärke in dB, Mindestabstand in Sekunden, zufällige Tonhöhe ±)
    // Die selbst erzeugten Sounds (tools/make_sounds.py) sind schon gleich laut, darum alle -6 dB.
    // Die geladenen Aufnahmen sind unterschiedlich laut und werden hier angeglichen.
    static readonly Dictionary<string, (float db, double gap, float jitter)> Settings = new()
    {
        ["aufheben"] = (+1, 0.04, 0.10f),   // Aufnahme ist ~6 dB leiser als die erzeugten, durch den Tiefpass noch etwas mehr
        ["einwerfen"] = (-6, 0.10, 0),
        ["pling"] = (-6, 0.07, 0.03f),
        ["kaufen"] = (-11, 0.05, 0.05f),    // dezent; Münzen klingen jedes Mal etwas anders
        ["geht_nicht"] = (-6, 0.15, 0),
        ["fanfare"] = (-6, 0.50, 0),
        ["klick"] = (-4, 0.03, 0.04f),
        ["blaettern"] = (-8, 0.10, 0.05f),  // Aufnahme ist ~2 dB lauter
        ["kalle"] = (-6, 0.05, 0.04f),
    };

    // Aufnahmen, die im Spiel anders klingen sollen als die Datei: Grundtonhöhe und Tiefpass (Hz, 0 = keiner)
    static readonly Dictionary<string, (float pitch, float cutoff)> Shape = new()
    {
        ["aufheben"] = (0.88f, 1600),       // dumpfer: etwas tiefer und ohne die hellen Höhen
    };

    const int Voices = 12;
    const string NoClick = "sfx_no_click";

    static Sfx _instance;
    readonly List<AudioStreamPlayer> _pool = new();
    readonly Dictionary<string, AudioStream> _streams = new();
    readonly Dictionary<string, double> _last = new();
    readonly Dictionary<string, AudioStreamPlayer> _playing = new();
    readonly RandomNumberGenerator _rng = new();

    /// <summary>Einmal beim Start: Sound-Knoten anhängen, Klick an alle Knöpfe hängen, auf Kronkorken hören.</summary>
    public static void Install(SceneTree tree)
    {
        if (_instance != null) return;
        _instance = new Sfx { ProcessMode = ProcessModeEnum.Always };   // auch im Pausemenü
        tree.Root.CallDeferred(Node.MethodName.AddChild, _instance);
        tree.NodeAdded += n =>
        {
            if (n is BaseButton b) b.Pressed += () => { if (!b.HasMeta(NoClick)) Play("klick"); };
        };
        GameState.I.CapFound += (_, isNew) => Play("pling", isNew ? 1.25f : 1f);
    }

    /// <summary>Knopf bekommt keinen Klick-Sound (weil er selbst einen eigenen spielt).</summary>
    public static void NoClickFor(BaseButton b) => b.SetMeta(NoClick, true);

    public override void _Ready()
    {
        for (int i = 0; i < Voices; i++)
        {
            var p = new AudioStreamPlayer { ProcessMode = ProcessModeEnum.Always };
            AddChild(p);
            _pool.Add(p);
        }
    }

    public override void _ExitTree() { if (_instance == this) _instance = null; }

    /// <summary>Sound abspielen. pitch = Grundtonhöhe (1 = normal, 1.25 = höher).</summary>
    public static void Play(string name, float pitch = 1f)
    {
        var s = _instance;
        if (s == null || !s.IsInsideTree()) return;
        var cfg = Settings.TryGetValue(name, out var c) ? c : (db: 0f, gap: 0.0, jitter: 0f);

        double now = Time.GetTicksMsec() / 1000.0;
        if (s._last.TryGetValue(name, out var t) && now - t < cfg.gap) return;
        var stream = s.Stream(name);
        if (stream == null) return;
        s._last[name] = now;

        var p = s.FreePlayer();
        p.Stream = stream;
        var shape = Shape.TryGetValue(name, out var sh) ? sh : (pitch: 1f, cutoff: 0f);
        p.VolumeDb = cfg.db;
        p.PitchScale = pitch * shape.pitch * (1 + s._rng.RandfRange(-cfg.jitter, cfg.jitter));
        p.Bus = shape.cutoff > 0 ? LowpassBus(shape.cutoff) : Pfand.Core.Settings.SfxBus;
        p.Play();
        s._playing[name] = p;
    }

    /// <summary>Den zuletzt gestarteten Sound dieses Namens abbrechen (z. B. Kalle, wenn man weiterklickt).</summary>
    public static void Stop(string name)
    {
        if (_instance != null && _instance._playing.TryGetValue(name, out var p) && p.Stream == _instance.Stream(name)) p.Stop();
    }

    /// <summary>Eigener Kanal mit Tiefpass (wird beim ersten Mal angelegt).</summary>
    static string LowpassBus(float cutoff)
    {
        string bus = $"Tiefpass{(int)cutoff}";
        if (AudioServer.GetBusIndex(bus) >= 0) return bus;
        int i = AudioServer.BusCount;
        AudioServer.AddBus(i);
        AudioServer.SetBusName(i, bus);
        AudioServer.SetBusSend(i, Pfand.Core.Settings.SfxBus);   // läuft danach durch den Lautstärke-Regler
        AudioServer.AddBusEffect(i, new AudioEffectLowPassFilter { CutoffHz = cutoff, Resonance = 0.5f });
        return bus;
    }

    AudioStream Stream(string name)
    {
        if (_streams.TryGetValue(name, out var st)) return st;
        foreach (var ext in new[] { "wav", "mp3", "ogg" })
        {
            var path = $"res://assets/sounds/{name}.{ext}";
            if (ResourceLoader.Exists(path)) { st = GD.Load<AudioStream>(path); break; }
        }
        if (st == null) GD.PushWarning($"Sound fehlt: {name}");
        _streams[name] = st;
        return st;
    }

    AudioStreamPlayer FreePlayer()
    {
        foreach (var p in _pool) if (!p.Playing) return p;
        // Alle belegt: den ältesten nehmen
        AudioStreamPlayer best = _pool[0];
        foreach (var p in _pool) if (p.GetPlaybackPosition() > best.GetPlaybackPosition()) best = p;
        return best;
    }
}
