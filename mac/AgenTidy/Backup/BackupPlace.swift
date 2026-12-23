import Foundation

/// Where rules and skills may stand. A backup someone has tampered with must not reach anything else
/// in the home folder, such as a shell profile, a login item or the settings of an agent.
nonisolated enum BackupPlace {
    private static let agentFolders: Set = [".claude", ".codex", ".gemini", ".agents"]

    static func isSkill(_ path: String) -> Bool {
        path.wholeMatch(of: /~\/(?:\.claude|\.codex|\.gemini\/config|\.agents)\/skills\/(?!\.)[^\/]+/) != nil
    }

    /// Rules may be anywhere, because one file can pull in another. They are always plain text.
    static func isRules(_ path: String) -> Bool {
        let parts = path.split(separator: "/", omittingEmptySubsequences: false).map(String.init)
        guard parts.count > 1, parts[0] == "~", parts[1].lowercased() != "library", parts.last?.contains(/(?i).\.(?:md|markdown|mdc|txt)$/) == true else { return false }
        return parts.dropFirst().allSatisfy { !$0.isEmpty && (!$0.hasPrefix(".") || agentFolders.contains($0)) }
    }

    /// These end up in a terminal, so they may only add a marketplace and install a plugin.
    static func isInstall(_ commands: String) -> Bool {
        !commands.isEmpty && commands.split(separator: "\n", omittingEmptySubsequences: false).allSatisfy {
            $0.wholeMatch(of: /(?:claude|codex|agy) plugin (?:marketplace add [\w.\-]+\/[\w.\-]+|(?:install|add) [\w.\-]+(?:@[\w.\-]+)?)/) != nil
        }
    }

    /// A file inside of a skill.
    static func isInside(_ path: String) -> Bool {
        !path.isEmpty && path.split(separator: "/", omittingEmptySubsequences: false).allSatisfy { !["", ".", ".."].contains($0) }
    }
}
