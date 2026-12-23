import SwiftUI

struct DiscoverView: View {
    @Environment(AppStore.self) private var store
    @State private var searchText = ""
    @State private var category: CatalogCategory?
    @FocusState private var isSearchFocused: Bool

    private let columns = [GridItem(.adaptive(minimum: 280), spacing: Metrics.medium, alignment: .top)]

    var body: some View {
        VStack(spacing: 0) {
            PageHeader(title: "Discover", subtitle: "Skills, MCP servers and plugins for your agents") { searchField }
            ScrollView {
                VStack(alignment: .leading, spacing: 34) {
                    if isBrowsing, !store.picks.isEmpty {
                        VStack(alignment: .leading, spacing: 14) {
                            heading("Picked for you", detail: "\(pickSource) Never more than three at a time.")
                            HStack(spacing: Metrics.medium) {
                                ForEach(store.picks) { PickCard(item: $0) }
                            }
                            .fixedSize(horizontal: false, vertical: true)
                        }
                    }
                    if isBrowsing {
                        VStack(alignment: .leading, spacing: 14) {
                            heading("New this week")
                            grid(newItems)
                        }
                    }
                    VStack(alignment: .leading, spacing: 14) {
                        if isBrowsing { heading("Browse the rest") }
                        CapsulePicker(options: categories, selection: $category, name: "discover")
                        if results.isEmpty {
                            ContentUnavailableView.search
                                .frame(maxWidth: .infinity)
                        } else {
                            grid(results)
                        }
                    }
                }
                .padding(.horizontal, Metrics.page)
                .padding(.top, Metrics.small)
                .padding(.bottom, Metrics.page)
            }
        }
    }

    private var searchField: some View {
        HStack(spacing: Metrics.small) {
            Button("Search", systemImage: "magnifyingglass") { isSearchFocused = true }
                .labelStyle(.iconOnly)
                .buttonStyle(.plain)
                .foregroundStyle(.secondary)
                .keyboardShortcut("f")
            TextField("Search", text: $searchText)
                .textFieldStyle(.plain)
                .focused($isSearchFocused)
                .accessibilityIdentifier("discover.search")
            if !searchText.isEmpty {
                Button("Clear", systemImage: "xmark.circle.fill") { searchText = "" }
                    .labelStyle(.iconOnly)
                    .buttonStyle(.plain)
                    .foregroundStyle(.secondary)
                    .accessibilityIdentifier("discover.clearSearch")
            }
        }
        .padding(.horizontal, 14)
        .frame(width: 230, height: 36)
        .background(.primary.opacity(0.07), in: .capsule)
        .overlay { Capsule().strokeBorder(.tint, lineWidth: isSearchFocused ? 2 : 0).allowsHitTesting(false) }
    }

    private func heading(_ title: String, detail: String? = nil) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(title)
                .font(.sectionTitle)
                .accessibilityAddTraits(.isHeader)
            if let detail {
                Text(detail)
                    .foregroundStyle(.secondary)
            }
        }
    }

    private func grid(_ items: [CatalogItem]) -> some View {
        LazyVGrid(columns: columns, alignment: .leading, spacing: Metrics.medium) {
            ForEach(items) { CatalogCard(item: $0) }
        }
    }

    private var categories: [CapsuleOption<CatalogCategory?>] {
        [CapsuleOption(value: nil, title: "Everything")] + CatalogCategory.allCases.map { CapsuleOption(value: $0, title: $0.rawValue) }
    }

    /// True until the user searches or picks a category.
    private var isBrowsing: Bool { searchText.isEmpty && category == nil }

    private var pickSource: String {
        store.findings.isEmpty ? "Based on your answers." : "Based on your checkup."
    }

    private var newItems: [CatalogItem] {
        store.catalog.filter { $0.isNew && !store.picks.contains($0) }
    }

    private var results: [CatalogItem] {
        if isBrowsing {
            return store.catalog.filter { !store.picks.contains($0) && !$0.isNew }
        }
        return store.catalog.filter { item in
            (category == nil || item.category == category)
                && (searchText.isEmpty || item.name.localizedStandardContains(searchText) || item.summary.localizedStandardContains(searchText))
        }
    }
}
