using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

using WinContextMenuEditor.Application.Looks;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.Infrastructure.Windows.Com;
using WinContextMenuEditor.Infrastructure.Windows.Looks;
using WinContextMenuEditor.MenuCaller;

// MenuCaller <library> <key under HKCU> [--class <class>] [--classic] [--tree] [--on-desktop] [--empty] [--file-manager] [--start <title>] [--message] [--times <count>]
//     file|folder|space|archive|desktop <path> ...
// Tells the lines of the menu: "title | icon", those of the submenu after a tab. Nothing when there is no line.
// --file-manager: asks as Files 4.4 does. Its site refuses to tell the window, only the submenu ever gets one, and the state is asked for again before a line is chosen.
// --on-desktop: what is clicked lies on the desktop. --empty: for an empty space there is an array with nothing in it. "archive" is the space in an archive that is
// open. --message: waits for what Windows says when the line is chosen, on a desktop that nobody sees, and tells the title of the window it belongs to.
// MenuCaller --classic [<key for the classes under HKCU>] <path>
// MenuCaller --open-with <key for the classes under HKCU> <extension>
// MenuCaller --extension <library> <class> <key for HKCU itself> [--into <folder>] <path> ...
// MenuCaller --command <library> <key under HKCU> <place> <path>: what the app finds out about a command of this library.
// MenuCaller --new <key for the classes under HKCU> <key for HKCU itself> <folder> [<title of the line to choose>]
// MenuCaller extension|command|verb ... does what the program of the app for looks does with the same words.
// MenuCaller --noise is such a program too, but the code it runs writes where the answer goes.
if (LookRequest.TryRead(args, out _))
    return LookProgram.Run(args);
if (args is ["--noise"])
    return LookProgram.Run(Noise.Make);

Console.OutputEncoding = Encoding.UTF8;
switch (args)
{
    case ["--classic", var classes, var path]:
        RunInApartment(() => MenusOfWindows.WriteClassic(classes, path));
        return 0;
    case ["--classic", var path]:
        RunInApartment(() => MenusOfWindows.WriteOfThisComputer(path));
        return 0;
    case ["--command", var library, var user, var place, var path]:
        RunInApartment(() => WriteCommand(library, user, new MenuPlace(place), path));
        return 0;
    case ["--open-with", var classes, var extension]:
        RunInApartment(() => MenusOfWindows.WriteOpenWith(classes, extension));
        return 0;
    case ["--extension", var library, var classId, var user, "--into", var target, .. var paths]:
        RunInApartment(() => MenusOfWindows.WriteExtension(library, new Guid(classId), user, target, paths));
        return 0;
    case ["--extension", var library, var classId, var user, .. var paths]:
        RunInApartment(() => MenusOfWindows.WriteExtension(library, new Guid(classId), user, target: null, paths));
        return 0;
    case ["--new", var classes, var user, var folder, .. var chosen]:
        RunInApartment(() => MenusOfWindows.WriteNew(classes, user, folder, chosen.FirstOrDefault()));
        return 0;
}

var options = args.Skip(2).ToList();
var isClassic = options.Remove("--classic");
var isTree = options.Remove("--tree");
var isOnDesktop = options.Remove("--on-desktop");
var isEmpty = options.Remove("--empty");
var isFileManager = options.Remove("--file-manager");
var hasMessage = options.Remove("--message");
var classOfMenu = Option("--class") is { } id ? new Guid(id) : OwnPackage.Class;
var start = Option("--start");
var times = int.Parse(Option("--times") ?? "0", System.Globalization.CultureInfo.InvariantCulture);
var clicked = options.Chunk(2).Select(pair => (Kind: pair[0], Path: pair[1])).ToList();

using (var key = Registry.CurrentUser.OpenSubKey(args[1]) ?? throw new InvalidOperationException($"No key {args[1]}."))
    Marshal.ThrowExceptionForHR(RegOverridePredefKey(unchecked((int)0x80000001), key.Handle));

if (hasMessage)
    MessageOfWindows.Run(Run);
else
    RunInApartment(Run);
return 0;

static void WriteCommand(string library, string user, MenuPlace place, string path)
{
    using var key = Registry.CurrentUser.OpenSubKey(user) ?? throw new InvalidOperationException($"No key {user}.");
    Marshal.ThrowExceptionForHR(RegOverridePredefKey(unchecked((int)0x80000001), key.Handle));
    var clicked = ClickedItem.Find(place, path, isClassic: false) ?? throw new FileNotFoundException(message: null, path);
    Marshal.ThrowExceptionForHR(FactoryOf(library, OwnPackage.Class).CreateInstance(0, ComCalls.Unknown, out var command));
    AskedCommand.Ask(command, clicked, verb: "", Stopwatch.StartNew(), (_, lines) => Console.WriteLine(new LookAnswer(1, 1, Error: null, lines).ToText()));
}

static void RunInApartment(Action run)
{
    var thread = new Thread(() => run());
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
}

string? Option(string name)
{
    if (options.IndexOf(name) is not (>= 0 and var at))
        return null;

    var value = options[at + 1];
    options.RemoveRange(at, 2);
    return value;
}

