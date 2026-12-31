import XCTest
import UIKit

/// App Store screenshot automation for the MAUI iOS app.
/// Host app bundle id: `de.thomasmenzl.finanzuebersicht` (built by `dotnet build`, not this Xcode project).
final class FinanzuebersichtUITests: XCTestCase {

    private static let mauiBundleIdentifier = "de.thomasmenzl.finanzuebersicht"
    private let elementTimeout: TimeInterval = 15

    /// Shell tab order in `AppShell.xaml` (locale-independent; ShellContent AutomationIds do not reach UITabBar on iOS).
    private enum Tab {
        static let dashboard = 0
        static let transactions = 1
        static let recurring = 2
        static let management = 3
        static let savings = 4
    }

    override func setUpWithError() throws {
        continueAfterFailure = false
    }

    // MARK: - Helpers

    private func element(_ id: String, in app: XCUIApplication) -> XCUIElement {
        app.descendants(matching: .any)[id]
    }

    @discardableResult
    private func waitForAnyMarker(_ markers: [String], in app: XCUIApplication, timeout: TimeInterval) -> Bool {
        let deadline = Date().addingTimeInterval(timeout)
        while Date() < deadline {
            for marker in markers {
                // Exact label match
                if app.staticTexts[marker].exists { return true }
                if app.descendants(matching: .any)[marker].exists { return true }

                // MAUI often exposes compound accessibility labels; match by substring.
                let predicate = NSPredicate(format: "label CONTAINS[c] %@", marker)
                let match = app.descendants(matching: .any).matching(predicate).firstMatch
                if match.exists { return true }
            }
            RunLoop.current.run(until: Date().addingTimeInterval(0.25))
        }
        return false
    }

    private func waitForSeededContent(in app: XCUIApplication) {
        // Allow async seed + DataChanged to settle (dashboard can appear before seed finishes).
        RunLoop.current.run(until: Date().addingTimeInterval(1.5))

        // Prefer markers that actually appear on Dashboard (categories / accounts).
        // Transaction titles like REWE live on the Transactions tab.
        let dashboardMarkers = [
            "Lebensmittel", "Wohnen", "Transport", "Girokonto", "Gehalt",
            "Groceries", "Housing", "Transport", "Checking", "Salary",
            "Alimentación", "Vivienda", "Alimentation", "Logement"
        ]
        if waitForAnyMarker(dashboardMarkers, in: app, timeout: 20) {
            return
        }

        // Fallback: open Transactions — titles are guaranteed there after a successful seed.
        tapTab(Tab.transactions, in: app)
        _ = waitFor("page.transactions", in: app)
        let transactionMarkers = [
            "REWE", "Gehalt", "Miete", "Netflix", "Café",
            "Salary", "Rent", "Grocery"
        ]
        XCTAssertTrue(
            waitForAnyMarker(transactionMarkers, in: app, timeout: 30),
            "Seeded fixture content not visible on Dashboard or Transactions"
        )
        tapTab(Tab.dashboard, in: app)
        _ = waitFor("page.dashboard", in: app)
    }

    @discardableResult
    private func waitFor(_ id: String, in app: XCUIApplication, timeout: TimeInterval? = nil) -> XCUIElement {
        let el = element(id, in: app)
        let wait = timeout ?? elementTimeout
        XCTAssertTrue(el.waitForExistence(timeout: wait), "\(id) not found in accessibility tree")
        return el
    }

    private func tapTab(_ index: Int, in app: XCUIApplication) {
        let tab = app.tabBars.buttons.element(boundBy: index)
        XCTAssertTrue(tab.waitForExistence(timeout: elementTimeout), "tab bar button at index \(index) not found")
        tab.tap()
    }

