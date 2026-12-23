import SwiftUI

struct RootView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        @Bindable var store = store
        ZStack {
            Backdrop()
            Group {
                switch store.stage {
                case .welcome, .scanning, .summary: IntroView()
                case .firstSetup: FirstSetupView()
                case .main: MainView()
                }
            }
            .transition(.swap)
        }
        .ignoresSafeArea()
        .font(.content)
        .sheet(item: $store.sheet) { sheet in
            switch sheet {
            case .aiSetup: AISetupSheet()
            case .signIn: SignInSheet()
            case .account: AccountSheet()
            case .fixAll: FixAllSheet(findings: store.openProblems)
            case .catalogItem(let item): CatalogItemSheet(item: item)
            case .backUp: BackUpSheet()
            case .recoveryCode: RecoveryCodeSheet()
            case .restore(let backup): RestoreSheet(chosenBackup: backup)
            case .approve(let request): ApproveSheet(request: request)
            }
        }
        .task(id: store.accountEmail) {
            await store.checkCloud()
            if store.usesNetwork { await store.refreshGuidance() }
        }
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in
            // Another computer may have asked in the meantime.
            Task { await store.checkCloud() }
        }
        .alert(store.changeProblem?.title ?? "", isPresented: Binding(get: { store.changeProblem != nil }, set: { if !$0 { store.changeProblem = nil } }), presenting: store.changeProblem) { problem in
            switch problem {
            case .fileChanged, .someLeft(_, _, because: .fileChanged): Button("Scan Again", action: store.scan)
            case .cannotUndo(_, let copy?): Button("Show Original") { NSWorkspace.shared.activateFileViewerSelecting([copy]) }
            default: EmptyView()
            }
            Button("OK", role: .cancel) {}
        } message: { problem in
            Text(problem.message)
        }
    }
}
