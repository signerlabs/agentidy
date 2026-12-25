# AgenTidy

**Tidy up your agent. Get it set up properly, without learning its configuration.**

AgenTidy is an open-source desktop app that scans your computer for agents such as Claude Code and Codex, checks how their rules, skills, MCP servers and plugins are set up, and suggests what to fix. Recommending skills, MCP servers and plugins that suit how you work is planned for a later release. The Mac app is here. A native app for Windows is planned.

Website: [agentidy.app](https://agentidy.app)

> **Status: early version.** [`mac/`](mac) holds the Mac app. Everything below works in it unless it says "planned". Download it from [agentidy.app](https://agentidy.app), or build it yourself.

## Why

Agents can already read rules, call skills and connect to outside services. Keeping all of that in order is still hard:

- **Starting out.** You have to know which files to write, where they go, and some Markdown, JSON or TOML.
- **Over time.** Rules, skills and connections pile up. Some were written for older models and now get in the way, and it is hard to see where a rule comes from or what it affects.
- **Moving around.** The same preference is copied into several agents and drifts apart. On a new computer you rebuild it all by hand.

## What it does

| | |
|---|---|
| **Scan** | Finds which agents are installed and where each one keeps its rules, skills, MCP servers and plugins. |
| **Checkup** | Shows what is misplaced, duplicated, conflicting, broken or outdated. Each finding shows the file, the original text and the reason. |
| **Fixes** | Shows the exact change first, makes it in the real files once you agree, and can undo it. |
| **First setup** | Nothing to check yet? Answer a few questions and get a first set of rules. No configuration files to learn. |
| **Backup** | Keeps your rules, skills, MCP servers and list of plugins in your account, and puts them on your next Mac. |
| **Reminders** | Optional. Once a day, tells you when something new is broken or a vendor changed its advice. |
| **Updates** | A copy built for release looks for a newer version once a day and installs it when you agree. |
| **Recommendations** | Planned for a later release. A short list of skills, MCP servers and plugins picked for your setup, with the reason and source for each. |

You keep working in the agents you already use. AgenTidy looks after their configuration and does not replace them.

### What the checkup looks for

Your Mac finds these on its own, without a language model:

- links that lead nowhere, and rules that import a file that isn't there
- rule files and skills an agent never reads because of where they are or how they start
- rules that are longer than what Codex reads
- the same rule twice in a file, and skills with the same name in several places
- MCP servers whose program isn't installed or whose key is missing
- keys and passwords written into files that are shared
- plugins that bring a skill or an MCP server you already have
- skills you haven't used for a long time, as a suggestion only

Whether a rule is unclear, outdated or contradicts another one needs a language model. That is the AI check, and it only runs when you start it.

## Two ways to use the AI check

| | Your own API key | Sign in |
|---|---|---|
| **Model** | Claude, OpenAI or Gemini, with your key | OpenAI's GPT, provided by us. Free in the first release for anyone who signs in, with a daily limit. |
| **What leaves your Mac** | What you choose to check, sent straight to the provider you picked | What you choose to check, sent through our server to OpenAI |
| **Where your key is** | In your Mac's Keychain | You don't need one |
| **Backup** | Not included | Included, if you turn it on |

Of a skill, the AI check sends the description. Of an MCP server, it sends the name and the command.

A check asks more than one question. A large setup is split by what an agent reads together, each part is checked on its own, and what was found is reviewed once more before you see it. With your own key, a check of a large setup therefore uses more tokens than its files alone.

## Backup and a new Mac

Backing up needs an account. You see everything that will be sent before the first backup.

- **What is in it:** rules, skills with their files, MCP servers and the names of your plugins. Not your work, such as code repositories, documents or videos.
- **What stays on your Mac:** the keys and passwords AgenTidy recognizes, and sign-ins. On the new Mac you type the keys again.
- **A new Mac has to be approved** on one you already use. If you have lost them all, the recovery code you got with the first backup does it.
- **Nothing is overwritten unless you tick it.** The full command of each MCP server is shown before you restore it, and skills that can run something are marked.
- **Files only go where rules and skills belong.** A backup can't reach your shell profile, login items or anything else.
- **What is left to do is listed:** programs to install, services to sign in to, plugins to add, project folders to copy.

It is a backup, not a sync: changes don't travel between your Macs on their own.

## Updates

The app updates itself with [Sparkle](https://sparkle-project.org).

- **Once a day** a copy built for release asks agentidy.app whether there is a newer build. The request says which version of AgenTidy is asking, and nothing about you or your setup. You can turn this off in Settings and look yourself with **Check for Updates…** in the app menu.
- **You decide when it is installed,** unless you tell the updater to do it by itself from then on.
- **Updates are signed.** A copy only installs an update whose signature matches the key it carries.
- **A build you run from Xcode never looks for updates.**

## Design principles

- **It works on your real files.** Once you agree to a change, AgenTidy edits or overwrites the configuration files your agents already read. If you stop using it, those files stay where they are and keep working.
- **Everything can be undone.** A snapshot is taken before each change, so you can see what changed and go back.
- **No scare tactics.** Findings come with evidence, and a healthy setup is reported as healthy.
- **Clear about the cloud.** Backups are only for signed-in users and are kept on a service we host. They are not end-to-end encrypted, so we could read them. You can delete them all at any time. The apps are open source; the service is not.
- **You see what will run.** Before it adds anything that runs on your computer, AgenTidy shows the full command.
- **Honest status.** After a restore, AgenTidy says what was put in place and what is still missing. It doesn't claim that an agent has used it.
- **Secrets are not ordinary settings.** Before an AI check or a backup, AgenTidy takes out the keys and passwords it recognizes. It can miss some, so you choose which files are sent to the AI and can look through a backup first.
- **Native.** Each app is built with its own system's interface framework and follows its conventions.

## Supported agents

Claude Code, Codex and Gemini from Google, in the terminal and as desktop apps. For Gemini that means Antigravity. More will follow.

The same agent can be on a computer twice, once in the terminal and once inside its desktop app, and the two update separately. AgenTidy lists both versions and reports a problem they share only once. It looks at agents installed on your computer, so it has nothing to check if you only use them in a browser.

## Try the Mac app

You need macOS 15 or later. Download the app from [agentidy.app](https://agentidy.app), or build it with Xcode 27.

1. Open the app. To build it instead, open `mac/AgenTidy.xcodeproj` and run the `AgenTidy` scheme.
2. Scan your own Mac. Scanning only reads files, and nothing leaves your computer until you start an AI check or a backup.
3. Press **Auto-Fix** to see what would change, from the scan and from the AI check together. Untick what you want to keep, pick another option where there is one, then press **Fix**. You can also go through the findings one by one. AgenTidy edits the real files and keeps what it needs to undo the change in `~/Library/Application Support/AgenTidy/History`. Undo it from **History**. If the lines to change are different since the scan, AgenTidy leaves them alone and asks you to scan again.
4. When you run the app from Xcode, use **Demo** in the menu bar to switch to sample data, with four starting points: someone with a lot set up, someone new to agents, an existing user on a new Mac, and someone with no agents installed. **This Mac** in the same menu takes you back. Release builds leave this menu out.

Every file, finding and catalog item in the sample data is invented. With sample data, sign-in accepts any email and any code, and nothing you type is saved or sent. Please don't enter a real API key there.

The screens for recommendations and for everything you have set up are hidden for now. See `mac/AgenTidy/Model/MainSection.swift`.

### For development

| Start the app with | |
|---|---|
| `-atHome <folder>` | Treats that folder as your home folder and keeps the history there too, so your own files stay as they are. |
| `-atDevice <name>` | Acts as another computer with that name, to try a backup and a restore on one Mac. |
| `-atServer <address>` | Uses another server than `https://api.agentidy.app`. |
| `-atProvider <address>` | Sends checks with your own key there instead of to Anthropic, OpenAI or Google. |

The tests in `mac/AgenTidyTests` cover the scan, the checks, changing and undoing files, the removal of keys, backing up and restoring, and the answers of an AI. `StoryTests.swift` follows four people from beginning to end. None of them looks at your real home folder. `mac/AgenTidyUITests` clicks through the app with sample data.

What vendors currently advise comes from the server and is also in `mac/AgenTidy/Resources/Guidance.json`, for people who never sign in.

`mac/scripts/release.sh` builds a signed and notarized DMG and the update feed for it. It needs a paid Apple developer account and a key to sign updates with. What to set is explained at the top of the file. A copy built this way reads its updates from the address in `mac/AgenTidy/Info.plist`. Start it with `-SUFeedURL <address>` to read another feed.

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
