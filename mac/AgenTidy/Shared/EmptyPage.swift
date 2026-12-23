import SwiftUI

/// A page with nothing in it yet: picture, title, a sentence or two, one button.
struct EmptyPage<Actions: View>: View {
    let art: String
    let title: String
    let message: String
    @ViewBuilder let actions: Actions

    var body: some View {
        VStack(spacing: Metrics.medium) {
            Image(art)
                .resizable()
                .scaledToFit()
                .frame(height: 170)
                .shadow(color: .black.opacity(0.14), radius: 18, y: 14)
                .padding(.bottom, Metrics.small)
                .accessibilityHidden(true)
            Text(title)
                .font(.pageTitle)
            Text(message)
                .font(.reading)
                .lineSpacing(3)
                .foregroundStyle(.secondary)
                .frame(maxWidth: 520)
                .fixedSize(horizontal: false, vertical: true)
            actions
                .padding(.top, Metrics.small)
        }
        .multilineTextAlignment(.center)
        .padding(Metrics.page)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .overlay(alignment: .topTrailing) {
            DemoMenu()
                .padding(.horizontal, Metrics.page)
                .padding(.vertical, 28)
        }
    }
}
