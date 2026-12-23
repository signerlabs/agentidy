import ServiceManagement
import UserNotifications

/// Runs AgenTidy for a moment once a day, without a window, to see whether something needs the user.
nonisolated enum DailyReminder {
    /// The argument launchd starts the app with. Also in the property list this belongs to.
    static let argument = "--daily-check"

    private static let builtFor = "daily check version"
    private static var agent: SMAppService { .agent(plistName: "com.signerlabs.agentidy.daily.plist") }

    static var isOn: Bool { agent.status == .enabled }
    /// The user turned it off in System Settings, which only they can take back.
    static var isBlocked: Bool { agent.status == .requiresApproval }

    /// False when macOS or the user doesn't want notifications from AgenTidy.
    static func turnOn() async throws -> Bool {
        guard try await UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound]) else { return false }
        try agent.register()
        UserDefaults.standard.set(version, forKey: builtFor)
        return true
    }

    static func turnOff() async throws { try await agent.unregister() }

    /// macOS may not start a version it wasn't told about.
    static func renewAfterUpdate() async {
        guard isOn, UserDefaults.standard.string(forKey: builtFor) != version else { return }
        try? await agent.unregister()
        // Registering right away can fail.
        try? await Task.sleep(for: .seconds(1))
        try? agent.register()
        UserDefaults.standard.set(version, forKey: builtFor)
    }

    private static var version: String { "\(Bundle.main.infoDictionary?["CFBundleShortVersionString"] ?? "") \(Bundle.main.infoDictionary?["CFBundleVersion"] ?? "")" }
}
