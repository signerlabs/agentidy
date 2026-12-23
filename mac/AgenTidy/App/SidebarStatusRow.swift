import SwiftUI

struct SidebarStatusRow: View {
    let symbol: String
    let title: String
    let detail: String?

    @State private var isHovered = false

    var body: some View {
        HStack(spacing: 11) {
            Image(systemName: symbol)
                .font(.system(size: 16, weight: .medium))
                .foregroundStyle(Color.mint)
                .frame(width: 24)
            VStack(alignment: .leading, spacing: 1) {
                Text(title)
                    .font(.system(size: 14, weight: .medium))
                if let detail {
                    Text(detail)
                        .font(.system(size: 12))
                        .foregroundStyle(.white.opacity(0.65))
                }
            }
            .lineLimit(1)
            Spacer(minLength: 0)
        }
        .foregroundStyle(.white)
        .padding(.horizontal, 11)
        .frame(height: 48)
        .background(.white.opacity(isHovered ? 0.07 : 0), in: .rect(cornerRadius: 12))
        .contentShape(.rect(cornerRadius: 12))
        .onHover { isHovered = $0 }
    }
}
