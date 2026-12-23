using System.Globalization;
using System.Text;

namespace Finanzuebersicht.Core.Services.ScreenshotDemo;

/// <summary>Fictional bank export consumed by the real CSV preview flow in screenshot sessions.</summary>
public static class ScreenshotDemoCsv
{
    public static byte[] Create(IClock clock, CultureInfo culture)
    {
        string Text(string german, string english, string spanish, string french) => culture.TwoLetterISOLanguageName switch
        {
            "en" => english,
            "es" => spanish,
            "fr" => french,
            _ => german
        };
        var date = clock.Today.ToString("dd.MM.yy", CultureInfo.InvariantCulture);
        var rows = new[]
        {
            (Text("REWE", "REWE", "Supermercado", "Supermarché"), Text("Wocheneinkauf", "Weekly groceries", "Compra semanal", "Courses de la semaine"), "-84,60"),
            ("Netflix", Text("Monatsabo", "Monthly subscription", "Suscripción mensual", "Abonnement mensuel"), "-12,99"),
            (Text("Apotheke", "Pharmacy", "Farmacia", "Pharmacie"), Text("Gesundheit", "Health", "Salud", "Santé"), "-18,50"),
            (Text("Shell", "Shell", "Gasolinera", "Station-service"), Text("Tanken", "Fuel", "Combustible", "Carburant"), "-52,40"),
            (Text("Gehalt", "Salary", "Nómina", "Salaire"), Text("Gehaltszahlung", "Salary payment", "Pago de nómina", "Versement du salaire"), "2850,00")
        };
        var csv = new StringBuilder();
        csv.AppendLine(string.Join(';', DkbCsvImportProfile.Instance.Headers));
        foreach (var (payee, purpose, amount) in rows)
            csv.AppendLine($"{date};{date};Gebucht;{payee};{payee};{purpose};;DE00000000000000000000;{amount};;;");
        return Encoding.UTF8.GetBytes(csv.ToString());
    }
}
