import SwiftUI

struct DiffView: View {
    let change: FileChange

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Text(change.path)
                .font(.code)
                .foregroundStyle(.secondary)
                .textSelection(.enabled)
                .padding(.horizontal, Metrics.medium)
                .padding(.vertical, 11)
            Divider()
            VStack(alignment: .leading, spacing: 0) {
                ForEach(change.lines) { line in
                    DiffLineRow(line: line)
                }
            }
            .padding(.vertical, Metrics.small)
        }
        .card()
        .clipShape(.rect(cornerRadius: Metrics.corner))
    }
}
