import Foundation

extension Set {
    /// Lets a Toggle bind to whether the set contains a value.
    subscript(contains element: Element) -> Bool {
        get { contains(element) }
        set {
            if newValue { insert(element) } else { remove(element) }
        }
    }
}
