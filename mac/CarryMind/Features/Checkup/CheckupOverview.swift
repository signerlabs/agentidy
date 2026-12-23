import SwiftUI

struct CheckupOverview: View {
    @Environment(AppStore.self) private var store
    @State private var hasAppeared = false

    private var isDone: Bool { store.openFindings.isEmpty }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            header
                .padding(.bottom, Metrics.small)
            if isDone {
                CheckupDoneView()
                    .transition(.opacity)
                if !store.visibleFindings.isEmpty {
                    AICheckTile(isWide: true)
                        .frame(height: 150)
                }
            } else {
                SplitRow(share: 0.54) {
                    FindingTile(group: .broken).modifier(arrival(1))
                    FindingTile(group: .conflict).modifier(arrival(2))
                }
                SplitRow(share: 0.46) {
                    FindingTile(group: .tidy).modifier(arrival(3))
                    AICheckTile(isWide: false).modifier(arrival(4))
                }
            }
            GeometryReader { proxy in
                HStack(spacing: 14) {
                    // Decided once for the row, so the tiles never differ from each other.
                    ForEach(store.foundTools) { ToolStatusTile(tool: $0, showsPlaceNames: proxy.size.width > 800) }
                }
            }
            .frame(height: 96)
            .modifier(arrival(5))
        }
        .padding(.leading, Metrics.medium)
        .padding(.trailing, 28)
        .padding(.top, Metrics.medium)
        .padding(.bottom, Metrics.large)
        .foregroundStyle(.white)
        .environment(\.colorScheme, .dark)
        .onAppear { hasAppeared = true }
    }

    private var header: some View {
        HStack(alignment: .top) {
            VStack(alignment: .leading, spacing: 6) {
                Text(title)
                    .font(.system(size: 42, weight: .bold))
                    .contentTransition(.numericText())
                    .accessibilityAddTraits(.isHeader)
                Text(summary)
                    .font(.reading)
                    .foregroundStyle(.white.opacity(0.8))
            }
            .padding(.top, 26)
            Spacer(minLength: Metrics.medium)
            VStack(alignment: .trailing, spacing: Metrics.medium) {
                HStack(spacing: Metrics.small) {
                    Button("Scan Again", systemImage: "arrow.clockwise", action: store.scan)
                        .buttonStyle(.pill(.quiet))
                        .accessibilityIdentifier("main.scanAgain")
                    DemoMenu()
                }
                if store.simpleFixes.count > 1 {
                    Button("Fix \(store.simpleFixes.count) Simple Ones…") { store.sheet = .fixAll }
                        .buttonStyle(.pill(.light, isLarge: true))
                        .accessibilityIdentifier("checkup.fixAll")
                }
            }
        }
    }

    private var title: String {
        if !store.hasSetup { return "Nothing to check yet" }
        return switch store.openFindings.count {
        case 0: store.visibleFindings.isEmpty ? "Nothing to fix" : "Everything looks good"
        case 1: "1 thing to fix"
        default: "\(store.openFindings.count) things to fix"
        }
    }

    private var summary: String {
        if !store.hasSetup { return "\(store.foundTools.count) AI tools, with nothing set up in them." }
        let kinds = "\(store.foundTools.count) AI tools, using \(store.setupItems.count) rules, skills, servers and plugins."
        return store.closedFindings.isEmpty || isDone ? kinds : "\(store.closedFindings.count) done. " + kinds
    }

    private func arrival(_ order: Int) -> Arrival {
        Arrival(hasArrived: hasAppeared, order: order)
    }
}
