import SwiftUI

extension View {
    /// The light sheet that reading pages sit on, inside the green window.
    func contentPanel() -> some View {
        frame(maxWidth: .infinity, maxHeight: .infinity)
            .background(Color(.panel))
            .clipShape(.rect(cornerRadius: Metrics.panelCorner))
            .shadow(color: .black.opacity(0.22), radius: 14, y: 4)
            .padding([.vertical, .trailing], Metrics.panelInset)
    }

    func card(_ corner: Double = Metrics.corner) -> some View {
        background(Color(.card), in: .rect(cornerRadius: corner))
    }
}
