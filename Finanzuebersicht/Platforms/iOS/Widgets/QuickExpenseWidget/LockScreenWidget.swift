import SwiftUI
import WidgetKit

/// Lock Screen widget (circular, rectangular, inline). What it shows is chosen in "Edit widget".
/// While the device is locked and the app's setting is on, all figures are redacted; titles and names stay.
struct LockScreenWidgetView: View {
    @Environment(\.widgetFamily) private var family
    var entry: FinanzEntry

    var body: some View {
        content
            .containerBackground(for: .widget) {
                if family == .accessoryCircular { AccessoryWidgetBackground() } else { Color.clear }
            }
            .widgetURL(entry.content.url)
    }

    private var hides: Bool { entry.content.hidesFigures }
    @Environment(\.redactionReasons) private var redactionReasons
    /// Gauge arcs are not redacted by `.privacySensitive()`; while locked they draw empty.
    private var masked: Bool { hides && redactionReasons.contains(.privacy) }

    @ViewBuilder
    private var content: some View {
        if let snapshot = entry.content.snapshot, let day = entry.content.day {
            let locale = snapshot.locale
            switch entry.content.isSample ? .freeToSpend : entry.lockContent {
            case .freeToSpend: freeToSpend(snapshot, day, locale)
            case .savingsGoal: savingsGoal(snapshot, locale)
            case .category: category(day, locale)
            case .nextFixedCost: nextFixedCost(day, locale)
            }
        } else {
            switch family {
            case .accessoryInline: Text(L10n.string("Open the app"))
            case .accessoryCircular: Image(systemName: "arrow.up.forward.app").font(.title3)
            default: OpenAppView(title: "Finanzübersicht")
            }
        }
    }

    // MARK: Free to spend

