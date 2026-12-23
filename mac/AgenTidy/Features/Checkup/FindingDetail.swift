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
