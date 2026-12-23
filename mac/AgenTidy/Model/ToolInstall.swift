import Foundation

/// One installed copy of a tool. A desktop app brings its own copy, which updates separately from the one in the terminal.
nonisolated struct ToolInstall: Identifiable, Equatable {
    enum Place {
        case terminal, desktop

        var name: String {
            switch self {
            case .terminal: "Terminal"
            case .desktop: "Desktop"
            }
        }

        var symbol: String {
            switch self {
            case .terminal: "terminal"
            case .desktop: "macwindow"
            }
        }
    }

    let place: Place
    /// Nil when the app doesn't say which version it carries.
    let version: String?

    var id: Place { place }
}
