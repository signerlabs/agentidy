import Foundation

/// How each provider is asked, and how its answers and errors read. No network here.
///
/// https://platform.claude.com/docs/en/build-with-claude/structured-outputs
/// https://developers.openai.com/api/docs/guides/structured-outputs
/// https://aistudio.google.com/docs/structured-output
nonisolated struct ProviderCall {
    let provider: APIProvider
    /// Start with `-atProvider http://127.0.0.1:9000` to use a stand-in.
    var server: URL?

    private var base: URL {
        if let server { return server }
        return switch provider {
        case .claude: URL(string: "https://api.anthropic.com")!
        case .openAI: URL(string: "https://api.openai.com")!
        case .gemini: URL(string: "https://generativelanguage.googleapis.com")!
        }
    }

    // MARK: Asking

    /// Costs nothing, and shows whether the key works.
    func keyCheck(_ key: String) -> URLRequest { request("v1/models", key: key, timeout: 20) }

    func ask(_ question: Guidance.Question, about message: String, model: String, key: String) -> URLRequest {
        let schema = (try? JSONSerialization.jsonObject(with: question.schema)) ?? [:]
        let path: String, body: [String: Any]
        switch provider {
        case .claude:
            path = "v1/messages"
            body = [
                "model": model, "max_tokens": 32_000, "system": question.instructions,
                "messages": [["role": "user", "content": message]],
                "output_config": ["effort": "medium", "format": ["type": "json_schema", "schema": schema]]
            ]
        case .openAI:
            path = "v1/responses"
            body = [
                "model": model, "store": false, "max_output_tokens": 25_000, "reasoning": ["effort": "medium"],
                "input": [["role": "system", "content": question.instructions], ["role": "user", "content": message]],
                "text": ["format": ["type": "json_schema", "name": "check", "strict": true, "schema": schema]]
            ]
        case .gemini:
            path = "v1/interactions"
            body = [
                "model": model, "store": false, "system_instruction": question.instructions, "input": message,
                "generation_config": ["thinking_level": "high", "max_output_tokens": 32_000],
                "response_format": ["type": "text", "mime_type": "application/json", "schema": schema]
            ]
        }
        var request = request(path, key: key, timeout: 300)
        request.httpMethod = "POST"
        request.httpBody = try? JSONSerialization.data(withJSONObject: body)
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        return request
    }

    private func request(_ path: String, key: String, timeout: TimeInterval) -> URLRequest {
        var request = URLRequest(url: base.appending(path: path), timeoutInterval: timeout)
        switch provider {
        case .claude:
            request.setValue(key, forHTTPHeaderField: "x-api-key")
            request.setValue("2026-10-21", forHTTPHeaderField: "anthropic-version")
        case .openAI: request.setValue("Bearer \(key)", forHTTPHeaderField: "Authorization")
        case .gemini: request.setValue(key, forHTTPHeaderField: "x-goog-api-key")
        }
        return request
    }

    // MARK: Reading

    /// The JSON the model wrote.
    func answer(in data: Data, status: Int) throws(ProviderProblem) -> Data {
        let body = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] ?? [:]
        guard (200..<300).contains(status) else { throw problem(body["error"] as? [String: Any] ?? [:], status: status) }
        let text: String?
        switch provider {
        case .claude:
            let reason = body["stop_reason"] as? String
            if reason == "schema_enforcement_failed" { throw .notAsAsked }
            guard reason == "end_turn" else { throw .noAnswer }
            text = Self.text(in: body["content"], type: "text")
        case .openAI:
            guard body["status"] as? String == "completed" else { throw .noAnswer }
            text = Self.steps(body["output"], type: "message").lazy.compactMap { Self.text(in: $0["content"], type: "output_text") }.first
        case .gemini:
            // An error can also come with a good status.
            if let error = body["error"] as? [String: Any] { throw problem(error, status: status) }
            guard body["status"] as? String == "completed" else { throw .noAnswer }
            text = Self.steps(body["steps"], type: "model_output").lazy.compactMap { Self.text(in: $0["content"], type: "text") }.first
        }
        guard let text, !text.isEmpty else { throw .noAnswer }
        return Data(text.utf8)
    }

    /// How many tokens an answer used, as the provider counts them: what was sent and what was written,
    /// thinking included. An error brings no answer, so nothing was used. Nil when an answer doesn't say.
    func tokens(in data: Data, status: Int) -> Int? {
        let body = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] ?? [:]
        guard (200..<300).contains(status), !(body["error"] is [String: Any]) else { return 0 }
        guard let usage = body["usage"] as? [String: Any] else { return nil }
        guard provider == .claude else { return usage["total_tokens"] as? Int }
        // Claude gives no sum. What goes through its cache isn't part of the input.
        guard let input = usage["input_tokens"] as? Int, let output = usage["output_tokens"] as? Int else { return nil }
        return input + output + ["cache_creation_input_tokens", "cache_read_input_tokens"].reduce(0) { $0 + (usage[$1] as? Int ?? 0) }
    }

    private static func steps(_ list: Any?, type: String) -> [[String: Any]] {
        (list as? [[String: Any]] ?? []).filter { $0["type"] as? String == type }
    }

    private static func text(in content: Any?, type: String) -> String? {
        let parts = steps(content, type: type).compactMap { $0["text"] as? String }
        return parts.isEmpty ? nil : parts.joined()
    }

    func problem(_ error: [String: Any], status: Int) -> ProviderProblem {
        let code = [error["type"], error["code"]].compactMap { $0 as? String }.joined(separator: " ").lowercased()
        let message = error["message"] as? String ?? ""
        // Before the status: "too many" is also how OpenAI says that the money is gone.
        if status == 402 || code.contains(/insufficient_quota|exhausted|(?:spend|usage)_limit|billing|payment_required/) || message.contains(/(?i)credit balance/) { return .noCredit }
        if status == 401 || message.contains(/(?i)api key not valid/) { return .badKey }
        if status == 413 || code.contains(/context_length|request_too_large/) { return .tooLarge }
        if provider == .gemini, [403, 404].contains(status) || code.contains(/quota_exceeded|failed_precondition/) { return .noAccess }
        if status == 429 || status >= 500 { return .busy }
        if code.contains(/safety|prohibited|blocklist|content_blocked|recitation|spii/) { return .noAnswer }
        return .other(message.isEmpty ? "Error \(status)" : String(message.prefix(240)))
    }
}
