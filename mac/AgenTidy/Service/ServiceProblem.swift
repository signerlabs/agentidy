import Foundation

/// What can go wrong with AgenTidy's server, in words for the user.
enum ServiceProblem: Error, Equatable {
    case badEmail, badCode, codeExpired, tooManyRequests, signedOut, accountDisabled
    case dailyLimit, tooLarge, checkFailed, notApproved, notFound, offline, unavailable
    /// Only with the user's own API key.
    case badKey(APIProvider), noCredit(APIProvider), providerBusy(APIProvider), noKey(APIProvider), provider(APIProvider, says: String), providerOffline(APIProvider)

    init(code: String) {
        self = switch code {
        case "bad_email": .badEmail
        case "bad_code": .badCode
        case "code_expired": .codeExpired
        case "too_many_requests": .tooManyRequests
        case "signed_out", "token_expired": .signedOut
        case "account_disabled": .accountDisabled
        case "daily_limit": .dailyLimit
        case "too_large": .tooLarge
        case "check_failed": .checkFailed
        case "not_approved": .notApproved
        case "not_found": .notFound
        default: .unavailable
        }
    }

    init(_ problem: ProviderProblem, from provider: APIProvider) {
        self = switch problem {
        case .badKey: .badKey(provider)
        case .noCredit: .noCredit(provider)
        case .busy: .providerBusy(provider)
        case .tooLarge: .tooLarge
        case .noAnswer, .notAsAsked: .checkFailed
        case .noAccess: .provider(provider, says: "This key can’t use the model for this check.")
        case .offline: .providerOffline(provider)
        case .other(let message): .provider(provider, says: message)
        }
    }

    var message: String {
        switch self {
        case .badEmail: "That email address doesn’t look right."
        case .badCode: "That code isn’t right. Check the email and try again."
        case .codeExpired: "That code no longer works. Go back and ask for a new one."
        case .tooManyRequests: "Too many tries. Wait a minute and try again."
        case .signedOut: "You’ve been signed out. Sign in and try again."
        case .accountDisabled: "This account can’t be used."
        case .dailyLimit: "That was your last check for today. Come back tomorrow."
        case .tooLarge: "Too much to read at once. Turn some off and try again."
        case .checkFailed: "The AI didn’t finish. Try again."
        case .notApproved: "Another computer has to approve this Mac first."
        case .notFound: "That isn’t there anymore."
        case .badKey(let provider): "\(provider.company) doesn’t accept this key. Check it and try again."
        case .noCredit(let provider): "This key has no credit left at \(provider.company), or has reached its limit."
        case .providerBusy(let provider): "\(provider.company) is busy right now. Try again in a few minutes."
        case .noKey(let provider): "The \(provider.name) key isn’t in your Keychain anymore. Add it again."
        case .provider(let provider, let message): "\(provider.company) says: \(message)"
        case .providerOffline(let provider): "Can’t reach \(provider.company). Check your connection and try again."
        case .offline: "Can’t reach AgenTidy. Check your connection and try again."
        case .unavailable: "AgenTidy isn’t available right now. Try again later."
        }
    }
}
