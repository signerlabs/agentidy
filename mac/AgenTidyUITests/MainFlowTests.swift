import XCTest

/// Walks the path that matters most: scan, check with AI, fix, undo.
final class MainFlowTests: XCTestCase {
    @MainActor
    func testScanFixAndUndo() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-ApplePersistenceIgnoreState", "YES", "-atFastDemo"]
        app.launch()

        app.buttons["welcome.scan"].click()
        XCTAssert(app.buttons["checkup.ai"].waitForExistence(timeout: 10))
        app.buttons["checkup.ai"].click()

        app.secureTextFields["ai.keyField"].click()
        app.secureTextFields["ai.keyField"].typeText("demo")
        app.buttons["ai.keyContinue"].click()
        app.buttons["ai.start"].click()

        XCTAssert(app.buttons["checkup.fixAll"].waitForExistence(timeout: 10))
        app.buttons["checkup.fixAll"].click()
        // Leave one out, to look at it on its own. The picture above the list pushes it out of sight.
        let leftOut = app.checkBoxes["fixAll.include.language-conflict"]
        let list = app.sheets.firstMatch.scrollViews.firstMatch
        // Out of sight in the list it still counts as hittable, so where it is decides.
        for _ in 0..<12 where !list.frame.contains(leftOut.frame) { list.scroll(byDeltaX: 0, deltaY: -80) }
        leftOut.click()
        XCTAssertEqual("\(leftOut.value ?? "")", "0")
        app.buttons["fixAll.confirm"].click()
        // The sheet stays to show what the agents read now.
        XCTAssert(app.buttons["fixAll.done"].waitForExistence(timeout: 5))
        app.buttons["fixAll.done"].click()

        app.buttons["checkup.tile.conflict"].click()
        XCTAssert(app.buttons["finding.skip"].waitForExistence(timeout: 5))
        app.buttons["finding.skip"].click()
        // That was the last one, so the overview is back.
        XCTAssert(app.buttons["main.scanAgain"].waitForExistence(timeout: 5))

        app.buttons["sidebar.history"].click()
        XCTAssert(app.buttons["history.undo"].firstMatch.waitForExistence(timeout: 5))
        app.buttons["history.undo"].firstMatch.click()
        XCTAssert(app.staticTexts["Undone"].firstMatch.waitForExistence(timeout: 5))
    }

    /// Signs in, backs up, and keeps the recovery code.
    @MainActor
    func testBackUp() {
        continueAfterFailure = false
        let app = XCUIApplication()
        app.launchArguments = ["-ApplePersistenceIgnoreState", "YES", "-atFastDemo"]
        app.launch()

        app.buttons["welcome.scan"].click()
        XCTAssert(app.buttons["sidebar.backup"].waitForExistence(timeout: 10))
        app.buttons["sidebar.backup"].click()
        app.buttons["backup.signIn"].click()
        app.textFields["signIn.email"].click()
        app.textFields["signIn.email"].typeText("sample@example.com")
        app.buttons["signIn.continue"].click()
        XCTAssert(app.textFields["signIn.code"].waitForExistence(timeout: 5))
        app.textFields["signIn.code"].click()
        app.textFields["signIn.code"].typeText("123456")
        app.buttons["signIn.continue"].click()

        XCTAssert(app.buttons["backup.start"].waitForExistence(timeout: 10))
        app.buttons["backup.start"].click()
        XCTAssert(app.buttons["backUp.confirm"].waitForExistence(timeout: 5))
        app.buttons["backUp.confirm"].click()
        XCTAssert(app.buttons["recovery.done"].waitForExistence(timeout: 10))
        app.buttons["recovery.done"].click()
        XCTAssert(app.buttons["backup.now"].waitForExistence(timeout: 5))
    }
}
