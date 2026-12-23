import SwiftUI

/// Holds everything the app shows: this Mac's own setup, or a sample one from the Demo menu.
/// Files are only changed after the user agreed to a fix, and every change can be undone.
@Observable
final class AppStore {
    // MARK: Demo switches

    /// The sample setup being shown. Nil for this Mac.
    private(set) var scenario: DemoScenario?
    /// Shortens waits when UI tests run.
    private let speed: Double

    // MARK: This Mac

    private let service: AgenTidyService
    private let home: HomeFolder
    private let changer: FileChanger
    private let apiKeys = APIKeys()
    private let guidance = GuidanceStore()
    private var personalRules: PersonalRules { PersonalRules(home: home) }
    private var scanned = ScanResult() {
        didSet { checkInput = CheckInput(files: scanned.ruleFiles, skills: scanned.skills, servers: scanned.servers) }
    }
    private var refreshTask: Task<Void, Never>?
    /// Why the last change could not be made or taken back.
    var changeProblem: ChangeProblem?
    /// Why the last AI check gave no result.
    private(set) var aiProblem: ServiceProblem?
    private var checkTask: Task<Void, Never>?
    /// Problems that weren't there at the last scan.
    private(set) var newFindings: Set<Finding.ID> = []
    /// What the makers of the user's agents changed lately, newest first.
    private(set) var news: [Guidance.News] = []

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
    /// The backups of the account. Nil when nobody is signed in.
    private(set) var cloud: CloudStore?
    private(set) var hasRestored = false

    private(set) var history: [HistoryEntry] = []

    init(arguments: [String] = ProcessInfo.processInfo.arguments, service: AgenTidyService = AgenTidyService()) {
        self.service = service
        home = .current
        changer = FileChanger(home: home.url)
        let isFastDemo = arguments.contains("-atFastDemo")
        speed = isFastDemo ? 0.1 : 1
        scenario = isFastDemo ? .experienced : nil
        if !isFastDemo { useThisMac() }
    }

    // MARK: Derived

    var isDemo: Bool { scenario != nil }
    /// My Setup only works with sample data so far.
    var visibleSections: [MainSection] { MainSection.visible.filter { isDemo || $0 != .setup } }
    var ruleFiles: [RuleFile] { scanned.ruleFiles }
    /// Everything on this Mac that AI can look at.
    private(set) var checkInput = CheckInput(files: [], skills: [], servers: [])
    /// The groups with something in them.
    var groups: [FindingGroup] { FindingGroup.allCases.filter { !findings(in: .group($0)).isEmpty } }
    var canAskAI: Bool { isDemo || !checkInput.isEmpty }

    /// The agents that know nothing about the user yet.
    var toolsWithoutRules: [AITool] { isDemo ? foundTools : foundTools.filter { !personalRules.exist(for: $0) } }
    /// True when no agent has rules about the user, though there may be skills or servers.
    var needsFirstRules: Bool { !foundTools.isEmpty && (isDemo ? !hasSetup : toolsWithoutRules.count == foundTools.count) }

    var isSignedIn: Bool { accountEmail != nil }
    /// Only the server can tell, so this is never true before signing in.
    var hasSetupInCloud: Bool { cloud?.latest != nil && !hasRestored }
    var visibleFindings: [Finding] { findings.filter { !$0.needsAI || hasRunAICheck } }
    var openFindings: [Finding] { visibleFindings.filter { state(of: $0) == .open } }
    /// Without the hints, which are about things that aren't wrong.
    var openProblems: [Finding] { openFindings.filter { !$0.isHint } }
    var closedFindings: [Finding] { visibleFindings.filter { state(of: $0) != .open } }
    var selectedFinding: Finding? { visibleFindings.first { $0.id == selectedFindingID } }

    var skippedCount: Int { visibleFindings.count { state(of: $0) == .skipped } }
    /// True once there are rules, skills or servers to look at on this Mac.
    var hasSetup: Bool {
        isDemo ? !setupItems.isEmpty : !(scanned.ruleFiles.isEmpty && scanned.skills.isEmpty && scanned.servers.isEmpty && scanned.findings.isEmpty)
    }

