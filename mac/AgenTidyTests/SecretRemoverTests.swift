import Testing

struct SecretRemoverTests {
    @Test(arguments: [
        ("password: hunter2-real", "password: [removed]"),
        ("- Shop login: maria / password: correcthorse", "- Shop login: maria / password: [removed]"),
        ("API_TOKEN=9f8e7d6c5b4a", "API_TOKEN=[removed]"),
        (#"  "NOTION_TOKEN": "abc123xyz","#, #"  "NOTION_TOKEN": "[removed]","#),
        ("\u{5BC6}\u{7801}\u{FF1A}\u{5C0F}\u{732B}a1234", "\u{5BC6}\u{7801}\u{FF1A}[removed]"),
        ("Use sk-proj-AbCdEfGh1234567890abcd for tests.", "Use [removed] for tests."),
        ("git clone https://ada:s3cret@example.com/x.git", "git clone https://ada:[removed]@example.com/x.git"),
        ("curl -H 'Authorization: Bearer abcdefgh12345678'", "curl -H 'Authorization: Bearer [removed]'"),
        ("key 9f8e7d6c5b4a39281706f5e4d3c2b1a0 is live", "key [removed] is live")
    ])
    func removesSecrets(line: String, cleaned: String) {
        #expect(SecretRemover.clean(line) == cleaned)
    }

    @Test(arguments: [
        "Write everything we publish in English.",
        "API key: ~/.secrets/openai.env, never in the repository.",
        "Token: ask me before you use one.",
        "Password rules: at least ten letters, please.",
        "Read NOTION_TOKEN=$NOTION_TOKEN from the environment.",
        "\u{5BC6}\u{94A5}\u{653E}\u{5728} ~/.secrets/\u{FF0C}\u{4E0D}\u{8FDB} Git\u{3002}",
        "Follow claude-prompting-best-practices-2026-edition when you write prompts."
    ])
    func keepsOrdinaryRules(line: String) {
        #expect(SecretRemover.clean(line) == line)
    }

    @Test func keepsLineNumbers() {
        let text = "one\n-----BEGIN PRIVATE KEY-----\nMIIE\nabcd\n-----END PRIVATE KEY-----\nsix\n"
        #expect(SecretRemover.clean(text) == "one\n[removed]\n[removed]\n[removed]\n[removed]\nsix\n")
    }
}
