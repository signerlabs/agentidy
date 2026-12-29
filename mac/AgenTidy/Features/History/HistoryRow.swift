import SwiftUI

/// One change on the timeline.
struct HistoryRow: View {
    let entry: HistoryEntry
    let isLast: Bool

    @Environment(AppStore.self) private var store

    var body: some View {
        HStack(alignment: .top, spacing: 18) {
            VStack(spacing: 6) {
                Image(systemName: entry.symbol)
                    .font(.system(size: 15, weight: .bold))
                    .foregroundStyle(entry.isUndone ? AnyShapeStyle(.secondary) : AnyShapeStyle(.white))
                    .frame(width: 38, height: 38)
                    .background(entry.isUndone ? AnyShapeStyle(.primary.opacity(0.08)) : AnyShapeStyle(.tint), in: .circle)
                if !isLast {
                    Capsule()
                        .fill(.primary.opacity(0.1))
                        .frame(width: 2)
                        .frame(maxHeight: .infinity)
                }
            }
            VStack(alignment: .leading, spacing: 4) {
                Text(entry.title)
                    .font(.itemTitle)
                    .strikethrough(entry.isUndone)
                    .foregroundStyle(entry.isUndone ? .secondary : .primary)
                    .fixedSize(horizontal: false, vertical: true)
                Text(entry.files.count > 3 ? "\(entry.files.count) files" : entry.files.formatted())
                    .font(.detail)
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
                    .truncationMode(.middle)
                // What the change did to what the agents read, counted from the files as they are now.
                if !entry.isUndone, let effect = entry.effect.map(store.shown) {
                    VStack(alignment: .leading, spacing: 5) {
                        if let gain = effect.gain {
                            Label {
                                Text(gain)
                                    .foregroundStyle(.primary.opacity(0.85))
                            } icon: {
                                Image(systemName: "checkmark.circle.fill")
                                    .foregroundStyle(.tint)
                            }
                        }
                        ForEach(effect.noticeable) { change in
                            HStack(spacing: 6) {
                                ToolBadge(tool: change.tool, size: 16)
                                Text(change.scope.title)
                                Text(change.signedText)
                                    .monospacedDigit()
                                    .foregroundStyle(.primary.opacity(0.85))
                                // Only worth a mention when the count came out differently.
                                if let planned = entry.planned?.changes.first(where: { $0.id == change.id }), planned != change {
                                    Text("planned \(planned.signedText)")
                                        .monospacedDigit()
                                }
                            }
                        }
                        Text(summary(of: effect))
                    }
                    .font(.detail)
                    .foregroundStyle(.secondary)
                    .padding(.top, 5)
                }
            }
            .padding(.top, 1)
            .padding(.bottom, 30)
            Spacer(minLength: Metrics.medium)
            Text(entry.date, format: Calendar.current.isDateInToday(entry.date) ? .dateTime.hour().minute() : .dateTime.month().day())
                .foregroundStyle(.secondary)
                .monospacedDigit()
                .frame(height: 38)
            Group {
                if entry.isUndone {
                    Text("Undone")
                        .foregroundStyle(.secondary)
                } else {
                    Button("Undo") { store.undo(entry) }
                        .buttonStyle(.pill(.quiet))
                        .accessibilityIdentifier("history.undo")
                }
            }
            .frame(width: 80, height: 38, alignment: .trailing)
        }
    }

    /// What the numbers under a change are, or why there are none.
    private func summary(of effect: ContextEffect) -> String {
        effect.sameSize ?? (effect == entry.planned ? "In tokens, after the change. Same as planned." : "In tokens, after the change.")
    }
}
