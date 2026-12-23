import SwiftUI

/// Another computer is signed in to this account and wants the setup.
struct ApproveSheet: View {
    let request: BackupStatus.Request

    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        SheetFrame(title: "Let “\(request.name)” have your setup?", subtitle: "It asked \(asked). Only allow it if you’re setting it up yourself.", width: 480) {
            EmptyView()
        } actions: {
            Button("Don’t Allow", role: .destructive) { answer(false) }
                .accessibilityIdentifier("approve.deny")
            Spacer()
            Button("Later", role: .cancel) {
                store.cloud?.putOff(request)
                dismiss()
            }
            .keyboardShortcut(.cancelAction)
            Button("Allow") { answer(true) }
                .buttonStyle(.pill(.primary))
                .accessibilityIdentifier("approve.allow")
        }
    }

    private var asked: String { Date(timeIntervalSince1970: request.askedAt).formatted(.relative(presentation: .named)) }

    private func answer(_ allow: Bool) {
        let cloud = store.cloud
        dismiss()
        Task { await cloud?.answer(request, allow: allow) }
    }
}
