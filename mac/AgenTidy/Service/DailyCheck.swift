import Foundation
import UserNotifications

/// What happens once a day while the app is closed. Reads, and changes nothing but its own notes.
enum DailyCheck {
    private static let told = "news in notifications"

    static func run() async {
        guard await UNUserNotificationCenter.current().notificationSettings().authorizationStatus == .authorized else { return }
        guard let message = await message() else { return }
        let content = UNMutableNotificationContent()
        content.title = message.title
        content.body = message.body
        try? await UNUserNotificationCenter.current().add(UNNotificationRequest(identifier: "daily", content: content, trigger: nil))
    }

    /// Nil when there is nothing worth an interruption.
    static func message() async -> (title: String, body: String)? {
        let home = HomeFolder.current
        let scan = MacScanner(home: home.url).scan()
        let known = KnownFindings(home: home)
        let skipped = Set(UserDefaults.standard.stringArray(forKey: "skipped \(home.url.path)") ?? [])
        // Hints can wait until the user is here.
        let new = known.new(in: scan.findings.filter { !$0.isHint }).subtracting(skipped)
        let problems = scan.findings.filter { new.contains($0.id) }

        let guidance = GuidanceStore()
        await guidance.refresh(from: AgenTidyService())
        let before = Set(UserDefaults.standard.stringArray(forKey: told) ?? [])
        let news = NewsFilter.unseen(guidance.current.news, for: Array(scan.installs.keys)).filter { !before.contains($0.id) }

        // Said once. The app still shows them as new.
        if !problems.isEmpty { known.add(problems) }
        UserDefaults.standard.set(before.union(news.map(\.id)).sorted(), forKey: told)

        if let first = problems.first {
            return (problems.count == 1 ? "1 new thing to fix" : "\(problems.count) new things to fix", first.title)
        }
        return news.first.map { ($0.title, $0.summary) }
    }
}
