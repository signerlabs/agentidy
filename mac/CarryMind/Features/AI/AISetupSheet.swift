import SwiftUI

/// Chooses the model for the deeper check, then shows exactly what will be sent.
struct AISetupSheet: View {
    private enum Step { case choose, signIn, apiKey, confirm, waitlist }

    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    @State private var step = Step.choose
    @State private var provider = APIProvider.claude
    @State private var key = ""
    @State private var waitlistEmail = ""
    @State private var hasJoinedWaitlist = false
    @State private var sentFiles = Set(AISetupSheet.allFiles)

    private static let allFiles = [
        "~/.claude/CLAUDE.md", "~/.codex/AGENTS.md",
        "~/Projects/newsletter/CLAUDE.md", "~/Projects/newsletter/AGENTS.md", "~/Projects/shop-site/CLAUDE.md"
    ]

    var body: some View {
        switch step {
        case .choose: chooseStep
        case .signIn: SignInForm(cancel: { step = .choose }, finish: useAccount)
        case .apiKey: apiKeyStep
        case .confirm: confirmStep
        case .waitlist: waitlistStep
        }
    }

    private var chooseStep: some View {
        SheetFrame(title: "Which AI should do the check?", subtitle: "It reads your rules and tells you which are unclear, out of date or in conflict.") {
            if store.freeSpotsTaken {
                AIChoiceRow(symbol: "person.crop.circle.badge.clock", title: "Use ours for free", detail: "All 100 free spots are taken. Leave your email and we’ll tell you when more open.") {
                    step = .waitlist
                }
                .accessibilityIdentifier("ai.waitlist")
            } else {
                AIChoiceRow(symbol: "person.crop.circle", title: "Use ours for free", detail: "Sign in, and there’s nothing else to set up. 37 of 100 free spots left.") {
                    if store.isSignedIn { useAccount() } else { step = .signIn }
                }
                .accessibilityIdentifier("ai.account")
            }
            AIChoiceRow(symbol: "key", title: "Use my own API key", detail: "Claude, OpenAI or Gemini. No account needed, and no limit from us.") {
                step = .apiKey
            }
            .accessibilityIdentifier("ai.key")
        } actions: {
            Spacer()
            Button("Not Now", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
        }
    }

    private var apiKeyStep: some View {
        SheetFrame(title: "Use your own API key", subtitle: "Your key stays in this Mac’s Keychain. It never syncs.") {
            CapsulePicker(options: APIProvider.allCases.map { CapsuleOption(value: $0, title: $0.name) }, selection: $provider, name: "ai.provider")
            SecureField("\(provider.name) API key", text: $key)
                .largeField()
                .accessibilityIdentifier("ai.keyField")
            Label("This is a mock. Type anything here, not a real key. Nothing is saved or sent.", systemImage: "theatermasks")
                .font(.detail)
                .foregroundStyle(.secondary)
        } actions: {
            Button("Back") { step = .choose }
            Spacer()
            Button("Continue") {
                store.useAPIKey(provider)
                key = ""
                step = .confirm
            }
            .buttonStyle(.pill(.primary))
            .keyboardShortcut(.defaultAction)
            .disabled(key.isEmpty)
            .accessibilityIdentifier("ai.keyContinue")
        }
    }

    private var confirmStep: some View {
        SheetFrame(title: "These files will be read by AI", subtitle: recipient) {
            VStack(alignment: .leading, spacing: 11) {
                ForEach(files, id: \.self) { file in
                    Toggle(isOn: $sentFiles[contains: file]) {
                        Text(file)
                            .font(.code)
                    }
                }
            }
            Label("Keys and passwords are blanked out on this Mac before anything is sent.", systemImage: "eye.slash")
                .foregroundStyle(.secondary)
        } actions: {
            Spacer()
            Button("Cancel", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
            Button("Start the Check", action: store.runAICheck)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .disabled(sentFiles.isEmpty)
                .accessibilityIdentifier("ai.start")
        }
    }

    private var waitlistStep: some View {
        SheetFrame(
            title: hasJoinedWaitlist ? "You’re on the list" : "Join the waiting list",
            subtitle: hasJoinedWaitlist
                ? "We’ll email you when a spot opens. Until then you can fix what the scan found and use Discover."
                : "We’ll email you once, when a free spot opens."
        ) {
            if !hasJoinedWaitlist {
                TextField("Email", text: $waitlistEmail, prompt: Text("you@example.com"))
                    .largeField()
                Label("This is a mock. The address goes nowhere.", systemImage: "theatermasks")
                    .font(.detail)
                    .foregroundStyle(.secondary)
            }
        } actions: {
            if hasJoinedWaitlist {
                Spacer()
                Button("Done") { dismiss() }
                    .buttonStyle(.pill(.primary))
                    .keyboardShortcut(.defaultAction)
            } else {
                Button("Back") { step = .choose }
                Spacer()
                Button("Join") { hasJoinedWaitlist = true }
                    .buttonStyle(.pill(.primary))
                    .keyboardShortcut(.defaultAction)
                    .disabled(!waitlistEmail.contains("@"))
            }
        }
    }

    /// People who are just starting out only have their personal rules.
    private var files: [String] {
        store.scenario == .experienced ? Self.allFiles : Array(Self.allFiles.prefix(2))
    }

    private var recipient: String {
        switch store.aiSource {
        case .apiKey(let provider): "They go straight from this Mac to \(provider.company), using your key."
        default: "They go through CarryMind’s server to the AI model. You don’t need a key."
        }
    }

    private func useAccount() {
        store.useAccountForAI()
        step = .confirm
    }
}
