import SwiftUI

struct SignInSheet: View {
    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        SignInForm(cancel: { dismiss() }, finish: finish)
    }

    private func finish() {
        // Signing in on a new Mac replaces this sheet with the offer to bring the setup over.
        if store.sheet == .signIn { dismiss() }
    }
}
