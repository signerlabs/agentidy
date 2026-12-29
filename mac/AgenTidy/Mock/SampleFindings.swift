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
            why: "This Mac doesn’t have notion-mcp. The command in Claude Code works.",
            sourceTitle: "Codex docs",
            sourceURL: URL(string: "https://developers.openai.com/codex/mcp"),
            options: [
                FixOption(id: "fix", title: "Use Claude Code’s Notion command", changes: [
                    FileChange(path: "~/.codex/config.toml", lines: DiffLine.parse("""
                     [mcp_servers.notion]
                    -command = "notion-mcp"
                    +command = "npx"
                    +args = ["-y", "@notionhq/notion-mcp-server"]
                    """))
                ], effect: ContextEffect(
                    changes: [
                        ContextLoad(tool: .codex, scope: .always, tokens: 188),
                        ContextLoad(tool: .codex, scope: .whenUsed, tokens: 1_480)
                    ],
                    gain: "Codex can start Notion.",
                    note: "Codex keeps the names of Notion’s tools in every request. It looks up the rest when it needs them."
                ))
            ]
        ),
        Finding(
            id: "agents-unread",
            group: .broken,
            kind: .rules,
            tools: [.claude],
            title: "Claude Code skips a rule file",
            evidence: [
                Evidence(path: "~/Projects/newsletter/AGENTS.md", quote: "Every issue has four parts: lead, story, tools, sign-off."),
                Evidence(tool: .claude, path: "~/Projects/newsletter/CLAUDE.md", quote: "Thank the writer first, then explain the edit.")
            ],
            why: "When a folder has both files, it only reads CLAUDE.md.",
            sourceTitle: "Claude Code docs",
            sourceURL: URL(string: "https://code.claude.com/docs/en/memory"),
            options: [
                FixOption(id: "fix", title: "Point CLAUDE.md to AGENTS.md", changes: [
                    FileChange(path: "~/Projects/newsletter/CLAUDE.md", lines: DiffLine.parse("""
                    +@AGENTS.md
                    +
                     # Newsletter
                     Thank the writer first, then explain the edit.
                    """))
                ], effect: ContextEffect(
                    changes: [ContextLoad(tool: .claude, scope: .project("newsletter"), tokens: 842)],
                    gain: "Claude Code starts reading AGENTS.md."
                ))
            ]
        ),
        Finding(
            id: "gemini-skill-path",
            group: .broken,
            kind: .skill,
            tools: [.gemini],
            title: "Gemini can’t find two skills",
            evidence: [
                Evidence(tool: .gemini, path: "~/.gemini/skills/", quote: "weekly-report, meeting-notes")
            ],
            why: "They’re still in the old Gemini CLI folder.",
            sourceTitle: "Antigravity docs",
            sourceURL: URL(string: "https://antigravity.google/docs/skills"),
            options: [
                FixOption(id: "fix", title: "Move two Gemini skills", changes: [
                    FileChange(path: "~/.gemini/config/skills/", lines: DiffLine.parse("""
                    -~/.gemini/skills/weekly-report
                    -~/.gemini/skills/meeting-notes
                    +~/.gemini/config/skills/weekly-report
                    +~/.gemini/config/skills/meeting-notes
                    """))
                ], effect: ContextEffect(
                    changes: [
                        ContextLoad(tool: .gemini, scope: .always, tokens: 96),
                        ContextLoad(tool: .gemini, scope: .whenUsed, tokens: 1_874)
                    ],
                    gain: "Gemini finds weekly-report and meeting-notes.",
                    note: "Gemini reads the name and description of each skill with every request, and the rest when it uses the skill."
                ))
            ]
        ),
        Finding(
            id: "language-conflict",
            group: .conflict,
            kind: .rules,
            tools: [.claude, .codex],
            title: "English or Spanish?",
            evidence: [
                Evidence(tool: .claude, path: "~/.claude/CLAUDE.md", line: 12, quote: "Write everything we publish in English."),
                Evidence(tool: .codex, path: "~/.codex/AGENTS.md", line: 8, quote: "Write in Spanish unless I ask for English.")
            ],
            why: "Claude Code and Codex have opposite rules.",
            needsAI: true,
            isClearCut: false,
            options: [
                FixOption(id: "english", title: "Publish in English", changes: [
                    FileChange(path: "~/.codex/AGENTS.md", lines: DiffLine.parse("""
                    -Write in Spanish unless I ask for English.
                    +Write everything we publish in English.
                    """))
                ], effect: ContextEffect(
                    changes: [ContextLoad(tool: .codex, scope: .always, tokens: -2)],
                    note: "About the same size. This one settles which rule your agents follow."
                )),
                FixOption(id: "spanish", title: "Write in Spanish unless I ask", changes: [
                    FileChange(path: "~/.claude/CLAUDE.md", lines: DiffLine.parse("""
                    -Write everything we publish in English.
                    +Write in Spanish unless I ask for English.
                    """))
                ], effect: ContextEffect(
                    changes: [ContextLoad(tool: .claude, scope: .always, tokens: 2)],
                    note: "About the same size. This one settles which rule your agents follow."
                )),
                FixOption(id: "both", title: "Chat in Spanish, publish in English", changes: [
                    FileChange(path: "~/.claude/CLAUDE.md", lines: DiffLine.parse("""
                    -Write everything we publish in English.
                    +Talk to me in Spanish. Write everything we publish in English.
                    """)),
                    FileChange(path: "~/.codex/AGENTS.md", lines: DiffLine.parse("""
                    -Write in Spanish unless I ask for English.
                    +Talk to me in Spanish. Write everything we publish in English.
                    """))
                ], effect: ContextEffect(
                    changes: [
                        ContextLoad(tool: .claude, scope: .always, tokens: 7),
                        ContextLoad(tool: .codex, scope: .always, tokens: 5)
                    ],
                    note: "About the same size. This one settles which rule your agents follow."
                ))
            ]
        ),
        Finding(
            id: "skill-shadowed",
            group: .conflict,
            kind: .skill,
            tools: [.claude],
            title: "Two skills named publish-post",
            evidence: [
                Evidence(tool: .claude, path: "~/.claude/skills/publish-post", quote: "Used yesterday"),
                Evidence(tool: .claude, path: "~/Projects/newsletter/.claude/skills/publish-post", quote: "Never used")
            ],
            why: "Only the personal one ever runs.",
            sourceTitle: "Claude Code docs",
            sourceURL: URL(string: "https://code.claude.com/docs/en/skills"),
            options: [
                FixOption(id: "rename", title: "Rename the newsletter one", changes: [
                    FileChange(path: "~/Projects/newsletter/.claude/skills/", lines: DiffLine.parse("""
                    -publish-post
                    +publish-newsletter
                    """))
                ], effect: ContextEffect(
                    changes: [
                        ContextLoad(tool: .claude, scope: .project("newsletter"), tokens: 41),
                        ContextLoad(tool: .claude, scope: .whenUsed, tokens: 386)
                    ],
                    gain: "Claude Code can use the newsletter’s own publish skill."
                )),
                FixOption(id: "remove", title: "Remove the newsletter one", changes: [
                    FileChange(path: "~/Projects/newsletter/.claude/skills/", lines: DiffLine.parse("""
                    -publish-post
                    """))
                ], effect: ContextEffect(
                    note: "Claude Code never read this copy, so nothing it reads changes size."
                ))
            ]
        ),
        Finding(
            id: "plain-key",
            group: .tidy,
            kind: .mcp,
            tools: [.claude],
            title: "Notion key in a shared file",
            evidence: [
                Evidence(tool: .claude, path: "~/Projects/shop-site/.mcp.json", line: 9, quote: "\"NOTION_TOKEN\": \"ntn_••••••••••••\"")
            ],
            why: "Anyone with a copy of this project gets the key.",
            sourceTitle: "Claude Code docs",
            sourceURL: URL(string: "https://code.claude.com/docs/en/mcp"),
            options: [
                FixOption(id: "fix", title: "Move the Notion key out", changes: [
                    FileChange(path: "~/Projects/shop-site/.mcp.json", lines: DiffLine.parse("""
                     "env": {
                    -  "NOTION_TOKEN": "ntn_••••••••••••"
                    +  "NOTION_TOKEN": "${NOTION_TOKEN}"
                     }
                    """)),
                    FileChange(path: "~/.zshenv", lines: DiffLine.parse("""
                    +export NOTION_TOKEN="ntn_••••••••••••"
                    """))
                ], effect: ContextEffect(
                    note: "Agents don’t read what is in these two files, so nothing they read changes size."
                ))
            ]
        ),
        Finding(
            id: "broken-link",
            group: .tidy,
            kind: .rules,
            tools: [.claude],
            title: "A rule points to a missing file",
            evidence: [
                Evidence(tool: .claude, path: "~/Projects/newsletter/CLAUDE.md", line: 14, quote: "Follow the tone in @docs/style.md")
            ],
            why: "docs/style.md is gone. It was probably renamed to writing-style.md.",
            sourceTitle: "Claude Code docs",
            sourceURL: URL(string: "https://code.claude.com/docs/en/memory"),
            options: [
                FixOption(id: "fix", title: "Point to writing-style.md", changes: [
                    FileChange(path: "~/Projects/newsletter/CLAUDE.md", lines: DiffLine.parse("""
                    -Follow the tone in @docs/style.md
                    +Follow the tone in @docs/writing-style.md
                    """))
                ], effect: ContextEffect(
                    changes: [ContextLoad(tool: .claude, scope: .project("newsletter"), tokens: 512)],
                    gain: "Claude Code starts reading docs/writing-style.md."
                ))
            ]
        ),
        Finding(
            id: "too-long",
            group: .tidy,
            kind: .rules,
            tools: [.claude],
            title: "Personal rules are too long",
            evidence: [
                Evidence(tool: .claude, path: "~/.claude/CLAUDE.md", quote: "Lines 96–281: shop launch checklist")
            ],
            why: "Every conversation reads all 412 lines. The docs suggest under 200.",
            sourceTitle: "Claude Code docs",
            sourceURL: URL(string: "https://code.claude.com/docs/en/memory"),
            needsAI: true,
            isClearCut: false,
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
                ], effect: ContextEffect(
                    changes: [
                        ContextLoad(tool: .claude, scope: .always, tokens: -2_310),
                        ContextLoad(tool: .claude, scope: .whenUsed, tokens: 2_352)
                    ],
                    note: "The skill’s name and description stay in every request. The checklist is read only when you launch the shop."
                ))
            ]
        ),
        Finding(
            id: "old-habit",
            group: .tidy,
            kind: .rules,
            tools: [.claude, .codex],
            title: "An old rule slows things down",
            evidence: [
                Evidence(tool: .claude, path: "~/.claude/CLAUDE.md", line: 40, quote: "Stop after every file you edit and wait for me to say OK.")
            ],
            why: "Newer models don’t need to stop after every file.",
            needsAI: true,
            isClearCut: false,
            options: [
                FixOption(id: "fix", title: "Remove this rule", changes: [
                    FileChange(path: "~/.claude/CLAUDE.md", lines: DiffLine.parse("""
                     Ask me before you publish anything.
                    -Stop after every file you edit and wait for me to say OK.
                    """))
                ], effect: ContextEffect(
                    changes: [ContextLoad(tool: .claude, scope: .always, tokens: -17)]
                ))
            ]
        )
    ]
}
