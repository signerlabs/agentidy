import SwiftUI

/// Once a day launchd starts the app without a window.
@main
enum Main {
    /// Not async: the app would then run inside a task, and no other task on the main actor would ever get its turn.
    static func main() {
        guard CommandLine.arguments.contains(DailyReminder.argument) else { return AgenTidyApp.main() }
        Task {
            await DailyCheck.run()
            exit(0)
        }
        RunLoop.main.run()
    }
}

struct AgenTidyApp: App {
    @State private var store = AppStore()
    @State private var updater = Updater()

    var body: some Scene {
        Window("AgenTidy", id: "main") {
            RootView()
                .environment(store)
                .frame(minWidth: 1020, minHeight: 700)
                .task { await DailyReminder.renewAfterUpdate() }
        }
        .windowStyle(.hiddenTitleBar)
        .windowBackgroundDragBehavior(.enabled)
        .defaultSize(width: 1260, height: 820)
        .commands {
            CommandGroup(after: .appInfo) {
                Button("Check for Updates…", action: updater.check)
                    .disabled(!updater.canCheck)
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
            // Sample data is for working on the app. The app people download has no such menu.
            #if DEBUG
            CommandMenu("Demo") {
                DemoMenuItems(store: store)
            }
            #endif
        }
        Settings {
            SettingsView()
                .environment(store)
                .environment(updater)
        }
    }
}