void Run()
{
    var isSpace = clicked[0].Kind is "space" or "archive" or "desktop";
    var items = !isSpace ? ShellItems.ArrayOf(clicked) : isEmpty ? ShellItems.EmptyArray() : 0;
    var folder = isSpace ? clicked[0].Path : Path.GetDirectoryName(clicked[0].Path);
    var site = SiteOf(isTree ? TreeWindow.Open() : isClassic ? MenuSite.AnyWindow : null);
    Marshal.ThrowExceptionForHR(ComCalls.Give(site, new Guid("00000000-0000-0000-C000-000000000046"), out var sitePointer));

    var clock = Stopwatch.StartNew();
    var factory = FactoryOf(args[0], classOfMenu);
    var menu = Open(factory, items, sitePointer, isClassic, keepsSite: isFileManager);
    if (times > 0)
    {
        Console.WriteLine($"first {clock.Elapsed.TotalMilliseconds:0.000}");
        for (var index = 0; index < times; index++)
        {
            clock.Restart();
            _ = Open(factory, items, sitePointer, isClassic, keepsSite: false);
            Console.WriteLine($"later {clock.Elapsed.TotalMilliseconds:0.000}");
        }

        return;
    }

    foreach (var line in menu)
        Console.WriteLine($"{(line.IsEntry ? "\t" : "")}{line.Title} | {line.Icon}");

    if (start is not null)
    {
        // For the empty space Explorer now gives the folder, and a site that knows its window in either menu.
        var chosen = menu.Find(line => line.Title == start) ?? throw new InvalidOperationException($"No line {start}.");
        if (isFileManager)
        {
            ComCalls.Ask<IExplorerCommand, object>(chosen.Command, line =>
            {
                Checked(line.GetState(items, 1, out _));
                return Checked(line.Invoke(items, 0));
            });
            return;
        }

        var folderItems = isSpace && !isEmpty ? ShellItems.ArrayOf([(clicked[0].Kind, clicked[0].Path)]) : items;
        Marshal.ThrowExceptionForHR(ComCalls.Give(SiteOf(hasMessage ? MessageOfWindows.Owner : MenuSite.AnyWindow), new Guid("00000000-0000-0000-C000-000000000046"), out var newSite));
        ComCalls.Ask<IObjectWithSite, object>(chosen.Command, line => Checked(line.SetSite(newSite)));
        ComCalls.Ask<IExplorerCommand, object>(chosen.Command, line => Checked(line.Invoke(folderItems, 0)));
        ComCalls.Ask<IObjectWithSite, object>(chosen.Command, line => Checked(line.SetSite(0)));
    }

    MenuSite SiteOf(nint? window) => new(folder is null ? null : () => ShellItems.Of(isSpace ? clicked[0].Kind : "folder", folder), isDesktop: isOnDesktop || clicked[0].Kind is "desktop", window) { RefusesWindow = isFileManager };
}

// In the order Explorer was seen to ask: for the whole of the submenu at once, before it is opened.
static unsafe List<Line> Open(IClassFactory factory, nint items, nint site, bool isClassic, bool keepsSite)
{
    List<Line> lines = [];
    Marshal.ThrowExceptionForHR(factory.CreateInstance(0, typeof(IExplorerCommand).GUID, out var root));
    ComCalls.Ask<IObjectWithSite, object>(root, menu => Checked(menu.SetSite(site)));
    var entries = ComCalls.Ask<IExplorerCommand, nint>(root, command =>
    {
        // The classic menu asks for the state last.
        if (isClassic)
        {
            Checked(command.GetFlags(out _));
            Checked(command.GetTitle(items, out var title));
            _ = ComCalls.TakeText(title);
        }

        if (LineOf(root, command, items, isEntry: false) is not { } line)
            return 0;

        lines.Add(line);
        Checked(command.GetFlags(out var flags));
        return flags == 1 && command.EnumSubCommands(out var found) == ComCalls.Ok ? found : 0;
    });
    ComCalls.Take<IEnumExplorerCommand, object>(entries, list =>
    {
        nint command;
        while (list.Next(1, &command, null) == ComCalls.Ok)
        {
            var pointer = command;
            if (ComCalls.Ask<IExplorerCommand, Line>(pointer, entry => LineOf(pointer, entry, items, isEntry: true)) is { } line)
                lines.Add(line);
        }

        return null;
    });
    if (!keepsSite)
        ComCalls.Ask<IObjectWithSite, object>(root, menu => Checked(menu.SetSite(0)));
    return lines;
}

static Line? LineOf(nint pointer, IExplorerCommand command, nint items, bool isEntry)
{
    Checked(command.GetState(items, 1, out var state));
    if (state != 0)
        return null;

    Checked(command.GetTitle(items, out var title));
    var icon = command.GetIcon(items, out var path) == ComCalls.Ok ? ComCalls.TakeText(path) : "";
    return new Line(pointer, isEntry, ComCalls.TakeText(title)!, icon!);
}

static object? Checked(int result)
{
    Marshal.ThrowExceptionForHR(result);
    return null;
}

static unsafe IClassFactory FactoryOf(string library, Guid classId)
{
    var get = (delegate* unmanaged<Guid*, Guid*, nint*, int>)NativeLibrary.GetExport(NativeLibrary.Load(library), "DllGetClassObject");
    var interfaceId = typeof(IClassFactory).GUID;
    nint factory;
    Marshal.ThrowExceptionForHR(get(&classId, &interfaceId, &factory));
    return (IClassFactory)new System.Runtime.InteropServices.Marshalling.StrategyBasedComWrappers().GetOrCreateObjectForComInstance(factory, CreateObjectFlags.None);
}

[DllImport("advapi32.dll")]
[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
static extern int RegOverridePredefKey(nint key, SafeRegistryHandle other);
