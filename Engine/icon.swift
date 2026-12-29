// Regenerate the original, vector-drawn FlyLab Dock icon on macOS.
// Run from the Unity project root using "swift Engine/icon.swift".
import AppKit
import Foundation

let px = 1024
let bitmap=NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:px,pixelsHigh:px,bitsPerSample:8,samplesPerPixel:4,hasAlpha:true,isPlanar:false,colorSpaceName:.deviceRGB,bytesPerRow:0,bitsPerPixel:0)!
let context=NSGraphicsContext(bitmapImageRep:bitmap)!
NSGraphicsContext.current=context
context.shouldAntialias=true
let graphics=context.cgContext
graphics.translateBy(x:0,y:1024)
graphics.scaleBy(x:1,y:-1)
func color(_ n:Int,_ alpha:CGFloat=1) -> NSColor {
    NSColor(srgbRed:CGFloat((n>>16)&255)/255,green:CGFloat((n>>8)&255)/255,blue:CGFloat(n&255)/255,alpha:alpha)
}
func line(_ v:[CGPoint],_ c:NSColor,_ width:CGFloat) {
    let path=NSBezierPath()
    path.move(to:v[0])
    for p in v.dropFirst(){path.line(to:p)}
    path.lineJoinStyle = .round
    path.lineCapStyle = .round
    path.lineWidth=width;c.setStroke();path.stroke()
}
func disc(_ x:CGFloat,_ y:CGFloat,_ r:CGFloat,_ c:NSColor) {
    c.setFill()
    NSBezierPath(ovalIn:NSRect(x:x-r,y:y-r,width:2*r,height:2*r)).fill()
}
let tile=NSBezierPath(roundedRect:NSRect(x:82,y:82,width:860,height:860),xRadius:199,yRadius:199)
NSGradient(colors:[color(0x1c4259),color(0x0f2538),color(0x071220)])!.draw(in:tile,angle:72)
tile.lineWidth=6;color(0x75e7ff,0.32).setStroke();tile.stroke()
for sign:CGFloat in [-1,1] {
    func pt(_ x:CGFloat,_ y:CGFloat)->CGPoint {CGPoint(x:512+x*sign,y:y)}
    let wing=NSBezierPath()
    wing.move(to:pt(44,392))
    wing.curve(to:pt(302,543),controlPoint1:pt(160,345),controlPoint2:pt(275,435))
    wing.curve(to:pt(226,685),controlPoint1:pt(352,682),controlPoint2:pt(289,715))
    wing.curve(to:pt(44,392),controlPoint1:pt(127,639),controlPoint2:pt(64,509))
    wing.close()
    NSGradient(colors:[color(0x8dedff,0.76),color(0x217aa2,0.18)])!.draw(in:wing,angle:86)
    wing.lineWidth=27;wing.lineCapStyle = .round;color(0xa9f5fc).setStroke();wing.stroke()
    line([pt(48,402),pt(186,524),pt(263,640)],color(0x94f1fc),18)
    line([pt(186,524),pt(262,490)],color(0x94f1fc),14)
    line([pt(184,525),pt(158,601)],color(0x94f1fc),14)
    line([pt(36,360),pt(148,283),pt(218,271)],color(0x8ae6ef),25)
    line([pt(37,569),pt(121,711),pt(177,749)],color(0x79dbe8),23)
    disc(pt(187,524).x,524,26,color(0xe7fdff))
    disc(pt(219,271).x,271,20,color(0xc3f7fb))
    disc(pt(178,749).x,749,20,color(0xb9f6fc))
}
let body=NSBezierPath(ovalIn:NSRect(x:450,y:365,width:124,height:392))
NSGradient(colors:[color(0xffdb91),color(0xffac4d)])!.draw(in:body,angle:86)
line([CGPoint(x:457,y:553),CGPoint(x:567,y:553)],color(0x10293d),19)
line([CGPoint(x:462,y:623),CGPoint(x:562,y:623)],color(0x10293d),19)
disc(512,290,67,color(0xffcb78))
disc(532,268,17,color(0xffebba))
context.flushGraphics()
try bitmap.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:"Assets/FlyLab.png"))
