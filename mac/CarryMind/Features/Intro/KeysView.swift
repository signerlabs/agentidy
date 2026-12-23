import SwiftUI

/// Four keys, one per kind of configuration, with the tools found around them.
struct KeysView: View {
    let lit: Set<AssetKind>
    let active: AssetKind?
    let tools: [AITool]
    let isScanning: Bool

    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    /// Back to front, so nearer keys cover the ones behind.
    private let order: [AssetKind] = [.skill, .rules, .plugin, .mcp]

    var body: some View {
        GeometryReader { proxy in
            let side = min(proxy.size.width, proxy.size.height)
            ZStack {
                RadialGradient(colors: [Color.mint.opacity(isScanning ? 0.34 : 0.24), .clear], center: .center, startRadius: 0, endRadius: side * 0.52)
                if isScanning, !reduceMotion {
                    ScanPulse()
                }
                ForEach(Array(order.enumerated()), id: \.element) { index, kind in
                    KeyView(kind: kind, isLit: lit.contains(kind), isActive: active == kind, isFloating: !reduceMotion, beat: Double(index) * 0.35)
                }
                ForEach(AITool.allCases) { tool in
                    if tools.contains(tool) {
                        ToolBadge(tool: tool, size: side * 0.115)
                            .shadow(color: .black.opacity(0.3), radius: 14, y: 8)
                            .position(x: side * place(of: tool).x, y: side * place(of: tool).y)
                            .transition(.scale(scale: 0.3).combined(with: .opacity))
                    }
                }
            }
            .frame(width: side, height: side)
            .position(x: proxy.size.width / 2, y: proxy.size.height / 2)
        }
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(tools.isEmpty ? "Rules, skills, MCP servers and plugins" : "Found \(tools.map(\.name).formatted())")
    }

    private func place(of tool: AITool) -> UnitPoint {
        switch tool {
        case .claude: UnitPoint(x: 0.17, y: 0.15)
        case .codex: UnitPoint(x: 0.88, y: 0.23)
        case .gemini: UnitPoint(x: 0.80, y: 0.86)
        }
    }
}
