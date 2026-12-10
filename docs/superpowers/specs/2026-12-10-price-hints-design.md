# 1.29 Paket 3: Preiserkennung und Fixkosten-Hinweise (Pro)

Stand 10.12.2026. Konzept: „Plan 1.28 und 1.29“ (claude.ai/artifact/WDk1czmsDveWaawrKpUduR), Paket 3. Entwurf: Artboards „Fixkosten“ und „Vertrag“ in claude.ai/artifact/9q7rrtVc8ecDJu2VQczfkH. Grundlage: Paket 1 (`PriceHistory` am Dauerauftrag, Sync v2) und Paket 2 (`ContractDeadlineCalculator`, Kündigungstag in der Fixkosten-Liste).

## Warum

Fixkosten werden still teurer: Ein Abo erhöht den Preis, eine Versicherung wird einmal im Jahr fällig, eine Kündigungsfrist läuft ab. Pro soll das zeigen, ohne dass man etwas pflegen muss. Die Hinweise ersetzen in Planung → Fixkosten die unscharfe Vorschau, die 1.28 als Platzhalter eingeführt hat. Paket 5 (Mitteilungen) und Paket 6 („Aufgefallen“ im Rückblick) lesen später denselben Preisverlauf.

## Ziele

- Jeder Dauerauftrag führt einen **Preisverlauf** (Betrag ab Datum). Er entsteht:
  - aus dem Formular, wenn der Betrag eines festen Dauerauftrags geändert wird;
  - aus den Buchungen, wenn zweimal hintereinander derselbe neue Betrag gebucht wurde.
- Nach dem Update schaut die Erkennung **12 Monate zurück** (Thomas, 10.12.). Wer 1.29 installiert, sieht eine Preiserhöhung also sofort, wenn sie in den Buchungen steckt.
- Der Verlauf wird **gespeichert und synchronisiert**, auch in Free (Thomas, 10.12.). Wer später Pro kauft, sieht die ganze Geschichte.
- **Hinweiskarten** in Planung → Fixkosten (Pro), wie im Entwurf:
  - Preiserhöhung: „Netflix ist teurer geworden“, „13,99 € → 15,99 € seit November · +24 € im Jahr“.
  - Kündigungsfrist: „Fitnessstudio: kündbar bis 31.12.“, „Aus deiner Vertragsangabe · Erinnerung am 17.12.“.
  - Jahreszahlung: „Haftpflicht: Jahreszahlung in 30 Tagen“, „78,00 € am 02.01.“.
- In der Fixkosten-Liste steht neben dem Betrag eine Preiserhöhung als „+2,00 €“ (Pro).
- Im Dauerauftrag gibt es einen Abschnitt **„Preisverlauf“** unter dem Vertrag (Pro). Einzelne Einträge lassen sich löschen.
- Free behält die unscharfe Vorschau mit dem Weg zur Pro-Übersicht.

## Nicht-Ziele

- Keine Mitteilungen (Paket 5), kein „Aufgefallen“ im Rückblick (Paket 6).
- Keine Hinweise für Preissenkungen. Sie stehen nur im Verlauf.
- Keine Erkennung von Abos, die noch kein Dauerauftrag sind (etwa aus freien Buchungen).
- Kein „Hinweis ausblenden“. Hinweise verschwinden von selbst (siehe Regeln).
- Keine Filter „Alle | Abos | Verträge“ und keine Gruppierung nach Kategorie aus dem Entwurf. Die Liste bleibt wie in 1.28.

## Anti-Ziele

- **Fehlalarme:** Ein Strom-Abschlag, der jeden Monat schwankt, oder eine einzelne abweichende Buchung meldet nie „teurer geworden“.
- **Sync-Verkehr:** Die Erkennung schreibt nur, wenn sie wirklich etwas Neues findet. Ein App-Start ohne neue Buchungen ändert keinen Dauerauftrag.
- **Ein gelöschter Eintrag kommt wieder:** Was jemand im Preisverlauf gelöscht hat, darf die Erkennung nicht erneut anlegen.
- **Kaputte Daten legen die Fixkosten lahm:** Ein unplausibler Vertrag oder Verlauf (etwa ein Datum 01.01.0001 per Sync) darf die Liste nicht abbrechen.

## Ansätze

- **A. Erkennen und speichern (gewählt am 10.12.).** Ein Baustein prüft die verknüpften Buchungen und schreibt neue Preisänderungen in `PriceHistory`. Hinweise, Liste, Formular, Mitteilungen und Rückblick lesen den gespeicherten Verlauf.
- **B. Beim Anzeigen ausrechnen.** Verworfen: Preisänderungen aus Buchungen verschwänden nach 12 Monaten aus dem Verlauf, und jede Stelle müsste die Erkennung neu rechnen.

