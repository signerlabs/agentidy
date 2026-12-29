import Foundation

/// Checks a setup with the user's own API key. Everything goes straight to the provider.
nonisolated struct ProviderService {
    let call: ProviderCall
    let key: String
    var session = URLSession(configuration: .ephemeral)
    /// How long to wait before the second try when the provider is busy. Twice as long before each one after that.
    var pause: Duration = .seconds(3)
    /// What the answers used of the user's key so far.
    let spending = Spending()

    /// New keys may only ask for so much in a minute.
    private static let mostAtOnce = 6
    private static let mostTries = 6

    /// Only a clear no counts. Some keys may not list models, and a check shows the rest.
    func checkKey() async throws(ProviderProblem) {
        let (data, response) = try await send(call.keyCheck(key))
        let error = ((try? JSONSerialization.jsonObject(with: data)) as? [String: Any])?["error"] as? [String: Any] ?? [:]
        if !(200..<300).contains(response.statusCode), call.problem(error, status: response.statusCode) == .badKey { throw .badKey }
    }

    /// Checks the parts of a setup side by side. When one of them fails there is no result, as the setup
    /// would look healthy when nobody looked at all of it.
    func check(_ input: CheckInput, guidance: Guidance) async throws(ProviderProblem) -> [CheckAnswer.Problem] {
        let models = Models([call.provider.rawValue, call.provider.rawValue + "Free"].compactMap { guidance.models[$0] })
        let parts = input.parts
        let checked = await withTaskGroup(of: (Int, Result<[CheckReview.Passed], ProviderProblem>).self) { group -> Result<[[CheckReview.Passed]], ProviderProblem> in
            var waiting = parts.enumerated().makeIterator(), done = Array(repeating: [CheckReview.Passed](), count: parts.count)
            func startNext() {
                guard let (index, part) = waiting.next() else { return }
                group.addTask {
                    do throws(ProviderProblem) { return (index, .success(try await check(part, guidance: guidance, models: models))) } catch { return (index, .failure(error)) }
                }
            }
            for _ in 0..<Self.mostAtOnce { startNext() }
            while let (index, result) = await group.next() {
                switch result {
                case .success(let passed): done[index] = passed
                case .failure(let problem):
                    group.cancelAll()
                    return .failure(problem)
                }
                startNext()
            }
            return .success(done)
        }
        return CheckReview.gather(try checked.get())
    }

    /// Finds problems in one part, then has them reviewed.
    private func check(_ part: CheckPart, guidance: Guidance, models: Models) async throws(ProviderProblem) -> [CheckReview.Passed] {
        let answer: RawAnswer = try await ask(guidance.check, about: part.message(), models: models)
        let own = part.ownPaths
        let problems = AnswerChecker(part, statements: guidance.statements).check(answer).filter { $0.evidence.contains { own.contains($0.path) } }
        guard !problems.isEmpty else { return [] }
        let review = CheckReview(problems: problems, part: part, statements: guidance.statements)
        return review.apply(try await ask(guidance.review, about: review.message(), models: models))
    }

    private func ask<Answer: Decodable>(_ question: Guidance.Question, about message: String, models: Models) async throws(ProviderProblem) -> Answer {
        var tries = 0
        while true {
            tries += 1
            guard let model = await models.current else { throw .noAnswer }
            var wait: Duration?
            do throws(ProviderProblem) {
                let (data, response) = try await send(call.ask(question, about: message, model: model, key: key))
                wait = response.value(forHTTPHeaderField: "Retry-After").flatMap(Double.init).map { .seconds(min($0, 60)) }
                await spending.add(call.tokens(in: data, status: response.statusCode))
                let text = try call.answer(in: data, status: response.statusCode)
                guard let answer = try? JSONDecoder().decode(Answer.self, from: text) else { throw .notAsAsked }
                return answer
            } catch {
                switch error {
                // Google keeps its best model from keys without billing.
                case .noAccess where await models.giveUp(model): tries = 0
                case .busy where tries < Self.mostTries: try? await Task.sleep(for: max(wait ?? .zero, pause * (1 << (tries - 1))))
                case .notAsAsked where tries == 1: break
                case .notAsAsked: throw .noAnswer
                default: throw error
                }
                if Task.isCancelled { throw error }
            }
        }
    }

    private func send(_ request: URLRequest) async throws(ProviderProblem) -> (Data, HTTPURLResponse) {
        guard let (data, response) = try? await session.data(for: request), let response = response as? HTTPURLResponse else { throw .offline }
        return (data, response)
    }

    /// Counts every answer, also one that could not be used.
    actor Spending {
        /// Nil once an answer came without a count: part of a sum would look like all of it.
        private(set) var tokens: Int? = 0

        func add(_ more: Int?) { tokens = if let tokens, let more { tokens + more } else { nil } }
    }

    /// The models to ask, the best one first. What one question learns about them holds for all.
    private actor Models {
        private var names: [String]

        init(_ names: [String]) { self.names = names }

        var current: String? { names.first }

        /// False when there is no other one.
        func giveUp(_ name: String) -> Bool {
            if names.first == name, names.count > 1 { names.removeFirst() }
            return names.first != name
        }
    }
}
