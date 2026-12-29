import SwiftUI

/// What agents read before and after a change: one line for each agent and each time it reads.
struct LoadChart: View {
    var title: String?
    let lines: [LoadChange]
    /// What the second bar is called: "After" for a plan, "Now" once it is done.
    var afterTitle = "After"
    /// With many lines, only the ones that change most are there until the user asks for the rest.
    @State private var showsAll = false

    var body: some View {
        let shown = showsAll ? lines : LoadChange.largest(of: lines)
        // One scale for all the lines, so the bars can be compared with each other.
        let largest = Double(lines.map { max($0.before.tokens, $0.after.tokens) }.max() ?? 1)
        VStack(alignment: .leading, spacing: 12) {
            HStack(spacing: 14) {
                if let title {
                    Text(title)
                        .fontWeight(.semibold)
                }
                Spacer(minLength: 0)
                legend("Before", color: .primary.opacity(0.22))
                legend(afterTitle, color: .accentColor)
            }
            Grid(alignment: .leading, horizontalSpacing: 12, verticalSpacing: 8) {
                ForEach(shown) { line in
                    GridRow {
                        // Once for each agent.
                        ToolBadge(tool: line.after.tool, size: 20)
                            .opacity(line.id == shown.first { $0.after.tool == line.after.tool }?.id ? 1 : 0)
                            .accessibilityHidden(true)
                        // Read out as the whole line. The bars and numbers beside it say the same.
                        Text(line.after.scope.title)
                            .help(Self.requestHelp)
                            .accessibilityLabel("\(line.after.tool.name), \(line.after.scope.title): \(line.before.text) tokens before, \(line.after.text) \(afterTitle.lowercased())")
                        VStack(spacing: 3) {
                            LoadBar(share: Double(line.before.tokens) / largest)
                                .fill(.primary.opacity(0.22))
                            // Paler for what isn't in every request.
                            LoadBar(share: Double(line.after.tokens) / largest)
                                .fill(.tint.opacity(line.after.scope == .whenUsed ? 0.45 : 1))
                        }
                        .frame(height: 15)
                        .frame(maxWidth: .infinity)
                        .accessibilityHidden(true)
                        HStack(spacing: 5) {
                            Text(line.before.text)
                                .foregroundStyle(.secondary)
                            Image(systemName: "arrow.right")
                                .font(.system(size: 10, weight: .semibold))
                                .foregroundStyle(.tertiary)
                            Text(line.after.text)
                                .fontWeight(.medium)
                        }
                        .monospacedDigit()
                        .gridColumnAlignment(.trailing)
                        .accessibilityHidden(true)
                    }
                }
            }
            if lines.count > LoadChange.mostShown {
                Button(showsAll ? "Show fewer" : "Show all \(lines.count) lines") { showsAll.toggle() }
                    .buttonStyle(.plain)
                    .foregroundStyle(.tint)
                    .accessibilityIdentifier("loadChart.all")
            }
        }
        .animation(.smooth(duration: 0.35), value: shown)
    }

    private func legend(_ title: String, color: Color) -> some View {
        HStack(spacing: 6) {
            Capsule()
                .fill(color)
                .frame(width: 14, height: 6)
            Text(title)
        }
        .font(.detail)
        .foregroundStyle(.secondary)
        .accessibilityHidden(true)
    }

    private static let requestHelp = "A request is each time an agent calls its model. One conversation makes many."

    /// Where the numbers come from, in a sentence to put under the chart.
    static func basis(of lines: [LoadChange]) -> String {
        let tools = AITool.allCases.filter { tool in lines.contains { $0.after.tool == tool } }
        let estimated = tools.filter { tool in lines.contains { $0.after.tool == tool && $0.after.isEstimate } }
        let counted = tools.filter { !estimated.contains($0) }
        let makers = counted.map(\.provider.company).formatted()
        if estimated.isEmpty { return "In tokens, counted by \(makers)." }
        let basis = counted.isEmpty
            ? "In tokens, estimated on this Mac from your rules and skills."
            : "In tokens. \(counted.map(\.name).formatted()) is counted by \(makers). ~ is an estimate made on this Mac."
        // How close an estimate comes was measured against the makers' own counts, where they could be had.
        let unchecked = estimated.filter { !TokenEstimate.isChecked(for: $0) }.map(\.name).formatted()
        let margin = "An estimate is usually within \(TokenEstimate.margin)% of the maker’s own count."
        if unchecked.isEmpty { return "\(basis) \(margin)" }
        if unchecked == estimated.map(\.name).formatted() { return "\(basis) How close that comes for \(unchecked) hasn’t been measured yet." }
        return "\(basis) \(margin) For \(unchecked) that hasn’t been measured yet."
    }
}
