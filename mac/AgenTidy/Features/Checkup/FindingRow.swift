import SwiftUI

struct FindingRow: View {
    let finding: Finding
    let state: FindingState
    let isSelected: Bool
    /// It wasn't there at the last scan.
    var isNew = false
    let select: () -> Void

    @State private var isHovered = false

    var body: some View {
        Button(action: select) {
            HStack(alignment: .top, spacing: 12) {
                icon
                    .frame(width: 40, height: 40)
                VStack(alignment: .leading, spacing: 8) {
                    Text(finding.title)
                        .font(.system(size: 15.5, weight: .medium))
                        .lineSpacing(1)
                        .foregroundStyle(state == .open ? .primary : .secondary)
                        .multilineTextAlignment(.leading)
                        .fixedSize(horizontal: false, vertical: true)
                    WrapLayout(spacing: 6) {
                        ForEach(finding.tools) { ToolBadge(tool: $0, size: 22) }
                        if isNew, state == .open { Tag(title: "New", color: .coral) }
                        tag
                        if finding.needsAI, state == .open {
                            Tag(title: "AI", symbol: "sparkles", color: .violet)
                        }
                    }
                }
                .padding(.top, 2)
                Spacer(minLength: 0)
            }
            .padding(12)
            .background(background, in: .rect(cornerRadius: Metrics.corner))
            .contentShape(.rect(cornerRadius: Metrics.corner))
        }
        .buttonStyle(.plain)
        .transaction { $0.animation = nil }
        .onHover { isHovered = $0 }
        .accessibilityAddTraits(isSelected ? .isSelected : [])
        .accessibilityIdentifier("checkup.row.\(finding.id)")
    }

    @ViewBuilder
    private var icon: some View {
        switch state {
        case .open:
            KindIcon(kind: finding.kind)
        case .fixed:
            Image(systemName: "checkmark.circle.fill")
                .font(.system(size: 27))
                .foregroundStyle(.tint)
        case .skipped:
            Image(systemName: "minus.circle.fill")
                .font(.system(size: 27))
                .foregroundStyle(.tertiary)
        }
    }

    @ViewBuilder
    private var tag: some View {
        switch state {
        case .open:
            if finding.isHint {
                Tag(title: "Suggestion", color: .aqua)
            } else if finding.needsDecision {
                Tag(title: "Your call", color: .amber)
            } else {
                Tag(title: finding.kind.name)
            }
        case .fixed: Tag(title: "Fixed", color: .mint)
        case .skipped: Tag(title: "Skipped")
        }
    }

    private var background: AnyShapeStyle {
        if isSelected { return AnyShapeStyle(.tint.opacity(0.13)) }
        return AnyShapeStyle(.primary.opacity(isHovered ? 0.04 : 0))
    }
}
