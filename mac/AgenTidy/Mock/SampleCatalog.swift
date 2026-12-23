import Foundation

/// Invented items for the mock. None of these publishers or packages exist.
enum SampleCatalog {
    static let all: [CatalogItem] = [
        CatalogItem(
            id: "newsletter-editor", name: "Newsletter Editor", kind: .skill, category: .writing,
            publisher: "Paper Lantern", summary: "Checks a draft for length, links and a clear opening, then suggests edits.",
            reason: "You write a newsletter in two of your agents.",
            tools: [.claude, .codex, .gemini], version: "1.4", license: "MIT"
        ),
        CatalogItem(
            id: "sheet-reader", name: "Sheet Reader", kind: .mcp, category: .data,
            publisher: "Northfield Tools", summary: "Lets your agent read and update spreadsheets you pick.",
            reason: "Your shop rules mention a stock spreadsheet 11 times.",
            tools: [.claude, .codex, .gemini],
            runs: ["npx -y @example/sheet-reader"], access: ["Read and change the spreadsheets you pick", "Connect to the internet"],
            version: "2.1.0", license: "Apache 2.0"
        ),
        CatalogItem(
            id: "photo-prep", name: "Product Photo Prep", kind: .plugin, category: .design,
            publisher: "Studio Oriel", summary: "Crops, straightens and names product photos in one go.",
            reason: "Your launch checklist resizes photos by hand.",
            tools: [.claude, .codex],
            runs: ["python3 prep_photos.py"], access: ["Read and change images in the folder you’re working in"],
            version: "0.9.2", license: "MIT"
        ),
        CatalogItem(
            id: "plain-words", name: "Plain Words", kind: .skill, category: .writing,
            publisher: "Paper Lantern", summary: "Rewrites stiff or technical text so anyone can follow it.",
            tools: [.claude, .codex, .gemini], version: "1.0", license: "MIT", isNew: true
        ),
        CatalogItem(
            id: "calendar-bridge", name: "Calendar Bridge", kind: .mcp, category: .everyday,
            publisher: "Harbor Works", summary: "Find free time and draft invitations from your calendar.",
            tools: [.claude, .codex, .gemini],
            runs: ["npx -y @example/calendar"], access: ["Read your calendar", "Connect to the internet"],
            version: "1.3.1", license: "MIT", isNew: true
        ),
        CatalogItem(
            id: "page-check", name: "Page Check", kind: .plugin, category: .design,
            publisher: "Studio Oriel", summary: "Opens your web page at phone and desktop sizes and points out what breaks.",
            tools: [.claude, .codex],
            runs: ["npx playwright screenshot"], access: ["Open web pages", "Save images in your project"],
            version: "3.0", license: "Apache 2.0", isNew: true
        ),
        CatalogItem(
            id: "social-poster", name: "Social Post Writer", kind: .skill, category: .writing,
            publisher: "Brightside", summary: "Turns an article into short posts for each network.",
            tools: [.claude, .codex, .gemini], version: "2.2", license: "MIT", similarTo: "publish-post"
        ),
        CatalogItem(
            id: "chart-maker", name: "Chart Maker", kind: .skill, category: .data,
            publisher: "Northfield Tools", summary: "Picks a fitting chart for your numbers and draws it.",
            tools: [.claude, .codex, .gemini], version: "1.1", license: "MIT"
        ),
        CatalogItem(
            id: "commit-notes", name: "Commit Notes", kind: .skill, category: .code,
            publisher: "Loop & Branch", summary: "Writes short, readable commit messages from your changes.",
            tools: [.claude, .codex, .gemini], version: "1.8", license: "MIT"
        ),
        CatalogItem(
            id: "test-buddy", name: "Test Buddy", kind: .plugin, category: .code,
            publisher: "Loop & Branch", summary: "Runs the right tests after each change and explains failures.",
            tools: [.claude, .codex],
            runs: ["your project’s own test command"], access: ["Run commands in your project"],
            version: "4.2", license: "MIT"
        ),
        CatalogItem(
            id: "trip-planner", name: "Trip Planner", kind: .skill, category: .everyday,
            publisher: "Harbor Works", summary: "Builds a day-by-day plan with travel times and a packing list.",
            tools: [.claude, .codex, .gemini], version: "1.2", license: "MIT"
        )
    ]
}
