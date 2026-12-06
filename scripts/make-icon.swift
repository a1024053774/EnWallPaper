// Draws the app icon: a gilded frame hung on a midnight-blue gallery wall under a track spot,
// the same scene the app renders on the desktop. Usage: swift scripts/make-icon.swift  → Resources/AppIcon.icns
import AppKit
import CoreGraphics

let S: CGFloat = 1024
let cs = CGColorSpace(name: CGColorSpace.sRGB)!

func rgb(_ hex: UInt32, _ a: CGFloat = 1) -> CGColor {
    CGColor(srgbRed: CGFloat((hex >> 16) & 0xFF) / 255, green: CGFloat((hex >> 8) & 0xFF) / 255, blue: CGFloat(hex & 0xFF) / 255, alpha: a)
}
func grad(_ stops: [(CGFloat, CGColor)]) -> CGGradient {
    CGGradient(colorsSpace: cs, colors: stops.map(\.1) as CFArray, locations: stops.map(\.0))!
}

let ctx = CGContext(data: nil, width: Int(S), height: Int(S), bitsPerComponent: 8, bytesPerRow: 0, space: cs,
                    bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!

// macOS icon grid: 824pt rounded square centred on a 1024 canvas, with a soft drop shadow.
let body = CGRect(x: 100, y: 100, width: 824, height: 824)
let shape = CGPath(roundedRect: body, cornerWidth: 185, cornerHeight: 185, transform: nil)
ctx.saveGState()
ctx.setShadow(offset: CGSize(width: 0, height: -10), blur: 28, color: rgb(0x000000, 0.35))
ctx.addPath(shape); ctx.setFillColor(rgb(0x172338)); ctx.fillPath()
ctx.restoreGState()

ctx.saveGState()
ctx.addPath(shape); ctx.clip()
// Wall: midnight blue, darker toward the corners.
ctx.drawLinearGradient(grad([(0, rgb(0x1C2B45)), (1, rgb(0x0E1626))]), start: CGPoint(x: 0, y: body.maxY), end: CGPoint(x: 0, y: body.minY), options: [])

let frame = CGRect(x: 312, y: 250, width: 400, height: 470)
let lensY: CGFloat = 808

// Beam from the lens to the frame, then the pool of light on the wall.
ctx.saveGState()
let beam = CGMutablePath()
beam.addLines(between: [CGPoint(x: 494, y: lensY), CGPoint(x: 530, y: lensY),
                        CGPoint(x: frame.maxX + 70, y: frame.minY + 60), CGPoint(x: frame.minX - 70, y: frame.minY + 60)])
beam.closeSubpath()
ctx.addPath(beam); ctx.clip()
ctx.setBlendMode(.screen)
ctx.drawLinearGradient(grad([(0, rgb(0xFFD9A0, 0.55)), (1, rgb(0xFFD9A0, 0.04))]),
                       start: CGPoint(x: 0, y: lensY), end: CGPoint(x: 0, y: frame.minY + 60), options: [])
ctx.restoreGState()
ctx.saveGState(); ctx.setBlendMode(.screen)
ctx.translateBy(x: 512, y: 540); ctx.scaleBy(x: 330, y: 360)
ctx.drawRadialGradient(grad([(0, rgb(0xFFD9A0, 0.42)), (0.55, rgb(0xFFD9A0, 0.14)), (1, rgb(0xFFE2B8, 0))]),
                       startCenter: .zero, startRadius: 0, endCenter: .zero, endRadius: 1, options: [])
ctx.restoreGState()

// Track and spot.
ctx.setFillColor(rgb(0x0A0C10)); ctx.fill(CGRect(x: 400, y: 864, width: 224, height: 10))
ctx.fill(CGRect(x: 507, y: 838, width: 10, height: 26))
let can = CGMutablePath()
can.addLines(between: [CGPoint(x: 488, y: 842), CGPoint(x: 536, y: 842), CGPoint(x: 544, y: lensY), CGPoint(x: 480, y: lensY)])
can.closeSubpath()
ctx.addPath(can); ctx.setFillColor(rgb(0x14171D)); ctx.fillPath()
ctx.saveGState(); ctx.setBlendMode(.screen)
ctx.translateBy(x: 512, y: lensY); ctx.scaleBy(x: 70, y: 30)
ctx.drawRadialGradient(grad([(0, rgb(0xFFF1D6, 0.9)), (0.35, rgb(0xFFE2B8, 0.35)), (1, rgb(0xFFE2B8, 0))]),
                       startCenter: .zero, startRadius: 0, endCenter: .zero, endRadius: 1, options: [])
ctx.restoreGState()
ctx.setFillColor(rgb(0xFFF4DE)); ctx.fillEllipse(in: CGRect(x: 484, y: lensY - 6, width: 56, height: 12))

// Frame shadow, gilded moulding (four mitred sides), ivory mat, picture.
ctx.saveGState()
ctx.setShadow(offset: CGSize(width: 0, height: -22), blur: 36, color: rgb(0x000000, 0.6))
ctx.setFillColor(rgb(0x000000)); ctx.fill(frame)
ctx.restoreGState()
let band: CGFloat = 34
let inner = frame.insetBy(dx: band, dy: band)
let sides: [(CGFloat, [CGPoint])] = [
    (1.25, [CGPoint(x: frame.minX, y: frame.maxY), CGPoint(x: frame.maxX, y: frame.maxY), CGPoint(x: inner.maxX, y: inner.maxY), CGPoint(x: inner.minX, y: inner.maxY)]),
    (0.70, [CGPoint(x: frame.minX, y: frame.minY), CGPoint(x: frame.maxX, y: frame.minY), CGPoint(x: inner.maxX, y: inner.minY), CGPoint(x: inner.minX, y: inner.minY)]),
    (1.0, [CGPoint(x: frame.minX, y: frame.minY), CGPoint(x: frame.minX, y: frame.maxY), CGPoint(x: inner.minX, y: inner.maxY), CGPoint(x: inner.minX, y: inner.minY)]),
    (0.88, [CGPoint(x: frame.maxX, y: frame.minY), CGPoint(x: frame.maxX, y: frame.maxY), CGPoint(x: inner.maxX, y: inner.maxY), CGPoint(x: inner.maxX, y: inner.minY)]),
]
for (k, pts) in sides {
    let p = CGMutablePath(); p.addLines(between: pts); p.closeSubpath()
    ctx.saveGState(); ctx.addPath(p); ctx.clip()
    func gold(_ v: CGFloat) -> CGColor { CGColor(srgbRed: min(1, 0.70 * v), green: min(1, 0.53 * v), blue: min(1, 0.25 * v), alpha: 1) }
    let a = pts[0], b = pts[3]
    let from = CGPoint(x: (a.x + pts[1].x) / 2, y: (a.y + pts[1].y) / 2), to = CGPoint(x: (b.x + pts[2].x) / 2, y: (b.y + pts[2].y) / 2)
    ctx.drawLinearGradient(grad([(0, gold(0.7 * k)), (0.38, gold(1.22 * k)), (0.7, gold(k)), (1, gold(0.55 * k))]),
                           start: from, end: to, options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
    ctx.restoreGState()
}
let mat = inner
ctx.setFillColor(rgb(0xF3EEE2)); ctx.fill(mat)
let pic = mat.insetBy(dx: 30, dy: 34).offsetBy(dx: 0, dy: 3)

// The picture: a night landscape with a large moon, in the spirit of the works the app hangs.
ctx.saveGState(); ctx.clip(to: pic)
ctx.drawLinearGradient(grad([(0, rgb(0x2E4C8C)), (0.6, rgb(0x1C3366)), (1, rgb(0x15254A))]),
                       start: CGPoint(x: 0, y: pic.maxY), end: CGPoint(x: 0, y: pic.minY), options: [])
// Swirl strokes in the sky.
ctx.setLineCap(.round)
for (i, y) in [pic.maxY - 70, pic.maxY - 125, pic.maxY - 175].enumerated() {
    let p = CGMutablePath()
    p.move(to: CGPoint(x: pic.minX - 10, y: y))
    p.addCurve(to: CGPoint(x: pic.maxX + 10, y: y - 14), control1: CGPoint(x: pic.minX + 80, y: y + 34), control2: CGPoint(x: pic.maxX - 90, y: y - 40))
    ctx.addPath(p); ctx.setStrokeColor(rgb(i == 1 ? 0x8FB2E8 : 0x5F86C8, 0.75)); ctx.setLineWidth(9); ctx.strokePath()
}
let moon = CGPoint(x: pic.maxX - 62, y: pic.maxY - 64)
ctx.saveGState(); ctx.setBlendMode(.screen)
ctx.drawRadialGradient(grad([(0, rgb(0xFFE89A, 0.85)), (1, rgb(0xFFE89A, 0))]), startCenter: moon, startRadius: 0, endCenter: moon, endRadius: 70, options: [])
ctx.restoreGState()
ctx.setFillColor(rgb(0xF6D763)); ctx.fillEllipse(in: CGRect(x: moon.x - 26, y: moon.y - 26, width: 52, height: 52))
// Hills and a cypress.
let hills = CGMutablePath()
hills.move(to: CGPoint(x: pic.minX, y: pic.minY + 92))
hills.addCurve(to: CGPoint(x: pic.maxX, y: pic.minY + 70), control1: CGPoint(x: pic.minX + 90, y: pic.minY + 140), control2: CGPoint(x: pic.maxX - 110, y: pic.minY + 40))
hills.addLine(to: CGPoint(x: pic.maxX, y: pic.minY)); hills.addLine(to: CGPoint(x: pic.minX, y: pic.minY)); hills.closeSubpath()
ctx.addPath(hills); ctx.setFillColor(rgb(0x182A3F)); ctx.fillPath()
let cypress = CGMutablePath()
cypress.move(to: CGPoint(x: pic.minX + 58, y: pic.minY))
cypress.addCurve(to: CGPoint(x: pic.minX + 82, y: pic.maxY - 96), control1: CGPoint(x: pic.minX + 30, y: pic.minY + 150), control2: CGPoint(x: pic.minX + 66, y: pic.maxY - 170))
cypress.addCurve(to: CGPoint(x: pic.minX + 118, y: pic.minY), control1: CGPoint(x: pic.minX + 108, y: pic.maxY - 170), control2: CGPoint(x: pic.minX + 136, y: pic.minY + 140))
cypress.closeSubpath()
ctx.addPath(cypress); ctx.setFillColor(rgb(0x0F1D17)); ctx.fillPath()
ctx.restoreGState()
// Mat bevel shadow onto the picture top.
ctx.saveGState(); ctx.clip(to: pic)
ctx.drawLinearGradient(grad([(0, rgb(0x000000, 0.35)), (1, rgb(0x000000, 0))]), start: CGPoint(x: 0, y: pic.maxY), end: CGPoint(x: 0, y: pic.maxY - 14), options: [])
ctx.restoreGState()

// Light falling on the frame: brighter top, falling off toward the bottom.
ctx.saveGState(); ctx.clip(to: frame); ctx.setBlendMode(.softLight)
ctx.drawLinearGradient(grad([(0, rgb(0xFFE2B8, 0.55)), (0.55, rgb(0xFFE2B8, 0)), (1, rgb(0x000000, 0.35))]),
                       start: CGPoint(x: 0, y: frame.maxY), end: CGPoint(x: 0, y: frame.minY), options: [])
ctx.restoreGState()

// Vignette and a thin highlight on the icon's top edge.
ctx.saveGState(); ctx.setBlendMode(.multiply)
ctx.translateBy(x: 512, y: 560); ctx.scaleBy(x: 520, y: 560)
ctx.drawRadialGradient(grad([(0.55, rgb(0x000000, 0)), (1, rgb(0x000000, 0.55))]), startCenter: .zero, startRadius: 0,
                       endCenter: .zero, endRadius: 1, options: [.drawsAfterEndLocation])
ctx.restoreGState()
ctx.restoreGState()
ctx.addPath(CGPath(roundedRect: body.insetBy(dx: 1.5, dy: 1.5), cornerWidth: 184, cornerHeight: 184, transform: nil))
ctx.setStrokeColor(rgb(0xFFFFFF, 0.10)); ctx.setLineWidth(3); ctx.strokePath()

// Write the iconset and convert to .icns.
let root = URL(fileURLWithPath: CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : FileManager.default.currentDirectoryPath)
let set = root.appendingPathComponent("build/AppIcon.iconset")
try? FileManager.default.removeItem(at: set)
try! FileManager.default.createDirectory(at: set, withIntermediateDirectories: true)
let master = ctx.makeImage()!
for (px, name) in [(16, "16x16"), (32, "16x16@2x"), (32, "32x32"), (64, "32x32@2x"), (128, "128x128"), (256, "128x128@2x"),
                   (256, "256x256"), (512, "256x256@2x"), (512, "512x512"), (1024, "512x512@2x")] {
    let c = CGContext(data: nil, width: px, height: px, bitsPerComponent: 8, bytesPerRow: 0, space: cs,
                      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    c.interpolationQuality = .high
    c.draw(master, in: CGRect(x: 0, y: 0, width: px, height: px))
    let rep = NSBitmapImageRep(cgImage: c.makeImage()!)
    try! rep.representation(using: .png, properties: [:])!.write(to: set.appendingPathComponent("icon_\(name).png"))
}
try! NSBitmapImageRep(cgImage: master).representation(using: .png, properties: [:])!
    .write(to: root.appendingPathComponent("Resources/AppIcon-1024.png"))
print("wrote \(set.path)")
