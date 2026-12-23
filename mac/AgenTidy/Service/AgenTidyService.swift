import Foundation
import Security

/// AgenTidy's own server: sign-in by email code, and the AI check and backups for people who are signed in.
final class AgenTidyService: BackupService {
    private struct Failure: Decodable { let error: String }
    private struct Access: Decodable { let accessToken: String; let expiresAt: Double }
    private struct Session: Decodable { let email: String; let refreshToken: String; let accessToken: String; let expiresAt: Double }

    /// What other computers see when this one asks for the setup.
    let deviceName: String
    private let server: URL
    private let keychain: Keychain
    private let deviceKeychain: Keychain
    private let session: URLSession
    private var access: (token: String, expires: Date)?
    /// Read from the Keychain once per launch, because macOS may ask the user each time.
    private lazy var refreshToken = keychain.read()
    private lazy var savedDevice = deviceKeychain.read()

    /// Remembered apart from the Keychain, so showing who is signed in never asks for a password.
    private(set) var email: String? {
        didSet { UserDefaults.standard.set(email, forKey: emailKey) }
    }

    private var emailKey: String { "email \(keychain.account)" }

    /// Start with `-atServer http://127.0.0.1:8787` to use another server.
    init(server: URL = UserDefaults.standard.string(forKey: "atServer").flatMap(URL.init) ?? URL(string: "https://api.agentidy.app")!) {
        self.server = server
        // Start with `-atDevice <name>` to be another computer, for trying out a restore on one Mac.
        let name = UserDefaults.standard.string(forKey: "atDevice")
        deviceName = name ?? Host.current().localizedName ?? "Mac"
        let account = server.absoluteString + (name.map { " " + $0 } ?? "")
        keychain = Keychain(service: Keychain.signIn, account: account)
        deviceKeychain = Keychain(service: Keychain.device, account: account)
        let configuration = URLSessionConfiguration.ephemeral
        // The server says nothing until the model is done.
        configuration.timeoutIntervalForRequest = 240
        session = URLSession(configuration: configuration)
        email = UserDefaults.standard.string(forKey: "email \(account)")
    }

    // MARK: Account

    func sendCode(to email: String) async throws(ServiceProblem) {
        _ = try await post("auth/code", ["email": email], timeout: 30)
    }

