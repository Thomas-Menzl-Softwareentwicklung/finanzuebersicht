namespace Finanzuebersicht.Models;

/// <summary>Ein Eintrag im Preisverlauf eines Dauerauftrags: Betrag ab Datum.</summary>
public class PriceChange
{
    public DateTime ValidFrom { get; set; }

    /// <summary>Betrag, positiv wie <see cref="RecurringTransaction.Betrag"/>.</summary>
    public decimal Amount { get; set; }
}
