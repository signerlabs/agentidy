import SwiftUI

@main
struct AgenTidyApp: App {
    @State private var store = AppStore()

    var body: some Scene {
        Window("AgenTidy", id: "main") {
            RootView()
                .environment(store)
                .frame(minWidth: 1020, minHeight: 700)
        }
        .windowStyle(.hiddenTitleBar)
        .windowBackgroundDragBehavior(.enabled)
        .defaultSize(width: 1260, height: 820)
        .commands {
            CommandGroup(after: .appInfo) {
                Button("Scan Again", action: store.scan)
                    .keyboardShortcut("r")
            }
            CommandMenu("Go") {
                ForEach(Array(store.visibleSections.enumerated()), id: \.element) { index, section in
                    Button(section.title) { store.section = section }
                        .keyboardShortcut(KeyEquivalent(Character("\(index + 1)")))
                }
                .disabled(store.stage != .main)
            }
            CommandMenu("Demo") {
                DemoMenuItems(store: store)
            }
        }
    }
}
