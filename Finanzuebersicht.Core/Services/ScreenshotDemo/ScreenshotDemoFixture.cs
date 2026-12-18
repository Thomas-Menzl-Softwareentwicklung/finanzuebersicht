using System.Globalization;
using Finanzuebersicht.Constants;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Core.Services.ScreenshotDemo;

public static class ScreenshotDemoFixture
{
    private const int HistoryMonths = 6;
    private const decimal Salary = 2850m;
    private const decimal OldStreamingPrice = 12.99m;
    private const decimal StreamingPrice = 14.99m;

    public sealed class Snapshot
    {
        public required IReadOnlyList<Account> Accounts { get; init; }
        public required IReadOnlyList<Category> Categories { get; init; }
        public required IReadOnlyList<Transaction> Transactions { get; init; }
        public required IReadOnlyList<RecurringTransaction> RecurringTransactions { get; init; }
        public required IReadOnlyList<CategoryBudget> Budgets { get; init; }
        public required IReadOnlyList<SparZiel> SparZiele { get; init; }
    }

    private sealed class Labels
    {
        public required string GiroAccount { get; init; }
        public required string SavingsAccount { get; init; }
        public required string Lebensmittel { get; init; }
        public required string Transport { get; init; }
        public required string Wohnen { get; init; }
        public required string Unterhaltung { get; init; }
        public required string Gesundheit { get; init; }
        public required string Gehalt { get; init; }
        public required string Sonstiges { get; init; }
        public required string Miete { get; init; }
        public required string Apotheke { get; init; }
        public required string CafeAmMarkt { get; init; }
        public required string Urlaub { get; init; }
        public required string EmergencyFund { get; init; }
        public required string Laptop { get; init; }
        public required string Electricity { get; init; }
        public required string Internet { get; init; }
        public required string Supermarket { get; init; }
        public required string Discounter { get; init; }
        public required string Fuel { get; init; }
        public required string Train { get; init; }
        public required string Cinema { get; init; }
        public required string Clothing { get; init; }
        public required string SavingsTransfer { get; init; }
        public required string TransitPass { get; init; }
        public required string Gym { get; init; }
        public required string Optician { get; init; }
        public required string CarInsurance { get; init; }
    }

    private static class Ids
    {
        public const string GiroAccount = "screenshot-acc-giro";
        public const string SavingsAccount = "screenshot-acc-sparkonto";

        public const string CatLebensmittel = "screenshot-cat-lebensmittel";
        public const string CatTransport = "screenshot-cat-transport";
        public const string CatWohnen = "screenshot-cat-wohnen";
        public const string CatUnterhaltung = "screenshot-cat-unterhaltung";
        public const string CatGesundheit = "screenshot-cat-gesundheit";
        public const string CatGehalt = "screenshot-cat-gehalt";
        public const string CatSonstiges = "screenshot-cat-sonstiges";

        public const string RecurringMiete = "screenshot-rec-miete";
        public const string RecurringSalary = "screenshot-rec-salary";
        public const string RecurringElectricity = "screenshot-rec-electricity";
        public const string RecurringInternet = "screenshot-rec-internet";
        public const string RecurringStreaming = "screenshot-rec-streaming";
        public const string RecurringTransit = "screenshot-rec-transit";
        public const string RecurringGym = "screenshot-rec-gym";
        public const string RecurringCarInsurance = "screenshot-rec-car-insurance";
        public const string SparZielUrlaub = "screenshot-spar-urlaub";
        public const string SparZielEmergency = "screenshot-spar-emergency";
        public const string BudgetLebensmittel = "screenshot-budget-lebensmittel";
    }

