import SwiftUI

struct CatalogIcon: View {
    let item: CatalogItem
    var size: Double = 46

    var body: some View {
        Image(systemName: item.kind.symbol)
            .font(.system(size: size * 0.45, weight: .semibold))
            .foregroundStyle(.white)
            .frame(width: size, height: size)
            .background(color.gradient, in: .rect(cornerRadius: size * 0.26))
            .accessibilityHidden(true)
    }

    private var color: Color {
        switch item.category {
        case .writing: .orange
        case .design: .pink
        case .data: .teal
        case .code: .indigo
        case .everyday: .blue
        }
    }
}
