import SwiftUI

/// One key. The dark and lit pictures share a frame, so lighting up is a cross-fade.
struct KeyView: View {
    let kind: AssetKind
    let isLit: Bool
    let isActive: Bool
    let isFloating: Bool
    /// Extra seconds per float, so the keys drift out of step.
    let beat: Double

    var body: some View {
        ZStack {
            Image("Art/key-\(kind.rawValue)-off")
                .resizable()
                .scaledToFit()
            Image("Art/key-\(kind.rawValue)")
                .resizable()
                .scaledToFit()
                .opacity(isLit ? 1 : 0)
        }
        .shadow(color: .black.opacity(0.32), radius: 20, y: 26)
        .phaseAnimator(isFloating ? [-5.0, 7.0] : [0.0]) { content, offset in
            content.offset(y: offset)
        } animation: { _ in .easeInOut(duration: 2.1 + beat) }
        .geometryGroup()
        .offset(y: isActive ? -26 : 0)
        .animation(.spring(duration: 0.5, bounce: 0.35), value: isActive)
        .animation(.smooth(duration: 0.45), value: isLit)
    }
}
