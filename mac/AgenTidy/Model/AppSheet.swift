import Foundation

enum AppSheet: Identifiable, Equatable {
    case aiSetup
    case signIn
    case account
    case fixAll
    case catalogItem(CatalogItem)
    /// Shows what a first backup holds before anything is sent.
    case backUp
    case recoveryCode
    /// Nil for the newest backup.
    case restore(BackupStatus.Saved?)
    /// Another computer wants to be let in.
    case approve(BackupStatus.Request)

    var id: String {
        switch self {
        case .aiSetup: "aiSetup"
        case .signIn: "signIn"
        case .account: "account"
        case .fixAll: "fixAll"
        case .catalogItem(let item): "item.\(item.id)"
        case .backUp: "backUp"
        case .recoveryCode: "recoveryCode"
        case .restore(let backup): "restore.\(backup?.id ?? "newest")"
        case .approve(let request): "approve.\(request.id)"
        }
    }
}
