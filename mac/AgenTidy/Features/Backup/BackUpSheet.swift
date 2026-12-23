import SwiftUI

/// Shows what the first backup holds before anything is sent.
struct BackUpSheet: View {
    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    @State private var opened: AssetKind?

    private var cloud: CloudStore? { store.cloud }
    private var items: [BackupItem] { cloud?.draft?.items ?? [] }

    var body: some View {
        SheetFrame(title: "Back up this setup?", subtitle: "It goes to your AgenTidy account. Only computers you approve can get it.") {
            if cloud?.draft == nil {
                ProgressView()
                    .frame(maxWidth: .infinity)
            }
            ForEach(AssetKind.allCases.filter { kind in items.contains { $0.kind == kind } }) { group($0) }
            if !keptBack.isEmpty {
                VStack(alignment: .leading, spacing: Metrics.tiny) {
                    Label("Stays on this Mac", systemImage: "key")
                        .fontWeight(.medium)
                    Text(keptBack.formatted())
                        .foregroundStyle(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            Label("Not end-to-end encrypted. AgenTidy could read it.", systemImage: "lock.open")
                .foregroundStyle(.secondary)
            if let problem = cloud?.problem {
                Label(problem.message, systemImage: "exclamationmark.circle")
                    .foregroundStyle(.red)
                    .fixedSize(horizontal: false, vertical: true)
                    .accessibilityIdentifier("backUp.problem")
            }
        } actions: {
            Spacer()
            if cloud?.isBackingUp == true {
                ProgressView()
                    .controlSize(.small)
            }
            Button("Cancel", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
            Button("Back Up", action: backUp)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .disabled(items.isEmpty || cloud?.isBackingUp == true)
                .accessibilityIdentifier("backUp.confirm")
        }
        .task { await store.prepareBackup() }
    }

    private func group(_ kind: AssetKind) -> some View {
        let names = items.filter { $0.kind == kind }.map(\.name)
        return VStack(alignment: .leading, spacing: 10) {
            Button {
                withAnimation(.smooth(duration: 0.2)) { opened = opened == kind ? nil : kind }
            } label: {
                HStack(spacing: 13) {
                    KindIcon(kind: kind)
                    Text(kind == .plugin ? "Names of plugins" : kind.pluralName)
                        .fontWeight(.medium)
                    Spacer(minLength: 0)
                    Text(names.count, format: .number)
                        .monospacedDigit()
                        .foregroundStyle(.secondary)
                    Image(systemName: "chevron.right")
                        .foregroundStyle(.secondary)
                        .rotationEffect(.degrees(opened == kind ? 90 : 0))
                }
                .contentShape(.rect)
            }
            .buttonStyle(.plain)
            .accessibilityIdentifier("backUp.kind.\(kind.rawValue)")
            if opened == kind {
                Text(names.formatted())
                    .foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.leading, 53)
            }
        }
    }

    /// Names of keys and private files, once each.
    private var keptBack: [String] {
        items.flatMap(\.missing).reduce(into: []) { if !$0.contains($1) { $0.append($1) } }
    }

    private func backUp() {
        Task {
            await store.backUp()
            // The recovery code takes the place of this sheet.
            if store.sheet == .backUp, cloud?.problem == nil { dismiss() }
        }
    }
}
