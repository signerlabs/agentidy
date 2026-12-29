namespace AgenTidy.Core;

/// <summary>Invented findings for the mock. No real files are read or changed.</summary>
public static class SampleFindings
{
    public static IReadOnlyList<Finding> All { get; } =
    [
        new Finding(
            Id: "notion-missing",
            Group: FindingGroup.Broken,
            Kind: AssetKind.Mcp,
            Tools: [AITool.Codex],
            Title: "Notion can’t start in Codex",
            Evidence: [
                new Evidence(Tool: AITool.Codex, Path: @"~\.codex\config.toml", Line: 31, Quote: "command = \"notion-mcp\""),
                new Evidence(Tool: AITool.Claude, Path: @"~\.claude.json", Quote: "\"command\": \"npx\", \"args\": [\"-y\", \"@notionhq/notion-mcp-server\"]")
            ],
            Why: "This PC doesn’t have notion-mcp. The command in Claude Code works.",
            SourceTitle: "Codex docs",
            SourceURL: new Uri("https://developers.openai.com/codex/mcp"),
            Options: [
                new FixOption(Id: "fix", Title: "Use Claude Code’s Notion command", Changes: [
                    new FileChange(Path: @"~\.codex\config.toml", Lines: DiffLine.Parse("""
                     [mcp_servers.notion]
                    -command = "notion-mcp"
                    +command = "npx"
                    +args = ["-y", "@notionhq/notion-mcp-server"]
                    """))
                ], Effect: new ContextEffect(
                    Changes: [
                        new ContextLoad(AITool.Codex, new LoadScope.Always(), 188),
                        new ContextLoad(AITool.Codex, new LoadScope.WhenUsed(), 1_480)
                    ],
                    Gain: "Codex can start Notion.",
                    Note: "Codex keeps the names of Notion’s tools in every request. It looks up the rest when it needs them."))
            ]
        ),
        new Finding(
            Id: "agents-unread",
            Group: FindingGroup.Broken,
            Kind: AssetKind.Rules,
            Tools: [AITool.Claude],
            Title: "Claude Code skips a rule file",
            Evidence: [
                new Evidence(Path: @"~\Projects\newsletter\AGENTS.md", Quote: "Every issue has four parts: lead, story, tools, sign-off."),
                new Evidence(Tool: AITool.Claude, Path: @"~\Projects\newsletter\CLAUDE.md", Quote: "Thank the writer first, then explain the edit.")
            ],
            Why: "When a folder has both files, it only reads CLAUDE.md.",
            SourceTitle: "Claude Code docs",
            SourceURL: new Uri("https://code.claude.com/docs/en/memory"),
            Options: [
                new FixOption(Id: "fix", Title: "Point CLAUDE.md to AGENTS.md", Changes: [
                    new FileChange(Path: @"~\Projects\newsletter\CLAUDE.md", Lines: DiffLine.Parse("""
                    +@AGENTS.md
                    +
                     # Newsletter
                     Thank the writer first, then explain the edit.
                    """))
                ], Effect: new ContextEffect(
                    Changes: [new ContextLoad(AITool.Claude, new LoadScope.Project("newsletter"), 842)],
                    Gain: "Claude Code starts reading AGENTS.md."))
            ]
        ),
        new Finding(
            Id: "gemini-skill-path",
            Group: FindingGroup.Broken,
            Kind: AssetKind.Skill,
            Tools: [AITool.Gemini],
            Title: "Gemini can’t find two skills",
            Evidence: [
                new Evidence(Tool: AITool.Gemini, Path: @"~\.gemini\skills\", Quote: "weekly-report, meeting-notes")
            ],
            Why: "They’re still in the old Gemini CLI folder.",
            SourceTitle: "Antigravity docs",
            SourceURL: new Uri("https://antigravity.google/docs/skills"),
            Options: [
                new FixOption(Id: "fix", Title: "Move two Gemini skills", Changes: [
                    new FileChange(Path: @"~\.gemini\config\skills\", Lines: DiffLine.Parse("""
                    -~\.gemini\skills\weekly-report
                    -~\.gemini\skills\meeting-notes
                    +~\.gemini\config\skills\weekly-report
                    +~\.gemini\config\skills\meeting-notes
                    """))
                ], Effect: new ContextEffect(
                    Changes: [
                        new ContextLoad(AITool.Gemini, new LoadScope.Always(), 96),
                        new ContextLoad(AITool.Gemini, new LoadScope.WhenUsed(), 1_874)
                    ],
                    Gain: "Gemini finds weekly-report and meeting-notes.",
                    Note: "Gemini reads the name and description of each skill with every request, and the rest when it uses the skill."))
            ]
        ),
        new Finding(
            Id: "language-conflict",
            Group: FindingGroup.Conflict,
            Kind: AssetKind.Rules,
            Tools: [AITool.Claude, AITool.Codex],
            Title: "English or Spanish?",
            Evidence: [
                new Evidence(Tool: AITool.Claude, Path: @"~\.claude\CLAUDE.md", Line: 12, Quote: "Write everything we publish in English."),
                new Evidence(Tool: AITool.Codex, Path: @"~\.codex\AGENTS.md", Line: 8, Quote: "Write in Spanish unless I ask for English.")
            ],
            Why: "Claude Code and Codex have opposite rules.",
            NeedsAI: true,
            IsClearCut: false,
            Options: [
                new FixOption(Id: "english", Title: "Publish in English", Changes: [
                    new FileChange(Path: @"~\.codex\AGENTS.md", Lines: DiffLine.Parse("""
                    -Write in Spanish unless I ask for English.
                    +Write everything we publish in English.
                    """))
                ], Effect: new ContextEffect(
                    Changes: [new ContextLoad(AITool.Codex, new LoadScope.Always(), -2)],
                    Note: "About the same size. This one settles which rule your agents follow.")),
                new FixOption(Id: "spanish", Title: "Write in Spanish unless I ask", Changes: [
                    new FileChange(Path: @"~\.claude\CLAUDE.md", Lines: DiffLine.Parse("""
                    -Write everything we publish in English.
                    +Write in Spanish unless I ask for English.
                    """))
                ], Effect: new ContextEffect(
                    Changes: [new ContextLoad(AITool.Claude, new LoadScope.Always(), 2)],
                    Note: "About the same size. This one settles which rule your agents follow.")),
                new FixOption(Id: "both", Title: "Chat in Spanish, publish in English", Changes: [
                    new FileChange(Path: @"~\.claude\CLAUDE.md", Lines: DiffLine.Parse("""
                    -Write everything we publish in English.
                    +Talk to me in Spanish. Write everything we publish in English.
                    """)),
                    new FileChange(Path: @"~\.codex\AGENTS.md", Lines: DiffLine.Parse("""
                    -Write in Spanish unless I ask for English.
                    +Talk to me in Spanish. Write everything we publish in English.
                    """))
                ], Effect: new ContextEffect(
                    Changes: [
                        new ContextLoad(AITool.Claude, new LoadScope.Always(), 7),
                        new ContextLoad(AITool.Codex, new LoadScope.Always(), 5)
                    ],
                    Note: "About the same size. This one settles which rule your agents follow."))
            ]
        ),
        new Finding(
            Id: "skill-shadowed",
            Group: FindingGroup.Conflict,
            Kind: AssetKind.Skill,
            Tools: [AITool.Claude],
            Title: "Two skills named publish-post",
            Evidence: [
                new Evidence(Tool: AITool.Claude, Path: @"~\.claude\skills\publish-post", Quote: "Used yesterday"),
                new Evidence(Tool: AITool.Claude, Path: @"~\Projects\newsletter\.claude\skills\publish-post", Quote: "Never used")
            ],
            Why: "Only the personal one ever runs.",
            SourceTitle: "Claude Code docs",
            SourceURL: new Uri("https://code.claude.com/docs/en/skills"),
            Options: [
                new FixOption(Id: "rename", Title: "Rename the newsletter one", Changes: [
                    new FileChange(Path: @"~\Projects\newsletter\.claude\skills\", Lines: DiffLine.Parse("""
                    -publish-post
                    +publish-newsletter
                    """))
                ], Effect: new ContextEffect(
                    Changes: [
                        new ContextLoad(AITool.Claude, new LoadScope.Project("newsletter"), 41),
                        new ContextLoad(AITool.Claude, new LoadScope.WhenUsed(), 386)
                    ],
                    Gain: "Claude Code can use the newsletter’s own publish skill.")),
                new FixOption(Id: "remove", Title: "Remove the newsletter one", Changes: [
                    new FileChange(Path: @"~\Projects\newsletter\.claude\skills\", Lines: DiffLine.Parse("""
                    -publish-post
                    """))
                ], Effect: new ContextEffect(
                    Changes: [],
                    Note: "Claude Code never read this copy, so nothing it reads changes size."))
            ]
        ),
        new Finding(
            Id: "plain-key",
            Group: FindingGroup.Tidy,
            Kind: AssetKind.Mcp,
            Tools: [AITool.Claude],
            Title: "Notion key in a shared file",
            Evidence: [
                new Evidence(Tool: AITool.Claude, Path: @"~\Projects\shop-site\.mcp.json", Line: 9, Quote: "\"NOTION_TOKEN\": \"ntn_••••••••••••\"")
            ],
            Why: "Anyone with a copy of this project gets the key.",
            SourceTitle: "Claude Code docs",
            SourceURL: new Uri("https://code.claude.com/docs/en/mcp"),
            Options: [
                new FixOption(Id: "fix", Title: "Move the Notion key out", Changes: [
                    new FileChange(Path: @"~\Projects\shop-site\.mcp.json", Lines: DiffLine.Parse("""
                     "env": {
                    -  "NOTION_TOKEN": "ntn_••••••••••••"
                    +  "NOTION_TOKEN": "${NOTION_TOKEN}"
                     }
                    """)),
                    new FileChange(Path: FileChange.Variables, Lines: DiffLine.Parse("""
                    +NOTION_TOKEN=ntn_••••••••••••
                    """))
                ], Effect: new ContextEffect(
                    Changes: [],
                    Note: "Agents don’t read what is in this file or in your variables, so nothing they read changes size."))
            ]
        ),
        new Finding(
            Id: "broken-link",
            Group: FindingGroup.Tidy,
            Kind: AssetKind.Rules,
            Tools: [AITool.Claude],
            Title: "A rule points to a missing file",
            Evidence: [
                new Evidence(Tool: AITool.Claude, Path: @"~\Projects\newsletter\CLAUDE.md", Line: 14, Quote: "Follow the tone in @docs/style.md")
            ],
            Why: "docs/style.md is gone. It was probably renamed to writing-style.md.",
            SourceTitle: "Claude Code docs",
            SourceURL: new Uri("https://code.claude.com/docs/en/memory"),
            Options: [
                new FixOption(Id: "fix", Title: "Point to writing-style.md", Changes: [
                    new FileChange(Path: @"~\Projects\newsletter\CLAUDE.md", Lines: DiffLine.Parse("""
                    -Follow the tone in @docs/style.md
                    +Follow the tone in @docs/writing-style.md
                    """))
                ], Effect: new ContextEffect(
                    Changes: [new ContextLoad(AITool.Claude, new LoadScope.Project("newsletter"), 512)],
                    Gain: "Claude Code starts reading docs/writing-style.md."))
            ]
        ),
        new Finding(
            Id: "too-long",
            Group: FindingGroup.Tidy,
            Kind: AssetKind.Rules,
            Tools: [AITool.Claude],
            Title: "Personal rules are too long",
            Evidence: [
                new Evidence(Tool: AITool.Claude, Path: @"~\.claude\CLAUDE.md", Quote: "Lines 96–281: shop launch checklist")
            ],
            Why: "Every conversation reads all 412 lines. The docs suggest under 200.",
            SourceTitle: "Claude Code docs",
            SourceURL: new Uri("https://code.claude.com/docs/en/memory"),
            NeedsAI: true,
            IsClearCut: false,
            Options: [
                new FixOption(Id: "fix", Title: "Turn the checklist into a skill", Changes: [
                    new FileChange(Path: @"~\.claude\CLAUDE.md", Lines: DiffLine.Parse("""
                     ## Shop
                    -## Launch checklist
                    -1. Check every product photo…
                    -   (184 more lines)
                    """)),
                    new FileChange(Path: @"~\.claude\skills\launch-shop\SKILL.md", Lines: DiffLine.Parse("""
                    +name: launch-shop
                    +description: Checklist for launching or relaunching the shop.
                    +1. Check every product photo…
                    +   (184 more lines)
                    """))
                ], Effect: new ContextEffect(
                    Changes: [
                        new ContextLoad(AITool.Claude, new LoadScope.Always(), -2_310),
                        new ContextLoad(AITool.Claude, new LoadScope.WhenUsed(), 2_352)
                    ],
                    Note: "The skill’s name and description stay in every request. The checklist is read only when you launch the shop."))
            ]
        ),
        new Finding(
            Id: "old-habit",
            Group: FindingGroup.Tidy,
            Kind: AssetKind.Rules,
            Tools: [AITool.Claude, AITool.Codex],
            Title: "An old rule slows things down",
            Evidence: [
                new Evidence(Tool: AITool.Claude, Path: @"~\.claude\CLAUDE.md", Line: 40, Quote: "Stop after every file you edit and wait for me to say OK.")
            ],
            Why: "Newer models don’t need to stop after every file.",
            NeedsAI: true,
            IsClearCut: false,
            Options: [
                new FixOption(Id: "fix", Title: "Remove this rule", Changes: [
                    new FileChange(Path: @"~\.claude\CLAUDE.md", Lines: DiffLine.Parse("""
                     Ask me before you publish anything.
                    -Stop after every file you edit and wait for me to say OK.
                    """))
                ], Effect: new ContextEffect(
                    Changes: [new ContextLoad(AITool.Claude, new LoadScope.Always(), -17)]))
            ]
        )
    ];
}
