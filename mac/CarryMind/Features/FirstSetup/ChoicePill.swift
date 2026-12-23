import SwiftUI

/// An answer on the green window. Works for one choice or several.
struct ChoicePill: View {
    let title: String
    let isOn: Bool
    let action: () -> Void

    @State private var isHovered = false

    var body: some View {
        Button(action: action) {
            HStack(spacing: 7) {
                if isOn {
                    Image(systemName: "checkmark")
                        .font(.system(size: 13, weight: .bold))
                }
                Text(title)
            }
            .font(.system(size: 16, weight: .medium))
            .foregroundStyle(isOn ? Color.deepGreen : .white)
            .padding(.horizontal, 17)
            .frame(height: 42)
            .background(isOn ? Color.mint : .white.opacity(isHovered ? 0.19 : 0.11), in: .capsule)
            .contentShape(.capsule)
        }
        .buttonStyle(.plain)
        .onHover { isHovered = $0 }
        .accessibilityAddTraits(isOn ? .isSelected : [])
    }
}
