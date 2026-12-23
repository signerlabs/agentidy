import SwiftUI

/// What the account keeps of this Mac's setup, and which computers may get it.
struct BackupView: View {
    @Environment(AppStore.self) private var store
    @State private var isDeleting = false
    @State private var isReplacingCode = false
    @State private var leaving: BackupStatus.Computer?

    var body: some View {
        Group {
            if let cloud = store.cloud { content(cloud) } else { signedOut }
        }
        .task(id: store.accountEmail) {
            await store.prepareBackup()
            // Someone may be waiting at another computer right now.
            while !Task.isCancelled, store.isSignedIn {
                await store.checkCloud()
                try? await Task.sleep(for: .seconds(10))
            }
        }
    }

    private var signedOut: some View {
        EmptyPage(
            art: "Art/cloud",
            title: "Take your setup to your next Mac",
            message: "Sign in to back up your rules, skills, MCP servers and list of plugins. On a new Mac you get them back in a minute."
        ) {
            Button("Sign In") { store.sheet = .signIn }
                .buttonStyle(.pill(.primary, isLarge: true))
                .accessibilityIdentifier("backup.signIn")
        }
    }

    @ViewBuilder
    private func content(_ cloud: CloudStore) -> some View {
        if let status = cloud.status {
            if status.needsApproval {
                locked(cloud)
            } else if status.backups.isEmpty {
                empty(cloud)
            } else {
                overview(cloud, status)
            }
        } else if let problem = cloud.problem {
            EmptyPage(art: "Art/cloud", title: "Can’t get your backups", message: problem.message) {
                Button("Try Again") { Task { await store.checkCloud() } }
                    .buttonStyle(.pill(.primary, isLarge: true))
                    .accessibilityIdentifier("backup.retry")
            }
        } else {
            ProgressView()
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
    }

    private func empty(_ cloud: CloudStore) -> some View {
        EmptyPage(
            art: "Art/cloud",
            title: "Back up your setup",
            message: "Your rules, skills, MCP servers and list of plugins, ready for your next Mac. Keys and passwords stay here."
        ) {
            VStack(spacing: Metrics.medium) {
                Button("Back Up…") { store.sheet = .backUp }
                    .buttonStyle(.pill(.primary, isLarge: true))
                    .accessibilityIdentifier("backup.start")
                problemLine(cloud)
            }
        }
    }

    private func locked(_ cloud: CloudStore) -> some View {
        EmptyPage(
            art: "Art/cloud",
            title: "Your setup is waiting",
            message: "It was saved from \(cloud.latest?.device ?? "another computer"). Approve this Mac there, or use your recovery code, and it’s yours."
        ) {
            VStack(spacing: Metrics.medium) {
                Button("Continue…") { store.sheet = .restore(nil) }
                    .buttonStyle(.pill(.primary, isLarge: true))
                    .accessibilityIdentifier("backup.approve")
                Button("Start over without it…", role: .destructive) { isDeleting = true }
                    .buttonStyle(.plain)
                    .foregroundStyle(.secondary)
                    .accessibilityIdentifier("backup.startOver")
                problemLine(cloud)
            }
        }
        .modifier(deletion(cloud))
    }

    // MARK: With backups

    private func overview(_ cloud: CloudStore, _ status: BackupStatus) -> some View {
        VStack(spacing: 0) {
            PageHeader(title: "Backup", subtitle: subtitle(cloud)) {
                if cloud.isBackingUp {
                    ProgressView()
                        .controlSize(.small)
                        .frame(height: 36)
                }
                Button("Back Up Now") { Task { await store.backUp() } }
                    .buttonStyle(.pill(cloud.freshness == .current ? .quiet : .primary))
                    .disabled(cloud.isBackingUp)
                    .accessibilityIdentifier("backup.now")
            }
            ScrollView {
                VStack(alignment: .leading, spacing: 34) {
                    problemLine(cloud)
                    if !status.waiting.isEmpty {
                        section("Wants your setup") {
                            ForEach(status.waiting) { requestRow($0) }
                        }
                    }
                    section("Backups") {
                        ForEach(status.backups) { backupRow($0, isNewest: $0.id == status.latest?.id) }
                    }
                    section("Computers") {
                        ForEach(status.devices) { computerRow($0) }
                    }
                    section("If you lose every computer") {
                        HStack(spacing: Metrics.medium) {
                            Text("Only your recovery code brings your setup back then.")
                                .foregroundStyle(.secondary)
                                .frame(maxWidth: .infinity, alignment: .leading)
                            Button("New Code…") { isReplacingCode = true }
                                .buttonStyle(.pill(.quiet))
                                .accessibilityIdentifier("backup.newCode")
                        }
                    }
                    HStack(alignment: .top, spacing: Metrics.medium) {
                        Text("Stored on Cloudflare for your account. Not end-to-end encrypted: AgenTidy could read it. Keys and passwords we spot are taken out before it leaves your Mac.")
                            .lineSpacing(2)
                            .foregroundStyle(.secondary)
                            .frame(maxWidth: .infinity, alignment: .leading)
                        Button("Delete All…", role: .destructive) { isDeleting = true }
                            .buttonStyle(.pill(.quiet))
                            .accessibilityIdentifier("backup.delete")
                    }
                }
                .padding(.horizontal, Metrics.page)
                .padding(.top, Metrics.small)
                .padding(.bottom, Metrics.page)
            }
        }
        .modifier(deletion(cloud))
        .confirmationDialog("Get a new recovery code?", isPresented: $isReplacingCode) {
            Button("New Code") {
                Task {
                    await cloud.makeRecoveryCode()
                    if cloud.recoveryCode != nil { store.sheet = .recoveryCode }
                }
            }
        } message: {
            Text("The old one stops working.")
        }
        .confirmationDialog("Remove \(leaving?.name ?? "")?", isPresented: Binding(get: { leaving != nil }, set: { if !$0 { leaving = nil } }), presenting: leaving) { computer in
            Button("Remove", role: .destructive) { Task { await cloud.remove(computer) } }
        } message: { _ in
            Text(status.devices.count == 1
                ? "It’s the only one left. After this, only your recovery code opens your backups."
                : "It can’t get your backups anymore until you approve it again. The files on it stay.")
        }
    }

    private func subtitle(_ cloud: CloudStore) -> String {
        switch cloud.freshness {
        case .never: "This Mac isn’t backed up yet."
        case .changed: "Your setup has changed since the last backup."
        case .current: "Everything on this Mac is backed up."
        }
    }

    @ViewBuilder
    private func problemLine(_ cloud: CloudStore) -> some View {
        if let problem = cloud.problem {
            Label(problem.message, systemImage: "exclamationmark.circle")
                .foregroundStyle(.red)
                .fixedSize(horizontal: false, vertical: true)
                .accessibilityIdentifier("backup.problem")
        }
    }

    private func section(_ title: String, @ViewBuilder content: () -> some View) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(title)
                .font(.sectionTitle)
                .accessibilityAddTraits(.isHeader)
            content()
        }
    }

    private func requestRow(_ request: BackupStatus.Request) -> some View {
        HStack(spacing: Metrics.small) {
            Image(systemName: "laptopcomputer.and.arrow.down")
                .font(.system(size: 22))
                .foregroundStyle(.tint)
                .frame(width: 40)
            Text(request.name)
                .font(.itemTitle)
            Spacer(minLength: Metrics.medium)
            Button("Review…") { store.sheet = .approve(request) }
                .buttonStyle(.pill(.primary))
                .accessibilityIdentifier("backup.review.\(request.id)")
        }
        .padding(.horizontal, 18)
        .frame(height: 68)
        .background(.tint.opacity(0.13), in: .rect(cornerRadius: Metrics.corner))
    }

    private func backupRow(_ backup: BackupStatus.Saved, isNewest: Bool) -> some View {
        HStack(spacing: Metrics.medium) {
            VStack(alignment: .leading, spacing: 3) {
                Text(backup.date.formatted(.dateTime.month(.wide).day().hour().minute()))
                    .font(.itemTitle)
                Text("\(backup.device) · \(backup.contents)")
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
            }
            Spacer(minLength: Metrics.small)
            Button("Restore…") { store.sheet = .restore(backup) }
                .buttonStyle(.pill(.quiet))
                .accessibilityIdentifier(isNewest ? "backup.restore" : "backup.restore.\(backup.id)")
        }
        .padding(.horizontal, 18)
        .frame(height: 68)
        .card()
    }

    private func computerRow(_ computer: BackupStatus.Computer) -> some View {
        HStack(spacing: Metrics.medium) {
            Image(systemName: "desktopcomputer")
                .font(.system(size: 22))
                .foregroundStyle(.tint)
                .frame(width: 40)
            Text(computer.name)
                .font(.itemTitle)
            if computer.isCurrent { Tag(title: "This Mac", color: .mint) }
            Spacer(minLength: Metrics.medium)
            Button("Remove…") { leaving = computer }
                .buttonStyle(.pill(.quiet))
                .accessibilityIdentifier("backup.remove.\(computer.id)")
        }
        .padding(.horizontal, 18)
        .frame(height: 60)
        .card()
    }

    private func deletion(_ cloud: CloudStore) -> DeleteBackupsDialog {
        DeleteBackupsDialog(isPresented: $isDeleting, delete: { Task { await cloud.deleteEverything() } })
    }
}
