import SwiftUI

/// For a fix that needs a key only the user has.
struct FixInputField: View {
    let input: FixInput
    @Binding var text: String

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            SecureField(input.name, text: $text, prompt: Text(input.name))
                .largeField()
                .accessibilityIdentifier("fix.input.\(input.name)")
            Text("Goes into the file below, and nowhere else.")
                .font(.detail)
                .foregroundStyle(.secondary)
        }
    }
}
