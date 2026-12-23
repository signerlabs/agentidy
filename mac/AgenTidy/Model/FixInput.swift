import Foundation

/// A key or password the user types in for a fix. Until then a mark holds its place in the changes.
nonisolated struct FixInput: Equatable, Sendable {
    /// What it is called in the settings, such as NOTION_TOKEN.
    let name: String

    /// Never appears in a real file. Stands inside quotes: single ones in a `.env` file, double ones in JSON and TOML.
    static let mark = "\u{E000}value\u{E000}"

    func fill(_ action: FileAction, with value: String) -> FileAction {
        let value = value.trimmingCharacters(in: .whitespacesAndNewlines)
        func filled(_ text: String, in url: URL) -> String {
            let isSettings = ["json", "toml"].contains(url.pathExtension)
            return text.replacing(Self.mark, with: isSettings ? value.replacing("\\", with: "\\\\").replacing("\"", with: "\\\"") : value.replacing("'", with: "'\\''"))
        }
        return switch action {
        case .edit(let url, let edits): .edit(url, edits.map { edit in LineEdit(edit, added: edit.added.map { filled($0, in: url) }) })
        case .create(let url, let text): .create(url, filled(text, in: url))
        default: action
        }
    }
}
