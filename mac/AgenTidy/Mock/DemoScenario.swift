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
        case .experienced: "Someone with a lot set up"
        case .newcomer: "Someone new to AI tools"
        case .newMac: "An existing user on a new Mac"
        case .noTools: "Someone with no AI tools installed"
        }
    }
}
