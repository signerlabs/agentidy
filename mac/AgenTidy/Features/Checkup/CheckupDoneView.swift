import SwiftUI

/// Fills the overview once nothing is left to fix.
struct CheckupDoneView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(spacing: Metrics.large) {
            Image(store.hasSetup ? "Art/check" : "Art/kind-rules")
                .resizable()
                .interpolation(.high)
                .scaledToFit()
                .frame(maxHeight: 230)
                .shadow(color: .black.opacity(0.35), radius: 26, y: 22)
                .accessibilityHidden(true)
            Text(message)
                .font(.system(size: 18))
                .lineSpacing(3)
                .foregroundStyle(.white.opacity(0.86))
                .multilineTextAlignment(.center)
                .frame(maxWidth: 520)
            HStack(spacing: Metrics.small) {
                if store.hasSetup, MainSection.showsDiscover {
                    Button("See What’s Picked for You") { store.section = .discover }
                        .buttonStyle(.pill(.light, isLarge: true))
                        .accessibilityIdentifier("checkup.toDiscover")
                } else if !store.hasSetup {
                    Button("Answer Four Questions") { store.stage = .firstSetup }
                        .buttonStyle(.pill(.light, isLarge: true))
                        .accessibilityIdentifier("checkup.toFirstSetup")
                }
                if !store.closedFindings.isEmpty {
                    Button("Look Back") { store.review(.all) }
                        .buttonStyle(.pill(.quiet, isLarge: true))
                        .accessibilityIdentifier("checkup.lookBack")
                }
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private var message: String {
        if !store.hasSetup {
            return "Your tools have no rules or skills to check. Tell them who you are and how you like things done."
        }
        if store.visibleFindings.isEmpty {
            return "Your tools are set up fine. Scan again after you change something or install a new tool."
        }
        let skipped = store.skippedCount
        let start = skipped == 0 ? "Everything we found is fixed." : "\(store.visibleFindings.count - skipped) fixed, \(skipped) left as you wanted."
        return MainSection.showsDiscover ? start + " We also picked a few things that fit how you work." : start
    }
}
