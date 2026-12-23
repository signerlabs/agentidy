import Foundation

/// The user's own API keys, in the Keychain of this Mac.
struct APIKeys {
    private static let saved = "providers with a key"
    private static let last = "last provider"

    /// Known without opening the Keychain, which may ask the user for a password.
    var providers: [APIProvider] {
        let names = UserDefaults.standard.stringArray(forKey: Self.saved) ?? []
        return APIProvider.allCases.filter { names.contains($0.rawValue) }
    }

    /// The one used most recently, as long as its key is still there.
    var current: APIProvider? {
        let last = UserDefaults.standard.string(forKey: Self.last).flatMap(APIProvider.init)
        return providers.first { $0 == last }
    }

    subscript(_ provider: APIProvider) -> String? { keychain(provider).read() }

    func save(_ key: String, for provider: APIProvider) {
        keychain(provider).save(key)
        note((providers + [provider]))
        use(provider)
    }

    func use(_ provider: APIProvider) { UserDefaults.standard.set(provider.rawValue, forKey: Self.last) }
    /// From now on the free check is the usual one again.
    func useNone() { UserDefaults.standard.removeObject(forKey: Self.last) }

    func remove(_ provider: APIProvider) {
        keychain(provider).delete()
        note(providers.filter { $0 != provider })
    }

    private func note(_ providers: [APIProvider]) { UserDefaults.standard.set(providers.map(\.rawValue), forKey: Self.saved) }
    private func keychain(_ provider: APIProvider) -> Keychain { Keychain(service: Keychain.apiKey, account: provider.rawValue) }
}
