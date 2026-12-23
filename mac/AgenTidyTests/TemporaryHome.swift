import Foundation

/// A home folder made for one test, so the real one is never touched.
final class TemporaryHome {
    let url = FileManager.default.temporaryDirectory.resolvingSymlinksInPath().appending(path: "agentidy-\(UUID().uuidString)")

    deinit { try? FileManager.default.removeItem(at: url) }

    subscript(path: String) -> URL { url.appending(path: path) }

    func write(_ text: String, to path: String) throws {
        let url = self[path]
        try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try Data(text.utf8).write(to: url)
    }

    func link(_ path: String, to target: String) throws {
        let url = self[path]
        try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try FileManager.default.createSymbolicLink(at: url, withDestinationURL: self[target])
    }

    func text(_ path: String) -> String? { try? String(contentsOf: self[path], encoding: .utf8) }

    func children(_ path: String) -> [String] { ((try? FileManager.default.contentsOfDirectory(atPath: self[path].path)) ?? []).sorted() }

    /// Every file and link except AgenTidy's own, to compare before and after.
    func contents() throws -> [String: String] {
        var contents: [String: String] = [:]
        for path in try FileManager.default.subpathsOfDirectory(atPath: url.path) where !path.hasPrefix("Library") {
            if let target = try? FileManager.default.destinationOfSymbolicLink(atPath: self[path].path) {
                contents[path] = "-> " + target
            } else if let data = try? Data(contentsOf: self[path]) {
                contents[path] = data.base64EncodedString()
            }
        }
        return contents
    }

    /// Notes these folders the way the agents do when they are used in one.
    func useProjects(claude: [String], codex: [String]) throws {
        let settings = ["projects": Dictionary(uniqueKeysWithValues: claude.map { (url.path + "/" + $0, [String: String]()) })]
        try write(String(decoding: JSONSerialization.data(withJSONObject: settings), as: UTF8.self), to: ".claude.json")
        try write(codex.map { "[projects.\"\(url.path)/\($0)\"]\ntrust_level = \"trusted\"\n" }.joined(separator: "\n"), to: ".codex/config.toml")
    }
}
