import SwiftUI

struct ScanStepRow: View {
    let step: ScanStep
    let isDone: Bool
    let isCurrent: Bool
    let count: Int

    var body: some View {
        HStack(spacing: Metrics.medium) {
            ZStack {
                if isDone {
                    Image(systemName: "checkmark.circle.fill")
                        .foregroundStyle(Color.mint)
                        .transition(.scale.combined(with: .opacity))
                } else if isCurrent {
                    ProgressView()
                        .controlSize(.small)
                } else {
                    Image(systemName: "circle")
                        .opacity(0.35)
                }
            }
            .font(.system(size: 21))
            .frame(width: 24, height: 24)
            Text(isDone ? step.doneTitle : step.title)
                .opacity(isDone || isCurrent ? 1 : 0.5)
            Spacer()
            if isDone {
                Text(count, format: .number)
                    .monospacedDigit()
                    .bold()
                    .transition(.opacity)
            }
        }
        .font(.system(size: 20, weight: .medium))
        .frame(maxWidth: 380)
    }
}
