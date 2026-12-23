import SwiftUI

struct HistoryView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        if store.history.isEmpty {
            EmptyPage(
                art: "Art/plates",
                title: "No changes yet",
                message: "Everything CarryMind changes shows up here, and you can undo it."
            ) { EmptyView() }
        } else {
            VStack(spacing: 0) {
                PageHeader(title: "History", subtitle: "Every change, and the way back") { EmptyView() }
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
