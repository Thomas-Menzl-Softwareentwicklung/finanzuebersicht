# 1.29 Paket 6: „Aufgefallen“ im Monatsrückblick

Stand 11.12.2026. Konzept: „Plan 1.28 und 1.29“, Abschnitt „1.29: PR-Pakete“, Zeile 6.

## Absicht

Der Monatsrückblick (Free, seit 1.28) bekommt einen Bereich „Aufgefallen“ (Pro). Er zeigt, was im Monat aus dem Rahmen fiel: die größte Ausgabe, gestiegene Preise von Daueraufträgen und Kategorien deutlich über ihrem Üblichen. Er baut auf der Preiserkennung aus Paket 3 auf und ist ein weiterer Grund für Pro. Free sieht an derselben Stelle eine gesperrte Karte mit dem Weg zur Pro-Übersicht.

## Ziele

- Drei Arten von Einträgen, in dieser Reihenfolge:
  1. **Größte Ausgabe:** die größte einzelne Ausgabe des Monats.
  2. **Preis gestiegen:** jeder Dauerauftrag, dessen Preis im Monat gestiegen ist.
  3. **Mehr als üblich:** höchstens 3 Kategorien deutlich über ihrem Schnitt.
- Ohne Einträge: eine ruhige Zeile „Diesen Monat ist nichts Ungewöhnliches aufgefallen.“
- Ohne Pro: gesperrte Karte, keine echten Zahlen (auch nicht unscharf).

## Nicht-Ziele und Anti-Ziele

- Keine neuen gespeicherten Daten, kein Sync-Umbau, keine Mitteilung.
- „Aufgefallen“ erscheint **nicht** im geteilten Bild des Rückblicks (die größte Ausgabe mit Titel und Betrag ist privater als Sparquote und Budgets).
- Anti-Ziel: Fehlalarme. Lieber nichts anzeigen als eine neue oder seltene Kategorie als „auffällig“ melden.
- Keine Änderung am Free-Inhalt des Rückblicks und an `LoadMonthReviewUseCase`.

## Regeln

Grundlage sind nur **gebuchte** Transaktionen (keine Prognose-Einträge aus Daueraufträgen), über alle Konten, ohne Umbuchungen (`IsTransfer`). Ausgaben sind `Typ == Ausgabe`, Beträge als `Math.Abs`. Der betrachtete Monat ist der Kalendermonat des Rückblicks; im laufenden Monat zählen alle Buchungen des Kalendermonats wie im übrigen Rückblick, auch vorausdatierte (meine Wahl: gleiche Zahlen auf einer Seite).

**Größte Ausgabe**
- Die Ausgabe mit dem größten Betrag im Monat, **ohne Buchungen aus Daueraufträgen** (`DauerauftragId` gesetzt), damit nicht jeden Monat die Miete erscheint (entschieden mit Thomas); bei Gleichstand die frühere, dann nach Titel.
- Anzeige: Titel (leer → Kategoriename), Betrag, Kategorie und Datum (Tag und Monat).
- Keine Ausgaben ohne Dauerauftrag im Monat → kein Eintrag.

**Preis gestiegen**
- Für jeden **Ausgaben**-Dauerauftrag (`Typ == Ausgabe`, aktiv oder nicht; meine Wahl: wie bei den Fixkosten, eine Gehaltserhöhung ist kein „Preis gestiegen“): Einträge in `PriceHistory`, deren `ValidFrom` im Monat liegt und deren Betrag höher ist als der davor gültige Eintrag (Betrag als `Math.Abs`, Vergleich mit dem zeitlich vorherigen Eintrag im Verlauf).
- Mehrere Erhöhungen desselben Dauerauftrags im Monat: ein Eintrag vom ersten alten zum letzten neuen Betrag.
- Anzeige: Titel, alter → neuer Betrag, „ab {Datum}“, Mehrbetrag aufs Jahr (gleiche Rechnung wie `FixedCostHintCalculator.GetRecentIncrease`: Differenz × Vorkommen pro Jahr, auf Cent gerundet).
- Sortiert nach Mehrbetrag im Jahr, größter zuerst. Keine Obergrenze.
- Preissenkungen werden nicht angezeigt.

