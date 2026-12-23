import Foundation

/// Remembers which problems the last scan saw, so new ones stand out.
nonisolated struct KnownFindings {
    private let key: String
    /// The ones only a notification has mentioned so far.
    private let toldKey: String

    init(home: HomeFolder) {
        key = "known \(home.url.path)"
        toldKey = "told \(home.url.path)"
    }

    private var known: Set<Finding.ID>? { UserDefaults.standard.stringArray(forKey: key).map(Set.init) }
    private var told: Set<Finding.ID> { Set(UserDefaults.standard.stringArray(forKey: toldKey) ?? []) }

    /// None after the very first scan, when everything would be new. `isOpen` is true when the user is looking.
    func new(in findings: [Finding], isOpen: Bool = false) -> Set<Finding.ID> {
        guard let known else { return [] }
        return Set(findings.map(\.id)).subtracting(isOpen ? known : known.union(told))
    }

    func save(_ findings: [Finding]) {
        UserDefaults.standard.set(findings.map(\.id).sorted(), forKey: key)
        UserDefaults.standard.removeObject(forKey: toldKey)
    }

    func add(_ findings: [Finding]) { UserDefaults.standard.set(told.union(findings.map(\.id)).sorted(), forKey: toldKey) }
}
