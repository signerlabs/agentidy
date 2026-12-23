import Foundation
import Testing

/// Checks with the user's own key, against a stand-in for the providers.
@Suite(.serialized)
struct ProviderTests {
    private let guidance: Guidance
    private let input: CheckInput

    init() throws {
        let file = try #require(Bundle(for: StandIn.self).url(forResource: "Guidance", withExtension: "json"))
        guidance = try #require(Guidance(try Data(contentsOf: file)))
        input = CheckInput(
            files: [
                RuleFile(path: "~/.claude/CLAUDE.md", url: URL(filePath: "/x"), agents: [.claude], content: "Publish in English.\ntoken: \("abcd" + "1234")\n"),
                RuleFile(path: "~/blog/CLAUDE.md", url: URL(filePath: "/y"), agents: [.claude], content: "Publish in Spanish.\n")
            ],
            skills: [], servers: []
        )
    }

    private let found = """
        {"findings":[{"kind":"conflict","title":"English or Spanish?","why":"Two rules disagree.","guidance":null,
        "evidence":[{"quote":"Publish in English.","file":1,"line":1},{"quote":"Publish in Spanish.","file":2,"line":1}],
        "options":[{"title":"English","changes":[{"find":"Publish in Spanish.","replace":"Publish in English.","file":2,"line":1}],"setAside":[],"turnOff":[]},
        {"title":"Made up","changes":[{"find":"Not in there","replace":"x","file":2,"line":1}],"setAside":[],"turnOff":[]}]}]}
        """

    private func body(_ provider: APIProvider, text: String) -> [String: Any] {
        switch provider {
        case .claude: ["stop_reason": "end_turn", "content": [["type": "thinking", "thinking": ""], ["type": "text", "text": text]]]
        case .openAI: ["status": "completed", "output": [["type": "reasoning"], ["type": "message", "content": [["type": "output_text", "text": text]]]]]
        case .gemini: ["status": "completed", "steps": [["type": "thought"], ["type": "model_output", "content": [["type": "text", "text": text]]]]]
        }
    }

    private func service(_ provider: APIProvider, _ answers: [(Int, [String: Any])]) -> ProviderService {
        StandIn.start(answers)
        let configuration = URLSessionConfiguration.ephemeral
        configuration.protocolClasses = [StandIn.self]
        return ProviderService(call: ProviderCall(provider: provider), key: "test-key", session: URLSession(configuration: configuration), pause: .zero)
    }

    @Test(arguments: APIProvider.allCases) func asksAndReadsTheAnswer(provider: APIProvider) async throws {
        let problems = try await service(provider, [(200, body(provider, text: found))]).check(input, guidance: guidance)
        #expect(problems.map(\.title) == ["English or Spanish?"])
        #expect(problems.first?.options.map(\.title) == ["English"])

        let request = try #require(StandIn.requests.first), sent = String(decoding: request.body, as: UTF8.self)
        #expect(StandIn.requests.count == 1)
        #expect(!sent.contains("abcd1234") && sent.contains("[removed]"))
        #expect(sent.contains(guidance.models[provider.rawValue]!))
        switch provider {
        case .claude: #expect(request.url == "https://api.anthropic.com/v1/messages" && request.headers["x-api-key"] == "test-key" && request.headers["anthropic-version"] != nil)
        case .openAI: #expect(request.url == "https://api.openai.com/v1/responses" && request.headers["Authorization"] == "Bearer test-key" && sent.contains("\"store\":false"))
        case .gemini: #expect(request.url == "https://generativelanguage.googleapis.com/v1/interactions" && request.headers["x-goog-api-key"] == "test-key" && sent.contains("\"store\":false"))
        }
        // A key never travels in the address or the text.
        #expect(!request.url.contains("test-key") && !sent.contains("test-key"))
    }

    @Test(arguments: APIProvider.allCases) func saysWhatIsWrongWithTheKey(provider: APIProvider) async throws {
        let refusal: [String: Any] = ["error": ["type": "authentication_error", "message": "no"]]
        await #expect(throws: ProviderProblem.badKey) { try await service(provider, [(401, refusal)]).check(input, guidance: guidance) }
        await #expect(throws: ProviderProblem.badKey) { try await service(provider, [(401, refusal)]).checkKey() }
        try await service(provider, [(200, [:])]).checkKey()
        // It may not list models, and still be good for a check.
        try await service(provider, [(403, ["error": ["message": "no access"]])]).checkKey()
    }

