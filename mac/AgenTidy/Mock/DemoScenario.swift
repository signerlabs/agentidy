import Foundation

/// Starting points for trying the mock. Remove together with the sample data.
enum DemoScenario: String, CaseIterable, Identifiable {
    case experienced, newcomer, newMac, noTools

    var id: Self { self }

    /// What the mock scan finds.
    var installedTools: [AITool] {
        switch self {
        case .experienced: AITool.allCases
        case .newcomer, .newMac: [.claude, .codex]
        case .noTools: []
        }
    }

    var title: String {
        switch self {
        case .experienced: "Lots set up"
        case .newcomer: "New to agents"
        case .newMac: "New Mac"
        case .noTools: "No agents"
        }
    }
}
