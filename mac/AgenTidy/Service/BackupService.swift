import Foundation

/// Keeps backups of a setup for one account, and decides which computers get them.
protocol BackupService {
    /// What other computers see when this one asks for the setup.
    var deviceName: String { get }

    func backupStatus() async throws(ServiceProblem) -> BackupStatus
    /// The first backup of an account also brings its recovery code, which is never shown again.
    func save(_ backup: Data) async throws(ServiceProblem) -> String?
    func backup(_ id: String) async throws(ServiceProblem) -> Backup
    func deleteBackups() async throws(ServiceProblem)
    func askForApproval() async throws(ServiceProblem)
    func answer(_ request: String, allow: Bool) async throws(ServiceProblem)
    func removeDevice(_ id: String) async throws(ServiceProblem)
    func recover(with code: String) async throws(ServiceProblem)
    func newRecoveryCode() async throws(ServiceProblem) -> String
}
