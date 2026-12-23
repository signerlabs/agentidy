import SwiftUI

/// Asks to be let in, then waits for the other computer. The recovery code is the other way.
struct ApprovalStep: View {
    let source: String
    let finish: () -> Void

    @Environment(AppStore.self) private var store
    @Environment(\.dismiss) private var dismiss
    @State private var code = ""
    @State private var problem: ServiceProblem?
    @State private var isWorking = false
    @State private var wasTurnedDown = false

    var body: some View {
        SheetFrame(
            title: wasTurnedDown ? "\(source) said no" : "Approve this Mac on \(source)",
            subtitle: wasTurnedDown ? "Ask again, or use your recovery code." : "Open AgenTidy there and click Allow. This page goes on by itself.",
            width: 480
        ) {
            if wasTurnedDown {
                Button("Ask Again") { Task { await ask() } }
                    .buttonStyle(.pill(.quiet))
                    .accessibilityIdentifier("approval.askAgain")
            } else {
                HStack(spacing: 12) {
                    ProgressView()
                        .controlSize(.small)
                    Text("Waiting for \(source)…")
                        .foregroundStyle(.secondary)
                }
                .frame(maxWidth: .infinity)
                .padding(.vertical, Metrics.medium)
                .card()
            }
            VStack(alignment: .leading, spacing: 10) {
                Text("Don’t have it anymore?")
                    .fontWeight(.medium)
                TextField("Recovery code", text: $code, prompt: Text("Recovery code"))
                    .largeField()
                    .accessibilityIdentifier("approval.code")
            }
            if let problem {
                Label(problem == .badCode ? "That code isn’t right. Check it and try again." : problem.message, systemImage: "exclamationmark.circle")
                    .foregroundStyle(.red)
                    .fixedSize(horizontal: false, vertical: true)
                    .accessibilityIdentifier("approval.problem")
            }
        } actions: {
            Spacer()
            if isWorking {
                ProgressView()
                    .controlSize(.small)
            }
            Button("Cancel", role: .cancel) { dismiss() }
                .keyboardShortcut(.cancelAction)
            Button("Use Code", action: recover)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .disabled(isWorking || code.allSatisfy(\.isWhitespace))
                .accessibilityIdentifier("approval.useCode")
        }
        .task {
            await ask()
            while !Task.isCancelled {
                try? await Task.sleep(for: .seconds(store.isDemo ? 0.6 : 4))
                await store.cloud?.load()
                guard let status = store.cloud?.status, !Task.isCancelled else { continue }
                if status.device == .approved || !status.needsApproval { return finish() }
                if status.device == .unknown, problem == nil { wasTurnedDown = true }
            }
        }
    }

    private func ask() async {
        do throws(ServiceProblem) {
            try await store.cloud?.askForApproval()
            wasTurnedDown = false
        } catch {
            problem = error
        }
    }

    private func recover() {
        isWorking = true
        problem = nil
        Task {
            do throws(ServiceProblem) { try await store.cloud?.recover(with: code) } catch { problem = error }
            isWorking = false
        }
    }
}
