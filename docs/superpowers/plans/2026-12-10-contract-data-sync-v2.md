# Vertragsdaten, Preisverlauf und Sync v2: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Ziel:** Daueraufträge tragen optional Vertragsangaben und einen Preisverlauf. Beides übersteht Speichern, Backup und iCloud-Sync, und 1.28-Geräte pausieren, statt die Daten zu überschreiben.

**Architektur:** Zwei neue Modellklassen in Core werden als `Contract` und `PriceHistory` an `RecurringTransaction` gehängt. Speicher, Backup und Sync-Payload serialisieren das Objekt bereits vollständig per System.Text.Json (camelCase, Enums als Zahl), deshalb braucht es dort keine Codec-Änderung. Neu sind Backup-Schema 4 mit einem leeren Migrator, Sync-Schema 2 mit Neuschreiben des SyncMeta-Datensatzes und eine übersetzte Pause-Meldung in der Presentation-Schicht.

**Tech Stack:** .NET 10, C#, xUnit, NSubstitute, System.Text.Json, resx-Ressourcen.

**Spec:** `docs/superpowers/specs/2026-12-10-contract-data-sync-v2-design.md`

## Globale Vorgaben

- Arbeitsverzeichnis `Finanzuebersicht-129` (lokaler Worktree, Repo-Root), Branch `claude/1.29-contract-data`, Basis `origin/develop`. Bleibt auf .NET 10. `~/.dotnet11` wird nicht verwendet.
- Testlauf: `dotnet test Finanzuebersicht.Tests/Finanzuebersicht.Tests.csproj`. Ausgabe in eine Datei umleiten und das Ende lesen.
- Keine Oberfläche, keine Berechnung des Kündigungstags, kein Fortschreiben des Preisverlaufs. Das gehört zu den Paketen 2 und 3.
- Bestehende Daueraufträge dürfen sich durch das Update nicht ändern. Standardwerte: `Contract = null`, `PriceHistory` leer.
- Neue Texte immer in vier Dateien: `Finanzuebersicht/Resources/Strings/AppResources.resx` (EN), `.de.resx`, `.es.resx`, `.fr.resx`. Anzeigetexte gehören nicht in Core.
- Commits: Gitmoji plus Conventional Commits auf Deutsch, mit der Zeile `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` am Ende.

## Schwerpunkte für das Review

1. **SyncMeta-Neuschreiben darf keine Schleife erzeugen.** Ein 1.29-Gerät, das seinen eigenen SyncMeta-Datensatz mit Version 2 zurückbekommt, schreibt nicht erneut. Testbezug: Task 3, `ApplyRemote_WhenSyncMetaIsCurrentVersion_DoesNotRewrite`.
2. **Fortgeschriebene Installationen mit gesehener Version 1** (eingeschaltet unter 1.28) heben beim ersten Start einmal auf 2. Ein zweiter Start schreibt nichts mehr. Testbezug: Task 3, `StartIfEnabled_WhenSchemaSeenIsCurrent_DoesNotEnqueueSyncMeta`.
3. **Ein Preisverlauf aus einem älteren Backup** fehlt im JSON und lädt als leere Liste, nicht als `null`. Testbezug: Task 1, Prüfung von `Deserialize_LegacyRecurringJson_WithoutContractFields_UsesDefaults`.
4. **Explizites JSON `"contract": null`** aus einem 1.29-Gerät ohne Vertrag lädt als `null` und wirft nicht. Testbezug: Task 1, `RoundTrip_RecurringWithoutContract_KeepsNull`.
5. **Die alte englische `LastError` einer 1.28-Installation**, die nach dem Update noch gespeichert ist, wird ebenfalls übersetzt angezeigt. Erkannt wird sie am selben Konstantentext. Testbezug: Task 4.

---

### Task 1: Datenmodell Vertrag und Preisverlauf

