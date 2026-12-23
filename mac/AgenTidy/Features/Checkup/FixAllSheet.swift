import SwiftUI

struct FixAllSheet: View {
    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        SheetFrame(
            title: "Auto-fix \(store.simpleFixes.count)?",
            subtitle: "Each one has a clear fix. Anything that needs your call stays on the list."
        ) {
            VStack(alignment: .leading, spacing: 14) {
                ForEach(store.simpleFixes) { finding in
                    HStack(spacing: 13) {
                        KindIcon(kind: finding.kind)
                        VStack(alignment: .leading, spacing: 3) {
                            Text(finding.options.first?.title ?? finding.title)
                                .fontWeight(.medium)
                            Text(finding.options.first?.changes.map(\.path).formatted() ?? "")
                                .font(.code)
                                .foregroundStyle(.secondary)
                        }
                    }
                }
            }
        } actions: {
            Label("Undo anytime", systemImage: "arrow.uturn.backward")
                .foregroundStyle(.secondary)
            Spacer()
            Button("Cancel", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
            Button("Fix \(store.simpleFixes.count)", action: store.fixSimpleOnes)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .accessibilityIdentifier("fixAll.confirm")
        }
    }
}
