# 1.29 Paket 4: Widgets (Pro)

Stand 10.12.2026. Konzept: „Plan 1.28 und 1.29“ (claude.ai/artifact/WDk1czmsDveWaawrKpUduR), Paket 4. Entwurf: Artboard „Pro-Widgets“ (`Main.dc.html`) in claude.ai/artifact/9q7rrtVc8ecDJu2VQczfkH. Grundlage: `LoadFreeToSpendUseCase` aus 1.28 („Frei verfügbar“ und Budget-Tempo), Sparziele (`SparZiel`, `sparziele.json`), das Schnellerfassungs-Widget mit App Group und Embed-Pipeline (`Finanzuebersicht/Platforms/iOS/Widgets/README.md`).

## Warum

„Frei verfügbar“ steht seit 1.28 kostenlos im Dashboard. Mit Pro soll man die Zahl sehen, ohne die App zu öffnen: auf dem Home-Bildschirm und auf dem Sperrbildschirm. Die Widgets sind eines der Verkaufsargumente von 1.29 und kommen in Paket 8 auf die Store-Screenshots.

## Ziele

- **Home-Bildschirm** (iPhone und iPad), wie im Entwurf:
  - **Frei verfügbar** (klein): Betrag, „noch 11 Tage · 37 €/Tag“, Balken mit Tempo-Strich.
  - **Sparziel** (klein): Ring mit Prozent, „Urlaub · 2.040 / 3.000 €“. Das Ziel ist einstellbar.
  - **Budget-Tempo** (mittel): Kopf „Budget-Tempo · Dezember“ mit „45 € unter Plan“, Zeilen Gesamt plus Kategorien mit Balken, Tempo-Strich und Prozent. Fußzeile „Ohne Fixkosten · Strich = Plan für heute“.
- **Sperrbildschirm** (rund, rechteckig, eine Zeile). Was angezeigt wird, ist einstellbar (Thomas, 10.12., Variante C):
  - Frei verfügbar (Vorgabe),
  - ein Sparziel,
  - eine Budget-Kategorie,
  - Nächste Fixkosten („Miete in 3 Tagen“).
- **Einstellen** wie bei iOS üblich: lange drücken → „Widget bearbeiten“. Ohne Auswahl zeigt das Sparziel-Widget das erste Ziel.
- **Datenschutz** (Thomas, 10.12., Variante A): Zahlen auf dem Sperrbildschirm werden ausgeblendet, solange das iPhone gesperrt ist. Das gilt für alle Nutzer, mit oder ohne App-Sperre. In Einstellungen → Widgets lässt es sich abschalten (Vorgabe: an).
  - Ausgeblendet wird **alles Finanzielle** (Thomas, 10.12.): Beträge, Prozente, Ringe, Balken und „in 3 Tagen“. Sichtbar bleiben nur die Überschrift und der Name (etwa „Urlaub“, „Miete“).
  - Schalter: „Zahlen auf dem Sperrbildschirm ausblenden“.
- **Ohne Pro:** In der Widget-Galerie stehen die Widgets mit Beispielzahlen. Ein platziertes Widget zeigt Beispielzahlen mit dem Hinweis „Mit Pro freischalten“. Ein Tipp öffnet die App mit der Pro-Übersicht.
- Texte in DE, EN, ES und FR.

## Nicht-Ziele

- Kein Mac-Widget. Es wartet auf den Apple-Silicon-Mac und das neue Xcode (Konzept, 03.12.).
- Keine großen Widgets und kein „Nächste Fixkosten“-Home-Widget (der große Mac-Entwurf entfällt mit dem Mac).
- Keine interaktiven Knöpfe in den neuen Widgets. Ein Tipp öffnet nur die App.
- Kein Buchen und Rechnen im Widget. Fällige Daueraufträge werden weiter beim App-Start gebucht.
- Keine Store-Screenshots mit Widgets. Das ist Paket 8.

## Anti-Ziele

- **Andere Zahl als im Dashboard:** Das Widget zeigt für denselben Tag genau den Betrag, den das Dashboard zeigt.
- **Zahlen vom Vormonat:** Nach dem Monatswechsel zeigt kein Widget alte Beträge, solange die App nicht geöffnet wurde.
- **Beträge auf dem gesperrten Gerät** gegen die Einstellung.
- **Ein kaputter oder fehlender Snapshot** lässt kein Widget abstürzen. Es zeigt dann „App öffnen“.
- **Das Schnellerfassungs-Widget geht kaputt:** Es bleibt unverändert nutzbar.

## Ansätze

