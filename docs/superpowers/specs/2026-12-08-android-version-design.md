# Android-Version – Design

Stand: 2026-12-08. Status: Entwurf zur Freigabe. Technische Basis ist `develop` (.NET 10, Version 1.28), nicht der .NET-11-Testzweig.

Mit **[V]** markierte Punkte sind technische Vorschläge dieses Dokuments. Die übrigen Festlegungen stammen aus dem Chat.

## Ziel

Finanzübersicht soll neue Kunden erreichen, die Android nutzen. Parallele Nutzung auf iOS und Android ist kein Ziel.

**Erfolg:** Die App ist öffentlich im Play Store, Pro lässt sich kaufen, und die Apple-Releases laufen unverändert weiter.

**Nicht-Ziele**

- Cloud-Sync und Sync-Abo auf Android
- Übertragung von Pro-Käufen zwischen Apple und Google
- eigenes Kontosystem oder eigener Server
- Widget, Monatsrückblick-Benachrichtigung und optimiertes Tablet-Layout in der ersten Version **[V]**

**Darf nicht passieren**

- Apple-Builds brauchen plötzlich Android-Werkzeuge oder brechen durch das neue Target.
- Nutzer verlieren Daten bei Update oder Gerätewechsel.
- Die App bewirbt auf Android Funktionen, die es dort nicht gibt.

## Ansätze

| Ansatz | Bewertung |
|---|---|
| **A: Beta, dann öffentlicher Start mit Pro** | **Gewählt.** Frühes Feedback von echten Geräten, überschaubarer Aufwand |
| B: Erst alles gratis, Pro später | Schnellster Start, aber nachträgliche Sperren verärgern Nutzer |
| C: Start erst mit Widget | Näher am iPhone-Umfang, aber späteres Feedback |

Es bleibt bei einem Repo und einem MAUI-Projekt. Ein eigener Android-Zweig oder eine native Neuentwicklung würde jede Änderung verdoppeln.

## Produktumfang

- **Free:** gleiche Grenzen wie bei Apple (3 Konten, 8 Daueraufträge, 1 Sparziel, 3 Vorlagen).
- **Pro:** Einmalkauf zum gleichen Preis wie bei Apple. Hebt die Grenzen auf und schaltet CSV-Import, Cashflow und die übrigen in 1.28 enthaltenen Pro-Funktionen frei, außer dem Widget.
- **Sprachen:** Deutsch, Englisch, Spanisch, Französisch.
- **Gerätewechsel:** über Backup und Restore.
- **Danach zuerst:** Widget für Schnellausgaben, dann Benachrichtigungen.

## Versionierung

- Sichtbare Version für alle Plattformen aus `version.json`. Android beginnt mit der dann aktuellen Version und darf Versionen überspringen.
- Apple behält `BuildVersionSimple` (z. B. `1.30.4`).
- Android braucht eine Ganzzahl: `Major × 10.000.000 + Minor × 10.000 + Git-Höhe`, also `1.30.4` → `10300004`. Der Build bricht ab, wenn Minor über 999 oder die Git-Höhe über 9.999 liegt. **[V]**
- Das Target `SetMauiVersionFromNBGV` bekommt dafür einen Android-Zweig und muss vor der Manifest-Erzeugung laufen.
- Play-Uploads kommen immer vom selben Branch wie die Apple-Releases, damit Build-Nummern nicht kollidieren.
- Hotfix nur für Android: gleiche sichtbare Version, höhere Build-Nummer.
- Tags: `v1.30` wie bisher, zusätzlich `android-v1.30.4`.

## Technik

**Projekt**

- `net10.0-android` wird nur mit `-p:EnableAndroid=true` aktiv. **[V]**
- Application-ID `de.thomasmenzl.finanzuebersicht`. Sie ist nach dem ersten Play-Upload nicht mehr änderbar.
- Ziel-API 36, Mindestversion Android 8 (API 26). **[V]**
- Neu: `Platforms/Android` mit Manifest, `MainActivity` und `MainApplication`.

**Anpassungen**

| Bereich | Heute | Android |
|---|---|---|
| Käufe | `StoreKitBillingService` | `PlayBillingService` hinter `IStoreBillingService`, Play Billing 8 oder neuer. Nur das Pro-Produkt abfragen, Käufe bestätigen (sonst erstattet Google automatisch), ausstehende Zahlungen nicht freischalten |
| App-Sperre | `LAContext` | AndroidX Biometric mit Geräte-PIN als Ersatz. Zeitmessung über `SystemClock.ElapsedRealtime`, damit Gerätschlaf mitzählt |
| App-Vorschau | native Abdeckung | ab Android 13 Vorschau deaktivieren, davor `FLAG_SECURE` (verhindert dort auch Screenshots) **[V]** |
| Speicherort | Ordnerwahl | ausblenden; Daten liegen im privaten App-Speicher |
| Backup, CSV | CommunityToolkit, MAUI | Systemdialoge verwenden und Rückgabepfade prüfen |
| Formulare | iOS-Sheets | normale modale Seiten; Zurück-Taste darf Eingaben nicht unbemerkt verwerfen |
| Beträge | iOS-Tastatur mit Minus | eigene Lösung, da Zahlentastaturen das Minus nicht immer anbieten |
| Benachrichtigungen | Apple-Implementierung | vorhandene `Unavailable`-Variante; Einstellung ausblenden |

**Texte:** Im Store-Build ohne Sync zeigt `LicenseViewModel` heute „Cloud-Sync: kommt später“. Auf Android muss die Sync-Zeile entfallen. Hinweise auf Apple-ID, App Store, iCloud und Widget werden ersetzt oder ausgeblendet, in allen vier Sprachen.

