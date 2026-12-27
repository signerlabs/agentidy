import SwiftUI

struct AccountSheet: View {
    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        SheetFrame(title: "Your account", subtitle: store.accountEmail, width: 480) {
            Text("Keeps your backups, so you can set up another Mac from them.")
        } actions: {
            Button("Sign Out") {
                store.signOut()
                dismiss()
            }
            .accessibilityIdentifier("account.signOut")
            Spacer()
            Button("Done") { dismiss() }
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .accessibilityIdentifier("account.done")
        }
    }
}
