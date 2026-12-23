import Foundation

enum CatalogCategory: String, CaseIterable, Identifiable {
    case writing = "Writing"
    case design = "Design"
    case data = "Data"
    case code = "Code"
    case everyday = "Everyday"

    var id: Self { self }
}
