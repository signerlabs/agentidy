import SwiftUI

/// Mac text styles top out small, so the app keeps its own larger scale.
extension Font {
    static let hero = Font.system(size: 46, weight: .bold)
    static let pageTitle = Font.system(size: 32, weight: .bold)
    static let sectionTitle = Font.system(size: 21, weight: .bold)
    static let itemTitle = Font.system(size: 16, weight: .semibold)
    static let reading = Font.system(size: 17)
    static let content = Font.system(size: 15)
    static let detail = Font.system(size: 13)
    static let code = Font.system(size: 13.5, design: .monospaced)
}
