import Foundation

struct HistoryEntry: Identifiable, Equatable {
    /// What has to be reversed when the user clicks Undo.
    enum Action: Equatable {
        /// Files on this Mac. The other actions are for sample data.
        case files(SavedChange)
        case finding(String)
        case install(String)
        case toggle(itemID: String, tool: AITool, wasOn: Bool)
        case firstSetup
        case restore
    }

    var id = UUID()
    let date: Date
    let title: String
    let files: [String]
    let action: Action
    var isUndone = false
    /// What the change did to what the agents read, counted again once it was made. Nil where that isn't known.
    var effect: ContextEffect?
    /// The same as the user was shown it before agreeing.
    var planned: ContextEffect?

    var symbol: String {
        switch action {
        case .files(let change) where change.findingID == SavedChange.firstSetup: "person"
        case .files(let change) where change.findingID == SavedChange.restore: "arrow.down"
        case .files, .finding: "checkmark"
        case .install: "plus"
        case .toggle: "switch.2"
        case .firstSetup: "person"
        case .restore: "arrow.down"
        }
    }

    /// The problem this solved, if any.
    var findingID: String? {
        switch action {
        case .files(let change): change.findingID
        case .finding(let id): id
        default: nil
        }
    }
}

extension HistoryEntry {
    init(_ change: SavedChange, home: HomeFolder) {
        self.init(
            id: change.id, date: change.date, title: change.title,
            files: change.steps.map { home.shortPath($0.url) }, action: .files(change), isUndone: change.isUndone,
            effect: change.effect, planned: change.planned
        )
    }
}
