import SwiftUI

/// Tabs in one rounded track.
struct CapsulePicker<Value: Hashable>: View {
    let options: [CapsuleOption<Value>]
    @Binding var selection: Value
    /// Prefix for accessibility identifiers.
    let name: String

    @Namespace private var highlight

    var body: some View {
        HStack(spacing: 2) {
            ForEach(Array(options.enumerated()), id: \.element.id) { index, option in
                let isSelected = option.value == selection
                Button {
                    withAnimation(.smooth(duration: 0.25)) { selection = option.value }
                } label: {
                    HStack(spacing: 6) {
                        Text(option.title)
                            .fontWeight(isSelected ? .semibold : .regular)
                        if let count = option.count {
                            Text(count, format: .number)
                                .monospacedDigit()
                                .foregroundStyle(.secondary)
                                .contentTransition(.numericText())
                        }
                    }
                    .font(.system(size: 14))
                    .lineLimit(1)
                    .fixedSize()
                    .padding(.horizontal, 13)
                    .frame(height: 30)
                    .background {
                        if isSelected {
                            Capsule()
                                .fill(Color(.raised))
                                .shadow(color: .black.opacity(0.12), radius: 3, y: 1)
                                .matchedGeometryEffect(id: "highlight", in: highlight)
                        }
                    }
                    .contentShape(.capsule)
                }
                .buttonStyle(.plain)
                .accessibilityAddTraits(isSelected ? .isSelected : [])
                .accessibilityIdentifier("\(name).tab.\(index)")
            }
        }
        .padding(3)
        .background(.primary.opacity(0.07), in: .capsule)
    }
}
