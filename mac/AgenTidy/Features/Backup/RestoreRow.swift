import SwiftUI

/// One thing from a backup: what it is, where it goes, and for an MCP server the whole command.
struct RestoreRow: View {
    let entry: RestoreEntry
    @Binding var isOn: Bool
    @Binding var keys: [String: String]

    var body: some View {
        HStack(alignment: .top, spacing: 13) {
            Toggle(entry.item.name, isOn: $isOn)
                .toggleStyle(.checkbox)
                .labelsHidden()
                .padding(.top, 2)
                .accessibilityIdentifier("restore.include.\(entry.item.name)")
            VStack(alignment: .leading, spacing: 6) {
                HStack(spacing: Metrics.small) {
                    Text(entry.item.name)
                        .fontWeight(.medium)
                        .lineLimit(1)
                    ForEach(entry.item.agents) { ToolBadge(tool: $0, size: 20) }
                    if entry.state == .different { Tag(title: "Replaces yours", color: .amber) }
                    Spacer(minLength: 0)
                }
                if entry.item.kind == .mcp {
                    Text(entry.runs)
                        .font(.code)
                        .textSelection(.enabled)
                        .fixedSize(horizontal: false, vertical: true)
                        .padding(.horizontal, 12)
                        .padding(.vertical, 9)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .card(10)
                    if isOn {
                        ForEach(entry.keys, id: \.self) { name in
                            SecureField(name, text: Binding { keys[name] ?? "" } set: { keys[name] = $0 }, prompt: Text("\(name), or leave it for later"))
                                .largeField()
                                .accessibilityIdentifier("restore.key.\(name)")
                        }
                    }
                } else {
                    Text(entry.place)
                        .font(.code)
                        .foregroundStyle(.secondary)
                        .lineLimit(1)
                        .truncationMode(.middle)
                    if !entry.scripts.isEmpty {
                        Text("Has commands your agent may run: \(entry.scripts.prefix(3).formatted())\(entry.scripts.count > 3 ? " and \(entry.scripts.count - 3) more" : "")")
                            .font(.detail)
                            .foregroundStyle(.secondary)
                            .fixedSize(horizontal: false, vertical: true)
                    }
                }
            }
        }
    }
}
