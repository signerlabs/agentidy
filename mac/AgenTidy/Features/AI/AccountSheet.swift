import SwiftUI

struct AccountSheet: View {
    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        SheetFrame(title: "Your account", subtitle: store.accountEmail, width: 480) {
            Text("Includes a few free AI checks a day.")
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
