import Foundation

/// What a scan of this Mac found.
nonisolated struct ScanResult: Sendable {
    var installs: [AITool: [ToolInstall]] = [:]
    var ruleFiles: [RuleFile] = []
    /// Every place the scan looked in and found, in order.
    var visited: [String] = []
}
