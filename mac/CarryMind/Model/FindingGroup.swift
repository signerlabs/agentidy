import Foundation

enum FindingGroup: String, CaseIterable, Identifiable {
    case broken, conflict, tidy

    var id: Self { self }

    var title: String {
        switch self {
        case .broken: "Not working"
        case .conflict: "Your tools disagree"
        case .tidy: "Worth tidying"
        }
    }

    /// Fits in a tab.
    var shortTitle: String {
        switch self {
        case .broken: "Not working"
        case .conflict: "Disagree"
        case .tidy: "Tidy up"
        }
    }

    /// Asset name of the picture on the overview tile.
    var art: String {
        switch self {
        case .broken: "Art/plug"
        case .conflict: "Art/bubbles"
        case .tidy: "Art/plates"
        }
    }
}
