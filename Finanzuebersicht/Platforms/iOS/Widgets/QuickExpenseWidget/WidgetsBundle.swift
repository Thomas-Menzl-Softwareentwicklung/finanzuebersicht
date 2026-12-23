import WidgetKit
import SwiftUI

/// All widgets of the extension. Quick expense (interactive, since 1.2x) plus the Pro display widgets (1.29).
@main
struct FinanzWidgets: WidgetBundle {
    var body: some Widget {
        QuickExpenseWidget()
        FreeToSpendWidget()
        SavingsGoalWidget()
        BudgetPaceWidget()
        LockScreenWidget()
    }
}
