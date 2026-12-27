namespace AgenTidy.Core.Tests;

public sealed class SecretRemoverTests
{
    [Theory]
    [InlineData("password: hunter2-real", "password: [removed]")]
    [InlineData("- Shop login: maria / password: correcthorse", "- Shop login: maria / password: [removed]")]
    [InlineData("API_TOKEN=9f8e7d6c5b4a", "API_TOKEN=[removed]")]
    [InlineData("  \"NOTION_TOKEN\": \"abc123xyz\",", "  \"NOTION_TOKEN\": \"[removed]\",")]
    [InlineData("\u5BC6\u7801\uFF1A\u5C0F\u732Ba1234", "\u5BC6\u7801\uFF1A[removed]")]
    [InlineData("Use sk-proj-AbCdEfGh1234567890abcd for tests.", "Use [removed] for tests.")]
    [InlineData("git clone https://ada:s3cret@example.com/x.git", "git clone https://ada:[removed]@example.com/x.git")]
    [InlineData("curl -H 'Authorization: Bearer abcdefgh12345678'", "curl -H 'Authorization: Bearer [removed]'")]
    [InlineData("key 9f8e7d6c5b4a39281706f5e4d3c2b1a0 is live", "key [removed] is live")]
    public void RemovesSecrets(string line, string cleaned) => Assert.Equal(cleaned, SecretRemover.Clean(line));

    [Theory]
    [InlineData("Write everything we publish in English.")]
    [InlineData("API key: ~/.secrets/openai.env, never in the repository.")]
    [InlineData("Token: ask me before you use one.")]
    [InlineData("Password rules: at least ten letters, please.")]
    [InlineData("Read NOTION_TOKEN=$NOTION_TOKEN from the environment.")]
    [InlineData("\u5BC6\u94A5\u653E\u5728 ~/.secrets/\uFF0C\u4E0D\u8FDB Git\u3002")]
    [InlineData("Follow claude-prompting-best-practices-2026-edition when you write prompts.")]
    [InlineData(@"API key: ~\.secrets\openai.env, never in the repository.")]
    [InlineData("Read NOTION_TOKEN=%NOTION_TOKEN% from the environment.")]
    [InlineData("Read NOTION_TOKEN=$env:NOTION_TOKEN from the environment.")]
    public void KeepsOrdinaryRules(string line) => Assert.Equal(line, SecretRemover.Clean(line));

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void KeepsLineNumbers(string ending)
    {
        var text = "one\n-----BEGIN PRIVATE KEY-----\nMIIE\nabcd\n-----END PRIVATE KEY-----\nsix\n".Replace("\n", ending);
        Assert.Equal("one\n[removed]\n[removed]\n[removed]\n[removed]\nsix\n".Replace("\n", ending), SecretRemover.Clean(text));
    }

    [Fact]
    public void RemovesSecretsBeforeAWindowsLineEnd() => Assert.Equal("password: [removed]\r\nTOKEN=[removed]\r\n", SecretRemover.Clean("password: hunter2-real\r\nTOKEN=9f8e7d6c5b4a\r\n"));
}
