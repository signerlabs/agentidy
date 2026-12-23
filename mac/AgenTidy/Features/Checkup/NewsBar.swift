import SwiftUI

/// One line about something the maker of an agent changed, until the user has seen it.
struct NewsBar: View {
    let item: Guidance.News
    let more: Int

    @Environment(AppStore.self) private var store

    var body: some View {
        HStack(spacing: 11) {
            if let tool = item.agents.first { ToolBadge(tool: tool, size: 26) }
            Text(item.title)
                .fontWeight(.medium)
                .layoutPriority(1)
            Text(item.summary)
                .foregroundStyle(.white.opacity(0.72))
                .truncationMode(.tail)
            Spacer(minLength: Metrics.small)
            Link("Read", destination: item.url)
                .fontWeight(.medium)
                .foregroundStyle(Color.mint)
                .fixedSize()
                .accessibilityIdentifier("news.read")
            Button(more > 0 ? "Next" : "Dismiss", systemImage: more > 0 ? "chevron.right" : "xmark") { store.dismiss(item) }
                .labelStyle(.iconOnly)
                .buttonStyle(.plain)
                .foregroundStyle(.white.opacity(0.7))
                .frame(width: 26, height: 26)
                .contentShape(.rect)
                .accessibilityIdentifier("news.dismiss")
        }
        .lineLimit(1)
        .padding(.leading, 12)
        .padding(.trailing, 10)
        .frame(height: 44)
        .background(.white.opacity(0.08), in: .rect(cornerRadius: Metrics.corner))
        .help(item.summary)
        .accessibilityElement(children: .contain)
    }
}