**Dateien:**
- Neu: `Finanzuebersicht.Core/Models/ContractTerms.cs` und `Finanzuebersicht.Core/Models/NoticePeriodUnit.cs` mit Namespace `Finanzuebersicht.Models`
- Neu: `Finanzuebersicht.Core/Models/PriceChange.cs`
- Ändern: `Finanzuebersicht.Core/Models/RecurringTransaction.cs`
- Tests: `Finanzuebersicht.Tests/Models/SyncPersistenceFieldsTests.cs` (vorhandene `JsonOptions` nutzen), `Finanzuebersicht.Tests/Application/UseCases/SaveRecurringTransactionDetailUseCaseTests.cs`, `Finanzuebersicht.Tests/Application/UseCases/RecurringTransactions/BookDueRecurringInstanceUseCaseTests.cs`

**Schnittstellen:**
- Liefert:
  - `public enum NoticePeriodUnit { Days = 0, Weeks = 1, Months = 2 }`
  - `public class ContractTerms { DateTime MinimumTermEnd; int NoticePeriod = 1; NoticePeriodUnit NoticePeriodUnit = Months; int RenewalMonths; int CancellationReminderDays; }` (Auto-Properties mit `get; set;`)
  - `public class PriceChange { DateTime ValidFrom; decimal Amount; }`
  - `RecurringTransaction.Contract` (`ContractTerms?`, Standard `null`)
  - `RecurringTransaction.PriceHistory` (`List<PriceChange>`, Standard `new()`)

- [ ] **Schritt 1: Fehlschlagende Tests schreiben** in `SyncPersistenceFieldsTests`:
  - `Deserialize_LegacyRecurringJson_WithoutContractFields_UsesDefaults`: JSON eines Dauerauftrags ohne `contract` und `priceHistory`, aber mit `id`, `titel`, `betrag` und `reminderDaysBefore: 3`. Erwartung: `Contract` ist `null`, `PriceHistory` ist nicht `null` und leer, `ReminderDaysBefore == 3`, `Betrag` unverändert.
  - `RoundTrip_RecurringWithContractAndPriceHistory_IsUnchanged`, als `[Theory]` über `(NoticePeriodUnit.Days, 14, 0)`, `(Weeks, 4, 12)` und `(Months, 3, 12)`. Gefüllt werden `MinimumTermEnd = 2027-03-31`, `CancellationReminderDays = 14` und `PriceHistory` mit `[2025-01-01 → 34.90m, 2026-01-01 → 39.90m]`. Nach Serialisieren und Deserialisieren sind alle Werte gleich und die Reihenfolge bleibt erhalten.
  - `RoundTrip_RecurringWithoutContract_KeepsNull`: Erwartung: Das JSON enthält `"contract": null`. Nach dem Deserialisieren ist `Contract` `null`, und `PriceHistory` ist leer.

- [ ] **Schritt 2: Lauf mit Filter `--filter FullyQualifiedName~SyncPersistenceFieldsTests`.** Erwartet: Build-Fehler, weil `ContractTerms` und `PriceChange` noch fehlen.

- [ ] **Schritt 3: Typen und Properties anlegen**, wie unter „Schnittstellen“ beschrieben. Kurze XML-Doku auf Deutsch, so wie in `RecurringTransaction`. Der Wert `RenewalMonths = 0` bedeutet: nach Ablauf monatlich kündbar.

- [ ] **Schritt 4: Erhaltungstests schreiben.** Sie laufen sofort grün, weil beide Use Cases das vorhandene Objekt ändern. Das ist gewollt: Die Tests halten das Verhalten fest.
  - In `SaveRecurringTransactionDetailUseCaseTests`: `Execute_ExistingRecurringWithContract_KeepsContractAndPriceHistory`. Das gespeicherte Objekt hat dieselbe `Contract`-Instanz beziehungsweise dieselben Werte und denselben `PriceHistory`-Inhalt.
  - In `BookDueRecurringInstanceUseCaseTests`: `Execute_RecurringWithContract_KeepsContractAndPriceHistory`.
  - Den Testaufbau aus den vorhandenen Tests derselben Datei übernehmen (Zeile 132 beziehungsweise 14).

- [ ] **Schritt 5: Lauf mit Filter `SyncPersistenceFieldsTests|SaveRecurringTransactionDetailUseCaseTests|BookDueRecurringInstanceUseCaseTests`.** Erwartet: alle grün.

- [ ] **Schritt 6: Commit** mit der Nachricht `✨ feat(dauerauftrag): Vertragsangaben und Preisverlauf im Datenmodell`.

