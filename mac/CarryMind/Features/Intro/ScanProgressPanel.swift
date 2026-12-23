import SwiftUI

struct ScanProgressPanel: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: 30) {
            Text("Looking around…")
                .font(.hero)
            VStack(alignment: .leading, spacing: 20) {
                ForEach(ScanStep.allCases) { step in
                    ScanStepRow(
                        step: step,
                        isDone: store.hasFinishedScan || step.rawValue < store.scanStep.rawValue,
                        isCurrent: step == store.scanStep,
                        count: store.count(for: step)
                    )
                }
            }
            Text(store.scanPath)
                .font(.system(size: 14, design: .monospaced))
                .foregroundStyle(.white.opacity(0.6))
                .lineLimit(1)
                .truncationMode(.middle)
                .accessibilityHidden(true)
        }
    }
}
