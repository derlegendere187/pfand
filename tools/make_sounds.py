"""
Erzeugt die selbst gebauten Sounds für Pfand (ohne Zusatz-Bibliotheken, nur Python).

    python tools/make_sounds.py

Schreibt nach assets/sounds/: pling.wav, einwerfen.wav, geht_nicht.wav, kaufen.wav, fanfare.wav, kalle.wav.

Damit alles nach einem Guss klingt, nutzen alle Töne dasselbe Instrument (instrument), denselben kleinen
Raumhall (room), dieselbe Tonart (C-Dur) und werden auf dieselbe Lautheit gebracht (write).
Zum Feintunen die Zahlen ändern und neu laufen lassen.
"""
import math
import random
import struct
import wave
from pathlib import Path

RATE = 44100
OUT = Path(__file__).resolve().parent.parent / "assets" / "sounds"

# Tonart C-Dur: die Noten, aus denen alle Melodien gebaut sind
G3, C4, D4, G4, C5, E5, G5, C6, E6, G6, C7 = 196.0, 261.6, 293.7, 392.0, 523.3, 659.3, 784.0, 1046.5, 1318.5, 1568.0, 2093.0


# ---------- Bausteine ----------

def silence(sec):
    return [0.0] * int(sec * RATE)


def mix(*tracks):
    n = max(len(t) for t in tracks)
    return [sum(t[i] for t in tracks if i < len(t)) for i in range(n)]


def at(s, sec):
    """Spur s ab Sekunde sec starten lassen."""
    return silence(sec) + s


def gain(s, g):
    return [x * g for x in s]


def lowpass(s, cutoff):
    rc = 1 / (2 * math.pi * cutoff)
    k = (1 / RATE) / (rc + 1 / RATE)
    out, y = [], 0.0
    for x in s:
        y += k * (x - y)
        out.append(y)
    return out


def highpass(s, cutoff):
    lp = lowpass(s, cutoff)
    return [x - y for x, y in zip(s, lp)]


def noise(sec, decay):
    """Rauschen, das in decay Sekunden abklingt (für Klacken und Rumpeln)."""
    return [random.uniform(-1, 1) * math.exp(-i / (decay * RATE)) for i in range(int(sec * RATE))]


def instrument(freq, sec, decay=8.0, vibrato=0.0):
    """Das eine Instrument für alle Töne: weicher Puls (wie ein kleines Spielzeug-Keyboard) mit etwas
    Dreieck darunter, schneller Anschlag, klingt aus. decay = wie schnell es leiser wird."""
    n = int(sec * RATE)
    out, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        f = freq * (1 + vibrato * math.sin(2 * math.pi * 6 * t))
        phase = (phase + f / RATE) % 1.0
        pulse = 1.0 if phase < 0.25 else -0.33
        tri = 4 * abs(phase - 0.5) - 1
        env = min(1.0, t / 0.004) * math.exp(-decay * t) * min(1.0, (sec - t) / 0.02)
        out.append((0.55 * pulse + 0.45 * tri) * env)
    return lowpass(out, 3200)


def melody(notes, decay=8.0):
    """notes = [(Frequenz, Start, Dauer, Lautstärke)]"""
    return mix(*[at(gain(instrument(f, d, decay), v), t) for f, t, d, v in notes])


def room(s, wet=0.22):
    """Kleiner gemeinsamer Raum: ein paar kurze Echos, damit alle Sounds im selben Raum klingen."""
    taps = [(0.031, 0.55), (0.047, 0.40), (0.071, 0.28), (0.103, 0.17), (0.149, 0.09)]
    tail = int(0.2 * RATE)
    out = s + [0.0] * tail
    dry = list(out)
    for delay, g in taps:
        d = int(delay * RATE)
        for i in range(len(dry) - d):
            out[i + d] += dry[i] * g * wet
    return lowpass(out, 6000)


