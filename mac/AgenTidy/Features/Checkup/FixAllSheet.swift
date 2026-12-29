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
    /// What the ticked fixes do when they are made one after the other, once that is worked out: the
    /// share of each, with the option it was worked out for, and all of them together.
    @State private var worked: (shares: [Finding.ID: (option: FixOption, effect: ContextEffect?)], joint: ContextEffect?)?
    /// Set once the fixes are made. The sheet then shows how they turned out.
    @State private var made: (count: Int, effects: [ContextEffect], problem: ChangeProblem?, before: [ContextLoad], planned: [LoadChange])?

    init(findings: [Finding]) {
        _findings = State(initialValue: findings)
        _opened = State(initialValue: Set(findings.filter { !$0.isClearCut || $0.needsDecision || findings.count == 1 }.map(\.id)))
    }

    private var included: [Finding] { findings.filter { !leftOut.contains($0.id) && readyOption(for: $0) != nil } }

    /// What the agents read now, and what they would with the fixes that are ticked. Each fix on its
    /// own is added up until all of them have been worked out together.
    private var lines: [LoadChange] {
        let before = store.loads()
        let effect = if let worked { worked.joint } else { ContextEffect.joining(included.compactMap { readyOption(for: $0)?.effect }) }
        return LoadChange.lines(from: store.shown(before), to: store.shown(before.applying(effect?.changes ?? [])))
    }

    var body: some View {
        if let made {
            FixedStep(count: made.count, effects: made.effects, problem: made.problem, before: made.before, planned: made.planned)
        } else {
            SheetFrame(
                title: findings.count == 1 ? "Fix this?" : "Fix \(findings.count) things?",
                subtitle: findings.count == 1 ? "AgenTidy does it for you." : "AgenTidy changes the files for you. Untick what you’d rather keep."
            ) {
                let lines = lines
                if !lines.isEmpty { summary(lines) }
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
                Button(findings.count == 1 ? "Fix" : "Fix \(included.count)", action: fix)
                    .buttonStyle(.pill(.primary))
                    .keyboardShortcut(.defaultAction)
                    .disabled(included.isEmpty)
                    .accessibilityIdentifier("fixAll.confirm")
            }
            .task(id: included.compactMap(readyOption)) {
                let fixes = included.compactMap { finding in readyOption(for: finding).map { (finding: finding.id, option: $0) } }
                let effects = await store.effects(of: fixes.map(\.option))
                if Task.isCancelled { return }
                let shares = zip(fixes, effects.each).map { ($0.finding, (option: $0.option, effect: $1)) }
                worked = (Dictionary(shares, uniquingKeysWith: { first, _ in first }), effects.joint)
            }
        }
    }

    /// Follows the ticks, so the user sees what each fix adds or takes away.
    private func summary(_ lines: [LoadChange]) -> some View {
        let gains = included.count { effect(of: $0)?.gain != nil }
        return VStack(alignment: .leading, spacing: 12) {
            LoadChart(title: "What your agents read", lines: lines)
            if gains > 0 {
                Label {
                    Text(gains == 1 ? "1 fix lets an agent read or use something it couldn’t." : "\(gains) fixes let an agent read or use something it couldn’t.")
                } icon: {
                    Image(systemName: "checkmark.circle.fill")
                        .foregroundStyle(.tint)
                }
            }
            Text(LoadChart.basis(of: lines))
                .font(.detail)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
        }
        .padding(Metrics.medium)
        .card()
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
                    sizeChange(for: finding)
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

    /// What this fix does to what is read with every request, agent by agent.
    @ViewBuilder
    private func sizeChange(for finding: Finding) -> some View {
        if let effect = effect(of: finding) {
            let changes = store.shown(effect.everyRequest)
            HStack(spacing: 8) {
                if changes.isEmpty { Text(effect.changes.isEmpty ? "Same size" : "About the same size") }
                ForEach(changes) { change in
                    HStack(spacing: 4) {
                        ToolBadge(tool: change.tool, size: 16)
                        Text(change.signedText)
                    }
                }
            }
            .font(.detail)
            .monospacedDigit()
            .foregroundStyle(.secondary)
            .fixedSize()
            .help("Tokens read with every request. For several projects, the one where that changes most.")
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

    /// What a fix does to what the agents read: its share when it is made along with the others that
    /// are ticked, once that is worked out. Until then, what it would do alone.
    private func effect(of finding: Finding) -> ContextEffect? {
        let option = readyOption(for: finding) ?? option(for: finding)
        guard let share = worked?.shares[finding.id], share.option == option else { return option?.effect }
        return share.effect
    }

    private func fix() {
        let choices = included.compactMap { finding -> (finding: Finding, option: FixOption)? in
            guard var option = readyOption(for: finding) else { return nil }
            // Noted as planned is what the user saw here: this fix, made along with the others.
            option.effect = effect(of: finding)
            return (finding, option)
        }
        let before = store.loads(), planned = lines
        let problem = store.fix(choices, closingSheet: false)
        guard store.sheet != nil else { return }
        // Where nothing the agents read is counted and all went well, there is nothing more to show.
        let effects = choices.compactMap { store.madeEffect(of: $0.finding.id) }
        if effects.isEmpty, problem == nil { return dismiss() }
        made = (choices.count { store.state(of: $0.finding) != .open }, effects, problem, before, planned)
    }
}
