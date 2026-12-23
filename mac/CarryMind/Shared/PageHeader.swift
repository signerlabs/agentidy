import SwiftUI

struct PageHeader<Accessory: View>: View {
    let title: String
    let subtitle: String
    @ViewBuilder let accessory: Accessory

    var body: some View {
        HStack(alignment: .top, spacing: Metrics.small) {
            VStack(alignment: .leading, spacing: Metrics.tiny) {
                Text(title)
                    .font(.pageTitle)
                    .accessibilityAddTraits(.isHeader)
                Text(subtitle)
                    .foregroundStyle(.secondary)
            }
            Spacer(minLength: Metrics.medium)
            accessory
            DemoMenu()
        }
        .padding(.horizontal, Metrics.page)
        .padding(.top, 28)
        .padding(.bottom, Metrics.medium)
    }
}
