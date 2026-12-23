import SwiftUI
import WidgetKit

/// Bar with the spent share and a line where spending should stand today.
struct PaceBar: View {
    var ratio: Double
    var expected: Double?
    var color: Color
    var height: CGFloat = 6
    /// Set to the widget's "hide figures" flag: shapes are not redacted by `.privacySensitive()`,
    /// so while the device is locked the bar draws empty and without the plan line.
    var sensitive: Bool = false
    @Environment(\.redactionReasons) private var redactionReasons

    private var masked: Bool { sensitive && redactionReasons.contains(.privacy) }

    var body: some View {
        let ratio = masked ? 0 : self.ratio
        let expected = masked ? nil : self.expected
        return GeometryReader { geo in
            let width = geo.size.width
            ZStack(alignment: .leading) {
                Capsule().fill(Color.secondary.opacity(0.25)).frame(height: height)
                Capsule().fill(color).frame(width: width * clamp(ratio), height: height)
                    .widgetAccentable()
                if let expected {
                    Rectangle()
                        .fill(Color.primary)
                        .frame(width: 2, height: height + 6)
                        .offset(x: max(0, min(width - 2, width * clamp(expected) - 1)))
                }
            }
            .frame(maxHeight: .infinity)
        }
        .frame(height: height + 6)
        .accessibilityHidden(true)
    }

    private func clamp(_ value: Double) -> Double { min(max(value, 0), 1) }
}

struct GoalRing: View {
    var ratio: Double
    var lineWidth: CGFloat = 9
    /// See `PaceBar.sensitive`.
    var sensitive: Bool = false
    @Environment(\.redactionReasons) private var redactionReasons

    var body: some View {
        let ratio = sensitive && redactionReasons.contains(.privacy) ? 0 : self.ratio
        return ZStack {
            Circle().stroke(Color.secondary.opacity(0.25), lineWidth: lineWidth)
            Circle()
                .trim(from: 0, to: min(max(ratio, 0), 1))
                .stroke(Color.blue, style: StrokeStyle(lineWidth: lineWidth, lineCap: .round))
                .rotationEffect(.degrees(-90))
        }
        .accessibilityHidden(true)
    }
}

/// Shown when there is no usable snapshot or its month is over.
struct OpenAppView: View {
    var title: String?

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            if let title {
                Text(title).font(.caption.weight(.semibold)).foregroundStyle(.secondary)
            }
            Spacer(minLength: 0)
            Label(L10n.string("Open the app"), systemImage: "arrow.up.forward.app")
                .font(.footnote.weight(.semibold))
            Spacer(minLength: 0)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}

struct UnlockCaption: View {
    var locale: Locale

    var body: some View {
        Label(L10n.string("Unlock with Pro", locale: locale), systemImage: "lock.fill")
            .font(.caption2.weight(.semibold))
            .foregroundStyle(.blue)
            .lineLimit(1)
            .minimumScaleFactor(0.8)
    }
}

extension FinanzContent {
    var snapshot: FinanzSnapshot? {
        switch self {
        case .data(let s, _), .sample(let s, _): return s
        case .openApp: return nil
        }
    }

    var day: SnapshotDay? {
        switch self {
        case .data(_, let d), .sample(_, let d): return d
        case .openApp: return nil
        }
    }

    var isSample: Bool {
        if case .sample = self { return true }
        return false
    }

    /// Hide figures while the device is locked (setting in the app, default on). Never for examples.
    var hidesFigures: Bool {
        if case .data(let s, _) = self { return s.hideOnLockScreen }
        return false
    }

    var url: URL? { isSample ? FinanzTimeline.proURL : nil }
}

extension FinanzSnapshot {
    func goal(id: String?) -> SnapshotGoal? {
        if let id, let match = goals.first(where: { $0.id == id }) { return match }
        return goals.first
    }
}

extension SnapshotDay {
    func category(id: String?) -> SnapshotCategoryDay? {
        if let id, let match = categories.first(where: { $0.id == id }) { return match }
        return categories.first
    }
}
