using System.Diagnostics;
using ChroniclesLauncher.Updates;
using System.Numerics;
using ChroniclesLauncher;
using ImGuiNET;
using NativeFileDialogNET;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.OpenGL.Extensions.ImGui;
using Silk.NET.Windowing;

try { return LauncherStorage.Managed ? RunLauncher(args) : UpdateHelper.HandleArguments(args) ?? RunLauncher(args); }
catch (Exception e) {
    var folder = LauncherStorage.DataDirectory;
    Directory.CreateDirectory(folder);
    File.WriteAllText(Path.Combine(folder, "launcher.log"), e.ToString());
    Console.Error.WriteLine(e);
    return 1;
}

static int RunLauncher(string[] args) {
using var launcherLease = InstallationLease.TryAcquireLauncher(InstallationLease.CanonicalRoot(AppContext.BaseDirectory));
if (launcherLease is null) return 0;
var runtime = Path.Combine(AppContext.BaseDirectory, "runtime");
((Silk.NET.Core.Loader.DefaultPathResolver)Silk.NET.Core.Loader.PathResolver.Default)
    .Resolvers.Add(name => new[] { Path.Combine(runtime, Path.GetFileName(name)) });
var options = WindowOptions.Default with {
    Title = "Castlevania Chronicles", Size = new Vector2D<int>(960, 580),
    WindowBorder = WindowBorder.Fixed, VSync = true, FramesPerSecond = 30, UpdatesPerSecond = 30,
    API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3))
};

GL? gl = null;
uint artworkTexture = 0;
uint logoTexture = 0;
Vector2 logoSize = default;
ImGuiController? ui = null;
IInputContext? input = null;
var disc = (args.FirstOrDefault()?.StartsWith("--") == true ? null : args.FirstOrDefault()) ?? LauncherStorage.LoadSelectedPath(LauncherStorage.DataDirectory) ?? "";
var status = "";
var error = false;
Task<int>? session = null;
bool selected = false;
var data = LauncherStorage.DataDirectory;
using var updateLifetime = new CancellationTokenSource();
using var updateHttp = ReleaseClient.CreateHttpClient();
var updates = UpdateCoordinator.Create(updateHttp, InstallationLease.CanonicalRoot(AppContext.BaseDirectory), data);
Task<bool>? installing = null;

var game = Path.Combine(runtime, OperatingSystem.IsWindows() ? "CastlevaniaChronicles.exe" : "CastlevaniaChronicles");
var accent = new Vector4(.78f,.24f,.30f,1);
var muted = new Vector4(.57f,.59f,.65f,1);

void Fail(string message) { status = message; error = true; }
var pendingUpdate = Path.Combine(InstallationLease.StateDirectory(AppContext.BaseDirectory), "ready-next-launch");
int StartGame()
{
    updates.SetGameRunning(true);
    try {
        return GameSession.RunAsync(GameLaunch.CreateStartInfo(game, disc, data),
            Path.Combine(data, "run.log")).GetAwaiter().GetResult();
    } finally {
        updates.SetGameRunning(false);
        updateLifetime.Cancel();
        if (updates.Status.Phase == UpdatePhase.Ready)
            File.WriteAllText(pendingUpdate, "ready");
    }
}

if (!LauncherStorage.Managed) UpdateHelper.Acknowledge(args);
var check = LauncherStorage.Managed ? Task.CompletedTask : updates.StartAsync(updateLifetime.Token);
if (!LauncherStorage.Managed && args.Length == 0 && File.Exists(pendingUpdate))
{
    File.Delete(pendingUpdate);
    if (check.Wait(TimeSpan.FromSeconds(3)) && updates.InstallIfReadyAsync(updateLifetime.Token).GetAwaiter().GetResult())
        return 0;
}
if (args.FirstOrDefault() != "--setup" && disc.Length > 0)
{
    Play();
    if (session is not null)
    {
        if (session.GetAwaiter().GetResult() == 0)
        {
            RememberDisc();
            return StartGame();
        }
        session = null;
        Fail("Could not read the USA disc. Please select it again.");
    }
    if (LauncherStorage.Managed && args.Length > 0)
    {
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data,"run.log"),status);
        Console.Error.WriteLine(status);
        return File.Exists(game) ? 2 : 1;
    }
}

