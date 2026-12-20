"""
Erzeugt die selbst gebauten Sounds für Pfand (ohne Zusatz-Bibliotheken, nur Python).

    python tools/make_sounds.py

Schreibt nach assets/sounds/: pling.wav, einwerfen.wav, geht_nicht.wav, kaufen.wav, fanfare.wav, kalle.wav.
Zum Feintunen einfach die Zahlen in den Funktionen ändern und neu laufen lassen.
"""
import math
import random
import struct
import wave
from pathlib import Path

RATE = 44100
OUT = Path(__file__).resolve().parent.parent / "assets" / "sounds"


# ---------- Bausteine ----------

def silence(sec):
    return [0.0] * int(sec * RATE)


def tone(freq, sec, wave_fn, attack=0.005, release=0.05, vibrato=0.0, slide=0.0):
    """Ein Ton mit Hüllkurve. slide = Tonhöhe am Ende relativ (z. B. -0.1 = 10 % tiefer)."""
    n = int(sec * RATE)
    out, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        f = freq * (1 + slide * i / n) * (1 + vibrato * math.sin(2 * math.pi * 6 * t))
        phase += f / RATE
        a = min(1.0, t / attack) if attack > 0 else 1.0
        a *= min(1.0, (sec - t) / release) if release > 0 else 1.0
        out.append(wave_fn(phase % 1.0) * a)
    return out


def sine(p):
    return math.sin(2 * math.pi * p)


def square(p, duty=0.5):
    return 1.0 if p < duty else -1.0


def triangle(p):
    return 4 * abs(p - 0.5) - 1


def lowpass(s, cutoff):
    """Einfacher Tiefpass: macht harte Wellen weicher."""
    rc = 1 / (2 * math.pi * cutoff)
    k = (1 / RATE) / (rc + 1 / RATE)
    out, y = [], 0.0
    for x in s:
        y += k * (x - y)
        out.append(y)
    return out


def mix(*tracks):
    n = max(len(t) for t in tracks)
    return [sum(t[i] for t in tracks if i < len(t)) for i in range(n)]


def at(s, sec):
    """Spur s ab Sekunde sec starten lassen."""
    return silence(sec) + s


def gain(s, g):
    return [x * g for x in s]


def write(name, s, peak=0.7):
    m = max(abs(x) for x in s) or 1
    s = [x / m * peak for x in s]
    fade = int(0.003 * RATE)  # kein Knacksen am Anfang/Ende
    for i in range(min(fade, len(s))):
        s[i] *= i / fade
        s[-1 - i] *= i / fade
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", int(x * 32767)) for x in s))
    print(f"{name}: {len(s) / RATE:.2f} s")


# ---------- Die Sounds ----------

def pling():
    """Kronkorken: kleiner Metall-Glockenton. Neues Motiv = im Spiel höher abspielen."""
    f, sec = 1760.0, 0.7
    n = int(sec * RATE)
    # unharmonische Obertöne klingen nach Metall statt nach Flöte
    partials = [(1.0, 1.0, 7), (2.76, 0.45, 11), (5.40, 0.25, 16), (8.93, 0.12, 22)]
    s = []
    for i in range(n):
        t = i / RATE
        s.append(sum(a * math.exp(-d * t) * math.sin(2 * math.pi * f * r * t) for r, a, d in partials))
    tick = [random.uniform(-1, 1) * math.exp(-i / (0.002 * RATE)) * 0.6 for i in range(int(0.01 * RATE))]
    return mix(s, tick)


def einwerfen():
    """Einwurf gedrückt: ein runder, freundlicher „Bing“ wie ein Automat, der bestätigt.
    Weicher und tiefer als der Kronkorken-Pling, damit man beide unterscheiden kann."""
    f, sec = 1046.5, 0.55
    n = int(sec * RATE)
    partials = [(1.0, 1.0, 6), (2.0, 0.35, 9), (3.0, 0.12, 14)]  # harmonisch = runder Ton statt Metall
    s = []
    for i in range(n):
        t = i / RATE
        att = min(1.0, t / 0.004)
        s.append(att * sum(a * math.exp(-d * t) * math.sin(2 * math.pi * f * r * t) for r, a, d in partials))
    return s


