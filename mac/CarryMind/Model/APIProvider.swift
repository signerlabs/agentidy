import Foundation

enum APIProvider: String, CaseIterable, Identifiable {
    case claude, openAI, gemini

    var id: Self { self }

    var name: String {
        switch self {
        case .claude: "Claude"
        case .openAI: "OpenAI"
        case .gemini: "Gemini"
        }
    }

    var company: String {
        switch self {
        case .claude: "Anthropic"
        case .openAI: "OpenAI"
        case .gemini: "Google"
        }
    }
}
