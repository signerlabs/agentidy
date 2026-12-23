import SwiftUI

/// Offers the deeper check, shows it running, then says what it found.
struct AICheckTile: View {
    /// Text beside the picture instead of below it.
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
                .font(.system(size: 16))
                .lineSpacing(3)
                .foregroundStyle(.white.opacity(0.86))
                .frame(maxWidth: isWide ? 460 : 226, alignment: .leading)
                .fixedSize(horizontal: false, vertical: true)
            HStack(spacing: Metrics.small) {
                if store.isRunningAICheck {
                    ProgressView()
                        .controlSize(.small)
                    Text("Usually under a minute")
                        .foregroundStyle(.white.opacity(0.7))
                } else {
                    Button(store.hasRunAICheck ? "Check Again…" : "Check with AI…") { store.sheet = .aiSetup }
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
        if store.isRunningAICheck { return "AI is reading" }
        return store.hasRunAICheck ? "Checked with AI" : "Let AI look deeper"
    }

    private var detail: String {
        if store.isRunningAICheck { return "Reading your rules and comparing your tools…" }
        guard store.hasRunAICheck else { return "AI can check if your rules are clear, up to date and in agreement." }
        return store.newFromAI == 0 ? "AI found nothing new." : "AI found \(store.newFromAI) more. They’re marked “Found by AI” in the list."
    }
}
