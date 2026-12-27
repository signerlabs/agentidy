// Draws what the Windows app shows as pictures and the Mac app draws itself: the green
// backdrop and the app icon. Also makes smaller copies of the shared art.
//   swift scripts/make-assets.swift        (on a Mac, from the windows folder)
// The icon pictures are packed into one .ico by make-ico.py.
import AppKit
import SwiftUI

let mac = URL(filePath: "../mac/AgenTidy"), out = URL(filePath: "src/AgenTidy.App/Assets")

func save(_ image: CGImage, _ path: String) {
    let url = out.appending(path: path)
    try! FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
    try! NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:])!.write(to: url)
}

func draw(_ width: Int, _ height: Int, _ body: (CGContext) -> Void) -> CGImage {
    let context = CGContext(data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    context.interpolationQuality = .high
    body(context)
    return context.makeImage()!
}

// The same mesh as Backdrop.swift.
@MainActor func backdrop() {
    let mesh = MeshGradient(
        width: 3, height: 3,
        points: [[0, 0], [0.5, 0], [1, 0], [0, 0.5], [0.62, 0.42], [1, 0.5], [0, 1], [0.5, 1], [1, 1]],
        colors: [
            Color(red: 0.03, green: 0.29, blue: 0.24), Color(red: 0.04, green: 0.36, blue: 0.29), Color(red: 0.05, green: 0.47, blue: 0.37),
            Color(red: 0.02, green: 0.22, blue: 0.19), Color(red: 0.05, green: 0.40, blue: 0.32), Color(red: 0.03, green: 0.31, blue: 0.27),
            Color(red: 0.01, green: 0.13, blue: 0.13), Color(red: 0.02, green: 0.19, blue: 0.17), Color(red: 0.01, green: 0.15, blue: 0.16)
        ]
    )
    let image = ImageRenderer(content: mesh.frame(width: 1260, height: 820)).cgImage!
    save(draw(1260, 820) { $0.draw(image, in: CGRect(x: 0, y: 0, width: 1260, height: 820)) }, "Backdrop.png")
}

/// Fills the whole square: Windows icons have no margin around them.
func icon(_ size: Int) {
    let side = Double(size), scale = side / 1024
    save(draw(size, size) { context in
        let corner = side * 0.2
        context.addPath(CGPath(roundedRect: CGRect(x: 0, y: 0, width: side, height: side), cornerWidth: corner, cornerHeight: corner, transform: nil))
        context.clip()
        let colors = [CGColor(srgbRed: 0.12157, green: 0.54118, blue: 0.44706, alpha: 1), CGColor(srgbRed: 0.03922, green: 0.18039, blue: 0.16863, alpha: 1)]
        context.drawLinearGradient(CGGradient(colorsSpace: nil, colors: colors as CFArray, locations: nil)!, start: CGPoint(x: 0, y: side), end: .zero, options: [])
        for (name, color) in [("body", CGColor(srgbRed: 0.98, green: 0.973, blue: 0.945, alpha: 1)), ("leg", CGColor(srgbRed: 1, green: 0.757, blue: 0.27, alpha: 1))] {
            let shape = NSImage(contentsOf: mac.appending(path: "AppIcon.icon/Assets/\(name).svg"))!
            // A larger mark than on the Mac, so it can still be read at 16 pixels.
            let grow = size <= 32 ? 1.45 : 1.25, whole = 1024 * scale * grow, origin = (side - whole) / 2
            let mask = draw(size, size) { inner in
                NSGraphicsContext.current = NSGraphicsContext(cgContext: inner, flipped: false)
                shape.draw(in: CGRect(x: origin, y: origin, width: whole, height: whole))
            }
            context.saveGState()
            if size >= 48 { context.setShadow(offset: CGSize(width: 0, height: -side * 0.012), blur: side * 0.03, color: CGColor(gray: 0, alpha: 0.35)) }
            context.beginTransparencyLayer(auxiliaryInfo: nil)
            context.clip(to: CGRect(x: 0, y: 0, width: side, height: side), mask: draw(size, size) { inner in
                // A clip mask counts brightness, and the shapes are white on nothing.
                inner.setFillColor(gray: 0, alpha: 1)
                inner.fill(CGRect(x: 0, y: 0, width: side, height: side))
                inner.draw(mask, in: CGRect(x: 0, y: 0, width: side, height: side))
            }.gray)
            context.setFillColor(color)
            context.fill(CGRect(x: 0, y: 0, width: side, height: side))
            context.endTransparencyLayer()
            context.restoreGState()
        }
    }, "../obj/icon/\(size).png")
}

extension CGImage {
    var gray: CGImage {
        let context = CGContext(data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue)!
        context.draw(self, in: CGRect(x: 0, y: 0, width: width, height: height))
        return context.makeImage()!
    }
}

/// Copies a picture, no larger than twice the size it is shown at.
func copy(_ name: String, largest: Int) {
    let base = name.split(separator: "/").last!
    let source = NSImage(contentsOf: mac.appending(path: "Assets.xcassets/\(name).imageset/\(base).png"))!.cgImage(forProposedRect: nil, context: nil, hints: nil)!
    let scale = min(1, Double(largest) / Double(max(source.width, source.height)))
    let width = Int(Double(source.width) * scale), height = Int(Double(source.height) * scale)
    save(draw(width, height) { $0.draw(source, in: CGRect(x: 0, y: 0, width: width, height: height)) }, "\(name).png")
}

MainActor.assumeIsolated { backdrop() }
for size in [16, 20, 24, 32, 40, 48, 64, 128, 256] { icon(size) }
for name in ["rules", "skill", "mcp", "plugin"] {
    copy("Art/key-\(name)", largest: 1100)
    copy("Art/key-\(name)-off", largest: 1100)
    copy("Art/kind-\(name)", largest: 224)
}
for name in ["bubbles", "check", "cloud", "magnifier", "plates", "plug"] { copy("Art/\(name)", largest: 640) }
for name in ["claude", "codex", "gemini"] { copy("Tools/\(name)", largest: 160) }