    @Test func tellsNoMoneyFromTooFast() async throws {
        let fast: [String: Any] = ["error": ["type": "requests", "code": "rate_limit_exceeded", "message": "slow"]]
        #expect(try await service(.openAI, [(429, fast), (200, body(.openAI, text: found))]).check(input, guidance: guidance).count == 1)
        await #expect(throws: ProviderProblem.busy) { try await service(.openAI, [(429, fast), (429, fast)]).check(input, guidance: guidance) }
        #expect(StandIn.requests.count == 2)
        for code in ["insufficient_quota", "project_spend_limit_exceeded", "credit_balance_exhausted"] {
            await #expect(throws: ProviderProblem.noCredit) { try await service(.openAI, [(429, ["error": ["code": code]])]).check(input, guidance: guidance) }
            #expect(StandIn.requests.count == 1)
        }
        let empty: [String: Any] = ["error": ["type": "invalid_request_error", "message": "Your credit balance is too low."]]
        await #expect(throws: ProviderProblem.noCredit) { try await service(.claude, [(400, empty)]).check(input, guidance: guidance) }
        await #expect(throws: ProviderProblem.other("Needs a workspace")) {
            try await service(.claude, [(400, ["error": ["type": "invalid_request_error", "message": "Needs a workspace"]])]).check(input, guidance: guidance)
        }
    }

    @Test func usesTheFreeModelWhenTheKeyHasNoBilling() async throws {
        let refusal: [String: Any] = ["error": ["code": "permission_denied", "message": "billing"]]
        #expect(try await service(.gemini, [(403, refusal), (200, body(.gemini, text: found))]).check(input, guidance: guidance).count == 1)
        #expect(String(decoding: StandIn.requests[1].body, as: UTF8.self).contains(guidance.models["geminiFree"]!))
        await #expect(throws: ProviderProblem.noAccess) { try await service(.gemini, [(403, refusal), (403, refusal)]).check(input, guidance: guidance) }
    }

    @Test func throwsAwayHalfAnAnswer() async throws {
        await #expect(throws: ProviderProblem.noAnswer) { try await service(.claude, [(200, ["stop_reason": "max_tokens", "content": [["type": "text", "text": "{"]]])]).check(input, guidance: guidance) }
        await #expect(throws: ProviderProblem.noAnswer) { try await service(.claude, [(200, ["stop_reason": "refusal", "content": []])]).check(input, guidance: guidance) }
        await #expect(throws: ProviderProblem.noAnswer) { try await service(.openAI, [(200, ["status": "incomplete", "output": []])]).check(input, guidance: guidance) }
        // Broken JSON is worth one more try.
        #expect(try await service(.claude, [(200, body(.claude, text: "oops")), (200, body(.claude, text: found))]).check(input, guidance: guidance).count == 1)
        #expect(try await service(.claude, [(200, ["stop_reason": "schema_enforcement_failed"]), (200, body(.claude, text: found))]).check(input, guidance: guidance).count == 1)
    }

    @Test func comesWithSoundGuidance() throws {
        #expect(Set(APIProvider.allCases.map(\.rawValue)).isSubset(of: guidance.models.keys))
        #expect(!guidance.instructions.isEmpty && guidance.statements.count > 20 && guidance.news.allSatisfy { $0.day != nil })
        // What the three providers all take.
        let schema = String(decoding: guidance.schema, as: UTF8.self)
        for word in ["nullable", "oneOf", "allOf", "maxItems", "minimum"] { #expect(!schema.contains("\"\(word)\"")) }
    }
}

/// Answers in place of the network.
private final class StandIn: URLProtocol, @unchecked Sendable {
    struct Request { let url: String; let headers: [String: String]; let body: Data }

    nonisolated(unsafe) static var requests: [Request] = []
    nonisolated(unsafe) private static var answers: [(Int, [String: Any])] = []

    static func start(_ answers: [(Int, [String: Any])]) {
        self.answers = answers
        requests = []
    }

    override class func canInit(with request: URLRequest) -> Bool { true }
    override class func canonicalRequest(for request: URLRequest) -> URLRequest { request }
    override func stopLoading() {}

    override func startLoading() {
        Self.requests.append(Request(url: request.url!.absoluteString, headers: request.allHTTPHeaderFields ?? [:], body: request.httpBodyStream.map(Self.read) ?? Data()))
        let (status, body) = Self.answers.isEmpty ? (500, [:]) : Self.answers.removeFirst()
        client?.urlProtocol(self, didReceive: HTTPURLResponse(url: request.url!, statusCode: status, httpVersion: nil, headerFields: nil)!, cacheStoragePolicy: .notAllowed)
        client?.urlProtocol(self, didLoad: (try? JSONSerialization.data(withJSONObject: body)) ?? Data())
        client?.urlProtocolDidFinishLoading(self)
    }

    private static func read(_ stream: InputStream) -> Data {
        stream.open()
        defer { stream.close() }
        var data = Data(), buffer = [UInt8](repeating: 0, count: 4096)
        while case let count = stream.read(&buffer, maxLength: buffer.count), count > 0 { data.append(contentsOf: buffer[..<count]) }
        return data
    }
}
