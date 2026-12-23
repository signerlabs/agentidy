import SwiftUI

/// Welcome, scan and next step share one screen so the picture on the right never jumps.
struct IntroView: View {
    @Environment(AppStore.self) private var store

    var body: some View {
        HStack(spacing: 0) {
            ZStack(alignment: .leading) {
                switch store.stage {
                case .scanning: ScanProgressPanel().transition(.swap)
                case .summary where store.foundTools.isEmpty: NoToolsPanel().transition(.swap)
                case .summary: ScanSummaryPanel().transition(.swap)
                default: WelcomePanel().transition(.swap)
                }
            }
            .frame(width: 492, alignment: .leading)
            .padding(.leading, 72)

            KeysView(lit: litKinds, active: activeKind, tools: store.stage == .welcome ? AITool.allCases : store.foundTools, isScanning: store.stage == .scanning)
                .frame(maxWidth: 620, maxHeight: 620)
                .padding(.trailing, Metrics.large)
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .overlay(alignment: .topTrailing) {
            DemoMenu()
                .padding(Metrics.medium)
        }
        .foregroundStyle(.white)
        .environment(\.colorScheme, .dark)
    }

    /// All lit on the welcome screen, then dark until the scan reaches each kind. The tool icons do the same.
    private var litKinds: Set<AssetKind> {
        switch store.stage {
        case .welcome: Set(AssetKind.allCases)
        case .scanning: Set(ScanStep.allCases.filter { store.hasFinishedScan || $0.rawValue <= store.scanStep.rawValue }.compactMap(\.kind))
        default: []
        }
    }

    private var activeKind: AssetKind? {
        store.stage == .scanning && !store.hasFinishedScan ? store.scanStep.kind : nil
    }
}
