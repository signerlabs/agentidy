import SwiftUI

/// Shown when the scan found agents but nothing set up in them.
/// A new user and an existing user on a new Mac look the same here, so both ways on are offered.
struct ScanSummaryPanel: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: Metrics.large) {
            IntroHeading(title: "Nothing set up yet", subtitle: subtitle)
            HStack(spacing: Metrics.small) {
                if !store.isDemo {
                    Button("Scan Again", action: store.scan)
                        .buttonStyle(.pill(.light, isLarge: true))
                        .keyboardShortcut(.defaultAction)
                        .accessibilityIdentifier("summary.scanAgain")
                } else if store.hasSetupInCloud {
                    Button("Restore My Setup") { store.sheet = .newDevice }
                        .buttonStyle(.pill(.light, isLarge: true))
                        .keyboardShortcut(.defaultAction)
                        .accessibilityIdentifier("summary.restore")
                    Button("Start Fresh", action: openFirstSetup)
                        .buttonStyle(.pill(.quiet, isLarge: true))
                        .accessibilityIdentifier("summary.questions")
                } else {
                    Button(action: openFirstSetup) {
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
            if store.isDemo {
                Button("Skip", action: store.openResults)
                    .buttonStyle(.plain)
                    .foregroundStyle(.white.opacity(0.72))
                    .accessibilityIdentifier("summary.skip")
            }
        }
        .animation(.smooth, value: store.isSignedIn)
    }

    private var subtitle: String {
        if !store.isDemo { return "Your agents have no rules or skills on this Mac, so there’s nothing to check." }
        guard let email = store.accountEmail else {
            return "Your agents don’t know how you like to work. Answer four questions, or restore a setup you saved before."
        }
        return store.hasSetupInCloud
            ? "Your setup from Studio Mac is ready. Restore it, or start fresh on this Mac."
            : "There’s no saved setup for \(email). Answer four questions to make one."
    }

    private func openFirstSetup() {
        withAnimation(.smooth) { store.stage = .firstSetup }
    }
}
