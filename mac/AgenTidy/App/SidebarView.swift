import SwiftUI

struct SidebarView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            ForEach(store.visibleSections) { section in
                SidebarRow(section: section, isSelected: store.section == section, count: section == .checkup ? store.openFindings.count : 0) {
                    open(section)
                }
            }

            Spacer(minLength: Metrics.large)

            Button {
                store.sheet = .aiSetup
            } label: {
                SidebarStatusRow(symbol: "sparkles", title: "AI check", detail: store.aiSource.title)
            }
            .accessibilityIdentifier("sidebar.ai")
            Button {
                if !store.isSignedIn { store.sheet = .signIn } else if store.isDemo { store.section = .sync } else { store.sheet = .account }
            } label: {
                SidebarStatusRow(
                    symbol: "person.crop.circle",
                    title: store.accountEmail ?? "Sign In",
                    detail: accountDetail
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

    private var accountDetail: String {
        if store.isDemo { return store.isSignedIn ? "Sync on" : "Sync off" }
        return store.isSignedIn ? "Signed in" : "For the free AI check"
    }

    /// Clicking Checkup while reviewing goes back to the overview.
    private func open(_ section: MainSection) {
        if section == .checkup, store.section == .checkup { store.closeReview() }
        store.section = section
    }
}
