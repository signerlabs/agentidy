import SwiftUI

/// The problems on the left, the selected one on the right.
struct ReviewView: View {
    let tab: CheckupTab

    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(spacing: 0) {
            HStack(spacing: Metrics.medium) {
                Button("Overview", systemImage: "chevron.left", action: store.closeReview)
                    .buttonStyle(.pill(.quiet))
                    .keyboardShortcut(.cancelAction)
                    .accessibilityIdentifier("checkup.back")
                Spacer(minLength: 0)
                CapsulePicker(options: tabs, selection: Binding(get: { tab }, set: store.review), name: "checkup")
                Spacer(minLength: 0)
                DemoMenu()
            }
            .padding(.horizontal, Metrics.medium)
            .frame(height: 66)

            HStack(spacing: 0) {
                FindingList(findings: store.findings(in: tab))
                    .frame(width: 330)
                if let finding = store.selectedFinding {
                    FindingDetail(finding: finding)
                        .id(finding.id)
                        .frame(maxWidth: .infinity)
                }
            }
        }
    }

    private var tabs: [CapsuleOption<CheckupTab>] {
        [CapsuleOption(value: .all, title: "All", count: store.openCount(in: .all))]
            + FindingGroup.allCases.map { CapsuleOption(value: .group($0), title: $0.shortTitle, count: store.openCount(in: .group($0))) }
    }
}
