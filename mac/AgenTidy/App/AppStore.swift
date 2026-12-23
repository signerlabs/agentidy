import SwiftUI

/// Holds everything the mock shows. Nothing here reads or writes the user's files.
@Observable
final class AppStore {
    // MARK: Demo switches

    private(set) var scenario = DemoScenario.experienced
    var freeSpotsTaken = false
    /// Shortens waits when UI tests run.
    private let speed: Double

    // MARK: Navigation

    var stage = AppStage.welcome
    var section = MainSection.checkup
    var sheet: AppSheet?

    // MARK: Scan

    private(set) var scanStep = ScanStep.tools
    private(set) var hasFinishedScan = false
    private(set) var scanPath = ""
    private(set) var foundTools: [AITool] = []
    private var scanTask: Task<Void, Never>?

    // MARK: Checkup

    private(set) var findings: [Finding] = []
    private(set) var states: [Finding.ID: FindingState] = [:]
    /// The list being reviewed. Nil shows the overview.
    private(set) var checkupTab: CheckupTab?
    var selectedFindingID: Finding.ID?
    private(set) var aiSource = AISource.none
    private(set) var isRunningAICheck = false
    private(set) var hasRunAICheck = false
    /// How many problems the last AI check added.
    private(set) var newFromAI = 0

    // MARK: Library

    private(set) var setupItems: [SetupItem] = []
    private(set) var installing: Set<CatalogItem.ID> = []
    private(set) var answers: FirstSetupAnswers?

    // MARK: Account

    private(set) var accountEmail: String?
    private(set) var devices: [Device] = []
    private(set) var hasRestored = false
    var syncedKinds = Set(AssetKind.allCases)

    private(set) var history: [HistoryEntry] = []

    init(arguments: [String] = ProcessInfo.processInfo.arguments) {
        speed = arguments.contains("-atFastDemo") ? 0.1 : 1
    }

    // MARK: Derived

    var isSignedIn: Bool { accountEmail != nil }
    /// Only the server can tell, so this is never true before signing in.
    var hasSetupInCloud: Bool { isSignedIn && scenario == .newMac && !hasRestored }
    var visibleFindings: [Finding] { findings.filter { !$0.needsAI || hasRunAICheck } }
    var openFindings: [Finding] { visibleFindings.filter { state(of: $0) == .open } }
    var closedFindings: [Finding] { visibleFindings.filter { state(of: $0) != .open } }
    /// Problems with one clear answer, which can be fixed together. Anything AI judged is reviewed one by one.
    var simpleFixes: [Finding] { openFindings.filter { !$0.needsDecision && !$0.needsAI } }
    var selectedFinding: Finding? { visibleFindings.first { $0.id == selectedFindingID } }

    var skippedCount: Int { visibleFindings.count { state(of: $0) == .skipped } }
    /// True once there are rules, skills or servers to look at on this Mac.
    var hasSetup: Bool { !setupItems.isEmpty }

    /// Recommendations come from the checkup, or from the four questions when there was nothing to check.
    var catalog: [CatalogItem] {
        if scenario == .experienced || hasRestored { return SampleCatalog.all }
        let work = answers?.work ?? []
        return SampleCatalog.all.map { item in
            var item = item
            item.reason = work.first { $0.suggestedItemID == item.id }.map { "You use your agent for \($0.rawValue.lowercased())." }
            item.similarTo = nil
            return item
        }
    }

    var picks: [CatalogItem] { Array(catalog.filter { $0.reason != nil }.prefix(3)) }

    func state(of finding: Finding) -> FindingState { states[finding.id] ?? .open }

    func findings(in tab: CheckupTab) -> [Finding] {
        switch tab {
        case .all: visibleFindings
        case .group(let group): visibleFindings.filter { $0.group == group }
        }
    }

    func openCount(in tab: CheckupTab) -> Int { findings(in: tab).count { state(of: $0) == .open } }
    func openCount(for tool: AITool) -> Int { openFindings.count { $0.tools.contains(tool) } }

    func installs(of tool: AITool) -> [ToolInstall] { SampleSetup.installs(of: tool, in: scenario) }

    func count(for step: ScanStep) -> Int {
        let items = itemsOnDisk
        return switch step {
        case .tools: foundTools.count
        case .rules: items.count { $0.kind == .rules }
        case .skills: items.count { $0.kind == .skill }
        case .mcp: items.count { $0.kind == .mcp }
        case .plugins: items.count { $0.kind == .plugin }
        }
    }

    /// What the mock scan will find: the sample setup the first time, the current one after that.
    private var itemsOnDisk: [SetupItem] {
        scenario == .experienced && !hasSetup ? SampleSetup.experienced : setupItems
    }

    // MARK: Demo

