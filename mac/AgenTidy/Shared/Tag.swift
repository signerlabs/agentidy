import SwiftUI

/// A small colored label.
struct Tag: View {
    let title: String
    var symbol: String?
    var color = Color.secondary

    var body: some View {
        HStack(spacing: 4) {
            if let symbol { Image(systemName: symbol) }
            Text(title)
        }
        .font(.system(size: 12.5, weight: .medium))
        .foregroundStyle(.primary.opacity(0.8))
        .padding(.horizontal, 9)
        .frame(height: 22)
        .background(color.opacity(0.2), in: .capsule)
    }
}
