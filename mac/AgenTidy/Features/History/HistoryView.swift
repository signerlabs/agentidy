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
                    // What the agents read before the first fix, and with every fix that hasn't been undone.
                    let lines = LoadChange.lines(from: store.shown(store.baseline), to: store.shown(store.loads()))
                    if !lines.isEmpty {
                        VStack(alignment: .leading, spacing: 12) {
                            LoadChart(title: "What your agents read", lines: lines, afterTitle: "Now")
                            Text(LoadChart.basis(of: lines) + " Before is how AgenTidy found it.")
                                .font(.detail)
                                .foregroundStyle(.secondary)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                        .padding(Metrics.medium)
                        .card()
                        .frame(maxWidth: Metrics.readingWidth)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .padding(.horizontal, Metrics.page)
                        .padding(.top, Metrics.small)
                        .padding(.bottom, Metrics.medium)
                    }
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
