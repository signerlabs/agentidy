import SwiftUI

/// Email and one-time code. With sample data any address and any code will do.
struct SignInForm: View {
    let cancel: () -> Void
    let finish: () -> Void

    @Environment(AppStore.self) private var store
    @State private var email = ""
    @State private var code = ""
    @State private var hasSentCode = false
    @State private var isWorking = false
    @State private var problem: ServiceProblem?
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
                    .textContentType(.oneTimeCode)
                    .focused($focusedField, equals: .code)
                    .accessibilityIdentifier("signIn.code")
            } else {
                TextField("Email", text: $email, prompt: Text("you@example.com"))
                    .largeField()
                    .focused($focusedField, equals: .email)
                    .accessibilityIdentifier("signIn.email")
            }
            if let problem {
                Label(problem.message, systemImage: "exclamationmark.circle")
                    .foregroundStyle(.red)
                    .fixedSize(horizontal: false, vertical: true)
                    .accessibilityIdentifier("signIn.problem")
            }
            if store.isDemo {
                Label("Sample data. Any email and any code will do.", systemImage: "theatermasks")
                    .font(.detail)
                    .foregroundStyle(.secondary)
            }
        } actions: {
            if hasSentCode {
                Button("Back", action: goBack)
                    .accessibilityIdentifier("signIn.back")
            }
            Spacer()
            if isWorking {
                ProgressView()
                    .controlSize(.small)
            }
            Button("Cancel", role: .cancel, action: cancel)
                .keyboardShortcut(.cancelAction)
            Button(hasSentCode ? "Sign In" : "Send Code", action: advance)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .disabled(isWorking || (hasSentCode ? code.isEmpty : !email.contains("@")))
                .accessibilityIdentifier("signIn.continue")
        }
        .onAppear { focusedField = .email }
        .onChange(of: hasSentCode) { focusedField = hasSentCode ? .code : .email }
    }

    private func goBack() {
        hasSentCode = false
        code = ""
        problem = nil
    }

    private func advance() {
        isWorking = true
        problem = nil
        Task {
            do throws(ServiceProblem) {
                if hasSentCode {
                    try await store.signIn(email: email, code: code)
                    finish()
                } else {
                    try await store.sendCode(to: email)
                    hasSentCode = true
                }
            } catch {
                problem = error
            }
            isWorking = false
        }
    }
}
