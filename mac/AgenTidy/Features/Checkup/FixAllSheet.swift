import SwiftUI

struct FixAllSheet: View {
    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    /// The ones whose changes are shown.
    @State private var opened: Set<Finding.ID> = []

    var body: some View {
        SheetFrame(
            title: "Auto-fix \(store.simpleFixes.count)?",
            subtitle: "Each one has a clear fix. Anything that needs your call stays on the list."
        ) {
            VStack(alignment: .leading, spacing: 14) {
                ForEach(store.simpleFixes) { finding in
                    Button {
                        withAnimation(.smooth(duration: 0.2)) { opened.formSymmetricDifference([finding.id]) }
                    } label: {
                        HStack(spacing: 13) {
                            KindIcon(kind: finding.kind)
                            VStack(alignment: .leading, spacing: 3) {
                                Text(finding.options.first?.title ?? finding.title)
                                    .fontWeight(.medium)
                                Text(finding.options.first?.changes.map(\.path).formatted() ?? "")
                                    .font(.code)
                                    .foregroundStyle(.secondary)
                                    .lineLimit(1)
                                    .truncationMode(.middle)
                            }
                            Spacer(minLength: 0)
                            Image(systemName: "chevron.right")
                                .foregroundStyle(.secondary)
                                .rotationEffect(.degrees(opened.contains(finding.id) ? 90 : 0))
                        }
                        .contentShape(.rect)
                    }
                    .buttonStyle(.plain)
                    .accessibilityIdentifier("fixAll.row.\(finding.id)")
                    if opened.contains(finding.id) {
                        ForEach(finding.options.first?.changes ?? []) { DiffView(change: $0) }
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
