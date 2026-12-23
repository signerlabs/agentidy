import SwiftUI

/// Shown when the scan finds no agents, for example because someone only uses them in a browser.
struct NoToolsPanel: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        VStack(alignment: .leading, spacing: Metrics.large) {
            IntroHeading(
                title: "No agents found",
                subtitle: "Install one of these, then scan again. Agents you only use in a browser can’t be checked."
            )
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
            Button("Scan Again", action: store.scan)
                .buttonStyle(.pill(.light, isLarge: true))
                .keyboardShortcut(.defaultAction)
                .accessibilityIdentifier("noTools.scan")
        }
    }
}
