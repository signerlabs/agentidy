import SwiftUI

/// Shows everything that would change, then changes it all with one click.
struct FixAllSheet: View {
    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    /// Stays as it was when the sheet opened: the user agrees to what is on screen.
    @State private var findings: [Finding]
    @State private var leftOut: Set<Finding.ID> = []
    /// The ones whose changes are shown.
    @State private var opened: Set<Finding.ID>
    /// Where there is more than one way to fix it, and the first isn't the one the user wants.
    @State private var chosen: [Finding.ID: FixOption.ID] = [:]
    /// What the user typed where a fix needs it. Without it that one stays as it is.
    @State private var typed: [Finding.ID: String] = [:]

    init(findings: [Finding]) {
        _findings = State(initialValue: findings)
        _opened = State(initialValue: Set(findings.filter { !$0.isClearCut || $0.needsDecision || findings.count == 1 }.map(\.id)))
    }

    private var included: [Finding] { findings.filter { !leftOut.contains($0.id) && readyOption(for: $0) != nil } }

    var body: some View {
        SheetFrame(
            title: findings.count == 1 ? "Fix this?" : "Fix \(findings.count) things?",
            subtitle: findings.count == 1 ? "AgenTidy does it for you." : "AgenTidy changes the files for you. Untick what you’d rather keep."
        ) {
            VStack(alignment: .leading, spacing: 14) {
                ForEach(findings) { finding in
                    row(finding)
                    if opened.contains(finding.id) { plan(for: finding) }
                }
            }
        } actions: {
            Label("Undo anytime", systemImage: "arrow.uturn.backward")
                .foregroundStyle(.secondary)
            Spacer()
            Button("Cancel", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
            Button(findings.count == 1 ? "Fix" : "Fix \(included.count)") {
                store.fix(included.compactMap { finding in readyOption(for: finding).map { (finding, $0) } })
            }
            .buttonStyle(.pill(.primary))
            .keyboardShortcut(.defaultAction)
            .disabled(included.isEmpty)
            .accessibilityIdentifier("fixAll.confirm")
        }
    }

    private func row(_ finding: Finding) -> some View {
        HStack(spacing: 13) {
            if findings.count > 1 {
                Toggle(finding.title, isOn: Binding {
                    !leftOut.contains(finding.id) && readyOption(for: finding) != nil
                } set: { isOn in
                    if isOn { leftOut.remove(finding.id) } else { leftOut.insert(finding.id) }
                })
                .toggleStyle(.checkbox)
                .labelsHidden()
                .disabled(readyOption(for: finding) == nil)
                .accessibilityIdentifier("fixAll.include.\(finding.id)")
            }
            Button {
                withAnimation(.smooth(duration: 0.2)) { opened.formSymmetricDifference([finding.id]) }
            } label: {
                HStack(spacing: 13) {
                    KindIcon(kind: finding.kind)
                    VStack(alignment: .leading, spacing: 3) {
                        Text(finding.title)
                            .fontWeight(.medium)
                        Text(option(for: finding)?.title ?? "")
                            .foregroundStyle(.secondary)
                    }
                    .lineLimit(1)
                    Spacer(minLength: 0)
                    Image(systemName: "chevron.right")
                        .foregroundStyle(.secondary)
                        .rotationEffect(.degrees(opened.contains(finding.id) ? 90 : 0))
                }
                .contentShape(.rect)
            }
            .buttonStyle(.plain)
            .accessibilityIdentifier("fixAll.row.\(finding.id)")
        }
    }

    @ViewBuilder
    private func plan(for finding: Finding) -> some View {
        if finding.needsDecision {
            ForEach(finding.options) { option in
                FixOptionRow(option: option, isChosen: option.id == self.option(for: finding)?.id, isLocked: false) {
                    withAnimation(.smooth(duration: 0.2)) { chosen[finding.id] = option.id }
                }
            }
        }
        if let input = option(for: finding)?.input {
            FixInputField(input: input, text: Binding { typed[finding.id] ?? "" } set: { typed[finding.id] = $0 })
        }
        ForEach(option(for: finding)?.changes ?? []) { DiffView(change: $0) }
    }

    private func option(for finding: Finding) -> FixOption? {
        finding.options.first { $0.id == chosen[finding.id] } ?? finding.options.first
    }

    private func readyOption(for finding: Finding) -> FixOption? {
        guard let option = option(for: finding), option.input != nil else { return option(for: finding) }
        let text = typed[finding.id] ?? ""
        return text.allSatisfy(\.isWhitespace) ? nil : option.filled(with: text)
    }
}
