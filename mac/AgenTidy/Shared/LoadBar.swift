import SwiftUI

/// A bar as long as a share of the width it is given.
nonisolated struct LoadBar: Shape {
    var share: Double

    var animatableData: Double {
        get { share }
        set { share = newValue }
    }

    func path(in rect: CGRect) -> Path {
        guard share > 0 else { return Path() }
        // Never shorter than a dot, so a small number still shows.
        let width = max(rect.height, rect.width * min(share, 1))
        return Path(roundedRect: CGRect(x: rect.minX, y: rect.minY, width: width, height: rect.height), cornerRadius: rect.height / 2)
    }
}
