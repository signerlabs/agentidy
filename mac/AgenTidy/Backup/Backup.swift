import Foundation

/// A setup as it is kept in the cloud. One Mac makes it, another one reads it.
nonisolated struct Backup: Codable, Equatable, Sendable {
    /// Stands for the home folder in settings, which has another name on another Mac.
    static let homeMark = "{{home}}"
    /// The most the server takes, with some room for how files are written in JSON.
    static let largest = 10_000_000

    var version = 1
    /// The home folder it came from, for the paths that rules mention.
    let home: String
    var items: [BackupItem]

    var data: Data {
        get throws {
            let encoder = JSONEncoder()
            encoder.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
            return try encoder.encode(self)
        }
    }
}
