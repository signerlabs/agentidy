import Foundation

/// Which problems the review list shows.
enum CheckupTab: Hashable {
    case all
    case group(FindingGroup)
}
