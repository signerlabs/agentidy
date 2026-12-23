import SwiftUI

/// The overview sits on the green window. Opening a tile slides the review panel over it.
struct CheckupView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        ZStack {
            if let tab = store.checkupTab {
                ReviewView(tab: tab)
                    .contentPanel()
                    .transition(.asymmetric(insertion: .opacity.combined(with: .scale(scale: 0.97)), removal: .opacity))
            } else {
                CheckupOverview()
                    .transition(.opacity)
            }
        }
    }
}
