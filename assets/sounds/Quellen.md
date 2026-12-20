# Sound-Quellen

Woher jeder Sound im Spiel stammt. Pro Sound eine Zeile: Link, Uploader, Lizenz und wann er geholt wurde.
So lässt sich später belegen, dass alles benutzt werden darf.

Lizenz „Pixabay“ = [Pixabay Content License](https://pixabay.com/service/license-summary/): kostenlos, auch kommerziell,
ohne Namensnennung, bearbeiten erlaubt. Nicht erlaubt: die Sounds unverändert als eigenes Produkt weitergeben.

Lizenz „CC0“ = [Creative Commons 0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) (z. B. auf Freesound): gemeinfrei,
alles erlaubt, auch kommerziell, ohne Namensnennung. Auf Freesound hat jeder Sound seine eigene Lizenz: vor dem Eintragen prüfen,
CC BY braucht eine Namensnennung in den Credits, CC BY-NC ist für ein Spiel, das verkauft wird, nicht erlaubt.

Lizenz „eigen“ = selbst per Code erzeugt mit `tools/make_sounds.py`, keine fremden Rechte. Zum Ändern die Zahlen dort anpassen und `python tools/make_sounds.py` laufen lassen.

## Gesuchte Sounds

| Sound | Wofür | Datei |
|---|---|---|
| **Spiel** | | |
| Aufheben | ein Sound für alles: Flasche, Dose, Kasten und Mülleimer (Tonhöhe im Spiel zufällig leicht variiert) | ✓ `aufheben.wav` |
| Einwerfen | ein „Bing“, sobald der Einwurf-Knopf gedrückt oder ausgelöst wird | ✓ `einwerfen.wav` (Entwurf) |
| Kronkorken gefunden | ein „Pling“; beim neuen Motiv fürs Album gern derselbe, nur etwas höher | ✓ `pling.wav` (Entwurf) |
| Kaufen/Lernen | Upgrade gekauft oder Skill gelernt | ✓ `kaufen.wav` (Entwurf) |
| Geht nicht | Tasche voll, zu wenig Geld oder Kronkorken | ✓ `geht_nicht.wav` (Entwurf) |
| Event/Aktion startet | ein gemeinsamer Fanfaren-Ton für alle Events und Flyer-Aktionen | ✓ `fanfare.wav` (Entwurf) |
| **Oberfläche** | | |
| Klick | alle Knöpfe, Reiter und Popups | ✓ `klick.mp3` |
| Album blättern | Wischen beim Umblättern im Album | ✓ `blaettern.wav` |
| Kalle spricht | kurzes Brabbeln pro Textzeile | ✓ `kalle.wav` (Entwurf) |
| **Hintergrund** | | |
| Musik | ein ruhiger Loop, der auch im Titelbildschirm laufen kann | – |

## Herkunft

| Datei | Wofür im Spiel | Titel | Uploader | Quelle | Lizenz | Eingetragen |
|---|---|---|---|---|---|---|
| `klick.mp3` | Klick (Knöpfe, Reiter, Popups) | ImmersiveControl Button Click Sound | [DenielCZ](https://pixabay.com/users/denielcz-50993549/) | [Pixabay #463065](https://pixabay.com/sound-effects/immersivecontrol-button-click-sound-463065/) | Pixabay | 2026-12-19 |
| `aufheben.wav` | Aufheben (Flasche, Dose, Kasten, Mülleimer) | Item or Material Pickup Pop 1 of 3 | [el_boss](https://freesound.org/people/el_boss/) | [Freesound #665183](https://freesound.org/people/el_boss/sounds/665183/) | CC0 | 2026-12-20 |
| `blaettern.wav` | Album blättern | Woosh_2 | [gulfstreamav](https://freesound.org/people/gulfstreamav/) | [Freesound #842511](https://freesound.org/people/gulfstreamav/sounds/842511/) | CC0 | 2026-12-20 |
| `pling.wav` | Kronkorken gefunden | – | eigen | `tools/make_sounds.py` | eigen | 2026-12-20 |
| `einwerfen.wav` | Einwerfen | – | eigen | `tools/make_sounds.py` | eigen | 2026-12-20 |
| `kaufen.wav` | Kaufen/Lernen | – | eigen | `tools/make_sounds.py` | eigen | 2026-12-20 |
| `geht_nicht.wav` | Geht nicht | – | eigen | `tools/make_sounds.py` | eigen | 2026-12-20 |
| `fanfare.wav` | Event/Aktion startet | – | eigen | `tools/make_sounds.py` | eigen | 2026-12-20 |
| `kalle.wav` | Kalle spricht | – | eigen | `tools/make_sounds.py` | eigen | 2026-12-20 |
