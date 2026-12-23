import SwiftUI

/// Shown when the scan found agents but nothing set up in them.
/// A new user and an existing user on a new Mac look the same here, so both ways on are offered.
struct ScanSummaryPanel: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: Metrics.large) {
            IntroHeading(title: "Nothing set up yet", subtitle: subtitle)
            HStack(spacing: Metrics.small) {
                if store.hasSetupInCloud {
                    Button("Restore My Setup") { store.sheet = .restore(nil) }
                        .buttonStyle(.pill(.light, isLarge: true))
                        .keyboardShortcut(.defaultAction)
                        .accessibilityIdentifier("summary.restore")
                    Button("Start Fresh", action: store.openFirstSetup)
                        .buttonStyle(.pill(.quiet, isLarge: true))
                        .accessibilityIdentifier("summary.questions")
                } else {
                    Button(action: store.openFirstSetup) {
                        Text("Set Up")
                            .frame(minWidth: 92)
                    }
                    .buttonStyle(.pill(.light, isLarge: true))
                    .keyboardShortcut(.defaultAction)
                    .accessibilityIdentifier("summary.questions")
                    if !store.isSignedIn {
                        Button("Restore My Setup") { store.sheet = .signIn }
                            .buttonStyle(.pill(.quiet, isLarge: true))
                            .accessibilityIdentifier("summary.signIn")
                    }
                }
            }
            Button("Skip", action: store.openResults)
                .buttonStyle(.plain)
                .foregroundStyle(.white.opacity(0.72))
                .accessibilityIdentifier("summary.skip")
        }
        .animation(.smooth, value: store.isSignedIn)
    }

    private var subtitle: String {
        guard let email = store.accountEmail else {
            return "Your agents don’t know how you like to work. Answer a few questions, or restore a setup you saved before."
        }
        guard let backup = store.cloud?.latest else {
            return store.cloud?.status == nil && store.cloud?.problem == nil
                ? "Looking for a setup you saved before…"
                : "There’s no saved setup for \(email). Answer a few questions to make one."
        }
        return "Your setup from \(backup.device) is ready. Restore it, or start fresh on this Mac."
    }
}
