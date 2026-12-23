import SwiftUI

/// Chooses the model for the deeper check, then shows exactly what will be sent.
struct AISetupSheet: View {
    private enum Step { case choose, signIn, apiKey, confirm }

    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    @State private var step = Step.choose

    var body: some View {
        switch step {
        case .choose: chooseStep
        case .signIn: SignInForm(cancel: { step = .choose }, finish: useAccount)
        case .apiKey:
            APIKeyForm(cancelTitle: "Back", cancel: { step = .choose }, finish: { step = .confirm })
        case .confirm: AIConfirmStep()
        }
    }

    private var chooseStep: some View {
        SheetFrame(title: "Choose an AI", subtitle: "It reads your setup and points out what’s unclear, outdated or in conflict.") {
            AIChoiceRow(symbol: "person.crop.circle", title: "AgenTidy", detail: store.isSignedIn ? "Free with your account" : "Free when you sign in") {
                if store.isSignedIn { useAccount() } else { step = .signIn }
            }
            .accessibilityIdentifier("ai.account")
            AIChoiceRow(symbol: "key", title: "My API key", detail: keyDetail) { step = .apiKey }
                .accessibilityIdentifier("ai.key")
        } actions: {
            Spacer()
            Button("Cancel", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
        }
    }

    private var keyDetail: String {
        store.savedKeys.isEmpty ? "Claude, OpenAI or Gemini" : "Saved for \(store.savedKeys.map(\.name).formatted())"
    }

    private func useAccount() {
        store.useAccountForAI()
        step = .confirm
    }
}
