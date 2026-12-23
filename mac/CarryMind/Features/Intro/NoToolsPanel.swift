import SwiftUI

/// Shown when the scan finds none of the tools, for example because someone only uses them in a browser.
struct NoToolsPanel: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: Metrics.large) {
            Text("No AI tools on this Mac yet")
                .font(.hero)
                .fixedSize(horizontal: false, vertical: true)
            Text("CarryMind looks after AI tools installed on your computer. If you only use them in a browser, there’s nothing here to check.")
                .font(.system(size: 19))
                .lineSpacing(4)
                .foregroundStyle(.white.opacity(0.82))
                .fixedSize(horizontal: false, vertical: true)
            VStack(spacing: Metrics.small) {
                ForEach(AITool.allCases) { tool in
                    HStack(spacing: 13) {
                        ToolBadge(tool: tool, size: 34)
                        Text(tool.name)
                            .font(.itemTitle)
                        Spacer()
                        Link(destination: tool.downloadPage) {
                            Label("Get", systemImage: "arrow.up.right")
                        }
                        .buttonStyle(.pill(.quiet))
                        .accessibilityLabel("Get \(tool.name)")
                        .accessibilityIdentifier("noTools.get.\(tool.rawValue)")
                    }
                    .padding(.leading, 14)
                    .padding(.trailing, 11)
                    .frame(height: 58)
                    .background(.white.opacity(0.08), in: .rect(cornerRadius: 18))
                }
            }
            HStack(spacing: Metrics.medium) {
                Button("Scan Again", action: store.scan)
                    .buttonStyle(.pill(.light, isLarge: true))
                    .keyboardShortcut(.defaultAction)
                    .accessibilityIdentifier("noTools.scan")
                Text("Install one, then scan again.")
                    .foregroundStyle(.white.opacity(0.82))
            }
        }
    }
}
