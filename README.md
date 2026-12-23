# AgenTidy

**Tidy up your agent. Get it set up properly, without learning its configuration.**

AgenTidy is an open-source desktop app that scans your computer for agents such as Claude Code and Codex, checks how their rules, skills, MCP servers and plugins are set up, and suggests what to fix. Recommending skills, MCP servers and plugins that suit how you work is planned for a later release. It is planned as a native app for macOS and Windows.

Website: [agentidy.app](https://agentidy.app)

> **Status: early prototype.** [`mac/`](mac) holds the Mac app. It finds Claude Code, Codex and Gemini on your Mac, reads their rules, skills, MCP servers and plugins, and checks them for common problems without a language model. Once you sign in with your email, it can also have AI check your rules. It shows each fix before making it, changes the files only when you agree, and can undo the change. First setup and sync only work with sample data so far, and there are no downloads yet. The rest of this README describes what we intend to build, and the scope of the first release is not final.

## Why

Agents can already read rules, call skills and connect to outside services. Keeping all of that in order is still hard:

- **Starting out.** You have to know which files to write, where they go, and some Markdown, JSON or TOML.
- **Over time.** Rules, skills and connections pile up. Some were written for older models and now get in the way, and it is hard to see where a rule comes from or what it affects.
- **Moving around.** The same preference is copied into several agents and drifts apart. On a new computer you rebuild it all by hand.

## What it will do

| | |
|---|---|
| **Scan** | Find which agents are installed and where each one keeps its rules, skills, MCP servers and plugins. |
| **Checkup** | See what is misplaced, duplicated, conflicting, broken or outdated. Each finding shows the file, the original text and the reason. |
| **Suggestions** | Get specific changes based on our templates and each vendor's documentation. Apply them once you agree. |
| **Recommendations** | Later, not in the first release. Get a short list of skills, MCP servers and plugins picked for your setup, with the reason and source for each. Install or remove them in one click. |
| **First setup** | Nothing to check yet? Answer a few questions and get a first set of rules. No configuration files to learn. |
| **New computer** | Sign in on a new computer and AgenTidy asks whether to bring your setup over. |

You keep working in the agents you already use. AgenTidy looks after their configuration and does not replace them.

## Two ways to use it

Finding your agents and checking for missing files or exact duplicates happens on your computer. Judging whether a rule is clear, outdated or in conflict needs a language model, and there will be two ways to provide one:

| | Your own API key | Sign in |
|---|---|---|
| **Model** | Claude, OpenAI or Gemini, with your key | OpenAI's GPT, provided by us. The scan is planned to be free in the first release for anyone who signs in. |
| **Where your setup is stored** | On your computer only | On your computer and in our sync service |
| **What leaves your computer** | The files you choose to check, sent to the provider you picked | The files you choose to check, sent through our server to OpenAI, and the setup you sync |
| **New computer** | Not included | Included |

AgenTidy syncs only agent configuration. It does not sync your work, such as code repositories, documents or videos.

## Design principles

- **It works on your real files.** Once you agree to a change, AgenTidy edits or overwrites the configuration files your agents already read. If you stop using it, those files stay where they are and keep working.
- **Everything can be undone.** A snapshot is taken before each change, so you can see what changed and go back.
- **No scare tactics.** Findings come with evidence, and a healthy setup is reported as healthy.
- **Clear about sync.** Sync is only for signed-in users and runs on a service we host. It is not end-to-end encrypted, so the server can read what you sync. The apps are open source; the sync service is not.
- **You see what gets installed.** Before installing a recommendation, AgenTidy shows where it comes from and what it will run on your computer.
- **Honest status.** "Copied", "recognized by the agent" and "tested" are different things and are shown separately.
- **Secrets are not ordinary settings.** Tokens and login sessions are kept apart from the configuration that syncs. Before an AI check, AgenTidy replaces the keys and passwords it recognizes with `[removed]`. It can miss some, so you choose which files are sent.
- **Native.** Each app is built with its own system's interface framework and follows its conventions.

## Supported agents

The first release is planned to support Claude Code, Codex and Gemini from Google. More will follow. Which Gemini apps are covered first, Antigravity or Gemini CLI, has not been decided.

The same agent can be on a computer twice, once in the terminal and once inside its desktop app, and the two update separately. AgenTidy will list both versions and report a problem they share only once. It looks at agents installed on your computer, so it has nothing to check if you only use them in a browser.

## Try the Mac app

You need macOS 15 or later and Xcode 27.

1. Open `mac/AgenTidy.xcodeproj` and run the `AgenTidy` scheme.
2. Scan your own Mac. Scanning only reads files, and nothing leaves your computer unless you sign in, choose the files and press **Send**.
3. Press **Auto-Fix** to see what would change, from the scan and from the AI check together. Untick what you want to keep, pick another option where there is one, then press **Fix**. You can also go through the findings one by one. AgenTidy edits the real files and keeps what it needs to undo the change in `~/Library/Application Support/AgenTidy/History`. Undo it from **History**. If the lines to change are different since the scan, AgenTidy leaves them alone and asks you to scan again.
4. Use **Demo** in the menu bar to switch to sample data, with four starting points: someone with a lot set up, someone new to agents, an existing user on a new Mac, and someone with no agents installed. The second and third look the same until you sign in, because nothing on a new Mac says whether you have used AgenTidy before. **This Mac** in the same menu takes you back.

The screen for recommendations is hidden for now. To see it, set `showsDiscover` to `true` in `mac/AgenTidy/Model/MainSection.swift`.

Every file, finding and catalog item in the sample data is invented. With sample data, sign-in accepts any email and any code, and nothing you type is saved or sent. Please don't enter a real API key.

To try fixes without touching your own files, start the app with `-atHome <folder>`. It treats that folder as your home folder and keeps the history there too. The tests in `mac/AgenTidyTests` cover the scan, the checks, changing and undoing files, and the removal of keys. They never look at your real home folder.

Builds are signed to run on your own Mac only, so you don't need a developer account. The Keychain may ask again after each build, because macOS sees it as a new app. To avoid that, put your own `CODE_SIGN_IDENTITY` and `DEVELOPMENT_TEAM` in `mac/Signing.local.xcconfig`, which Git ignores.

The Xcode project is generated from `mac/project.yml` with [XcodeGen](https://github.com/yonaskolb/XcodeGen). Run `xcodegen generate` in `mac/` after adding or removing files.

The 3D pictures are rendered with [Blender](https://www.blender.org) from `mac/Art/render.py`, then cropped for the asset catalog.

## Contributing

Questions, ideas and stories about managing your own agent setup are welcome in [Issues](https://github.com/signerlabs/agentidy/issues).

Everything in this repository is written in English, including code comments, commit messages and documentation.

## License

[MIT](LICENSE)

Product names and icons, including those of Claude, Codex and Gemini, belong to their owners. They are used here only to identify the products and are not covered by the MIT license. AgenTidy is not affiliated with Anthropic, OpenAI or Google.

---

Maintained by [SignerLabs](https://github.com/signerlabs).
