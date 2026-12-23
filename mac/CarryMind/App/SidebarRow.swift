import SwiftUI

struct SidebarRow: View {
    let section: MainSection
    let isSelected: Bool
    let count: Int
    let action: () -> Void

    @State private var isHovered = false

    var body: some View {
        Button(action: action) {
            HStack(spacing: 11) {
                Image(systemName: section.symbol)
                    .font(.system(size: 16, weight: .medium))
                    .frame(width: 24)
                Text(section.title)
                    .font(.system(size: 15.5, weight: isSelected ? .semibold : .medium))
                Spacer(minLength: 0)
                if count > 0 {
                    Text(count, format: .number)
                        .font(.system(size: 13, weight: .semibold))
                        .monospacedDigit()
                        .contentTransition(.numericText())
                        .foregroundStyle(Color.deepGreen)
                        .padding(.horizontal, 8)
                        .frame(minWidth: 24, minHeight: 21)
                        .background(Color.mint, in: .capsule)
                        .accessibilityLabel("\(count) to look at")
                }
            }
            .foregroundStyle(.white.opacity(isSelected ? 1 : 0.78))
            .padding(.horizontal, 11)
            .frame(height: 42)
            .background(.white.opacity(isSelected ? 0.15 : isHovered ? 0.07 : 0), in: .rect(cornerRadius: 12))
            .contentShape(.rect(cornerRadius: 12))
        }
        .onHover { isHovered = $0 }
        .accessibilityAddTraits(isSelected ? .isSelected : [])
        .accessibilityIdentifier("sidebar.\(section.rawValue)")
    }
}
