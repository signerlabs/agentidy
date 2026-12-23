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

    /// Once signed in, the email says enough.
    private var accountDetail: String? {
        if store.isSignedIn { return nil }
        return store.isDemo ? "Sync off" : "For the free AI check"
    }

    /// Clicking Checkup while reviewing goes back to the overview.
    private func open(_ section: MainSection) {
        if section == .checkup, store.section == .checkup { store.closeReview() }
        store.section = section
    }
}
