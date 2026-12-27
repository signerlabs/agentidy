import SwiftUI

/// Asks for the key to check with, then shows exactly what will be sent.
struct AISetupSheet: View {
    @Environment(\.dismiss) private var dismiss
    @State private var hasKey = false

    var body: some View {
        if hasKey {
            AIConfirmStep()
        } else {
            APIKeyForm(cancel: { dismiss() }, finish: { hasKey = true })
        }
    }
}
