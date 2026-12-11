# 1.29 Paket 5: Mitteilungen für fällige Daueraufträge und Kündigungsfristen

Stand: 11.12.2026 · Branch `claude/1.29-notifications` · Konzept: „Plan 1.28 und 1.29“, Paket 5 · Issue #394

## Warum

Daueraufträge mit festem Betrag bucht die App beim Start und bei jeder Rückkehr selbst (`RecurringGenerationService`). Daueraufträge mit **variablem Betrag** (Strom, Kreditkarte …) warten dagegen im Dashboard darauf, dass man den Betrag einträgt und bucht; das sieht man nur, wenn man die App öffnet (#394). Wer sie nicht öffnet, vergisst das Buchen, und der Kontostand in der App läuft der Wirklichkeit hinterher. Mit den Vertragsangaben aus Paket 1/2 kennt die App jetzt auch den letzten Kündigungstag. Eine Erinnerung daran ist der eigentliche Nutzen der Vertragsfelder: Wer die Frist verpasst, zahlt ein weiteres Jahr.

## Ziele

- **Fällige Daueraufträge** (kostenlos, Thomas 11.12.): eine gebündelte Mitteilung pro Tag am Fälligkeitstag für **variable** Daueraufträge, die noch nicht gebucht sind (Thomas 11.12.: nur variable, feste bucht die App selbst). Ein gesetztes „Erinnerung X Tage vorher“ erzeugt bei **jedem** Dauerauftrag (fest oder variabel) zusätzlich eine Vorab-Mitteilung (meine Entscheidung: wer den Wert setzt, will vorab Bescheid wissen).
- **Kündigungserinnerungen** (Pro, Thomas 11.12.): eine Mitteilung am Erinnerungstag aus dem Vertrag (`ContractTerms.CancellationReminderDays` vor dem letzten Kündigungstag).
- Beide sind **ab Werk aus** und werden selbst eingeschaltet (Thomas 11.12.): in Einstellungen → Mitteilungen und im Onboarding.
- Das **Onboarding** zeigt, dass es sie gibt (Thomas 11.12.): Der bestehende Mitteilungs-Schritt bekommt einen echten Schalter „Fällige Daueraufträge“ und eine Zeile mit Pro-Abzeichen für die Kündigungserinnerung.
- Ein Tipp öffnet die passende Stelle; die Erinnerung **bucht nie** etwas (Konzept, #394).

## Nicht-Ziele

- Mitteilungen für Jahreszahlungen und Preiserhöhungen (Thomas 11.12.: fallen weg; bleiben als Hinweise in Planung → Fixkosten).
- Aktualisierung im Hintergrund (Background App Refresh), Server-Push, Kalender (Thomas 11.12.: Weg A, Hintergrund evtl. später).
- Erinnerungen für Sparziele oder Budgets.
- Windows/Android: dort gibt es keine Mitteilungen (`UnavailableLocalNotificationService`); die Schalter erscheinen nicht.
- Eine erneute Erinnerung an überfällige, nie gebuchte Daueraufträge an Folgetagen.

## Anti-Ziele

- Lärm: nie mehr als eine Mitteilung „fällig“ und eine „vorab“ pro Tag, keine Mitteilung an Tagen ohne Fälligkeit.
- Doppelbuchungen oder Buchungen ohne Zutun durch die Mitteilung.
- Kündigungserinnerungen ohne Pro.
- Die Systemabfrage zur Berechtigung erscheint, ohne dass man selbst etwas eingeschaltet hat.

## Ansätze (Thomas hat A gewählt, 11.12.)

- **A. Beim Öffnen vorausplanen (gewählt).** Bei Start, Rückkehr in die App, Datenänderung, Sprach- und Pro-Wechsel rechnet die App die nächsten 14 Tage durch und plant die Mitteilungen neu. Einfach, gut testbar, unter der iOS-Grenze von 64 geplanten Mitteilungen. Schwäche: Bucht ein anderes Gerät per Sync, merkt dieses Gerät das erst beim nächsten Öffnen; bis dahin kann eine Mitteilung für etwas schon Gebuchtes kommen.
- B. Wie A plus Hintergrund-Aktualisierung: verringert die Sync-Schwäche, aber iOS entscheidet selbst, ob es läuft; neue Rechte, Plattform-Code, schwer testbar. Später möglich.
- C. Feste tägliche Mitteilung ohne Inhalt: einfach, aber Lärm an Tagen ohne Fälligkeit.

Zur Auswahl, wofür die Mitteilung kommt (Thomas 11.12.): gebündelt am Fälligkeitstag, ohne dass man je Dauerauftrag etwas einstellen muss (statt nur für solche mit gesetztem „X Tage vorher“). Nach dem Builder-Check (feste Beträge bucht die App selbst) eingeschränkt auf variable Daueraufträge; die Alternative „alle, als Hinweis ‚heute geht Geld raus‘“ hat Thomas verworfen.

## Verhalten

### Fällige Daueraufträge (Free)

- Schalter „Fällige Daueraufträge“ in Einstellungen → Mitteilungen und im Onboarding, Vorgabe aus, gespeichert in `ISettingsService` (wie `MonthReviewNotificationEnabled`, gerätelokal, nicht synchronisiert).
- Zeitfenster: heute bis heute + 13 Tage (14 Tage). Uhrzeit: 9:00 Ortszeit, wie die Rückblick-Mitteilung.
- **Fällig-Mitteilung:** Für jeden Tag im Fenster, an dem mindestens ein aktiver **variabler** Dauerauftrag (`IsVariableAmount`) eine **offene** Instanz hat, eine Mitteilung um 9:00. Offen heißt: nach `LetzteAusfuehrung`, nicht ausgesetzt; verschobene Instanzen zählen an ihrem neuen Datum (wie im Dashboard). Tägliche/wöchentliche Daueraufträge zählen an jedem Tag, an dem sie im Fenster vorkommen (meine Entscheidung; das Dashboard zeigt nur die nächste Instanz, für einen Plan über 14 Tage braucht es alle).
  - Titel: „Betrag eintragen“ / Text: Titel der Daueraufträge, kommagetrennt, z. B. „Strom, Kreditkarte“. Ab vier Einträgen: „Strom, Kreditkarte und 3 weitere“.
- **Vorab-Mitteilung:** Hat ein aktiver Dauerauftrag (fest oder variabel) `ReminderDaysBefore > 0`, gibt es an dessen Datum (Fälligkeit − X Tage, liegt im Fenster und nicht in der Vergangenheit) eine zweite gebündelte Mitteilung um 9:00: Titel „Bald fällig“, Text z. B. „Kfz-Versicherung in 3 Tagen, Strom morgen“. Liegt die Vorab-Erinnerung auf dem Fälligkeitstag selbst (X = 0), entfällt sie.
- Liegt 9:00 heute schon zurück, wird für heute nichts mehr geplant.
- Ein Tipp auf die Fällig-Mitteilung öffnet das **Dashboard**, wo die fälligen variablen Daueraufträge mit „Buchen“, „Aussetzen“, „Verschieben“ stehen. Ist dort nichts mehr offen (z. B. per Sync gebucht), sieht man das einfach.
- Ein Tipp auf die Vorab-Mitteilung öffnet **Planung → Daueraufträge** (meine Entscheidung: es gibt noch nichts zu buchen).

### Kündigungserinnerungen (Pro)

- Schalter „Kündigungsfristen“ in Einstellungen → Mitteilungen, Vorgabe aus; ohne Pro ist die Zeile ein Pro-Hinweis, ein Tipp öffnet die Pro-Übersicht (wie andere Pro-Hinweise aus Paket 2/3).
- Für jeden aktiven Dauerauftrag mit Vertrag und `CancellationReminderDays > 0`: eine Mitteilung am Erinnerungstag (`ContractDeadlineCalculator`, `ReminderDate`) um 9:00, wenn dieser heute (vor 9:00) oder später liegt. Nicht auf 14 Tage begrenzt, damit eine Erinnerung in drei Monaten auch kommt, wenn die App bis dahin nicht geöffnet wird. `ContractDeadlineCalculator` liefert nur die aktuelle Frist; liegt heute zwischen Erinnerungstag und letztem Kündigungstag, wird bis nach der Frist nichts geplant (akzeptiert).
  - Titel: „Kündigungsfrist: Fitnessstudio“ / Text: „Letzter Kündigungstag ist der 31.01.2027.“
- Ein Tipp öffnet den **Dauerauftrag** (Detailseite mit dem Vertragsabschnitt).
- Ohne Pro (auch nach Ablauf/Rückerstattung) werden keine Kündigungserinnerungen geplant und vorhandene entfernt; der gespeicherte Schalter bleibt erhalten und wirkt wieder, wenn Pro zurückkommt.

### Berechtigung

- Einschalten eines Schalters fragt die Systemberechtigung an (`RequestPermissionAsync`), wie beim Rückblick. Lehnt man ab, bleibt der Schalter aus und der vorhandene Hinweis „Mitteilungen sind ausgeschaltet … Systemeinstellungen öffnen“ erscheint.
- Beim Neuplanen (Start, Resume usw.) wird nie gefragt; ohne Berechtigung wird nichts geplant.

### Neuplanen

- Ein Planer ersetzt alle eigenen Mitteilungen: Er löscht alle früher geplanten mit den Präfixen `recurring-due-`, `recurring-soon-`, `contract-` und plant den neuen Satz. Die Rückblick-Mitteilung (`month-review`) bleibt unberührt.
  - IDs: `recurring-due-yyyy-MM-dd`, `recurring-soon-yyyy-MM-dd`, `contract-<RecurringId>`.
  - Dafür braucht `ILocalNotificationService` eine Möglichkeit, die geplanten IDs zu lesen oder per Präfix zu löschen (neu).
- Auslöser: App-Start und Resume, jeweils nach Sync und automatischem Buchen (`GeneratePendingRecurringTransactionsAsync`); bisher läuft `SyncLocalNotificationsAsync` nur beim Start, Resume kommt dazu, `DataChanged` (entprellt wie beim Widget-Snapshot), Sprachwechsel, Schalter in den Einstellungen, Pro-Wechsel (über die Stelle, die auch das Widget nachzieht: `LicenseBillingCoordinator`).
- Obergrenze: höchstens 14 Fällig- + 14 Vorab-Mitteilungen + Rückblick = 29; Kündigungserinnerungen werden nach Datum sortiert auf die verbleibenden Plätze bis 60 gekürzt (Puffer unter der iOS-Grenze von 64).
- Im Screenshot-Demo-Modus wird nichts geplant.

### Onboarding

- Der bestehende Schritt „Monatsrückblick“ wird zu „Mitteilungen“. Bisher hat er einen Knopf „Mitteilung einschalten“ mit Statustext; er wird auf Schalter umgebaut (meine Entscheidung, damit beide gleich aussehen): Schalter „Monatsrückblick“ und darunter
  - einen Schalter „Fällige Daueraufträge“ (Free, fragt die Berechtigung wie der Rückblick),
  - eine Zeile mit Pro-Abzeichen: „Mit Pro: Erinnerung vor Kündigungsfristen deiner Verträge.“ Ohne Schalter.
- Die Pro-Übersicht am Ende des Onboardings nennt die Kündigungserinnerung bei den Pro-Funktionen (falls dort eine Liste steht, die Verträge erwähnt, dort ergänzen).

### Einstellungen → Mitteilungen

- Bisher: Schalter Monatsrückblick. Neu darunter: „Fällige Daueraufträge“ (Hinweistext: „Erinnert am Fälligkeitstag um 9 Uhr an Daueraufträge mit variablem Betrag. ‚Erinnerung X Tage vorher‘ am Dauerauftrag erinnert zusätzlich vorab.“) und „Kündigungsfristen“ (Pro; Hinweis: „Am Erinnerungstag, den du im Vertrag einstellst.“).
- Die Zusammenfassung in der Einstellungs-Übersicht („An“/„Aus“) zeigt „An“, sobald einer der Schalter an ist.

## Texte

Alle neuen Texte in DE, EN, ES, FR (es: „tú“, fr: „vous“). Mitteilungstexte werden beim Neuplanen in der aktuellen App-Sprache erzeugt.

## Randbedingungen

- .NET 10 / MAUI, Clean Architecture: Berechnung (welche Mitteilungen an welchen Tagen) als reine, getestete Logik in Application oder Presentation ohne Plattformcode; Plattformzugriff nur über `ILocalNotificationService`.
- Zeitangaben in lokaler Zeit (`IClock`).
- Keine neuen Pakete, keine neuen Entitlements.
- Mac Catalyst nutzt dieselbe Apple-Implementierung; beide Plattformen bekommen die Funktion.

## Dem Builder überlassen

- Wo genau der Planer liegt (Presentation/Services/Notifications neben `MonthReviewNotificationScheduler` liegt nahe) und wie er Daten lädt (vorhandene Use Cases wiederverwenden).
- Wie „offen“ technisch bestimmt wird, solange es dem Dashboard entspricht.
- Formulierung der Hinweistexte im Rahmen der Beispiele oben.
- Tests: Planungslogik (Bündeln, Fenster, Vergangenheit, Vorab, gebucht/ausgesetzt/verschoben, Pro an/aus, Obergrenze, Sprachwechsel), ViewModel-Schalter inkl. abgelehnter Berechtigung, Tap-Routing.
