import SwiftUI

/// Switches between this Mac and the sample setups.
struct DemoMenu: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        Menu("Demo", systemImage: "theatermasks") {
            DemoMenuItems(store: store)
        }
        .menuStyle(.button)
        .menuIndicator(.hidden)
        .buttonStyle(.pill(.quiet))
        .labelStyle(.titleAndIcon)
        .fixedSize()
        .help("Switch to sample data")
        .accessibilityIdentifier("demo.menu")
    }
}