    private func waitForSavingsCardLayout(in app: XCUIApplication) {
        // Require the full accessible card, not just a page title or a single label.
        let predicate = NSPredicate(format:
            "(label CONTAINS %@ OR label CONTAINS %@ OR label CONTAINS %@ OR label CONTAINS %@) AND label CONTAINS %@",
            "Urlaub 2027", "Vacation 2027", "Vacaciones 2027", "Vacances 2027", "56")
        let card = app.descendants(matching: .any).matching(predicate).firstMatch
        XCTAssertTrue(card.waitForExistence(timeout: elementTimeout))
        let laidOut = NSPredicate { _, _ in card.exists && card.frame.height >= 100 }
        let ready = XCTNSPredicateExpectation(predicate: laidOut, object: card)
        XCTAssertEqual(XCTWaiter.wait(for: [ready], timeout: 15), .completed,
                       "Savings card is still clipped; do not save an incomplete store screenshot")
    }

    private func tapSettings(in app: XCUIApplication) {
        let candidates = [
            app.navigationBars.buttons["toolbar.settings"],
            app.buttons["toolbar.settings"],
            element("toolbar.settings", in: app)
        ]
        let deadline = Date().addingTimeInterval(elementTimeout)
        while Date() < deadline {
            for candidate in candidates where candidate.exists {
                candidate.tap()
                return
            }
            RunLoop.current.run(until: Date().addingTimeInterval(0.2))
        }
        XCTFail("toolbar.settings not found in accessibility tree")
    }

    private func dismissQuickExpenseSheetIfPresent(in app: XCUIApplication) {
        let sheet = element("sheet.quick-expense", in: app)
        guard sheet.waitForExistence(timeout: 2) else { return }

        sheet.swipeDown()
        if !sheet.exists { return }

        // iPad form sheets often ignore a single swipe — try common dismiss controls.
        for title in ["Abbrechen", "Cancel", "Schließen", "Close", "Fertig", "Done"] {
            let button = app.buttons[title]
            if button.exists {
                button.tap()
                break
            }
        }

        if sheet.exists {
            app.swipeDown()
        }

        let gone = NSPredicate(format: "exists == false")
        let expectation = XCTNSPredicateExpectation(predicate: gone, object: sheet)
        _ = XCTWaiter.wait(for: [expectation], timeout: 5)
    }

    // MARK: - Screenshot flow

    @MainActor
    func testCompactTransactionHeader() throws {
        guard UIDevice.current.userInterfaceIdiom == .phone else {
            throw XCTSkip("Compact transaction header checks apply to iPhone layout")
        }

        let app = XCUIApplication(bundleIdentifier: Self.mauiBundleIdentifier)
        app.launchArguments = ["--screenshot-demo", "-AppleLanguages", "(de)", "-AppleLocale", "de_DE"]
        app.launch()
        waitFor("page.dashboard", in: app, timeout: 30)
        tapTab(Tab.transactions, in: app)
        let list = waitFor("transactions.month-list", in: app)
        let headerHeight = list.frame.minY - app.navigationBars.firstMatch.frame.maxY
        print("Transaction header height: \(headerHeight)")
        XCTAssertLessThanOrEqual(headerHeight, 112, "The default header should fit in two touch-sized rows")

        let screenshot = XCTAttachment(screenshot: app.screenshot())
        screenshot.name = "transactions-compact-header"
        screenshot.lifetime = .keepAlways
        self.add(screenshot)

        let toggle = waitFor("transactions.search-toggle", in: app)
        toggle.tap()
        // MAUI puts the AutomationId on UISearchBar, not its inner search field.
        let field = app.searchFields.firstMatch
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        field.tap()
        field.typeText("REWE")
        waitFor("transactions.search-list", in: app)
        toggle.tap()
        XCTAssertFalse(field.exists)
        XCTAssertTrue(element("transactions.search-list", in: app).exists, "Collapsing search must preserve its results")

        toggle.tap()
        XCTAssertTrue(field.waitForExistence(timeout: 5))
        field.tap()
        field.typeText(String(repeating: XCUIKeyboardKey.delete.rawValue, count: 4))
        toggle.tap()
        waitFor("transactions.month-list", in: app)
        waitFor("transactions.all", in: app).tap()
        waitFor("transactions.search-list", in: app)
        waitFor("transactions.month", in: app).tap()
        waitFor("transactions.month-list", in: app)
    }

