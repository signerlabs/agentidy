import SwiftUI

struct SyncView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        if let email = store.accountEmail {
            VStack(spacing: 0) {
                PageHeader(title: "Sync", subtitle: "On for \(email)") {
                    Button("Sign Out", action: store.signOut)
                        .buttonStyle(.pill(.quiet))
                        .accessibilityIdentifier("sync.signOut")
                }
                ScrollView {
                    VStack(alignment: .leading, spacing: 34) {
                        section("Your computers") {
                            ForEach(store.devices) { deviceRow($0) }
                            if store.scenario == .newMac, !store.hasRestored { restoreRow }
                        }
                        section("What syncs") {
                            LazyVGrid(columns: [GridItem(.flexible(), spacing: 12), GridItem(.flexible())], spacing: 12) {
                                ForEach(AssetKind.allCases) { kindCard($0) }
                            }
                            Text("Your documents, videos and code never sync. Neither do passwords, keys or sign-ins. What you sync is stored on our servers, and it isn’t end-to-end encrypted.")
                                .lineSpacing(3)
                                .foregroundStyle(.secondary)
                                .frame(maxWidth: Metrics.readingWidth, alignment: .leading)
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
                title: "Take your setup to any computer",
                message: "Sign in and your rules, skills, servers and plugins follow you to your next Mac. Your documents, videos and code stay where they are."
            ) {
                Button("Sign In…") { store.sheet = .signIn }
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
            Text("Your setup from Studio Mac isn’t on this Mac yet.")
            Spacer(minLength: Metrics.medium)
            Button("Bring It Over…") { store.sheet = .newDevice }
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