### Task 2: Backup-Schema 4

**Dateien:**
- Neu: `Finanzuebersicht.Core/Services/Migrations/V3ToV4Migrator.cs` (Vorlage: `V2ToV3Migrator`)
- Ändern: `Finanzuebersicht.Infrastructure/Services/BackupService.cs:38` (`CurrentSchemaVersion = 4`)
- Ändern: `Finanzuebersicht.Infrastructure/DependencyInjection/InfrastructureServiceCollectionExtensions.cs:41`, eine Zeile `AddSingleton<IDataMigrator, …V3ToV4Migrator>()` ergänzen
- Tests: `Finanzuebersicht.Tests/Services/DataMigrationTests.cs`, `Finanzuebersicht.Tests/Services/BackupRestoreIntegrationTests.cs`, `Finanzuebersicht.Tests/Services/BackupServiceTests.cs`

**Schnittstellen:**
- Verwendet: `RecurringTransaction.Contract` und `PriceHistory` aus Task 1
- Liefert: `V3ToV4Migrator : IDataMigrator` mit `FromVersion => 3` und `ToVersion => 4`. Gibt die Daten unverändert zurück.

- [ ] **Schritt 1: Fehlschlagende Tests schreiben.**
  - `DataMigrationTests.MigrateAsync_FromV3_ReachesV4_FilesUnchanged`: Ein v3-Archiv mit einer `recurring.json` wird durch die Kette aus V1→V2, V2→V3 und V3→V4 migriert. Erwartung: `SchemaVersion == 4`, Dateiinhalt identisch.
  - `BackupRestoreIntegrationTests.BackupAndRestore_RecurringWithContractAndPriceHistory_RoundTrips`: Aufbau wie beim vorhandenen Test um Zeile 66. Der Dauerauftrag bekommt einen Vertrag (Months, 3, 12) und zwei Preisänderungen. Nach dem Wiederherstellen sind die Werte gleich, und das Backup trägt `SchemaVersion == 4`.
  - `BackupServiceTests`: Der vorhandene Fall mit `SchemaVersion = 3` bei Zeile 241 bleibt ein gültiges Backup, das migriert wird. Neu ist der Fall `RestoreBackupAsync_RejectsSchemaVersion5`, der wie der Fall mit 999 abgelehnt wird.

- [ ] **Schritt 2: Lauf mit Filter `DataMigrationTests|Backup`.** Erwartet: FAIL, weil `V3ToV4Migrator` fehlt und die Version 3 ist.

- [ ] **Schritt 3: Migrator, Konstante und Registrierung umsetzen.** Andere Tests, die Version 3 als aktuell voraussetzen, auf 4 anpassen. Keinen anderen Test lockern.

- [ ] **Schritt 4: Erneuter Lauf mit Filter `DataMigrationTests|Backup`.** Erwartet: alle grün.

- [ ] **Schritt 5: Commit** mit der Nachricht `🗃️ feat(backup): Schema-Version 4 für Vertragsangaben`.

### Task 3: Sync-Schema 2 und SyncMeta neu schreiben

**Dateien:**
- Ändern: `Finanzuebersicht.Core/Sync/CloudSyncSchema.cs` (`CurrentVersion = 2`)
- Neu: `Finanzuebersicht.Application/UseCases/Sync/SyncMetaRecordFactory.cs`
- Ändern: `Finanzuebersicht.Application/UseCases/Sync/EnableCloudSyncUseCase.cs`. Die private Methode `CreateSyncMetaRecord` entfällt, stattdessen wird die Factory aufgerufen.
- Ändern: `Finanzuebersicht.Application/UseCases/Sync/CloudSyncOrchestrator.cs` (`StartIfEnabledAsync`) und `CloudSyncOrchestrator.Apply.cs` (`ApplySyncMetaAsync`)
- Tests: `Finanzuebersicht.Tests/Application/UseCases/Sync/CloudSyncOrchestratorTests.cs`, `EnableCloudSyncUseCaseTests.cs`