    @MainActor
    func testPhoneActionsWithLargeText() throws {
        let app = XCUIApplication(bundleIdentifier: Self.mauiBundleIdentifier)
        app.launchArguments = ["--screenshot-demo", "-AppleLanguages", "(de)", "-AppleLocale", "de_DE"]
        app.launch()
        waitFor("page.dashboard", in: app, timeout: 30)
        tapTab(Tab.transactions, in: app)
        let importButton = waitFor("transactions.import", in: app)
        let transfer = waitFor("transactions.transfer", in: app)
        let add = waitFor("transactions.add", in: app)
        for button in [importButton, transfer, add] {
            XCTAssertTrue(button.isHittable)
            XCTAssertGreaterThanOrEqual(button.frame.minX, app.frame.minX)
            XCTAssertLessThanOrEqual(button.frame.maxX, app.frame.maxX)
            XCTAssertLessThanOrEqual(button.frame.maxY, app.tabBars.firstMatch.frame.minY)
        }
        XCTAssertFalse(importButton.frame.intersects(transfer.frame))
        XCTAssertFalse(importButton.frame.intersects(add.frame))
        XCTAssertFalse(transfer.frame.intersects(add.frame))
        let screenshot = XCTAttachment(screenshot: app.screenshot())
        screenshot.name = "layout-transactions-large-text"
        screenshot.lifetime = .keepAlways
        self.add(screenshot)
    }

    @MainActor
    func testPhoneLayoutActionsAndPeriodNavigation() throws {
        let app = XCUIApplication(bundleIdentifier: Self.mauiBundleIdentifier)
        app.launchArguments = ["--screenshot-demo", "-AppleLanguages", "(de)", "-AppleLocale", "de_DE"]
        app.launch()
        waitFor("page.dashboard", in: app, timeout: 30)
        waitForSeededContent(in: app)

        let dashboardScreenshot = XCTAttachment(screenshot: app.screenshot())
        dashboardScreenshot.name = "layout-dashboard"
        dashboardScreenshot.lifetime = .keepAlways
        self.add(dashboardScreenshot)

        let period = waitFor("dashboard.period", in: app)
        let month = period.buttons.element(boundBy: 0)
        let year = period.buttons.element(boundBy: 1)
        XCTAssertTrue(year.isHittable)
        year.tap()
        XCTAssertTrue(waitForAnyMarker(["Jahresausgaben", "Annual expenses"], in: app, timeout: 10))
        month.tap()
        app.scrollViews.firstMatch.swipeUp()
        let categoriesScreenshot = XCTAttachment(screenshot: app.screenshot())
        categoriesScreenshot.name = "layout-dashboard-categories"
        categoriesScreenshot.lifetime = .keepAlways
        self.add(categoriesScreenshot)
        let quick = waitFor("fab.schnell", in: app)
        XCTAssertTrue(quick.isHittable)
        XCTAssertGreaterThan(quick.frame.midX, app.frame.midX)
        XCTAssertLessThanOrEqual(quick.frame.maxY, app.tabBars.firstMatch.frame.minY)
        quick.tap()
        waitFor("sheet.quick-expense", in: app)
        dismissQuickExpenseSheetIfPresent(in: app)

        tapTab(Tab.transactions, in: app)
        let add = waitFor("transactions.add", in: app)
        let transfer = waitFor("transactions.transfer", in: app)
        let importButton = waitFor("transactions.import", in: app)
        XCTAssertTrue(add.isHittable)
        XCTAssertTrue(transfer.isHittable)
        XCTAssertTrue(importButton.isHittable)
        XCTAssertLessThanOrEqual(add.frame.maxY, app.tabBars.firstMatch.frame.minY)
        let list = waitFor("transactions.month-list", in: app)
        let actionsTop = min(add.frame.minY, transfer.frame.minY, importButton.frame.minY)
        XCTAssertLessThanOrEqual(list.frame.maxY, actionsTop)
        let transactionsScreenshot = XCTAttachment(screenshot: app.screenshot())
        transactionsScreenshot.name = "layout-transactions"
        transactionsScreenshot.lifetime = .keepAlways
        self.add(transactionsScreenshot)
        list.swipeUp()
        XCTAssertTrue(add.isHittable)
        XCTAssertTrue(importButton.isHittable)
        add.tap()
        XCTAssertTrue(waitForAnyMarker(["Neue Transaktion", "New transaction", "Betrag", "Amount"], in: app, timeout: 10))
    }

