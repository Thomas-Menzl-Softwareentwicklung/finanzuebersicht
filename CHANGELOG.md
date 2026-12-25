# Änderungsverlauf

## [Unreleased]

### Hinzugefügt

- Kategorien: „Eigene Farbe“ öffnet den Farbwähler des Systems, zusätzlich zu den zehn festen Farben

### Geändert

- Umschalter in Dashboard, Verwaltung und Planung sind jetzt die nativen Bedienelemente des Systems und werden von VoiceOver richtig vorgelesen

### Behoben

- Kategorie bearbeiten: Die Seite hieß „Neue Kategorie“

## [1.31.1] - 2026-12-24

Diese Version bringt nur für Windows Neues.

### Behoben

- Windows: Nach dem Speichern oder Löschen erschien „Fehler beim Speichern“, obwohl alles gespeichert war; ein zweiter Versuch konnte doppelte Einträge anlegen. Die Bestätigung mit „Rückgängig“ wird jetzt im Fenster angezeigt

## [1.31] - 2026-12-24

Diese Version bringt nur für Windows Neues. Der Windows-Build ist kaum auf echten Geräten getestet, Rückmeldungen sind sehr willkommen.

### Hinzugefügt

- Windows: Hinweis zum Teststand und „Rückmeldung senden“ in den Einstellungen

### Geändert

