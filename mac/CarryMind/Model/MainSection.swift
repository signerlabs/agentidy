import Foundation

enum MainSection: String, CaseIterable, Identifiable {
    case checkup, discover, setup, history, sync

    var id: Self { self }

    var title: String {
        switch self {
        case .checkup: "Checkup"
        case .discover: "Discover"
        case .setup: "My Setup"
        case .history: "History"
        case .sync: "Sync"
        }
    }

    var symbol: String {
        switch self {
        case .checkup: "checklist"
        case .discover: "square.grid.2x2"
        case .setup: "slider.horizontal.3"
        case .history: "clock.arrow.circlepath"
        case .sync: "arrow.triangle.2.circlepath"
        }
    }
}
