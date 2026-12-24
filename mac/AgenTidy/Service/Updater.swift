import Combine
import Sparkle

/// Looks for a newer AgenTidy and installs it, in Sparkle's own windows.
/// Where it looks, and the key an update must be signed with, are in Info.plist.
@Observable
final class Updater {
    private let controller: SPUStandardUpdaterController
    private var watching: AnyCancellable?

    /// False while a check is under way, and always in a build run from Xcode.
    private(set) var canCheck = false
    /// Whether it looks by itself, once a day.
    var checksByItself: Bool {
        didSet { controller.updater.automaticallyChecksForUpdates = checksByItself }
    }

    init() {
        // A build run from Xcode must not replace itself.
        #if DEBUG
        let starts = false
        #else
        let starts = true
        #endif
        controller = SPUStandardUpdaterController(startingUpdater: starts, updaterDelegate: nil, userDriverDelegate: nil)
        checksByItself = controller.updater.automaticallyChecksForUpdates
        watching = controller.updater.publisher(for: \.canCheckForUpdates)
            .sink { [weak self] in self?.canCheck = $0 }
    }

    func check() {
        controller.updater.checkForUpdates()
    }
}
