import SwiftUI

/// The round-ended button used everywhere in the app.
struct PillButtonStyle: ButtonStyle {
    enum Kind {
        /// The main action on a light page.
        case primary
        /// Everything else. Follows the text color, so it works on light and green.
        case quiet
        /// The main action on the green window.
        case light
    }

    let kind: Kind
    var isLarge = false

    func makeBody(configuration: Configuration) -> some View {
        PillLabel(kind: kind, isLarge: isLarge, isPressed: configuration.isPressed, isDestructive: configuration.role == .destructive) {
            configuration.label
        }
    }
}

extension ButtonStyle where Self == PillButtonStyle {
    static func pill(_ kind: PillButtonStyle.Kind, isLarge: Bool = false) -> Self {
        PillButtonStyle(kind: kind, isLarge: isLarge)
    }
}