    func signIn(email: String, code: String) async throws(ServiceProblem) {
        let data = try await post("auth/verify", ["email": email, "code": code, "device": deviceName], timeout: 30)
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

    func check(_ input: CheckInput) async throws(ServiceProblem) -> CheckAnswer {
        struct Body: Encodable {
            struct Document: Encodable { let path: String; let agents: [String]; let content: String }
            struct Server: Encodable { let name: String; let agent: String; let path: String; let runs: String }
            let files: [Document]
            let skills: [Document]
            let servers: [Server]
        }
        func documents(_ documents: [CheckInput.Document]) -> [Body.Document] {
            documents.map { Body.Document(path: $0.path, agents: AITool.allCases.filter($0.agents.contains).map(\.rawValue), content: $0.content) }
        }
        let body = Body(
            files: documents(input.documents), skills: documents(input.skillDocuments),
            servers: input.servers.map { Body.Server(name: $0.name, agent: $0.agent.rawValue, path: $0.path, runs: CheckInput.runs($0)) }
        )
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

    // MARK: Backup

    /// Tells apart what this Mac remembers about each account on each server.
    func accountID(of email: String) -> String { "\(keychain.account) \(email)" }

    func backupStatus() async throws(ServiceProblem) -> BackupStatus {
        try decode(BackupStatus.self, from: await sendAsDevice("GET", "v1/backup"))
    }

    /// The first backup of an account also brings its recovery code. The server never shows it again.
    func save(_ backup: Data) async throws(ServiceProblem) -> String? {
        struct Answer: Decodable { let recoveryCode: String? }
        let name = [URLQueryItem(name: "name", value: deviceName)]
        return try decode(Answer.self, from: await sendAsDevice("PUT", "v1/backup", query: name, body: backup, timeout: 120)).recoveryCode
    }

    func backup(_ id: String) async throws(ServiceProblem) -> Backup {
        try decode(Backup.self, from: await sendAsDevice("GET", "v1/backup/\(id)", timeout: 120))
    }

    func deleteBackups() async throws(ServiceProblem) { try await sendAsDevice("DELETE", "v1/backup") }

    func askForApproval() async throws(ServiceProblem) {
        try await sendAsDevice("POST", "v1/devices/ask", body: encode(["name": deviceName]))
    }

    func answer(_ request: String, allow: Bool) async throws(ServiceProblem) {
        try await sendAsDevice("POST", "v1/devices/\(request)/answer", body: encode(["allow": allow]))
    }

    func removeDevice(_ id: String) async throws(ServiceProblem) { try await sendAsDevice("DELETE", "v1/devices/\(id)") }

    func recover(with code: String) async throws(ServiceProblem) {
        try await sendAsDevice("POST", "v1/devices/recover", body: encode(["name": deviceName, "code": code]))
    }

    func newRecoveryCode() async throws(ServiceProblem) -> String {
        struct Answer: Decodable { let recoveryCode: String }
        return try decode(Answer.self, from: await sendAsDevice("POST", "v1/recovery-code", body: encode([String: String]()))).recoveryCode
    }

    @discardableResult
    private func sendAsDevice(_ method: String, _ path: String, query: [URLQueryItem] = [], body: Data? = nil, timeout: TimeInterval = 30) async throws(ServiceProblem) -> Data {
        try await send(method, path, query: query, body: body, headers: ["X-AgenTidy-Device": device()], token: accessToken(), timeout: timeout)
    }

    /// Who this Mac is to the server. Outlives signing out, so it stays an approved computer.
    private func device() -> String {
        if let savedDevice { return savedDevice }
        var bytes = [UInt8](repeating: 0, count: 32)
        _ = SecRandomCopyBytes(kSecRandomDefault, bytes.count, &bytes)
        let secret = Data(bytes).base64EncodedString().replacing("+", with: "-").replacing("/", with: "_").replacing("=", with: "")
        let device = UUID().uuidString.lowercased() + "." + secret
        deviceKeychain.save(device)
        savedDevice = device
        return device
    }

    // MARK: Guidance

    /// What the vendors say about rules, and what they changed lately. The request says nothing about the user.
    /// Nil when nothing is new since `tag`.
    func guidance(since tag: String?) async throws(ServiceProblem) -> (data: Data, tag: String?)? {
        var request = URLRequest(url: server.appending(path: "v1/guidance"), timeoutInterval: 20)
        request.setValue(tag, forHTTPHeaderField: "If-None-Match")
        guard let (data, response) = try? await session.data(for: request), let response = response as? HTTPURLResponse else { throw .offline }
        if response.statusCode == 304 { return nil }
        guard response.statusCode == 200 else { throw .unavailable }
        return (data, response.value(forHTTPHeaderField: "ETag"))
    }

    // MARK: Requests

    @discardableResult
    private func post(_ path: String, _ body: some Encodable, token: String? = nil, timeout: TimeInterval) async throws(ServiceProblem) -> Data {
        try await send("POST", path, body: encode(body), token: token, timeout: timeout)
    }

    private func send(
        _ method: String, _ path: String, query: [URLQueryItem] = [], body: Data? = nil, headers: [String: String] = [:], token: String? = nil, timeout: TimeInterval
    ) async throws(ServiceProblem) -> Data {
        var request = URLRequest(url: server.appending(path: path).appending(queryItems: query), timeoutInterval: timeout)
        request.httpMethod = method
        request.httpBody = body
        if body != nil { request.setValue("application/json", forHTTPHeaderField: "Content-Type") }
        for (name, value) in headers { request.setValue(value, forHTTPHeaderField: name) }
        if let token { request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization") }
        guard let (data, response) = try? await session.data(for: request) else { throw .offline }
        guard let status = (response as? HTTPURLResponse)?.statusCode, (200..<300).contains(status) else {
            throw ServiceProblem(code: (try? JSONDecoder().decode(Failure.self, from: data))?.error ?? "")
        }
        return data
    }

    private func encode(_ body: some Encodable) throws(ServiceProblem) -> Data {
        do { return try JSONEncoder().encode(body) } catch { throw .unavailable }
    }

    private func decode<Answer: Decodable>(_ type: Answer.Type, from data: Data) throws(ServiceProblem) -> Answer {
        do { return try JSONDecoder().decode(type, from: data) } catch { throw .unavailable }
    }
}
