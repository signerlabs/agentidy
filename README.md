# AgenTidy

**Tidy up your agent. Get it set up properly, without learning its configuration.**

AgenTidy is an open-source desktop app that scans your computer for agents such as Claude Code and Codex, checks how their rules, skills, MCP servers and plugins are set up, and suggests what to fix. Recommending skills, MCP servers and plugins that suit how you work is planned for a later release. There is a native app for the Mac and one for Windows.

Website: [agentidy.app](https://agentidy.app)

> **Status: early version.** [`mac/`](mac) holds the Mac app and [`windows/`](windows) the Windows app. Everything below works in both unless it says "planned". Download them from [agentidy.app](https://agentidy.app), or build them yourself.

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
| **Before and after** | Shows how much more or less your agents read with a fix, in tokens, and counts again once it is made. |
| **First setup** | Nothing to check yet? Answer a few questions and get a first set of rules. No configuration files to learn. |
| **Backup** | Keeps your rules, skills, MCP servers and list of plugins in your account, and puts them on your next computer, Mac or PC. |
| **Reminders** | Optional. Once a day, tells you when something new is broken or a vendor changed its advice. |
| **Updates** | A copy built for release looks for a newer version once a day and installs it when you agree. |
| **Recommendations** | Planned for a later release. A short list of skills, MCP servers and plugins picked for your setup, with the reason and source for each. |

You keep working in the agents you already use. AgenTidy looks after their configuration and does not replace them.

### What the checkup looks for

Your computer finds these on its own, without a language model:

- links that lead nowhere, and rules that import a file that isn't there
- rule files and skills an agent never reads because of where they are or how they start
- rules that are longer than what Codex reads
- the same rule twice in a file, and skills with the same name in several places
- MCP servers whose program isn't installed or whose key is missing
- keys and passwords written into files that are shared
- plugins that bring a skill or an MCP server you already have
- skills you haven't used for a long time, as a suggestion only

Whether a rule is unclear, outdated or contradicts another one needs a language model. That is the AI check, and it only runs when you start it.

### What a fix does to what your agents read

Rules and skills take up room in every conversation. With each fix, AgenTidy shows what an agent reads before and after it: with every request, only in one project, or only when it is used. Once the fix is made, it counts again from the changed files and tells you if that came out differently. **History** keeps the result of each change, and shows all of them together.

- **These are estimates.** They are worked out on your computer from your rule files and skills, and nothing is sent for them. An estimate is usually within 10% of the maker's own count. That was measured with the models behind Codex and Gemini. For Claude it hasn't been measured yet, and the app says so.
- **Not counted:** MCP servers, plugins, what an agent has noted for itself, and its own instructions.
- **More can be right.** When an agent starts reading a rule file it used to skip, the number goes up. The app then says what the agent reads now and didn't before.
- **No promise about money or quality.** Much of what is read again and again is cached and costs less, and fewer tokens don't make an agent better at its work. AgenTidy gives no number for either.

## The AI check

It runs on your own API key, from Anthropic, OpenAI or Google. You don't need an account with us.

- **Where your key is:** in the Keychain on a Mac, in Credential Manager on Windows. It is only sent to the provider it belongs to.
- **What leaves your computer:** what you choose to check, sent straight to that provider and never through our server. Of a skill, the AI check sends the description. Of an MCP server, it sends the name and the command.
- **What it costs:** your provider bills you for what you use. That is a few cents for a small setup and a dollar or more for a large one. After a check, AgenTidy shows how many tokens it used, as the provider counted them.

A check asks more than one question. A large setup is split by what an agent reads together, each part is checked on its own, and what was found is reviewed once more before you see it. It therefore uses more tokens than the files alone.

## Backup and a new computer

Backing up needs an account. You see everything that will be sent before the first backup.

- **What is in it:** rules, skills with their files, MCP servers and the names of your plugins. Not your work, such as code repositories, documents or videos.
- **What stays on your computer:** the keys and passwords AgenTidy recognizes, and sign-ins. On the new computer you type the keys again.
- **A new computer has to be approved** on one you already use. If you have lost them all, the recovery code you got with the first backup does it.
- **Nothing is overwritten unless you tick it.** The full command of each MCP server is shown before you restore it, and skills that can run something are marked.
- **Files only go where rules and skills belong.** A backup can't reach your shell profile, login items or anything else.
- **What is left to do is listed:** programs to install, services to sign in to, plugins to add, project folders to copy.

It is a backup, not a sync: changes don't travel between your computers on their own.

A backup from a Mac can be restored on Windows and the other way round. Paths are kept relative to your home folder. An MCP server whose command only exists on the other system is restored as it was, so it may need changing.

## Updates

The Mac app updates itself with [Sparkle](https://sparkle-project.org), the Windows app with [Velopack](https://velopack.io).

- **Once a day** a copy built for release asks agentidy.app whether there is a newer build. The request says which version of AgenTidy is asking, and nothing about you or your setup. You can turn this off in Settings and look yourself with **Check for Updates…**, in the app menu on a Mac and in Settings on Windows.
- **You decide when it is installed,** unless you tell the updater to do it by itself from then on.
- **Updates are checked.** On a Mac, a copy only installs an update whose signature matches the key it carries. On Windows, updates come over HTTPS and are checked against the checksum in the feed, and the programs are signed by Signer Labs.
- **A build you run from Xcode or Visual Studio never looks for updates.**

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
3. Press **Auto-Fix** to see what would change, from the scan and from the AI check together. Untick what you want to keep and pick another option where there is one. The chart at the top follows. Then press **Fix**. You can also go through the findings one by one. AgenTidy edits the real files and keeps what it needs to undo the change in `~/Library/Application Support/AgenTidy/History`. Undo it from **History**. If the lines to change are different since the scan, AgenTidy leaves them alone and asks you to scan again.
4. When you run the app from Xcode, use **Demo** in the menu bar to switch to sample data, with four starting points: someone with a lot set up, someone new to agents, an existing user on a new Mac, and someone with no agents installed. **This Mac** in the same menu takes you back. Release builds leave this menu out.

Every file, finding and catalog item in the sample data is invented. With sample data, sign-in accepts any email and any code, and nothing you type is saved or sent. Please don't enter a real API key there.

The screens for recommendations and for everything you have set up are hidden for now. See `mac/AgenTidy/Model/MainSection.swift`.

## Try the Windows app

You need 64-bit Windows 10, version 2004 or later, or Windows 11. Download the installer from [agentidy.app](https://agentidy.app). It installs for you only and doesn't ask for an administrator.

It does what the Mac app does, with these differences:

- What it needs to undo a change is in `%LOCALAPPDATA%\SignerLabs\AgenTidy\History`.
- Projects outside your home folder are scanned too, when they are on a drive inside the PC. They are not part of a backup.
- Where the Mac app links one rule file to another, the Windows app writes an `@AGENTS.md` import instead, because links need extra rights on Windows.
- It looks at agents installed in Windows, not at those inside WSL.

To build it you need the .NET SDK named in `windows/global.json`:

```powershell
cd windows
dotnet run --project src/AgenTidy.App
dotnet test --project tests/AgenTidy.Core.Tests
```

`windows/src/AgenTidy.Core` reads, checks and changes files and has no interface. `windows/src/AgenTidy.App` is the interface, in WinUI 3. `windows/scripts/release.ps1` builds the installer and the update feed.

### For development

| Start the app with | |
|---|---|
| `-atHome <folder>` | Treats that folder as your home folder and keeps the history there too, so your own files stay as they are. |
| `-atDevice <name>` | Acts as another computer with that name, to try a backup and a restore on one computer. |
| `-atServer <address>` | Uses another server than `https://api.agentidy.app`. |
| `-atProvider <address>` | Sends AI checks there instead of to Anthropic, OpenAI or Google. |
| `-atUpdateFeed <address>` | Windows only. Looks for updates there. |

The others work in both apps. The tests in `mac/AgenTidyTests` and `windows/tests` cover the scan, the checks, what agents read and how it is counted, changing and undoing files, the removal of keys, backing up and restoring, and the answers of an AI. `StoryTests` follows four people from beginning to end. None of them looks at your real home folder. `mac/AgenTidyUITests` clicks through the app with sample data.

What vendors currently advise comes from the server and is also in `mac/AgenTidy/Resources/Guidance.json`, for people who never sign in.

What an agent reads is worked out in `LoadCounter`, from what each vendor documents, and turned into tokens in `TokenEstimate`. Both say what they are based on, where they fall short and when that was checked.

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
