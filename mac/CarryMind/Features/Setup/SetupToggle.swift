import SwiftUI

struct SetupToggle: View {
    let item: SetupItem
    let tool: AITool

    @Environment(AppStore.self) private var store

    var body: some View {
        @Bindable var store = store
        if item.supported.contains(tool), store.foundTools.contains(tool) {
            Toggle("\(item.name) in \(tool.name)", isOn: $store[isOn: item.id, tool])
                .labelsHidden()
                .toggleStyle(.switch)
                .tint(.accentColor)
                .accessibilityIdentifier("setup.\(item.id).\(tool.rawValue)")
        } else {
            Text("—")
                .foregroundStyle(.tertiary)
                .help(item.supported.contains(tool) ? "\(tool.name) isn’t on this Mac" : "\(tool.name) can’t use this")
        }
    }
}
