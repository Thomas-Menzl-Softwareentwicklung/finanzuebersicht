# 1.29 Paket 1: Vertragsdaten, Preisverlauf und Sync v2

Stand 10.12.2026. Konzept: „Plan 1.28 und 1.29“ (claude.ai/artifact/WDk1czmsDveWaawrKpUduR), Abschnitt „1.29: PR-Pakete“, Paket 1. Entwurf der Oberfläche: Artboard „Vertrag“ in claude.ai/artifact/9q7rrtVc8ecDJu2VQczfkH.

## Warum

1.29 verkauft neue Pro-Funktionen rund um Fixkosten: Vertragsangaben mit letztem Kündigungstag (Paket 2), Preiserkennung (Paket 3), Mitteilungen (Paket 5) und „Aufgefallen“ im Rückblick (Paket 6). Alle brauchen dieselben neuen Daten am Dauerauftrag. Paket 1 legt diese Daten an und sorgt dafür, dass sie über iCloud-Sync und Backup nicht verloren gehen. Es bringt keine sichtbare Oberfläche.

## Ziele

- Ein Dauerauftrag kann optional Vertragsangaben tragen: Laufzeit bis, Kündigungsfrist (Zahl und Einheit), Verlängerung, Erinnerung vor dem letzten Kündigungstag.
- Ein Dauerauftrag kann einen Preisverlauf tragen: Liste aus „Betrag ab Datum“.
- Beides übersteht Speichern und Laden, Backup und Wiederherstellen sowie den iCloud-Sync zwischen 1.29-Geräten unverändert.
- Ein Gerät mit 1.28 kann die neuen Angaben nicht mehr überschreiben, weil sein Sync pausiert, bis es aktualisiert ist.
- Die Meldung beim pausierten Sync gibt es in DE, EN, ES und FR, und sie fordert klar zum Update auf.

## Nicht-Ziele

- Keine Oberfläche: Formular, Anzeige und Pro-Hinweis kommen in Paket 2.
- Keine Berechnung des letzten Kündigungstags (Paket 2) und keine Fortschreibung des Preisverlaufs beim Buchen (Paket 3). Paket 1 speichert und überträgt die Daten nur.
- Keine Verträge ohne Dauerauftrag.
- Kein Pro-Gate auf Datenebene: Die Daten sind immer da, Pro steuert erst die Oberfläche.

## Anti-Ziele

- Ein 1.28-Gerät verwirft stillschweigend die Vertragsangaben oder den Preisverlauf und schreibt das in iCloud zurück.
- Ein Backup aus 1.29 wird in 1.28 wiederhergestellt und verliert dabei die neuen Angaben, ohne dass jemand es merkt.
- Bestehende Daueraufträge ändern sich durch das Update in irgendeiner Weise.

## Ansätze

1. **Eigenes Objekt am Dauerauftrag (gewählt).** `RecurringTransaction` bekommt `Contract` (`ContractTerms?`, leer = kein Vertrag) und `PriceHistory` (Liste). Der Sync überträgt den Dauerauftrag schon als vollständiges JSON, das Backup speichert ihn als JSON. Die neuen Daten reisen damit ohne Codec-Änderung mit. „Hat einen Vertrag“ heißt: `Contract` ist nicht leer.
2. Einzelne Felder direkt am Dauerauftrag: weniger Code, aber ein unübersichtlicher Dauerauftrag und eine Vertragsprüfung über viele Felder. Verworfen.
3. Verträge als eigener Datentyp mit eigenem Sync-Typ: nötig nur für Verträge ohne Dauerauftrag, die das Konzept nicht vorsieht. Bringt Löschregeln und verwaiste Einträge. Verworfen.

Thomas hat sich am 10.12. für Ansatz 1 entschieden.

## Entscheidungen

