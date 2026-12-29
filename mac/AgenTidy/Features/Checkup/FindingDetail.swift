import SwiftUI

struct FindingDetail: View {
    let finding: Finding

    @Environment(AppStore.self) private var store
    @State private var chosen: Set<FixOption.ID> = []
    /// What the user typed for the chosen fix.
    @State private var typed = ""

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 30) {
                VStack(alignment: .leading, spacing: 14) {
                    HStack(spacing: 14) {
                        ForEach(finding.tools) { tool in
                            HStack(spacing: 7) {
                                ToolBadge(tool: tool, size: 24)
                                Text(tool.name)
                                    .foregroundStyle(.secondary)
                            }
                        }
                    }
                    Text(finding.title)
                        .font(.pageTitle)
                        .fixedSize(horizontal: false, vertical: true)
                        .accessibilityAddTraits(.isHeader)
                    Text(finding.why)
                        .font(.reading)
                        .lineSpacing(5)
                        .foregroundStyle(.primary.opacity(0.85))
                        .fixedSize(horizontal: false, vertical: true)
                    if let title = finding.sourceTitle, let url = finding.sourceURL {
                        Link(destination: url) {
                            Label(title, systemImage: "arrow.up.right")
                        }
                        .foregroundStyle(.tint)
                    }
                }

                section("Now") {
                    ForEach(finding.evidence) { EvidenceRow(evidence: $0) }
                }

                section(finding.allowsSeveral ? "Choose any" : finding.needsDecision ? "Choose one" : "Fix") {
                    if finding.needsDecision {
                        ForEach(finding.options) { option in
                            FixOptionRow(option: option, isChosen: chosen.contains(option.id), isLocked: !isOpen, isOneOfSeveral: finding.allowsSeveral) {
                                withAnimation(.smooth(duration: 0.2)) {
                                    if finding.allowsSeveral { chosen.formSymmetricDifference([option.id]) } else { chosen = [option.id] }
                                }
                            }
                        }
                    }
                    if let option = chosenOption {
                        if isOpen, let input = option.input { FixInputField(input: input, text: $typed) }
                        ForEach(option.changes) { DiffView(change: $0) }
                    }
                }

                // What a fix did counts once it is made, and what it would do until then.
                if let effect = isFixed ? store.madeEffect(of: finding.id) : chosenOption?.effect {
                    // What the agents read without this fix, and with it.
                    let before = store.loads(without: finding.id)
                    let lines = LoadChange.lines(from: store.shown(before), to: store.shown(before.applying(effect.changes)))
                    section("After") {
                        VStack(alignment: .leading, spacing: 14) {
                            if let gain = effect.gain {
                                Label {
                                    Text(gain)
                                        .fontWeight(.medium)
                                } icon: {
                                    Image(systemName: "checkmark.circle.fill")
                                        .foregroundStyle(.tint)
                                }
                            }
                            if !lines.isEmpty { LoadChart(lines: lines, afterTitle: isFixed ? "Now" : "After") }
                            if let note = effect.note ?? effect.sameSize {
                                Text(note)
                                    .lineSpacing(2)
                                    .fixedSize(horizontal: false, vertical: true)
                            }
                            Text(caption(for: lines))
                                .font(.detail)
                                .foregroundStyle(.secondary)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .padding(Metrics.medium)
                        .card()
                    }
                }
            }
            .frame(maxWidth: Metrics.readingWidth, alignment: .leading)
            .padding(.horizontal, 32)
            .padding(.top, 14)
            .padding(.bottom, 28)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .safeAreaInset(edge: .bottom, spacing: 0) {
            FindingActionBar(finding: finding, option: readyOption)
        }
        .onAppear(perform: restoreChoice)
    }

    private func section(_ title: String, @ViewBuilder content: () -> some View) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            Text(title)
                .font(.system(size: 18, weight: .semibold))
                .padding(.bottom, 2)
            content()
        }
    }

    private var isOpen: Bool { store.state(of: finding) == .open }

    /// Skipping leaves the files as they were, so only a fix that was made has numbers of its own.
    private var isFixed: Bool {
        if case .fixed = store.state(of: finding) { true } else { false }
    }

    /// Where the numbers come from, and when the agents notice the change.
    private func caption(for lines: [LoadChange]) -> String {
        var parts: [String] = []
        if !lines.isEmpty {
            parts.append(LoadChart.basis(of: lines))
            if isFixed { parts.append("These are the numbers after the fix.") }
        }
        return (parts + ["New conversations pick this up."]).joined(separator: " ")
    }

    private var chosenOption: FixOption? {
        finding.needsDecision ? .joining(finding.options.filter { chosen.contains($0.id) }) : finding.options.first
    }

    /// Nil until everything the fix needs is there.
    private var readyOption: FixOption? {
        guard chosenOption?.input != nil else { return chosenOption }
        return typed.allSatisfy(\.isWhitespace) ? nil : chosenOption?.filled(with: typed)
    }

    private func restoreChoice() {
        if case .fixed(let optionID) = store.state(of: finding) { chosen = Set(optionID.components(separatedBy: "\n")) }
    }
}
