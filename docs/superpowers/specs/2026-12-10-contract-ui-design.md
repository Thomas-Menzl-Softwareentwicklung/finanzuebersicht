# 1.29 Paket 2: Vertragsangaben in der Oberfläche (Pro)

Stand 10.12.2026. Konzept: „Plan 1.28 und 1.29“ (claude.ai/artifact/WDk1czmsDveWaawrKpUduR), Abschnitt „1.29: PR-Pakete“, Paket 2. Entwurf: Artboard „Vertrag“ in claude.ai/artifact/9q7rrtVc8ecDJu2VQczfkH. Grundlage: Paket 1 (PR #461, `docs/superpowers/specs/2026-12-10-contract-data-sync-v2-design.md`).

## Warum

Viele Fixkosten sind Verträge mit Mindestlaufzeit und Kündigungsfrist, zum Beispiel Fitnessstudio, Handy oder Versicherung. Wer die Frist verpasst, zahlt oft ein weiteres Jahr. 1.29 verkauft Pro unter anderem damit, dass die App den letzten Kündigungstag kennt und daran erinnert. Paket 2 macht die Angaben aus Paket 1 eingebbar und sichtbar. Die Mitteilung selbst kommt in Paket 5, die Fixkosten-Hinweise in Paket 3.

## Ziele

- Im Dauerauftrags-Formular, beim Anlegen und Bearbeiten, gibt es den Abschnitt „Vertrag (optional)“ mit Pro-Kennzeichen. Er ist so aufgebaut wie im Entwurf.
- Die App rechnet den letzten Kündigungstag aus und zeigt ihn live unter den Feldern, zusammen mit dem Erinnerungsdatum.
- In der Fixkosten-Liste zeigen Daueraufträge mit Vertrag zusätzlich, bis wann sie kündbar sind.
- Free sieht den Abschnitt als Pro-Hinweis. Ein Tipp öffnet die Pro-Übersicht. Die Pro-Übersicht nennt die neue Funktion.
- Die Rechnung ist ein eigener Baustein, den Paket 3 (Hinweise) und Paket 5 (Mitteilungen) wiederverwenden.

## Nicht-Ziele

- Keine Mitteilungen (Paket 5), keine Preiserkennung und keine Hinweiskarten (Paket 3), keine Anzeige des Preisverlaufs (Paket 3).
- Keine Verträge ohne Dauerauftrag, keine Anhänge und keine Vertragsnummern.
- Keine eigene Unterseite für den Vertrag (Ansatz B, verworfen).

## Anti-Ziele

- Vorhandene Vertragsangaben gehen verloren oder werden unsichtbar, etwa weil jemand ohne Pro das Formular speichert.
- Ein falsch berechneter Kündigungstag, vor allem bei Monatsenden oder nach bereits abgelaufener Erstlaufzeit. Ein zu später Tag ist schlimmer als ein zu früher.
- Das Formular wird für Daueraufträge ohne Vertrag spürbar länger oder umständlicher.

## Ansätze

- **A. Abschnitt direkt im Formular (gewählt am 10.12.).** Er ist zugeklappt, solange der Schalter aus ist. Bei eingeschaltetem Schalter erscheinen die Felder und der Satz mit dem Kündigungstag. Alles wird mit dem bestehenden Speichern gesichert.
- **B. Eigene Unterseite.** Verworfen: zweites Speichern und eigene Navigation, die sich auf iPhone, iPad, Mac und im Anlege-Sheet jeweils anders verhält. Das bedeutet mehr Aufwand und mehr Fehlerquellen.

## Entscheidungen

- **Pro ist ein Einmalkauf** (Thomas, 10.12.) und läuft nicht ab. Ohne Pro gibt es Vertragsangaben nur nach einer Erstattung oder per Sync von einem anderen Gerät. In diesem Fall werden vorhandene Angaben nur angezeigt, nicht bearbeitet und nie gelöscht. Das ist meine Entscheidung, ohne Zusatzaufwand darüber hinaus.
- **Eingabe** (meine Entscheidung, von Thomas mit Ansatz A angenommen):
  - Kündigungsfrist: Zahl (1 bis 99) plus Auswahl Tage, Wochen oder Monate. Standard: 3 Monate.
  - Verlängert sich um: Auswahl „monatlich kündbar“ (0), 3, 6, 12 oder 24 Monate. Standard: 12 Monate. Ein gespeicherter Wert außerhalb dieser Liste, etwa per Sync, wird als eigener Eintrag „N Monate“ angezeigt und bleibt erhalten.
  - Erinnern: Auswahl „keine“ (0), 7, 14 oder 30 Tage vorher. Standard: 14 Tage. Ein anderer gespeicherter Wert bleibt ebenso erhalten.
  - Laufzeit bis: Datum. Standard beim Einschalten: Startdatum plus 12 Monate minus 1 Tag. Liegt das in der Vergangenheit, wird das Datum so oft um 12 Monate weitergerückt, bis es in der Zukunft liegt.

## Rechnung: letzter Kündigungstag

Neuer Baustein in Core: `ContractDeadlineCalculator`, rein und ohne Abhängigkeiten. Das Datum „heute“ wird übergeben.

Eingaben: `ContractTerms` und `today` (nur Datum). Ausgabe `ContractDeadline`:

- `Kind`, einer dieser Werte:
  - `FixedDate`: Es gibt einen letzten Kündigungstag.
  - `AnyTime`: nach der Mindestlaufzeit jederzeit mit Frist kündbar.
- `LastCancellationDay` (nur bei `FixedDate`).
- `TermEnd`: das Laufzeitende, zu dem diese Kündigung wirkt. Bei `AnyTime` ist das `today` plus Frist.
- `ReminderDate`: `LastCancellationDay` minus Erinnerungstage. Fehlt bei `AnyTime` und bei 0 Erinnerungstagen.

Regeln:

1. `Frist abziehen(datum)`: Tage beziehungsweise Wochen mal 7 als Kalendertage, Monate per `DateTime.AddMonths(-n)`. Fällt der Zieltag weg, wird es der Monatsletzte, zum Beispiel 31.03. minus 3 Monate gleich 31.12. und 31.08. minus 6 Monate gleich 28.02. bzw. 29.02. Es gibt bewusst keine Verlängerung auf den Monatsletzten: 30.04. minus 1 Monat ergibt 30.03., nicht 31.03. So fällt der Tag im Zweifel früher.
2. Ist `today ≤ Frist abziehen(MinimumTermEnd)`, gilt `FixedDate` mit `LastCancellationDay = Frist abziehen(MinimumTermEnd)` und `TermEnd = MinimumTermEnd`.
3. Sonst, wenn `RenewalMonths > 0`: `TermEnd = MinimumTermEnd + k·RenewalMonths` Monate, mit dem kleinsten k ≥ 1, bei dem `Frist abziehen(TermEnd) ≥ today` gilt. Gerechnet wird immer vom ursprünglichen `MinimumTermEnd` aus mit `AddMonths(k·RenewalMonths)`, nicht schrittweise, damit sich ein 31. nicht über kurze Monate auf den 28. verschiebt. Daraus folgt `FixedDate` wie oben.
4. Sonst (`RenewalMonths == 0`): `AnyTime`, `TermEnd = today + Frist`.

Der letzte Kündigungstag zählt als „noch möglich“ (≤). Rechnet `today` genau auf diesen Tag, bleibt er bestehen.

## Formular

- Der Abschnitt steht unter den bisherigen Feldern in `RecurringTransactionFormView.xaml`, das Neu-Anlegen-Sheet und die Detailseite teilen sich diese Ansicht. Kopfzeile „VERTRAG (OPTIONAL)“ und Pro-Kennzeichen wie im Entwurf.
- **Pro:** Schalter „Hat eine Mindestlaufzeit“. Bei eingeschaltetem Schalter erscheinen die vier Felder und darunter live der Satz, der sich bei jeder Änderung aktualisiert:
  - Fester Tag: „Letzter Kündigungstag: 31.12.2026. Erinnerung am 17.12.2026.“ Ohne Erinnerung entfällt der zweite Satz.
  - Jederzeit: „Nach der Mindestlaufzeit jederzeit kündbar, Frist 1 Monat.“
  - Dazu immer der Hinweis „Die Angaben findest du in deinem Vertrag.“
  - Schalter aus heißt beim Speichern `Contract = null`. Den Preisverlauf berührt das nicht.
- **Free:** Statt der Felder steht eine Zeile mit Pro-Kennzeichen und kurzem Text, zum Beispiel „Kündigungsfristen im Blick: Pro zeigt dir den letzten Kündigungstag.“ Ein Tipp öffnet die Pro-Übersicht mit dem Grund „Verträge“. Hat der Dauerauftrag schon Vertragsangaben, werden sie zusätzlich nur lesend angezeigt, mit dem Satz zum Kündigungstag. Speichern ohne Pro lässt `Contract` unverändert.
- **Speichern:** `SaveRecurringTransactionDetailUseCase` bekommt den Vertrag als zusätzlichen optionalen Parameter. Bei neuen oder geänderten Vertragsangaben ohne Pro bricht es mit `FeatureGateException(AppFeature.Contracts)` ab, der bestehende Pfad im ViewModel zeigt dann die Pro-Übersicht. Unverändert übernommene Angaben gehen immer durch.
- **Prüfung:** Kündigungsfrist 1 bis 99, sonst Fehlermeldung wie bei den anderen Feldern. Liegt „Laufzeit bis“ vor dem Startdatum, gilt das als Fehler mit eigener Meldung.

## Fixkosten-Liste

- `FixedCostRow` bekommt einen optionalen Text `ContractText`, der unter dem Untertitel steht oder angehängt wird. Inhalt: „kündbar bis 31.12.2026“ beziehungsweise „jederzeit kündbar“.
- Ist der letzte Kündigungstag höchstens 30 Tage entfernt, wird der Text hervorgehoben (Warnfarbe des Themes, keine feste Farbe).
- Der Text erscheint auch in Free, wenn Angaben vorhanden sind (siehe oben). Ohne Angaben erscheint er nie.

## Pro-Freischaltung

- Neuer Wert `AppFeature.Contracts = 5`. `LicenseService.HasFeature` gibt dafür `HasPro` zurück, `UnrestrictedLicenseService` gibt `true` zurück.
- `ProOverviewRequest`: Der Grund „Verträge“ wird auf einen neuen Text abgebildet.
- `ProOverviewViewModel`: neue Zeile „Verträge und Kündigungsfristen“ mit Untertitel und neuem Symbol `pro_contracts.svg` im Stil der vorhandenen `pro_*.svg` (24er-Raster, Strich 1.5, `#007AFF`). Die Position wählt der Builder sinnvoll.
- Die Pro-Karte in der Fixkosten-Ansicht nennt seit PR #455 nur Funktionen aus 1.28. Sie bekommt einen Satz zu Kündigungsfristen.

## Texte

Alle neuen Texte in DE, EN, ES und FR (vier `AppResources*.resx`), mit Schlüsseln in `ResourceKeys.cs`. Für DE gilt der Wortlaut dieses Dokuments. Für EN, ES und FR passende Übersetzungen im Ton der vorhandenen Texte. Datumsangaben im Format der jeweiligen Kultur.

## Tests (Mindestumfang)

- `ContractDeadlineCalculator`:
  - Das Entwurfsbeispiel: 31.03.2027, 3 Monate, 12 Monate, 14 Tage, heute 10.12.2026. Ergibt den 31.12.2026, Erinnerung am 17.12.2026, Laufzeitende 31.03.2027.
  - Genau am letzten Tag.
  - Ein Tag danach: Weiterrücken um 12 Monate auf den 31.12.2027.
  - Mehrfach weiterrücken, etwa bei einem Vertragsende von 2020.
  - Tage- und Wochenfrist.
  - Monatsenden: 31.08. minus 6 Monate (28.02. bzw. 29.02.) und 30.04. minus 1 Monat (30.03.). Weiterrücken von 31.03. um 12 Monate über mehrere Jahre bleibt der 31.03.
  - `RenewalMonths = 0` vor und nach Ablauf.
  - Erinnerung 0 bedeutet kein Erinnerungsdatum.
- Speichern: Vertrag mit Pro wird gesetzt. Schalter aus heißt `null`. Ohne Pro gibt eine neue Angabe `FeatureGateException`, eine unveränderte Angabe geht durch. Preisverlauf bleibt.
- ViewModel: Laden eines Dauerauftrags mit Vertrag füllt die Felder. Der Satz zum Kündigungstag aktualisiert sich bei Änderungen. Free mit vorhandenen Angaben zeigt sie nur lesend. Werte außerhalb der Auswahllisten bleiben erhalten.
- Fixkosten: `ContractText` und die Hervorhebung bei höchstens 30 Tagen.
- Lizenz: `HasFeature(Contracts)` folgt Pro. Die Pro-Übersicht enthält die neue Zeile.
- Ressourcen: Alle vier Sprachen haben jeden neuen Schlüssel (der vorhandene Lokalisierungstest).

## Dem Builder überlassen

- Genaue Anordnung und Abstände im Formular, im Stil der vorhandenen Felder. Die Picker-Umsetzung (MAUI `Picker`) und wie die Auswahllisten im ViewModel liegen.
- Ob `ContractText` eine eigene Zeile oder ein Anhang am Untertitel ist.
- Die Position der Pro-Übersichtszeile und das Motiv des Symbols (etwa Kalender mit Haken).
