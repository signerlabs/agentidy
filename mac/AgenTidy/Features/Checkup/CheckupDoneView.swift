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
            if !store.closedFindings.isEmpty {
                Text(result)
                    .font(.system(size: 18))
                    .foregroundStyle(.white.opacity(0.86))
            }
            HStack(spacing: Metrics.small) {
                if store.hasSetup, MainSection.showsDiscover {
                    Button("See Picks") { store.section = .discover }
                        .buttonStyle(.pill(.light, isLarge: true))
                        .accessibilityIdentifier("checkup.toDiscover")
                } else if !store.hasSetup {
                    Button("Set Up") { store.stage = .firstSetup }
                        .buttonStyle(.pill(.light, isLarge: true))
                        .accessibilityIdentifier("checkup.toFirstSetup")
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