    func start(_ scenario: DemoScenario) {
        scanTask?.cancel()
        self.scenario = scenario
        stage = .welcome
        section = .checkup
        sheet = nil
        scanStep = .tools
        scanPath = ""
        foundTools = []
        findings = []
        states = [:]
        checkupTab = nil
        selectedFindingID = nil
        aiSource = .none
        isRunningAICheck = false
        hasRunAICheck = false
        newFromAI = 0
        answers = nil
        setupItems = []
        installing = []
        accountEmail = nil
        devices = []
        hasRestored = false
        syncedKinds = Set(AssetKind.allCases)
        history = []
    }

    // MARK: Scan

    func scan() {
        scanTask?.cancel()
        scanStep = .tools
        hasFinishedScan = false
        foundTools = []
        checkupTab = nil
        withAnimation(.smooth) { stage = .scanning }
        scanTask = Task { await runScan() }
    }

    private func runScan() async {
        let installed = scenario.installedTools
        let paths = SampleSetup.scanPaths
        var pathIndex = 0
        for step in ScanStep.allCases {
            withAnimation(.smooth) { scanStep = step }
            for tick in 0..<4 {
                scanPath = paths[pathIndex % paths.count]
                pathIndex += 1
                await pause(0.26)
                if Task.isCancelled { return }
                if step == .tools, tick < installed.count {
                    withAnimation(.bouncy) { foundTools.append(installed[tick]) }
                }
            }
            // Without tools there is no setup to look for.
            if installed.isEmpty { return finishScan() }
        }
        withAnimation(.smooth) { hasFinishedScan = true }
        // A beat to see everything lit before the results take over.
        await pause(0.9)
        if Task.isCancelled { return }
        finishScan()
    }

    private func finishScan() {
        if scenario == .experienced {
            if findings.isEmpty {
                findings = SampleFindings.all
                setupItems = SampleSetup.experienced
            }
        }
        section = .checkup
        // With nothing set up there are no results to show, only a next step.
        withAnimation(.smooth) { stage = hasSetup ? .main : .summary }
    }

    func openResults() {
        stage = .main
    }

    // MARK: AI check

    func useAPIKey(_ provider: APIProvider) {
        aiSource = .apiKey(provider)
    }

    func useAccountForAI() {
        aiSource = .account
    }

    func runAICheck() {
        sheet = nil
        section = .checkup
        checkupTab = nil
        openResults()
        isRunningAICheck = true
        Task {
            await pause(3.2)
            withAnimation(.smooth) {
                isRunningAICheck = false
                newFromAI = hasRunAICheck ? 0 : findings.count(where: \.needsAI)
                hasRunAICheck = true
            }
        }
    }

    // MARK: Reviewing

    func review(_ tab: CheckupTab) {
        let findings = findings(in: tab)
        if !findings.contains(where: { $0.id == selectedFindingID && state(of: $0) == .open }) {
            selectedFindingID = (findings.first { state(of: $0) == .open } ?? findings.first)?.id
        }
        withAnimation(.smooth(duration: 0.3)) { checkupTab = tab }
    }

    func closeReview() {
        withAnimation(.smooth(duration: 0.3)) { checkupTab = nil }
    }

    /// Moves the selection up or down the list on screen.
    func moveSelection(by step: Int) {
        guard let checkupTab else { return }
        let list = findings(in: checkupTab)
        guard let index = list.firstIndex(where: { $0.id == selectedFindingID }) else { return }
        selectedFindingID = list[min(max(index + step, 0), list.count - 1)].id
    }

    // MARK: Fixing

    func apply(_ option: FixOption, to finding: Finding) {
        withAnimation(.smooth) { states[finding.id] = .fixed(optionID: option.id) }
        record("Fixed “\(finding.title)”", files: option.changes.map(\.path), action: .finding(finding.id))
    }

    func skip(_ finding: Finding) {
        withAnimation(.smooth) { states[finding.id] = .skipped }
        selectNextOpenFinding()
    }

    func reopen(_ finding: Finding) {
        if let entry = history.first(where: { $0.action == .finding(finding.id) && !$0.isUndone }) {
            undo(entry)
        } else {
            withAnimation(.smooth) { states[finding.id] = .open }
        }
    }

    func fixSimpleOnes() {
        for finding in simpleFixes {
            if let option = finding.options.first { apply(option, to: finding) }
        }
        sheet = nil
        if checkupTab != nil { selectNextOpenFinding() }
    }

    /// Moves down the list from the current row, then wraps to the top. Goes on to the next group when
    /// this one is finished, and back to the overview when everything is.
    func selectNextOpenFinding() {
        guard let checkupTab, let fallback = openFindings.first else { return closeReview() }
        let list = findings(in: checkupTab)
        let position = list.firstIndex { $0.id == selectedFindingID } ?? 0
        let next = (list.dropFirst(position) + list).first { state(of: $0) == .open }
        selectedFindingID = (next ?? fallback).id
        if next == nil { withAnimation(.smooth(duration: 0.3)) { self.checkupTab = .group(fallback.group) } }
    }

