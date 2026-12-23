import SwiftUI

struct EvidenceRow: View {
    let evidence: Evidence

    var body: some View {
        HStack(alignment: .top, spacing: 13) {
            if let tool = evidence.tool {
                ToolBadge(tool: tool, size: 26)
            } else {
                Image(systemName: "text.page")
                    .font(.system(size: 17))
                    .foregroundStyle(.secondary)
                    .frame(width: 26, height: 26)
            }
            VStack(alignment: .leading, spacing: 6) {
                Text(evidence.quote)
                    .lineSpacing(3)
                    .textSelection(.enabled)
                    .fixedSize(horizontal: false, vertical: true)
                Text(evidence.location)
                    .font(.code)
                    .foregroundStyle(.secondary)
                    .textSelection(.enabled)
            }
            .padding(.top, 3)
            Spacer(minLength: 0)
        }
        .padding(Metrics.medium)
        .card()
    }
}
