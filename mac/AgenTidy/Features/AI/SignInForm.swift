import SwiftUI

/// Email and one-time code. The mock accepts any address and any code.
struct SignInForm: View {
    let cancel: () -> Void
    let finish: () -> Void

    @Environment(AppStore.self) private var store
    @State private var email = ""
    @State private var code = ""
    @State private var hasSentCode = false
    @FocusState private var focusedField: Field?

    private enum Field { case email, code }

    var body: some View {
        SheetFrame(
            title: hasSentCode ? "Enter your code" : "Sign in with email",
            subtitle: hasSentCode ? "We sent 6 digits to \(email)." : "We’ll email you a code. New here? This creates your account.",
            width: 480
        ) {
            if hasSentCode {
                TextField("Code", text: $code, prompt: Text("6-digit code"))
                    .largeField()
                    .monospacedDigit()
                    .focused($focusedField, equals: .code)
                    .accessibilityIdentifier("signIn.code")
            } else {
                TextField("Email", text: $email, prompt: Text("you@example.com"))
                    .largeField()
                    .focused($focusedField, equals: .email)
                    .accessibilityIdentifier("signIn.email")
            }
            Label("Mock. Any email and any code will do.", systemImage: "theatermasks")
                .font(.detail)
                .foregroundStyle(.secondary)
        } actions: {
            Spacer()
            Button("Cancel", role: .cancel, action: cancel)
                .keyboardShortcut(.cancelAction)
            Button(hasSentCode ? "Sign In" : "Send Code", action: advance)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .disabled(hasSentCode ? code.isEmpty : !email.contains("@"))
                .accessibilityIdentifier("signIn.continue")
        }
        .onAppear { focusedField = .email }
        .onChange(of: hasSentCode) { focusedField = .code }
    }

    private func advance() {
        if hasSentCode {
            store.signIn(email: email)
            finish()
        } else {
            hasSentCode = true
        }
    }
}