## Datenmodell

- `PriceHistory` (Paket 1): Liste von `PriceChange { ValidFrom, Amount }`. Beträge sind positiv, wie `Betrag`. Die Reihenfolge ist egal; gelesen wird immer nach `ValidFrom` sortiert.
- **Neu:** `DateTime? PriceCheckedUntil` am Dauerauftrag. Das ist das Datum der letzten Buchung, die die Erkennung schon gesehen hat. `null` heißt: noch nie geprüft. Das Feld wird wie alle anderen im Sync-Payload übertragen. Weil 1.29 noch nicht erschienen ist, braucht es keine weitere Schema- oder Backup-Version; Backups bleiben Version 4.
- **Normalisierung** (offen aus Paket 1): Ein gespeichertes `"priceHistory": null` wird beim Laden zu einer leeren Liste. Das gilt für den lokalen Speicher, Backup-Wiederherstellung und Sync-Apply.

## Regeln der Erkennung

Ein Baustein in Core, rein und ohne Abhängigkeiten: `PriceChangeDetector`. Er bekommt den Dauerauftrag, seine verknüpften Buchungen (`DauerauftragId`) und „heute“. Er liefert die neuen `PriceChange`-Einträge und den neuen Wert für `PriceCheckedUntil`.

1. **Betrachtete Buchungen:** verknüpft mit dem Dauerauftrag, `Datum` ≤ heute, `Datum` ≥ heute minus 12 Monate. Bei langen Intervallen reicht der Blick zurück über vier Buchungen (jährlich 48 Monate, höchstens 60), sonst gäbe es nie ein altes und ein neues Paar (Entscheidung nach dem Abschluss-Review). Bei gesetztem `PriceCheckedUntil` nur Buchungen danach, plus die letzte Buchung am oder vor `PriceCheckedUntil` als Vorgänger für die Paarbildung (Regel 3). Beträge als Absolutwert, auf Cent gerundet. Mehrere Buchungen am selben Tag zählen einzeln, nach Datum und dann nach Id sortiert.
2. **Aktueller Preis P zu Beginn:**
   - Gibt es Einträge im Verlauf, ist P der Betrag des letzten Eintrags (größtes `ValidFrom`).
   - Sonst (fest und variabel gleich) ist P der Betrag des **ersten Paars** aufeinanderfolgender gleicher Buchungen. Buchungen davor zählen nicht. So wird eine anteilige erste Abbuchung oder ein Ausreißer am Anfang nie zum Ausgangspreis. Gibt es kein solches Paar, entsteht nichts (meine Entscheidung nach dem Builder-Check: Ein Fehlalarm beim ersten Start nach dem Update wäre der sichtbarste mögliche Fehler).
3. **Preisänderung:** Zwei aufeinanderfolgende betrachtete Buchungen haben denselben Betrag X und X ≠ P. Dann entsteht eine Änderung mit `ValidFrom` = Datum der ersten der beiden und `Amount` = X, und P wird X. Eine einzelne abweichende Buchung ändert nichts.
4. **Erster Eintrag:** Ist der Verlauf vor der ersten Änderung leer, kommt davor ein Anfangseintrag mit dem alten Preis: `ValidFrom` = `Startdatum` des Dauerauftrags, `Amount` = der alte P.
5. **Doppelte vermeiden:** Kein Eintrag entsteht, wenn es schon einen mit demselben `ValidFrom` (nur Datum) und demselben Betrag gibt.
6. **Ergebnis:** `PriceCheckedUntil` wird das Datum der letzten betrachteten Buchung, wenn eine neuer ist als der bisherige Wert. Gibt es weder neue Einträge noch ein neueres Datum, meldet der Baustein „nichts zu tun“.

Beispiele (Tests): Netflix 10× 13,99 und 2× 15,99 ergibt Anfangseintrag 13,99 und Eintrag 15,99 ab der ersten 15,99-Buchung. Strom mit schwankenden Beträgen (68, 72, 70, 75) ergibt nichts. 13,99, 13,99, 15,99, 13,99 ergibt nichts. Anteilige erste Buchung 5,00, dann 13,99, 13,99 ergibt nichts. Zweimal 15,99 nach gelöschtem Eintrag mit `PriceCheckedUntil` hinter diesen Buchungen ergibt nichts.

**Nachträglich korrigierte Buchung** (meine Entscheidung nach dem Builder-Check): Wird eine verknüpfte Buchung gespeichert, deren Datum am oder vor `PriceCheckedUntil` liegt, setzt der Use Case `PriceCheckedUntil` auf den Tag vor dieser Buchung zurück und prüft dann. Bereits vorhandene Einträge werden dabei nie entfernt; ein falscher Eintrag lässt sich im Formular löschen. Ein gelöschter Eintrag kann so nur wiederkommen, wenn jemand genau die Buchungen danach selbst erneut bearbeitet.

