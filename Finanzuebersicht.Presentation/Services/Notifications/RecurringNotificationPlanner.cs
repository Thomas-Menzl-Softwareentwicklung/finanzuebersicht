using System.Globalization;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Models;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.Presentation.Services.Notifications;

/// <summary>What <see cref="RecurringNotificationPlanner"/> may plan. <see cref="ContractsEnabled"/> already includes the Pro check.</summary>
public sealed record RecurringNotificationOptions(bool DueEnabled, bool ContractsEnabled, int MaxCount);

/// <summary>
/// Builds the local notifications for standing orders (1.29): "enter the amount" for open variable orders,
/// "due soon" from <see cref="RecurringTransaction.ReminderDaysBefore"/>, and cancellation reminders (Pro).
/// Pure: no platform access, no storage.
/// </summary>
public sealed class RecurringNotificationPlanner(ILocalizationService localization)
{
    public const string DuePrefix = "recurring-due-";
    public const string SoonPrefix = "recurring-soon-";
    public const string ContractPrefix = "contract-";
    public const string KindDue = "recurring-due";
    public const string KindSoon = "recurring-soon";
    public const string KindContract = "contract";
    public const string DataRecurringId = "recurringId";
    public const int WindowDays = 14;
    public const int Hour = 9;
    private const int MaxListed = 3;

    public static IReadOnlyList<string> OwnPrefixes { get; } = [DuePrefix, SoonPrefix, ContractPrefix];

    public IReadOnlyList<LocalNotification> Build(
        IReadOnlyList<RecurringTransaction> recurring,
        DateTime now,
        RecurringNotificationOptions options)
    {
        var today = now.Date;
        var firstDay = now.TimeOfDay < TimeSpan.FromHours(Hour) ? today : today.AddDays(1);
        var lastDay = today.AddDays(WindowDays - 1);

        var due = new SortedDictionary<DateTime, List<string>>();
        var soon = new SortedDictionary<DateTime, List<(int Days, string Title)>>();
        var contracts = new List<(DateTime At, LocalNotification Notification)>();

        foreach (var order in recurring)
        {
            try
            {
                if (!order.Aktiv)
                    continue;

                if (options.DueEnabled)
                {
                    if (order.IsVariableAmount)
                    {
                        foreach (var day in RecurringScheduleCalculator.GetOpenOccurrences(order, firstDay, lastDay))
                            Add(due, day, order.Titel);
                    }

                    var lead = order.ReminderDaysBefore;
                    if (lead > 0)
                    {
                        foreach (var day in RecurringScheduleCalculator.GetOpenOccurrences(order, firstDay.AddDays(lead), lastDay.AddDays(lead)))
                            Add(soon, day.AddDays(-lead), (lead, order.Titel));
                    }
                }

                if (options.ContractsEnabled && BuildContract(order, today, firstDay) is { } contract)
                    contracts.Add(contract);
            }
            catch (Exception)
            {
                // Implausible data (e.g. from sync) skips only this standing order.
            }
        }

        var result = new List<LocalNotification>();
        foreach (var (day, titles) in due)
        {
            result.Add(Create(DuePrefix + Key(day), localization.GetString(ResourceKeys.Notif_RecurringDue_Title),
                Join(titles.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList()), day, KindDue));
        }

        foreach (var (day, entries) in soon)
        {
            var texts = entries
                .OrderBy(e => e.Days).ThenBy(e => e.Title, StringComparer.OrdinalIgnoreCase)
                .Select(e => e.Days == 1
                    ? localization.GetString(ResourceKeys.Notif_SoonTomorrow, e.Title)
                    : localization.GetString(ResourceKeys.Notif_SoonInDays, e.Title, e.Days))
                .ToList();
            result.Add(Create(SoonPrefix + Key(day), localization.GetString(ResourceKeys.Notif_RecurringSoon_Title),
                Join(texts), day, KindSoon));
        }

        result.AddRange(contracts.OrderBy(c => c.At).Select(c => c.Notification));
        return result.Take(Math.Max(0, options.MaxCount)).ToList();
    }

    private (DateTime At, LocalNotification Notification)? BuildContract(RecurringTransaction order, DateTime today, DateTime firstDay)
    {
        if (order.Contract is not { CancellationReminderDays: > 0 } terms)
            return null;
        if (order.Enddatum is { } end && end.Date < today)
            return null;
        if (ContractDeadlineCalculator.TryCalculate(terms, today) is not { ReminderDate: { } reminder, LastCancellationDay: { } last } deadline)
            return null;
        // Payments end by the term end: the contract has already been cancelled.
        if (order.Enddatum is { } paymentsEnd && paymentsEnd.Date <= deadline.TermEnd.Date)
            return null;
        if (reminder.Date < firstDay)
            return null;

        var notification = new LocalNotification(
            ContractPrefix + order.Id,
            localization.GetString(ResourceKeys.Notif_Contract_Title, order.Titel),
            localization.GetString(ResourceKeys.Notif_Contract_Body, last.ToString("d", CultureInfo.CurrentCulture)),
            LocalNotificationSchedule.Once(reminder.Date.AddHours(Hour)),
            new Dictionary<string, string>
            {
                [LocalNotification.KindKey] = KindContract,
                [DataRecurringId] = order.Id
            });
        return (reminder.Date, notification);
    }

    private string Join(IReadOnlyList<string> items)
    {
        if (items.Count <= MaxListed)
            return string.Join(", ", items);
        return localization.GetString(ResourceKeys.Notif_ListMore, string.Join(", ", items.Take(MaxListed - 1)), items.Count - (MaxListed - 1));
    }

    private static LocalNotification Create(string id, string title, string body, DateTime day, string kind)
        => new(id, title, body, LocalNotificationSchedule.Once(day.AddHours(Hour)),
            new Dictionary<string, string> { [LocalNotification.KindKey] = kind });

    private static string Key(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static void Add<T>(SortedDictionary<DateTime, List<T>> map, DateTime day, T item)
    {
        if (!map.TryGetValue(day, out var list))
            map[day] = list = [];
        list.Add(item);
    }
}
