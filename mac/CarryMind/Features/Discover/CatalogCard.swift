import SwiftUI

struct CatalogCard: View {
    let item: CatalogItem

    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Button {
                store.sheet = .catalogItem(item)
            } label: {
                VStack(alignment: .leading, spacing: 12) {
                    HStack(spacing: 13) {
                        CatalogIcon(item: item)
                        VStack(alignment: .leading, spacing: 2) {
                            Text(item.name)
                                .font(.itemTitle)
                            Text("\(item.kind.name) by \(item.publisher)")
                                .font(.detail)
                                .foregroundStyle(.secondary)
                        }
                        .lineLimit(1)
                    }
                    Text(item.summary)
                        .lineSpacing(2)
                        .fixedSize(horizontal: false, vertical: true)
                    if let reason = item.reason {
                        note(reason, symbol: "sparkles")
                            .foregroundStyle(.tint)
                    } else if let similar = item.similarTo {
                        note("Similar to \(similar), which you already have", symbol: "equal.circle")
                            .foregroundStyle(.secondary)
                    }
                }
                .multilineTextAlignment(.leading)
                .frame(maxWidth: .infinity, alignment: .leading)
                .contentShape(.rect)
            }
            .buttonStyle(.plain)
            .accessibilityIdentifier("discover.open.\(item.id)")

            Spacer(minLength: 0)

            HStack(spacing: 6) {
                ForEach(item.tools) { ToolBadge(tool: $0, size: 22) }
                Spacer()
                InstallButton(item: item, kind: .quiet)
            }
            .frame(height: 36)
        }
        .padding(18)
        .frame(minHeight: 204, alignment: .top)
        .card(18)
    }

    private func note(_ text: String, symbol: String) -> some View {
        Label(text, systemImage: symbol)
            .font(.detail)
            .fixedSize(horizontal: false, vertical: true)
    }
}
