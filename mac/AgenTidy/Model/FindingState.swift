import Foundation

enum FindingState: Equatable {
    case open
    case fixed(optionID: String)
    case skipped
}
