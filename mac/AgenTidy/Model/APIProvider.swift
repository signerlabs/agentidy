import Foundation

nonisolated enum APIProvider: String, CaseIterable, Codable, Identifiable {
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

    /// Where to make a key.
    var keyPage: URL {
        switch self {
        case .claude: URL(string: "https://platform.claude.com/keys/api-keys")!
        case .openAI: URL(string: "https://platform.openai.com/api-keys")!
        case .gemini: URL(string: "https://aistudio.google.com/api-keys")!
        }
    }
}
