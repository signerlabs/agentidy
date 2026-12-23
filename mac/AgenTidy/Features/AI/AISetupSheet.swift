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
        SheetFrame(title: "Choose an AI", subtitle: "It reads your rules and points out what’s unclear, outdated or in conflict.") {
            if store.freeSpotsTaken {
                AIChoiceRow(symbol: "person.crop.circle.badge.clock", title: "AgenTidy", detail: "All 100 free spots are taken") {
                    step = .waitlist
                }
                .accessibilityIdentifier("ai.waitlist")
            } else {
                AIChoiceRow(symbol: "person.crop.circle", title: "AgenTidy", detail: "Free. 37 of 100 spots left") {
                    if store.isSignedIn { useAccount() } else { step = .signIn }
                }
                .accessibilityIdentifier("ai.account")
            }
            AIChoiceRow(symbol: "key", title: "My API key", detail: "Claude, OpenAI or Gemini") {
                step = .apiKey
            }
            .accessibilityIdentifier("ai.key")
        } actions: {
            Spacer()
            Button("Cancel", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
        }
    }

    private var apiKeyStep: some View {
        SheetFrame(title: "Add your API key", subtitle: "It stays in this Mac’s Keychain. The provider bills you for what you use.") {
            CapsulePicker(options: APIProvider.allCases.map { CapsuleOption(value: $0, title: $0.name) }, selection: $provider, name: "ai.provider")
            SecureField("\(provider.name) API key", text: $key)
                .largeField()
                .accessibilityIdentifier("ai.keyField")
            Label("Mock. Don’t enter a real key.", systemImage: "theatermasks")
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
        SheetFrame(title: "Send these files?", subtitle: recipient) {
            VStack(alignment: .leading, spacing: 11) {
                ForEach(files, id: \.self) { file in
                    Toggle(isOn: $sentFiles[contains: file]) {
                        Text(file)
                            .font(.code)
                    }
                }
            }
            Label("Keys and passwords are removed first", systemImage: "eye.slash")
                .foregroundStyle(.secondary)
        } actions: {
            Spacer()
            Button("Cancel", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
            Button("Send", action: store.runAICheck)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .disabled(sentFiles.isEmpty)
                .accessibilityIdentifier("ai.start")
        }
    }

    private var waitlistStep: some View {
        SheetFrame(
            title: hasJoinedWaitlist ? "You’re on the list" : "Join the waitlist",
            subtitle: hasJoinedWaitlist
                ? "We’ll email you when a spot opens. Until then, use your own API key."
                : "All 100 free spots are taken. We’ll email you when one opens."
        ) {
            if !hasJoinedWaitlist {
                TextField("Email", text: $waitlistEmail, prompt: Text("you@example.com"))
                    .largeField()
                Label("Mock. Nothing is sent.", systemImage: "theatermasks")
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
        case .apiKey(let provider): "They go straight to \(provider.company), using your key."
        default: "They go through AgenTidy’s server to an AI model."
        }
    }

    private func useAccount() {
        store.useAccountForAI()
        step = .confirm
    }
}