- **Kündigungsfrist als Zahl plus Einheit** (Tage, Wochen, Monate). Entscheidung von Thomas am 10.12. („sauberer“). Zum Beispiel 14 Tage, 4 Wochen, 3 Monate.
- **Verlängerung:** um N Monate, oder „danach monatlich kündbar“. Das deckt die übliche Regel seit 2022 ab: nach der Mindestlaufzeit mit einem Monat Frist kündbar.
- **Kündigungserinnerung als eigenes Feld.** Das vorhandene `ReminderDaysBefore` gilt für fällige Buchungen und bleibt unverändert.

## Datenmodell

In `Finanzuebersicht.Core/Models`:

- `ContractTerms`
  - `MinimumTermEnd` (`DateTime`, nur Datum): Laufzeit bis.
  - `NoticePeriod` (`int`, ≥ 1) und `NoticePeriodUnit` (`Days`, `Weeks`, `Months`).
  - `RenewalMonths` (`int`, ≥ 0): Verlängerung um N Monate. `0` heißt: danach monatlich kündbar.
  - `CancellationReminderDays` (`int`, ≥ 0): Tage vor dem letzten Kündigungstag. `0` heißt: keine Erinnerung.
- `PriceChange`
  - `ValidFrom` (`DateTime`, nur Datum).
  - `Amount` (`decimal`, positiv wie `Betrag`).
- `RecurringTransaction`
  - `Contract` (`ContractTerms?`, Standard `null`).
  - `PriceHistory` (`List<PriceChange>`, Standard leer, aufsteigend nach `ValidFrom`).

Alte Daten ohne diese Felder laden mit `Contract = null` und leerem `PriceHistory`. Bestehende Daueraufträge bekommen keinen erzeugten Preisverlauf. Den füllt Paket 3 ab dem Zeitpunkt, ab dem es Änderungen gibt.

Die Enum-Werte werden im JSON so gespeichert wie die übrigen Enums des Projekts (Lokalspeicher, Backup und Sync-Payload nutzen dieselben Optionen). Der Builder prüft, ob das Zahl oder Name ist, und hält es einheitlich.

Die Wertebereiche oben setzt erst die Oberfläche in Paket 2 durch. Paket 1 lehnt beim Laden nichts ab.

## Backup

- `BackupService.CurrentSchemaVersion` steigt von 3 auf 4.
- Neuer `V3ToV4Migrator`: tut inhaltlich nichts, weil die neuen Felder optional sind. Er existiert, damit die Migrationskette lückenlos bleibt.
- Wirkung: 1.28 lehnt ein 1.29-Backup mit der vorhandenen Meldung „Schema incompatible“ ab, statt still Daten zu verlieren. 1.29 liest Backups der Versionen 1 bis 3 wie bisher.

## Sync

- `CloudSyncSchema.CurrentVersion` steigt von 1 auf 2.
- **SyncMeta auf 2 heben:** Heute schreibt nur `EnableCloudSyncUseCase` den SyncMeta-Datensatz. 1.29 schreibt ihn mit Version 2 neu,
  1. beim ersten Sync-Lauf nach dem Start, wenn der Sync eingeschaltet ist und die zuletzt gesehene Version unter 2 liegt, und
  2. wenn ein eingehender SyncMeta-Datensatz eine Version unter 2 trägt. Das passiert, wenn ein 1.28-Gerät den Sync neu einschaltet und Version 1 schreibt.
