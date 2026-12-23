import Foundation

/// Picks the news that matters to this user: about their agents, recent, and not seen yet.
nonisolated enum NewsFilter {
    private static let seen = "seen news"
    private static let days = 30.0

    static func unseen(_ news: [Guidance.News], for tools: [AITool], now: Date = .now) -> [Guidance.News] {
        let seen = Set(UserDefaults.standard.stringArray(forKey: seen) ?? [])
        return news.filter { item in
            guard !seen.contains(item.id), let day = item.day, !Set(item.agents).isDisjoint(with: tools) else { return false }
            return now.timeIntervalSince(day) < days * 86_400
        }
    }

    static func markSeen(_ item: Guidance.News) {
        UserDefaults.standard.set((UserDefaults.standard.stringArray(forKey: seen) ?? []) + [item.id], forKey: seen)
    }
}
