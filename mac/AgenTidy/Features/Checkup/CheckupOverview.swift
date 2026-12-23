import SwiftUI

struct CheckupOverview: View {
    @Environment(AppStore.self) private var store
    @State private var hasAppeared = false

    private var isDone: Bool { store.openFindings.isEmpty }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            header
                .padding(.bottom, Metrics.small)
            if store.isUnchecked {
                AICheckTile(isWide: true).modifier(arrival(1))
            } else if isDone {
                CheckupDoneView()
                    .transition(.opacity)
                if !store.visibleFindings.isEmpty || !store.isDemo {
                    AICheckTile(isWide: true)
                        .frame(height: 150)
                }
            } else if !store.isDemo {
                SplitRow(share: 0.5) {
                    FindingTile(group: .conflict).modifier(arrival(1))
                    FindingTile(group: .tidy).modifier(arrival(2))
                }
                AICheckTile(isWide: true).modifier(arrival(3))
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
                Text(subtitle)
                    .font(.reading)
                    .foregroundStyle(.white.opacity(0.82))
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
                    Button("Auto-Fix \(store.simpleFixes.count)…") { store.sheet = .fixAll }
                        .buttonStyle(.pill(.light, isLarge: true))
                        .accessibilityIdentifier("checkup.fixAll")
                }
            }
        }
    }

    private var title: String {
        if !store.hasSetup { return "Nothing set up yet" }
        if store.isUnchecked { return store.ruleFiles.count == 1 ? "1 rule file found" : "\(store.ruleFiles.count) rule files found" }
        return switch store.openFindings.count {
        case 0: "All good"
        case 1: "1 thing to fix"
        default: "\(store.openFindings.count) things to fix"
        }
    }

    private var subtitle: String {
        if !store.hasSetup { return "Your agents have no rules or skills to check." }
        if store.isUnchecked { return "This is what your agents read before they start. See if it still makes sense." }
        if isDone { return "Your agents are in good shape. Scan again after you change something." }
        if !store.isDemo { return "See where each one is and how to fix it." }
        let simple = store.simpleFixes.count
        let rest = store.openFindings.count - simple
        if simple + rest == 1 { return simple == 1 ? "This one can be fixed for you." : "This one needs your call." }
        let fixable = "\(simple) can be fixed for you."
        let needsYou = rest == 1 ? "1 needs your call." : "\(rest) need your call."
        if simple == 0 { return needsYou }
        return rest == 0 ? fixable : fixable + " " + needsYou
    }

    private func arrival(_ order: Int) -> Arrival {
        Arrival(hasArrived: hasAppeared, order: order)
    }
}