def geht_nicht():
    """Fehlton: zwei tiefe, gedämpfte Töne nach unten."""
    sq = lambda p: square(p, 0.5)
    a = tone(196, 0.11, sq, release=0.03)
    b = tone(147, 0.16, sq, release=0.08, slide=-0.05)
    return lowpass(mix(a, at(b, 0.12)), 900)


def kaufen():
    """Gekauft/gelernt: schnelles Dreiklang-Arpeggio nach oben, letzter Ton klingt aus."""
    sq = lambda p: square(p, 0.25)
    notes = [(523.3, 0.0, 0.07), (659.3, 0.06, 0.07), (784.0, 0.12, 0.07), (1046.5, 0.18, 0.30)]
    parts = [at(gain(tone(f, d, sq, release=d * 0.8), 0.6), t) for f, t, d in notes]
    shine = at(gain(tone(2093, 0.25, sine, release=0.22), 0.25), 0.18)
    return lowpass(mix(*parts, shine), 5000)


def fanfare():
    """Event startet: kurze Chiptune-Fanfare (ta-ta-ta-taaa) mit Terz darüber."""
    lead = lambda p: square(p, 0.5)
    harm = lambda p: square(p, 0.25)
    seq = [(392.0, 0.00, 0.10), (392.0, 0.13, 0.10), (392.0, 0.26, 0.10), (523.3, 0.39, 0.55)]
    parts = []
    for f, t, d in seq:
        vib = 0.012 if d > 0.3 else 0.0
        parts.append(at(gain(tone(f, d, lead, release=0.06, vibrato=vib), 0.55), t))
        parts.append(at(gain(tone(f * 1.26, d, harm, release=0.06, vibrato=vib), 0.3), t))
    bass = [at(gain(tone(f / 2, d, triangle, release=0.05), 0.5), t) for f, t, d in seq]
    return lowpass(mix(*parts, *bass), 4000)


def kalle():
    """Kalle spricht: Brabbel-Silben mit tiefer, etwas rauer Altmänner-Stimme."""
    random.seed(7)  # immer dasselbe Ergebnis
    vowels = {  # Formanten (Hz) grob nach a, o, u, e
        "a": (700, 1100), "o": (450, 800), "u": (325, 700), "e": (450, 1900),
    }
    out = []
    t0 = 0.0
    for _ in range(7):
        f0 = random.uniform(115, 145)
        sec = random.uniform(0.06, 0.10)
        f1, f2 = vowels[random.choice("aoue")]
        n = int(sec * RATE)
        syl, phase = [], 0.0
        for i in range(n):
            t = i / RATE
            f = f0 * (1 - 0.08 * i / n)  # Silbe fällt leicht ab
            phase += f / RATE
            # Obertöne des Grundtons, gewichtet nach Nähe zu den Formanten = Vokal-Klang
            v = 0.0
            for h in range(1, 20):
                fh = f * h
                w = math.exp(-((fh - f1) / 180) ** 2) + 0.6 * math.exp(-((fh - f2) / 250) ** 2) + 0.15 / h
                v += w * math.sin(2 * math.pi * phase * h)
            v += random.uniform(-0.15, 0.15)  # etwas Rauheit
            env = min(1.0, t / 0.012) * min(1.0, (sec - t) / 0.03)
            syl.append(v * env)
        out = mix(out, at(syl, t0))
        t0 += sec + random.uniform(0.02, 0.05)
    return lowpass(out, 3500)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    random.seed(1)
    write("pling.wav", pling())
    write("einwerfen.wav", einwerfen())
    write("geht_nicht.wav", geht_nicht(), peak=0.4)  # Rechteckwelle ist bei gleichem Spitzenpegel viel lauter
    write("kaufen.wav", kaufen())
    write("fanfare.wav", fanfare())
    write("kalle.wav", kalle())
