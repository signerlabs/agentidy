import SwiftUI

/// Shared layout for sheets: title, scrolling content and a row of buttons.
struct SheetFrame<Content: View, Actions: View>: View {
    let title: String
    var subtitle: String?
    var width: Double = 580
    @ViewBuilder let content: Content
    @ViewBuilder let actions: Actions

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            VStack(alignment: .leading, spacing: Metrics.small) {
                Text(title)
                    .font(.system(size: 25, weight: .bold))
                    .fixedSize(horizontal: false, vertical: true)
                if let subtitle {
                    Text(subtitle)
                        .foregroundStyle(.secondary)
                        .lineSpacing(2)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            .padding([.horizontal, .top], 28)
            .padding(.bottom, Metrics.medium + 2)

            ScrollView {
                VStack(alignment: .leading, spacing: Metrics.medium) {
                    content
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.horizontal, 28)
                .padding(.bottom, Metrics.large)
            }
            .scrollBounceBehavior(.basedOnSize)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxHeight: 480)

            HStack(spacing: Metrics.small) {
                actions
            }
            .buttonStyle(.pill(.quiet))
            .padding(.horizontal, 28)
            .padding(.bottom, Metrics.large)
            .padding(.top, Metrics.tiny)
        }
        .font(.content)
        .frame(width: width)
        .background(Color(.panel))
    }
}
