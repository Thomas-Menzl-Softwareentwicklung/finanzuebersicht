import SwiftUI
import WidgetKit

struct SavingsGoalWidgetView: View {
    var entry: FinanzEntry

    var body: some View {
        content
            .containerBackground(.fill.tertiary, for: .widget)
            .widgetURL(entry.content.url)
    }

    @ViewBuilder
    private var content: some View {
        if let snapshot = entry.content.snapshot {
            let locale = snapshot.locale
            let goal = entry.content.isSample ? snapshot.goals.first : snapshot.goal(id: entry.goalId)
            VStack(spacing: 6) {
                Text(L10n.string("Savings goal", locale: locale))
                    .font(.caption.weight(.semibold))
                    .foregroundStyle(.secondary)
                    .frame(maxWidth: .infinity, alignment: .leading)
                if let goal {
                    ZStack {
                        GoalRing(ratio: goal.ratio, sensitive: entry.content.hidesFigures)
                        Text(FinanzFormat.percent(goal.ratio, locale: locale))
                            .font(.system(size: 17, weight: .bold, design: .rounded))
                            .minimumScaleFactor(0.6)
                    }
                    .padding(4)
                    .privacySensitive(entry.content.hidesFigures)
                    if entry.content.isSample {
                        UnlockCaption(locale: locale)
                    } else {
                        HStack(spacing: 3) {
                            Text("\(goal.icon) \(goal.title)").lineLimit(1)
                            Text("· \(FinanzFormat.number(goal.current, locale: locale)) / \(FinanzFormat.currency(goal.target, code: snapshot.currencyCode, locale: locale))")
                                .lineLimit(1)
                                .privacySensitive(entry.content.hidesFigures)
                        }
                        .font(.caption2)
                        .foregroundStyle(.secondary)
                        .minimumScaleFactor(0.6)
                    }
                } else {
                    Spacer(minLength: 0)
                    Text(L10n.string("No savings goal", locale: locale))
                        .font(.footnote.weight(.semibold))
                    Spacer(minLength: 0)
                }
            }
        } else {
            OpenAppView(title: L10n.string("Savings goal"))
        }
    }
}

struct SavingsGoalWidget: Widget {
    let kind = "SavingsGoalWidget"

    var body: some WidgetConfiguration {
        AppIntentConfiguration(kind: kind, intent: SelectSavingsGoalIntent.self, provider: SavingsGoalProvider()) { entry in
            SavingsGoalWidgetView(entry: entry)
        }
        .configurationDisplayName(LocalizedStringResource("Savings goal"))
        .description(LocalizedStringResource("Progress towards one of your savings goals."))
        .supportedFamilies([.systemSmall])
    }
}
