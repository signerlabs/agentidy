import SwiftUI

struct RootView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        @Bindable var store = store
        ZStack {
            Backdrop()
            Group {
                switch store.stage {
                case .welcome, .scanning, .summary: IntroView()
                case .firstSetup: FirstSetupView()
                case .main: MainView()
                }
            }
            .transition(.swap)
        }
        .ignoresSafeArea()
        .font(.content)
        .sheet(item: $store.sheet) { sheet in
            switch sheet {
            case .aiSetup: AISetupSheet()
            case .signIn: SignInSheet()
            case .account: AccountSheet()
            case .fixAll: FixAllSheet()
            case .catalogItem(let item): CatalogItemSheet(item: item)
            case .newDevice: NewDeviceSheet()
            }
        }
    }
}