**Schnittstellen:**
- Verwendet: `RecurringTransaction.Contract` und `PriceHistory` aus Task 1
- Liefert: `internal static class SyncMetaRecordFactory { public static CloudSyncRecordDto Create(); }`. Der Datensatz hat `EntityType = SyncMeta`, `Id = CloudSyncSchema.RecordName`, `UpdatedAt = DateTime.UtcNow` und den Payload `{"schemaVersion":<CurrentVersion>}`, camelCase.

- [ ] **Schritt 1: Fehlschlagende Tests in `CloudSyncOrchestratorTests` schreiben.**
  - `StartIfEnabled_WhenSchemaSeenBelowCurrent_EnqueuesSyncMetaAndRaisesSeen`: Aufbau `SyncMetadata { SyncEnabled = true, SchemaVersionSeen = 1 }`. Nach `StartIfEnabledAsync` enthält `transport.EnqueuedUpserts` genau einen SyncMeta-Datensatz, dessen Payload `schemaVersion` gleich 2 ist. Außerdem gilt `metadata.SchemaVersionSeen == 2`, und `metadataStore.SaveAsync` wurde aufgerufen.
  - `StartIfEnabled_WhenSchemaSeenIsCurrent_DoesNotEnqueueSyncMeta`: Aufbau mit `SchemaVersionSeen = 2`. Es wird kein SyncMeta-Datensatz eingereiht.
  - `ApplyRemote_WhenSyncMetaOlderThanCurrent_RewritesCurrentVersion`. Das ist der bisherige Test `…IsCurrentVersion_IsNoOpEntity` mit Payload `{"schemaVersion":1}`, umbenannt. Erwartung: Es wird ein SyncMeta-Datensatz mit Version 2 eingereiht, `LastError` ist `null`, `SchemaVersionSeen == 2`, und es wird kein Konto gespeichert.
  - `ApplyRemote_WhenSyncMetaIsCurrentVersion_DoesNotRewrite`: Payload `{"schemaVersion":2}`. Es wird kein SyncMeta-Datensatz eingereiht.
  - `ApplyRemote_WhenSyncMetaNewerThanCurrent_PausesAndSkipsOtherRecords`: Payload auf `{"schemaVersion":3}` heben. Erwartung: `SchemaVersionSeen == 3`, sonst unverändert.
  - `ApplyRemote_RecurringWithContract_SavesContractAndPriceHistory`: Ein entfernter Dauerauftrags-Datensatz enthält im Payload einen Vertrag und einen Preisverlauf. Das Repository speichert ein Objekt mit denselben Werten. Den Aufbau der vorhandenen Recurring-Apply-Tests der Datei übernehmen. Falls es keinen gibt: Payload über `JsonSerializer.Serialize(recurring, camelCase)` bauen.
  - Vorhandene Tests, die nach `StartIfEnabledAsync` die Anzahl von `EnqueuedUpserts` prüfen (zum Beispiel Zeile 434 mit `Assert.Single`), bekommen im Aufbau `SchemaVersionSeen = CloudSyncSchema.CurrentVersion`. So bleiben sie bei ihrem eigentlichen Thema.

- [ ] **Schritt 2: Lauf mit Filter `CloudSyncOrchestratorTests|EnableCloudSyncUseCaseTests`.** Erwartet: Die neuen Tests schlagen fehl, die alten sind grün.

- [ ] **Schritt 3: Umsetzen.**
  - Version auf 2 setzen und die Factory anlegen.
  - `EnableCloudSyncUseCase` nutzt die Factory.
  - In `StartIfEnabledAsync`: Nach `transport.StartAsync` gilt: Ist `metadata.SchemaVersionSeen < CloudSyncSchema.CurrentVersion`, wird `SyncMetaRecordFactory.Create()` per `transport.EnqueueUpsertAsync` eingereiht. Danach wird `SchemaVersionSeen = CurrentVersion` gesetzt und gespeichert.
  - In `ApplySyncMetaAsync`: Ist die geparste Version kleiner als `CurrentVersion`, wird `SyncMetaRecordFactory.Create()` eingereiht und `TrySendChangesAsync` aufgerufen. Bei gleicher oder fehlender Version passiert nichts weiter. Der Fall „neuer als aktuell“ bleibt in `TryPauseForNewerSchemaAsync`.

