import Foundation

/// Answers a newcomer gives, and the rules they turn into.
struct FirstSetupAnswers: Equatable {
    enum Work: String, CaseIterable, Identifiable {
        case writing = "Writing"
        case websites = "Websites and apps"
        case numbers = "Spreadsheets"
        case research = "Research"
        case planning = "Planning"
        var id: Self { self }

        /// What Discover suggests to someone who picked this answer.
        var suggestedItemID: CatalogItem.ID {
            switch self {
            case .writing: "plain-words"
            case .websites: "page-check"
            case .numbers: "chart-maker"
            case .research: "sheet-reader"
            case .planning: "trip-planner"
            }
        }
    }

    enum Style: String, CaseIterable, Identifiable {
        case short = "Short"
        case detailed = "Detailed"
        var id: Self { self }

        var rule: String {
            switch self {
            case .short: "Keep answers short. Lead with the result."
            case .detailed: "Explain your reasoning in plain words. I’m still learning."
            }
        }
    }

    enum Boundary: String, CaseIterable, Identifiable {
        case send = "Sending or posting"
        case delete = "Deleting files"
        case pay = "Spending money"
        var id: Self { self }

        var rule: String {
            switch self {
            case .send: "Ask me before you send or post anything."
            case .delete: "Ask me before you delete files."
            case .pay: "Ask me before you spend money."
            }
        }
    }

    var work: Set<Work> = [.writing]
    var language = "English"
    /// The language for texts that other people read. Nil when it is the same.
    var publishLanguage: String?
    var style = Style.short
    var boundaries = Set(Boundary.allCases)
    /// Anything else, in the user's own words.
    var more = ""

    var rulesText: String {
        let topics = Work.allCases.filter(work.contains).map { $0.rawValue.lowercased() }
        var sections = topics.isEmpty ? [] : ["# About me\nI mostly use my agent for \(topics.formatted())."]
        var habits = ["Reply in \(language)."]
        if let publishLanguage, publishLanguage != language { habits.append("Write texts for other people in \(publishLanguage), unless I say otherwise.") }
        habits.append(style.rule)
        sections.append("# How to work with me\n" + habits.joined(separator: "\n"))
        let limits = Boundary.allCases.filter(boundaries.contains).map(\.rule)
        if !limits.isEmpty {
            sections.append("# Always check first\n" + limits.joined(separator: "\n"))
        }
        let more = more.trimmingCharacters(in: .whitespacesAndNewlines)
        if !more.isEmpty { sections.append("# Also\n" + more) }
        return sections.joined(separator: "\n\n")
    }
}
