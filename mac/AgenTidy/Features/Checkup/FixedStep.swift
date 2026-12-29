import SwiftUI

/// After Auto-Fix: what the agents read now, counted again from the files as they are.
struct FixedStep: View {
    /// How many fixes were made.
    let count: Int
    /// What they did to what the agents read, fix by fix.
    let effects: [ContextEffect]
    /// Why some of them could not be made.
    let problem: ChangeProblem?
    /// What the agents read before the fixes.
    let before: [ContextLoad]
    /// The lines the user saw before agreeing.
    let planned: [LoadChange]

    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        let lines = LoadChange.lines(from: store.shown(before), to: store.shown(store.loads()))
        // What the agents can read or use now and couldn't before.
        let gains = effects.compactMap(\.gain).reduce(into: [String]()) { if !$0.contains($1) { $0.append($1) } }
        SheetFrame(
            title: count == 1 ? "Fixed" : "Fixed \(count)",
            subtitle: "AgenTidy looked again, now that the files have changed. New conversations pick this up."
        ) {
            if !gains.isEmpty {
                VStack(alignment: .leading, spacing: 9) {
                    ForEach(gains, id: \.self) { gain in
                        Label {
                            Text(gain)
                        } icon: {
                            Image(systemName: "checkmark.circle.fill")
                                .foregroundStyle(.tint)
                        }
                    }
                }
            }
            if let problem {
                Label("\(problem.title). \(problem.message)", systemImage: "exclamationmark.circle")
                    .foregroundStyle(.red)
                    .fixedSize(horizontal: false, vertical: true)
                    .accessibilityIdentifier("fixAll.problem")
            }
            if lines.isEmpty {
                if let sameSize = ContextEffect.joining(effects)?.sameSize { Text(sameSize) }
            } else {
                VStack(alignment: .leading, spacing: 12) {
                    LoadChart(title: "What your agents read", lines: lines, afterTitle: "Now")
                    Text((lines == planned ? "Same as planned. " : "Not quite as planned: these are the numbers after the change. ") + LoadChart.basis(of: lines))
                        .font(.detail)
                        .foregroundStyle(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
                .padding(Metrics.medium)
                .card()
            }
        } actions: {
            Label("Undo anytime in History", systemImage: "arrow.uturn.backward")
                .foregroundStyle(.secondary)
            Spacer()
            Button("Done") { dismiss() }
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .accessibilityIdentifier("fixAll.done")
        }
    }
}
