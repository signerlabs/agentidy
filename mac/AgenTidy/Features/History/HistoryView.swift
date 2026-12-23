import SwiftUI

struct HistoryView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        if store.history.isEmpty {
            EmptyPage(
                art: "Art/plates",
                title: "No changes yet",
                message: "AgenTidy’s changes show up here. You can undo each one."
            ) { EmptyView() }
        } else {
            VStack(spacing: 0) {
                PageHeader(title: "History", subtitle: "Every change AgenTidy has made. You can undo each one.") { EmptyView() }
                ScrollView {
                    LazyVStack(spacing: 0) {
                        ForEach(store.history) { entry in
                            HistoryRow(entry: entry, isLast: entry.id == store.history.last?.id)
                        }
                    }
                    .padding(.horizontal, Metrics.page)
                    .padding(.top, Metrics.small)
                    .padding(.bottom, Metrics.page)
                }
            }
        }
    }
}
