import SwiftUI

/// The big title on the green screens, with a sentence or two under it.
struct IntroHeading: View {
    let title: String
    let subtitle: String

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(title)
                .font(.hero)
                .accessibilityAddTraits(.isHeader)
            Text(subtitle)
                .font(.reading)
                .lineSpacing(4)
                .foregroundStyle(.white.opacity(0.82))
                .frame(maxWidth: 440, alignment: .leading)
        }
        .fixedSize(horizontal: false, vertical: true)
    }
}
