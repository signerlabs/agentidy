import SwiftUI

/// Switches the mock's starting point.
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
        .help("This is a mock with sample data. Pick a starting point.")
        .accessibilityIdentifier("demo.menu")
    }
}
