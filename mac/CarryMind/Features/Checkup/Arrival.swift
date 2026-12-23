import SwiftUI

/// Tiles rise into place one after another when the overview opens.
struct Arrival: ViewModifier {
    let hasArrived: Bool
    let order: Int

    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    func body(content: Content) -> some View {
        content
            .opacity(hasArrived ? 1 : 0)
            .offset(y: hasArrived || reduceMotion ? 0 : 22)
            .animation(.smooth(duration: 0.45).delay(Double(order) * 0.05), value: hasArrived)
    }
}
