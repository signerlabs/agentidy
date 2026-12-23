import SwiftUI

/// Shown when the scan found tools but nothing set up in them.
struct ScanSummaryPanel: View {
    @Environment(AppStore.self) private var store

    private var isNewMac: Bool { store.scenario == .newMac }

    var body: some View {
        VStack(alignment: .leading, spacing: Metrics.large) {
            Text(isNewMac ? "This Mac hasn’t been set up" : "Your AI tools don’t know you yet")
                .font(.hero)
                .fixedSize(horizontal: false, vertical: true)
            Text(message)
                .font(.system(size: 19))
                .lineSpacing(4)
                .foregroundStyle(.white.opacity(0.82))
                .fixedSize(horizontal: false, vertical: true)
            HStack(spacing: Metrics.small) {
                ForEach(store.foundTools) { tool in
                    HStack(spacing: Metrics.small) {
                        ToolBadge(tool: tool, size: 26)
                        Text(tool.name)
                            .fontWeight(.medium)
                    }
                    .padding(.leading, 7)
                    .padding(.trailing, 14)
                    .frame(height: 40)
                    .background(.white.opacity(0.1), in: .capsule)
                }
            }
            HStack(spacing: Metrics.medium) {
                Button(primaryTitle, action: primaryAction)
                    .buttonStyle(.pill(.light, isLarge: true))
                    .keyboardShortcut(.defaultAction)
                    .accessibilityIdentifier("summary.primary")
                Button(isNewMac ? "Start fresh instead" : "Skip for now", action: secondaryAction)
                    .buttonStyle(.plain)
                    .foregroundStyle(.white.opacity(0.9))
                    .accessibilityIdentifier("summary.secondary")
            }
            .padding(.top, Metrics.tiny)
        }
    }

    private var message: String {
        isNewMac
            ? "If you already use CarryMind on another computer, sign in and bring your setup over."
            : "They work, but nobody has told them who you are or how you like things done. Four short questions will fix that."
    }

    private var primaryTitle: String {
        guard isNewMac else { return "Answer Four Questions" }
        return store.isSignedIn ? "Bring It Over" : "Sign In"
    }

    private func primaryAction() {
        if isNewMac {
            store.sheet = store.isSignedIn ? .newDevice : .signIn
        } else {
            openFirstSetup()
        }
    }

    private func secondaryAction() {
        if isNewMac { openFirstSetup() } else { store.openResults() }
    }

    private func openFirstSetup() {
        withAnimation(.smooth) { store.stage = .firstSetup }
    }
}
