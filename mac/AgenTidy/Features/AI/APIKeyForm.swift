import SwiftUI

/// Picks a provider and adds a key for it, or uses the one that is saved.
struct APIKeyForm: View {
    let cancel: () -> Void
    let finish: () -> Void

    @Environment(AppStore.self) private var store
    @State private var provider = APIProvider.claude
    @State private var key = ""
    /// The user wants another key than the saved one.
    @State private var isReplacing = false
    @State private var isWorking = false
    @State private var problem: ServiceProblem?

    private var hasSavedKey: Bool { store.savedKeys.contains(provider) && !isReplacing }

    var body: some View {
        SheetFrame(title: "Use your API key", subtitle: "It stays in this Mac’s Keychain. The provider bills you for what you use: a few cents for a small setup, a dollar or more for a large one.") {
            CapsulePicker(options: APIProvider.allCases.map { CapsuleOption(value: $0, title: $0.name) }, selection: $provider, name: "ai.provider")
            if hasSavedKey {
                HStack(spacing: Metrics.small) {
                    Label("Saved in your Keychain", systemImage: "checkmark.circle.fill")
                        .foregroundStyle(.tint)
                    Spacer()
                    Button("Replace") { isReplacing = true }
                        .accessibilityIdentifier("ai.keyReplace")
                    Button("Remove") { store.removeKey(for: provider) }
                        .accessibilityIdentifier("ai.keyRemove")
                }
                .buttonStyle(.pill(.quiet))
                .padding(.leading, 14)
                .padding(.trailing, 8)
                .frame(height: 54)
                .card()
            } else {
                SecureField("\(provider.name) API key", text: $key)
                    .largeField()
                    .accessibilityIdentifier("ai.keyField")
                Link(destination: provider.keyPage) {
                    Label("Get a key from \(provider.company)", systemImage: "arrow.up.right")
                }
                .foregroundStyle(.tint)
            }
            if provider == .gemini {
                Label("On Google’s free tier, Google may use what you send to improve its products.", systemImage: "info.circle")
                    .foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
            if let problem {
                Label(problem.message, systemImage: "exclamationmark.circle")
                    .foregroundStyle(.red)
                    .fixedSize(horizontal: false, vertical: true)
                    .accessibilityIdentifier("ai.keyProblem")
            }
            if store.isDemo {
                Label("Sample data. Don’t enter a real key.", systemImage: "theatermasks")
                    .font(.detail)
                    .foregroundStyle(.secondary)
            }
        } actions: {
            Spacer()
            if isWorking {
                ProgressView()
                    .controlSize(.small)
            }
            Button("Cancel", role: .cancel, action: cancel)
                .keyboardShortcut(.cancelAction)
            Button("Continue", action: advance)
                .buttonStyle(.pill(.primary))
                .keyboardShortcut(.defaultAction)
                .disabled(isWorking || (!hasSavedKey && trimmed.isEmpty))
                .accessibilityIdentifier("ai.keyContinue")
        }
        .onAppear { if let current = store.aiProvider { provider = current } }
        .onChange(of: provider) {
            key = ""
            problem = nil
            isReplacing = false
        }
    }

    private var trimmed: String { key.trimmingCharacters(in: .whitespacesAndNewlines) }

    private func advance() {
        if hasSavedKey {
            store.useKey(for: provider)
            return finish()
        }
        isWorking = true
        problem = nil
        Task {
            do throws(ServiceProblem) {
                try await store.addKey(trimmed, for: provider)
                key = ""
                finish()
            } catch {
                problem = error
            }
            isWorking = false
        }
    }
}
