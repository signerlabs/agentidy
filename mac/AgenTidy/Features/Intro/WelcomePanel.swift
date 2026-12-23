import SwiftUI

struct WelcomePanel: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: Metrics.large) {
            IntroHeading(
                title: "Tidy up your agent",
                subtitle: "Check how Claude Code, Codex and Gemini are set up on this Mac. Fix what’s broken in a few clicks."
            )
            HStack(spacing: Metrics.small) {
                Button(action: store.scan) {
                    Text("Scan")
                        .frame(minWidth: 92)
                }
                .buttonStyle(.pill(.light, isLarge: true))
                .keyboardShortcut(.defaultAction)
                .accessibilityIdentifier("welcome.scan")
                if !store.isSignedIn {
                    Button("Sign In") { store.sheet = .signIn }
                        .buttonStyle(.pill(.quiet, isLarge: true))
                        .accessibilityIdentifier("welcome.signIn")
                }
            }
            Label("Stays on this Mac", systemImage: "lock")
                .font(.system(size: 14))
                .foregroundStyle(.white.opacity(0.72))
        }
    }
}
