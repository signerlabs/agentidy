import XCTest

/// Walks the path that matters most: scan, check with AI, fix, install.
final class MainFlowTests: XCTestCase {
    @MainActor
    func testScanFixAndInstall() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-cmFastDemo", "-ApplePersistenceIgnoreState", "YES"]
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
        app.buttons["fixAll.confirm"].click()

        // Review one group and settle its first problem.
        app.buttons["checkup.tile.conflict"].click()
        XCTAssert(app.buttons["finding.skip"].waitForExistence(timeout: 5))
        app.buttons["finding.skip"].click()
        app.buttons["checkup.back"].click()

        app.buttons["sidebar.discover"].click()
        app.buttons["discover.install.newsletter-editor"].firstMatch.click()
        XCTAssert(app.staticTexts["discover.installed.newsletter-editor"].firstMatch.waitForExistence(timeout: 10))
    }
}