def write(name, s, loud=0.16):
    """Alle Sounds auf dieselbe Lautheit (RMS der lauten Stelle) bringen, Spitzen begrenzen."""
    win = int(0.05 * RATE)
    energy = max((sum(x * x for x in s[i:i + win]) / win) ** 0.5 for i in range(0, max(1, len(s) - win), win // 2))
    s = [x * loud / (energy or 1) for x in s]
    m = max(abs(x) for x in s)
    if m > 0.9:
        s = [x * 0.9 / m for x in s]
    fade = int(0.003 * RATE)
    for i in range(min(fade, len(s))):
        s[i] *= i / fade
        s[-1 - i] *= i / fade
    # Stille am Ende abschneiden
    end = len(s)
    while end > 1 and abs(s[end - 1]) < 0.004:  # unhörbaren Hall-Rest abschneiden
        end -= 1
    s = s[:end]
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", int(x * 32767)) for x in s))
    print(f"{name}: {len(s) / RATE:.2f} s")


# ---------- Die Sounds ----------

def pling():
    """Kronkorken: zwei schnelle hohe Töne nach oben, mit einem Hauch Metall. Neues Motiv = im Spiel höher."""
    tune = melody([(E6, 0.0, 0.08, 0.7), (C7, 0.06, 0.45, 1.0)], decay=9)
    metal = [0.18 * math.exp(-14 * i / RATE) * math.sin(2 * math.pi * C7 * 2.76 * i / RATE)
             for i in range(int(0.3 * RATE))]
    return room(mix(tune, at(metal, 0.06)))


def hit(modes, sec, click=0.0):
    """Ein Anschlag auf ein festes Teil: abklingende Eigenfrequenzen (Hz, Stärke, Abklingrate) plus etwas Kontakt-Geräusch."""
    n = int(sec * RATE)
    s = [min(1.0, i / (0.0005 * RATE)) * sum(a * math.exp(-d * i / RATE) * math.sin(2 * math.pi * f * i / RATE)
                                              for f, a, d in modes) for i in range(n)]
    if click:
        s = mix(s, gain(highpass(noise(0.006, 0.0015), 2000), click))
    return s


def einwerfen():
    """Einwurf: wie eine alte Registrierkasse. Taste klackt runter, dann ein kleines Glöckchen."""
    key = hit([(1400, 0.6, 90), (2600, 0.3, 130)], 0.05, click=0.4)
    thud = hit([(180, 0.8, 50), (420, 0.4, 70)], 0.1)
    bell = hit([(2350, 0.5, 9), (2350 * 2.76, 0.12, 16)], 0.45)
    return room(mix(gain(key, 0.6), at(gain(thud, 0.7), 0.01), at(gain(bell, 0.45), 0.06)), wet=0.12)


def coin(freq, sec=0.18):
    """Eine Münze, die kurz anschlägt: unharmonische Obertöne, schnell weg."""
    partials = [(1.0, 1.0, 28), (2.41, 0.5, 36), (3.87, 0.3, 45), (5.12, 0.15, 55)]
    return [min(1.0, i / (0.001 * RATE)) * sum(a * math.exp(-d * i / RATE) * math.sin(2 * math.pi * freq * r * i / RATE)
                                                for r, a, d in partials) for i in range(int(sec * RATE))]


def kaufen():
    """Gekauft/gelernt: kurz und sachlich, kein Erfolgs-Jingle. Münzen landen auf dem Tresen: Klack, Kling-kling."""
    thunk = gain(lowpass(noise(0.05, 0.008), 700), 1.3)
    coins = mix(gain(coin(1250), 0.7), at(gain(coin(1480), 0.4), 0.035))
    return room(mix(thunk, lowpass(coins, 2500)), wet=0.1)


def geht_nicht():
    """Fehlton: zwei tiefe Töne nach unten, dumpf."""
    return room(lowpass(melody([(G3, 0.0, 0.12, 1.0), (D4 / 1.5, 0.11, 0.2, 1.0)], decay=10), 1200))


def fanfare():
    """Event startet: ta-ta-ta-taaa, mit Terz darüber und Bass."""
    lead = [(G4, 0.00, 0.11, 0.8), (G4, 0.13, 0.11, 0.8), (G4, 0.26, 0.11, 0.8)]
    out = [melody(lead, decay=6),
           melody([(f * 1.26, t, d, v * 0.5) for f, t, d, v in lead], decay=6),
           at(gain(instrument(C5, 0.6, decay=2.5, vibrato=0.012), 1.0), 0.39),
           at(gain(instrument(E5, 0.6, decay=2.5, vibrato=0.012), 0.55), 0.39),
           melody([(G3, 0.0, 0.11, 0.6), (G3, 0.13, 0.11, 0.6), (G3, 0.26, 0.11, 0.6), (C4, 0.39, 0.6, 0.7)], decay=4)]
    return room(mix(*out))


def kalle():
    """Kalle spricht: Brabbel-Silben mit tiefer, etwas rauer Altmänner-Stimme."""
    random.seed(7)
    vowels = {"a": (700, 1100), "o": (450, 800), "u": (325, 700), "e": (450, 1900)}
    out, t0 = [], 0.0
    for _ in range(7):
        f0 = random.uniform(115, 145)
        sec = random.uniform(0.06, 0.10)
        f1, f2 = vowels[random.choice("aoue")]
        n = int(sec * RATE)
        syl, phase = [], 0.0
        for i in range(n):
            t = i / RATE
            f = f0 * (1 - 0.08 * i / n)
            phase += f / RATE
            v = 0.0
            for h in range(1, 20):
                fh = f * h
                w = math.exp(-((fh - f1) / 180) ** 2) + 0.6 * math.exp(-((fh - f2) / 250) ** 2) + 0.15 / h
                v += w * math.sin(2 * math.pi * phase * h)
            v += random.uniform(-0.15, 0.15)
            env = min(1.0, t / 0.012) * min(1.0, (sec - t) / 0.03)
            syl.append(v * env)
        out = mix(out, at(syl, t0))
        t0 += sec + random.uniform(0.02, 0.05)
    return room(lowpass(out, 3500), wet=0.15)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    # Jeder Sound mit eigenem festem Zufall: ändert man einen, bleiben die anderen genau gleich
    for name, make, loud in [("pling", pling, 0.16), ("einwerfen", einwerfen, 0.16), ("kaufen", kaufen, 0.16),
                             ("geht_nicht", geht_nicht, 0.16), ("fanfare", fanfare, 0.16), ("kalle", kalle, 0.13)]:
        random.seed(name)
        write(name + ".wav", make(), loud)