1. **Die App schreibt den aktuellen Stand, das Widget rechnet den Tag nach.** Kleine Datei mit Rohwerten, Swift rechnet Tage, Tagesbetrag, Strich und „in 3 Tagen“. Nachteil: Rechnung doppelt in C# und Swift, Swift ohne Tests, kann vom Dashboard abweichen.
2. **Die App rechnet jeden Tag bis Monatsende vor, das Widget zeigt nur an.** Ein fertiger Eintrag pro restlichem Tag (höchstens 31). Die Rechnung bleibt in C#, getestet, identisch zum Dashboard. Swift zeichnet nur.
3. **Das Widget liest die Datendateien der App.** Verworfen: ganze Logik doppelt, Daten müssten in die App Group umziehen.

**Gewählt: Ansatz 2** (Thomas, 10.12.). Grenze für beide Ansätze: Buchungen, die seit dem letzten Öffnen fällig wurden, und Änderungen von anderen Geräten sieht das Widget erst nach dem nächsten App-Start.

## Wie es gebaut wird

### Snapshot (C#, Application)

- Neuer Use Case in `Finanzuebersicht.Application/UseCases/Widgets/`, etwa `BuildWidgetSnapshotUseCase`. Er erzeugt ein `WidgetSnapshot`-Objekt, kein I/O.
- Für **jeden Tag von heute bis Monatsende** ein Tageseintrag. Die Werte kommen aus `LoadFreeToSpendUseCase.ExecuteAsync(today: tag)`. Damit sind sie für heute identisch mit dem Dashboard. Für spätere Tage gilt die Annahme, dass bis dahin nichts gebucht wird.
- Ein Tageseintrag enthält:
  - Datum, `HasBudget`, Frei verfügbar, Tagesbetrag, restliche Tage;
  - Tempo: Verhältnis ausgegeben, erwartetes Verhältnis (Strich), Abweichung zum Plan, Pace-Stufe;
  - Kategorien mit Budget: Id, Name, Verhältnis ausgegeben und eigene Pace-Stufe.
    - Das Verhältnis ist das von „Frei verfügbar“ (Thomas, 10.12.): freie Ausgaben geteilt durch Budget minus Fixkosten, also `FreeToSpendCategory.SpentRatio`. Es ist bewusst nicht die Zahl der Budget-Hinweise im Dashboard (alle Ausgaben durch Budget), damit der Tempo-Strich auch bei Kategorien mit Fixkosten stimmt.
    - Die Pace-Stufe pro Kategorie wird in C# berechnet, nach derselben Regel wie für den Gesamtbetrag (`PaceFor`, Toleranz 1 €) (meine Entscheidung).
    - Namen kommen aus dem Kategorie-Repository.
    - Reihenfolge: die größte Abweichung über dem Plan zuerst, bei Gleichstand nach Name (meine Entscheidung);
  - nächste Fixkosten: der nächste noch nicht gebuchte Dauerauftrag (aktiv, Ausgabe, alle Kategorien) mit Datum ab diesem Tag. Er enthält Titel, Datum, Betrag und Tage bis dahin. Er darf nach dem Monatsende liegen.
- Einmal pro Snapshot:
  - Schema-Version, Erstellzeit, Monatsende („gültig bis“);
  - Währungscode (`IDisplayCurrencyService.CurrencyCode`) und Sprache;
  - `hasPro` und die Einstellung „Beträge auf dem Sperrbildschirm ausblenden“;
  - Sparziele: Id, Titel, Icon, Ziel- und aktueller Betrag. Der aktuelle Betrag ist derselbe wie in der App, also `AktuellerBetrag` plus verknüpfte Buchungen wie in `LoadSparZieleUseCase` (meine Entscheidung);
  - Kategorien mit Budget im Monat, für die Auswahl.
- Kein Budget im Monat: Die Tageseinträge haben `HasBudget = false`, das Widget zeigt „Lege Budgets an“.

### Schreiben und Neuladen (MAUI, nur iOS)

- Der Snapshot wird als JSON (camelCase) in die App Group geschrieben, Dateiname als Konstante in `AppGroupIds`, atomar, wie bei den Schnellerfassungs-Dateien.
- Geschrieben wird, danach folgt `WidgetTimelineReloader.ReloadAll()`:
  - beim Start und beim Resume, nach Sync, Preiserkennung und dem Buchen fälliger Daueraufträge;
  - bei `IAppEvents.DataChanged`, `LanguageChanged` und `CurrencyChanged`;
  - bei Änderungen am Pro-Status;
  - beim Umschalten der Sperrbildschirm-Einstellung.
- Mehrere Auslöser kurz hintereinander werden zusammengefasst, damit nicht bei jeder Buchung 31 Berechnungen laufen. Die Zeitspanne wählt der Builder.
- Im Screenshot-Demo-Modus wird nichts geschrieben, wie bei `PublishWidgetSharedState`.
- Mac Catalyst und Windows schreiben keinen Snapshot.

### Pro-Übersicht per Link

- Neuer Link `finanzuebersicht://pro` in `App.HandleAppLinkAsync`. Er öffnet die Pro-Übersicht mit einer neuen Quelle `ProOverviewSource.Widget`. App-Sperre und Kaltstart werden wie beim vorhandenen Link `quick-expense` behandelt.

