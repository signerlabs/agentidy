import SwiftUI

struct FixOptionRow: View {
    let option: FixOption
    let isChosen: Bool
    let isLocked: Bool
    let choose: () -> Void

    var body: some View {
        Button(action: choose) {
            HStack(spacing: 12) {
                Image(systemName: isChosen ? "largecircle.fill.circle" : "circle")
                    .font(.system(size: 19))
                    .foregroundStyle(isChosen ? AnyShapeStyle(.tint) : AnyShapeStyle(.secondary))
                Text(option.title)
                    .fontWeight(.medium)
                Spacer(minLength: 0)
            }
            .padding(Metrics.medium)
            .background(isChosen ? AnyShapeStyle(.tint.opacity(0.13)) : AnyShapeStyle(Color(.card)), in: .rect(cornerRadius: Metrics.corner))
            .contentShape(.rect)
        }
        .buttonStyle(.plain)
        .disabled(isLocked)
        .accessibilityAddTraits(isChosen ? .isSelected : [])
        .accessibilityIdentifier("finding.option.\(option.id)")
    }
}