using var window = Window.Create(options);
void RememberDisc()
{
    if (LauncherStorage.LoadSelectedPath(data) != disc)
        LauncherStorage.SaveSelectedPath(data, disc);
}
void Browse() {
    try {
        using var dialog = new NativeFileDialog().SelectFile().AddFilter("PlayStation disc", "cue,chd");
        if (dialog.Open(out string? path, File.Exists(disc) ? Path.GetDirectoryName(disc) : null) == DialogResult.Okay && path is not null) {
            disc = path; Play();
        }
    } catch (Exception e) { Fail(e.Message); }
}
void Play() {
    if (updates.Status.Phase == UpdatePhase.Installing) return;
    var selection = DiscSelection.Validate(disc);
    if (!selection.IsValid) { Fail(selection.Error!); return; }
    if (!File.Exists(game)) { Fail("Game files are missing. Extract the entire download and try again."); return; }
    try {
        disc = selection.Path!;
        status = "Checking disc..."; error = false;
        session = GameSession.RunAsync(GameLaunch.CreateValidationStartInfo(game, disc, data), Path.Combine(data,"validate.log"));
    } catch (Exception e) { Fail(e.Message); session = null; }
}
void ImportCard() {
    try {
        using var dialog = new NativeFileDialog().SelectFile().AddFilter("PlayStation memory card", "sav,mcr,mcd");
        if (dialog.Open(out string? path, null) != DialogResult.Okay || path is null) return;
        var destination = Path.Combine(data, "carda.sav");
        var settingsPath = Path.Combine(data, "settings.json");
        if (File.Exists(settingsPath)) {
            using var settings = System.Text.Json.JsonDocument.Parse(File.ReadAllText(settingsPath));
            if (settings.RootElement.TryGetProperty("CardAPath", out var value) && value.GetString() is { Length: > 0 } configured)
                destination = Path.GetFullPath(configured, data);
        }
        MemoryCardStorage.Import(path, destination);
        status = "Memory card imported into slot 1. Previous card backed up."; error = false;
    } catch (Exception e) { Fail(e.Message); }
}
void OpenLogs() {
    try {
        Directory.CreateDirectory(data);
        var info = OperatingSystem.IsWindows() ? new ProcessStartInfo(data) { UseShellExecute = true }
            : new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open") { UseShellExecute = false };
        if (!OperatingSystem.IsWindows()) info.ArgumentList.Add(data);
        Process.Start(info);
    } catch (Exception e) { Fail(e.Message); }
}
window.Load += () => {
    if (!OperatingSystem.IsMacOS())
    {
        using var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("ChroniclesLauncher.AppIcon.png")!;
        var icon = StbImageSharp.ImageResult.FromStream(stream, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        window.SetWindowIcon(new[] { new Silk.NET.Core.RawImage(icon.Width, icon.Height, icon.Data) });
    }
    gl = GL.GetApi(window);
    uint LoadTexture(string resource, out Vector2 dimensions)
    {
        using var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing launcher image: {resource}");
        var pixels = StbImageSharp.ImageResult.FromStream(stream, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        dimensions = new Vector2(pixels.Width, pixels.Height);
        var texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, texture);
        unsafe { fixed (byte* bytes = pixels.Data)
            gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba, (uint)pixels.Width, (uint)pixels.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, bytes); }
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        gl.BindTexture(TextureTarget.Texture2D, 0);
        return texture;
    }
    artworkTexture = LoadTexture("ChroniclesLauncher.Artwork.jpg", out _);
    logoTexture = LoadTexture("ChroniclesLauncher.Logo.png", out logoSize);
    input = window.CreateInput();
    ui = new ImGuiController(gl, window, input, null, () => {
        var io = ImGui.GetIO();
        unsafe { io.NativePtr->IniFilename = null; }
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;
        var font = Path.Combine(runtime,"LauncherFont.ttf");
        if (File.Exists(font)) {
            io.Fonts.AddFontFromFileTTF(font,17);

        } else { io.Fonts.AddFontDefault(); }
        var style = ImGui.GetStyle();
        style.WindowPadding = new Vector2(36,28); style.FramePadding = new Vector2(14,12);
        style.ItemSpacing = new Vector2(12,12); style.FrameRounding = 7; style.WindowBorderSize = 0;
        style.Colors[(int)ImGuiCol.WindowBg] = new Vector4(.055f,.06f,.08f,1);
        style.Colors[(int)ImGuiCol.Text] = new Vector4(.93f,.93f,.95f,1);
        style.Colors[(int)ImGuiCol.FrameBg] = new Vector4(.105f,.115f,.145f,1);
        style.Colors[(int)ImGuiCol.Button] = new Vector4(.14f,.15f,.19f,1);
        style.Colors[(int)ImGuiCol.ButtonHovered] = new Vector4(.21f,.22f,.27f,1);
        style.Colors[(int)ImGuiCol.ButtonActive] = new Vector4(.26f,.27f,.32f,1);
    });

    window.FileDrop += paths => { if (session is null && updates.Status.Phase != UpdatePhase.Installing && paths.Length > 0) { disc = paths[0]; Play(); } };
};
window.Render += delta => {
    if (session is { IsCompleted: true }) {
        try {
            var code = session.GetAwaiter().GetResult(); session = null;
            if (code == 0) {
                RememberDisc();
                selected = true;
                window.Close();
                return;
            }
            Fail("Could not read this disc. Select the USA edition (SLUS-01384).");
        } catch (Exception e) { session = null; Fail(e.Message); }
    }
    updates.SetGameRunning(session is not null);
    if (installing is { IsCompleted: true }) { if (installing.GetAwaiter().GetResult()) { window.Close(); return; } installing = null; }
    if (installing is null && updates.ReadySince is {} ready && DateTimeOffset.UtcNow-ready >= TimeSpan.FromSeconds(10))
        installing = updates.InstallIfReadyAsync(updateLifetime.Token);
    ui!.Update((float)delta);
    gl!.Clear(ClearBufferMask.ColorBufferBit);
    var size = ImGui.GetIO().DisplaySize;
    ImGui.SetNextWindowPos(Vector2.Zero); ImGui.SetNextWindowSize(size);
    ImGui.Begin("Launcher", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings);
    var draw = ImGui.GetWindowDrawList();
    var artWidth = size.Y * .75f;
    var artLeft = size.X - artWidth;
    if (artworkTexture != 0)
    {
        draw.AddImage((nint)artworkTexture, new Vector2(artLeft, 0), size);
        var dark = ImGui.ColorConvertFloat4ToU32(new Vector4(.055f,.06f,.08f,1));
        var clear = ImGui.ColorConvertFloat4ToU32(new Vector4(.055f,.06f,.08f,0));
        draw.AddRectFilledMultiColor(new Vector2(artLeft,0), new Vector2(artLeft+180,size.Y), dark,clear,clear,dark);
        var shade = ImGui.ColorConvertFloat4ToU32(new Vector4(.055f,.06f,.08f,.8f));
        draw.AddRectFilledMultiColor(new Vector2(artLeft,size.Y-130),size,clear,clear,shade,shade);
    }
    const float contentWidth = 480;
    var gold = new Vector4(.88f,.73f,.48f,1);
    var logoDisplaySize = new Vector2(320, 320 * logoSize.Y / logoSize.X);
    var logoPosition = new Vector2(36 + (contentWidth-logoDisplaySize.X)/2, 18);
    draw.AddImage((nint)logoTexture, logoPosition, logoPosition+logoDisplaySize);
    void Center(string text, float y, Vector4 color) {
        ImGui.SetCursorPos(new Vector2(36+(contentWidth-ImGui.CalcTextSize(text).X)/2,y));
        ImGui.TextColored(color,text);
    }
    uint line = ImGui.ColorConvertFloat4ToU32(new Vector4(.88f,.73f,.48f,.42f));
    draw.AddLine(new Vector2(46,258),new Vector2(170,258),line);
    draw.AddLine(new Vector2(382,258),new Vector2(506,258),line);
    Center("G A M E   D I S C", 249, gold);
    Center("Choose your original PlayStation disc image.", 292, Vector4.One);
    Center("USA  /  SLUS-01384     ·     CUE + BIN  or  CHD", 320, muted);
    ImGui.SetCursorPos(new Vector2(76,364));
    ImGui.BeginDisabled(session is not null || updates.Status.Phase == UpdatePhase.Installing);
    ImGui.PushStyleColor(ImGuiCol.Button,new Vector4(.63f,.10f,.17f,1));
    ImGui.PushStyleColor(ImGuiCol.ButtonHovered,accent);
    ImGui.PushStyleColor(ImGuiCol.ButtonActive,new Vector4(.48f,.07f,.12f,1));
    if (ImGui.Button(session is null ? "Select disc image" : "Checking disc...",new Vector2(400,54))) Browse();
    ImGui.PopStyleColor(3);
    ImGui.EndDisabled();
    if (error || status.StartsWith("Memory card")) {
        ImGui.SetCursorPos(new Vector2(46,434));
        ImGui.PushTextWrapPos(506);
        ImGui.TextColored(error ? new Vector4(1,.55f,.55f,1) : gold,status);
        ImGui.PopTextWrapPos();
    } else {
        Center("Or drop your .cue or .chd file here", 436, muted);
        Center("Next time, the game will open automatically.", 475, gold);
    }
    ImGui.SetCursorPos(new Vector2(36,530));
    ImGui.BeginDisabled(session is not null || updates.Status.Phase == UpdatePhase.Installing);
    if (ImGui.SmallButton("Import memory card")) ImportCard();
    ImGui.SameLine();
    if (ImGui.SmallButton("Open logs")) OpenLogs();
    ImGui.EndDisabled();
    UpdatePanel.Draw(updates, updateLifetime.Token);
    ImGui.End(); ui.Render();
};
window.Closing += () => {
    if (!selected) updateLifetime.Cancel();
    ui?.Dispose(); ui = null;
    input?.Dispose(); input = null;
    if (artworkTexture != 0) { gl?.DeleteTexture(artworkTexture); artworkTexture = 0; }
    if (logoTexture != 0) { gl?.DeleteTexture(logoTexture); logoTexture = 0; }
    gl?.Dispose(); gl = null;
};
try { window.Run(); }
catch (Exception e) {
    Directory.CreateDirectory(data);
    File.WriteAllText(Path.Combine(data,"launcher.log"),e.ToString());
    Console.Error.WriteLine(e);
    return 1;
}
finally { if (!selected) updateLifetime.Cancel(); if (session is not null) { try { session.GetAwaiter().GetResult(); } catch { } } ui?.Dispose(); input?.Dispose(); if (artworkTexture != 0) gl?.DeleteTexture(artworkTexture); if (logoTexture != 0) gl?.DeleteTexture(logoTexture); gl?.Dispose(); }
return selected ? StartGame() : 0;
}
