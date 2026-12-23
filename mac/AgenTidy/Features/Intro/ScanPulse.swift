import SwiftUI

/// Rings that spread out from the keys while the scan runs.
struct ScanPulse: View {
    var body: some View {
        TimelineView(.animation) { timeline in
            Canvas { context, size in
                let time = timeline.date.timeIntervalSinceReferenceDate
                for ring in 0..<3 {
                    let progress = (time / 3.2 + Double(ring) / 3).truncatingRemainder(dividingBy: 1)
                    let radius = size.width * (0.2 + 0.34 * progress)
                    let rect = CGRect(x: size.width / 2 - radius, y: size.height / 2 - radius, width: radius * 2, height: radius * 2)
                    context.stroke(Path(ellipseIn: rect), with: .color(.mint.opacity(0.4 * (1 - progress))), lineWidth: 1.5)
                }
            }
        }
        .padding(-40)
        .accessibilityHidden(true)
    }
}
