# CarryMind

**Teach AI how you work once, then take it to every AI tool and every computer you use.**

CarryMind is an open-source desktop app for managing your personal AI setup: the rules, skills and tool connections (MCP servers) that Claude Code, Codex and similar tools read. It is planned as a native app for macOS and Windows.

> **Status: planning.** This repository has no code or downloads yet. This README describes what we intend to build, and the scope of the first release is not final.

## Why

AI tools can already read rules, call skills and connect to outside services. Keeping all of that in order is still hard:

- **Starting out.** You have to know which files to write, where they go, and some Markdown, JSON or TOML.
- **Over time.** Rules, skills and connections pile up. Some were written for older models and now get in the way, and it is hard to see where a rule comes from or what it affects.
- **Moving around.** The same preference is copied into several tools and drifts apart. On a new computer you rebuild it all by hand.

## What it will do

| | |
|---|---|
| **Guided setup** | Answer a few plain questions and get a first set of rules. No configuration files to learn. |
| **Import** | Scan the setup you already have, read-only at first, and see where each rule comes from and which projects it applies to. |
| **One edit, several tools** | Change a rule once, choose which tools it goes to, and see what cannot be carried over. |
| **Cleanup** | Find duplicates, conflicts, broken links and outdated rules, with the evidence for each. You decide what to keep, pause or archive. |
| **Restore on a new computer** | Sign in, get your setup back, and see what still needs a login, a missing dependency or a project folder. |

You keep working in the tools you already use. CarryMind looks after their configuration and does not replace them.

## Design principles

- **Preview before writing.** Every change is shown as a diff, and nothing is written until you approve it.
- **Everything can be undone.** A snapshot is taken before each change.
- **Your own edits stay yours.** Handwritten sections and existing symlinks are preserved.
- **Honest status.** "Copied", "recognized by the tool" and "tested" are different things and are shown separately.
- **Secrets are not ordinary settings.** Tokens and login sessions are kept apart from the configuration that syncs.
- **Native and small.** Each app follows the conventions of its own system, and the installer stays small.

## Supported tools

We are looking at Claude Code, Codex, and Google's Gemini CLI and Antigravity. The list for the first release has not been decided.

## Contributing

Questions, ideas and stories about managing your own AI setup are welcome in [Issues](https://github.com/signerlabs/carrymind/issues).

Everything in this repository is written in English, including code comments, commit messages and documentation.

## License

[MIT](LICENSE)

---

Maintained by [SignerLabs](https://github.com/signerlabs).
