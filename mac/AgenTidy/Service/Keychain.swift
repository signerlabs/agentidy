import Foundation
import Security

/// Keeps the sign-in for one server in the user's Keychain.
struct Keychain {
    let account: String
    private let service = "AgenTidy sign-in"

    private var query: [CFString: Any] {
        [kSecClass: kSecClassGenericPassword, kSecAttrService: service, kSecAttrAccount: account]
    }

    func read() -> String? {
        var item: CFTypeRef?
        let query = query.merging([kSecReturnData: true]) { $1 }
        guard SecItemCopyMatching(query as CFDictionary, &item) == errSecSuccess, let data = item as? Data else { return nil }
        return String(data: data, encoding: .utf8)
    }

    func save(_ value: String) {
        delete()
        SecItemAdd(query.merging([kSecValueData: Data(value.utf8)]) { $1 } as CFDictionary, nil)
    }

    func delete() {
        SecItemDelete(query as CFDictionary)
    }
}
