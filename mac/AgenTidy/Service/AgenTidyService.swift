import Foundation

/// AgenTidy's own server: sign-in by email code, and the AI check for people who are signed in.
final class AgenTidyService {
    /// The same limits as the server's.
    static let largestCheck = 300_000
    static let mostFiles = 60

    private struct Failure: Decodable { let error: String }
    private struct Access: Decodable { let accessToken: String; let expiresAt: Double }
    private struct Session: Decodable { let email: String; let refreshToken: String; let accessToken: String; let expiresAt: Double }

    private let server: URL
    private let keychain: Keychain
    private let session: URLSession
    private var access: (token: String, expires: Date)?
    /// Read from the Keychain once per launch, because macOS may ask the user each time.
    private lazy var refreshToken = keychain.read()

    /// Remembered apart from the Keychain, so showing who is signed in never asks for a password.
    private(set) var email: String? {
        didSet { UserDefaults.standard.set(email, forKey: emailKey) }
    }

    private var emailKey: String { "email \(keychain.account)" }

    /// Start with `-atServer http://127.0.0.1:8787` to use another server.
    init(server: URL = UserDefaults.standard.string(forKey: "atServer").flatMap(URL.init) ?? URL(string: "https://api.agentidy.app")!) {
        self.server = server
        keychain = Keychain(account: server.absoluteString)
        let configuration = URLSessionConfiguration.ephemeral
        // The server says nothing until the model is done.
        configuration.timeoutIntervalForRequest = 240
        session = URLSession(configuration: configuration)
        email = UserDefaults.standard.string(forKey: "email \(server.absoluteString)")
    }

    // MARK: Account

    func sendCode(to email: String) async throws(ServiceProblem) {
        _ = try await post("auth/code", ["email": email], timeout: 30)
    }

    func signIn(email: String, code: String) async throws(ServiceProblem) {
        let device = Host.current().localizedName ?? "Mac"
        let data = try await post("auth/verify", ["email": email, "code": code, "device": device], timeout: 30)
        let answer = try decode(Session.self, from: data)
        keychain.save(answer.refreshToken)
        refreshToken = answer.refreshToken
        access = (answer.accessToken, Date(timeIntervalSince1970: answer.expiresAt))
        self.email = answer.email
    }

    func signOut() {
        let token = refreshToken
        forgetSession()
        guard let token else { return }
        // Best effort: this Mac has forgotten the sign-in either way.
        Task { try? await post("auth/signout", ["refreshToken": token], timeout: 30) }
    }

    private func forgetSession() {
        keychain.delete()
        refreshToken = nil
        access = nil
        email = nil
    }

    // MARK: Check

    func check(_ files: [RuleFile]) async throws(ServiceProblem) -> CheckAnswer {
        struct Body: Encodable {
            struct File: Encodable { let path: String; let agents: [String]; let content: String }
            let files: [File]
        }
        let body = Body(files: files.map { file in
            Body.File(path: file.path, agents: AITool.allCases.filter(file.agents.contains).map(\.rawValue), content: file.safeContent)
        })
        let data = try await post("v1/check", body, token: accessToken(), timeout: 240)
        return try decode(CheckAnswer.self, from: data)
    }

    private func accessToken() async throws(ServiceProblem) -> String {
        if let access, access.expires > .now + 60 { return access.token }
        guard let refreshToken else {
            forgetSession()
            throw .signedOut
        }
        do {
            let answer = try decode(Access.self, from: await post("auth/refresh", ["refreshToken": refreshToken], timeout: 30))
            access = (answer.accessToken, Date(timeIntervalSince1970: answer.expiresAt))
            return answer.accessToken
        } catch {
            if error == .signedOut { forgetSession() }
            throw error
        }
    }

    // MARK: Requests

    @discardableResult
    private func post(_ path: String, _ body: some Encodable, token: String? = nil, timeout: TimeInterval) async throws(ServiceProblem) -> Data {
        var request = URLRequest(url: server.appending(path: path), timeoutInterval: timeout)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        if let token { request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization") }
        let data: Data, response: URLResponse
        do {
            request.httpBody = try JSONEncoder().encode(body)
            (data, response) = try await session.data(for: request)
        } catch {
            throw .offline
        }
        guard let status = (response as? HTTPURLResponse)?.statusCode, (200..<300).contains(status) else {
            throw ServiceProblem(code: (try? JSONDecoder().decode(Failure.self, from: data))?.error ?? "")
        }
        return data
    }

    private func decode<Answer: Decodable>(_ type: Answer.Type, from data: Data) throws(ServiceProblem) -> Answer {
        do { return try JSONDecoder().decode(type, from: data) } catch { throw .unavailable }
    }
}
