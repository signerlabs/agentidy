import SwiftUI

struct MainView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        HStack(spacing: 0) {
            SidebarView()
                .frame(width: Metrics.sidebarWidth)
            Group {
                switch store.section {
                case .checkup: CheckupView()
                case .discover: DiscoverView().contentPanel()
                case .setup: SetupView().contentPanel()
                case .history: HistoryView().contentPanel()
                case .backup: BackupView().contentPanel()
                }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
    }
}
