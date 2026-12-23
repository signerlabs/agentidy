import SwiftUI

struct DiffLineRow: View {
    let line: DiffLine

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: Metrics.small) {
            Text(marker)
                .foregroundStyle(tint)
                .frame(width: 10)
                .accessibilityLabel(markerLabel)
            Text(line.text)
                .strikethrough(line.kind == .removed, color: .red.opacity(0.5))
                .foregroundStyle(line.kind == .context ? .secondary : .primary)
                .textSelection(.enabled)
            Spacer(minLength: 0)
        }
        .font(.code)
        .padding(.horizontal, Metrics.medium)
        .padding(.vertical, 5)
        .background(tint.opacity(line.kind == .context ? 0 : 0.13), in: .rect)
    }

    private var marker: String {
        switch line.kind {
        case .context: ""
        case .removed: "−"
        case .added: "+"
        }
    }

    private var markerLabel: String {
        switch line.kind {
        case .context: ""
        case .removed: "Removed"
        case .added: "Added"
        }
    }

    private var tint: Color {
        switch line.kind {
        case .context: .clear
        case .removed: .red
        case .added: .green
        }
    }
}
