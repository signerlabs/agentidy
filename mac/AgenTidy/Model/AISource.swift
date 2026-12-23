import Foundation

/// Where the language model for the deeper check comes from.
enum AISource: Equatable {
    case none
    case account
    case apiKey(APIProvider)
}
