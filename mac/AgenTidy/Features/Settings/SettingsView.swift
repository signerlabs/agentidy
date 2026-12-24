import SwiftUI

struct SettingsView: View {
    @Environment(AppStore.self) private var store
    @Environment(Updater.self) private var updater
    @State private var reminds = DailyReminder.isOn
    @State private var reminderProblem: String?
    @State private var isAddingKey = false

    var body: some View {
        @Bindable var updater = updater
        Form {
            Section {
                Toggle(isOn: Binding(get: { reminds }, set: { isOn in Task { await remind(isOn) } })) {
                    Text("Check once a day")
                    Text("Tells you when something in your setup breaks, or your agents’ makers change how it should be written.")
                }
                .accessibilityIdentifier("settings.reminders")
                if let reminderProblem {
                    HStack {
                        Text(reminderProblem)
                            .foregroundStyle(.red)
                        Spacer()
                        if DailyReminder.isBlocked {
                            Button("Open System Settings", action: SMAppServiceSettings.open)
                        }
                    }
                }
            } header: {
                Text("Reminders")
            }
            Section {
                ForEach(APIProvider.allCases) { provider in
                    LabeledContent(provider.name) {
                        if store.savedKeys.contains(provider) {
                            Button("Remove") { store.removeKey(for: provider) }
                                .accessibilityIdentifier("settings.removeKey.\(provider.rawValue)")
                        } else {
                            Text("None")
                        }
                    }
                }
                Button("Add Key…") { isAddingKey = true }
                    .disabled(store.isDemo)
                    .accessibilityIdentifier("settings.addKey")
            } header: {
                Text("API keys")
            } footer: {
                Text("Kept in this Mac’s Keychain. Used for AI checks, straight from this Mac to the provider.")
                    .foregroundStyle(.secondary)
            }
            Section {
                Toggle("Check for updates automatically", isOn: $updater.checksByItself)
                    .accessibilityIdentifier("settings.updates")
                LabeledContent("AgenTidy \(Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "")") {
                    Button("Check Now", action: updater.check)
                        .disabled(!updater.canCheck)
                        .accessibilityIdentifier("settings.checkForUpdates")
                }
            } header: {
                Text("Updates")
            }
        }
        .formStyle(.grouped)
        .frame(width: 520)
        .fixedSize(horizontal: false, vertical: true)
        .sheet(isPresented: $isAddingKey) {
            APIKeyForm(cancelTitle: "Cancel", cancel: { isAddingKey = false }, finish: { isAddingKey = false })
        }
        .onAppear { reminds = DailyReminder.isOn }
    }

    private func remind(_ isOn: Bool) async {
        reminderProblem = nil
        do {
            if isOn {
                if try await !DailyReminder.turnOn() { reminderProblem = "Allow notifications for AgenTidy in System Settings first." }
            } else {
                try await DailyReminder.turnOff()
            }
        } catch {
            reminderProblem = DailyReminder.isBlocked ? "AgenTidy is turned off under Login Items." : "That didn’t work. Move AgenTidy to your Applications folder and try again."
        }
        reminds = DailyReminder.isOn
    }
}
