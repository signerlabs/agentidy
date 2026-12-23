import SwiftUI

/// Four questions on the left, the resulting rules on a sheet of paper on the right.
struct FirstSetupView: View {
    @Environment(AppStore.self) private var store
    @State private var answers = FirstSetupAnswers()
    @State private var tools: Set<AITool> = []

    private let languages = ["English", "Spanish", "Chinese", "Japanese", "German", "French"]

    var body: some View {
        HStack(spacing: 44) {
            ScrollView {
                VStack(alignment: .leading, spacing: 32) {
                    Text("Four quick questions")
                        .font(.system(size: 40, weight: .bold))
                        .accessibilityAddTraits(.isHeader)
                    question("What do you mostly use AI for?") {
                        ForEach(FirstSetupAnswers.Work.allCases) { work in
                            choice(work.rawValue, isOn: answers.work.contains(work)) { answers.work.formSymmetricDifference([work]) }
                        }
                    }
                    question("Which language should it reply in?") {
                        ForEach(languages, id: \.self) { language in
                            choice(language, isOn: answers.language == language) { answers.language = language }
                        }
                    }
                    question("How do you like your answers?") {
                        ForEach(FirstSetupAnswers.Style.allCases) { style in
                            choice(style.rawValue, isOn: answers.style == style) { answers.style = style }
                        }
                    }
                    question("What must it ask you about first?") {
                        ForEach(FirstSetupAnswers.Boundary.allCases) { boundary in
                            choice(boundary.rawValue, isOn: answers.boundaries.contains(boundary)) { answers.boundaries.formSymmetricDifference([boundary]) }
                        }
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.top, 72)
                .padding(.bottom, Metrics.page)
            }
            .scrollBounceBehavior(.basedOnSize)
            .frame(maxWidth: 560)

            VStack(alignment: .leading, spacing: 20) {
                paper
                HStack(spacing: Metrics.small) {
                    Text("Use it in")
                        .foregroundStyle(.white.opacity(0.8))
                        .padding(.trailing, Metrics.tiny)
                    ForEach(store.foundTools) { tool in
                        choice(tool.name, isOn: tools.contains(tool)) { tools.formSymmetricDifference([tool]) }
                    }
                }
                HStack(spacing: Metrics.small) {
                    Button("Save My Rules") { store.saveFirstSetup(answers, for: tools) }
                        .buttonStyle(.pill(.light, isLarge: true))
                        .keyboardShortcut(.defaultAction)
                        .disabled(tools.isEmpty)
                        .accessibilityIdentifier("firstSetup.save")
                    Button("Skip", action: store.openResults)
                        .buttonStyle(.pill(.quiet, isLarge: true))
                        .accessibilityIdentifier("firstSetup.skip")
                }
            }
            .frame(maxWidth: 560)
            .padding(.top, 78)
            .padding(.bottom, 44)
        }
        .padding(.horizontal, 56)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .overlay(alignment: .topTrailing) {
            DemoMenu()
                .padding(Metrics.medium)
        }
        .foregroundStyle(.white)
        .environment(\.colorScheme, .dark)
        .onAppear { tools = Set(store.foundTools) }
    }

    private var paper: some View {
        VStack(alignment: .leading, spacing: 0) {
            Text("This is what your AI will read")
                .fontWeight(.medium)
                .foregroundStyle(.black.opacity(0.55))
                .padding(.horizontal, 28)
                .padding(.top, 24)
                .padding(.bottom, 6)
            ScrollView {
                Text(styledRules)
                    .lineSpacing(6)
                    .textSelection(.enabled)
                    .contentTransition(.opacity)
                    .animation(.smooth(duration: 0.2), value: answers)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(.horizontal, 28)
                    .padding(.vertical, 14)
            }
        }
        .foregroundStyle(.black.opacity(0.85))
        .background(Color(red: 0.985, green: 0.98, blue: 0.955), in: .rect(cornerRadius: 18))
        .shadow(color: .black.opacity(0.3), radius: 26, y: 16)
        .environment(\.colorScheme, .light)
    }

    /// The real text, with its heading lines set larger.
    private var styledRules: AttributedString {
        var text = AttributedString()
        for line in answers.rulesText.split(separator: "\n", omittingEmptySubsequences: false) {
            var part = AttributedString(line + "\n")
            part.font = line.hasPrefix("#") ? .system(size: 19, weight: .bold) : .system(size: 16)
            text += part
        }
        return text
    }

    private func question(_ title: String, @ViewBuilder choices: () -> some View) -> some View {
        VStack(alignment: .leading, spacing: 13) {
            Text(title)
                .font(.system(size: 19, weight: .semibold))
                .accessibilityAddTraits(.isHeader)
            WrapLayout(spacing: 9) { choices() }
        }
    }

    private func choice(_ title: String, isOn: Bool, action: @escaping () -> Void) -> some View {
        ChoicePill(title: title, isOn: isOn) {
            withAnimation(.smooth(duration: 0.2), action)
        }
        .accessibilityIdentifier("firstSetup.\(title)")
    }
}
