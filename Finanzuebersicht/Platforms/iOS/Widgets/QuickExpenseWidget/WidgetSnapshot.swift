import Foundation
import SwiftUI

/// Mirror of `WidgetSnapshotSerializer` (C#). The app precomputes one `SnapshotDay` per remaining day of the
/// month; the widget only picks today's entry and never calculates money itself.
struct FinanzSnapshot: Codable {
    static let supportedSchemaVersion = 1

    var schemaVersion: Int
    var validUntil: String
    var currencyCode: String
    var languageCode: String
    var hasPro: Bool
    var hideOnLockScreen: Bool
    var days: [SnapshotDay]
    var goals: [SnapshotGoal]
    var categories: [SnapshotCategoryOption]

    func day(for date: Date) -> SnapshotDay? {
        let key = DayKey.string(date)
        return days.first { $0.date == key }
    }

    var locale: Locale {
        languageCode.isEmpty ? QuickExpenseSharedStore.preferredLocale : Locale(identifier: languageCode)
    }
}

enum FinanzPace: String, Codable {
    case underPlan, onPlan, overPlan, overBudget

    var color: Color {
        switch self {
        case .underPlan, .onPlan: return .green
        case .overPlan: return .orange
        case .overBudget: return .red
        }
    }
}

struct SnapshotDay: Codable {
    var date: String
    var hasBudget: Bool
    var freeToSpend: Double
    var dailyAllowance: Double
    var remainingDays: Int
    var spentRatio: Double
    var expectedRatio: Double
    var paceDifference: Double
    var pace: FinanzPace
    var categories: [SnapshotCategoryDay]
    var nextFixedCost: SnapshotFixedCost?
}

struct SnapshotCategoryDay: Codable {
    var id: String
    var name: String
    var spentRatio: Double
    var pace: FinanzPace
}

struct SnapshotFixedCost: Codable {
    var title: String
    var date: String
    var amount: Double
    var daysUntil: Int
}

struct SnapshotGoal: Codable {
    var id: String
    var title: String
    var icon: String
    var target: Double
    var current: Double

    var ratio: Double {
        guard target > 0 else { return 0 }
        return min(max(current / target, 0), 1)
    }
}

struct SnapshotCategoryOption: Codable {
    var id: String
    var name: String
}

enum FinanzSnapshotStore {
    static let fileName = "widget-snapshot.json"

    /// Nil when the file is missing, unreadable or of an unknown schema version: widgets then say "Open the app".
    static func load() -> FinanzSnapshot? {
        guard let url = QuickExpenseSharedStore.containerURL?.appendingPathComponent(fileName),
              let data = try? Data(contentsOf: url),
              let snapshot = try? JSONDecoder().decode(FinanzSnapshot.self, from: data),
              snapshot.schemaVersion == FinanzSnapshot.supportedSchemaVersion else {
            return nil
        }
        return snapshot
    }

    /// Example numbers from the design, shown without Pro and in the widget gallery.
    static func sample(currencyCode: String? = nil, languageCode: String? = nil) -> FinanzSnapshot {
        let today = DayKey.string(Date())
        let locale = languageCode.map { Locale(identifier: $0) } ?? QuickExpenseSharedStore.preferredLocale
        let groceries = L10n.string("Groceries", locale: locale)
        let leisure = L10n.string("Leisure", locale: locale)
        let day = SnapshotDay(
            date: today,
            hasBudget: true,
            freeToSpend: 412,
            dailyAllowance: 37,
            remainingDays: 11,
            spentRatio: 0.62,
            expectedRatio: 0.65,
            paceDifference: -45,
            pace: .underPlan,
            categories: [
                SnapshotCategoryDay(id: "sample-groceries", name: groceries, spentRatio: 0.78, pace: .overPlan),
                SnapshotCategoryDay(id: "sample-leisure", name: leisure, spentRatio: 0.40, pace: .underPlan)
            ],
            nextFixedCost: SnapshotFixedCost(title: L10n.string("Rent", locale: locale), date: today, amount: 850, daysUntil: 3))
        return FinanzSnapshot(
            schemaVersion: FinanzSnapshot.supportedSchemaVersion,
            validUntil: today,
            currencyCode: currencyCode ?? (Locale.current.currency?.identifier ?? "EUR"),
            languageCode: languageCode ?? "",
            hasPro: false,
            hideOnLockScreen: false,
            days: [day],
            goals: [SnapshotGoal(id: "sample-goal", title: L10n.string("Vacation", locale: locale), icon: "🏖", target: 3000, current: 2040)],
            categories: [
                SnapshotCategoryOption(id: "sample-groceries", name: groceries),
                SnapshotCategoryOption(id: "sample-leisure", name: leisure)
            ])
    }
}

