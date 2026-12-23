import Foundation

/// Invented findings for the mock. No real files are read or changed.
enum SampleFindings {
    static let all: [Finding] = [
        Finding(
            id: "notion-missing",
            group: .broken,
            kind: .mcp,
            tools: [.codex],
            title: "Notion can’t start in Codex",
            evidence: [
                Evidence(tool: .codex, path: "~/.codex/config.toml", line: 31, quote: "command = \"notion-mcp\""),
                Evidence(tool: .claude, path: "~/.claude.json", quote: "\"command\": \"npx\", \"args\": [\"-y\", \"@notionhq/notion-mcp-server\"]")
            ],
            why: "Codex tries to run a program called notion-mcp, and this Mac doesn’t have it. Claude Code starts the same server another way, and that one works.",
            sourceTitle: "Codex documentation: MCP",
            sourceURL: URL(string: "https://developers.openai.com/codex/mcp"),
            options: [
                FixOption(id: "fix", title: "Use the command that works in Claude Code", changes: [
                    FileChange(path: "~/.codex/config.toml", lines: DiffLine.parse("""
                     [mcp_servers.notion]
                    -command = "notion-mcp"
                    +command = "npx"
                    +args = ["-y", "@notionhq/notion-mcp-server"]
                    """))
                ])
            ]
        ),
        Finding(
            id: "agents-unread",
            group: .broken,
            kind: .rules,
            tools: [.claude],
            title: "Claude Code skips one of your rule files",
            evidence: [
                Evidence(path: "~/Projects/newsletter/AGENTS.md", quote: "Every issue has four parts: lead, story, tools, sign-off."),
                Evidence(tool: .claude, path: "~/Projects/newsletter/CLAUDE.md", quote: "The only rule file Claude Code reads in this folder")
            ],
            why: "When a folder has both files, Claude Code reads CLAUDE.md and leaves AGENTS.md out. It has never seen your four-part format, but Codex has.",
            sourceTitle: "Claude Code documentation: Memory",
            sourceURL: URL(string: "https://code.claude.com/docs/en/memory"),
            options: [
                FixOption(id: "fix", title: "Point CLAUDE.md to AGENTS.md", changes: [
                    FileChange(path: "~/Projects/newsletter/CLAUDE.md", lines: DiffLine.parse("""
                    +@AGENTS.md
                    +
                     # Newsletter
                     Thank the writer first, then explain the edit.
                    """))
                ])
            ]
        ),
        Finding(
            id: "gemini-skill-path",
            group: .broken,
            kind: .skill,
            tools: [.gemini],
            title: "Two skills are in a folder the Gemini app doesn’t read",
            evidence: [
                Evidence(tool: .gemini, path: "~/.gemini/skills/", quote: "weekly-report, meeting-notes")
            ],
            why: "This was the right place for the older Gemini CLI. The Antigravity app looks in a different folder, so these two skills never show up there.",
            sourceTitle: "Antigravity documentation: Skills",
            sourceURL: URL(string: "https://antigravity.google/docs/skills"),
            options: [
                FixOption(id: "fix", title: "Move both skills to the shared folder", changes: [
                    FileChange(path: "~/.gemini/config/skills/", lines: DiffLine.parse("""
                    -~/.gemini/skills/weekly-report
                    -~/.gemini/skills/meeting-notes
                    +~/.gemini/config/skills/weekly-report
                    +~/.gemini/config/skills/meeting-notes
                    """))
                ])
            ]
        ),
        Finding(
            id: "language-conflict",
            group: .conflict,
            kind: .rules,
            tools: [.claude, .codex],
            title: "Which language to write in",
            evidence: [
                Evidence(tool: .claude, path: "~/.claude/CLAUDE.md", line: 12, quote: "Write everything we publish in English."),
                Evidence(tool: .codex, path: "~/.codex/AGENTS.md", line: 8, quote: "Write in Spanish unless I ask for English.")
            ],
            why: "The same request gives you an English draft in one tool and a Spanish draft in the other. Only you know which one is right.",
            needsAI: true,
            options: [
                FixOption(id: "english", title: "Publish in English, everywhere", changes: [
                    FileChange(path: "~/.codex/AGENTS.md", lines: DiffLine.parse("""
                    -Write in Spanish unless I ask for English.
                    +Write everything we publish in English.
                    """))
                ]),
                FixOption(id: "spanish", title: "Write in Spanish unless I ask, everywhere", changes: [
                    FileChange(path: "~/.claude/CLAUDE.md", lines: DiffLine.parse("""
                    -Write everything we publish in English.
                    +Write in Spanish unless I ask for English.
                    """))
                ]),
                FixOption(id: "both", title: "Talk to me in Spanish, publish in English", changes: [
                    FileChange(path: "~/.claude/CLAUDE.md", lines: DiffLine.parse("""
                    -Write everything we publish in English.
                    +Talk to me in Spanish. Write everything we publish in English.
                    """)),
                    FileChange(path: "~/.codex/AGENTS.md", lines: DiffLine.parse("""
                    -Write in Spanish unless I ask for English.
                    +Talk to me in Spanish. Write everything we publish in English.
                    """))
                ])
            ]
        ),
        Finding(
            id: "skill-shadowed",
            group: .conflict,
            kind: .skill,
            tools: [.claude],
            title: "Two skills are both called publish-post",
            evidence: [
                Evidence(tool: .claude, path: "~/.claude/skills/publish-post", quote: "Used yesterday"),
                Evidence(tool: .claude, path: "~/Projects/newsletter/.claude/skills/publish-post", quote: "Never used")
            ],
            why: "When names match, your personal skill wins. The version you made for the newsletter has never run.",
            sourceTitle: "Claude Code documentation: Skills",
            sourceURL: URL(string: "https://code.claude.com/docs/en/skills"),
            options: [
                FixOption(id: "rename", title: "Keep both and rename the newsletter one", changes: [
                    FileChange(path: "~/Projects/newsletter/.claude/skills/", lines: DiffLine.parse("""
                    -publish-post
                    +publish-newsletter
                    """))
                ]),
                FixOption(id: "remove", title: "Keep only the personal one", changes: [
                    FileChange(path: "~/Projects/newsletter/.claude/skills/", lines: DiffLine.parse("""
                    -publish-post
                    """))
                ])
            ]
        ),
        Finding(
            id: "plain-key",
            group: .tidy,
            kind: .mcp,
            tools: [.claude],
            title: "A Notion key is written in a shared file",
            evidence: [
                Evidence(tool: .claude, path: "~/Projects/shop-site/.mcp.json", line: 9, quote: "\"NOTION_TOKEN\": \"ntn_••••••••••••\"")
            ],
            why: "Anyone who gets a copy of this project gets the key too. It can live in your own settings instead, outside the project.",
            sourceTitle: "Claude Code documentation: MCP",
            sourceURL: URL(string: "https://code.claude.com/docs/en/mcp"),
            options: [
                FixOption(id: "fix", title: "Move the key out of the project", changes: [
                    FileChange(path: "~/Projects/shop-site/.mcp.json", lines: DiffLine.parse("""
                     "env": {
                    -  "NOTION_TOKEN": "ntn_••••••••••••"
                    +  "NOTION_TOKEN": "${NOTION_TOKEN}"
                     }
                    """)),
                    FileChange(path: "~/.zshenv", lines: DiffLine.parse("""
                    +export NOTION_TOKEN="ntn_••••••••••••"
                    """))
                ])
            ]
        ),
        Finding(
            id: "broken-link",
            group: .tidy,
            kind: .rules,
            tools: [.claude],
            title: "A rule points to a file that’s gone",
            evidence: [
                Evidence(tool: .claude, path: "~/Projects/newsletter/CLAUDE.md", line: 14, quote: "Follow the tone in @docs/style.md")
            ],
            why: "There is no docs/style.md. A file called docs/writing-style.md was added on the day the old one disappeared.",
            sourceTitle: "Claude Code documentation: Memory",
            sourceURL: URL(string: "https://code.claude.com/docs/en/memory"),
            options: [
                FixOption(id: "fix", title: "Point to writing-style.md", changes: [
                    FileChange(path: "~/Projects/newsletter/CLAUDE.md", lines: DiffLine.parse("""
                    -Follow the tone in @docs/style.md
                    +Follow the tone in @docs/writing-style.md
                    """))
                ])
            ]
        ),
        Finding(
            id: "too-long",
            group: .tidy,
            kind: .rules,
            tools: [.claude],
            title: "Your personal rules are too long",
            evidence: [
                Evidence(tool: .claude, path: "~/.claude/CLAUDE.md", quote: "412 lines. Lines 96 to 281 are a checklist for launching the shop.")
            ],
            why: "Claude Code reads this whole file in every conversation, and its makers suggest staying under 200 lines. The launch checklist only matters when you launch, so it works better as a skill.",
            sourceTitle: "Claude Code documentation: Memory",
            sourceURL: URL(string: "https://code.claude.com/docs/en/memory"),
            needsAI: true,
            options: [
                FixOption(id: "fix", title: "Turn the checklist into a skill", changes: [
                    FileChange(path: "~/.claude/CLAUDE.md", lines: DiffLine.parse("""
                     ## Shop
                    -## Launch checklist
                    -1. Check every product photo…
                    -   (184 more lines)
                    """)),
                    FileChange(path: "~/.claude/skills/launch-shop/SKILL.md", lines: DiffLine.parse("""
                    +name: launch-shop
                    +description: Checklist for launching or relaunching the shop.
                    +1. Check every product photo…
                    +   (184 more lines)
                    """))
                ])
            ]
        ),
        Finding(
            id: "old-habit",
            group: .tidy,
            kind: .rules,
            tools: [.claude, .codex],
            title: "An old rule is slowing things down",
            evidence: [
                Evidence(tool: .claude, path: "~/.claude/CLAUDE.md", line: 40, quote: "Stop after every file you edit and wait for me to say OK.")
            ],
            why: "Rules like this helped when older models lost track of long tasks. Your other rule, “Ask me before you publish anything”, stays as it is.",
            needsAI: true,
            options: [
                FixOption(id: "fix", title: "Remove this rule", changes: [
                    FileChange(path: "~/.claude/CLAUDE.md", lines: DiffLine.parse("""
                     Ask me before you publish anything.
                    -Stop after every file you edit and wait for me to say OK.
                    """))
                ])
            ]
        )
    ]
}
