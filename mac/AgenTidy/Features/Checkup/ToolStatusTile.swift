import SwiftUI

/// One tool, however many copies of it are installed. They share a setup, so problems are counted once.
struct ToolStatusTile: View {
    let tool: AITool
    /// Narrow windows show a symbol instead of "Terminal" and "Desktop".
    let showsPlaceNames: Bool

    @Environment(AppStore.self) private var store

    var body: some View {
        let count = store.openCount(for: tool)
        VStack(alignment: .leading, spacing: 9) {
            HStack(spacing: 13) {
                ToolBadge(tool: tool, size: 40)
                VStack(alignment: .leading, spacing: 1) {
                    Text(tool.name)
                        .font(.itemTitle)
                    Text(status(count))
                        .font(.system(size: 14))
                        .foregroundStyle(count == 0 && isKnownGood ? Color.mint : .white.opacity(0.78))
                        .contentTransition(.numericText())
                }
            }
            HStack(spacing: Metrics.medium) {
                ForEach(store.installs(of: tool)) { install in
                    HStack(spacing: 5) {
                        if showsPlaceNames {
                            Text(install.place.name)
                        } else {
                            Image(systemName: install.place.symbol)
                        }
                        Text(install.version ?? "—")
                            .foregroundStyle(.white.opacity(0.9))
                    }
                    .accessibilityElement(children: .ignore)
                    .accessibilityLabel("\(install.place.name) \(install.version ?? "version unknown")")
                    .help(install.place.name)
                }
            }
            .font(.detail)
            .foregroundStyle(.white.opacity(0.62))
        }
        .lineLimit(1)
        .padding(.horizontal, 16)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
        .background(.white.opacity(0.08), in: .rect(cornerRadius: 18))
        .accessibilityElement(children: .combine)
    }

    private var isKnownGood: Bool {
        store.isDemo ? store.hasSetup : store.hasRunAICheck && store.ruleCount(for: tool) > 0
    }

    private func status(_ count: Int) -> String {
        if count > 0 { return "\(count) to fix" }
        if isKnownGood { return "All good" }
        if store.isDemo { return "Nothing set up" }
        let rules = store.ruleCount(for: tool)
        return rules == 0 ? "No rules" : rules == 1 ? "1 rule file" : "\(rules) rule files"
    }
}
