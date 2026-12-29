import Foundation

/// Invented sizes to go with the sample findings. Nothing is counted.
enum SampleLoads {
    /// What the sample agents read before anything is fixed.
    static let experienced: [ContextLoad] = [
        // Personal rules, the list of skills, and the names of the MCP servers and their tools.
        ContextLoad(tool: .claude, scope: .always, tokens: 5_694),
        ContextLoad(tool: .claude, scope: .project("newsletter"), tokens: 417),
        ContextLoad(tool: .claude, scope: .project("shop-site"), tokens: 803),
        // The text of the skills.
        ContextLoad(tool: .claude, scope: .whenUsed, tokens: 3_912),
        ContextLoad(tool: .codex, scope: .always, tokens: 1_236),
        ContextLoad(tool: .codex, scope: .project("newsletter"), tokens: 652),
        ContextLoad(tool: .codex, scope: .whenUsed, tokens: 2_140),
        ContextLoad(tool: .gemini, scope: .project("household"), tokens: 512)
    ]

    /// What the sample AI check spent on the user's key.
    static let checkTokens = 21_480
}
