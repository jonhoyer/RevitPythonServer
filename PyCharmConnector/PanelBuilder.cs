using System.Reflection;
using Autodesk.Revit.UI;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PyCharmConnector.Commands;

namespace PyCharmConnector;

public static class PanelBuilder
{
    private const string APP_NAME = "PyCharm";

    internal static void BuildRibbonPanel(UIControlledApplication application)
    {
        var assembly = typeof(PanelBuilder).Assembly;

        RibbonPanel ribbonPanel = application.CreateRibbonPanel(APP_NAME);

        PushButtonData pbdConnect = new PushButtonData(
            "ConnectButton",
            "Connect",
            assembly.Location,
            typeof(ConnectCommand).FullName);
        pbdConnect.Image = GetEmbeddedPng(assembly, "PyCharmConnector.Commands.Resources.pycharm_16.png");
        pbdConnect.LargeImage = GetEmbeddedPng(assembly, "PyCharmConnector.Commands.Resources.pycharm_32.png");
        pbdConnect.AvailabilityClassName = typeof(CommandAvail).FullName;
        ribbonPanel.AddItem(pbdConnect);

        PushButtonData pbdDisconnect = new PushButtonData(
            "DisconnectButton",
            "Disconnect",
            assembly.Location,
            typeof(DisconnectCommand).FullName);
        pbdDisconnect.Image = GetEmbeddedPng(assembly, "PyCharmConnector.Commands.Resources.pycharm_16.png");
        pbdDisconnect.LargeImage = GetEmbeddedPng(assembly, "PyCharmConnector.Commands.Resources.pycharm_32.png");
        pbdDisconnect.AvailabilityClassName = typeof(CommandAvail).FullName;
        ribbonPanel.AddItem(pbdDisconnect);

        PushButtonData pbdSuspend = new PushButtonData(
            "SuspendButton",
            "Suspend",
            assembly.Location,
            typeof(SuspendCommand).FullName);
        pbdSuspend.Image = GetEmbeddedPng(assembly, "PyCharmConnector.Commands.Resources.pycharm_16.png");
        pbdSuspend.LargeImage = GetEmbeddedPng(assembly, "PyCharmConnector.Commands.Resources.pycharm_32.png");
        pbdSuspend.AvailabilityClassName = typeof(CommandAvail).FullName;
        ribbonPanel.AddItem(pbdSuspend);

        // PushButtonData pbdMakeStubs = new PushButtonData(
        //     "MakeStubsButton",
        //     "Stubs",
        //     assembly.Location,
        //     typeof(CreateStubsCommand).FullName);
        // pbdMakeStubs.Image = GetEmbeddedPng(assembly, "PyCharmConnector.Commands.Resources.stubs_16.png");
        // pbdMakeStubs.LargeImage = GetEmbeddedPng(assembly, "PyCharmConnector.Commands.Resources.stubs_32.png");
        // pbdMakeStubs.AvailabilityClassName = typeof(CommandAvail).FullName;
        // ribbonPanel.AddItem(pbdMakeStubs);
    }

    private static ImageSource GetEmbeddedPng(Assembly app, string imageName)
    {
        var file = app.GetManifestResourceStream(imageName);
        var source = BitmapDecoder.Create(file, BitmapCreateOptions.None, BitmapCacheOption.None);
        return source.Frames[0];
    }
}
