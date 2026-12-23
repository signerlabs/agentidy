import Foundation

/// Starting points for trying the mock. Remove together with the sample data.
enum DemoScenario: String, CaseIterable, Identifiable {
    case experienced, newcomer, newMac

    var id: Self { self }

    var title: String {
        switch self {
        case .experienced: "Someone with a lot set up"
        case .newcomer: "Someone new to AI tools"
        case .newMac: "An existing user on a new Mac"
        }
    }
}
