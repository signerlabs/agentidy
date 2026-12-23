import SwiftUI

/// The 3D key for one kind of configuration.
struct KindIcon: View {
    let kind: AssetKind
    var size: Double = 40

    var body: some View {
        Image("Art/kind-\(kind.rawValue)")
            .resizable()
            .interpolation(.high)
            .scaledToFit()
            .frame(width: size, height: size)
            .accessibilityHidden(true)
    }
}
