import Foundation

nonisolated extension SetupChecker {
    /// Antigravity skips a file in a rules folder that doesn't say when it applies, without a word.
    func skippedGeminiRules() -> [Finding] {
        // Gemini CLI doesn't know these folders.
        guard let installs = scan.installs[.gemini], installs.contains(where: { $0.place == .desktop }) || programs.find("agy") != nil else { return [] }
        var seen = Set<String>()
        let tops = [home[".gemini/config"]] + scan.projects.flatMap { repository(of: $0) }.map { $0.appending(path: ".agents") }
        let skipped = tops.flatMap { top -> [SkippedRule] in
            // A list next to the folder can leave files out on purpose.
            let list = home.text(of: top.appending(path: "rules.json")) ?? ""
            return home.children(of: top.appending(path: "rules")).compactMap { file in
                let name = file.deletingPathExtension().lastPathComponent
                guard file.pathExtension == "md", !["AGENTS", "GEMINI", "README"].contains(name.uppercased()), !list.contains(name) else { return nil }
                return seen.insert(file.resolvingSymlinksInPath().path).inserted ? skippedRule(at: file) : nil
            }
        }
        if skipped.count > 3 { return [finding(skipped, id: "skipped-rules", title: "Gemini skips \(skipped.count) rule files", fix: "Fix all \(skipped.count)")] }
        return skipped.map { finding([$0], id: "skipped-rule:\($0.change.path)", title: "Gemini skips the rules in \($0.name)", fix: $0.fix) }
    }

    /// The folders Codex and Antigravity look in: up to the top of the repository, or only this one when there is none.
    func repository(of project: URL) -> ArraySlice<URL> {
        let parents = home.folders(downTo: project)
        return parents[(parents.firstIndex { home.exists($0.appending(path: ".git")) } ?? parents.count - 1)...]
    }

    private func finding(_ rules: [SkippedRule], id: String, title: String, fix: String) -> Finding {
        Finding(
            id: id, group: .broken, kind: .rules, tools: [.gemini], title: title, evidence: rules.map(\.evidence),
            why: rules.count == 1 ? rules[0].why : "Files in a rules folder have to say when they apply. These don’t, so Gemini never sees them.",
            sourceTitle: "Antigravity docs", sourceURL: URL(string: "https://antigravity.google/docs/rules#yaml-frontmatter-and-activation-modes"),
            isClearCut: rules.allSatisfy(\.isClearCut),
            options: [FixOption(id: "fix", title: fix, changes: rules.map(\.change))]
        )
    }

    /// Nil when the file is fine, or when that isn't certain.
    private func skippedRule(at file: URL) -> SkippedRule? {
        guard let text = home.text(of: file) else { return nil }
        let lines = TextLines(text).lines, block = FrontMatter(of: text), path = home.shortPath(file), real = file.resolvingSymlinksInPath()
        /// Another agent may read the same file through a link.
        let isShared = real.path != home.url.path + path.dropFirst()
        func rule(_ edit: LineEdit, quote: Int, isClearCut: Bool, fix: String, why: String) -> SkippedRule {
            SkippedRule(
                name: file.lastPathComponent, change: FileChange(path: path, url: real, edits: [edit]),
                evidence: Evidence(tool: .gemini, path: path, line: quote + 1, quote: SecretRemover.mask(String(lines[quote].trimmingCharacters(in: .whitespaces).prefix(160)))),
                isClearCut: isClearCut && !isShared, fix: fix, why: why
            )
        }

        guard !block.text.isEmpty else {
            let first = lines.firstIndex { !$0.allSatisfy(\.isWhitespace) } ?? 0
            // Only the blank lines above may be wrong with this one.
            if lines[first].hasPrefix("---"), first > 0 { return nil }
            let added = ["---", "trigger: always_on", "---"] + (lines[0].isEmpty ? [] : [""])
            return rule(LineEdit(line: 1, removed: [], added: added, in: lines), quote: first, isClearCut: true, fix: "Let it always apply", why: "Files in this folder have to say when they apply. This one doesn’t, so Gemini never sees it.")
        }

        let end = TextLines(block.text).lines.count - 1
        guard let index = lines[1..<end].firstIndex(where: { $0.contains(/^(?i:["']?trigger["']?)\s*:/) }) else {
            let trigger = trigger(for: block, named: nil)
            return rule(
                LineEdit(line: 2, removed: [], added: ["trigger: \(trigger.value)"], in: lines), quote: end > 1 ? 1 : 0, isClearCut: trigger.isCertain,
                fix: trigger.value == "always_on" ? "Let it always apply" : "Add the missing line", why: "Its settings don’t say when it applies, so Gemini never sees it."
            )
        }
        // Goes on over the next line, or is written in a way that may be fine.
        guard lines[index].hasPrefix("trigger:"), lines[index + 1].first?.isWhitespace != true else { return nil }
        let value = lines[index].dropFirst("trigger:".count).replacing(/\s#.*/, with: "").trimmingCharacters(in: CharacterSet(charactersIn: " \t\"'"))
        let trigger = trigger(for: block, named: value)
        if trigger.value == value { return nil }
        let isKnown = Self.triggers.contains(value)
        return rule(
            LineEdit(line: index + 1, removed: [lines[index]], added: ["trigger: \(trigger.value)"], in: lines), quote: index, isClearCut: trigger.isCertain,
            fix: trigger.value == "always_on" ? "Let it always apply" : "Correct it to \(trigger.value)",
            why: isKnown ? "\(value) also needs \(value == "glob" ? "globs" : "a description"). Without it, Gemini skips the file." : "Gemini doesn’t know \(value.isEmpty ? "an empty trigger" : value), so it skips the file."
        )
    }

    private static var triggers: [String] { ["always_on", "model_decision", "glob", "manual"] }

    /// What the file most likely means. Not certain when it asked for something it lacks the rest for.
    private func trigger(for block: FrontMatter, named name: String?) -> (value: String, isCertain: Bool) {
        func has(_ keys: String...) -> Bool { keys.contains { key in block.text.contains("\n" + key) && block.values[key]?.isEmpty != true } }
        let isLimited = block.values["alwaysApply"] == "false" || has("paths")
        guard let name else {
            // Rules from Cursor, taken over the way Antigravity does it: https://antigravity.google/docs/migration/cursor
            if block.values["alwaysApply"] != "true", let globs = block.values["globs"], !globs.isEmpty { return globs.contains(/^[\[\-]/) ? ("always_on", false) : ("glob", true) }
            if block.values["alwaysApply"] == "false" { return (has("description") ? "model_decision" : "manual", true) }
            return ("always_on", !isLimited)
        }
        let bare = name.lowercased().filter(\.isLetter)
        guard let known = Self.triggers.first(where: { $0.filter(\.isLetter) == bare }) ?? ["always": "always_on", "globs": "glob"][bare] else { return ("always_on", false) }
        if known == "glob", !has("globs", "glob") { return ("always_on", false) }
        if known == "model_decision", !has("description") { return ("always_on", false) }
        return (known, true)
    }
}

/// A rule file Antigravity doesn't load, and what would change that.
nonisolated private struct SkippedRule {
    let name: String
    let change: FileChange
    let evidence: Evidence
    let isClearCut: Bool
    let fix: String
    let why: String
}
