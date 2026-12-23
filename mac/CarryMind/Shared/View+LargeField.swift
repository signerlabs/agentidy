import SwiftUI

extension View {
    /// Text fields in sheets, sized to match the buttons.
    func largeField() -> some View {
        textFieldStyle(.plain)
            .font(.system(size: 16))
            .padding(.horizontal, 14)
            .frame(height: 44)
            .card(12)
            .overlay { RoundedRectangle(cornerRadius: 12).strokeBorder(.primary.opacity(0.12), lineWidth: 1) }
    }
}
