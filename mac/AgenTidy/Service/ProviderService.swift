import Foundation

/// Checks a setup with the user's own API key. Everything goes straight to the provider.
nonisolated struct ProviderService {
    let call: ProviderCall
    let key: String
    var session = URLSession(configuration: .ephemeral)
    /// How long to wait before the second try when the provider is busy.
    var pause: Duration = .seconds(3)

    /// Only a clear no counts. Some keys may not list models, and a check shows the rest.
    func checkKey() async throws(ProviderProblem) {
        let (data, response) = try await send(call.keyCheck(key))
        let error = ((try? JSONSerialization.jsonObject(with: data)) as? [String: Any])?["error"] as? [String: Any] ?? [:]
        if !(200..<300).contains(response.statusCode), call.problem(error, status: response.statusCode) == .badKey { throw .badKey }
    }

    func check(_ input: CheckInput, guidance: Guidance) async throws(ProviderProblem) -> [CheckAnswer.Problem] {
        let models = [call.provider.rawValue, call.provider.rawValue + "Free"].compactMap { guidance.models[$0] }
        guard var model = models.first else { throw .noAnswer }
        let message = input.message()
        var tries = 0
        while true {
            tries += 1
            do throws(ProviderProblem) {
                let (data, response) = try await send(call.check(message, guidance: guidance, model: model, key: key))
                let text = try call.answer(in: data, status: response.statusCode)
                guard let answer = try? JSONDecoder().decode(RawAnswer.self, from: text) else { throw .notAsAsked }
                return AnswerChecker(input, statements: guidance.statements).check(answer)
            } catch {
                switch error {
                case .noAccess where model != models.last:
                    // Google keeps its best model from keys without billing.
                    model = models.last!
                    tries = 0
                case .busy where tries == 1: try? await Task.sleep(for: pause)
                case .notAsAsked where tries == 1: continue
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
}