/// Calendar days as the app writes them (`yyyy-MM-dd`, local calendar).
enum DayKey {
    private static let formatter: DateFormatter = {
        let f = DateFormatter()
        f.calendar = Calendar(identifier: .gregorian)
        f.locale = Locale(identifier: "en_US_POSIX")
        f.timeZone = .current
        f.dateFormat = "yyyy-MM-dd"
        return f
    }()

    static func string(_ date: Date) -> String { formatter.string(from: date) }

    static func date(_ key: String) -> Date? { formatter.date(from: key) }
}

enum FinanzFormat {
    static func currency(_ value: Double, code: String, locale: Locale, fractionDigits: Int = 0) -> String {
        let f = NumberFormatter()
        f.numberStyle = .currency
        f.locale = locale
        f.currencyCode = code
        f.minimumFractionDigits = fractionDigits
        f.maximumFractionDigits = fractionDigits
        return f.string(from: NSNumber(value: value)) ?? "\(value)"
    }

    static func number(_ value: Double, locale: Locale) -> String {
        let f = NumberFormatter()
        f.numberStyle = .decimal
        f.locale = locale
        f.maximumFractionDigits = 0
        return f.string(from: NSNumber(value: value)) ?? "\(Int(value))"
    }

    static func percent(_ ratio: Double, locale: Locale) -> String {
        let f = NumberFormatter()
        f.numberStyle = .percent
        f.locale = locale
        f.maximumFractionDigits = 0
        return f.string(from: NSNumber(value: max(ratio, 0))) ?? "\(Int(ratio * 100)) %"
    }

    static func monthName(of dayKey: String, locale: Locale) -> String {
        guard let date = DayKey.date(dayKey) else { return "" }
        let f = DateFormatter()
        f.locale = locale
        f.setLocalizedDateFormatFromTemplate("LLLL")
        return f.string(from: date)
    }

    static func paceText(_ day: SnapshotDay, code: String, locale: Locale) -> String {
        let amount = currency(abs(day.paceDifference), code: code, locale: locale)
        switch day.pace {
        case .underPlan: return L10n.string("\(amount) under plan", locale: locale)
        case .overPlan: return L10n.string("\(amount) over plan", locale: locale)
        case .onPlan: return L10n.string("On plan", locale: locale)
        case .overBudget: return L10n.string("Over budget", locale: locale)
        }
    }

    static func remainingText(_ day: SnapshotDay, code: String, locale: Locale) -> String {
        let perDay = currency(day.dailyAllowance, code: code, locale: locale)
        if day.remainingDays <= 1 {
            return L10n.string("Last day · \(perDay)/day", locale: locale)
        }
        return L10n.string("\(day.remainingDays) days left · \(perDay)/day", locale: locale)
    }

    static func dueText(_ cost: SnapshotFixedCost, locale: Locale) -> String {
        switch cost.daysUntil {
        case ...0: return L10n.string("\(cost.title) today", locale: locale)
        case 1: return L10n.string("\(cost.title) tomorrow", locale: locale)
        default: return L10n.string("\(cost.title) in \(cost.daysUntil) days", locale: locale)
        }
    }
}
