import SwiftUI

struct ScanProgressPanel: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: 30) {
            IntroHeading(title: "Scanning…", subtitle: "Looking at how your agents are set up. This doesn’t change anything.")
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
