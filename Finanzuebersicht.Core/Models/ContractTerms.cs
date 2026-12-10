namespace Finanzuebersicht.Models;

/// <summary>
/// Optionale Vertragsangaben eines Dauerauftrags (z.B. Fitnessstudio, Handyvertrag).
/// Leer (<c>null</c> am Dauerauftrag) heißt: kein Vertrag hinterlegt.
/// </summary>
public class ContractTerms
{
    /// <summary>Ende der Mindestlaufzeit („Laufzeit bis“).</summary>
    public DateTime MinimumTermEnd { get; set; }

    /// <summary>Länge der Kündigungsfrist, gemessen in <see cref="NoticePeriodUnit"/>.</summary>
    public int NoticePeriod { get; set; } = 1;

    public NoticePeriodUnit NoticePeriodUnit { get; set; } = NoticePeriodUnit.Months;

    /// <summary>Verlängerung nach Ablauf in Monaten. 0 = danach monatlich kündbar.</summary>
    public int RenewalMonths { get; set; }

    /// <summary>Erinnerung so viele Tage vor dem letzten Kündigungstag. 0 = keine Erinnerung.</summary>
    public int CancellationReminderDays { get; set; }
}
