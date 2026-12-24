import SwiftUI

/// Lists everything that would leave this Mac. Whatever isn't ticked stays.
struct AIConfirmStep: View {
    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    /// The files to leave out. Everything else is sent.
    @State private var heldBack: Set<String> = []
    @State private var sendsSkills = true
    @State private var sendsServers = true
    @State private var opened: AssetKind?
    @State private var skills: [String] = []
    @State private var servers: [String] = []

    private static let sampleFiles = [
        "~/.claude/CLAUDE.md", "~/.codex/AGENTS.md",
        "~/Projects/newsletter/CLAUDE.md", "~/Projects/newsletter/AGENTS.md", "~/Projects/shop-site/CLAUDE.md"
    ]

    var body: some View {
        SheetFrame(title: "Send this?", subtitle: recipient) {
            // Above the files, where a long list can't push it out of sight.
            if chosen.isTooMuch {
                Label("Too much for one check. Turn some off.", systemImage: "exclamationmark.circle")
                    .foregroundStyle(.red)
            }
            Label("Keys and passwords we spot are removed first", systemImage: "eye.slash")
                .foregroundStyle(.secondary)
            VStack(alignment: .leading, spacing: 11) {
                ForEach(files, id: \.self) { file in
                    Toggle(isOn: Binding(get: { !heldBack.contains(file) }, set: { heldBack[contains: file] = !$0 })) {
                        Text(file)
                            .font(.code)
                            .lineLimit(1)
                            .truncationMode(.middle)
                    }
                    .help(file)
                }
            }
            if !skills.isEmpty { group(.skill, skills.count == 1 ? "Name and description of 1 skill" : "Names and descriptions of \(skills.count) skills", lines: skills, isOn: $sendsSkills) }
            if !servers.isEmpty { group(.mcp, servers.count == 1 ? "Command of 1 MCP server" : "Commands of \(servers.count) MCP servers", lines: servers, isOn: $sendsServers) }
        } actions: {
            Spacer()
            Button("Cancel", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
            Button("Send", action: send)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .disabled(store.isDemo ? heldBack.isSuperset(of: files) : chosen.isEmpty || chosen.isTooMuch)
                .accessibilityIdentifier("ai.start")
        }
        .onAppear(perform: listEverything)
    }

    private func group(_ kind: AssetKind, _ title: String, lines: [String], isOn: Binding<Bool>) -> some View {
        VStack(alignment: .leading, spacing: 9) {
            HStack {
                Toggle(title, isOn: isOn)
                    .accessibilityIdentifier("ai.include.\(kind.rawValue)")
                Spacer()
                Button(opened == kind ? "Hide" : "Show") {
                    withAnimation(.smooth(duration: 0.2)) { opened = opened == kind ? nil : kind }
                }
                .buttonStyle(.plain)
                .foregroundStyle(.tint)
                .accessibilityIdentifier("ai.show.\(kind.rawValue)")
            }
            if opened == kind {
                VStack(alignment: .leading, spacing: 6) {
                    ForEach(Array(lines.enumerated()), id: \.offset) { Text($1).lineLimit(3) }
                }
                .font(.code)
                .foregroundStyle(.secondary)
                .padding(12)
                .frame(maxWidth: .infinity, alignment: .leading)
                .card(10)
            }
        }
    }

    private var input: CheckInput { store.checkInput }

    private func listEverything() {
        skills = input.skills.map { skill in
            let about = SecretRemover.clean(skill.frontMatter.values["description"] ?? "")
            return about.isEmpty ? skill.name : "\(skill.name): \(about)"
        }
        servers = input.servers.map(CheckInput.line)
    }

    private var files: [String] {
        switch store.scenario {
        case nil: store.ruleFiles.map(\.path)
        case .experienced: Self.sampleFiles
        // People who are just starting out only have their personal rules.
        default: Array(Self.sampleFiles.prefix(2))
        }
    }

    private var chosen: CheckInput {
        CheckInput(files: input.files.filter { !heldBack.contains($0.path) }, skills: sendsSkills ? input.skills : [], servers: sendsServers ? input.servers : [])
    }

    private func send() {
        if store.isDemo { store.runSampleAICheck() } else { store.runAICheck(of: chosen) }
    }

    private var recipient: String {
        switch store.aiSource {
        case .apiKey(let provider): "It goes straight to \(provider.company), using your key."
        default: "It goes through AgenTidy’s server to OpenAI."
        }
    }
}
