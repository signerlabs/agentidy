import Foundation

/// How an AI is asked to check a setup, what the vendors say about it, and what they changed lately.
/// Comes with the app, and is replaced when AgenTidy's server has something newer.
nonisolated struct Guidance: Sendable {
    /// Something a vendor says on its own pages.
    struct Statement: Decodable, Sendable {
        let id: String
        let title: String
        let url: URL
    }

    struct News: Decodable, Identifiable, Equatable, Sendable {
        let id: String
        /// Year, month and day.
        let date: String
        let agents: [AITool]
        let title: String
        let summary: String
        let url: URL

        var day: Date? { try? Date(date, strategy: .iso8601.year().month().day()) }
    }

    private struct Content: Decodable {
        let version: String
        let models: [String: String]
        let instructions: String
        let guidance: [Statement]
        let news: [News]
    }

    /// Sorts by date: later ones are larger.
    let version: String
    /// One per provider.
    let models: [String: String]
    let instructions: String
    let statements: [Statement]
    let news: [News]
    /// What the answer has to look like, as JSON.
    let schema: Data

    init?(_ data: Data) {
        guard let content = try? JSONDecoder().decode(Content.self, from: data),
              let all = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any], let schema = all["schema"] as? [String: Any],
              let text = try? JSONSerialization.data(withJSONObject: schema)
        else { return nil }
        version = content.version
        models = content.models
        instructions = content.instructions
        statements = content.guidance
        news = content.news.sorted { $0.date > $1.date }
        self.schema = text
    }
}