- Windows: gleiches Layout wie auf dem Mac mit Seitenleiste, Buchungstabelle, Inspector und Symbolleiste (#392)
- Windows: Käufe, iCloud-Sync, Mitteilungen, App-Sperre und Erinnerungen an Kündigungsfristen werden nicht mehr angezeigt, weil es sie dort nicht gibt

### Behoben

- Windows: Die Transaktionsliste blieb seit 1.30 leer
- Windows: „Planung“ schneidet die Spalte „Nächste 30 Tage“ nicht mehr ab

## [1.30] - 2026-12-22

### Hinzugefügt

- Suche in Listen: Kategorien, Konten, Daueraufträge und Sparziele; ⌘F auf dem Mac springt in das Suchfeld der Seite (#479)
- Vorlagen stehen direkt im Dialog „Neue Transaktion“ (#477)
- Export für die Steuer: Transaktionen als CSV nach Zeitraum, Konto und Kategorie, mit Summen pro Kategorie (Pro, #480, #482, #483)

### Geändert

- Sparziele zeigen den Fortschritt als Ring (#478)
- Technische Basis: .NET 11 und MAUI 11 (#445)

## [1.29] - 2026-12-19

### Hinzugefügt

- Daueraufträge: Vertrag mit Laufzeit, Kündigungsfrist, Verlängerung und letztem Kündigungstag (Pro, #461, #462)
- Daueraufträge: Preisverlauf; Planung → Fixkosten zeigt Hinweise zu Preiserhöhungen, Kündigungsfristen und anstehenden Jahreszahlungen (Pro, #463)
- Widgets für iPhone und iPad: Frei verfügbar, Sparziel, Budget-Tempo und Sperrbildschirm; Zahlen lassen sich auf dem Sperrbildschirm ausblenden (Pro, #464, #465)
- Mitteilungen: fällige Daueraufträge und variable Beträge (kostenlos), Kündigungsfristen (Pro); ab Werk aus, einschaltbar in den Einstellungen und in der Einrichtung (#466)
- Monatsrückblick: „Aufgefallen“ mit größter Ausgabe, gestiegenen Preisen und Kategorien über dem Üblichen (Pro, #467)
- Gelegentliche Bitte um eine Bewertung im App Store (#458)

### Geändert

- iCloud-Sync: neue Datenversion; Geräte mit 1.28 oder älter pausieren den Sync, bis sie aktualisiert sind (#461)

### Behoben

- „Frei verfügbar“: offene Termine wöchentlicher Daueraufträge werden nicht mehr von gebuchten verdeckt (#474)
- iCloud-Sync: Löschungen während einer Pause werden nach dem Update nachgereicht (#474)
- Buchung bearbeiten: ein geändertes Konto wird gespeichert; Auswahlfelder springen auf dem iPhone nicht mehr zurück; beim schnellen Wechsel vermischen sich keine Buchungen (#474)
- Französisch: zwei Hinweistexte verwenden jetzt „vous“
- Englisch: App-Name in Titelleiste und „About“ mit Umlaut
- Spanisch: Knopf zum Teilen im Monatsrückblick ist auf dem iPhone nicht mehr abgeschnitten
- Französisch: Texte in der Widget-Galerie siezen wie der Rest der App

## [1.28] - 2026-12-10

### Hinzugefügt

- Dashboard: „Frei verfügbar“ mit Tempo-Strich, berechnet aus Budgets und Daueraufträgen (#451)
- Dashboard: Kategorie-Donut auch auf dem iPhone, Einnahmen und Ausgaben der letzten 6 Monate, Kennzahlen Gespart, Ø Ausgaben und bester Monat (#452)
- Monatsrückblick mit Sparquote, Budgets, Sparzielen und Kategorien im Vergleich zum Vormonat, als Bild teilbar; Mitteilung am 1. des Monats auf Wunsch (#449)
- Planung: Umschalter Daueraufträge, Fixkosten und Cashflow; Fixkosten pro Monat und Jahr mit Aufteilung nach Kategorie (#450)
- Pro-Übersicht mit allen Pro-Funktionen und Preis aus dem App Store, ersetzt die Meldungen „erfordert Pro“ (#447)

### Geändert

- Einstellungen als Übersicht mit Unterseiten (#446)
- Cashflow zeigt im Free-Tarif eine Pro-Karte (#447)

### Behoben

- iOS-Debug-Builds auf dem Gerät stürzen beim Start der iCloud-Synchronisierung nicht mehr ab (#448)

## [1.27] - 2026-12-03

### Hinzugefügt

- Mac: feste Seitenleiste statt Tab-Leiste (#354): Dashboard, Transaktionen, Daueraufträge, Sparziele; darunter Konten mit Saldo und Gesamtsaldo; unten Verwaltung und Einstellungen. ⌘1–⌘5 und „Gehe zu“ bleiben
- Transaktionen: Monatsvergleich über der Liste: Ausgaben des Monats, Veränderung zum Vormonat in Prozent und Mini-Balken; berücksichtigt den Kontofilter
- Mac: Transaktionen mit Spalten Datum, Titel, Kategorie, Konto und Betrag im Look der Tageskarten; nach Datum sortiert mit Tageskopf und Tagessumme, nach anderen Spalten als durchgehende Liste. Klick auf einen Spaltenkopf sortiert (erneuter Klick dreht die Richtung), Einfachklick wählt eine Zeile aus, Doppelklick öffnet sie
- Mac: Inspector rechts neben den Transaktionen: die ausgewählte Buchung direkt bearbeiten, mit ⌘S oder „Speichern“ sichern, „Zurücksetzen“ verwirft Änderungen, „Löschen“ entfernt sie. Umbuchungen zeigen einen Hinweis
- Mac: Klick auf ein Konto in der Seitenleiste nimmt es in den Transaktionsfilter auf oder wieder heraus; mehrere Konten lassen sich kombinieren (Monatsvergleich inklusive). Klick auf „Gesamtsaldo“ oder das ✕ am Konto-Chip zeigt wieder alle Konten. Rechtsklick auf ein Konto öffnet es zum Bearbeiten
- Mac: Seitenleiste lässt sich mit ⌃⌘S oder dem Pfeil oben einklappen, dann sind nur die Icons zu sehen; die Einstellung bleibt erhalten
- Mac: Rückfrage beim Wechsel der Auswahl, wenn der Inspector ungespeicherte Änderungen hat (Speichern oder Verwerfen)
- Mac: Suche, Filter und „Gesamt“ zeigen ihre Treffer in derselben Tabelle wie der Monat, mit Sortierung, Tagesblöcken und Inspector
- Mac: Bereich „Planung“ statt „Daueraufträge“: links die Daueraufträge, rechts der Cashflow der nächsten 30 Tage
- iPhone/iPad: Rückfrage beim Verlassen einer bearbeiteten Buchung mit ungespeicherten Änderungen (Speichern oder Verwerfen), auch beim Zurückwischen oder Tab-Wechsel
- iPhone/iPad: Tab „Planung“ statt „Daueraufträge“, oben umschaltbar zwischen Daueraufträgen und Cashflow der nächsten 30 Tage (Auswahl bleibt erhalten)
- Dashboard: Zeile „Kontenübersicht“ ab zwei Konten immer sichtbar (aufklappbar); Tipp auf ein Konto öffnet die Buchungen dieses Kontos, Chip mit ✕ hebt den Filter auf (wie die Mac-Seitenleiste)
- iPad: Seitenleiste wie am Mac (im Hochformat nur Icons), Transaktionen als sortierbare Tabelle mit Inspector rechts, „Planung“ zweispaltig

### Behoben

- Dashboard: neu angelegte, umbenannte oder archivierte Konten erscheinen sofort im Kontofilter, nicht erst nach einem Neustart

### Geändert

- Transaktionen: Tageskopf mit Wochentag und Tagessumme (ohne Umbuchungen); zweite Zeile zeigt Kategorie, Konto (ab zwei Konten) und „Dauerauftrag“
- Transaktionen: Ausgaben in normaler Textfarbe, Einnahmen grün, Umbuchungen grau; Rot bleibt Warnungen vorbehalten

## [1.25] - Unreleased

### Hinzugefügt

- Einstellungen → Sprache: Hinweis und Mail-Link für weitere Sprachen auf Anfrage (#349)
- Import: Kategorie-Vorschläge zeigen ihre Quelle; gleiche Zahlungspartner lassen sich gemeinsam kategorisieren
- Variable Daueraufträge: zuletzt bestätigter Betrag als Vorschlag, Cashflow-Vorschau markiert die Schätzung

### Behoben

- Währungsanzeige: Registrierungen für die Aktualisierung offener Ansichten gehen bei parallelen Zugriffen nicht mehr verloren.
- Variable Daueraufträge bleiben beim Speichern und bei App-Start/Fortsetzen bis zur Betragsbestätigung offen; Schätzbeträge werden nicht automatisch gebucht.
- Konten: Anfangssaldo und Ist-Saldo akzeptieren negative Beträge (Dezimalblock ohne Minuszeichen)

### Geändert

- Neues App-Icon (F+€ Markenzeichen): Light / Dark / Tinted auf iOS; Splash und Einstellungen → Über zeigen die Marke
- Mac Catalyst Mindestversion 17.0 (macOS 14 Sonoma oder neuer); iOS bleibt bei 15.0
- Versionsbasis `1.25` (Nerdbank.GitVersioning) — TestFlight / Mac App Store, weil `1.25` in App Store Connect angelegt ist

## [1.23] - 2026-10-08

### Hinzugefügt

- Mac Catalyst Desktop-UX Welle 1 (#350–#353): Toolbar statt FAB, Rechtsklick-Kontextmenüs, zentrierte Anlege-Dialoge, volle Fensterbreite mit Seiten-Padding, Toolbar-Aktualisieren
- Native macOS-Menüleiste: **Aktionen** (seitenbezogen, mit ⌘-Shortcuts), **Gehe zu** (⌘1–⌘5), **Suchen** (⌘F), **Einstellungen…**; Document/Format-Ballast entfernt
- Desktop-Zeilenaktionen (Duplizieren/Löschen/Toggle) als kompakte Icons neben dem Betrag
- Mac-Quickwins: Menü **Gehe zu** (⌘1–⌘5) zusätzlich zur TabBar, Doppelklick öffnet Detail, Zeilen-Hover, Esc schließt Anlege-Dialog, ⌘F fokussiert die Transaktionssuche
- `DesktopChrome` / `DesktopContentHost` als schmale Desktop-Chrome-Schicht (Windows später anschließbar)

### Geändert

- Versionsbasis `1.23` (Nerdbank.GitVersioning) — geplanter **macOS-only** Store-Upload; iOS bleibt bei 1.22 im App Store
- Create-UX: Mac-Anlegen als FormSheet-Dialog statt Bottom-Sheet (`docs/CREATE_UX.md`)

### Behoben / Mac-Polish

- Aktionen-Menü wird auf Settings/Detail/Import geleert (keine hängenden ⌘N/⌘I vom vorherigen Tab)
- Mac-Fensterminimum 960×640 (Default 1200×800); Create-Dialog fokussiert das erste Eingabefeld
- Widget-Shortcuts und ▼-Scroll-Hinweise nur noch auf dem iPhone
- Esc schließt Mac-Anlege-Dialoge auch bei fokussiertem Textfeld (nicht nur Fokus weg / Piepton)
- Desktop-Zeilen-Hover: Tint wird beim Verlassen wieder entfernt; Kontrast zu Karten-/Seitenhintergrund
- Mac-Menü Aktionen/Einstellungen lokalisiert; Gehe-zu/Toolbar-Texte nach Sprachwechsel neu gebaut; Settings leert Aktionen defensiv

### Geplant (nicht in 1.23)

- Sidebar-Navigation und Tastaturkürzel (#354) — Welle 2 nach Review

## [1.22] - 2026-10-04

### Hinzugefügt

- Generischer CSV-Import mit Spaltenzuordnung (#360): Profile-Fingerprint, Mapping-UI, Remap aus der Vorschau; DKB als Built-in-Profil
- CSV-Import-Profile synchronisieren über CloudKit Sync

### Geändert

- Versionsbasis `1.22` (Nerdbank.GitVersioning)
- Mac Catalyst Store/TestFlight: Start-Fixes für Apple Silicon und Intel (Universal)

### Behoben

- Mac Store: Datei-Dialog hing beim CSV-Import (Sandbox-Entitlements)

## [1.21] - Unreleased

### Hinzugefügt

- CloudKit-Sync MVP zwischen Apple-Geräten (#243): private Zone, Last-Write-Wins, Tombstones, iCloud-Sync in den Einstellungen (Store + Sync-IAP); QA iPhone → iPad → iMac

### Geändert

- Versionsbasis `1.21` (Nerdbank.GitVersioning) — TestFlight/ASC, weil `1.20` im Store liegt
- Store-Beschreibung: Link auf Apple-Standard-EULA (Guideline 3.1.2); Einstellungen → Lizenz öffnet Datenschutz und Nutzungsbedingungen

## [1.20] - 2026-08-12

### Hinzugefügt

- Create-UX: kontextsensitiver FAB öffnet Modal-Sheets (`CreateFormModalService`) für Kategorie, Konto, Sparziel, Dauerauftrag, Transaktion, Umbuchung und Schnell
- Transaktionen-Liste: Monats-Chips, Tageskarten und durchsuchbare Gesamt-Ansicht
- Architektur-Fundament (Milestone 24): `UseCaseResult`, Import-/Backup-Use-Cases, VM-Splits, `IAppEvents`, Shell-Tab-Routes, CollectionView-Virtualisierung, Sync-Prep (`ExternalId`/`Source`/`UpdatedAt`)
- iOS Quick-Expense-Widget (Pro) + In-App Schnell (Free) auf allen Targets

### Geändert

- Versionsbasis `1.20` (Nerdbank.GitVersioning)
- Betragseingaben akzeptieren Komma und Punkt unabhängig von App-Sprache vs. System-Tastatur (`FlexibleAmountParser`)
- Legacy `FormSheetPopup` / `CreateFormCard` entfernt

### Behoben

- Schnell-Buchung: ungültiger Betrag bei englischer UI und Komma-Tastatur

## [1.19] - 2026-07-17

### Hinzugefügt

- Einheitliches Anlegen (#265): Inline-Panel (`CreateFormCard`) für Konten und Sparziele
- Sheet-Anlegen (`FormSheetPopup`) für Kategorien und Daueraufträge
- Doku: `docs/CREATE_UX.md`

### Geändert

- Recurring-Schedule-Logik konsolidiert; Repository-Zugriffe in Use Cases (#275)
- Microsoft.Maui.Controls 10.0.80, Nerdbank.GitVersioning, Test-SDK
- Create-UX: Anlegen nach UIScene-Stabilisierung wieder über Detail-Pages; Soll (kontextsensitiver FAB + Bottom-Sheet) in `docs/CREATE_UX.md`

### Behoben

- Systemkonten: Löschen-Aktion ausgeblendet, Zeilen weiter bearbeitbar (#277)
- Dauerauftrag-`OccursOnDate` berücksichtigt Shift-Ausnahmen korrekt
- NSubstitute-6-kompatible Test-Matcher (#282)

## [1.18] - 2026-06-29

### Hinzugefügt

- Dashboard: Zwei-Zonen-Layout mit Hero-Saldo, Monats-KPIs und einer Analytics-Karte (Monat/Jahr)
- Donut-Chart mit Kategorie-Legende (Betrag und Prozent nebeneinander)
- Optionale kompakte Insight-Zeilen (Konten, Budget-Warnung, 30-Tage-Prognose)

### Geändert

- README-Dashboard-Screenshots für das neue Layout

### Behoben

- Kategorie-Prozente in der Monatsansicht (zeigten zuvor 0 %)
- Dauerauftrag-Hinweis: Chevron bleibt zum Auf- und Zuklappen sichtbar
- Mac Catalyst: Einstellungen stabil, App bleibt nach Fenster-Schließen aktiv, Release-Icons im Build

## [1.17] - 2026-06-21

### Hinzugefügt

- Barrierefreiheit: Chart-Text-Zusammenfassungen und VoiceOver-Labels für Listenzeilen (#235, #237)
- SelectionField A11y und Scroll-Hinweise auf Detailseiten (#239)
- Verwaltung-Segment als Button-Toggle; Währungsanzeige zur Laufzeit (`CurrencyRefreshRegistry`)
- Dashboard: einheitliche Kacheln, aufklappbare Monats-/Jahres-Sektionen
- Verwaltung: Kategorien und Konten im Sparziele-Kartenstil

### Behoben

- Review-Follow-ups v1.17 (Währung, Transaktions-A11y)
- `LoadKategorien`-Command ohne bool-Parameter (CI/RelayCommand)
- Prognose-Kachel ohne leeres Aufklappen

## [1.16] - 2026-06-20

### Hinzugefügt

- Anzeige-Währung (EUR/USD/GBP/CHF) in Einstellungen und Onboarding, getrennt von UI-Sprache (#253)
- `IDisplayCurrencyService` und `App.CurrencyChanged` für sofortige Betrags-Aktualisierung
- Lokalisierung von Seitentiteln und Enum-Labels (Kontotyp, Transaktionstyp) (#234)
- Verwaltung: Dashboard-Segment Kategorien/Konten mit klarerem Tab-Titel (#236)
- Dashboard Runde 2: Summary oben, einklappbare Sekundärbereiche (#252)
- Einheitliche Tab-Icons in Empty States statt Emoji (#240)

### Geändert

- Hardcoded XAML-Farben durch zentrale `Colors.xaml`-Tokens ersetzt (#254)
- Transaktionen: beschriftete Buttons „Filter“ / „Umbuchen“ statt Emoji (#238)
- Debug-Build installiert nach `~/Applications` (macOS 26+ Dev-Signatur)

### Behoben

- Fällige Daueraufträge im Dashboard standardmäßig aufgeklappt
- Währungswechsel aktualisiert Salden (Konto-Detail) und Import-Beträge ohne Seitenwechsel

## [1.15] - 2026-06-20

### Hinzugefügt

- Sparziel-Detailseite: bearbeiten, löschen, Beitrag buchen (#230)
- Dashboard-Karte „Nächste 30 Tage“ für Cashflow-Vorschau (#231)
- Kompaktere Dauerauftrag-Aktionen auf dem Dashboard (#232)
- Dashboard Summary-Karte und einklappbare Budget-/Jahresabschnitte (#233)
- Fällige Daueraufträge mit 7-Tage-Vorschau und lokalisierten Hinweisen
- `LanguageChanged`-Event und feste EUR-Formatierung (`CurrencyCulture`) unabhängig von UI-Sprache

### Behoben

- Dauerauftrag- und Sparziel-Startdatum: `DatePicker` mit sofortiger Binding-Aktualisierung
- Kontoauswahl-Dropdown lesbar in Light Mode; „Alle Konten“ in EN lokalisiert
- Sprachwechsel aktualisiert Dauerauftrag-Hinweise und formatierte Beträge sofort
- Sparziel-Fortschritt nach „Beitrag buchen“; Summary-Karte beim Monat/Jahr-Wechsel

## [1.14] - 2026-06-18

### Hinzugefügt

- Onboarding-Wizard (5 Schritte) beim ersten Start, erneut aufrufbar über Einstellungen
- Einheitliches `EmptyStateView` auf Listen-Seiten
- Snackbar-Feedback beim Speichern; Transaktion löschen mit Rückgängig
- Manueller Saldo-Abgleich (Ist-Saldo passt Anfangssaldo an) in Konto bearbeiten (#214)

### Geändert

- MAUI 10.0.71 und Microsoft.Extensions.* 10.0.9

### Behoben

- Onboarding: Einstellungen-Schritt schließt Wizard nicht mehr vorzeitig; eigener Abschluss-Schritt mit „Zum Dashboard“
- Onboarding: UI-Polish (Button-Breite, Skip als Sekundär-Button, einheitliche Aktions-Buttons)

## [1.13] - 2026-06-13

### Hinzugefügt

- `SelectionField` + `SelectionPopup` als Ersatz für native `Picker` in Formularen und Filtern (Mac-Catalyst-Workaround für macOS 27 Beta)
- Scroll-Hinweis (▼) auf langen Formularseiten (Einstellungen, Dauerauftrag bearbeiten)

### Geändert

- Auswahlfelder in Transaktionen, Daueraufträgen, Konten, Kategorien, Umbuchungen, Import-Vorschau, Dashboard- und Cashflow-Filtern nutzen `SelectionField` statt `Picker`
- `DatePicker` bleibt nativ (kein Freeze auf getesteten Systemen)

### Behoben

- Dashboard: Kontosaldo erscheint beim ersten Wechsel von „Alle Konten“ zu einem Konto
- `SelectionPopup`: Schließen per Klick außerhalb; deaktivierte `SelectionField`-Zeilen öffnen kein Popup

### Dokumentation

- Mac-Catalyst-Picker-Untersuchung und Entwickler-Referenz aktualisiert

## [1.12] - 2026-06-10

### Hinzugefügt

- Dashboard-Kontenübersicht mit Gesamtsaldo und Kontofilter
- Anfangssaldo pro Konto in der Kontenverwaltung
- 30-Tage-Cashflow-Vorschau vom Dashboard

## [0.5] - Unveröffentlicht (archiviert)

### Hinzugefügt

- Zentrale `SystemCategoryKeys`-Konstanten eingeführt, um die Verwendung von `magic strings`
  in der Geschäftslogik zu vermeiden. (Issue #43)

### Geändert

- `SysCat_*`-`magic string`-Literale in Core, Infrastruktur und Tests durch
  `SystemCategoryKeys`-Konstanten ersetzt.

### Hinweise

- Alle Unit-Tests laufen lokal erfolgreich durch (118 Tests).
- Version auf 0.5 erhöht.
