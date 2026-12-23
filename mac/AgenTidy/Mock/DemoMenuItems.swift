import SwiftUI

struct DemoMenuItems: View {
    @Bindable var store: AppStore

    var body: some View {
        Section("Start as") {
            ForEach(DemoScenario.allCases) { scenario in
                Button(scenario.title) {
                    store.start(scenario)
                }
            }
        }
        Section {
            Toggle("Free spots full", isOn: $store.freeSpotsTaken)
        }
    }
}
