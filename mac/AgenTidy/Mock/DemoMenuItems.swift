import SwiftUI

struct DemoMenuItems: View {
    let store: AppStore

    var body: some View {
        Button("This Mac") { store.start(nil) }
        Section("Sample data") {
            ForEach(DemoScenario.allCases) { scenario in
                Button(scenario.title) {
                    store.start(scenario)
                }
            }
        }
    }
}
