import AppKit

let assets = URL(fileURLWithPath: "launcher/DesktopLauncher/Assets")
let art = NSImage(contentsOf: assets.appendingPathComponent("AppIcon.png"))!
let folder = URL(fileURLWithPath: CommandLine.arguments[1])
for size in [16,32,128,256,512] {
    for scale in [1,2] {
        let pixels = size * scale
        let bitmap = NSBitmapImageRep(bitmapDataPlanes:nil, pixelsWide:pixels, pixelsHigh:pixels,
            bitsPerSample:8, samplesPerPixel:4, hasAlpha:true, isPlanar:false, colorSpaceName:.deviceRGB,
            bytesPerRow:0, bitsPerPixel:0)!
        let context = NSGraphicsContext(bitmapImageRep:bitmap)!
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = context
        context.cgContext.scaleBy(x: CGFloat(pixels)/1024, y: CGFloat(pixels)/1024)
        context.imageInterpolation = .high
        let frame = NSRect(x:100, y:100, width:824, height:824)
        let tile = NSBezierPath(roundedRect:frame, xRadius:186, yRadius:186)
        NSGraphicsContext.saveGraphicsState()
        let shadow = NSShadow()
        shadow.shadowOffset = NSSize(width:0,height: -CGFloat(pixels)*0.014)
        shadow.shadowBlurRadius = CGFloat(pixels)*0.024
        shadow.shadowColor = NSColor.black.withAlphaComponent(0.42)
        shadow.set()
        NSColor.black.setFill()
        tile.fill()
        NSGraphicsContext.restoreGraphicsState()
        tile.addClip()
        art.draw(in:frame)
        NSColor.white.withAlphaComponent(0.22).setStroke()
        tile.lineWidth = 5
        tile.stroke()
        NSGraphicsContext.restoreGraphicsState()
        let file = "icon_\(size)x\(size)" + (scale == 2 ? "@2x" : "") + ".png"
        try bitmap.representation(using:.png,properties:[:])!.write(to:folder.appendingPathComponent(file))
    }
}
