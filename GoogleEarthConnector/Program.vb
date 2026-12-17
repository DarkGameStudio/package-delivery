Option Strict On
Option Explicit On

Imports System
Imports System.Windows.Forms

Namespace GoogleEarthConnector
    Friend Module Program
        <STAThread>
        Friend Sub Main()
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2)
            Application.EnableVisualStyles()
            Application.SetCompatibleTextRenderingDefault(False)
            AddHandler Application.ThreadException, AddressOf OnThreadException
            Application.Run(New MainForm())
        End Sub

        Private Sub OnThreadException(sender As Object, e As System.Threading.ThreadExceptionEventArgs)
            MessageBox.Show(
                "An unexpected error occurred:" & Environment.NewLine & e.Exception.Message,
                "Google Earth Connector",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error)
        End Sub
    End Module
End Namespace