    // MARK: Library

    func installedTools(for item: CatalogItem) -> Set<AITool> {
        setupItems.first { $0.id == item.id }?.enabled ?? []
    }

    /// Installs straight away when nothing runs on the computer, otherwise asks first.
    func requestInstall(_ item: CatalogItem) {
        if item.runs.isEmpty {
            install(item, in: Set(item.tools).intersection(foundTools))
        } else {
            sheet = .catalogItem(item)
        }
    }

    func install(_ item: CatalogItem, in tools: Set<AITool>) {
        guard !tools.isEmpty, !installing.contains(item.id) else { return }
        sheet = nil
        installing.insert(item.id)
        Task {
            await pause(1.1)
            withAnimation(.smooth) {
                installing.remove(item.id)
                setupItems.removeAll { $0.id == item.id }
                setupItems.append(SetupItem(
                    id: item.id, name: item.name, kind: item.kind,
                    location: "From Discover, by \(item.publisher)", supported: item.tools, enabled: tools
                ))
            }
            let names = AITool.allCases.filter(tools.contains).map(\.name).formatted()
            record("Installed \(item.name)", files: [names], action: .install(item.id))
        }
    }

    func uninstall(_ item: CatalogItem) {
        if let entry = history.first(where: { $0.action == .install(item.id) && !$0.isUndone }) {
            undo(entry)
        } else {
            withAnimation(.smooth) { setupItems.removeAll { $0.id == item.id } }
        }
        sheet = nil
    }

    subscript(isOn itemID: SetupItem.ID, tool: AITool) -> Bool {
        get { setupItems.first { $0.id == itemID }?.enabled.contains(tool) ?? false }
        set {
            guard let index = setupItems.firstIndex(where: { $0.id == itemID }) else { return }
            let item = setupItems[index]
            guard item.enabled.contains(tool) != newValue else { return }
            setTool(tool, on: newValue, at: index)
            record(
                newValue ? "Added \(item.name) to \(tool.name)" : "Turned off \(item.name) in \(tool.name)",
                files: [item.location],
                action: .toggle(itemID: itemID, tool: tool, wasOn: !newValue)
            )
        }
    }

    private func setTool(_ tool: AITool, on isOn: Bool, at index: Int) {
        if isOn { setupItems[index].enabled.insert(tool) } else { setupItems[index].enabled.remove(tool) }
    }

    // MARK: First setup

    func saveFirstSetup(_ answers: FirstSetupAnswers, for tools: Set<AITool>) {
        self.answers = answers
        setupItems.removeAll { $0.id == "personal-rules" }
        setupItems.insert(SetupItem(
            id: "personal-rules", name: "Personal rules", kind: .rules,
            location: "Made with four questions", supported: AITool.allCases, enabled: tools
        ), at: 0)
        record("Created your rules", files: AITool.allCases.filter(tools.contains).map(\.name), action: .firstSetup)
        section = MainSection.showsDiscover ? .discover : .setup
        openResults()
    }

    // MARK: Account

    func signIn(email: String) {
        accountEmail = email
        devices = SampleSetup.devices
        if hasSetupInCloud { sheet = .newDevice }
    }

    func signOut() {
        accountEmail = nil
        devices = []
        if aiSource == .account { aiSource = .none }
    }

    func restoreFromCloud(includingCommands: Bool) {
        foundTools = foundTools.isEmpty ? [.claude, .codex] : foundTools
        setupItems = SampleSetup.experienced.filter { includingCommands || $0.kind != .mcp }
        devices = SampleSetup.devicesAfterRestore
        hasRestored = true
        record("Restored from Studio Mac", files: ["\(setupItems.count) items"], action: .restore)
    }

    // MARK: History

    func undo(_ entry: HistoryEntry) {
        guard let index = history.firstIndex(where: { $0.id == entry.id }), !entry.isUndone else { return }
        withAnimation(.smooth) {
            history[index].isUndone = true
            switch entry.action {
            case .finding(let id): states[id] = .open
            case .install(let id): setupItems.removeAll { $0.id == id }
            case .toggle(let itemID, let tool, let wasOn):
                if let item = setupItems.firstIndex(where: { $0.id == itemID }) { setTool(tool, on: wasOn, at: item) }
            case .firstSetup: setupItems.removeAll { $0.id == "personal-rules" }
            case .restore:
                setupItems = []
                hasRestored = false
            }
        }
    }

    private func record(_ title: String, files: [String], action: HistoryEntry.Action) {
        history.insert(HistoryEntry(date: .now, title: title, files: files, action: action), at: 0)
    }

    private func pause(_ seconds: Double) async {
        try? await Task.sleep(for: .seconds(seconds * speed))
    }
}
