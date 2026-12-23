import SwiftUI

struct PillLabel<Label: View>: View {
    let kind: PillButtonStyle.Kind
    let isLarge: Bool
    let isPressed: Bool
    let isDestructive: Bool
    @ViewBuilder let label: Label

    @Environment(\.isEnabled) private var isEnabled
    @State private var isHovered = false

    var body: some View {
        label
            .font(.system(size: isLarge ? 17 : 14.5, weight: .semibold))
            .lineLimit(1)
            .foregroundStyle(foreground)
            .padding(.horizontal, isLarge ? 26 : 16)
            .frame(height: isLarge ? 50 : 36)
            .background(background, in: .capsule)
            .brightness(isHovered && kind == .primary ? 0.05 : 0)
            .opacity(isEnabled ? (isPressed ? 0.75 : 1) : 0.4)
            .contentShape(.capsule)
            .onHover { isHovered = $0 }
            .animation(.easeOut(duration: 0.12), value: isHovered)
    }

    private var foreground: Color {
        switch kind {
        case .primary: .white
        case .quiet: isDestructive ? .red : .primary
        case .light: .deepGreen
        }
    }

    private var background: AnyShapeStyle {
        switch kind {
        case .primary: AnyShapeStyle(.tint)
        case .quiet: AnyShapeStyle(.primary.opacity(isHovered ? 0.13 : 0.07))
        case .light: AnyShapeStyle(.white.opacity(isHovered ? 1 : 0.94))
        }
    }
}
