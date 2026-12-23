import SwiftUI

struct DemoMenuItems: View {
    let store: AppStore

    var body: some View {
        Section("Start as") {
            ForEach(DemoScenario.allCases) { scenario in
                Button(scenario.title) {
                    store.start(scenario)
                }
            }
        }
    }
}
