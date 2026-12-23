import SwiftUI

struct CatalogItemSheet: View {
    let item: CatalogItem

    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    @State private var chosenTools: Set<AITool> = []

    private var isInstalled: Bool { !store.installedTools(for: item).isEmpty }

    var body: some View {
        SheetFrame(title: item.name, subtitle: item.summary) {
            if let reason = item.reason {
                Label(reason, systemImage: "sparkles")
                    .foregroundStyle(.tint)
            }

            VStack(alignment: .leading, spacing: 11) {
                Text(isInstalled ? "Installed in" : "Install in")
                    .font(.itemTitle)
                ForEach(AITool.allCases) { tool in
                    Toggle(isOn: $chosenTools[contains: tool]) {
                        HStack(spacing: Metrics.small) {
                            ToolBadge(tool: tool, size: 26)
                            Text(tool.name)
                            if !item.tools.contains(tool) {
                                Text("Not supported")
                                    .foregroundStyle(.secondary)
                            } else if !store.foundTools.contains(tool) {
                                Text("Not on this Mac")
                                    .foregroundStyle(.secondary)
                            }
                        }
                    }
                    .disabled(isInstalled || !canInstall(in: tool))
                }
            }

            VStack(alignment: .leading, spacing: Metrics.small) {
                Text("What it can do on this Mac")
                    .font(.itemTitle)
                if item.runs.isEmpty {
                    Text("It’s only text for your agent to follow. It doesn’t run any program by itself.")
                } else {
                    ForEach(item.access, id: \.self) { Label($0, systemImage: "arrow.turn.down.right") }
                    Text("It runs this command:")
                        .padding(.top, 2)
                    ForEach(item.runs, id: \.self) { command in
                        Text(command)
                            .font(.code)
                            .textSelection(.enabled)
                            .padding(12)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .card(10)
                    }
                }
            }

            Text("\(item.kind.name) by \(item.publisher). Version \(item.version), \(item.license) license.")
                .font(.detail)
                .foregroundStyle(.secondary)
        } actions: {
            if isInstalled {
                Button("Remove", role: .destructive) { store.uninstall(item) }
                    .accessibilityIdentifier("item.remove")
                Spacer()
                Button("Done") { dismiss() }
                    .keyboardShortcut(.defaultAction)
            } else {
                Spacer()
                Button("Cancel", role: .cancel) { dismiss() }
                    .keyboardShortcut(.cancelAction)
                Button("Install") { store.install(item, in: chosenTools) }
                    .buttonStyle(.pill(.primary))
                    .keyboardShortcut(.defaultAction)
                    .disabled(chosenTools.isEmpty)
                    .accessibilityIdentifier("item.install")
            }
        }
        .onAppear {
            chosenTools = isInstalled ? store.installedTools(for: item) : Set(item.tools.filter(canInstall))
        }
    }

    private func canInstall(in tool: AITool) -> Bool {
        item.tools.contains(tool) && store.foundTools.contains(tool)
    }
}
