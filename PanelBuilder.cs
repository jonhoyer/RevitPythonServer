using Autodesk.Revit.UI;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PyCharmConnector.Commands;
using Python.Runtime;

namespace PyCharmConnector;

public static class PanelBuilder
{
    private const string APP_NAME = "PyCharm";

    internal static void BuildRibbonPanel(UIControlledApplication application)
    {
        var cmdAssembly = typeof(Python).Assembly;

        RibbonPanel ribbonPanel = application.CreateRibbonPanel(APP_NAME);

        PushButtonData pbdConnect = new PushButtonData(
            "ConnectButton",
            "Connect",
            cmdAssembly.Location,
            typeof(ConnectCommand).FullName);
        pbdConnect.Image = GetEmbeddedPng("PyCharmConnector.Resources.pycharm_16.png");
        pbdConnect.LargeImage = GetEmbeddedPng("PyCharmConnector.Resources.pycharm_32.png");
        pbdConnect.AvailabilityClassName = typeof(CommandAvail).FullName;
        ribbonPanel.AddItem(pbdConnect);

        PushButtonData pbdDisconnect = new PushButtonData(
            "DisconnectButton",
            "Disconnect",
            cmdAssembly.Location,
            typeof(DisconnectCommand).FullName);
        pbdDisconnect.Image = GetEmbeddedPng("PyCharmConnector.Resources.pycharm_16.png");
        pbdDisconnect.LargeImage = GetEmbeddedPng("PyCharmConnector.Resources.pycharm_32.png");
        pbdDisconnect.AvailabilityClassName = typeof(CommandAvail).FullName;
        ribbonPanel.AddItem(pbdDisconnect);

        PushButtonData pbdSuspend = new PushButtonData(
            "SuspendButton",
            "Suspend",
            cmdAssembly.Location,
            typeof(SuspendCommand).FullName);
        pbdSuspend.Image = GetEmbeddedPng("PyCharmConnector.Resources.pycharm_16.png");
        pbdSuspend.LargeImage = GetEmbeddedPng("PyCharmConnector.Resources.pycharm_32.png");
        pbdSuspend.AvailabilityClassName = typeof(CommandAvail).FullName;
        ribbonPanel.AddItem(pbdSuspend);
    }

    private static ImageSource GetEmbeddedPng(string imageName)
    {
        var file = typeof(PanelBuilder).Assembly.GetManifestResourceStream(imageName);
        var source = BitmapDecoder.Create(file, BitmapCreateOptions.None, BitmapCacheOption.None);
        return source.Frames[0];
    }
}