- [ ] **Schritt 4: Erneuter Lauf mit Filter `Sync`.** Erwartet: alle grün.

- [ ] **Schritt 5: Commit** mit der Nachricht `🔄 feat(sync): Schema-Version 2, ältere Geräte pausieren bis zum Update`.

### Task 4: Übersetzte Pause-Meldung

**Dateien:**
- Ändern: `Finanzuebersicht.Presentation/Resources/Strings/ResourceKeys.cs`, neuer Schlüssel `Sync_PausedUpdateRequired` neben `Sync_PausedRenew`
- Ändern: die vier Dateien `Finanzuebersicht/Resources/Strings/AppResources*.resx`
- Ändern: `Finanzuebersicht.Presentation/ViewModels/Settings/LicenseCloudSyncCoordinator.cs` (`BuildStatusLine`)
- Tests: `Finanzuebersicht.Tests/ViewModels/Settings/LicenseViewModelTests.cs` (oder die Datei, in der `BuildStatusLine` bereits getestet wird), `Finanzuebersicht.Tests/Views/AppResourcesLocalizationTests.cs` (läuft unverändert mit)

**Schnittstellen:**
- Verwendet: `CloudSyncSchema.TooNewError` als Erkennungsmerkmal. Die Konstante bleibt unverändert, weil 1.28 genau diesen Text gespeichert hat.
- Liefert: `ResourceKeys.Sync_PausedUpdateRequired`

- [ ] **Schritt 1: Fehlschlagende Tests schreiben.**
  - `StatusLine_WhenLastErrorIsSchemaTooNew_ShowsUpdateRequired`: Der Snapshot hat `LastError = CloudSyncSchema.TooNewError` und `SyncEnabled = true`, Pro ist aktiv. Die Statuszeile entspricht `_loc.GetString(ResourceKeys.Sync_PausedUpdateRequired)` und enthält nicht den englischen Konstantentext.
  - `StatusLine_WhenLastErrorIsOther_ShowsSyncError`: Ein anderer Fehlertext wird weiter über `Sync_Error` angezeigt.

- [ ] **Schritt 2: Lauf mit Filter auf die Testklasse.** Erwartet: FAIL, weil der Schlüssel fehlt.

- [ ] **Schritt 3: Umsetzen.** In `BuildStatusLine` kommt vor dem allgemeinen `LastError`-Zweig: Ist `snapshot.LastError == CloudSyncSchema.TooNewError`, wird `Sync_PausedUpdateRequired` geliefert. Die Texte sind festgelegt:
  - DE: „iCloud-Sync ist pausiert, weil ein anderes Gerät eine neuere Version von Finanzübersicht nutzt. Aktualisiere die App über den App Store, dann läuft der Sync weiter.“
  - EN: „iCloud Sync is paused because another device uses a newer version of Finanzübersicht. Update the app in the App Store to continue syncing.“
  - ES: „La sincronización con iCloud está en pausa porque otro dispositivo usa una versión más reciente de Finanzübersicht. Actualiza la app en el App Store para seguir sincronizando.“
  - FR: „La synchronisation iCloud est en pause, car un autre appareil utilise une version plus récente de Finanzübersicht. Mettez l’app à jour dans l’App Store pour reprendre la synchronisation.“

- [ ] **Schritt 4: Lauf mit Filter auf die Testklasse und `AppResourcesLocalizationTests`.** Erwartet: alle grün.

- [ ] **Schritt 5: Commit** mit der Nachricht `🌐 feat(sync): verständliche Pause-Meldung bei neuerer App-Version`.

### Abschluss

- [ ] Kompletter Testlauf `dotnet test Finanzuebersicht.Tests/Finanzuebersicht.Tests.csproj`. Erwartet: alle grün, die Gesamtzahl steigt gegenüber develop.
- [ ] Build der App für den iOS-Simulator (Debug) und für Mac Catalyst, damit kein Compilerfehler außerhalb der Tests übrig bleibt.
- [ ] Nach Thomas’ OK: Push und PR gegen develop mit dem Titel `🗃️ 1.29 Paket 1: Vertragsdaten, Preisverlauf und Sync v2`. Im Text stehen der Verweis auf Spec und Plan und das bekannte Restrisiko aus der Spec.
