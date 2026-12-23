import Foundation

/// Something that can be installed from Discover.
struct CatalogItem: Identifiable, Equatable {
    let id: String
    let name: String
    let kind: AssetKind
    let category: CatalogCategory
    let publisher: String
    let summary: String
    /// Why it was picked for this user. Nil when it is only listed.
    var reason: String?
    let tools: [AITool]
    /// Commands that run on the user's computer. Empty for plain-text skills.
    var runs: [String] = []
    var access: [String] = []
    let version: String
    let license: String
    var isNew = false
    /// Name of an installed item that already does this job.
    var similarTo: String?
}