    @ViewBuilder
    private func freeToSpend(_ snapshot: FinanzSnapshot, _ day: SnapshotDay, _ locale: Locale) -> some View {
        let amount = FinanzFormat.currency(day.freeToSpend, code: snapshot.currencyCode, locale: locale)
        let short = FinanzFormat.number(day.freeToSpend, locale: locale)
        switch family {
        case .accessoryCircular:
            Gauge(value: masked ? 0 : clamp(day.spentRatio)) {
                Text(L10n.string("free", locale: locale))
            } currentValueLabel: {
                Text(day.hasBudget ? short : "–").privacySensitive(hides)
            }
            .gaugeStyle(.accessoryCircular)
        case .accessoryInline:
            Text(day.hasBudget ? L10n.string("\(amount) free", locale: locale) : L10n.string("Set up budgets", locale: locale))
                .privacySensitive(hides)
        default:
            VStack(alignment: .leading, spacing: 2) {
                Text(L10n.string("Free to spend", locale: locale)).font(.caption.weight(.semibold))
                if day.hasBudget {
                    Text("\(amount) · \(FinanzFormat.currency(day.dailyAllowance, code: snapshot.currencyCode, locale: locale))/\(L10n.string("day", locale: locale))")
                        .font(.headline)
                        .lineLimit(1)
                        .minimumScaleFactor(0.6)
                        .privacySensitive(hides)
                    PaceBar(ratio: day.spentRatio, expected: day.expectedRatio, color: .primary, height: 5, sensitive: hides)
                        .privacySensitive(hides)
                } else {
                    Text(L10n.string("Set up budgets", locale: locale)).font(.caption)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
        }
    }

    // MARK: Savings goal

    @ViewBuilder
    private func savingsGoal(_ snapshot: FinanzSnapshot, _ locale: Locale) -> some View {
        if let goal = snapshot.goal(id: entry.goalId) {
            let percent = FinanzFormat.percent(goal.ratio, locale: locale)
            switch family {
            case .accessoryCircular:
                Gauge(value: masked ? 0 : goal.ratio) {
                    Text(goal.icon)
                } currentValueLabel: {
                    Text(percent).privacySensitive(hides)
                }
                .gaugeStyle(.accessoryCircular)
            case .accessoryInline:
                Text("\(goal.title) \(percent)").privacySensitive(hides)
            default:
                VStack(alignment: .leading, spacing: 2) {
                    Text("\(goal.icon) \(goal.title)").font(.caption.weight(.semibold)).lineLimit(1)
                    Text("\(percent) · \(FinanzFormat.number(goal.current, locale: locale)) / \(FinanzFormat.currency(goal.target, code: snapshot.currencyCode, locale: locale))")
                        .font(.headline)
                        .lineLimit(1)
                        .minimumScaleFactor(0.6)
                        .privacySensitive(hides)
                    PaceBar(ratio: goal.ratio, expected: nil, color: .primary, height: 5, sensitive: hides)
                        .privacySensitive(hides)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }
        } else {
            emptyState(L10n.string("No savings goal", locale: locale))
        }
    }

    // MARK: Budget category

    @ViewBuilder
    private func category(_ day: SnapshotDay, _ locale: Locale) -> some View {
        if let category = day.category(id: entry.categoryId) {
            let percent = FinanzFormat.percent(category.spentRatio, locale: locale)
            switch family {
            case .accessoryCircular:
                Gauge(value: masked ? 0 : clamp(category.spentRatio)) {
                    Text(String(category.name.prefix(3)))
                } currentValueLabel: {
                    Text(percent).privacySensitive(hides)
                }
                .gaugeStyle(.accessoryCircular)
            case .accessoryInline:
                Text("\(category.name) \(percent)").privacySensitive(hides)
            default:
                VStack(alignment: .leading, spacing: 2) {
                    Text(category.name).font(.caption.weight(.semibold)).lineLimit(1)
                    Text(percent).font(.headline).privacySensitive(hides)
                    PaceBar(ratio: category.spentRatio, expected: day.expectedRatio, color: .primary, height: 5, sensitive: hides)
                        .privacySensitive(hides)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }
        } else {
            emptyState(L10n.string("Set up budgets", locale: locale))
        }
    }

    // MARK: Next fixed cost

    @ViewBuilder
    private func nextFixedCost(_ day: SnapshotDay, _ locale: Locale) -> some View {
        if let cost = day.nextFixedCost {
            switch family {
            case .accessoryCircular:
                VStack(spacing: 0) {
                    Text("\(max(cost.daysUntil, 0))").font(.title3.weight(.bold)).privacySensitive(hides)
                    Text(String(cost.title.prefix(6))).font(.system(size: 10)).lineLimit(1)
                }
            case .accessoryInline:
                Text(FinanzFormat.dueText(cost, locale: locale)).privacySensitive(hides)
            default:
                VStack(alignment: .leading, spacing: 2) {
                    Text(L10n.string("Next fixed cost", locale: locale)).font(.caption.weight(.semibold))
                    Text(cost.title).font(.headline).lineLimit(1)
                    Text(dueSuffix(cost, locale)).font(.caption).privacySensitive(hides)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }
        } else {
            emptyState(L10n.string("No fixed costs", locale: locale))
        }
    }

    private func dueSuffix(_ cost: SnapshotFixedCost, _ locale: Locale) -> String {
        switch cost.daysUntil {
        case ...0: return L10n.string("today", locale: locale)
        case 1: return L10n.string("tomorrow", locale: locale)
        default: return L10n.string("in \(cost.daysUntil) days", locale: locale)
        }
    }

    @ViewBuilder
    private func emptyState(_ text: String) -> some View {
        switch family {
        case .accessoryCircular: Image(systemName: "minus").font(.title3)
        default: Text(text).font(.caption)
        }
    }

    private func clamp(_ value: Double) -> Double { min(max(value, 0), 1) }
}

struct LockScreenWidget: Widget {
    let kind = "LockScreenWidget"

    var body: some WidgetConfiguration {
        AppIntentConfiguration(kind: kind, intent: LockScreenWidgetIntent.self, provider: LockScreenProvider()) { entry in
            LockScreenWidgetView(entry: entry)
        }
        .configurationDisplayName("Finanzübersicht")
        .description(LocalizedStringResource("Free to spend, a savings goal, a budget or your next fixed cost."))
        .supportedFamilies([.accessoryCircular, .accessoryRectangular, .accessoryInline])
    }
}
