import Foundation

/// What has been seen of the files, so that nothing is looked up twice. Telling what the agents read
/// takes thousands of looks at the same few folders, and it is told again for every fix there could be.
///
/// Shared between threads. It is never told of a change: `forgetting` makes a new one instead, so that
/// whoever still works with the old one goes on seeing the files as they were.
nonisolated final class SeenFiles: @unchecked Sendable {
    nonisolated enum Kind: Sendable {
        case nothing, file, folder
    }

    private let lock = NSLock()
    /// Where each link says it leads. Nil for what isn't a link.
    private var links: [String: String?] = [:]
    private var kinds: [String: Kind] = [:]
    private var names: [String: [String]] = [:]
    private var texts: [String: String?] = [:]
    private var objects: [String: [String: Any]?] = [:]
    private var settings: [String: TOMLText?] = [:]
    /// How the system spells each path.
    private var spellings: [String: String] = [:]
    /// Where each path leads with every link followed.
    private var ends: [String: String?] = [:]

    func link(at path: String, _ look: () -> String?) -> String? { value(\.links, path, look) }
    func kind(at path: String, _ look: () -> Kind) -> Kind { value(\.kinds, path, look) }
    func names(in path: String, _ look: () -> [String]) -> [String] { value(\.names, path, look) }
    func text(at path: String, _ look: () -> String?) -> String? { value(\.texts, path, look) }
    func object(at path: String, _ look: () -> [String: Any]?) -> [String: Any]? { value(\.objects, path, look) }
    func settings(at path: String, _ look: () -> TOMLText?) -> TOMLText? { value(\.settings, path, look) }
    func spelling(of path: String, _ look: () -> String) -> String { value(\.spellings, path, look) }
    func end(of path: String, _ look: () -> String?) -> String? { value(\.ends, path, look) }

    /// Two threads may look at the same time. Both see the same, so it doesn't matter whose answer is kept.
    private func value<Value>(_ list: ReferenceWritableKeyPath<SeenFiles, [String: Value]>, _ path: String, _ look: () -> Value) -> Value {
        if let known = lock.withLock({ self[keyPath: list][path] }) { return known }
        let value = look()
        lock.withLock { self[keyPath: list][path] = value }
        return value
    }

    /// The same without what was seen at these paths, below them and above them.
    func forgetting(_ paths: [String]) -> SeenFiles {
        func isKept(_ known: String) -> Bool {
            !paths.contains { $0 == known || known.hasPrefix($0 + "/") || $0.hasPrefix(known == "/" ? known : known + "/") }
        }
        let rest = SeenFiles()
        lock.withLock {
            rest.links = links.filter { isKept($0.key) }
            rest.kinds = kinds.filter { isKept($0.key) }
            rest.names = names.filter { isKept($0.key) }
            rest.texts = texts.filter { isKept($0.key) }
            rest.objects = objects.filter { isKept($0.key) }
            rest.settings = settings.filter { isKept($0.key) }
            rest.spellings = spellings.filter { isKept($0.key) }
            // Where a path leads can depend on a link anywhere, so all of that is worked out again.
        }
        return rest
    }
}
