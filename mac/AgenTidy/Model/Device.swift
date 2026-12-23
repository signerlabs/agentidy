import Foundation

struct Device: Identifiable, Equatable {
    let id: String
    let name: String
    let symbol: String
    let lastSynced: String
    var isCurrent = false
}
