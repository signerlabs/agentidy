import Foundation

struct HistoryEntry: Identifiable, Equatable {
    /// What has to be reversed when the user clicks Undo.
    enum Action: Equatable {
        case finding(String)
        case install(String)
        case toggle(itemID: String, tool: AITool, wasOn: Bool)
        case firstSetup
        case restore
    }

    let id = UUID()
    let date: Date
    let title: String
    let files: [String]
    let action: Action
    var isUndone = false

    var symbol: String {
        switch action {
        case .finding: "checkmark"
        case .install: "plus"
        case .toggle: "switch.2"
        case .firstSetup: "person"
        case .restore: "arrow.down"
        }
    }
}
