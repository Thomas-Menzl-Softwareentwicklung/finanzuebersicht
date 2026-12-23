import WidgetKit
import Foundation

/// What one timeline entry shows.
enum FinanzContent {
    /// Pro: today's precomputed values.
    case data(FinanzSnapshot, SnapshotDay)
    /// No Pro (or gallery): example numbers with "Unlock with Pro"; a tap opens the Pro overview.
    case sample(FinanzSnapshot, SnapshotDay)
    /// No usable snapshot, or the month it covers is over.
    case openApp
}

struct FinanzEntry: TimelineEntry {
    let date: Date
    let content: FinanzContent
    var goalId: String? = nil
    var categoryId: String? = nil
    var lockContent: LockScreenContent = .freeToSpend
}

enum FinanzTimeline {
    static let proURL = URL(string: "finanzuebersicht://pro")!

    static func sampleContent(from snapshot: FinanzSnapshot? = nil) -> FinanzContent {
        let sample = FinanzSnapshotStore.sample(currencyCode: snapshot?.currencyCode, languageCode: snapshot?.languageCode)
        return .sample(sample, sample.days[0])
    }

    /// One entry per remaining day starting at local midnight (today's entry starts now), then "open the app"
    /// on the day after the snapshot's month. The app reloads all timelines whenever it writes a new snapshot.
    static func build(now: Date = Date(), calendar: Calendar = .current) -> ([(Date, FinanzContent)], TimelineReloadPolicy) {
        guard let snapshot = FinanzSnapshotStore.load() else {
            let content: FinanzContent = QuickExpenseSharedStore.hasPro ? .openApp : sampleContent()
            return ([(now, content)], .after(now.addingTimeInterval(6 * 3600)))
        }

        guard snapshot.hasPro else {
            return ([(now, sampleContent(from: snapshot))], .never)
        }

        let startOfToday = calendar.startOfDay(for: now)
        var entries: [(Date, FinanzContent)] = []
        for day in snapshot.days {
            guard let dayStart = DayKey.date(day.date).map({ calendar.startOfDay(for: $0) }) else { continue }
            if dayStart < startOfToday { continue }
            entries.append((max(dayStart, now), .data(snapshot, day)))
        }

        let afterMonth = DayKey.date(snapshot.validUntil)
            .flatMap { calendar.date(byAdding: .day, value: 1, to: calendar.startOfDay(for: $0)) }
        if let afterMonth, afterMonth > now {
            entries.append((afterMonth, .openApp))
        }

        if entries.isEmpty || entries[0].0 > now {
            entries.insert((now, .openApp), at: 0)
        }

        let onlyStale = entries.allSatisfy { if case .openApp = $0.1 { return true } else { return false } }
        return (entries, onlyStale ? .after(now.addingTimeInterval(6 * 3600)) : .atEnd)
    }
}

/// For widgets without configuration (Free to spend, Budget pace).
struct FinanzStaticProvider: TimelineProvider {
    func placeholder(in context: Context) -> FinanzEntry {
        FinanzEntry(date: Date(), content: FinanzTimeline.sampleContent())
    }

    func getSnapshot(in context: Context, completion: @escaping (FinanzEntry) -> Void) {
        let (entries, _) = FinanzTimeline.build()
        let content = context.isPreview ? previewContent(entries.first?.1) : (entries.first?.1 ?? .openApp)
        completion(FinanzEntry(date: Date(), content: content))
    }

    func getTimeline(in context: Context, completion: @escaping (Timeline<FinanzEntry>) -> Void) {
        let (entries, policy) = FinanzTimeline.build()
        completion(Timeline(entries: entries.map { FinanzEntry(date: $0.0, content: $0.1) }, policy: policy))
    }
}

/// The gallery shows real numbers to Pro users and examples to everyone else.
func previewContent(_ content: FinanzContent?) -> FinanzContent {
    if case .data = content { return content! }
    return FinanzTimeline.sampleContent()
}

struct SavingsGoalProvider: AppIntentTimelineProvider {
    func placeholder(in context: Context) -> FinanzEntry {
        FinanzEntry(date: Date(), content: FinanzTimeline.sampleContent())
    }

    func snapshot(for configuration: SelectSavingsGoalIntent, in context: Context) async -> FinanzEntry {
        let (entries, _) = FinanzTimeline.build()
        let content = context.isPreview ? previewContent(entries.first?.1) : (entries.first?.1 ?? .openApp)
        return FinanzEntry(date: Date(), content: content, goalId: configuration.goal?.id)
    }

    func timeline(for configuration: SelectSavingsGoalIntent, in context: Context) async -> Timeline<FinanzEntry> {
        let (entries, policy) = FinanzTimeline.build()
        return Timeline(
            entries: entries.map { FinanzEntry(date: $0.0, content: $0.1, goalId: configuration.goal?.id) },
            policy: policy)
    }
}

struct LockScreenProvider: AppIntentTimelineProvider {
    func placeholder(in context: Context) -> FinanzEntry {
        FinanzEntry(date: Date(), content: FinanzTimeline.sampleContent())
    }

    func snapshot(for configuration: LockScreenWidgetIntent, in context: Context) async -> FinanzEntry {
        let (entries, _) = FinanzTimeline.build()
        let content = context.isPreview ? previewContent(entries.first?.1) : (entries.first?.1 ?? .openApp)
        return entry(Date(), content, configuration)
    }

    func timeline(for configuration: LockScreenWidgetIntent, in context: Context) async -> Timeline<FinanzEntry> {
        let (entries, policy) = FinanzTimeline.build()
        return Timeline(entries: entries.map { entry($0.0, $0.1, configuration) }, policy: policy)
    }

    private func entry(_ date: Date, _ content: FinanzContent, _ configuration: LockScreenWidgetIntent) -> FinanzEntry {
        FinanzEntry(
            date: date,
            content: content,
            goalId: configuration.goal?.id,
            categoryId: configuration.category?.id,
            lockContent: configuration.content)
    }
}
