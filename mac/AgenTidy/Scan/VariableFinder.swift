import Foundation

/// Finds out which variables the shell sets when it starts. Only reads names: values are never kept or shown.
nonisolated struct VariableFinder {
    private(set) var names: Set<String>
    /// False when something in the start files may set more than can be seen from here.
    private(set) var seesAll = true

    private let home: HomeFolder
    private var seen = Set<String>()

    init(home: HomeFolder, environment: [String: String] = ProcessInfo.processInfo.environment) {
        self.home = home
        names = Set(environment.keys)
        // Other shells keep their variables somewhere else.
        if let shell = environment["SHELL"], !["zsh", "bash", "sh"].contains(URL(filePath: shell).lastPathComponent) { seesAll = false }
        if home.exists(home[".config/fish/config.fish"]) { seesAll = false }
        for name in [".zshenv", ".zprofile", ".zshrc", ".profile", ".bash_profile", ".bashrc"] { read(home[name]) }
    }

    /// The names in a file with one `NAME=value` per line.
    static func names(in text: String) -> Set<String> {
        Set(TextLines(text).lines.compactMap { $0.prefixMatch(of: /\s*(?:export\s+)?([A-Za-z_]\w*)\s*=/).map { String($0.1) } })
    }

    // MARK: Reading

    private mutating func read(_ file: URL) {
        let real = file.resolvingSymlinksInPath()
        guard home.exists(real), !home.isFolder(real), seen.insert(real.path).inserted else { return }
        guard let text = TextFile(real)?.text else {
            seesAll = false
            return
        }
        for line in TextLines(text.replacing("\\\n", with: " ")).lines { read(line: Self.withoutComment(line)) }
    }

    private mutating func read(line: String) {
        names.formUnion(line.matches(of: /\b([A-Za-z_]\w*)\+?=/).map { String($0.1) })
        // export NAME, read -r NAME, launchctl setenv NAME value
        for match in line.matches(of: /\b(?:export|typeset|declare|read|setenv)\s([^;&|]*)/) {
            names.formUnion(match.1.matches(of: /[A-Za-z_]\w*/).map { String($0.0) })
        }
        if line.contains(/\bexport\s+(?:-\w+\s+)*["']?[$`]/) || line.contains(/\bZDOTDIR\b/) || line.contains(Self.keyPrograms) { seesAll = false }
        for match in line.matches(of: /\beval\b(.*)/) where !match.1.contains(Self.harmlessPrograms) { seesAll = false }
        for match in line.matches(of: /(?:^|[;&|({]|\bthen\b|\bdo\b|\belse\b)\s*(?:builtin\s+)?(?:source|\\?\.)\s+(<\([^)]*\)|"[^"]*"|'[^']*'|[^\s;&|)]+)/) { follow(String(match.1)) }
    }

    /// Programs that put keys into the shell without naming them here.
    private static var keyPrograms: Regex<Substring> { /\b(?:direnv|mise|rtx|op|doppler|aws|dotenv|infisical|vault|envchain|chamber|teller|sops|fnox|varlock)\b/ }

    /// Their start-up code only sets things of their own.
    private static var harmlessPrograms: Regex<Substring> {
        /\b(?:brew|starship|zoxide|fnm|nvm|pyenv|rbenv|nodenv|jenv|goenv|__conda_setup|conda|mamba|atuin|mcfly|thefuck|fzf|oh-my-posh|ssh-agent|path_helper|g?dircolors|completions?)\b/
    }

    private static var harmlessFiles: Regex<Substring> {
        /oh-my-zsh\.sh|nvm\.sh|completion|p10k|powerlevel10k|\.fzf|zsh-(?:autosuggestions|syntax-highlighting|history)|google-cloud-sdk|iterm2_shell_integration|\.orbstack\/|\.docker\/|sdkman-init|\.cargo\/env|\.deno\/env|\.local\/bin\/env|\.bun\/_bun|conda\.sh|mamba\.sh|\/homebrew\/|brew --prefix|\/etc\//
    }

    private mutating func follow(_ target: String) {
        if target.hasPrefix("<(") {
            if !target.contains(Self.harmlessPrograms) { seesAll = false }
            return
        }
        let path = target.trimmingCharacters(in: CharacterSet(charactersIn: "\"'"))
        if path.contains(/oh-my-zsh\.sh$/) {
            // It loads these too, and that's where people put their own lines.
            for file in home.children(of: home[".oh-my-zsh/custom"]) where file.pathExtension == "zsh" { read(file) }
            if names.contains("ZSH_CUSTOM") { seesAll = false }
        }
        if path.contains(Self.harmlessFiles) { return }
        let place = home.place(path) ?? home[path]
        if place.path.contains(/[$`*?{]/) { seesAll = false } else { read(place) }
    }

    private static func withoutComment(_ line: String) -> String {
        var quote: Character?, before: Character = " ", isEscaped = false
        for index in line.indices {
            let character = line[index]
            if isEscaped {
                isEscaped = false
            } else if character == "\\", quote != "'" {
                isEscaped = true
            } else if let open = quote {
                if character == open { quote = nil }
            } else if character == "\"" || character == "'" {
                quote = character
            } else if character == "#", before.isWhitespace {
                return String(line[..<index])
            }
            before = character
        }
        return line
    }
}
