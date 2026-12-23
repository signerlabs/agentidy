import Foundation

/// Stands in for the server when the app shows sample data.
final class SampleBackupService: BackupService {
    let deviceName = "This Mac"

    private let speed: Double
    private var standing: BackupStatus.Standing
    private var backups: [BackupStatus.Saved]
    private var devices: [BackupStatus.Computer]
    private var waiting: [BackupStatus.Request] = []
    private var looks = 0

    init(scenario: DemoScenario, speed: Double) {
        self.speed = speed
        let isNewMac = scenario == .newMac
        standing = .unknown
        backups = isNewMac ? [Self.saved("studio", from: "Studio Mac", at: .now - 90_000)] : []
        devices = isNewMac ? [BackupStatus.Computer(id: "studio", name: "Studio Mac", isCurrent: false, lastBackupAt: Date.now.timeIntervalSince1970 - 90_000)] : []
    }

    private static func saved(_ id: String, from device: String, at date: Date, isThisDevice: Bool = false) -> BackupStatus.Saved {
        BackupStatus.Saved(
            id: id, createdAt: date.timeIntervalSince1970, device: device, isThisDevice: isThisDevice,
            counts: Dictionary(grouping: SampleBackup.backup.items, by: \.kind.rawValue).mapValues(\.count)
        )
    }

    func backupStatus() async throws(ServiceProblem) -> BackupStatus {
        await pause(0.4)
        if standing == .waiting {
            looks += 1
            if looks > 2 { approve() }
        }
        let isApproved = standing == .approved
        return BackupStatus(device: standing, needsApproval: !devices.isEmpty && !isApproved, backups: backups, devices: isApproved ? devices : [], waiting: isApproved ? waiting : [])
    }

    func save(_ backup: Data) async throws(ServiceProblem) -> String? {
        await pause(1.2)
        let isFirst = devices.isEmpty
        approve()
        backups.insert(Self.saved(UUID().uuidString, from: deviceName, at: .now, isThisDevice: true), at: 0)
        // So there is something to approve.
        if isFirst { waiting = [BackupStatus.Request(id: "air", name: "MacBook Air", askedAt: Date.now.timeIntervalSince1970)] }
        return isFirst ? SampleBackup.recoveryCode : nil
    }

    func backup(_ id: String) async throws(ServiceProblem) -> Backup {
        await pause(0.5)
        return SampleBackup.backup
    }

    func deleteBackups() async throws(ServiceProblem) {
        backups = []
        devices = []
        waiting = []
        standing = .unknown
    }

    func askForApproval() async throws(ServiceProblem) {
        if standing != .approved { standing = .waiting }
    }

    func answer(_ request: String, allow: Bool) async throws(ServiceProblem) {
        guard let asked = waiting.first(where: { $0.id == request }) else { return }
        waiting.removeAll { $0.id == request }
        if allow { devices.append(BackupStatus.Computer(id: asked.id, name: asked.name, isCurrent: false, lastBackupAt: nil)) }
    }

    func removeDevice(_ id: String) async throws(ServiceProblem) { devices.removeAll { $0.id == id } }
    func recover(with code: String) async throws(ServiceProblem) { approve() }
    func newRecoveryCode() async throws(ServiceProblem) -> String { SampleBackup.recoveryCode }

    private func approve() {
        guard standing != .approved else { return }
        standing = .approved
        devices.insert(BackupStatus.Computer(id: "this", name: deviceName, isCurrent: true, lastBackupAt: nil), at: 0)
    }

    private func pause(_ seconds: Double) async { try? await Task.sleep(for: .seconds(seconds * speed)) }
}
