import SwiftUI

struct NewDeviceSheet: View {
    private enum Phase { case offer, working, done }

    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    @State private var phase = Phase.offer
    @State private var allowsCommands = true

    var body: some View {
        switch phase {
        case .offer:
            SheetFrame(
                title: "Restore your setup?",
                subtitle: "Last synced from Studio Mac, yesterday at 6:12 PM. It will work in \(agents) on this Mac."
            ) {
                HStack(spacing: 10) {
                    ForEach(AssetKind.allCases) { kind in
                        VStack(spacing: 3) {
                            KindIcon(kind: kind, size: 50)
                            Text(SampleSetup.experienced.count { $0.kind == kind }, format: .number)
                                .font(.sectionTitle)
                                .monospacedDigit()
                            Text(kind.pluralName)
                                .font(.detail)
                                .foregroundStyle(.secondary)
                        }
                        .frame(maxWidth: .infinity)
                        .padding(.vertical, 14)
                        .card()
                        .accessibilityElement(children: .combine)
                    }
                }
                VStack(alignment: .leading, spacing: Metrics.small) {
                    Toggle("Allow these to run on this Mac", isOn: $allowsCommands)
                        .bold()
                    VStack(alignment: .leading, spacing: Metrics.tiny) {
                        Text("npx -y @notionhq/notion-mcp-server")
                        Text("npx -y figma-developer-mcp --stdio")
                    }
                    .font(.code)
                    .foregroundStyle(allowsCommands ? .primary : .tertiary)
                    .padding(12)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .card(10)
                }
            } actions: {
                Spacer()
                Button("Not Now", role: .cancel) { dismiss() }
                    .keyboardShortcut(.cancelAction)
                Button("Restore", action: restore)
                    .buttonStyle(.pill(.primary))
                    .keyboardShortcut(.defaultAction)
                    .accessibilityIdentifier("newDevice.restore")
            }
        case .working:
            VStack(spacing: Metrics.medium) {
                ProgressView()
                Text("Restoring…")
                    .font(.sectionTitle)
                Text("Adding your setup to \(agents).")
                    .foregroundStyle(.secondary)
            }
            .font(.content)
            .frame(width: 580, height: 260)
            .background(Color(.panel))
        case .done:
            SheetFrame(title: "Setup restored", subtitle: "\(agents) will use it from your next conversation.") {
                Text("Still to do")
                    .font(.itemTitle)
                if allowsCommands {
                    Label("Sign in to Notion", systemImage: "person.badge.key")
                } else {
                    Label("Add Notion and Figma", systemImage: "powerplug")
                }
                Label("Copy the shop-site project to this Mac", systemImage: "folder.badge.questionmark")
            } actions: {
                Spacer()
                Button("Done", action: finish)
                    .buttonStyle(.pill(.primary))
                    .keyboardShortcut(.defaultAction)
                    .accessibilityIdentifier("newDevice.done")
            }
        }
    }

    private var agents: String { store.foundTools.map(\.name).formatted() }

    private func restore() {
        phase = .working
        Task {
            try? await Task.sleep(for: .seconds(1.8))
            store.restoreFromCloud(includingCommands: allowsCommands)
            phase = .done
        }
    }

    private func finish() {
        dismiss()
        store.section = .setup
        store.openResults()
    }
}
