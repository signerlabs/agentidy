import SwiftUI

/// One group of problems on the overview.
struct FindingTile: View {
    let group: FindingGroup

    @Environment(AppStore.self) private var store
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @State private var isHovered = false

    private var findings: [Finding] { store.findings(in: .group(group)) }
    private var open: [Finding] { findings.filter { store.state(of: $0) == .open } }

    var body: some View {
        Button {
            store.review(.group(group))
        } label: {
            VStack(alignment: .leading, spacing: 0) {
                Text(group.title)
                    .font(.system(size: 18, weight: .semibold))
                Spacer(minLength: Metrics.small)
                if open.isEmpty {
                    Text("All done")
                        .font(.system(size: 30, weight: .bold))
                } else {
                    Text(open.count, format: .number)
                        .font(.system(size: 60, weight: .bold))
                        .contentTransition(.numericText())
                        .frame(height: 58)
                }
                HStack(alignment: .bottom) {
                    Text(caption)
                        .foregroundStyle(.white.opacity(0.84))
                        .lineLimit(2)
                        .fixedSize(horizontal: false, vertical: true)
                    Spacer(minLength: Metrics.medium)
                    Image(systemName: "chevron.right")
                        .font(.system(size: 14, weight: .bold))
                        .frame(width: 34, height: 34)
                        .background(.white.opacity(isHovered ? 0.28 : 0.15), in: .circle)
                }
                .frame(minHeight: 40, alignment: .bottom)
                .padding(.top, 6)
            }
            .multilineTextAlignment(.leading)
            .padding(20)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
            .background { art }
            .background { TileBackground(tint: open.isEmpty ? .mint : tint, isHovered: isHovered) }
            .clipShape(.rect(cornerRadius: Metrics.tileCorner))
            .contentShape(.rect(cornerRadius: Metrics.tileCorner))
        }
        .buttonStyle(.plain)
        .disabled(findings.isEmpty)
        .onHover { isHovered = $0 }
        .animation(.spring(duration: 0.4, bounce: 0.3), value: isHovered)
        .accessibilityIdentifier("checkup.tile.\(group.rawValue)")
    }

    private var art: some View {
        GeometryReader { proxy in
            // Shrinks with the tile so it never covers the title.
            let side = min(168, proxy.size.width * 0.4)
            Image(open.isEmpty ? "Art/check" : group.art)
                .resizable()
                .interpolation(.high)
                .scaledToFit()
                .frame(width: side, height: side)
                .shadow(color: .black.opacity(0.3), radius: 16, y: 12)
                .scaleEffect(isHovered && !reduceMotion ? 1.07 : 1)
                .rotationEffect(.degrees(isHovered && !reduceMotion ? -4 : 0))
                .position(x: proxy.size.width - side / 2 - 12, y: side / 2 + 14)
        }
        .accessibilityHidden(true)
    }

    private var tint: Color {
        switch group {
        case .broken: .coral
        case .conflict: .amber
        case .tidy: .aqua
        }
    }

    private var caption: String {
        guard let first = open.first else {
            return findings.isEmpty ? "Nothing here." : "\(findings.count) looked at."
        }
        return switch open.count {
        case 1: "\(first.title)."
        case 2: "\(first.title), and 1 more."
        default: "\(first.title), and \(open.count - 1) more."
        }
    }
}
