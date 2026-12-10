import AppIntents
import WidgetKit

struct SavingsGoalEntity: AppEntity {
    static var typeDisplayRepresentation: TypeDisplayRepresentation = "Savings goal"
    static var defaultQuery = SavingsGoalQuery()

    var id: String
    var title: String

    var displayRepresentation: DisplayRepresentation { DisplayRepresentation(title: "\(title)") }
}

struct SavingsGoalQuery: EntityQuery {
    private func all() -> [SavingsGoalEntity] {
        (FinanzSnapshotStore.load()?.goals ?? []).map { SavingsGoalEntity(id: $0.id, title: "\($0.icon) \($0.title)") }
    }

    func entities(for identifiers: [SavingsGoalEntity.ID]) async throws -> [SavingsGoalEntity] {
        all().filter { identifiers.contains($0.id) }
    }

    func suggestedEntities() async throws -> [SavingsGoalEntity] { all() }

    func defaultResult() async -> SavingsGoalEntity? { all().first }
}

struct BudgetCategoryEntity: AppEntity {
    static var typeDisplayRepresentation: TypeDisplayRepresentation = "Budget category"
    static var defaultQuery = BudgetCategoryQuery()

    var id: String
    var name: String

    var displayRepresentation: DisplayRepresentation { DisplayRepresentation(title: "\(name)") }
}

struct BudgetCategoryQuery: EntityQuery {
    private func all() -> [BudgetCategoryEntity] {
        (FinanzSnapshotStore.load()?.categories ?? []).map { BudgetCategoryEntity(id: $0.id, name: $0.name) }
    }

    func entities(for identifiers: [BudgetCategoryEntity.ID]) async throws -> [BudgetCategoryEntity] {
        all().filter { identifiers.contains($0.id) }
    }

    func suggestedEntities() async throws -> [BudgetCategoryEntity] { all() }

    func defaultResult() async -> BudgetCategoryEntity? { all().first }
}

struct SelectSavingsGoalIntent: WidgetConfigurationIntent {
    static var title: LocalizedStringResource = "Savings goal"
    static var description = IntentDescription("Choose which savings goal the widget shows.")

    @Parameter(title: "Savings goal")
    var goal: SavingsGoalEntity?
}

enum LockScreenContent: String, AppEnum {
    case freeToSpend, savingsGoal, category, nextFixedCost

    static var typeDisplayRepresentation: TypeDisplayRepresentation = "Shows"
    static var caseDisplayRepresentations: [LockScreenContent: DisplayRepresentation] = [
        .freeToSpend: "Free to spend",
        .savingsGoal: "Savings goal",
        .category: "Budget category",
        .nextFixedCost: "Next fixed cost"
    ]
}

struct LockScreenWidgetIntent: WidgetConfigurationIntent {
    static var title: LocalizedStringResource = "Lock Screen"
    static var description = IntentDescription("Choose what the widget shows.")

    @Parameter(title: "Shows", default: .freeToSpend)
    var content: LockScreenContent

    @Parameter(title: "Savings goal")
    var goal: SavingsGoalEntity?

    @Parameter(title: "Budget category")
    var category: BudgetCategoryEntity?

    static var parameterSummary: some ParameterSummary {
        When(\.$content, .equalTo, LockScreenContent.savingsGoal) {
            Summary {
                \.$content
                \.$goal
            }
        } otherwise: {
            When(\.$content, .equalTo, LockScreenContent.category) {
                Summary {
                    \.$content
                    \.$category
                }
            } otherwise: {
                Summary {
                    \.$content
                }
            }
        }
    }
}
