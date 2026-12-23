import Foundation

/// Where the language model for the deeper check comes from.
enum AISource: Equatable {
    case none
    case account
    case apiKey(APIProvider)

    var title: String {
        switch self {
        case .none: "AI check is off"
        case .account: "Free AI check"
        case .apiKey(let provider): "\(provider.name) API key"
        }
    }
}
