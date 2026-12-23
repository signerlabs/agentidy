import SwiftUI

/// A recommendation on a deep green card. The reason comes first, since that is why it is here.
struct PickCard: View {
    let item: CatalogItem

    @Environment(AppStore.self) private var store
    @State private var isHovered = false

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Button {
                store.sheet = .catalogItem(item)
            } label: {
                VStack(alignment: .leading, spacing: 0) {
                    CatalogIcon(item: item, size: 52)
                        .padding(.bottom, 14)
                    if let reason = item.reason {
                        Text(reason)
                            .font(.system(size: 14, weight: .medium))
                            .foregroundStyle(Color.mint)
                            .padding(.bottom, 6)
                    }
                    Text(item.name)
                        .font(.system(size: 20, weight: .bold))
                        .padding(.bottom, 4)
                    Text(item.summary)
                        .lineSpacing(2)
                        .foregroundStyle(.white.opacity(0.84))
                    Spacer(minLength: 0)
                }
                .multilineTextAlignment(.leading)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
                .contentShape(.rect)
            }
            .buttonStyle(.plain)
            .accessibilityIdentifier("discover.open.\(item.id)")

            HStack(spacing: 6) {
                ForEach(item.tools) { ToolBadge(tool: $0, size: 22) }
                Spacer(minLength: Metrics.small)
                InstallButton(item: item, kind: .light)
            }
            .frame(height: 36)
            .padding(.top, 18)
        }
        .padding(20)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .foregroundStyle(.white)
        .background {
            LinearGradient(
                colors: [Color(red: 0.05, green: 0.45, blue: 0.36), Color(red: 0.02, green: 0.25, blue: 0.21)],
                startPoint: .topTrailing, endPoint: .bottomLeading
            )
            .brightness(isHovered ? 0.03 : 0)
        }
        .clipShape(.rect(cornerRadius: Metrics.tileCorner))
        .environment(\.colorScheme, .dark)
        .onHover { isHovered = $0 }
    }
}
