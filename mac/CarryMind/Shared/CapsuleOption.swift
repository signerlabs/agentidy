import Foundation

struct CapsuleOption<Value: Hashable>: Identifiable {
    let value: Value
    let title: String
    var count: Int?

    var id: Value { value }
}
