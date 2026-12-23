import SwiftUI

struct FindingList: View {
    let findings: [Finding]

    @Environment(AppStore.self) private var store

    var body: some View {
        ScrollViewReader { reader in
            ScrollView {
                // Finished rows stay where they are, so the list never jumps.
                LazyVStack(spacing: 4) {
                    ForEach(findings) { finding in
                        FindingRow(finding: finding, state: store.state(of: finding), isSelected: finding.id == store.selectedFindingID, isNew: store.newFindings.contains(finding.id)) {
                            store.selectedFindingID = finding.id
                        }
                    }
                }
                .padding(.horizontal, 12)
                .padding(.bottom, Metrics.medium)
            }
            .focusable()
            .focusEffectDisabled()
            .onMoveCommand { direction in
                switch direction {
                case .up: store.moveSelection(by: -1)
                case .down: store.moveSelection(by: 1)
                default: break
                }
            }
            .onChange(of: store.selectedFindingID) { _, id in
                withAnimation(.smooth(duration: 0.25)) { reader.scrollTo(id) }
            }
        }
    }
}
