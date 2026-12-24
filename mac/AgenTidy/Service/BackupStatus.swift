import Foundation

/// What the server has for this account, and what this Mac may do with it.
struct BackupStatus: Decodable, Equatable {
    enum Standing: String, Decodable { case approved, waiting, unknown }

    struct Saved: Decodable, Identifiable, Equatable {
        let id: String
        let createdAt: Double
        let device: String
        let isThisDevice: Bool
        let counts: [String: Int]

        var date: Date { Date(timeIntervalSince1970: createdAt) }

        /// Such as "3 rules, 12 skills and 1 plugin".
        var contents: String {
            let parts: [String] = AssetKind.allCases.compactMap { kind in
                guard let count = counts[kind.rawValue], count > 0 else { return nil }
                let name = switch kind {
                case .rules: count == 1 ? "rule" : "rules"
                case .mcp: count == 1 ? "MCP server" : "MCP servers"
                case .skill, .plugin: (count == 1 ? kind.name : kind.pluralName).lowercased()
                }
                return "\(count) \(name)"
            }
            return parts.formatted()
        }
    }

    struct Computer: Decodable, Identifiable, Equatable {
        let id: String
        let name: String
        let isCurrent: Bool
        let lastBackupAt: Double?
    }

    struct Request: Decodable, Identifiable, Equatable {
        let id: String
        let name: String
        let askedAt: Double
    }

    let device: Standing
    /// True when another computer has to agree before this one gets anything.
    let needsApproval: Bool
    /// Newest first.
    let backups: [Saved]
    let devices: [Computer]
    let waiting: [Request]

    var latest: Saved? { backups.first }
}
