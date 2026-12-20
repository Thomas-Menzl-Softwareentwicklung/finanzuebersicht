---
name: testflight-build
description: Use when a Finanzübersicht build should go to TestFlight or App Store Connect (ASC) for iOS and macOS, e.g. "mach einen Build für TestFlight", "lade den aktuellen Stand nach ASC hoch", "neue Version zum Testen", when a Store build fails while building, signing or uploading, or when a test checklist for a TestFlight build is wanted. Not for submitting a version to Apple review.
---

# TestFlight-Build

Die Skripte bauen einen gepushten Commit auf dem MacBook Air, signieren auf dem iMac und laden iOS und macOS zu TestFlight hoch. Nimm immer die Skripte und setze die Schritte nicht von Hand neu zusammen: Jede Prüfung darin steht für einen Fehler, der schon einmal passiert ist.

## Ablauf

1. **Stand klären.** Standard ist `origin/develop`. Sind Änderungen, die in den Build sollen, noch in offenen PRs (`gh pr list`)? Dann erst fragen.
2. **Bauen**, im Hintergrund, es dauert mehrere Minuten:
   ```bash
   bash .claude/skills/testflight-build/scripts/build.sh            # oder: build.sh origin/<branch>
   ```
   Fertig ist der Build nur bei `READY: <Version>`. Bei `FAILED` die Ursache beheben, nicht die Prüfung umgehen.
3. **Ansehen:** den Simulator-Screenshot `~/dev/finanzuebersicht-testflight/current/sim.png` öffnen. Die App muss sichtbar sein, nicht nur laufen.
4. **Hochladen**, wenn Thomas den Upload für diesen Build verlangt oder bestätigt hat. „Bau mal“ allein reicht nicht, dann nach Schritt 3 fragen.
   ```bash
   bash .claude/skills/testflight-build/scripts/upload.sh
   ```
   Fertig ist er nur bei `DONE: … VALID`. Nach einem Abbruch einfach erneut starten, fertige Plattformen werden übersprungen.
5. **Testliste** anlegen (siehe unten).
6. **Melden:** Version, Commit, was seit dem letzten Build neu ist, Link zur Testliste. Dazu immer: Der Build ist keiner Version zugeordnet und nicht eingereicht.

Zuordnen und Einreichen gehören nicht zu diesem Skill. Davor ist `fastlane release_check` Pflicht (`docs/APP_STORE.md` §4a).

## Testliste

Thomas will abhaken können. Checkboxen im Chat gehen nicht, deshalb ein Claude-Docs-Dokument mit `- [ ]`-Punkten, Titel „Testliste TestFlight <Version>“.

- Grundlage: `git log <Commit des letzten Uploads>..<Commit>`. Der letzte Upload steht in `~/dev/finanzuebersicht-testflight/uploads.log` (vorletzte Zeile, nachdem der neue eingetragen ist).
- Ein Punkt = eine Handlung und das erwartete Ergebnis, mit den Begriffen aus der App.
- Reihenfolge: Update und Sync, neue Funktionen, Fehlerbehebungen, zuletzt ohne Pro. Gerät dazuschreiben, wenn es nur dort geht (iPhone, iPad, Mac).
- Nur was sich geändert hat, plus „Update über die vorhandene Version: alle Daten da“.

## Wenn etwas scheitert

| Meldung | Ursache und Lösung |
|---|---|
| `version X is already released` | Die TestFlight-Reihe ist geschlossen. `version.json` erhöhen, vorher fragen. |
| `build host air unreachable` | Das Air schläft oder ist aus. Thomas bitten, es aufzuwecken. |
| `not pushed` | Erst pushen. Uncommittete Änderungen kommen nie in den Build. |
| `tests` | `current/logs/tests.log` lesen. Nur bei Verdacht auf einen sporadischen Fehler die Suite im Ordner `current/src` mehrfach wiederholen, dann neu bauen und den Test in der Meldung nennen. |
| `does not carry the stamp` | Das Bundle stammt nicht aus diesem Commit. Neu bauen, nicht hochladen. |
| `certificate missing`, `profile missing` | In Xcode auf dem iMac anmelden und Profile laden. Das macht Thomas. |
| `Mac package is empty` | Der Name des Bundles muss NFD sein, siehe `build.sh`. |
| `start test` | `current/logs/remote-smoke.log` lesen. Nicht hochladen. |
| Signieren über SSH: `errSecInternalComponent` | Der Schlüsselbund des Air ist gesperrt. Deshalb wird nur auf dem iMac signiert. |
| Upload: Build-Nummer schon vergeben | Die Nummer kommt aus der Git-Höhe. Es braucht einen neuen Commit. |

## Gut zu wissen

- Store-Builds laufen nur auf dem Air: Der iMac ist ein Intel-Mac ohne passendes Xcode. Dafür prüft er den Start auf Intel.
- Die App aus einem unsignierten Build nie direkt starten. Ohne umgeleitetes `HOME` öffnet sie die echten Finanzdaten und bucht fällige Daueraufträge.
- Für `release_check` liegen IPA und PKG in `~/dev/finanzuebersicht-testflight/current/`. Der nächste `build.sh`-Lauf ersetzt den Ordner.
- Anderer Build-Rechner: `BUILD_HOST=<ssh-alias>`. Anderer Simulator: `SIM_UDID` in `remote-smoke.sh`.
