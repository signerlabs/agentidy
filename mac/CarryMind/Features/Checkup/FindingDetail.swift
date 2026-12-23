import SwiftUI

struct FindingDetail: View {
    let finding: Finding

    @Environment(AppStore.self) private var store
    @State private var chosenOptionID: FixOption.ID?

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

                section("What’s there now") {
                    ForEach(finding.evidence) { EvidenceRow(evidence: $0) }
                }

                section(finding.needsDecision ? "Which do you want?" : "Suggested change") {
                    if finding.needsDecision {
                        ForEach(finding.options) { option in
                            FixOptionRow(option: option, isChosen: option.id == chosenOptionID, isLocked: !isOpen) {
                                withAnimation(.smooth(duration: 0.2)) { chosenOptionID = option.id }
                            }
                        }
                    }
                    if let chosenOption {
                        ForEach(chosenOption.changes) { DiffView(change: $0) }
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
            FindingActionBar(finding: finding, option: chosenOption)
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
        finding.needsDecision ? finding.options.first { $0.id == chosenOptionID } : finding.options.first
    }

    private func restoreChoice() {
        if case .fixed(let optionID) = store.state(of: finding) { chosenOptionID = optionID }
    }
}