    @MainActor
    func testScreenshots() throws {
        // Every shot opens its own demo scene (same as the Mac capture script). iPad now shows
        // a sidebar instead of a tab bar, so tab taps would only work on iPhone.
        let app = XCUIApplication(bundleIdentifier: Self.mauiBundleIdentifier)
        setupSnapshot(app)
        let captureArguments = app.launchArguments + ["--screenshot-demo"]

        func open(_ scene: String, waitingFor pageId: String) {
            app.terminate()
            app.launchArguments = captureArguments + ["--screenshot-scene", scene]
            app.launch()
            waitFor(pageId, in: app, timeout: 30)
        }

        open("dashboard", waitingFor: "page.dashboard")
        waitForSeededContent(in: app)
        snapshot("01-dashboard")

        open("transactions", waitingFor: "page.transactions")
        XCTAssertTrue(waitForAnyMarker(["REWE", "Gehalt", "Miete", "Salary", "Rent", "Supermercado", "Supermarché"], in: app, timeout: 15))
        snapshot("02-transactions")

        open("quick-expense", waitingFor: "page.quick-expense")
        XCTAssertTrue(waitForAnyMarker(["Kaffee und Kuchen", "Coffee and cake", "Café y tarta", "Café et gâteau"], in: app, timeout: 15))
        snapshot("03-quick-expense")

        open("recurring", waitingFor: "page.recurring")
        if app.staticTexts["Rent"].exists {
            XCTAssertFalse(app.staticTexts.matching(NSPredicate(format: "label CONTAINS %@", "Ausgabe")).firstMatch.exists,
                           "English recurring rows must not show the German enum name")
        }
        XCTAssertTrue(waitForAnyMarker(["-950", "-$950", "-€950"], in: app, timeout: 10),
                      "Recurring expenses must show their amount with an expense sign")
        snapshot("04-recurring")

        open("management", waitingFor: "page.management")
        snapshot("05-management")

        open("savings", waitingFor: "page.savings")
        waitForSavingsCardLayout(in: app)
        snapshot("06-savings")

        open("settings", waitingFor: "page.settings")
        snapshot("07-settings")

        open("accounts", waitingFor: "page.management")
        XCTAssertTrue(waitForAnyMarker(["Girokonto", "Checking Account", "Cuenta corriente", "Compte courant"], in: app, timeout: 10))
        snapshot("08-accounts")

        open("import", waitingFor: "page.import-preview")
        XCTAssertTrue(waitForAnyMarker(["REWE", "Netflix"], in: app, timeout: 15))
        snapshot("09-import")

        open("month-review", waitingFor: "page.month-review")
        XCTAssertTrue(waitForAnyMarker(["Wohnen", "Housing", "Vivienda", "Logement"], in: app, timeout: 15))
        snapshot("10-month-review")

        open("fixed-costs", waitingFor: "page.recurring")
        let fixedCosts = waitFor("planung.segment", in: app).buttons.element(boundBy: 1)
        let selected = XCTNSPredicateExpectation(predicate: NSPredicate(format: "isSelected == true"), object: fixedCosts)
        XCTAssertEqual(XCTWaiter().wait(for: [selected], timeout: 15), .completed,
                       "The fixed costs segment must be selected")
        XCTAssertTrue(waitForAnyMarker(["Miete", "Rent", "Alquiler", "Loyer"], in: app, timeout: 15))
        snapshot("11-fixed-costs")
    }
}
