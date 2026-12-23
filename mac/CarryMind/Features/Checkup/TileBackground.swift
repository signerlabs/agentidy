import SwiftUI

/// Tinted glass for tiles on the green window. The light comes from the corner with the picture.
struct TileBackground: View {
    let tint: Color
    let isHovered: Bool

    var body: some View {
        RoundedRectangle(cornerRadius: Metrics.tileCorner)
            .fill(.white.opacity(isHovered ? 0.12 : 0.08))
            .overlay {
                RadialGradient(colors: [tint.opacity(isHovered ? 0.52 : 0.40), tint.opacity(0)], center: .topTrailing, startRadius: 0, endRadius: 340)
                    .clipShape(.rect(cornerRadius: Metrics.tileCorner))
            }
            .overlay {
                RoundedRectangle(cornerRadius: Metrics.tileCorner)
                    .strokeBorder(.white.opacity(0.14), lineWidth: 1)
            }
    }
}
