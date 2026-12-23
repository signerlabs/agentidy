import Foundation

/// What an AI answers, before anything in it has been checked. Numbers stand for the parts of the message.
nonisolated struct RawAnswer: Decodable {
    struct Problem: Decodable {
        struct Quote: Decodable {
            let file: Int
            let line: Int
            let quote: String
        }

        struct Change: Decodable {
            let file: Int
            let line: Int
            let find: String
            let replace: String
        }

        struct Option: Decodable {
            let title: String
            let changes: [Change]
            let setAside: [Int]
            let turnOff: [Int]
        }

        let kind: String
        let title: String
        let why: String
        let guidance: String?
        let evidence: [Quote]
        let options: [Option]
    }

    let findings: [Problem]
}
