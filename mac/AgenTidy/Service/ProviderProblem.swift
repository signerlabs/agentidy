import Foundation

/// Why a provider gave no answer to a check with the user's own key.
nonisolated enum ProviderProblem: Error, Equatable {
    case badKey, noCredit, busy, tooLarge, noAnswer, offline
    /// The key can't use this model. Another one may do.
    case noAccess
    /// The answer doesn't fit what was asked for. Asking once more helps.
    case notAsAsked
    /// The provider's own words.
    case other(String)
}
