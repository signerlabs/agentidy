namespace AgenTidy.Core;

/// <summary>Invented items for the mock. None of these publishers or packages exist.</summary>
public static class SampleCatalog
{
    public static IReadOnlyList<CatalogItem> All { get; } =
    [
        new CatalogItem(
            Id: "newsletter-editor", Name: "Newsletter Editor", Kind: AssetKind.Skill, Category: CatalogCategory.Writing,
            Publisher: "Paper Lantern", Summary: "Checks a draft for length, links and a clear opening, then suggests edits.",
            Reason: "You write a newsletter in two of your agents.",
            Tools: [AITool.Claude, AITool.Codex, AITool.Gemini], Version: "1.4", License: "MIT"
        ),
        new CatalogItem(
            Id: "sheet-reader", Name: "Sheet Reader", Kind: AssetKind.Mcp, Category: CatalogCategory.Data,
            Publisher: "Northfield Tools", Summary: "Lets your agent read and update spreadsheets you pick.",
            Reason: "Your shop rules mention a stock spreadsheet 11 times.",
            Tools: [AITool.Claude, AITool.Codex, AITool.Gemini],
            Runs: ["npx -y @example/sheet-reader"], Access: ["Read and change the spreadsheets you pick", "Connect to the internet"],
            Version: "2.1.0", License: "Apache 2.0"
        ),
        new CatalogItem(
            Id: "photo-prep", Name: "Product Photo Prep", Kind: AssetKind.Plugin, Category: CatalogCategory.Design,
            Publisher: "Studio Oriel", Summary: "Crops, straightens and names product photos in one go.",
            Reason: "Your launch checklist resizes photos by hand.",
            Tools: [AITool.Claude, AITool.Codex],
            Runs: ["python3 prep_photos.py"], Access: ["Read and change images in the folder you’re working in"],
            Version: "0.9.2", License: "MIT"
        ),
        new CatalogItem(
            Id: "plain-words", Name: "Plain Words", Kind: AssetKind.Skill, Category: CatalogCategory.Writing,
            Publisher: "Paper Lantern", Summary: "Rewrites stiff or technical text so anyone can follow it.",
            Tools: [AITool.Claude, AITool.Codex, AITool.Gemini], Version: "1.0", License: "MIT", IsNew: true
        ),
        new CatalogItem(
            Id: "calendar-bridge", Name: "Calendar Bridge", Kind: AssetKind.Mcp, Category: CatalogCategory.Everyday,
            Publisher: "Harbor Works", Summary: "Find free time and draft invitations from your calendar.",
            Tools: [AITool.Claude, AITool.Codex, AITool.Gemini],
            Runs: ["npx -y @example/calendar"], Access: ["Read your calendar", "Connect to the internet"],
            Version: "1.3.1", License: "MIT", IsNew: true
        ),
        new CatalogItem(
            Id: "page-check", Name: "Page Check", Kind: AssetKind.Plugin, Category: CatalogCategory.Design,
            Publisher: "Studio Oriel", Summary: "Opens your web page at phone and desktop sizes and points out what breaks.",
            Tools: [AITool.Claude, AITool.Codex],
            Runs: ["npx playwright screenshot"], Access: ["Open web pages", "Save images in your project"],
            Version: "3.0", License: "Apache 2.0", IsNew: true
        ),
        new CatalogItem(
            Id: "social-poster", Name: "Social Post Writer", Kind: AssetKind.Skill, Category: CatalogCategory.Writing,
            Publisher: "Brightside", Summary: "Turns an article into short posts for each network.",
            Tools: [AITool.Claude, AITool.Codex, AITool.Gemini], Version: "2.2", License: "MIT", SimilarTo: "publish-post"
        ),
        new CatalogItem(
            Id: "chart-maker", Name: "Chart Maker", Kind: AssetKind.Skill, Category: CatalogCategory.Data,
            Publisher: "Northfield Tools", Summary: "Picks a fitting chart for your numbers and draws it.",
            Tools: [AITool.Claude, AITool.Codex, AITool.Gemini], Version: "1.1", License: "MIT"
        ),
        new CatalogItem(
            Id: "commit-notes", Name: "Commit Notes", Kind: AssetKind.Skill, Category: CatalogCategory.Code,
            Publisher: "Loop & Branch", Summary: "Writes short, readable commit messages from your changes.",
            Tools: [AITool.Claude, AITool.Codex, AITool.Gemini], Version: "1.8", License: "MIT"
        ),
        new CatalogItem(
            Id: "test-buddy", Name: "Test Buddy", Kind: AssetKind.Plugin, Category: CatalogCategory.Code,
            Publisher: "Loop & Branch", Summary: "Runs the right tests after each change and explains failures.",
            Tools: [AITool.Claude, AITool.Codex],
            Runs: ["your project’s own test command"], Access: ["Run commands in your project"],
            Version: "4.2", License: "MIT"
        ),
        new CatalogItem(
            Id: "trip-planner", Name: "Trip Planner", Kind: AssetKind.Skill, Category: CatalogCategory.Everyday,
            Publisher: "Harbor Works", Summary: "Builds a day-by-day plan with travel times and a packing list.",
            Tools: [AITool.Claude, AITool.Codex, AITool.Gemini], Version: "1.2", License: "MIT"
        )
    ];
}
