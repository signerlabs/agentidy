import SwiftUI

struct DemoMenuItems: View {
    @Bindable var store: AppStore

    var body: some View {
        Section("Start over as") {
            ForEach(DemoScenario.allCases) { scenario in
                Button(scenario.title) {
                    store.start(scenario)
                }
            }
        }
        Section {
            Toggle("All 100 free spots are taken", isOn: $store.freeSpotsTaken)
        }
    }
}
