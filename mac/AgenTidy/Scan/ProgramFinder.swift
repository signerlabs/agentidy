import Foundation

/// Tells whether a program is on this Mac, without starting anything.
nonisolated struct ProgramFinder: Sendable {
    private let home: HomeFolder
    private let folders: [URL]

    init(home: HomeFolder, folders extra: [URL]) {
        self.home = home
        var folders = extra + ["/usr/bin", "/bin", "/usr/sbin", "/sbin"].map { URL(filePath: $0) }
        folders += [
            ".local/bin", "bin", ".bun/bin", ".deno/bin", ".cargo/bin", ".volta/bin", ".npm-global/bin", "go/bin", ".pyenv/shims",
            ".asdf/shims", ".local/share/mise/shims", ".local/share/pnpm", "Library/pnpm", ".yarn/bin", ".nix-profile/bin", ".rd/bin", ".orbstack/bin"
        ].map { home[$0] }
        // One folder per installed version of Node.
        folders += home.children(of: home[".nvm/versions/node"]).map { $0.appending(path: "bin") }
        for place in [".local/share/fnm", "Library/Application Support/fnm"] {
            folders += home.children(of: home[place + "/node-versions"]).map { $0.appending(path: "installation/bin") }
        }
        // Folders the shell was told about.
        for name in [".zshenv", ".zprofile", ".zshrc", ".profile", ".bash_profile", ".bashrc"] {
            for line in (home.text(of: home[name]) ?? "").split(separator: "\n") where line.contains(/PATH/) {
                folders += line.matches(of: /(?:~|\$HOME|\$\{HOME\})?\/[^\s:"'()]+/).compactMap { home.place(String($0.0)) }
            }
        }
        self.folders = folders
    }

    /// The first place this program is in.
    func find(_ name: String) -> URL? {
        folders.lazy.map { $0.appending(path: name) }.first { FileManager.default.isExecutableFile(atPath: $0.path) && !home.isFolder($0) }
    }

    /// Nil when that can't be told, as for a path that starts in the project's folder.
    func isMissing(_ command: String) -> Bool? {
        if let place = home.place(command) {
            // A disk that isn't plugged in right now.
            return place.path.hasPrefix("/Volumes/") ? nil : !home.exists(place)
        }
        return command.isEmpty || command.contains(/[\/$~\s]/) ? nil : find(command) == nil
    }

    /// Where a program went that was in one of the usual folders before, such as after moving to a Mac with Apple silicon.
    /// Not for a program inside a project, which may differ from another one with the same name.
    func newPlace(of command: String) -> URL? {
        guard let old = home.place(command) else { return nil }
        let folder = old.deletingLastPathComponent().path
        let usual = ["/usr/local/bin", "/opt/homebrew/bin", "/usr/bin", "/bin"].contains(folder) || folder.contains("/versions/node/")
        return usual ? find(old.lastPathComponent) : nil
    }
}
