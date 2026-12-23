import SwiftUI

extension AnyTransition {
    /// The old screen leaves before the new one arrives, so their text never overlaps.
    static var swap: AnyTransition {
        .asymmetric(
            insertion: .opacity.animation(.easeOut(duration: 0.28).delay(0.14)),
            removal: .opacity.animation(.easeOut(duration: 0.14))
        )
    }
}