- **Wirkung auf 1.28:** Die vorhandene Sperre (`TryPauseForNewerSchemaAsync`, `IsSyncEnabledAsync`) pausiert den Sync, sobald Version 2 ankommt. Ab dann sendet das Gerät nichts mehr.
- **Nach dem Update eines pausierten Geräts (Ergänzung nach dem Review):** 1.28 überspringt beim Pausieren den ganzen Abruf, der SyncMeta 2 enthielt. Das Änderungs-Token ist danach aber schon weitergerückt. Deshalb speichert 1.29 zusätzlich `AppSchemaVersion`, die Schema-Version der App, die den Sync zuletzt gestartet hat (1.28 schreibt sie nicht, also gilt dort 1). Ist beim Start `SchemaVersionSeen` größer als diese Version, setzt 1.29 den Abrufstand zurück und holt alles neu. „Letzte Änderung gewinnt“ behält dabei neuere lokale Änderungen. Die gespeicherte Pause-Meldung wird gelöscht.
- **Pause und `SyncNow`:** Nach dem Abruf wartet `SyncNow`, bis die eingegangenen Datensätze angewendet sind, und sendet nichts mehr, wenn dabei pausiert wurde. Sonst würde es die Pause-Meldung löschen oder die Pause aufheben. Die Einstellungen erkennen die Pause an `SchemaVersionSeen > CurrentVersion` und zusätzlich am gespeicherten Text, den 1.28 hinterlassen hat.
- **Bekanntes Restrisiko:** Ein 1.28-Gerät, das den Sync gerade neu einschaltet, kann zwischen seinem Einschalten und dem nächsten Zurückschreiben von Version 2 kurz synchronisieren. Bearbeitet es in diesem Fenster einen Dauerauftrag mit Vertrag, gehen dessen Vertragsangaben verloren. Das Fenster ist klein und der Fall selten (Neueinrichtung eines Altgeräts nach dem Update eines anderen). Wir nehmen es hin.
- **Codec:** Der Payload ist das serialisierte Objekt. Eine Änderung ist nicht zu erwarten. Ein Test prüft den Hin- und Rückweg mit Vertrag und Preisverlauf.

## Übersetzte Pause-Meldung

- Heute speichert die Sperre den festen englischen Text `CloudSyncSchema.TooNewError` in `metadata.LastError`. Die Einstellungen zeigen ihn über `Sync_Error` an.
- Neu: Die Einstellungen erkennen den Fall „Schema zu neu“ und zeigen einen eigenen, übersetzten Text. Zum Beispiel DE: „iCloud-Sync ist pausiert, weil ein anderes Gerät eine neuere Version von Finanzübersicht nutzt. Aktualisiere die App über den App Store, dann läuft der Sync weiter.“ Dazu kommen EN, ES und FR.
- Wie der Fall erkannt wird, entscheidet der Builder: ein fester Code statt Freitext in `LastError` oder ein Vergleich mit `SchemaVersionSeen > CurrentVersion`. Anzeigetexte gehören nicht in Core.
- Die Meldung wirkt erst bei Geräten ab 1.29, also in einer späteren Schema-Runde. 1.28-Geräte zeigen weiter den englischen Text. Das lässt sich nicht nachträglich ändern.

## Tests (Mindestumfang)

- Laden alter JSON-Daten ohne neue Felder: `Contract == null`, `PriceHistory` leer, alle anderen Werte unverändert.
- Speichern und Laden eines Dauerauftrags mit Vertrag (jede Einheit, `RenewalMonths` 0 und 12) und Preisverlauf: identisch.
- Backup und Wiederherstellen mit den neuen Feldern. Ein v3-Backup migriert auf v4. Ein v5-Backup wird abgelehnt.
- Sync-Payload mit Vertrag und Preisverlauf: Hin- und Rückweg identisch.
- Ein Gerät mit `CurrentVersion = 1` sieht SyncMeta 2: Es pausiert und sendet nichts. Die vorhandenen Tests werden auf 2 und 3 angepasst.
- Ein 1.29-Gerät mit gesehener Version 1 schreibt beim Start SyncMeta 2. Bei eingehendem SyncMeta 1 schreibt es 2 zurück.
- Bearbeiten über das bestehende Formular (`SaveRecurringTransactionDetailUseCase`) und Buchen (`BookDueRecurringInstanceUseCase`) behalten `Contract` und `PriceHistory`. Beide ändern heute das vorhandene Objekt, der Test hält das fest.
- `SyncPersistenceFieldsTests` kennt die neuen Felder.
- Pause-Meldung: Die Einstellungen zeigen den übersetzten Text, alle vier Sprachen haben den Schlüssel.

## Dem Builder überlassen

Namen der Enum-Werte, Platz der Erkennung „Schema zu neu“, ob `PriceHistory` beim Laden sortiert wird, und der genaue Ort des SyncMeta-Neuschreibens im Orchestrator. Der Ablauf oben muss dabei eingehalten werden.
