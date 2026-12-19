namespace Finanzuebersicht.Core.Licensing;

/// <summary>Gated capabilities. Soft limits use <see cref="LimitedResource"/> instead.</summary>
public enum AppFeature
{
    CsvImport = 1,
    Cashflow = 2,
    CloudSync = 3,
    /// <summary>iOS Quick-Expense Widget (Presets, Inbox, deep link). In-app Schnell is free.</summary>
    QuickExpenseCapture = 4,
    /// <summary>Vertragsangaben am Dauerauftrag (Kündigungsfrist, letzter Kündigungstag). Since 1.29.</summary>
    Contracts = 5,
    /// <summary>Gefilterter CSV-Export (Zeitraum, Konto, Kategorie, Summen). Since 1.30. The full CSV in the backup stays free.</summary>
    FilteredExport = 6
}
