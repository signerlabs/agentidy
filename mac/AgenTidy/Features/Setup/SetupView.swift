import SwiftUI

struct SetupView: View {
    @Environment(AppStore.self) private var store
    @State private var kind: AssetKind?

    private let toolColumn: Double = 92

    private var items: [SetupItem] {
        store.setupItems.filter { kind == nil || $0.kind == kind }
    }

    var body: some View {
        if store.setupItems.isEmpty {
            EmptyPage(
                art: "Art/kind-rules",
                title: "Nothing set up yet",
                message: "Answer four questions and your AI tools will know how you like to work."
            ) {
                Button("Get Started") { store.stage = .firstSetup }
                    .buttonStyle(.pill(.primary, isLarge: true))
                    .accessibilityIdentifier("setup.getStarted")
            }
        } else {
            VStack(alignment: .leading, spacing: 0) {
                PageHeader(title: "My Setup", subtitle: "Turn something on for a tool and it can use it too. No need to copy files around.") { EmptyView() }
                CapsulePicker(options: kinds, selection: $kind, name: "setup")
                    .padding(.horizontal, Metrics.page)
                    .padding(.bottom, Metrics.small)
                ScrollView {
                    LazyVStack(spacing: 0, pinnedViews: .sectionHeaders) {
                        Section {
                            ForEach(items) { item in
                                row(item)
                                Divider()
                                    .padding(.leading, 60)
                            }
                        } header: {
                            header
                        }
                    }
                    .padding(.horizontal, Metrics.page)
                    .padding(.bottom, Metrics.page)
                }
            }
        }
    }

    private var header: some View {
        HStack(spacing: 0) {
            Spacer()
            ForEach(AITool.allCases) { tool in
                VStack(spacing: 5) {
                    ToolBadge(tool: tool, size: 30)
                    Text(tool.name)
                        .font(.detail)
                        .foregroundStyle(.secondary)
                }
                .frame(width: toolColumn)
                .accessibilityElement(children: .combine)
            }
        }
        .padding(.vertical, 10)
        .background(Color(.panel))
    }

    private func row(_ item: SetupItem) -> some View {
        HStack(spacing: 0) {
            KindIcon(kind: item.kind, size: 44)
                .padding(.trailing, Metrics.medium)
            VStack(alignment: .leading, spacing: 2) {
                Text(item.name)
                    .font(.itemTitle)
                Text(item.location)
                    .font(.detail)
                    .foregroundStyle(.secondary)
                    .truncationMode(.middle)
            }
            .lineLimit(1)
            Spacer(minLength: Metrics.medium)
            ForEach(AITool.allCases) { tool in
                SetupToggle(item: item, tool: tool)
                    .frame(width: toolColumn)
            }
        }
        .frame(height: 68)
    }

    private var kinds: [CapsuleOption<AssetKind?>] {
        [CapsuleOption(value: nil, title: "Everything", count: store.setupItems.count)]
            + AssetKind.allCases.map { kind in
                CapsuleOption(value: kind, title: kind.pluralName, count: store.setupItems.count { $0.kind == kind })
            }
    }
}
