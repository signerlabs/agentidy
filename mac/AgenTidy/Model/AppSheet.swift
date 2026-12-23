import Foundation

enum AppSheet: Identifiable, Equatable {
    case aiSetup
    case signIn
    case account
    case fixAll
    case catalogItem(CatalogItem)
    case newDevice

    var id: String {
        switch self {
        case .aiSetup: "aiSetup"
        case .signIn: "signIn"
        case .account: "account"
        case .fixAll: "fixAll"
        case .catalogItem(let item): "item.\(item.id)"
        case .newDevice: "newDevice"
        }
    }
}
