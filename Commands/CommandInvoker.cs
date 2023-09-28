using System;
using Autodesk.Revit.UI;

namespace PyCharmConnector.Commands;

public static class CommandInvoker
{
    public static UIApplication UiApplication;
    
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
        
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern void SetForegroundWindow(IntPtr hWnd);

    private static void PassWindowControl(IntPtr hWnd)
    {
        var currHWnd = GetForegroundWindow();
        SetForegroundWindow(hWnd);
        SetForegroundWindow(currHWnd);
    }
    
    public static void PostCommand(RevitCommandId cmdId)
    {
        try
        {
            UiApplication.PostCommand(cmdId);
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
        }
        PassWindowControl(UiApplication.MainWindowHandle);
    }
}