**Formular:** `SaveRecurringTransactionDetailUseCase` legt, in Free wie in Pro, beim Ändern von `Betrag` eines **festen** Dauerauftrags einen Eintrag an: `ValidFrom` = heute, `Amount` = neuer Betrag. Ist der Verlauf leer, kommt zuerst der Anfangseintrag mit dem alten Betrag ab `Startdatum`. Kein Eintrag, wenn der neue Betrag schon der letzte im Verlauf ist. Bei variablen Daueraufträgen ist `Betrag` nur eine Schätzung, daher keine Einträge aus dem Formular. Beim Neuanlegen entsteht kein Eintrag.

**Löschen im Formular:** Ein Eintrag lässt sich im Abschnitt „Preisverlauf“ löschen (Pro). `PriceCheckedUntil` bleibt dabei stehen, deshalb erkennt Regel 1 die alten Buchungen nicht neu.

## Wann die Erkennung läuft

Ein Use Case in Application, `DetectPriceChangesUseCase`, für alle aktiven Daueraufträge oder einen einzelnen. Er speichert nur geänderte Daueräufträge (`StampUpdatedAt`, Sync-Notify) und läuft unabhängig von Pro.

- **Beim App-Start und beim Zurückkehren in die App:** in `App.xaml.cs` (zwei Stellen) nach `GeneratePendingRecurringTransactionsAsync` und **nach** dem Sync-Lauf (meine Entscheidung nach dem Builder-Check: So rechnet die Erkennung auf dem neuesten Stand der anderen Geräte, und Konflikte im Preisverlauf werden selten). Ihr Ergebnis geht mit dem nächsten Sync hinaus.
- **Nach dem Buchen** eines fälligen Dauerauftrags (`BookDueRecurringInstanceUseCase`), für diesen einen.
- **Nach dem Speichern einer Buchung** mit `DauerauftragId` (`SaveTransactionDetailUseCase`), für den verknüpften Dauerauftrag. So zählen nachträglich korrigierte Beträge.

Fehler in der Erkennung werden geloggt und brechen den Start oder das Speichern nie ab.

## Hinweise in Planung → Fixkosten (Pro)

Ein Use Case `LoadFixedCostHintsUseCase` (oder eine Erweiterung von `LoadFixedCostsUseCase`, Wahl des Builders) liefert Hinweise für die aktiven Ausgaben der Fixkosten-Liste:

- **Preiserhöhung:** Der letzte Eintrag im Verlauf ist höher als der vorletzte, und sein `ValidFrom` liegt höchstens 90 Tage zurück. Text: „{Titel} ist teurer geworden“, darunter „{alt} → {neu} seit {Monat} · +{Mehrkosten} im Jahr“. Mehrkosten im Jahr = (neu − alt) × Buchungen pro Jahr laut Intervall, gerundet auf ganze Euro beziehungsweise die Display-Währung.
- **Kündigungsfrist:** Der Vertrag hat einen festen letzten Kündigungstag (Paket 2), höchstens 30 Tage entfernt. Text: „{Titel}: kündbar bis {Datum}“, darunter „Aus deiner Vertragsangabe“ und, wenn das Erinnerungsdatum heute oder später ist, „ · Erinnerung am {Datum}“.
- **Jahreszahlung:** Intervall jährlich (jeder Faktor). Die nächste Fälligkeit (`RecurringScheduleCalculator.GetNextDueDate`) liegt 0 bis 30 Tage entfernt. Text: „{Titel}: Jahreszahlung in {n} Tagen“ (bei 0 „heute“, bei 1 „morgen“), darunter „{Betrag} am {Datum}“.

Anzeige:

- Reihenfolge: Kündigungsfristen nach Datum, dann Jahreszahlungen nach Datum, dann Preiserhöhungen, die neueste zuerst. Höchstens 5 Karten.
- Gestaltung wie im Entwurf: Preiserhöhung mit Warn-Hintergrund und Trend-Symbol, die anderen weiß mit Glocke beziehungsweise Kalender. Farben nur aus dem Theme (`Warning`, `WarningDark`, Kartenhintergrund), auch im Dunkelmodus.
- Ein Tipp auf eine Karte öffnet den Dauerauftrag, wie ein Tipp auf eine Zeile.
- Ohne Hinweise erscheint in Pro nichts.
- Free: unverändert die unscharfe Vorschau aus 1.28 (`IsProHintsLocked`).

In der Liste zeigt jede Zeile mit einer aktuellen Preiserhöhung (gleiche 90-Tage-Regel) unter dem Betrag „+{Differenz}“ in Warnfarbe (Pro).