    /// Recommendations come from the checkup, or from the questions when there was nothing to check.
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
    func openCount(for tool: AITool) -> Int { openProblems.count { $0.tools.contains(tool) } }

    func ruleCount(for tool: AITool) -> Int { ruleFiles.count { $0.agents.contains(tool) } }

    func installs(of tool: AITool) -> [ToolInstall] {
        if let scenario { SampleSetup.installs(of: tool, in: scenario) } else { scanned.installs[tool] ?? [] }
    }

    func count(for step: ScanStep) -> Int {
        if step == .tools { return foundTools.count }
        if isDemo { return itemsOnDisk.count { $0.kind == step.kind } }
        return switch step {
        case .tools: foundTools.count
        case .rules: scanned.ruleFiles.count
        case .skills: scanned.skills.count
        case .mcp: scanned.servers.count
        case .plugins: scanned.plugins.values.reduce(0) { $0 + $1.count }
        }
    }

    /// What the mock scan will find: the sample setup the first time, the current one after that.
    private var itemsOnDisk: [SetupItem] {
        scenario == .experienced && !hasSetup ? SampleSetup.experienced : setupItems
    }

    // MARK: Demo

    /// Shows a sample setup, or this Mac when there is none.
    func start(_ scenario: DemoScenario?) {
        scanTask?.cancel()
        checkTask?.cancel()
        refreshTask?.cancel()
        scanned = ScanResult()
        aiProblem = nil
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
        newFindings = []
        news = []
        answers = nil
        setupItems = []
        installing = []
        accountEmail = nil
        cloud = nil
        hasRestored = false
        history = []
        if !isDemo { useThisMac() }
    }

    private func useThisMac() {
        useAccountHere()
        history = changer.load().map { HistoryEntry($0, home: home) }
    }

    private func useAccountHere() {
        accountEmail = service.email
        if let provider = apiKeys.current {
            aiSource = .apiKey(provider)
        } else if isSignedIn {
            aiSource = .account
        }
        cloud = accountEmail.map { CloudStore(service: service, home: home, account: service.accountID(of: $0)) }
    }

    // MARK: Scan

    func scan() {
        scanTask?.cancel()
        scanStep = .tools
        hasFinishedScan = false
        foundTools = []
        checkupTab = nil
        withAnimation(.smooth) { stage = .scanning }
        scanTask = Task {
            if let scenario {
                await runScan(tools: scenario.installedTools, paths: SampleSetup.scanPaths)
            } else {
                let result = await scanFiles()
                if Task.isCancelled { return }
                useScan(result)
                await runScan(tools: AITool.allCases.filter { result.installs[$0] != nil }, paths: result.visited)
            }
        }
    }

    /// A new scan starts a new checkup: the last one may be about files that have changed.
    private func useScan(_ result: ScanResult) {
        checkTask?.cancel()
        refreshTask?.cancel()
        scanned = result
        findings = result.findings
        states = Dictionary(uniqueKeysWithValues: skippedBefore.map { ($0, .skipped) })
        hasRunAICheck = false
        isRunningAICheck = false
        aiProblem = nil
        let known = KnownFindings(home: home)
        newFindings = known.new(in: findings, isOpen: true)
        known.save(findings)
        updateNews()
    }

    private func scanFiles() async -> ScanResult {
        let home = home.url
        return await Task.detached { MacScanner(home: home).scan() }.value
    }

    /// Looks again after a change: lines have moved, and an undone problem is back.
    private func refresh() {
        refreshTask?.cancel()
        refreshTask = Task {
            let result = await scanFiles()
            if Task.isCancelled { return }
            scanned = result
            // Settled problems stay on the list, and so does what AI found.
            var fresh = result.findings
            let kept = findings.compactMap { old in
                let new = fresh.firstIndex { $0.id == old.id }.map { fresh.remove(at: $0) }
                return old.needsAI || state(of: old) != .open ? old : new
            }
            withAnimation(.smooth) { findings = kept + fresh }
            // The user is looking at them, so a reminder would come too late.
            KnownFindings(home: home).save(result.findings)
            if let checkupTab, findings(in: checkupTab).isEmpty { closeReview() }
        }
    }

