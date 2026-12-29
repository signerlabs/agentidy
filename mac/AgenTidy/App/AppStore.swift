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
    /// What was seen of the files since all of them were last looked at.
    private var seen = SeenFiles()
    /// What the agents read of the rules and skills on this Mac, as the files are now. Nil until it is counted.
    private var pieces: [LoadPiece]?
    /// False from a scan until what it found has been counted.
    private var hasBaseline = false
    private var countTask: Task<Void, Never>?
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
    /// Whose model the AI check asks, with the user's own key.
    private(set) var aiProvider: APIProvider?
    /// The providers there is a key for on this Mac.
    private(set) var savedKeys: [APIProvider] = []
    private(set) var isRunningAICheck = false
    private(set) var hasRunAICheck = false
    /// How many problems the last AI check added.
    private(set) var newFromAI = 0
    /// What the last AI check spent on the user's key, in tokens. Nil where that isn't known.
    private(set) var aiCheckTokens: Int?
    /// What the agents read when the checkup began.
    private(set) var baseline: [ContextLoad] = []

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

    /// What the agents read now. One problem's fix can be left out, to show what that fix does.
    func loads(without findingID: Finding.ID? = nil) -> [ContextLoad] {
        guard isDemo else {
            // Counted from the files as they are. Without a fix is as it was before that fix.
            let loads = pieces?.loads ?? []
            guard let findingID, let made = madeEffect(of: findingID) else { return loads }
            let back = made.changes.map { ContextLoad(tool: $0.tool, scope: $0.scope, tokens: -$0.tokens, isEstimate: $0.isEstimate) }
            return loads.applying(back).filter { $0.tokens > 0 }
        }
        // A sample has no files: as it was at the scan, with every fix made since.
        return history
            .filter { !$0.isUndone && (findingID == nil || $0.findingID != findingID) }
            .compactMap(\.effect)
            .reduce(baseline) { $0.applying($1.changes) }
    }

    /// What fixing a problem did to what the agents read, counted once the fix was made. Nil while
    /// the problem is open, and where nothing that is counted changed.
    func madeEffect(of findingID: Finding.ID) -> ContextEffect? {
        guard case .fixed = states[findingID] else { return nil }
        return history.first { $0.findingID == findingID && !$0.isUndone }?.effect
    }

    /// The numbers as the user gets them. On this Mac all of them are estimates. In a sample, a key
    /// stands for a count by the maker of the agent's models.
    func shown(_ loads: [ContextLoad]) -> [ContextLoad] {
        loads.map { isDemo && aiProvider == $0.tool.provider ? $0 : $0.estimated }
    }

    func shown(_ effect: ContextEffect) -> ContextEffect {
        ContextEffect(changes: shown(effect.changes), gain: effect.gain, note: effect.note)
    }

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
        countTask?.cancel()
        scanned = ScanResult()
        seen = SeenFiles()
        pieces = nil
        hasBaseline = false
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
        aiProvider = nil
        savedKeys = []
        isRunningAICheck = false
        hasRunAICheck = false
        newFromAI = 0
        aiCheckTokens = nil
        baseline = []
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
        updateKeys()
        history = changer.load().map { HistoryEntry($0, home: home) }
    }

    private func useAccountHere() {
        accountEmail = service.email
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
        pieces = nil
        hasBaseline = false
        count()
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
            let kept = findings.compactMap { old -> Finding? in
                let new = fresh.firstIndex { $0.id == old.id }.map { fresh.remove(at: $0) }
                if old.needsAI || state(of: old) != .open { return old }
                guard var new else { return nil }
                // What a fix would do stays on screen until it is worked out again.
                for (index, option) in new.options.enumerated() {
                    new.options[index].effect = old.options.first { $0.id == option.id && $0.changes == option.changes }?.effect
                }
                return new
            }
            withAnimation(.smooth) { findings = kept + fresh }
            // The user is looking at them, so a reminder would come too late.
            KnownFindings(home: home).save(result.findings)
            if let checkupTab, findings(in: checkupTab).isEmpty { closeReview() }
            count()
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
                baseline = SampleLoads.experienced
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

    private func updateKeys() {
        savedKeys = apiKeys.providers
        aiProvider = apiKeys.current
    }

    /// Asks the provider whether the key works before it is kept.
    func addKey(_ key: String, for provider: APIProvider) async throws(ServiceProblem) {
        if !isDemo {
            do throws(ProviderProblem) { try await ProviderService(call: call(to: provider), key: key).checkKey() } catch { throw ServiceProblem(error, from: provider) }
            apiKeys.save(key, for: provider)
            updateKeys()
        }
        aiProvider = provider
    }

    func useKey(for provider: APIProvider) {
        if !isDemo { apiKeys.use(provider) }
        aiProvider = provider
    }

    func removeKey(for provider: APIProvider) {
        apiKeys.remove(provider)
        updateKeys()
    }

    private func call(to provider: APIProvider) -> ProviderCall {
        ProviderCall(provider: provider, server: UserDefaults.standard.string(forKey: "atProvider").flatMap(URL.init))
    }

    /// Asks AI about what the user agreed to send, and shows what comes back.
    func runAICheck(of input: CheckInput) {
        guard let provider = aiProvider else { return }
        showAICheck()
        checkTask?.cancel()
        checkTask = Task {
            // As they are now. The scan may be a while ago.
            let input = await input.cleaned()
            do throws(ServiceProblem) {
                let (problems, tokens) = try await ask(provider, about: input)
                if Task.isCancelled { return }
                finishAICheck(with: problems.compactMap { Finding($0, input: input, home: home) }, tokens: tokens)
            } catch {
                if Task.isCancelled { return }
                withAnimation(.smooth) {
                    isRunningAICheck = false
                    aiProblem = error
                }
            }
        }
    }

    private func ask(_ provider: APIProvider, about input: CheckInput) async throws(ServiceProblem) -> ([CheckAnswer.Problem], tokens: Int?) {
        guard let key = apiKeys[provider] else {
            removeKey(for: provider)
            throw .noKey(provider)
        }
        await refreshGuidance()
        let service = ProviderService(call: call(to: provider), key: key)
        do throws(ProviderProblem) {
            return (try await service.check(input, guidance: guidance.current), await service.spending.tokens)
        } catch {
            throw ServiceProblem(error, from: provider)
        }
    }

    private func finishAICheck(with found: [Finding], tokens: Int?) {
        let own = findings.filter { !$0.needsAI }
        // The scan may have noticed the same thing already.
        let new = found.filter { finding in !own.contains(where: finding.repeats) }
        withAnimation(.smooth) {
            isRunningAICheck = false
            findings = own + new
            newFromAI = new.count
            aiCheckTokens = tokens
            hasRunAICheck = true
        }
        if let pieces {
            countTask?.cancel()
            countTask = Task { await planFixes(from: pieces) }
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
                aiCheckTokens = SampleLoads.checkTokens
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
    /// The sheet can stay to show how it turned out, unless nothing could be done. What went wrong is then
    /// for the sheet to say.
    @discardableResult
    func fix(_ choices: [(finding: Finding, option: FixOption)], closingSheet: Bool = true) -> ChangeProblem? {
        var problems: [ChangeProblem] = []
        for (finding, option) in choices {
            do { try change(option, for: finding) } catch { problems.append(error) }
        }
        let problem = problems.first.map { choices.count == 1 ? $0 : .someLeft(problems.count, of: choices.count, because: $0) }
        let staysOpen = !closingSheet && problems.count < choices.count
        if !staysOpen {
            sheet = nil
            if let problem { changeProblem = problem }
        }
        if checkupTab != nil { selectNextOpenFinding() }
        return staysOpen ? problem : nil
    }

    /// Changes the files on this Mac, or only the picture of them in a sample.
    private func change(_ option: FixOption, for finding: Finding) throws(ChangeProblem) {
        let title = "Fixed “\(finding.title)”"
        if isDemo {
            record(title, files: option.changes.map(\.path), action: .finding(finding.id), effect: option.effect)
        } else {
            try make(option.changes.compactMap(\.action), title: title, findingID: finding.id, planned: option.effect)
        }
        withAnimation(.smooth) { states[finding.id] = .fixed(optionID: option.id) }
    }

    /// Changes the files, and notes what that did to what the agents read.
    private func make(_ actions: [FileAction], title: String, findingID: String, planned: ContextEffect? = nil) throws(ChangeProblem) {
        var change = try changer.apply(actions, title: title, findingID: findingID)
        // Counted again from the files, to stand next to what was planned.
        change.effect = recount(at: actions.map(\.url)).flatMap { ContextEffect(of: actions, from: $0.before, to: $0.now, in: [counted]) }
        change.planned = planned
        if change.effect != nil || planned != nil { changer.note(change) }
        history.insert(HistoryEntry(change, home: home), at: 0)
        refresh()
    }

    // MARK: What the agents read

    /// This Mac's home folder, with what was seen of its files before.
    private var counted: HomeFolder {
        var home = home
        home.seen = seen
        return home
    }

    /// Counts what the agents read, then what every open fix would do to that. Called when all the
    /// files have just been looked at again, so nothing that was seen of them before is used.
    private func count() {
        countTask?.cancel()
        seen = SeenFiles()
        let home = counted, scan = scanned
        countTask = Task {
            let pieces = await Task.detached { LoadCounter(home: home, scan: MacScanner(home: home).rulesAndSkills(like: scan)).pieces() }.value
            if Task.isCancelled { return }
            self.pieces = pieces
            if !hasBaseline {
                baseline = pieces.loads
                hasBaseline = true
            }
            await planFixes(from: pieces)
        }
    }

    /// Works out what each fix that is still open would do to what the agents read.
    private func planFixes(from pieces: [LoadPiece]) async {
        let home = counted, scan = scanned
        let open = findings.filter { state(of: $0) == .open }.flatMap { finding in finding.options.map { (finding: finding.id, option: $0) } }
        let effects = await Task.detached {
            let counter = LoadCounter(home: home, scan: MacScanner(home: home).rulesAndSkills(like: scan))
            return open.map { counter.effect(of: $0.option.changes.compactMap(\.action), on: pieces) }
        }.value
        if Task.isCancelled { return }
        for (planned, effect) in zip(open, effects) {
            guard let finding = findings.firstIndex(where: { $0.id == planned.finding }),
                  let option = findings[finding].options.firstIndex(where: { $0.id == planned.option.id && $0.changes == planned.option.changes })
            else { continue }
            findings[finding].options[option].effect = effect
        }
    }

    /// Counts again once files have changed at these places, looking at nothing else anew. Returns what
    /// the agents read before and what they read now. Nil when it hadn't been counted before.
    private func recount(at urls: [URL]) -> (before: [LoadPiece], now: [LoadPiece])? {
        // What is being worked out right now is about the files as they were.
        countTask?.cancel()
        let home = counted.forgetting(urls)
        seen = home.seen ?? seen
        guard let before = pieces else { return nil }
        let now = LoadCounter(home: home, scan: MacScanner(home: home).rulesAndSkills(like: scanned)).pieces()
        pieces = now
        return (before, now)
    }

    /// What several fixes would do, made one after the other: each one's share, and all of them
    /// together. One can change what another does, so they are counted in that order and not added up.
    func effects(of options: [FixOption]) async -> (each: [ContextEffect?], joint: ContextEffect?) {
        guard !isDemo, let pieces else { return (options.map(\.effect), .joining(options.compactMap(\.effect))) }
        let home = counted, scan = scanned, changes = options.map { $0.changes.compactMap(\.action) }
        return await Task.detached {
            LoadCounter(home: home, scan: MacScanner(home: home).rulesAndSkills(like: scan)).effects(of: changes, on: pieces)
        }.value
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
            try make(personalRules.actions(writing: text, for: tools), title: "Wrote your first rules", findingID: SavedChange.firstSetup)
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
            if !actions.isEmpty { try make(actions, title: title, findingID: SavedChange.restore) }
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
                _ = recount(at: change.steps.map(\.url))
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

    private func record(_ title: String, files: [String], action: HistoryEntry.Action, effect: ContextEffect? = nil) {
        history.insert(HistoryEntry(date: .now, title: title, files: files, action: action, effect: effect, planned: effect.map(shown)), at: 0)
    }

    private func pause(_ seconds: Double) async {
        try? await Task.sleep(for: .seconds(seconds * speed))
    }
}
