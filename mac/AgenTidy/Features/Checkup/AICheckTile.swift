import SwiftUI

/// Offers the deeper check, shows it running, then says what it found.
struct AICheckTile: View {
    /// Fills the whole row, with a larger picture.
    let isWide: Bool

    @Environment(AppStore.self) private var store
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Text(title)
                .font(.system(size: 18, weight: .semibold))
                .contentTransition(.opacity)
            Spacer(minLength: Metrics.small)
            Text(detail)
                .lineSpacing(2)
                .foregroundStyle(.white.opacity(0.86))
                .frame(maxWidth: isWide ? 420 : 210, alignment: .leading)
                .fixedSize(horizontal: false, vertical: true)
            HStack(spacing: Metrics.small) {
                if store.isRunningAICheck {
                    ProgressView()
                        .controlSize(.small)
                } else {
                    Button(store.hasRunAICheck ? "Check Again…" : store.aiProblem == nil ? "Start…" : "Try Again…") { store.sheet = .aiSetup }
                        .buttonStyle(.pill(store.hasRunAICheck ? .quiet : .light))
                        .accessibilityIdentifier("checkup.ai")
                }
            }
            .frame(height: 36)
            .padding(.top, 14)
        }
        .padding(20)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
        .background { art }
        .background { TileBackground(tint: .violet, isHovered: false) }
        .clipShape(.rect(cornerRadius: Metrics.tileCorner))
        .animation(.smooth, value: store.isRunningAICheck)
    }

    private var art: some View {
        GeometryReader { proxy in
            let side = min(proxy.size.height - (isWide ? 8 : 28), proxy.size.width * 0.43)
            Image("Art/magnifier")
                .resizable()
                .interpolation(.high)
                .scaledToFit()
                .frame(width: side, height: side)
                .shadow(color: .black.opacity(0.3), radius: 16, y: 12)
                .phaseAnimator(store.isRunningAICheck && !reduceMotion ? [-1.0, 1.0] : [0.0]) { content, sway in
                    content
                        .rotationEffect(.degrees(sway * 7))
                        .offset(x: sway * -20)
                } animation: { _ in .easeInOut(duration: 0.9) }
                .geometryGroup()
                .position(x: proxy.size.width - side / 2 - 6, y: proxy.size.height / 2)
        }
        .accessibilityHidden(true)
    }

    private var title: String {
        if store.isRunningAICheck { return "Reading your setup…" }
        if store.aiProblem != nil { return "The check didn’t finish" }
        return store.hasRunAICheck ? "Checked with AI" : "Check with AI"
    }

    private var detail: String {
        if store.isRunningAICheck { return store.isDemo ? "Usually under a minute." : "This can take a minute or two." }
        if let problem = store.aiProblem { return problem.message }
        guard store.hasRunAICheck else { return "Finds what’s unclear, outdated or in conflict." }
        // The check runs on the user's key, so it says what it spent.
        let spent = store.aiCheckTokens.map { " It used \($0.formatted()) tokens." } ?? ""
        if store.isDemo { return (store.newFromAI == 0 ? "Nothing new." : "\(store.newFromAI) more found.") + spent }
        return (store.newFromAI == 0 ? "Nothing to fix." : "\(store.newFromAI) found.") + spent
    }
}
