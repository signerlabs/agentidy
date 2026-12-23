import Foundation

/// What can go wrong with AgenTidy's server, in words for the user.
enum ServiceProblem: Error, Equatable {
    case badEmail, badCode, codeExpired, tooManyRequests, signedOut, accountDisabled
    case dailyLimit, tooLarge, checkFailed, offline, unavailable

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
        default: .unavailable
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
        case .tooLarge: "Too much to read at once. Send fewer files."
        case .checkFailed: "The AI didn’t finish. Try again."
        case .offline: "Can’t reach AgenTidy. Check your connection and try again."
        case .unavailable: "AgenTidy isn’t available right now. Try again later."
        }
    }
}
