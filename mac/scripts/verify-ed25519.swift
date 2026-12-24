// Checks a signature the way the app's updater will: the one in the update feed must be
// valid for the DMG under the public key the app carries.
//
//   xcrun swift scripts/verify-ed25519.swift <public key, base64> <file> <signature, base64>
//
// Exits 0 when the signature is valid, 1 when it is not, 2 when the arguments are unusable.
import CryptoKit
import Foundation

let arguments = CommandLine.arguments
guard arguments.count == 4,
      let keyData = Data(base64Encoded: arguments[1]),
      let key = try? Curve25519.Signing.PublicKey(rawRepresentation: keyData),
      let signature = Data(base64Encoded: arguments[3]),
      let file = try? Data(contentsOf: URL(fileURLWithPath: arguments[2]), options: .mappedIfSafe)
else {
    FileHandle.standardError.write(Data("usage: verify-ed25519.swift <public key> <file> <signature>\n".utf8))
    exit(2)
}
exit(key.isValidSignature(signature, for: file) ? 0 : 1)
