import SwiftUI

struct WelcomePanel: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: Metrics.large) {
            Text("Get more from the AI tools you already have")
                .font(.hero)
                .fixedSize(horizontal: false, vertical: true)
            Text("CarryMind looks at how Claude Code, Codex and Gemini are set up on this Mac, tells you what to fix, and does it for you.")
                .font(.system(size: 19))
                .lineSpacing(4)
                .foregroundStyle(.white.opacity(0.82))
                .fixedSize(horizontal: false, vertical: true)
            HStack(spacing: Metrics.small) {
                Button("Scan This Mac", action: store.scan)
                    .buttonStyle(.pill(.light, isLarge: true))
                    .keyboardShortcut(.defaultAction)
                    .accessibilityIdentifier("welcome.scan")
                if !store.isSignedIn {
                    Button("I already have an account") {
                        store.sheet = .signIn
                    }
                    .buttonStyle(.plain)
                    .foregroundStyle(.white.opacity(0.9))
                    .padding(.leading, Metrics.small)
                    .accessibilityIdentifier("welcome.signIn")
                }
            }
            .padding(.top, Metrics.tiny)
            Label("The scan happens on this Mac. Nothing is uploaded or changed.", systemImage: "lock")
                .font(.system(size: 14))
                .foregroundStyle(.white.opacity(0.72))
        }
    }
}
