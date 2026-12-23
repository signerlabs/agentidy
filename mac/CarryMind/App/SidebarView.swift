import SwiftUI

struct SidebarView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            ForEach(MainSection.allCases) { section in
                SidebarRow(section: section, isSelected: store.section == section, count: section == .checkup ? store.openFindings.count : 0) {
                    open(section)
                }
            }

            Spacer(minLength: Metrics.large)

            Button {
                store.sheet = .aiSetup
            } label: {
                SidebarStatusRow(symbol: "sparkles", title: store.aiSource.title, detail: aiDetail)
            }
            .accessibilityIdentifier("sidebar.ai")
            Button {
                if store.isSignedIn { store.section = .sync } else { store.sheet = .signIn }
            } label: {
                SidebarStatusRow(
                    symbol: "person.crop.circle",
                    title: store.accountEmail ?? "Not signed in",
                    detail: store.isSignedIn ? "Sync is on" : "Kept on this Mac"
                )
            }
            .accessibilityIdentifier("sidebar.account")
        }
        .buttonStyle(.plain)
        .padding(.horizontal, 12)
        // Leaves room for the window buttons.
        .padding(.top, 58)
        .padding(.bottom, 14)
        .environment(\.colorScheme, .dark)
    }

    /// Clicking Checkup while reviewing goes back to the overview.
    private func open(_ section: MainSection) {
        if section == .checkup, store.section == .checkup { store.closeReview() }
        store.section = section
    }

    private var aiDetail: String {
        switch store.aiSource {
        case .none: "Choose how to turn it on"
        case .account: "Provided by CarryMind"
        case .apiKey: "Billed to your own key"
        }
    }
}
