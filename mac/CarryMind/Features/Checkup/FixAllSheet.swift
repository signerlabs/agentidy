import SwiftUI

struct FixAllSheet: View {
    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        SheetFrame(
            title: "Fix \(store.simpleFixes.count) simple ones?",
            subtitle: "Each of these has one clear answer. Anything that needs your decision stays on the list."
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
            Text("You can undo each one later.")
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