    private func runScan(tools installed: [AITool], paths: [String]) async {
        var pathIndex = 0
        for step in ScanStep.allCases {
            withAnimation(.smooth) { scanStep = step }
            for tick in 0..<4 {
                if !paths.isEmpty { scanPath = paths[pathIndex % paths.count] }
                pathIndex += 1
                await pause(isDemo ? 0.26 : 0.12)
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

    /// The providers there is a key for on this Mac.
    var savedKeys: [APIProvider] { isDemo ? [] : apiKeys.providers }

    /// Asks the provider whether the key works before it is kept.
    func addKey(_ key: String, for provider: APIProvider) async throws(ServiceProblem) {
        if !isDemo {
            do throws(ProviderProblem) { try await ProviderService(call: call(to: provider), key: key).checkKey() } catch { throw ServiceProblem(error, from: provider) }
            apiKeys.save(key, for: provider)
        }
        aiSource = .apiKey(provider)
    }

    func useKey(for provider: APIProvider) {
        if !isDemo { apiKeys.use(provider) }
        aiSource = .apiKey(provider)
    }

    func removeKey(for provider: APIProvider) {
        apiKeys.remove(provider)
        if aiSource == .apiKey(provider) { aiSource = isSignedIn ? .account : .none }
    }

    func useAccountForAI() {
        if !isDemo { apiKeys.useNone() }
        aiSource = .account
    }

    private func call(to provider: APIProvider) -> ProviderCall {
        ProviderCall(provider: provider, server: UserDefaults.standard.string(forKey: "atProvider").flatMap(URL.init))
    }

    /// Asks AI about what the user agreed to send, and shows what comes back.
    func runAICheck(of input: CheckInput) {
        showAICheck()
        checkTask?.cancel()
        checkTask = Task {
            // As they are now. The scan may be a while ago.
            let input = await input.cleaned()
            do throws(ServiceProblem) {
                let problems = try await ask(about: input)
                if Task.isCancelled { return }
                finishAICheck(with: problems.compactMap { Finding($0, input: input, home: home) })
            } catch {
                if Task.isCancelled { return }
                if error == .signedOut { forgetAccount() }
                withAnimation(.smooth) {
                    isRunningAICheck = false
                    aiProblem = error
                }
            }
        }
    }

    private func ask(about input: CheckInput) async throws(ServiceProblem) -> [CheckAnswer.Problem] {
        guard case .apiKey(let provider) = aiSource else { return try await service.check(input).findings }
        guard let key = apiKeys[provider] else {
            removeKey(for: provider)
            throw .noKey(provider)
        }
        await refreshGuidance()
        do throws(ProviderProblem) {
            return try await ProviderService(call: call(to: provider), key: key).check(input, guidance: guidance.current)
        } catch {
            throw ServiceProblem(error, from: provider)
        }
    }

    private func finishAICheck(with found: [Finding]) {
        let own = findings.filter { !$0.needsAI }
        // The scan may have noticed the same thing already.
        let new = found.filter { finding in !own.contains(where: finding.repeats) }
        withAnimation(.smooth) {
            isRunningAICheck = false
            findings = own + new
            newFromAI = new.count
            hasRunAICheck = true
        }
    }

    private func showAICheck() {
        sheet = nil
        section = .checkup
        checkupTab = nil
        aiProblem = nil
        openResults()
        isRunningAICheck = true
    }

    func runSampleAICheck() {
        showAICheck()
        Task {
            await pause(3.2)
            withAnimation(.smooth) {
                isRunningAICheck = false
                newFromAI = hasRunAICheck ? 0 : findings.count(where: \.needsAI)
                hasRunAICheck = true
            }
        }
    }

    // MARK: News

    /// Asks the server what is new. Only for people who signed in, use their own key or turned reminders on.
    func refreshGuidance() async {
        await guidance.refresh(from: service)
        updateNews()
    }

    var usesNetwork: Bool { !isDemo && (isSignedIn || !savedKeys.isEmpty || DailyReminder.isOn) }

    private func updateNews() {
        news = NewsFilter.unseen(guidance.current.news, for: foundTools.isEmpty ? Array(scanned.installs.keys) : foundTools)
    }

    func dismiss(_ item: Guidance.News) {
        if !isDemo { NewsFilter.markSeen(item) }
        withAnimation(.smooth) { news.removeAll { $0.id == item.id } }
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
        do { try change(option, for: finding) } catch { changeProblem = error }
    }

    /// Makes every fix the user agreed to. One that no longer fits stays on the list, and the others go ahead.
    func fix(_ choices: [(finding: Finding, option: FixOption)]) {
        var problems: [ChangeProblem] = []
        for (finding, option) in choices {
            do { try change(option, for: finding) } catch { problems.append(error) }
        }
        sheet = nil
        if let first = problems.first {
            changeProblem = choices.count == 1 ? first : .someLeft(problems.count, of: choices.count, because: first)
        }
        if checkupTab != nil { selectNextOpenFinding() }
    }

    /// Changes the files on this Mac, or only the picture of them in a sample.
    private func change(_ option: FixOption, for finding: Finding) throws(ChangeProblem) {
        let title = "Fixed “\(finding.title)”"
        if isDemo {
            record(title, files: option.changes.map(\.path), action: .finding(finding.id))
        } else {
            let change = try changer.apply(option.changes.compactMap(\.action), title: title, findingID: finding.id)
            history.insert(HistoryEntry(change, home: home), at: 0)
            refresh()
        }
        withAnimation(.smooth) { states[finding.id] = .fixed(optionID: option.id) }
    }

    func skip(_ finding: Finding) {
        withAnimation(.smooth) { states[finding.id] = .skipped }
        // What AI says differs each time, so there is nothing to remember it by.
        if !isDemo, !finding.needsAI { skippedBefore.insert(finding.id) }
        selectNextOpenFinding()
    }

    func reopen(_ finding: Finding) {
        if let entry = history.first(where: { $0.findingID == finding.id && !$0.isUndone }), state(of: finding) != .skipped {
            undo(entry)
        } else {
            withAnimation(.smooth) { states[finding.id] = .open }
            if !isDemo { skippedBefore.remove(finding.id) }
        }
    }

    /// What the user doesn't want to fix, so the next scan doesn't bring it up again.
    private var skippedBefore: Set<Finding.ID> {
        get { Set(UserDefaults.standard.stringArray(forKey: "skipped \(home.url.path)") ?? []) }
        set { UserDefaults.standard.set(newValue.sorted(), forKey: "skipped \(home.url.path)") }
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

    func openFirstSetup() {
        withAnimation(.smooth) { stage = .firstSetup }
    }

    func skipFirstSetup() {
        section = .checkup
        openResults()
    }

    func saveFirstSetup(_ answers: FirstSetupAnswers, for tools: Set<AITool>) {
        if !isDemo { return writeFirstRules(answers.rulesText + "\n", for: tools) }
        self.answers = answers
        setupItems.removeAll { $0.id == "personal-rules" }
        setupItems.insert(SetupItem(
            id: "personal-rules", name: "Personal rules", kind: .rules,
            location: "Made from your answers", supported: AITool.allCases, enabled: tools
        ), at: 0)
        record("Created your rules", files: AITool.allCases.filter(tools.contains).map(\.name), action: .firstSetup)
        section = MainSection.showsDiscover ? .discover : .setup
        openResults()
    }

    private func writeFirstRules(_ text: String, for tools: Set<AITool>) {
        do throws(ChangeProblem) {
            let change = try changer.apply(personalRules.actions(writing: text, for: tools), title: "Wrote your first rules", findingID: SavedChange.firstSetup)
            history.insert(HistoryEntry(change, home: home), at: 0)
            refresh()
            section = .checkup
            Task {
                // The results page would say there is nothing here.
                await refreshTask?.value
                withAnimation(.smooth) { openResults() }
            }
        } catch {
            changeProblem = error
        }
    }

    // MARK: Account

    func sendCode(to email: String) async throws(ServiceProblem) {
        if !isDemo { try await service.sendCode(to: email) }
    }

    func signIn(email: String, code: String) async throws(ServiceProblem) {
        if let scenario {
            accountEmail = email
            cloud = CloudStore(service: SampleBackupService(scenario: scenario, speed: speed), home: SampleBackup.home, account: nil)
        } else {
            try await service.signIn(email: email, code: code)
            useAccountHere()
        }
        await cloud?.load()
        // Someone with an empty Mac signs in to get the setup back.
        if stage == .summary, hasSetupInCloud { sheet = .restore(nil) }
    }

    func signOut() {
        if !isDemo { service.signOut() }
        forgetAccount()
    }

    private func forgetAccount() {
        accountEmail = nil
        cloud = nil
        if aiSource == .account { aiSource = .none }
    }

    // MARK: Backup

    /// Looks at the account again, and asks about a computer that wants to be let in.
    func checkCloud() async {
        guard let cloud else { return }
        await cloud.load()
        if cloud.problem == .signedOut, !isDemo { return forgetAccount() }
        if sheet == nil, stage == .main, let request = cloud.newRequest { sheet = .approve(request) }
    }

    func prepareBackup() async {
        await cloud?.prepare(scanned)
    }

    func backUp() async {
        guard let cloud else { return }
        // As it is now. The scan may be a while ago.
        await cloud.backUp(isDemo ? SampleBackup.scan : scanFiles())
        if cloud.recoveryCode != nil { sheet = .recoveryCode }
    }

    func restorePlan(for backup: BackupStatus.Saved) async throws(ServiceProblem) -> RestorePlan {
        guard let cloud else { throw .signedOut }
        return try await cloud.plan(for: backup.id, scan: isDemo ? SampleBackup.scan : scanFiles())
    }

    /// Brings over what the user chose. Returns what is left for them to do.
    func restore(_ plan: RestorePlan, chosen: Set<RestoreEntry.ID>, keys: [RestoreEntry.ID: [String: String]], from backup: BackupStatus.Saved) throws(ChangeProblem) -> [RestoreTodo] {
        let title = "Restored from \(backup.device)"
        if isDemo {
            foundTools = foundTools.isEmpty ? [.claude, .codex] : foundTools
            setupItems = SampleSetup.experienced
            hasRestored = true
            record(title, files: ["\(chosen.count) items"], action: .restore)
        } else {
            let actions = try plan.actions(for: chosen, keys: keys, home: home)
            if !actions.isEmpty {
                let change = try changer.apply(actions, title: title, findingID: SavedChange.restore)
                history.insert(HistoryEntry(change, home: home), at: 0)
                refresh()
            }
        }
        let programs = MacScanner(home: home.url).programs
        return plan.todos(after: chosen, keys: keys) { !isDemo && programs.isMissing($0) == true }
    }

    func finishRestore() {
        sheet = nil
        section = isDemo ? .setup : .checkup
        openResults()
    }

    // MARK: History

    func undo(_ entry: HistoryEntry) {
        guard let index = history.firstIndex(where: { $0.id == entry.id }), !entry.isUndone else { return }
        if case .files(let change) = entry.action {
            do throws(ChangeProblem) {
                let undone = try changer.undo(change)
                withAnimation(.smooth) {
                    history[index] = HistoryEntry(undone, home: home)
                    states[change.findingID] = .open
                }
                refresh()
            } catch {
                changeProblem = error
            }
            return
        }
        withAnimation(.smooth) {
            history[index].isUndone = true
            switch entry.action {
            case .files: break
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
