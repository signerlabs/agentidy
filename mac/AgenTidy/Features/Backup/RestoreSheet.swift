import SwiftUI

/// Brings a backup to this Mac: let in, choose, restore, then what is left to do.
struct RestoreSheet: View {
    /// Nil for the newest one.
    let chosenBackup: BackupStatus.Saved?

    private enum Phase { case loading, approval, choose, working, done }

    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    @State private var phase = Phase.loading
    @State private var plan: RestorePlan?
    @State private var chosen: Set<RestoreEntry.ID> = []
    @State private var keys: [RestoreEntry.ID: [String: String]] = [:]
    @State private var todos: [RestoreTodo] = []
    @State private var problem: String?

    private var backup: BackupStatus.Saved? { chosenBackup ?? store.cloud?.latest }
    private var source: String { backup?.device ?? "your other computer" }

    var body: some View {
        switch phase {
        case .loading: waiting("Getting your setup…").task(load)
        case .approval: ApprovalStep(source: source, finish: { phase = .loading })
        case .choose: chooseStep
        case .working: waiting("Restoring…")
        case .done: doneStep
        }
    }

    // MARK: Loading

    private func waiting(_ title: String) -> some View {
        VStack(spacing: Metrics.medium) {
            if let problem {
                Text(problem)
                    .multilineTextAlignment(.center)
                    .accessibilityIdentifier("restore.problem")
                HStack(spacing: Metrics.small) {
                    Button("Cancel", role: .cancel) { dismiss() }
                        .buttonStyle(.pill(.quiet))
                        .keyboardShortcut(.cancelAction)
                    Button("Try Again") { Task { await load() } }
                        .buttonStyle(.pill(.primary))
                        .accessibilityIdentifier("restore.retry")
                }
            } else {
                ProgressView()
                Text(title)
                    .font(.sectionTitle)
            }
        }
        .font(.content)
        .padding(28)
        .frame(width: 580, height: 260)
        .background(Color(.panel))
    }

    @Sendable
    private func load() async {
        problem = nil
        guard let cloud = store.cloud else { return dismiss() }
        await cloud.load()
        if let failure = cloud.problem { return problem = failure.message }
        if cloud.needsApproval { return phase = .approval }
        guard let backup else { return problem = "There’s no backup in your account yet." }
        do throws(ServiceProblem) {
            let plan = try await store.restorePlan(for: backup)
            self.plan = plan
            chosen = Set(plan.entries.filter { $0.canRestore && $0.state == .new }.map(\.id))
            phase = .choose
        } catch {
            if error == .notApproved { phase = .approval } else { problem = error.message }
        }
    }

    // MARK: Choosing

    private var chooseStep: some View {
        let entries = plan?.entries ?? []
        let same = entries.count { $0.state == .same }
        let plugins = entries.count { $0.item.kind == .plugin && $0.state == .new }
        return SheetFrame(title: entries.contains(where: \.canRestore) ? "Restore your setup?" : "Nothing to restore", subtitle: subtitle) {
            let servers = entries.filter { $0.item.kind == .mcp && $0.canRestore }
            ForEach([AssetKind.rules, .skill]) { kind in
                let entries = entries.filter { $0.item.kind == kind && $0.canRestore }
                if !entries.isEmpty {
                    group(kind.pluralName) {
                        ForEach(entries) { row($0) }
                    }
                }
            }
            if !servers.isEmpty {
                group("MCP servers", detail: "These run on this Mac. Leave out what you don’t recognize.") {
                    ForEach(servers) { row($0) }
                }
            }
            if same > 0 {
                Label(same == 1 ? "1 is already here" : "\(same) are already here", systemImage: "checkmark")
                    .foregroundStyle(.secondary)
            }
            if plugins > 0 {
                Label(plugins == 1 ? "1 plugin comes after this, from its own maker" : "\(plugins) plugins come after this, from their own makers", systemImage: "puzzlepiece.extension")
                    .foregroundStyle(.secondary)
            }
            if let problem {
                Label(problem, systemImage: "exclamationmark.circle")
                    .foregroundStyle(.red)
                    .fixedSize(horizontal: false, vertical: true)
            }
        } actions: {
            Label("Undo anytime", systemImage: "arrow.uturn.backward")
                .foregroundStyle(.secondary)
            Spacer()
            Button("Not Now", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
            Button(entries.contains(where: \.canRestore) ? "Restore \(chosen.count)" : "Continue", action: restore)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .disabled(chosen.isEmpty && entries.contains(where: \.canRestore))
                .accessibilityIdentifier("restore.confirm")
        }
    }

    private var subtitle: String {
        guard let backup else { return "" }
        return "From \(backup.device), \(backup.date.formatted(.dateTime.month(.wide).day().hour().minute())). What’s already on this Mac stays unless you tick it."
    }

    private func group(_ title: String, detail: String? = nil, @ViewBuilder content: () -> some View) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            VStack(alignment: .leading, spacing: 2) {
                Text(title)
                    .font(.itemTitle)
                    .accessibilityAddTraits(.isHeader)
                if let detail {
                    Text(detail)
                        .foregroundStyle(.secondary)
                }
            }
            content()
        }
        .padding(.bottom, Metrics.small)
    }

    private func row(_ entry: RestoreEntry) -> some View {
        RestoreRow(entry: entry, isOn: $chosen[contains: entry.id], keys: Binding { keys[entry.id] ?? [:] } set: { keys[entry.id] = $0 })
    }

    private func restore() {
        guard let plan, let backup else { return }
        problem = nil
        phase = .working
        Task {
            // Long enough to see that something happens.
            try? await Task.sleep(for: .seconds(0.6))
            do throws(ChangeProblem) {
                todos = try store.restore(plan, chosen: chosen, keys: keys, from: backup)
                phase = .done
            } catch {
                problem = "\(error.title). \(error.message)"
                phase = .choose
            }
        }
    }

    // MARK: Done

    private var doneStep: some View {
        SheetFrame(title: "Your setup is here", subtitle: "\(agents) should use it from your next conversation. You can undo this in History.") {
            if !todos.isEmpty {
                Text("Still to do")
                    .font(.itemTitle)
                ForEach(todos) { RestoreTodoRow(todo: $0) }
            }
        } actions: {
            Spacer()
            Button("Done", action: store.finishRestore)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .accessibilityIdentifier("restore.done")
        }
    }

    /// The ones that got something, and are here to use it.
    private var agents: String {
        let restored = Set((plan?.entries ?? []).filter { chosen.contains($0.id) && $0.hasAgent }.flatMap(\.item.agents))
        return restored.isEmpty ? "Your agents" : AITool.allCases.filter(restored.contains).map(\.name).formatted()
    }
}
