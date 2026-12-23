import SwiftUI

struct ToolStatusTile: View {
    let tool: AITool
    let showsVersion: Bool

    @Environment(AppStore.self) private var store

    var body: some View {
        let count = store.openCount(for: tool)
        HStack(spacing: 13) {
            ToolBadge(tool: tool, size: 40)
            VStack(alignment: .leading, spacing: 1) {
                Text(tool.name)
                    .font(.itemTitle)
                Text(count > 0 ? "\(count) to fix" : store.hasSetup ? "Looks good" : "Nothing set up")
                    .font(.system(size: 14))
                    .foregroundStyle(count == 0 && store.hasSetup ? Color.mint : .white.opacity(0.78))
                    .contentTransition(.numericText())
            }
            Spacer(minLength: 0)
            if showsVersion {
                Text(tool.installedVersion)
                    .font(.detail)
                    .foregroundStyle(.white.opacity(0.62))
            }
        }
        .lineLimit(1)
        .padding(.horizontal, 16)
        .frame(height: 68)
        .background(.white.opacity(0.08), in: .rect(cornerRadius: 18))
        .accessibilityElement(children: .combine)
    }
}
