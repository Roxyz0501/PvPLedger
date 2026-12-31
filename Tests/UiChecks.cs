using System.Reflection;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using PvPLedger;

internal static unsafe class UiChecks
{
    // Capture ImGui's real clipboard writes without touching the user's clipboard.
    private static string? captured;
    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static void Capture(void* _, byte* text) => captured = Marshal.PtrToStringUTF8((nint)text);

    internal static T Stub<T>() where T : class => DispatchProxy.Create<T, UiStub>();
    public static void Run(string output)
    {
        Directory.CreateDirectory(output); UiStub.Directory = Path.Combine(output, "config");
        ImGui.CreateContext(); var io = ImGui.GetIO(); io.DisplaySize = new(1440, 900); io.DeltaTime = 1f / 60;
        io.ConfigInputTrickleEventQueue = false;
        io.SetClipboardTextFn = (delegate* unmanaged[Cdecl]<void*, byte*, void>)&Capture;
        ConfigurationStore? configStore = null;
        HistoryStore? finalStore = null;
        using (var plugin = new Plugin(Stub<IDalamudPluginInterface>(), Stub<ICommandManager>(), Stub<IClientState>(), Stub<IPlayerState>(),
            Stub<IDutyState>(), Stub<IDataManager>(), Stub<IFramework>(), Stub<IChatGui>(), Stub<IGameInteropProvider>(), Stub<IPluginLog>()))
        {
            var type = plugin.GetType();
            void Set(string field, object? value) => type.GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(plugin,value);
            object? Call(string method) => type.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(plugin,null);
            var owner = HistoryStore.OwnerKey(123);
            Program.Check(UiStub.CommandName == "/pvpledger" && UiStub.Command != null, "Public command registered");
            UiStub.Command!.Handler(UiStub.CommandName!, "");
            Program.Check((bool)type.GetField("open", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(plugin)!, "Command opens the main window");
            Set("owner", owner); Set("preview", true);
            UiStub.Config.X = 1020; UiStub.Config.Y = 200;
            var now = DateTimeOffset.UtcNow;
            var sample = new MatchSummary(Guid.NewGuid(), now.AddMinutes(-5), now, Mode.Frontline, "Test Arena", "Example Player", 7, 2, 16, MatchOutcome.First, true, false, false, 4, 12, false);
            Set("history", new[] {sample, sample with { Id = Guid.NewGuid(), Mode = Mode.CrystallineConflict, Outcome = MatchOutcome.Victory }, sample with { Id = Guid.NewGuid(), Mode = Mode.RivalWings, Outcome = MatchOutcome.Defeat }});
            Set("count", 3);
            io.Fonts.Build();
            var fontText = Loc.FontText + (string)type.GetField("commandFontText", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(plugin)!;
            foreach (var f in UiStub.Fonts) foreach (var ch in fontText.Distinct().Where(c => !char.IsControl(c))) Program.Check(f.FindGlyphNoFallback(ch) != null, "Glyph " + ch);
            var textures = new Dictionary<ulong, (nint,int,int)>();
            for (int i = 0; i < io.Fonts.Textures.Size; i++)
            {
                byte* pixels; int w = 0, h = 0, bpp = 0; io.Fonts.GetTexDataAsRGBA32(i, &pixels, &w, &h, &bpp);
                io.Fonts.SetTexID(i, new ImTextureID((ulong)i + 1)); textures[(ulong)i + 1] = ((nint)pixels, w, h);
            }
            void Frame() { ImGui.NewFrame(); Call("Draw"); ImGui.Render(); }
            void Click(float x, float y) { io.AddMousePosEvent(x,y); Frame(); io.AddMouseButtonEvent(0,true); Frame(); io.AddMouseButtonEvent(0,false); Frame(); Frame(); }
            foreach (var language in new[] { "ja", "en", "de", "fr", "ko", "zh-Hans", "zh-Hant" })
            {
                UiStub.Config.Language = language; Frame(); Frame(); Frame();
                Program.Check(ImGui.GetDrawData().TotalVtxCount > 0, "Production UI draws " + language);
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, language + ".bmp"));
            }
            UiStub.Config.Language = "ja"; Frame(); Frame();
            var saves = UiStub.Saves;
            for (int i = 0; i < 200; i++) Frame();
            Program.Check(UiStub.Saves == saves, "Unchanged rendering: zero config writes");
            var historyStore = (HistoryStore)type.GetField("store", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(plugin)!;
            Program.Check(historyStore.Reads == 0 && historyStore.Writes == 0, "UI frames: zero history IO");
            void SelectTab(int index)
            {
                // Let ImGui update tab widths after a language change.
                Frame(); Frame();
                var bar = ImGui.GetCurrentContext().TabBars.Buf[0];
                var tab = bar.Tabs[index];
                Click(bar.BarRect.Min.X + tab.Offset + tab.Width / 2 - bar.ScrollingAnim,
                    (bar.BarRect.Min.Y + bar.BarRect.Max.Y) / 2);
                Program.Check(ImGui.GetCurrentContext().TabBars.Buf[0].SelectedTabId == tab.ID, "Selected tab " + index);
            }
            SelectTab(2);
            Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, "settings-ja.bmp"));
            // ImGui stops text logging at the end of the first top-level window.
            Set("preview", false);
            UiStub.Config.Language = "zh-Hant";
            int choice = 0;
            foreach (var (code, title) in new[] { ("ja", "コマンド"), ("en", "Commands"), ("de", "Befehle"),
                ("fr", "Commandes"), ("ko", "명령어"), ("zh-Hans", "命令"), ("zh-Hant", "指令") })
            {
                SelectTab(4);
                var tabs = ImGui.GetCurrentContext().TabBars.Buf[0].BarRect;
                Click(tabs.Min.X + 20, tabs.Max.Y + 12);
                var popups = ImGui.GetCurrentContext().OpenPopupStack;
                Program.Check(popups.Size == 1 && popups.Data[0].Window != null, "Language menu open");
                var menu = popups.Data[0].Window;
                float row = (menu->Size.Y - 2 * menu->WindowPadding.Y + ImGui.GetStyle().ItemSpacing.Y) / 7;
                Click(menu->Pos.X + 24, menu->Pos.Y + menu->WindowPadding.Y + row * (choice++ + .5f));
                Program.Check(UiStub.Config.Language == code && UiStub.Command.HelpMessage == Loc.Get(code, "CommandHelp"),
                    "Language selection also updates command help " + code);
                SelectTab(3);
                io.AddMousePosEvent(0, 0); Frame(); Frame();
                captured = null;
                ImGui.NewFrame(); ImGui.LogToClipboard(); Call("Draw"); ImGui.LogFinish(); ImGui.Render();
                var context = ImGui.GetCurrentContext();
                var bar = context.TabBars.Buf[0];
                string[] ids = ["History", "HistoryFiles", "Settings", "PluginCommandReference", "LanguageSettings", "Support"];
                Program.Check(bar.Tabs.Size == ids.Length, "No empty dependency tab " + code);
                for (int i = 0; i < ids.Length; i++)
                {
                    var name = Marshal.PtrToStringUTF8((nint)(bar.TabsNames.Buf.Data + bar.Tabs[i].NameOffset))!;
                    Program.Check(name.EndsWith("###" + ids[i], StringComparison.Ordinal), "Tab order " + code + " " + name);
                    if (i == 3) Program.Check(name == title + "###PluginCommandReference", "Localized command tab " + code);
                }
                Program.Check(captured?.Contains(Loc.Get(code, "CommandHelp")) == true && captured.Contains("/pvpledger"),
                    "Localized command description " + code + " " + captured);
                Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, "commands-" + code + ".bmp"));
                int active = 0;
                for (int i = 0; i < context.Tables.Buf.Size; i++)
                {
                    var table = context.Tables.Buf[i];
                    if (table.LastFrameActive != context.FrameCount) continue;
                    active++;
                    Program.Check(table.ColumnsCount == 3 && table.CurrentRow == 1, "One root, no subcommand column " + code);
                    captured = null;
                    Click(table.Columns.Data[2].WorkMinX + 6, table.RowPosY1 + 7);
                    Program.Check(captured == UiStub.CommandName, "Copy exact registered command " + code);
                }
                Program.Check(active == 1, "Command table visible " + code);
            }
            Program.Check(historyStore.Reads == 0 && historyStore.Writes == 0, "Command tab: zero history IO");
            // Render each tab directly in a real ImGui window to verify all localized content and scope balance.
            foreach (var language in new[] { "ja", "en", "de", "fr", "ko", "zh-Hans", "zh-Hant" })
            {
                UiStub.Config.Language = language;
                foreach (var method in new[] { "DrawSettings", "DrawLanguage" })
                {
                    ImGui.NewFrame(); ImGui.SetNextWindowPos(new(60,60)); ImGui.SetNextWindowSize(new(920,800));
                    ImGui.Begin(method + "###Direct" + method);
                    var fonts = type.GetField("fonts", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(plugin)!;
                    using ((IDisposable)fonts.GetType().GetMethod("Push")!.Invoke(fonts, [language])!) Call(method);
                    ImGui.End(); ImGui.Render();
                    Renderer.Render(ImGui.GetDrawData(), textures, Path.Combine(output, method + "-" + language + ".bmp"));
                }
            }
            Program.Check(UiStub.Saves == saves, "Tabs: zero config writes");
            var update = type.GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance)!.CreateDelegate<Action<IFramework>>(plugin);
            var completions = (System.Collections.Concurrent.ConcurrentQueue<Action>)type.GetField("completions", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(plugin)!;
            bool callback = false;
            Set("open", false);
            update(null!);
            completions.Enqueue(() => callback = true);
            update(null!);
            Program.Check(callback, "Idle throttle does not stall asynchronous completions");
            // Replay end -> duplicate end -> official result -> duplicate result using the real lifecycle.
            var match = new MatchSession(now.AddMinutes(-5), Mode.Frontline, "Test Arena", "Example Player", owner,123,376,false);
            Set("current", match); Set("open", false);
            var onEnd = type.GetMethod("OnEnd", BindingFlags.NonPublic | BindingFlags.Instance)!;
            onEnd.Invoke(plugin, [null]); onEnd.Invoke(plugin, [null]);
            Program.Check(match.Ended != null, "Real duty end transition");
            var results = (System.Collections.Concurrent.ConcurrentQueue<(Guid, FinalResult)>)type.GetField("resultQueue", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(plugin)!;
            var official = new FinalResult(Mode.Frontline, 300, 7, 2, 16, MatchOutcome.First);
            results.Enqueue((Guid.NewGuid(), official with { Kills = 99 }));
            results.Enqueue((match.Id, official)); results.Enqueue((match.Id, official));
            update(null!);
            Program.Check(match.Result == official && results.IsEmpty, "Drain queued official result once and ignore stale match id");
            Program.Check(type.GetField("current",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(plugin) == null, "Finalized session cleared");
            Set("preview", false);
            configStore = (ConfigurationStore)type.GetField("configurationStore", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(plugin)!;
            finalStore = historyStore;
            UiStub.Config.X = 411; Call("ChangeConfig");
            type.GetMethod("OnLogout", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(plugin, [0, 0]);
            Program.Check(configStore.Writes == 1 && historyStore.Writes == 2, "Real logout flushes changed settings and completed match");
            type.GetMethod("OnLogout", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(plugin, [0, 0]);
            Program.Check(configStore.Writes == 1 && historyStore.Writes == 2, "Duplicate logout performs zero writes");
            UiStub.Config.X = 412; Call("ChangeConfig");
            var interrupted = new MatchSession(now, Mode.Frontline, "Test Arena", "Example Player", owner,123,376,false);
            Set("current", interrupted);
            // Exercise the canonical tab within a real tab bar; no file scan in Draw.
            ImGui.NewFrame(); ImGui.Begin("Files"); ImGui.BeginTabBar("FilesTabs");
            Call("DrawHistoryFiles"); ImGui.EndTabBar(); ImGui.End(); ImGui.Render();
        }
        Program.Check(configStore!.Writes == 2 && finalStore!.Writes == 4, "Dispose flushes changed config and interrupted match");
        int finalWrites = finalStore!.Writes; long finalBytes = finalStore.WrittenBytes;
        Task.Delay(150).GetAwaiter().GetResult();
        Program.Check(finalStore.Writes == finalWrites && finalStore.WrittenBytes == finalBytes && configStore.Writes == 2, "No writes after Dispose returns");
        Console.WriteLine($"Lifecycle measured: logout config=1/match=2 writes; duplicate logout=0; Dispose config=1/match=2; after shutdown=0. Match logical bytes={finalBytes}.");
        Program.Check(UiStub.Removes == 1, "Command unregisters on unload");
        ImGui.DestroyContext(); foreach (var pin in UiStub.Pins) pin.Free();
    }
}

public unsafe class UiStub : DispatchProxy
{
    public static Configuration Config = new() { Language = "ja" };
    public static string Directory = "";
    public static int Saves, Removes;
    public static string? CommandName;
    public static CommandInfo? Command;
    public static List<ImFontPtr> Fonts = [];
    public static List<GCHandle> Pins = [];
    public ImFontPtr Font;
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        switch (method!.Name)
        {
            case "GetPluginConfig": return Config;
            case "GetPluginConfigDirectory": return Directory;
            case "SavePluginConfig": Saves++; return null;
            case "AddHandler":
                CommandName = (string)args![0]!; Command = (CommandInfo)args[1]!; return true;
            case "RemoveHandler": Removes++; return true;
            case "get_UiBuilder": case "get_FontAtlas": return Create(method.ReturnType, typeof(UiStub));
            case "get_BuildStep": return FontAtlasBuildStep.PreBuild;
            case "NewDelegateFontHandle":
                var tk = Create<IFontAtlasBuildToolkitPreBuild, UiStub>(); ((FontAtlasBuildStepDelegate)args![0]!)(tk);
                var handle = Create<IFontHandle, UiStub>(); ((UiStub)(object)handle).Font = Fonts.Last(); return handle;
            case "AddDalamudAssetFont":
                var safe = (SafeFontConfig)args![1]!;
                var pin = GCHandle.Alloc(safe.GlyphRanges, GCHandleType.Pinned); Pins.Add(pin);
                var native = ImGui.ImFontConfig(); native.FontDataOwnedByAtlas = true; native.OversampleH = 2; native.OversampleV = 1;
                native.RasterizerMultiply = 1; native.GlyphMaxAdvanceX = float.MaxValue; native.FontNo = safe.FontNo;
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher/dalamudAssets/dev/UIRes/NotoSansCJK-Regular.ttc");
                var font = ImGui.GetIO().Fonts.AddFontFromFileTTF(path, safe.SizePx, native, (ushort*)pin.AddrOfPinnedObject()); native.Destroy(); Fonts.Add(font); return font;
            case "Push": ImGui.PushFont(Font); return new Pop();
        }
        return method.ReturnType == typeof(void) ? null : method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
    }
    private sealed class Pop : IDisposable { public void Dispose() => ImGui.PopFont(); }
}
