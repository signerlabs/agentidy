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
                title: "This is a new Mac. Bring your setup over?",
                subtitle: "Your last sync was from Studio Mac, yesterday at 6:12 PM."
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
                    Toggle("Include the ones that run programs on this Mac", isOn: $allowsCommands)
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
                Text("Documents, videos and code aren’t included.")
                    .foregroundStyle(.secondary)
            } actions: {
                Spacer()
                Button("Not Now", role: .cancel) { dismiss() }
                    .keyboardShortcut(.cancelAction)
                Button("Bring It Over", action: restore)
                    .buttonStyle(.pill(.primary))
                    .keyboardShortcut(.defaultAction)
                    .accessibilityIdentifier("newDevice.restore")
            }
        case .working:
            VStack(spacing: Metrics.medium) {
                ProgressView()
                Text("Setting up Claude Code and Codex…")
            }
            .font(.content)
            .frame(width: 580, height: 260)
            .background(Color(.panel))
        case .done:
            SheetFrame(title: "Your setup is here", subtitle: "Claude Code and Codex will use it from the next conversation.") {
                Label("Rules and skills are in place", systemImage: "checkmark.circle.fill")
                Text("Two things need you")
                    .font(.itemTitle)
                    .padding(.top, Metrics.tiny)
                if allowsCommands {
                    Label("Sign in to Notion again. Sign-ins don’t travel between computers.", systemImage: "person.badge.key")
                } else {
                    Label("Notion and Figma were left out, as you asked. You can add them later.", systemImage: "powerplug")
                }
                Label("The shop-site project isn’t on this Mac. Its rules will wait until you add it.", systemImage: "folder.badge.questionmark")
            } actions: {
                Spacer()
                Button("Done", action: finish)
                    .buttonStyle(.pill(.primary))
                    .keyboardShortcut(.defaultAction)
                    .accessibilityIdentifier("newDevice.done")
            }
        }
    }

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
