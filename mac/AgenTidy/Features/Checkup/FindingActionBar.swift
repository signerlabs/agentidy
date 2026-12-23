import SwiftUI

/// Floats over the bottom of the detail page.
struct FindingActionBar: View {
    let finding: Finding
    let option: FixOption?

    @Environment(AppStore.self) private var store

    var body: some View {
        HStack(spacing: Metrics.small) {
            switch store.state(of: finding) {
            case .open:
                if store.isDemo {
                    Label("Undo anytime", systemImage: "arrow.uturn.backward")
                        .foregroundStyle(.secondary)
                } else {
                    Label("AgenTidy can’t change files yet", systemImage: "lock")
                        .foregroundStyle(.secondary)
                }
                Spacer(minLength: Metrics.small)
                Button("Skip") { store.skip(finding) }
                    .accessibilityIdentifier("finding.skip")
                if store.isDemo {
                    Button("Fix", action: fix)
                        .buttonStyle(.pill(.primary))
                        .keyboardShortcut(.defaultAction)
                        .disabled(option == nil)
                        .accessibilityIdentifier("finding.fix")
                } else {
                    Button("Open File", action: openFile)
                        .buttonStyle(.pill(.primary))
                        .keyboardShortcut(.defaultAction)
                        .accessibilityIdentifier("finding.openFile")
                }
            case .fixed:
                Label("Fixed", systemImage: "checkmark.circle.fill")
                    .fontWeight(.semibold)
                    .foregroundStyle(.tint)
                Spacer()
                closedButtons(reopenTitle: "Undo")
            case .skipped:
                Label("Skipped", systemImage: "minus.circle.fill")
                    .foregroundStyle(.secondary)
                Spacer()
                closedButtons(reopenTitle: "Reopen")
            }
        }
        .lineLimit(1)
        .buttonStyle(.pill(.quiet))
        .transaction { $0.animation = nil }
        .padding(.leading, 20)
        .padding(.trailing, 9)
        .frame(height: 56)
        .background {
            Capsule()
                .fill(Color(.raised))
                .shadow(color: .black.opacity(0.16), radius: 16, y: 5)
        }
        .overlay {
            // The outline would take clicks along the bar's exact middle, away from the buttons.
            Capsule()
                .strokeBorder(.primary.opacity(0.08), lineWidth: 1)
                .allowsHitTesting(false)
        }
        .frame(maxWidth: Metrics.readingWidth)
        .padding(.horizontal, 24)
        .padding(.bottom, 18)
        .padding(.top, 10)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background {
            LinearGradient(colors: [Color(.panel).opacity(0), Color(.panel)], startPoint: .top, endPoint: .center)
        }
    }

    @ViewBuilder
    private func closedButtons(reopenTitle: String) -> some View {
        Button(reopenTitle) { store.reopen(finding) }
            .accessibilityIdentifier("finding.undo")
        Button(store.openFindings.isEmpty ? "Done" : "Next", action: store.selectNextOpenFinding)
            .buttonStyle(.pill(.primary))
            .keyboardShortcut(.defaultAction)
            .accessibilityIdentifier("finding.next")
    }

    /// The file the chosen fix changes, for the user to edit.
    private func openFile() {
        let path = (option ?? finding.options.first)?.changes.first?.path
        if let file = store.ruleFiles.first(where: { $0.path == path }) { NSWorkspace.shared.open(file.url) }
    }

    private func fix() {
        if let option { store.apply(option, to: finding) }
    }
}