### Einstellung

- In Einstellungen → Widgets ein Schalter „Zahlen auf dem Sperrbildschirm ausblenden“ mit kurzer Erklärung. Er wird lokal gespeichert, nicht synchronisiert: Es ist eine Geräte-Einstellung.

### Widgets (Swift, WidgetKit)

- Die neuen Widgets kommen in die vorhandene Extension `QuickExpenseWidget`, jeweils in eine eigene Swift-Datei. Statt `@main` am Schnellerfassungs-Widget gibt es ein `WidgetBundle` mit allen Widgets. Bundle-ID, App Group und Embed bleiben gleich.
- Die Widgets nutzen `AppIntentConfiguration` (iOS 17, das Deployment-Ziel ist schon 17.0). Die Auswahllisten für Sparziel und Kategorie kommen aus dem Snapshot.
- Timeline:
  - ein Eintrag pro Tag um Mitternacht, aus dem passenden Tageseintrag;
  - nach dem Monatsende ein Eintrag „App öffnen“;
  - Reload-Policy: nach dem letzten Tag.
- Ein Tageseintrag fehlt, der Snapshot ist nicht lesbar oder seine Schema-Version ist unbekannt: Das Widget zeigt „App öffnen“.
- **Datenschutz:**
  - Alle Zahlen in den Sperrbildschirm-Widgets (Beträge, Prozente, Ringe, Balken, „in 3 Tagen“) bekommen `.privacySensitive()`, wenn die Einstellung an ist. iOS blendet sie dann aus, solange das Gerät gesperrt ist. Überschrift und Name bleiben sichtbar.
  - Nachtrag 11.12. (TestFlight 1.29.1): iOS schwärzt `.privacySensitive()` nur, wenn in Einstellungen → Face ID & Code → „Bei Sperre Zugriff erlauben“ der Schalter „Sperrbildschirm-Widgets“ aus ist (ab Werk an). Thomas hat entschieden: kein Data-Protection-Entitlement (würde gesperrt alle Widgets der Extension inkl. Schnell-Ausgabe zum Platzhalter machen), stattdessen erklärt der Hinweistext unter dem Schalter die iOS-Einstellung.
  - Für Home-Widgets im StandBy gilt dasselbe (siehe Builder-Spielraum).
- **Ohne Pro:** Die Widgets zeigen feste Beispielzahlen wie im Entwurf (412 €, Urlaub 68 %) mit „Mit Pro freischalten“. `widgetURL` ist dann `finanzuebersicht://pro`.
- **Mit Pro:** Ein Tipp öffnet die App ohne bestimmtes Ziel.
- Farben wie im Entwurf: grün bei „unter Plan“ und „im Plan“, orange bei „über Plan“, rot bei „über Budget“ (`FreeToSpendPace`), für den Gesamtbetrag und jede Kategorie aus ihrer Pace-Stufe. Auf dem Sperrbildschirm einfarbig, wie iOS es vorgibt.
- Beträge formatiert Swift mit dem Währungscode aus dem Snapshot und der Sprache aus `preferredLanguage`. Der große Betrag erscheint ohne Nachkommastellen („412 €“), wie im Entwurf.
- Texte über `Localizable.xcstrings` der Extension, in den vier Sprachen.

## Tests

- C#: Der Snapshot-Use-Case ist mit Unit-Tests abgedeckt. Dazu gehören:
  - Tageseinträge bis Monatsende;
  - heute = Dashboard-Wert;
  - letzter Tag des Monats;
  - kein Budget;
  - nächste Fixkosten über den Monatswechsel, schon gebucht oder übersprungen;
  - Kategorie-Verhältnis, Pace pro Kategorie und Reihenfolge;
  - Sparziel-Stand mit verknüpften Buchungen;
  - leere Sparziele;
  - JSON-Form mit camelCase.
- Das Zusammenfassen der Auslöser wird ebenfalls getestet.
- Swift: Die Extension muss mit `build-release.sh` bauen, und der iOS-Build muss die `.appex` enthalten. Sichtprüfung im Simulator: Home- und Sperrbildschirm-Widgets, mit und ohne Pro.

## Spielraum für den Builder

- Namen der Klassen, Dateien und JSON-Felder; ob `LoadFreeToSpendUseCase` für die Tage intern umgebaut wird, damit die Repositories nur einmal gelesen werden.
- Wie lange das Zusammenfassen der Auslöser wartet.
- Wie viele Kategorien das mittlere Widget zeigt (Entwurf: Gesamt plus drei). Die Auswahl richtet sich nach der Dashboard-Reihenfolge.
- Ob `.privacySensitive()` auch für Home-Widgets im StandBy gilt.
- Layout-Details, solange sie dem Entwurf folgen.
