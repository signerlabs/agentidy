import SwiftUI

/// The product's own icon.
struct ToolBadge: View {
    let tool: AITool
    var size: Double = 20

    var body: some View {
        Image(tool.icon)
            .resizable()
            .interpolation(.high)
            .frame(width: size, height: size)
            // Keeps the white Gemini tile visible on a white background.
            .overlay {
                RoundedRectangle(cornerRadius: size * 0.225)
                    .strokeBorder(.primary.opacity(0.1), lineWidth: 0.5)
            }
            .help(tool.name)
            .accessibilityLabel(tool.name)
    }
}
