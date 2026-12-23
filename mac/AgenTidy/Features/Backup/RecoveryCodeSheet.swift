import SwiftUI

struct RecoveryCodeSheet: View {
    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    @State private var hasCopied = false

    var body: some View {
        let code = store.cloud?.recoveryCode ?? ""
        SheetFrame(title: "Keep this recovery code", subtitle: "If you lose this Mac, it brings your setup back on a new one. It’s only shown now.", width: 480) {
            Text(code)
                .font(.system(size: 26, weight: .semibold, design: .monospaced))
                .textSelection(.enabled)
                .frame(maxWidth: .infinity)
                .padding(.vertical, 22)
                .card()
                .accessibilityIdentifier("recovery.code")
        } actions: {
            Button(hasCopied ? "Copied" : "Copy", systemImage: hasCopied ? "checkmark" : "doc.on.doc") {
                NSPasteboard.general.clearContents()
                NSPasteboard.general.setString(code, forType: .string)
                hasCopied = true
            }
            .accessibilityIdentifier("recovery.copy")
            Spacer()
            Button("I Saved It") { dismiss() }
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .accessibilityIdentifier("recovery.done")
        }
        .interactiveDismissDisabled()
        .onDisappear { store.cloud?.recoveryCode = nil }
    }
}
