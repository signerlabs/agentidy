import SwiftUI

struct SyncView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        if let email = store.accountEmail {
            VStack(spacing: 0) {
                PageHeader(title: "Sync", subtitle: "Signed in as \(email). Sign in on another computer to use the same setup.") {
                    Button("Sign Out", action: store.signOut)
                        .buttonStyle(.pill(.quiet))
                        .accessibilityIdentifier("sync.signOut")
                }
                ScrollView {
                    VStack(alignment: .leading, spacing: 34) {
                        section("Computers") {
                            ForEach(store.devices) { deviceRow($0) }
                            if store.hasSetupInCloud { restoreRow }
                        }
                        section("What syncs") {
                            LazyVGrid(columns: [GridItem(.flexible(), spacing: 12), GridItem(.flexible())], spacing: 12) {
                                ForEach(AssetKind.allCases) { kindCard($0) }
                            }
                            Text("Documents, keys and passwords never sync. Not end-to-end encrypted.")
                                .foregroundStyle(.secondary)
                                .padding(.top, Metrics.tiny)
                        }
                    }
                    .padding(.horizontal, Metrics.page)
                    .padding(.top, Metrics.small)
                    .padding(.bottom, Metrics.page)
                }
            }
        } else {
            EmptyPage(
                art: "Art/cloud",
                title: "Your setup on every computer",
                message: "Sign in and your rules, skills, MCP servers and plugins follow you. Your documents stay where they are."
            ) {
                Button("Sign In") { store.sheet = .signIn }
                    .buttonStyle(.pill(.primary, isLarge: true))
                    .accessibilityIdentifier("sync.signIn")
            }
        }
    }

    private func section(_ title: String, @ViewBuilder content: () -> some View) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(title)
                .font(.sectionTitle)
                .accessibilityAddTraits(.isHeader)
            content()
        }
    }

    private func deviceRow(_ device: Device) -> some View {
        HStack(spacing: Metrics.medium) {
            Image(systemName: device.symbol)
                .font(.system(size: 24))
                .foregroundStyle(.tint)
                .frame(width: 40)
            Text(device.name)
                .font(.itemTitle)
            Spacer(minLength: Metrics.medium)
            Text(device.lastSynced)
                .foregroundStyle(.secondary)
        }
        .padding(.horizontal, 18)
        .frame(height: 68)
        .card()
    }

    private var restoreRow: some View {
        HStack(spacing: Metrics.medium) {
            Text("Setup from Studio Mac")
                .font(.itemTitle)
            Spacer(minLength: Metrics.medium)
            Button("Restore…") { store.sheet = .newDevice }
                .buttonStyle(.pill(.primary))
                .accessibilityIdentifier("sync.restore")
        }
        .padding(.horizontal, 18)
        .frame(height: 68)
        .background(.tint.opacity(0.13), in: .rect(cornerRadius: Metrics.corner))
    }

    private func kindCard(_ kind: AssetKind) -> some View {
        @Bindable var store = store
        return Toggle(isOn: $store.syncedKinds[contains: kind]) {
            HStack(spacing: 14) {
                KindIcon(kind: kind, size: 46)
                Text(kind.pluralName)
                    .font(.itemTitle)
                Spacer(minLength: 0)
            }
        }
        .toggleStyle(.switch)
        .tint(.accentColor)
        .padding(.horizontal, 18)
        .frame(height: 76)
        .card()
        .accessibilityIdentifier("sync.kind.\(kind.rawValue)")
    }
}