**Mehr als üblich**
- Pro Kategorie: Ausgaben im Monat gegen den Schnitt der 6 Kalendermonate davor. Für den Schnitt zählen nur Monate, in denen die Kategorie Ausgaben hatte; es braucht mindestens 3 solcher Monate.
- Auffällig, wenn Monatsbetrag ≥ Schnitt × 1,5 **und** Monatsbetrag − Schnitt ≥ 50 (Beträge wie gespeichert, wie überall im Rückblick).
- Höchstens 3 Einträge, sortiert nach Mehrbetrag (Monat − Schnitt), größter zuerst.
- Anzeige: Kategorie mit Icon, Monatsbetrag, „+{Mehrbetrag} ggü. Ø der letzten 6 Monate“.
- Transaktionen ohne gültige Kategorie zählen unter „Unkategorisiert“ wie im Dashboard.

## Oberfläche

Neue Karte im Rückblick zwischen „Kategorien“ und dem Teilen-Knopf, außerhalb des Bereichs, der als Bild geteilt wird.

```
Aufgefallen                               PRO
💸 Größte Ausgabe   Waschmaschine   649,00 €
                    Haushalt · 14. November
📈 Preis gestiegen  Netflix   13,99 → 15,99 €
                    ab 3. November · +24 € im Jahr
⚠️ Mehr als üblich  Restaurants        310 €
                    +180 € ggü. Ø der letzten 6 Monate
```

- Ohne Pro: Karte mit Titel „Aufgefallen“ + PRO-Abzeichen, ein Satz, was dort stünde, und „Was ist enthalten?“ (öffnet die Pro-Übersicht mit Grund-Zeile für dieses Feature). Muster: gesperrte Pro-Karte in `FixedCostsView.xaml`.
- Ohne Monatsdaten (Rückblick zeigt „Noch keine Daten“): Karte wird nicht gezeigt.
- Ein Tipp auf einen Eintrag tut nichts (keine Navigation in diesem Paket).
- Barrierefreiheit: jede Zeile als eine semantische Beschreibung.

## Texte

DE, EN, ES (tú), FR (vous). Begriffe wie im Rest der App (EN „recurring transaction“, ES „movimiento periódico“, FR „opération récurrente“). Neue Keys u. a.: Titel, drei Zeilenbezeichnungen, „ab {0}“, „+{0} im Jahr“, „+{0} ggü. Ø der letzten 6 Monate“, Leerzeile, Satz der gesperrten Karte, Pro-Grund. Die Pro-Übersicht nennt „Aufgefallen“, falls sie eine Funktionsliste hat, sonst keine Änderung.

## Ansätze

- **A (gewählt): eigener Use Case `LoadMonthHighlightsUseCase`** in Application, Rechnung als reine Funktion in Core (`MonthHighlightsCalculator`). Das ViewModel ruft ihn nur mit Pro auf. Free rechnet nichts; der Free-Use-Case bleibt unberührt; gut testbar. Kosten: ein zweiter Ladevorgang beim Öffnen (unkritisch).
- B: `LoadMonthReviewUseCase` erweitern. Ein Ladevorgang, aber Free rechnet Pro-Daten mit und der Free-Use-Case wächst.
- C: Auffälligkeiten beim Buchen speichern. Verworfen: neue Daten im Sync.

Entschieden mit Thomas am 11.12.: Auffälligkeit = Kategorie über ihrem Üblichen (Option 1); Regeln und Oberfläche wie oben; Ansatz A; größte Ausgabe ohne Dauerauftrags-Buchungen.

## Pro-Prüfung

`ILicenseService.HasPro`, wie die Fixkosten-Hinweise. Nach einem Kauf zeigt der Rückblick beim nächsten Laden die Einträge (die Seite lädt beim Erscheinen).

## Für den Umsetzer offen

- Wahl der Emojis/Icons der drei Zeilen.
- Ob der Use Case die 6 Vormonate in einem Repository-Aufruf lädt.
- Pro-Grund-Text und genaue Formulierungen in den vier Sprachen.

## Tests

Rechenfunktion: größte Ausgabe (Umbuchung, Einnahme und Dauerauftrags-Buchung ignoriert, Gleichstand); Preiserhöhung bei Einnahmen-Dauerauftrag ignoriert; Preiserhöhung im Monat, außerhalb, Senkung, zwei Erhöhungen im Monat, Jahresmehrbetrag; Kategorie mit < 3 Vormonaten, unter/über den Schwellen, nur Monate mit Ausgaben im Schnitt, Obergrenze 3 und Sortierung. ViewModel: ohne Pro gesperrt und kein Use-Case-Aufruf, mit Pro Einträge, leere Zeile. Use Case: lädt Monat + 6 Vormonate, Prognose-Einträge nicht enthalten.
