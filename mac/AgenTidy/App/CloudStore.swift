import CryptoKit
import SwiftUI

/// The backups of the account that is signed in, and what this Mac may do with them.
@Observable
final class CloudStore {
    /// Nil until the server has answered.
    private(set) var status: BackupStatus?
    var problem: ServiceProblem?
    private(set) var isBackingUp = false
    /// Shown once, right after it was made.
    var recoveryCode: String?
    /// What a backup would hold right now.
    private(set) var draft: Backup?
    /// Requests the user has seen, so opening the app again doesn't ask twice.
    private(set) var seenRequests: Set<String> = []

    private let service: any BackupService
    private let home: HomeFolder
    /// What the last backup from this Mac looked like.
    private var mark: String? {
        didSet { if let markKey { UserDefaults.standard.set(mark, forKey: markKey) } }
    }
    private let markKey: String?
    private let isSample: Bool

    /// `account` tells apart what this Mac remembers for each one. Without it nothing is remembered, and the backup is a sample.
    init(service: any BackupService, home: HomeFolder, account: String?) {
        self.service = service
        self.home = home
        isSample = account == nil
        markKey = account.map { "backup \($0) \(home.url.path)" }
        mark = markKey.flatMap(UserDefaults.standard.string)
    }

    // MARK: Derived

    var latest: BackupStatus.Saved? { status?.latest }
    var isApproved: Bool { status?.device == .approved }
    /// True when this Mac has to be let in before it gets anything.
    var needsApproval: Bool { status?.needsApproval == true }
    var waiting: [BackupStatus.Request] { status?.waiting ?? [] }
    /// The next computer to ask the user about.
    var newRequest: BackupStatus.Request? { waiting.first { !seenRequests.contains($0.id) } }

    enum Freshness { case never, changed, current }

    /// Compares what is here with the last backup from this Mac.
    var freshness: Freshness {
        guard let mark, status?.backups.contains(where: \.isThisDevice) == true else { return .never }
        return draft.map { Self.mark(of: $0) == mark } == true ? .current : .changed
    }

    private static func mark(of backup: Backup) -> String {
        SHA256.hash(data: (try? backup.data) ?? Data()).map { String(format: "%02x", $0) }.joined()
    }

    // MARK: Loading

    func load() async {
        do throws(ServiceProblem) {
            let status = try await service.backupStatus()
            withAnimation(.smooth) {
                self.status = status
                problem = nil
            }
        } catch {
            problem = error
        }
    }

    /// Works out what would be backed up.
    func prepare(_ scan: ScanResult) async {
        if isSample { return draft = SampleBackup.backup }
        let home = home
        draft = await Task.detached { BackupMaker(home: home, scan: scan).backup() }.value
    }

    // MARK: Backing up

    func backUp(_ scan: ScanResult) async {
        guard !isBackingUp else { return }
        isBackingUp = true
        defer { isBackingUp = false }
        await prepare(scan)
        guard let draft, let data = try? draft.data else { return }
        do throws(ServiceProblem) {
            let isFirst = status?.devices.isEmpty != false
            var code = try await service.save(data)
            // The answer with the code may have been lost on an earlier try.
            if code == nil, isFirst { code = try await service.newRecoveryCode() }
            mark = Self.mark(of: draft)
            await load()
            recoveryCode = code
        } catch {
            problem = error
        }
    }

    func makeRecoveryCode() async {
        do throws(ServiceProblem) { recoveryCode = try await service.newRecoveryCode() } catch { problem = error }
    }

    func deleteEverything() async {
        do throws(ServiceProblem) {
            try await service.deleteBackups()
            mark = nil
            await load()
        } catch {
            problem = error
        }
    }

    // MARK: Computers

    func answer(_ request: BackupStatus.Request, allow: Bool) async {
        seenRequests.insert(request.id)
        do throws(ServiceProblem) { try await service.answer(request.id, allow: allow) } catch where error != .notFound { problem = error } catch {}
        await load()
    }

    func putOff(_ request: BackupStatus.Request) { seenRequests.insert(request.id) }

    func remove(_ computer: BackupStatus.Computer) async {
        do throws(ServiceProblem) {
            try await service.removeDevice(computer.id)
            await load()
        } catch {
            problem = error
        }
    }

    // MARK: Restoring

    func askForApproval() async throws(ServiceProblem) {
        try await service.askForApproval()
        await load()
    }

    func recover(with code: String) async throws(ServiceProblem) {
        try await service.recover(with: code)
        await load()
    }

    func plan(for id: String, scan: ScanResult) async throws(ServiceProblem) -> RestorePlan {
        let backup = try await service.backup(id), home = home
        return await Task.detached { RestorePlan(backup, home: home, scan: scan) }.value
    }
}
