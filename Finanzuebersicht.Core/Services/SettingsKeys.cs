namespace Finanzuebersicht.Core.Services
{
    /// <summary>
    /// Konstanten für App-Einstellungen.
    /// </summary>
    public static class SettingsKeys
    {
        // Darstellung und Lokalisierung
        /// <summary>
        /// Ausgewähltes App-Theme (System, Light oder Dark).
        /// </summary>
        public const string Theme = "Theme";

        /// <summary>
        /// Ausgewählter Sprachcode; leer bedeutet Systemsprache.
        /// </summary>
        public const string LanguageCode = "LanguageCode";

        /// <summary>
        /// Legacy-Key für den Anzeige-Währungscode.
        /// Neue Werte werden unter <see cref="DisplayCurrency"/> gespeichert.
        /// </summary>
        public const string Currency = "Currency";

        // Daten und Pfade
        /// <summary>
        /// Benutzerdefinierter Pfad für Datenspeicher.
        /// </summary>
        public const string DataPath = "DataPath";

        /// <summary>
        /// Ausstehender Datenpfad; wird beim nächsten App-Start auf <see cref="DataPath"/> übernommen.
        /// Leerer Wert bedeutet Reset auf den Standardpfad. Fehlt der Key, gibt es keine ausstehende Änderung.
        /// </summary>
        public const string DataPathPending = "DataPathPending";

        // Backup-Einstellungen
        /// <summary>
        /// Pfad zum Backup-Verzeichnis (Standard: {DataPath}/backups).
        /// </summary>
        public const string BackupPath = "BackupPath";

        /// <summary>
        /// Zeitstempel des letzten Backups (ISO 8601 Format).
        /// </summary>
        public const string LastBackupTime = "LastBackupTime";

        /// <summary>
        /// Ob automatische Backups aktiviert sind (true/false).
        /// </summary>
        public const string AutoBackupEnabled = "AutoBackupEnabled";

        /// <summary>
        /// Häufigkeit automatischer Backups: "daily", "weekly", "monthly".
        /// </summary>
        public const string BackupFrequency = "BackupFrequency";

        /// <summary>
        /// Maximale Anzahl aufzubewahrende Backups (Standard: 10).
        /// </summary>
        public const string MaxBackupsToKeep = "MaxBackupsToKeep";

        /// <summary>
        /// Whether the first-run onboarding wizard was completed (true/false).
        /// </summary>
        public const string OnboardingCompleted = "OnboardingCompleted";

        /// <summary>
        /// Whether the Pro overview was already shown once after finishing onboarding (true/false).
        /// </summary>
        public const string ProOverviewShownAfterOnboarding = "ProOverviewShownAfterOnboarding";

        /// <summary>
        /// Whether the dashboard budget section is expanded (true/false).
        /// </summary>
        public const string DashboardBudgetExpanded = "DashboardBudgetExpanded";

        /// <summary>
        /// Whether the dashboard year details section is expanded (true/false).
        /// </summary>
        public const string DashboardYearDetailsExpanded = "DashboardYearDetailsExpanded";

        /// <summary>
        /// Whether the dashboard year month trend chart is expanded (true/false).
        /// </summary>
        public const string DashboardYearMonthTrendExpanded = "DashboardYearMonthTrendExpanded";

        /// <summary>
        /// Whether the dashboard year category breakdown is expanded (true/false).
        /// </summary>
        public const string DashboardYearCategoriesExpanded = "DashboardYearCategoriesExpanded";

        /// <summary>
        /// Whether the dashboard month expense categories section is expanded (true/false).
        /// </summary>
        public const string DashboardMonthExpensesExpanded = "DashboardMonthExpensesExpanded";

        /// <summary>
        /// Whether the dashboard month income categories section is expanded (true/false).
        /// </summary>
        public const string DashboardMonthIncomeExpanded = "DashboardMonthIncomeExpanded";

        /// <summary>
        /// Whether due recurring action cards are expanded on the dashboard (true/false).
        /// </summary>
        public const string DashboardDueDetailsExpanded = "DashboardDueDetailsExpanded";

        /// <summary>
        /// Whether the accounts overview section is expanded on the dashboard (true/false).
        /// </summary>
        public const string DashboardAccountsExpanded = "DashboardAccountsExpanded";

        /// <summary>
        /// Whether the cashflow preview section is expanded on the dashboard (true/false).
        /// </summary>
        public const string DashboardCashflowExpanded = "DashboardCashflowExpanded";

        /// <summary>
        /// Whether the account filter section is expanded on the dashboard (true/false).
        /// </summary>
        public const string DashboardFilterExpanded = "DashboardFilterExpanded";

        /// <summary>
        /// Whether compact insight rows are shown on the dashboard (true/false).
        /// </summary>
        public const string DashboardInsightRowsEnabled = "DashboardInsightRowsEnabled";

        /// <summary>
        /// ISO currency code for amount display formatting (EUR, CHF, USD, GBP).
        /// </summary>
        public const string DisplayCurrency = "DisplayCurrency";

        // Monatsrückblick und Mitteilungen
        /// <summary>Whether the local "monthly review" notification on the 1st is on (true/false). Default off.</summary>
        public const string MonthReviewNotificationEnabled = "MonthReviewNotificationEnabled";
        /// <summary>1.29: "Betrag eintragen" / "Bald fällig" notifications for standing orders. Device-local, off by default.</summary>
        public const string RecurringDueNotificationEnabled = "RecurringDueNotificationEnabled";
        /// <summary>1.29 (Pro): cancellation reminders for contracts. Kept when Pro lapses. Device-local, off by default.</summary>
        public const string ContractNotificationEnabled = "ContractNotificationEnabled";

        /// <summary>Month (yyyy-MM) whose dashboard review hint the user dismissed.</summary>
        public const string MonthReviewHintDismissedMonth = "MonthReviewHintDismissedMonth";

        // App-Store-Bewertung
        /// <summary>Date (yyyy-MM-dd) from which the waiting period for the rating request counts.</summary>
        public const string AppReviewFirstUse = "AppReview.FirstUse";

        /// <summary>Date (yyyy-MM-dd) of the last rating request or user-initiated rating.</summary>
        public const string AppReviewLastRequest = "AppReview.LastRequest";

        // Licensing stubs (Store builds until StoreKit is wired)
        /// <summary>Stub: Pro unlocked (true/false). Ignored for Direct builds.</summary>
        public const string LicenseStubHasPro = "License.Stub.HasPro";

        /// <summary>Stub: Sync subscription active (true/false). Ignored for Direct builds.</summary>
        public const string LicenseStubHasSync = "License.Stub.HasSync";
    }
}
