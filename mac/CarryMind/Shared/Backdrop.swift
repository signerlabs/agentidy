import SwiftUI

/// The deep green light that fills the whole window, behind the sidebar and every page.
struct Backdrop: View {
    var body: some View {
        MeshGradient(
            width: 3, height: 3,
            points: [
                [0, 0], [0.5, 0], [1, 0],
                [0, 0.5], [0.62, 0.42], [1, 0.5],
                [0, 1], [0.5, 1], [1, 1]
            ],
            colors: [
                Color(red: 0.03, green: 0.29, blue: 0.24), Color(red: 0.04, green: 0.36, blue: 0.29), Color(red: 0.05, green: 0.47, blue: 0.37),
                Color(red: 0.02, green: 0.22, blue: 0.19), Color(red: 0.05, green: 0.40, blue: 0.32), Color(red: 0.03, green: 0.31, blue: 0.27),
                Color(red: 0.01, green: 0.13, blue: 0.13), Color(red: 0.02, green: 0.19, blue: 0.17), Color(red: 0.01, green: 0.15, blue: 0.16)
            ]
        )
        .ignoresSafeArea()
    }
}
