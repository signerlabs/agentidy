import SwiftUI

struct InstallButton: View {
    let item: CatalogItem
    let kind: PillButtonStyle.Kind

    @Environment(AppStore.self) private var store

    var body: some View {
        if store.installing.contains(item.id) {
            ProgressView()
                .controlSize(.small)
                .padding(.trailing, Metrics.medium)
        } else if store.installedTools(for: item).isEmpty {
            // An ellipsis means the user sees what will run before anything happens.
            Button(item.runs.isEmpty ? "Install" : "Install…") {
                store.requestInstall(item)
            }
            .buttonStyle(.pill(kind))
            .fixedSize()
            .accessibilityIdentifier("discover.install.\(item.id)")
        } else {
            Label("Installed", systemImage: "checkmark")
                .fontWeight(.medium)
                .foregroundStyle(.secondary)
                .accessibilityIdentifier("discover.installed.\(item.id)")
        }
    }
}
