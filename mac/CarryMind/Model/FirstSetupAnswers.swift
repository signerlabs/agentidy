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
        case short = "Short and direct"
        case detailed = "With explanations"
        var id: Self { self }

        var rule: String {
            switch self {
            case .short: "Keep answers short. Lead with the result."
            case .detailed: "Explain your reasoning in plain words. I’m still learning."
            }
        }
    }

    enum Boundary: String, CaseIterable, Identifiable {
        case send = "Sending or posting anything"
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
    var style = Style.short
    var boundaries = Set(Boundary.allCases)

    var rulesText: String {
        let topics = Work.allCases.filter(work.contains).map { $0.rawValue.lowercased() }
        var sections = ["# About me" + (topics.isEmpty ? "" : "\nI mostly use AI for \(topics.formatted()).")]
        sections.append("# How to work with me\nReply in \(language).\n\(style.rule)")
        let limits = Boundary.allCases.filter(boundaries.contains).map(\.rule)
        if !limits.isEmpty {
            sections.append("# Always check first\n" + limits.joined(separator: "\n"))
        }
        return sections.joined(separator: "\n\n")
    }
}
