import SwiftUI
import WidgetKit

struct FreeToSpendWidgetView: View {
    var entry: FinanzEntry

    var body: some View {
        content
            .containerBackground(.fill.tertiary, for: .widget)
            .widgetURL(entry.content.url)
    }

    @ViewBuilder
    private var content: some View {
        if let snapshot = entry.content.snapshot, let day = entry.content.day {
            let locale = snapshot.locale
            VStack(alignment: .leading, spacing: 4) {
                Text(L10n.string("Free to spend", locale: locale))
                    .font(.caption.weight(.semibold))
                    .foregroundStyle(.secondary)
                Spacer(minLength: 0)
                if day.hasBudget {
                    Text(FinanzFormat.currency(day.freeToSpend, code: snapshot.currencyCode, locale: locale))
                        .font(.system(size: 30, weight: .bold, design: .rounded))
                        .foregroundStyle(day.pace.color)
                        .lineLimit(1)
                        .minimumScaleFactor(0.5)
                        .privacySensitive(entry.content.hidesFigures)
                    if entry.content.isSample {
                        UnlockCaption(locale: locale)
                    } else {
                        Text(FinanzFormat.remainingText(day, code: snapshot.currencyCode, locale: locale))
                            .font(.caption2)
                            .foregroundStyle(.secondary)
                            .lineLimit(1)
                            .minimumScaleFactor(0.7)
                            .privacySensitive(entry.content.hidesFigures)
                    }
                    Spacer(minLength: 0)
                    PaceBar(ratio: day.spentRatio, expected: day.expectedRatio, color: day.pace.color, sensitive: entry.content.hidesFigures)
                        .privacySensitive(entry.content.hidesFigures)
                } else {
                    Text(L10n.string("Set up budgets", locale: locale))
                        .font(.footnote.weight(.semibold))
                    Spacer(minLength: 0)
                }
            }
        } else {
            OpenAppView(title: L10n.string("Free to spend"))
        }
    }
}

struct FreeToSpendWidget: Widget {
    let kind = "FreeToSpendWidget"

    var body: some WidgetConfiguration {
        StaticConfiguration(kind: kind, provider: FinanzStaticProvider()) { entry in
            FreeToSpendWidgetView(entry: entry)
        }
        .configurationDisplayName(LocalizedStringResource("Free to spend"))
        .description(LocalizedStringResource("How much you can still spend this month."))
        .supportedFamilies([.systemSmall])
    }
}
