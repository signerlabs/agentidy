import Foundation

/// Takes a skill out of use. Its folder moves into the history, so it is never lost.
nonisolated enum SkillShelf {
    /// One change per place that leads to the skill, or only for the places where these agents look.
    static func changes(settingAside skill: Skill, for agents: Set<AITool>? = nil, home: HomeFolder) -> [FileChange] {
        let places = skill.places.filter { agents == nil || !$0.value.isDisjoint(with: agents!) }.map(\.key)
        var seen = Set<String>()
        // Links first: afterwards they would lead nowhere.
        return places.sorted { (isLink($0) ? 0 : 1, $0.path) < (isLink($1) ? 0 : 1, $1.path) }.filter { seen.insert(spot(of: $0)).inserted }.map { place in
            if let target = try? FileManager.default.destinationOfSymbolicLink(atPath: place.path) {
                return FileChange(path: home.shortPath(place), lines: [DiffLine(id: 0, kind: .removed, text: "→ " + home.shortPath(skill.url))], action: .removeLink(place, to: target))
            }
            let files = home.children(of: place).map(\.lastPathComponent).filter { !$0.hasPrefix(".") }
            var lines = files.prefix(6).enumerated().map { DiffLine(id: $0, kind: .removed, text: $1) }
            if files.count > 6 { lines.append(DiffLine(id: 6, kind: .context, text: "and \(files.count - 6) more")) }
            return FileChange(path: home.shortPath(place), lines: lines, action: .setAside(place))
        }
    }

    /// Where a place really is. Two places are one when a whole folder of skills is a link to another.
    static func spot(of place: URL) -> String { place.deletingLastPathComponent().resolvingSymlinksInPath().path + "/" + place.lastPathComponent }

    static func isLink(_ url: URL) -> Bool { (try? FileManager.default.destinationOfSymbolicLink(atPath: url.path)) != nil }
}
