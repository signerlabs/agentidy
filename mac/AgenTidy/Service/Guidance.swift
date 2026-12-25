import Foundation

/// How an AI is asked to check a setup, what the vendors say about it, and what they changed lately.
/// Comes with the app, and is replaced when AgenTidy's server has something newer.
nonisolated struct Guidance: Sendable {
    /// Something a vendor says on its own pages.
    struct Statement: Decodable, Sendable {
        let id: String
        let title: String
        let url: URL
        let says: String
    }

    /// How to ask, and what the answer has to look like, as JSON.
    struct Question: Sendable {
        let instructions: String
        let schema: Data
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
        struct Check: Decodable {
            struct Review: Decodable { let instructions: String }

            let instructions: String
            let review: Review
        }

        let version: String
        let models: [String: String]
        let check: Check
        let guidance: [Statement]
        let news: [News]
    }

    /// Sorts by date: later ones are larger.
    let version: String
    /// One per provider.
    let models: [String: String]
    /// Finds problems.
    let check: Question
    /// Goes over what was found.
    let review: Question
    let statements: [Statement]
    let news: [News]

    init?(_ data: Data) {
        guard let content = try? JSONDecoder().decode(Content.self, from: data),
              let all = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any], let schema = all["schema"] as? [String: Any],
              let reviewSchema = ((all["check"] as? [String: Any])?["review"] as? [String: Any])?["schema"] as? [String: Any],
              let text = try? JSONSerialization.data(withJSONObject: schema), let reviewText = try? JSONSerialization.data(withJSONObject: reviewSchema)
        else { return nil }
        version = content.version
        models = content.models
        check = Question(instructions: content.check.instructions, schema: text)
        review = Question(instructions: content.check.review.instructions, schema: reviewText)
        statements = content.guidance
        news = content.news.sorted { $0.date > $1.date }
    }
}
