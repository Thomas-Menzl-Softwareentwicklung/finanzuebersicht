import SwiftUI
import WidgetKit

struct BudgetPaceWidgetView: View {
    var entry: FinanzEntry
    private let maxCategories = 3

    var body: some View {
        content
            .containerBackground(.fill.tertiary, for: .widget)
            .widgetURL(entry.content.url)
    }

    @ViewBuilder
    private var content: some View {
        if let snapshot = entry.content.snapshot, let day = entry.content.day {
            let locale = snapshot.locale
            VStack(alignment: .leading, spacing: 7) {
                HStack(alignment: .firstTextBaseline) {
                    Text(L10n.string("Budget pace · \(FinanzFormat.monthName(of: day.date, locale: locale))", locale: locale))
                        .font(.caption.weight(.semibold))
                        .foregroundStyle(.secondary)
                        .lineLimit(1)
                    Spacer(minLength: 4)
                    if day.hasBudget {
                        Text(FinanzFormat.paceText(day, code: snapshot.currencyCode, locale: locale))
                            .font(.caption2.weight(.semibold))
                            .foregroundStyle(day.pace.color)
                            .lineLimit(1)
                            .privacySensitive(entry.content.hidesFigures)
                    }
                }
                if day.hasBudget {
                    row(L10n.string("Total", locale: locale), ratio: day.spentRatio, expected: day.expectedRatio, pace: day.pace, locale: locale)
                    ForEach(Array(day.categories.prefix(maxCategories).enumerated()), id: \.offset) { _, category in
                        row(category.name, ratio: category.spentRatio, expected: day.expectedRatio, pace: category.pace, locale: locale)
                    }
                    Spacer(minLength: 0)
                    if entry.content.isSample {
                        UnlockCaption(locale: locale)
                    } else {
                        Text(L10n.string("Without fixed costs · Line = plan for today", locale: locale))
                            .font(.system(size: 10))
                            .foregroundStyle(.secondary)
                            .lineLimit(1)
                            .minimumScaleFactor(0.8)
                    }
                } else {
                    Spacer(minLength: 0)
                    Text(L10n.string("Set up budgets", locale: locale))
                        .font(.footnote.weight(.semibold))
                    Spacer(minLength: 0)
                }
            }
        } else {
            OpenAppView(title: L10n.string("Budget pace"))
        }
    }

    private func row(_ name: String, ratio: Double, expected: Double, pace: FinanzPace, locale: Locale) -> some View {
        HStack(spacing: 8) {
            Text(name)
                .font(.caption2)
                .lineLimit(1)
                .frame(width: 84, alignment: .leading)
            PaceBar(ratio: ratio, expected: expected, color: pace.color, height: 7, sensitive: entry.content.hidesFigures)
                .privacySensitive(entry.content.hidesFigures)
            Text(FinanzFormat.percent(ratio, locale: locale))
                .font(.caption2.weight(pace == .overPlan || pace == .overBudget ? .semibold : .regular))
                .foregroundStyle(pace == .overPlan || pace == .overBudget ? pace.color : .secondary)
                .frame(width: 40, alignment: .trailing)
                .privacySensitive(entry.content.hidesFigures)
        }
    }
}

struct BudgetPaceWidget: Widget {
    let kind = "BudgetPaceWidget"

    var body: some WidgetConfiguration {
        StaticConfiguration(kind: kind, provider: FinanzStaticProvider()) { entry in
            BudgetPaceWidgetView(entry: entry)
        }
        .configurationDisplayName(LocalizedStringResource("Budget pace"))
        .description(LocalizedStringResource("Your budgets compared with the plan for today."))
        .supportedFamilies([.systemMedium])
    }
}
