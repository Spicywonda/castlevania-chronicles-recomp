using System.Runtime.InteropServices;

namespace Chronicles;

internal static class MacDockIcon
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    [DllImport(ObjC)] private static extern nint objc_getClass(string name);
    [DllImport(ObjC)] private static extern nint sel_registerName(string name);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] private static extern nint Get(nint target, nint selector);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] private static extern nint Init(nint target, nint selector, nint value);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] private static extern nint StringFromUtf8(nint target, nint selector, string value);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] private static extern void Set(nint target, nint selector, nint value);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] private static extern void Release(nint target, nint selector);

    public static void Apply()
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../Resources/AppIcon.icns"));
        if (!File.Exists(path)) return;
        var app = Get(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
        var name = StringFromUtf8(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), path);
        var image = Init(Get(objc_getClass("NSImage"), sel_registerName("alloc")), sel_registerName("initWithContentsOfFile:"), name);
        if (image == 0) return;
        Set(app, sel_registerName("setApplicationIconImage:"), image);
        Release(image, sel_registerName("release"));
    }
}
