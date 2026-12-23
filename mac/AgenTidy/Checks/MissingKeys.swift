import Foundation

nonisolated extension SetupChecker {
    /// MCP servers that are on and wait for a key nobody has filled in.
    func missingKeys() -> [Finding] {
        let claude = ClaudeSettings(home: home, folders: folders)
        let servers = scan.servers.filter { server in
            guard server.isOn, server.agent != .claude || claude.uses(server), server.agent != .codex || isTrusted(server) else { return false }
            let program = server.command.map(Self.program) ?? ""
            // Can't start anyway, or gets its keys from another program.
            return server.command.flatMap(programs.isMissing) != true && !["op", "doppler", "dotenv", "infisical", "aws-vault", "direnv", "mise", "varlock"].contains(program)
        }
        return servers.flatMap { examples(in: $0, claude) } + unsetVariables(of: servers, claude)
    }

    /// Codex leaves a project's own settings alone until the user trusts the project.
    private func isTrusted(_ server: MCPServer) -> Bool {
        guard let project = server.project else { return true }
        return TOMLText(lines(of: home[".codex/config.toml"]).joined(separator: "\n")).entries.contains { entry in
            entry.key == "trust_level" && entry.string == "trusted" && entry.table.count == 2 && entry.table[0] == "projects" && (entry.table[1] + "/").hasPrefix(project + "/")
        }
    }

    private static func program(_ command: String) -> String { command.split(separator: "/").last.map(String.init) ?? command }

    // MARK: Examples from the docs

    /// Places for a key that are still empty, or still hold what the docs put there.
    private func examples(in server: MCPServer, _ claude: ClaudeSettings) -> [Finding] {
        (server.agent == .codex ? ["env", "http_headers"] : ["env", "headers"]).flatMap { table in
            (server.table[table] as? [String: Any] ?? [:]).sorted { $0.key < $1.key }.compactMap { name, value -> Finding? in
                guard let value = value as? String, isKey(name), let start = Self.startOfExample(value) else { return nil }
                // Left empty on purpose, so that a server uses the user's plan and not their key.
                if value.isEmpty, isReserved(name) { return nil }

                let isShared = isInRepository(server)
                let changes = isShared
                    ? moving(name, in: table, of: server, start: start, claude)
                    : filling(name, in: table, of: server, with: start + FixInput.mark, instead: value).map { [$0] }
                let options = [changes.map { FixOption(id: "add", title: "Add the key", changes: $0, input: FixInput(name: name)) }, ServerSwitch.option(turningOff: [server])].compactMap { $0 }
                guard !options.isEmpty else { return nil }
                let quote = server.agent == .codex ? "\(name) = \"\(value)\"" : "\"\(name)\": \"\(value)\""
                let project = server.path == "~/.claude.json" ? server.project : nil
                return Finding(
                    id: (["missing-key", server.path] + [project].compactMap { $0 } + [server.name, name]).joined(separator: ":"),
                    group: .broken, kind: .mcp, tools: [server.agent], title: "\(server.name) is missing its key",
                    evidence: [Evidence(tool: server.agent, path: server.path, line: line(of: server, with: [name, value]), quote: quote)],
                    why: (value.count == start.count ? "The place for the key is still empty." : "There’s still an example where the key belongs.")
                        + (isShared && changes != nil ? " Yours goes into your own settings, as others may get a copy of this file." : ""),
                    sourceTitle: "\(server.agent.name) docs", sourceURL: Self.serverDocs[server.agent], isClearCut: false, options: options
                )
            }
        }
    }

    /// What stands before the example, such as "Bearer ". Nil for anything that may be a real key.
    private static func startOfExample(_ value: String) -> String? {
        let start = value.prefixMatch(of: /(?i)(?:bearer|basic|token)\s+/).map { String($0.0) } ?? ""
        let rest = String(value.dropFirst(start.count)).trimmingCharacters(in: .whitespaces)
        let isExample = rest.isEmpty
            // <token>, [your key]
            || rest.wholeMatch(of: /<[^<>]+>|\[(?i:your|insert|enter|paste|add|api|token|key)[^\[\]]*\]/) != nil
            // YOUR_API_KEY, paste-token-here
            || rest.wholeMatch(of: /(?i)your[\-_ ].*|your(?:api)?(?:key|token|secret)(?:here)?|(?:insert|enter|paste|replace|put|add)[\-_ ].*(?:key|token|secret|here|with|your).*|.*[\-_ ]here/) != nil
            // xxx, sk-xxxx, ghp_..., ***
            || rest.wholeMatch(of: /(?i)(?:[a-z0-9]{1,8}[\-_])*(?:x{3,}|\.{3,}|\u{2026}|\*{3,})/) != nil
            || rest.wholeMatch(of: /(?i)(?:change|replace)[\-_ ]?(?:me|this)|place[\-_ ]?holder|todo|tbd/) != nil
        return isExample ? start : nil
    }

    private func isKey(_ name: String) -> Bool { name.contains(/(?i)(?:key|token|secret|password|passwd)$|[_\-]pat$|^(?:proxy-)?authorization$/) }

    /// Puts the key where the example is.
    private func filling(_ name: String, in table: String, of server: MCPServer, with new: String, instead old: String) -> FileChange? {
        let lines = lines(of: server.url), edits: [LineEdit]
        if server.agent == .codex {
            let text = TOMLText(lines.joined(separator: "\n")), own = ["mcp_servers", server.name]
            let places = text.entries.filter { ($0.table == own + [table] && $0.key == name) || ($0.table == own && $0.key == table) }.compactMap { entry -> (Int, Range<String.Index>)? in
                let line = lines[entry.line - 1]
                let values = line.matches(of: /([\w\-]+|"[^"]*"|'[^']*')\s*=\s*("[^"]*"|'[^']*')/).filter { Self.unquoted($0.1) == name && Self.unquoted($0.2) == old }
                return values.count == 1 ? (entry.line, values[0].2.startIndex..<values[0].2.endIndex) : nil
            }
            guard places.count == 1 else { return nil }
            let line = lines[places[0].0 - 1]
            edits = [LineEdit(line: places[0].0, removed: [line], added: [line.replacingCharacters(in: places[0].1, with: "\"\(new)\"")], in: lines)]
        } else {
            let place = server.path == "~/.claude.json" ? server.project.map { ["projects", $0] } ?? [] : []
            guard let found = setting(place + ["mcpServers", server.name, table, name], to: new, in: server.url) else { return nil }
            edits = found
        }
        return change(server.path, server.url, edits, example: old)
    }

    /// A shared file only gets the name of a variable. The key goes into the user's own settings.
    private func moving(_ name: String, in table: String, of server: MCPServer, start: String, _ claude: ClaudeSettings) -> [FileChange]? {
        guard server.agent == .claude else { return nil }
        let variable = table == "env" ? name : server.name.uppercased().replacing(/[^A-Z0-9]+/, with: "_") + "_TOKEN"
        guard variable.wholeMatch(of: /[A-Z][A-Z0-9_]*/) != nil, !isReserved(variable) else { return nil }
        // The same name may stand for something else.
        let shell = VariableFinder(home: home)
        guard shell.seesAll, !shell.names.contains(variable), !claude.variables.contains(variable) else { return nil }
        guard let old = (server.table[table] as? [String: Any])?[name] as? String,
              let file = filling(name, in: table, of: server, with: start + "${\(variable)}", instead: old), let settings = settingForClaude(variable, isKey: true)
        else { return nil }
        return [file, settings]
    }

    /// In a repository, and not kept out of it.
    private func isInRepository(_ server: MCPServer) -> Bool {
        guard let project = server.project, server.path != "~/.claude.json" else { return false }
        let parents = home.folders(downTo: URL(filePath: project)), name = [.claude: ".mcp.json", .codex: ".codex", .gemini: ".agents"][server.agent]!
        guard let top = parents.firstIndex(where: { home.exists($0.appending(path: ".git")) }) else { return false }
        return !parents[top...].contains { home.text(of: $0.appending(path: ".gitignore"))?.contains(name) == true }
    }

    // MARK: Variables

    /// One place that names a variable.
    private struct Reference {
        let name: String
        let quote: String
        let server: MCPServer
    }

    /// Variables that nothing on this Mac sets, with every server that asks for them.
    private func unsetVariables(of servers: [MCPServer], _ claude: ClaudeSettings) -> [Finding] {
        let references = servers.flatMap(references)
        guard !references.isEmpty else { return [] }
        let shell = VariableFinder(home: home)
        guard shell.seesAll else { return [] }
        // Codex leaves names of its own out of this file.
        let file = VariableFinder.names(in: lines(of: home[".codex/.env"]).joined(separator: "\n")).filter { !$0.hasPrefix("CODEX_") }
        let known: [AITool: Set<String>] = [.claude: shell.names.union(claude.variables), .codex: shell.names.union(file)]

        return [AITool.claude, .codex].flatMap { agent -> [Finding] in
            let unset = references.filter { $0.server.agent == agent && known[agent]?.contains($0.name) == false }
            return Dictionary(grouping: unset, by: \.name).sorted { $0.key < $1.key }.compactMap { name, places in
                let servers = places.map(\.server).reduce(into: [MCPServer]()) { if !$0.contains($1) { $0.append($1) } }, isKey = isKey(name)
                let add = agent == .claude ? settingForClaude(name, isKey: isKey) : settingForCodex(name, isKey: isKey)
                let options = [add.map { FixOption(id: "add", title: isKey ? "Add the key" : "Add the value", changes: [$0], input: FixInput(name: name)) }, ServerSwitch.option(turningOff: servers)].compactMap { $0 }
                guard !options.isEmpty else { return nil }
                let what = isKey ? "key" : "setting"
                return Finding(
                    id: "missing-key:\(agent.rawValue):\(name)", group: .broken, kind: .mcp, tools: [agent],
                    title: servers.count == 1 ? "\(servers[0].name) is missing \(isKey ? "its key" : "a setting")" : "\(servers.count) servers are missing a \(what)",
                    evidence: places.map { Evidence(tool: agent, path: $0.server.path, line: line(of: $0.server, with: [name]), quote: $0.quote) }.reduce(into: []) { if !$0.contains($1) { $0.append($1) } },
                    why: "\(servers.count == 1 ? "It asks" : "They ask") for \(name), and nothing on this Mac sets that.",
                    sourceTitle: "\(agent.name) docs", sourceURL: Self.serverDocs[agent], isClearCut: false, options: options
                )
            }
        }
    }

    private func references(in server: MCPServer) -> [Reference] {
        let table = server.table
        switch server.agent {
        case .gemini: return []
        case .codex:
            let own = table["env"] as? [String: Any] ?? [:]
            var found: [Reference] = []
            if let name = table["bearer_token_env_var"] as? String { found.append(Reference(name: name, quote: "bearer_token_env_var = \"\(name)\"", server: server)) }
            for (header, name) in (table["env_http_headers"] as? [String: Any] ?? [:]).sorted(by: { $0.key < $1.key }) {
                if let name = name as? String { found.append(Reference(name: name, quote: "\(header) = \"\(name)\"", server: server)) }
            }
            for item in table["env_vars"] as? [Any] ?? [] {
                let details = item as? [String: Any]
                guard let name = item as? String ?? details?["name"] as? String, details?["source"] as? String != "remote" else { continue }
                // A server may do well without the others it could be given.
                if isKey(name), own[name] == nil { found.append(Reference(name: name, quote: "env_vars: \(name)", server: server)) }
            }
            return found.filter { !$0.name.isEmpty }
        case .claude:
            let own = table["env"] as? [String: Any] ?? [:]
            var found = ["command", "url"].compactMap { table[$0] as? String }.flatMap { references(in: $0, of: server) }
            // A shell fills in variables of its own.
            if !["sh", "bash", "zsh"].contains(Self.program(server.command ?? "")) {
                found += (table["args"] as? [Any] ?? []).compactMap { $0 as? String }.flatMap { references(in: $0, of: server) }
            }
            // The server gets these with the rest of its settings, and can fill them in itself.
            found.removeAll { own[$0.name] != nil }
            for values in [own, table["headers"] as? [String: Any] ?? [:]] {
                for (key, value) in values.sorted(by: { $0.key < $1.key }) { found += references(in: value as? String ?? "", of: server, key: key) }
            }
            return found
        }
    }

    /// `${NAME}` without a value to fall back on.
    private func references(in text: String, of server: MCPServer, key: String? = nil) -> [Reference] {
        text.matches(of: /\$\{([A-Z][A-Z0-9_]*)\}/).map { String($0.1) }.filter { !$0.hasPrefix("CLAUDE_") && !Self.usual.contains($0) }.map { name in
            // Anything else in there may be private.
            let isPlain = text.replacing("${\(name)}", with: "").wholeMatch(of: /(?i)(?:bearer|basic|token)?\s*/) != nil
            return Reference(name: name, quote: key != nil && isPlain ? "\"\(key!)\": \"\(text)\"" : "${\(name)}", server: server)
        }
    }

    /// Set on every Mac.
    private static var usual: [String] { ["HOME", "USER", "LOGNAME", "SHELL", "PATH", "PWD", "OLDPWD", "TMPDIR", "LANG", "TERM", "HOSTNAME"] }

    /// Names that mean something to Claude Code itself. It doesn't send them to servers, and setting them would change more than one server.
    private func isReserved(_ name: String) -> Bool {
        name.contains(/^(?:ANTHROPIC|CLAUDE|AWS|AZURE|CLOUDSDK|VERTEX|CLOUD_ML|OTEL|DISABLE|BASH)_|_PROXY$|^(?:NPM_TOKEN|NODE_OPTIONS|NODE_EXTRA_CA_CERTS|GOOGLE_APPLICATION_CREDENTIALS)$/) || Self.usual.contains(name)
    }

    // MARK: Changes

    /// Claude Code hands these to everything it starts.
    private func settingForClaude(_ name: String, isKey: Bool) -> FileChange? {
        guard !isReserved(name) else { return nil }
        let place = home[".claude/settings.json"], file = place.resolvingSymlinksInPath(), path = home.shortPath(place)
        guard home.deadTarget(of: place) == nil else { return nil }
        if home.exists(file) { return setting(["env", name], to: FixInput.mark, in: file).map { change(path, file, $0, isKey: isKey) } }
        guard var text = JSONText("{}\n"), text.set(["env", name], to: FixInput.mark) else { return nil }
        return creating(path, file, text.text, isKey: isKey)
    }

    private func settingForCodex(_ name: String, isKey: Bool) -> FileChange? {
        guard !name.hasPrefix("CODEX_"), name.wholeMatch(of: /[A-Za-z_]\w*/) != nil else { return nil }
        let place = home[".codex/.env"], file = place.resolvingSymlinksInPath(), path = home.shortPath(place), line = "\(name)='\(FixInput.mark)'"
        guard home.deadTarget(of: place) == nil else { return nil }
        guard home.exists(file) else { return creating(path, file, line + "\n", isKey: isKey) }
        guard let text = TextFile(file)?.text else { return nil }
        // Before the empty text after the last line break, or after a last line without one.
        let lines = TextLines(text).lines
        return change(path, file, [LineEdit(line: lines.last == "" ? lines.count : lines.count + 1, removed: [], added: [line], in: lines)], isKey: isKey)
    }

    private func setting(_ place: [String], to value: String, in file: URL) -> [LineEdit]? {
        guard let old = TextFile(file)?.text, var text = JSONText(old), text.set(place, to: value) else { return nil }
        return LineEdit.edits(from: TextLines(old).lines, to: TextLines(text.text).lines)
    }

    private func creating(_ path: String, _ file: URL, _ text: String, isKey: Bool) -> FileChange {
        let lines = TextLines(text).lines.dropLast()
        return FileChange(path: path, lines: lines.enumerated().map { DiffLine(id: $0, kind: .added, text: Self.shown($1, isKey: isKey)) }, action: .create(file, text))
    }

    private func change(_ path: String, _ file: URL, _ edits: [LineEdit], example: String = "", isKey: Bool = true) -> FileChange {
        FileChange(path: path, url: file, edits: edits) { Self.shown($0, example: example, isKey: isKey) }
    }

    /// How a line looks on screen: with words where the key will be, and with the example, but without any real key.
    private static func shown(_ line: String, example: String = "", isKey: Bool) -> String {
        let line = line.replacing(FixInput.mark, with: isKey ? "your key" : "your value")
        guard !example.isEmpty, let range = ["\"\(example)\"", "'\(example)'"].lazy.compactMap({ line.range(of: $0) }).first else { return SecretRemover.mask(line) }
        return SecretRemover.mask(String(line[..<range.lowerBound])) + line[range] + SecretRemover.mask(String(line[range.upperBound...]))
    }

    private static func unquoted(_ text: Substring) -> String { ["\"", "'"].contains(text.first) ? String(text.dropFirst().dropLast()) : String(text) }

    /// Where these words stand in the server's settings.
    private func line(of server: MCPServer, with words: [String]) -> Int? {
        let lines = lines(of: server.url)
        return ServerSwitch.start(of: server, in: lines).flatMap { start in lines[start...].firstIndex { line in words.allSatisfy { $0.isEmpty || line.contains($0) } } }.map { $0 + 1 }
    }
}