**Automatisches Google-Backup:** Cloud-Sicherung aus, direkte Übertragung von Gerät zu Gerät an. So bleibt die Aussage „Daten bleiben auf deinem Gerät“ richtig. Kehrseite: Wer sein Gerät verliert und kein eigenes Backup hat, verliert die Daten. Das Onboarding weist darauf hin. **[V]**

## Testen ohne eigenes Android-Gerät

Entwicklung und erste Abnahme laufen im Emulator.

**Ort:** iMac (Intel i7, 64 GB RAM, am 2026-12-08 rund 54 GB frei), mit x86_64-Emulator-Images.

Das Android-Setup wird vom Apple-Setup getrennt **[V]**: eigenes .NET-10-SDK samt Android-Workload in `~/.dotnet-android`, eigenes JDK und Android SDK im Benutzerordner. Umgebungsvariablen werden nur im Android-Build-Skript gesetzt. Das System-.NET mit dem fixierten Apple-Workload-Stand, Java 8 und `~/.dotnet11` bleiben unverändert. Kein `sudo` und kein `dotnet workload update` im System-SDK. Nach der Installation bestätigt ein iOS-Build, dass nichts verändert wurde. Builds laufen zusätzlich auf GitHub unter Linux.

| Prüfung | Emulator | Echtes Gerät |
|---|---|---|
| Oberfläche, Navigation, Dark Mode, Sprachen | ja | Stichprobe in der Beta |
| Daten, Backup, CSV, Update | ja | Stichprobe in der Beta |
| App-Sperre | simulierter Fingerabdruck und PIN | in der Beta |
| Pro-Kauf | Versuch mit Play-Store-Image; nicht offiziell bestätigt | **Pflicht vor dem Start** |
| Hersteller-Tastaturen (z. B. Samsung), Tempo, Scrollen | nein | **Pflicht vor dem Start** |

Emulator-Matrix: Android 8, 13 und 16, dazu eine kleine Displaygröße und große Schrift. **[V]**

**Vor dem öffentlichen Start wird ein echtes Gerät gebraucht**, vor allem für den Pro-Kauf. Ein geliehenes oder günstiges gebrauchtes Gerät genügt. Googles formaler Gerätenachweis ist nur für neue private Konten beschrieben ([Google](https://support.google.com/googleplay/android-developer/answer/14316361?hl=en)).

## Play-Konto

Geplant ist ein **Organisationskonto**, kein privates. Damit soll der Pflichttest mit 12 Testern über 14 Tage entfallen.

- Voraussetzung sind eine D-U-N-S-Nummer (kostenlos, laut Google bis zu 30 Tage) sowie Ausweis und offizielles Firmendokument ([Google](https://support.google.com/googleplay/android-developer/answer/13628312?hl=en)).
- **Offenes Risiko:** Ob Google das Unternehmen in seiner Rechtsform akzeptiert, ist nicht bestätigt, falls es ein Einzelunternehmen ist.
- Google verlangt für Finanzprodukte und -dienstleistungen ein Organisationskonto ([Google](https://support.google.com/googleplay/android-developer/answer/10788890?hl=en)). Ob ein reines Haushaltsbuch darunter fällt, ist nicht eindeutig.
- Thomas beantragt die D-U-N-S-Nummer sofort. Nach dem Machbarkeitstest beginnt die größere Arbeit erst, wenn das Konto bestätigt ist. **[V]**
- Wird das Konto abgelehnt, pausiert das Projekt und der Weg wird neu entschieden.

## Ablauf

1. **Machbarkeit:** App baut und startet im Emulator, Buchung anlegen und nach Neustart wiederfinden. Danach entscheiden, ob es weitergeht.
2. **Oberfläche:** alle Seiten auf Android bedienbar, Zurück-Taste, randlose Darstellung, TalkBack.
3. **Plattformfunktionen:** App-Sperre, Dateien, Texte, Play Billing.
4. **Beta Teil 1:** Build mit `AppDistribution=Direct`, alle lokalen Funktionen frei.
5. **Beta Teil 2:** Build mit `AppDistribution=Store`, Free-Grenzen und Testkäufe. Vorhandene Daten über den Grenzen bleiben erhalten.
6. **Öffentlicher Start:** gestaffelt, zunächst für einen Teil der Nutzer.

Zwischen Schritt 1 und 2 steht die Bestätigung des Organisationskontos. Die Beta läuft freiwillig und ohne Mindestzahl: zuerst interner Test, dann offener Test im Play Store. **[V]**

Für den Store nötig: Upload-Schlüssel mit sicherer Kopie, Angaben zur Datensicherheit, Finanz-Erklärung, angepasste Datenschutzseite, Texte und Android-Screenshots in vier Sprachen.

## Abnahme vor dem öffentlichen Start

- Bestehende Tests sowie iOS- und Mac-Store-Builds sind grün, ohne Android-Werkzeuge.
- Update über eine ältere Beta erhält alle Daten.
- Ein auf dem iPhone erstelltes Backup lässt sich auf Android einspielen oder wird verständlich abgelehnt.
- Kauf, Abbruch, ausstehende Zahlung, Wiederherstellung und Erstattung sind auf einem echten Gerät geprüft.
- App-Sperre und Betragseingabe funktionieren auf mindestens einem Samsung- und einem weiteren Gerät (eigenes, geliehenes oder aus der Beta).
- Kein Text auf Android erwähnt iCloud, Apple-ID, App Store, Sync oder Widget.

## Offen für die Umsetzung

Aufteilung der Klassen, Wahl des Billing-Pakets, genaue Gestaltung der Formulare sowie Emulator-Skripte legt der Umsetzungsplan fest.
