import Foundation

/// The newest guidance this Mac has: the one that came with the app, or one from the server.
struct GuidanceStore {
    private static let tag = "guidance tag"

    private let file = URL.applicationSupportDirectory.appending(path: "AgenTidy/guidance.json")

    var current: Guidance {
        let own = Bundle.main.url(forResource: "Guidance", withExtension: "json").flatMap { try? Data(contentsOf: $0) }.flatMap(Guidance.init)!
        guard let saved, saved.version > own.version else { return own }
        return saved
    }

    private var saved: Guidance? { (try? Data(contentsOf: file)).flatMap(Guidance.init) }

    /// Asks the server for something newer. Without an answer the old one is good enough.
    func refresh(from service: AgenTidyService) async {
        let tag = saved == nil ? nil : UserDefaults.standard.string(forKey: Self.tag)
        guard let new = try? await service.guidance(since: tag), Guidance(new.data) != nil else { return }
        try? FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        guard (try? new.data.write(to: file, options: .atomic)) != nil else { return }
        UserDefaults.standard.set(new.tag, forKey: Self.tag)
    }
}