    public static Snapshot Create(IClock clock, CultureInfo? culture = null)
    {
        var labels = ResolveLabels(culture);
        var today = clock.Today;
        var categories = CreateCategories(labels);
        var categoryIds = categories.ToDictionary(c => c.SystemKey!, c => c.Id);
        var transactions = CreateTransactions(today, categoryIds, labels);
        var accounts = CreateAccounts(today, transactions, labels);
        var recurring = CreateRecurring(categoryIds, Ids.GiroAccount, today, labels);
        var budgets = CreateBudgets(categoryIds);
        var sparZiele = CreateSparZiele(today, transactions, labels);

        return new Snapshot
        {
            Accounts = accounts,
            Categories = categories,
            Transactions = transactions,
            RecurringTransactions = recurring,
            Budgets = budgets,
            SparZiele = sparZiele
        };
    }

    private static Labels ResolveLabels(CultureInfo? culture) =>
        (culture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName switch
        {
            "en" => new Labels
            {
                GiroAccount = "Checking Account",
                SavingsAccount = "Savings Account",
                Lebensmittel = "Groceries",
                Transport = "Transport",
                Wohnen = "Housing",
                Unterhaltung = "Entertainment",
                Gesundheit = "Health",
                Gehalt = "Salary",
                Sonstiges = "Other",
                Miete = "Rent",
                Apotheke = "Pharmacy",
                CafeAmMarkt = "Café at Market",
                Urlaub = "Vacation 2027",
                EmergencyFund = "Emergency fund",
                Laptop = "New laptop",
                Electricity = "Electricity",
                Internet = "Internet",
                Supermarket = "REWE",
                Discounter = "EDEKA",
                Fuel = "Shell",
                Train = "Deutsche Bahn",
                Cinema = "Cinema",
                Clothing = "Clothing",
                SavingsTransfer = "Savings",
                TransitPass = "Monthly pass",
                Gym = "Gym",
                Optician = "Optician",
                CarInsurance = "Car insurance"
            },
            "es" => new Labels
            {
                GiroAccount = "Cuenta corriente",
                SavingsAccount = "Cuenta de ahorro",
                Lebensmittel = "Alimentación",
                Transport = "Transporte",
                Wohnen = "Vivienda",
                Unterhaltung = "Ocio",
                Gesundheit = "Salud",
                Gehalt = "Nómina",
                Sonstiges = "Otros",
                Miete = "Alquiler",
                Apotheke = "Farmacia",
                CafeAmMarkt = "Cafetería",
                Urlaub = "Vacaciones 2027",
                EmergencyFund = "Fondo de emergencia",
                Laptop = "Portátil nuevo",
                Electricity = "Electricidad",
                Internet = "Internet",
                Supermarket = "Supermercado",
                Discounter = "Frutería",
                Fuel = "Gasolinera",
                Train = "Tren",
                Cinema = "Cine",
                Clothing = "Ropa",
                SavingsTransfer = "Ahorro",
                TransitPass = "Abono transporte",
                Gym = "Gimnasio",
                Optician = "Óptica",
                CarInsurance = "Seguro del coche"
            },
            "fr" => new Labels
            {
                GiroAccount = "Compte courant",
                SavingsAccount = "Compte épargne",
                Lebensmittel = "Alimentation",
                Transport = "Transports",
                Wohnen = "Logement",
                Unterhaltung = "Loisirs",
                Gesundheit = "Santé",
                Gehalt = "Salaire",
                Sonstiges = "Divers",
                Miete = "Loyer",
                Apotheke = "Pharmacie",
                CafeAmMarkt = "Café du marché",
                Urlaub = "Vacances 2027",
                EmergencyFund = "Épargne de précaution",
                Laptop = "Nouvel ordinateur",
                Electricity = "Électricité",
                Internet = "Internet",
                Supermarket = "Supermarché",
                Discounter = "Primeur",
                Fuel = "Station-service",
                Train = "Train",
                Cinema = "Cinéma",
                Clothing = "Vêtements",
                SavingsTransfer = "Épargne",
                TransitPass = "Abonnement transports",
                Gym = "Salle de sport",
                Optician = "Opticien",
                CarInsurance = "Assurance auto"
            },
            _ => new Labels
            {
                GiroAccount = "Girokonto",
                SavingsAccount = "Sparkonto",
                Lebensmittel = "Lebensmittel",
                Transport = "Transport",
                Wohnen = "Wohnen",
                Unterhaltung = "Unterhaltung",
                Gesundheit = "Gesundheit",
                Gehalt = "Gehalt",
                Sonstiges = "Sonstiges",
                Miete = "Miete",
                Apotheke = "Apotheke",
                CafeAmMarkt = "Café am Markt",
                Urlaub = "Urlaub 2027",
                EmergencyFund = "Notgroschen",
                Laptop = "Neuer Laptop",
                Electricity = "Strom",
                Internet = "Internet",
                Supermarket = "REWE",
                Discounter = "EDEKA",
                Fuel = "Shell",
                Train = "Deutsche Bahn",
                Cinema = "Kino",
                Clothing = "Kleidung",
                SavingsTransfer = "Sparen",
                TransitPass = "Monatskarte",
                Gym = "Fitnessstudio",
                Optician = "Optiker",
                CarInsurance = "Kfz-Versicherung"
            }
        };

    private static List<Category> CreateCategories(Labels labels) =>
    [
        new()
        {
            Id = Ids.CatLebensmittel,
            Name = labels.Lebensmittel,
            Icon = "🛒",
            Color = "#34C759",
            Typ = TransactionType.Ausgabe,
            SystemKey = SystemCategoryKeys.Lebensmittel
        },
        new()
        {
            Id = Ids.CatTransport,
            Name = labels.Transport,
            Icon = "🚗",
            Color = "#007AFF",
            Typ = TransactionType.Ausgabe,
            SystemKey = SystemCategoryKeys.Transport
        },
        new()
        {
            Id = Ids.CatWohnen,
            Name = labels.Wohnen,
            Icon = "🏠",
            Color = "#FF9500",
            Typ = TransactionType.Ausgabe,
            SystemKey = SystemCategoryKeys.Wohnen
        },
        new()
        {
            Id = Ids.CatUnterhaltung,
            Name = labels.Unterhaltung,
            Icon = "🎬",
            Color = "#AF52DE",
            Typ = TransactionType.Ausgabe,
            SystemKey = SystemCategoryKeys.Unterhaltung
        },
        new()
        {
            Id = Ids.CatGesundheit,
            Name = labels.Gesundheit,
            Icon = "💊",
            Color = "#FF2D55",
            Typ = TransactionType.Ausgabe,
            SystemKey = SystemCategoryKeys.Gesundheit
        },
        new()
        {
            Id = Ids.CatGehalt,
            Name = labels.Gehalt,
            Icon = "💼",
            Color = "#34C759",
            Typ = TransactionType.Einnahme,
            SystemKey = SystemCategoryKeys.Gehalt
        },
        new()
        {
            Id = Ids.CatSonstiges,
            Name = labels.Sonstiges,
            Icon = "📦",
            Color = "#A2845E",
            Typ = TransactionType.Ausgabe,
            SystemKey = SystemCategoryKeys.Sonstiges
        }
    ];

    /// <summary>Opening balances are derived, so today's balances stay the same on every capture day.</summary>
    private static List<Account> CreateAccounts(DateTime today, List<Transaction> transactions, Labels labels)
    {
        var openingDate = new DateTime(today.Year, today.Month, 1).AddMonths(1 - HistoryMonths);
        decimal Booked(string accountId) => transactions
            .Where(t => t.AccountId == accountId)
            .Sum(t => t.Typ == TransactionType.Einnahme ? Math.Abs(t.Betrag) : -Math.Abs(t.Betrag));

        return
        [
            new Account
            {
                Id = Ids.GiroAccount,
                Name = labels.GiroAccount,
                Type = AccountType.Girokonto,
                SystemKey = SystemAccountKeys.Default,
                OpeningBalance = 4318.60m - Booked(Ids.GiroAccount),
                OpeningBalanceDate = openingDate
            },
            new Account
            {
                Id = Ids.SavingsAccount,
                Name = labels.SavingsAccount,
                Type = AccountType.Tagesgeld,
                OpeningBalance = 12_500m - Booked(Ids.SavingsAccount),
                OpeningBalanceDate = openingDate
            }
        ];
    }

    /// <summary>Six months for the trend chart; the current month only holds what is booked by today.</summary>
    private static List<Transaction> CreateTransactions(
        DateTime today,
        IReadOnlyDictionary<string, string> categoryIds,
        Labels labels)
    {
        var currentMonth = new DateTime(today.Year, today.Month, 1);
        var transactions = new List<Transaction>();

        // One amount per month, oldest first; the last one is the current month. 0 = no booking.
        void Add(string key, string title, string category, int day, decimal[] amounts, string? recurringId = null)
        {
            for (var index = 0; index < HistoryMonths; index++)
            {
                var back = HistoryMonths - 1 - index;
                var date = currentMonth.AddMonths(-back).AddDays(day - 1);
                if (amounts[index] == 0m || date > today)
                    continue;
                var type = amounts[index] > 0 ? TransactionType.Einnahme : TransactionType.Ausgabe;
                var transaction = Tx($"screenshot-tx-{key}-{back}", amounts[index], title, date, categoryIds[category], type, Ids.GiroAccount);
                transaction.DauerauftragId = recurringId;
                transactions.Add(transaction);
            }
        }

        void AddSaving(string key, string goalId, decimal amount)
        {
            for (var back = HistoryMonths - 1; back >= 0; back--)
            {
                var date = currentMonth.AddMonths(-back).AddDays(3);
                if (date > today)
                    continue;
                foreach (var type in new[] { TransactionType.Ausgabe, TransactionType.Einnahme })
                {
                    var incoming = type == TransactionType.Einnahme;
                    var leg = Tx($"screenshot-tx-{key}-{back}-{(incoming ? "in" : "out")}", amount, labels.SavingsTransfer, date,
                        string.Empty, type, incoming ? Ids.SavingsAccount : Ids.GiroAccount);
                    leg.IsTransfer = true;
                    leg.TransferGroupId = $"screenshot-transfer-{key}-{back}";
                    leg.SparZielId = incoming ? goalId : null;
                    transactions.Add(leg);
                }
            }
        }

        static decimal[] Monthly(decimal amount) => Enumerable.Repeat(amount, HistoryMonths).ToArray();

        Add("salary", labels.Gehalt, SystemCategoryKeys.Gehalt, 3, Monthly(Salary), Ids.RecurringSalary);
        Add("rent", labels.Miete, SystemCategoryKeys.Wohnen, 3, Monthly(-950m), Ids.RecurringMiete);
        Add("electricity", labels.Electricity, SystemCategoryKeys.Wohnen, 3, Monthly(-78.50m), Ids.RecurringElectricity);
        Add("internet", labels.Internet, SystemCategoryKeys.Wohnen, 3, Monthly(-39.90m), Ids.RecurringInternet);
        Add("streaming", "Netflix", SystemCategoryKeys.Unterhaltung, 3,
            [-OldStreamingPrice, -OldStreamingPrice, -OldStreamingPrice, -OldStreamingPrice, -StreamingPrice, -StreamingPrice], Ids.RecurringStreaming);
        Add("transit", labels.TransitPass, SystemCategoryKeys.Transport, 3, Monthly(-63m), Ids.RecurringTransit);
        Add("gym", labels.Gym, SystemCategoryKeys.Gesundheit, 3, Monthly(-29.90m), Ids.RecurringGym);

        Add("market-1", labels.Supermarket, SystemCategoryKeys.Lebensmittel, 5, [-84.10m, -91.35m, -78.60m, -96.20m, -88.45m, -67.40m]);
        Add("fuel", labels.Fuel, SystemCategoryKeys.Transport, 6, [-58.30m, -61.90m, -54.75m, -63.40m, -49.80m, -45.20m]);
        Add("market-2", labels.Discounter, SystemCategoryKeys.Lebensmittel, 7, [-42.80m, -51.15m, -47.30m, -55.90m, -46.70m, -31.85m]);
        Add("cinema", labels.Cinema, SystemCategoryKeys.Unterhaltung, 11, [-24.00m, -38.50m, 0m, -26.00m, -41.50m, -24.00m]);
        Add("pharmacy", labels.Apotheke, SystemCategoryKeys.Gesundheit, 12, [-18.20m, 0m, -31.40m, -14.90m, -23.50m, -12.80m]);
        // Stands out in the review of the previous month ("Aufgefallen").
        Add("optician", labels.Optician, SystemCategoryKeys.Gesundheit, 14, [0m, 0m, 0m, 0m, -129.00m, 0m]);
        Add("market-3", labels.Supermarket, SystemCategoryKeys.Lebensmittel, 15, [-93.40m, -88.70m, -102.15m, -97.60m, -82.30m, -86.90m]);
        Add("train", labels.Train, SystemCategoryKeys.Transport, 18, [-39.90m, -89.00m, -29.90m, -59.90m, -39.90m, -49.90m]);
        Add("clothing", labels.Clothing, SystemCategoryKeys.Sonstiges, 20, [-129.00m, -45.90m, -84.50m, -64.90m, -79.90m, -59.90m]);
        Add("market-4", labels.Supermarket, SystemCategoryKeys.Lebensmittel, 25, [-108.60m, -97.20m, -91.80m, -112.40m, -94.60m, -98.30m]);

        AddSaving("holiday", Ids.SparZielUrlaub, 250m);
        AddSaving("emergency", Ids.SparZielEmergency, 300m);

        transactions.Add(Tx("screenshot-tx-cafe", -8.90m, labels.CafeAmMarkt, today,
            categoryIds[SystemCategoryKeys.Sonstiges], TransactionType.Ausgabe, Ids.GiroAccount));
        return transactions;
    }

    private static Transaction Tx(
        string id,
        decimal amount,
        string title,
        DateTime date,
        string categoryId,
        TransactionType type,
        string accountId) =>
        new()
        {
            Id = id,
            Betrag = amount,
            Titel = title,
            Datum = date,
            KategorieId = categoryId,
            Typ = type,
            AccountId = accountId
        };

    private static List<RecurringTransaction> CreateRecurring(
        IReadOnlyDictionary<string, string> categoryIds,
        string giroAccountId,
        DateTime today,
        Labels labels)
    {
        var due = new DateTime(today.Year, today.Month, 3);
        var lastRun = due <= today ? due : due.AddMonths(-1);
        RecurringTransaction Recurring(string id, string title, decimal amount, string category, bool variable = false) => new()
        {
            Id = id,
            Titel = title,
            Betrag = Math.Abs(amount),
            KategorieId = categoryIds[category],
            AccountId = giroAccountId,
            Typ = amount > 0 ? TransactionType.Einnahme : TransactionType.Ausgabe,
            Startdatum = lastRun.AddYears(-1),
            LetzteAusfuehrung = lastRun,
            Aktiv = true,
            Interval = RecurrenceInterval.Monthly,
            IntervalFactor = 1,
            ReminderDaysBefore = 3,
            IsVariableAmount = variable,
            LastBookedAmount = variable ? Math.Abs(amount) : null
        };

        // Planung → Fixkosten shows one hint of each kind: price increase, cancellation deadline, yearly payment.
        var streaming = Recurring(Ids.RecurringStreaming, "Netflix", -StreamingPrice, SystemCategoryKeys.Unterhaltung);
        streaming.PriceHistory =
        [
            new PriceChange { ValidFrom = streaming.Startdatum, Amount = OldStreamingPrice },
            new PriceChange { ValidFrom = new DateTime(today.Year, today.Month, 3).AddMonths(-1), Amount = StreamingPrice }
        ];

        var gym = Recurring(Ids.RecurringGym, labels.Gym, -29.90m, SystemCategoryKeys.Gesundheit);
        gym.Contract = new ContractTerms
        {
            MinimumTermEnd = today.AddDays(21).AddMonths(1),
            NoticePeriod = 1,
            NoticePeriodUnit = NoticePeriodUnit.Months,
            RenewalMonths = 12,
            CancellationReminderDays = 14
        };

        var carInsurance = Recurring(Ids.RecurringCarInsurance, labels.CarInsurance, -412.80m, SystemCategoryKeys.Transport);
        carInsurance.Interval = RecurrenceInterval.Yearly;
        carInsurance.LetzteAusfuehrung = today.AddDays(14).AddYears(-1);
        carInsurance.Startdatum = today.AddDays(14).AddYears(-2);

        return
        [
            Recurring(Ids.RecurringMiete, labels.Miete, -950m, SystemCategoryKeys.Wohnen),
            Recurring(Ids.RecurringSalary, labels.Gehalt, Salary, SystemCategoryKeys.Gehalt),
            Recurring(Ids.RecurringElectricity, labels.Electricity, -78.50m, SystemCategoryKeys.Wohnen, variable: true),
            Recurring(Ids.RecurringInternet, labels.Internet, -39.90m, SystemCategoryKeys.Wohnen),
            streaming,
            Recurring(Ids.RecurringTransit, labels.TransitPass, -63m, SystemCategoryKeys.Transport),
            gym,
            carInsurance
        ];
    }

    // Default budgets (no month): the review of the previous month needs them too.
    private static List<CategoryBudget> CreateBudgets(IReadOnlyDictionary<string, string> categoryIds) =>
    [
        new() { Id = Ids.BudgetLebensmittel, KategorieId = categoryIds[SystemCategoryKeys.Lebensmittel], Betrag = 400m },
        new() { Id = "screenshot-budget-transport", KategorieId = categoryIds[SystemCategoryKeys.Transport], Betrag = 200m },
        new() { Id = "screenshot-budget-entertainment", KategorieId = categoryIds[SystemCategoryKeys.Unterhaltung], Betrag = 100m }
    ];

    private static List<SparZiel> CreateSparZiele(DateTime today, List<Transaction> transactions, Labels labels) =>
    [
        new SparZiel
        {
            Id = Ids.SparZielUrlaub,
            Titel = labels.Urlaub,
            Icon = "🏖️",
            ZielBetrag = 5000m,
            AktuellerBetrag = 2800m - Linked(transactions, Ids.SparZielUrlaub),
            Faelligkeitsdatum = new DateTime(today.Year + 1, 6, 1),
            MonatlicheSparrate = 250m
        },
        new SparZiel
        {
            Id = Ids.SparZielEmergency, Titel = labels.EmergencyFund, Icon = "🛟",
            ZielBetrag = 10000m, AktuellerBetrag = 6500m - Linked(transactions, Ids.SparZielEmergency),
            MonatlicheSparrate = 300m, Faelligkeitsdatum = today.AddYears(1)
        },
        new SparZiel
        {
            Id = "screenshot-spar-laptop", Titel = labels.Laptop, Icon = "💻",
            ZielBetrag = 1800m, AktuellerBetrag = 450m,
            MonatlicheSparrate = 150m, Faelligkeitsdatum = today.AddMonths(9)
        }
    ];

    private static decimal Linked(List<Transaction> transactions, string goalId) =>
        transactions.Where(t => t.SparZielId == goalId).Sum(t => t.Betrag);
}
