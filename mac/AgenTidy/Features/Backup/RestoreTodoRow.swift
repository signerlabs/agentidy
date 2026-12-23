import SwiftUI

struct RestoreTodoRow: View {
    let todo: RestoreTodo

    @State private var hasCopied = false

    var body: some View {
        HStack(alignment: .top, spacing: 13) {
            Image(systemName: todo.symbol)
                .font(.system(size: 18))
                .foregroundStyle(.tint)
                .frame(width: 26, height: 22)
            VStack(alignment: .leading, spacing: 5) {
                Text(todo.title)
                    .fontWeight(.medium)
                Text(todo.detail)
                    .foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
                if let command = todo.command {
                    Text(command)
                        .font(.code)
                        .textSelection(.enabled)
                        .fixedSize(horizontal: false, vertical: true)
                        .padding(.horizontal, 12)
                        .padding(.vertical, 9)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .card(10)
                }
            }
            Spacer(minLength: 0)
            if let link = todo.link {
                Link("Get", destination: link)
                    .buttonStyle(.pill(.quiet))
            } else if let command = todo.command {
                Button(hasCopied ? "Copied" : "Copy") {
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(command, forType: .string)
                    hasCopied = true
                }
                .buttonStyle(.pill(.quiet))
                .accessibilityIdentifier("restore.copy.\(todo.id)")
            }
        }
        .accessibilityElement(children: .contain)
    }
}
