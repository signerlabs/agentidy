import SwiftUI

struct DeleteBackupsDialog: ViewModifier {
    @Binding var isPresented: Bool
    let delete: () -> Void

    func body(content: Content) -> some View {
        content.confirmationDialog("Delete every backup in your account?", isPresented: $isPresented) {
            Button("Delete All", role: .destructive, action: delete)
        } message: {
            Text("This can’t be undone. Nothing on your computers changes.")
        }
    }
}
