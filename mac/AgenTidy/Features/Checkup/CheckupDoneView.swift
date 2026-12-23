import SwiftUI

/// Fills the overview once nothing is left to fix.
struct CheckupDoneView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(spacing: Metrics.large) {
            Image(store.needsFirstRules ? "Art/kind-rules" : "Art/check")
                .resizable()
                .interpolation(.high)
                .scaledToFit()
                .frame(maxHeight: 230)
                .shadow(color: .black.opacity(0.35), radius: 26, y: 22)
                .accessibilityHidden(true)
            if !store.closedFindings.isEmpty {
                Text(result)
                    .font(.system(size: 18))
                    .foregroundStyle(.white.opacity(0.86))
            }
            HStack(spacing: Metrics.small) {
                if store.needsFirstRules {
                    Button("Set Up", action: store.openFirstSetup)
                        .buttonStyle(.pill(.light, isLarge: true))
                        .accessibilityIdentifier("checkup.toFirstSetup")
                } else if MainSection.showsDiscover {
                    Button("See Picks") { store.section = .discover }
                        .buttonStyle(.pill(.light, isLarge: true))
                        .accessibilityIdentifier("checkup.toDiscover")
                }
                if !store.closedFindings.isEmpty {
                    Button("Review") { store.review(.all) }
                        .buttonStyle(.pill(.quiet, isLarge: true))
                        .accessibilityIdentifier("checkup.lookBack")
                }
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private var result: String {
        let skipped = store.skippedCount
        let fixed = "\(store.closedFindings.count - skipped) fixed"
        return skipped == 0 ? fixed : fixed + ", \(skipped) skipped"
    }
}
