import Foundation

/// A UTF-8 file as it is on disk.
nonisolated struct TextFile {
    private static let mark = Data([0xEF, 0xBB, 0xBF])

    let data: Data
    let text: String

    init?(_ url: URL) {
        guard let data = try? Data(contentsOf: url) else { return nil }
        let content = data.starts(with: Self.mark) ? data.dropFirst(Self.mark.count) : data[...]
        guard let text = String(validating: content, as: UTF8.self) else { return nil }
        self.data = data
        self.text = text
    }

    /// Puts back the byte order mark some Windows editors leave at the start.
    func data(with text: String) -> Data {
        (data.starts(with: Self.mark) ? Self.mark : Data()) + Data(text.utf8)
    }
}