## Preisverlauf im Dauerauftrag (Pro)

- Abschnitt „PREISVERLAUF“ im Formular, unter „Vertrag“, nur beim Bearbeiten und nur mit Pro.
- Zeilen, die neueste zuerst: die erste „seit {Datum}“, jede ältere „bis {Tag vor dem nächsten Eintrag}“, rechts der Betrag. Wie im Entwurf: „seit 01.01.2026 · 39,90 €“, „bis 31.12.2025 · 34,90 €“.
- Jede Zeile lässt sich löschen (Wischen oder Knopf, im Stil der vorhandenen Ausnahmen-Liste). Gespeichert wird mit dem normalen Speichern.
- Ohne Einträge: „Noch keine Preisänderung.“
- Darunter immer die Fußnote: „Wird gespeichert, sobald du den Betrag änderst oder mehrmals einen anderen Betrag buchst.“
- Free: Der Abschnitt fehlt. Der Verlauf wird trotzdem geführt (Erkennung und Formular-Einträge wie in Pro). Free kann nur keine Einträge löschen.

## Sync

Der Dauerauftrag wird weiter als Ganzes übertragen, die letzte Änderung gewinnt. Ändern zwei Geräte den Preisverlauf desselben Dauerauftrags vor dem nächsten Sync, setzt sich eine Seite durch: Ein gelöschter Eintrag kann wiederkommen, oder ein erkannter fällt weg. Das nehme ich in Kauf (meine Entscheidung nach dem Builder-Check), weil ein Zusammenführen pro Eintrag ein neues Sync-Format bräuchte. Die Erkennung nach dem Sync macht solche Fälle selten.

## Robustheit

- `ContractDeadlineCalculator` und der Preisverlauf vertragen unplausible Daten (offen aus Paket 2): Ein Vertrag mit `MinimumTermEnd` vor 1900 oder nach 2200 gilt als ungültig und liefert keinen Hinweis und keinen Listentext. Eine Ausnahme beim Aufbau eines Hinweises oder einer Zeile überspringt nur diesen Dauerauftrag.

## Texte

Alle neuen Texte in DE, EN, ES und FR. Für DE gilt der Wortlaut dieses Dokuments. Monatsnamen und Datumsangaben im Format der aktuellen Kultur, Beträge in der Display-Währung wie in der übrigen Fixkosten-Ansicht. Die bisherigen Platzhaltertexte `Pro_FixkostenHinweisBeispiel1/2` bleiben für die Free-Vorschau.

## Tests (Mindestumfang)

- `PriceChangeDetector`: die fünf Beispiele oben; Anfangseintrag ab `Startdatum`; Paar über die `PriceCheckedUntil`-Grenze; Buchungen älter als 12 Monate zählen nicht; zukünftige Buchungen zählen nicht; Doppelte (Regel 5); „nichts zu tun“ ohne neue Buchungen; variabler Dauerauftrag mit stabilem neuem Abschlag (zweimal gleich).
- `DetectPriceChangesUseCase`: speichert nur geänderte Daueraufträge; kein Speichern ohne Änderung; läuft ohne Pro; Fehler eines Dauerauftrags stoppt nicht die anderen.
- Formular: Betragsänderung legt Anfangs- und neuen Eintrag an, auch in Free; gleicher Betrag nichts; variabel nichts; Neuanlegen nichts; Löschen eines Eintrags nur mit Pro.
- Korrigierte alte Buchung setzt `PriceCheckedUntil` zurück und wird neu geprüft; vorhandene Einträge bleiben.
- Hinweise: jede Art an ihrer Grenze (90 Tage, 30 Tage); Reihenfolge; höchstens 5; Preissenkung kein Hinweis; ungültiger Vertrag kein Hinweis und keine Ausnahme.
- ViewModels: Free sieht die Vorschau, Pro die Karten; Tipp öffnet den Dauerauftrag; Preisverlauf-Zeilen „seit“/„bis“; Löschen eines Eintrags.
- Normalisierung `priceHistory: null` beim Laden und bei der Backup-Wiederherstellung.
- Ressourcen: alle vier Sprachen vollständig.

## Dem Builder überlassen

- Ob die Hinweise ein eigener Use Case oder Teil von `LoadFixedCostsUseCase` sind.
- Wo genau die Normalisierung von `null` sitzt (Modell-Setter, Repository oder Deserialisierung), solange alle drei Wege abgedeckt sind.
- Die genaue Gestaltung der Karten und des Abschnitts im Stil der vorhandenen Ansichten; Symbole als SVG im Stil der `pro_*.svg` oder als vorhandene Glyphen.
- Wie das Löschen eines Eintrags bedient wird.
