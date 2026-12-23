import XCTest

/// Walks the path that matters most: scan, check with AI, fix, undo.
final class MainFlowTests: XCTestCase {
    @MainActor
    func testScanFixAndUndo() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-atFastDemo", "-ApplePersistenceIgnoreState", "YES"]
        app.launch()

        app.buttons["welcome.scan"].click()
        XCTAssert(app.buttons["checkup.ai"].waitForExistence(timeout: 10))
        app.buttons["checkup.ai"].click()

        app.buttons["ai.key"].click()
        app.secureTextFields["ai.keyField"].click()
        app.secureTextFields["ai.keyField"].typeText("demo")
        app.buttons["ai.keyContinue"].click()
        app.buttons["ai.start"].click()

        XCTAssert(app.buttons["checkup.fixAll"].waitForExistence(timeout: 10))
        app.buttons["checkup.fixAll"].click()
        // Leave one out, to look at it on its own.
        app.checkBoxes["fixAll.include.language-conflict"].click()
        app.buttons["fixAll.confirm"].click()

        app.buttons["checkup.tile.conflict"].click()
        XCTAssert(app.buttons["finding.skip"].waitForExistence(timeout: 5))
        app.buttons["finding.skip"].click()
        app.buttons["checkup.back"].click()

        app.buttons["sidebar.history"].click()
        XCTAssert(app.buttons["history.undo"].firstMatch.waitForExistence(timeout: 5))
        app.buttons["history.undo"].firstMatch.click()
        XCTAssert(app.staticTexts["Undone"].firstMatch.waitForExistence(timeout: 5))
    }
}
