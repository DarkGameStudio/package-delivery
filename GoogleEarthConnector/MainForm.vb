Option Strict On
Option Explicit On

Imports System
Imports System.Diagnostics
Imports System.Drawing
Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Text.RegularExpressions
Imports System.Threading.Tasks
Imports System.Windows.Forms
Imports Microsoft.Web.WebView2.Core
Imports Microsoft.Web.WebView2.WinForms

Namespace GoogleEarthConnector
    Public Class MainForm
        Inherits Form

        Private Const EarthHomeUrl As String = "https://earth.google.com/web/"
        Private Const EarthHost As String = "earth.google.com"
        Private Const ToolbarHeight As Single = 64.0F
        Private Const FooterHeight As Single = 28.0F

        Private Shared ReadOnly Navy900 As Color = Color.FromArgb(6, 19, 31)
        Private Shared ReadOnly Navy850 As Color = Color.FromArgb(11, 31, 50)
        Private Shared ReadOnly Navy800 As Color = Color.FromArgb(9, 28, 45)
        Private Shared ReadOnly Navy700 As Color = Color.FromArgb(18, 49, 76)
        Private Shared ReadOnly Navy600 As Color = Color.FromArgb(27, 68, 102)
        Private Shared ReadOnly Ink As Color = Color.FromArgb(23, 43, 77)
        Private Shared ReadOnly TextPrimary As Color = Color.FromArgb(232, 241, 248)
        Private Shared ReadOnly TextMuted As Color = Color.FromArgb(148, 172, 193)
        Private Shared ReadOnly DisabledText As Color = Color.FromArgb(68, 92, 114)
        Private Shared ReadOnly Accent As Color = Color.FromArgb(26, 115, 232)
        Private Shared ReadOnly AccentHover As Color = Color.FromArgb(22, 100, 205)
        Private Shared ReadOnly AccentPressed As Color = Color.FromArgb(17, 84, 176)
        Private Shared ReadOnly SuccessColor As Color = Color.FromArgb(52, 199, 123)
        Private Shared ReadOnly WarningColor As Color = Color.FromArgb(245, 176, 65)
        Private Shared ReadOnly ErrorColor As Color = Color.FromArgb(239, 98, 98)

        Private Shared ReadOnly CoordinatePattern As New Regex(
            "^\s*([+-]?\d{1,2}(?:\.\d+)?)\s*(?:[,;]\s*|\s+)([+-]?\d{1,3}(?:\.\d+)?)\s*$",
            RegexOptions.Compiled Or RegexOptions.CultureInvariant)

        Private Enum ConnectionState
            Loading
            Connected
            Failed
        End Enum

        Private ReadOnly _toolTip As New ToolTip()
        Private ReadOnly _userDataFolder As String = GetUserDataFolder()

        Private _layout As TableLayoutPanel
        Private _toolbar As TableLayoutPanel
        Private _footer As TableLayoutPanel
        Private _content As Panel
        Private _searchPanel As Panel
        Private _navFlow As FlowLayoutPanel
        Private _brandLabel As Label
        Private _addressBox As TextBox
        Private _backButton As Button
        Private _forwardButton As Button
        Private _refreshButton As Button
        Private _homeButton As Button
        Private _goButton As Button
        Private _openButton As Button
        Private _browser As WebView2
        Private _overlay As Panel
        Private _overlayCard As Panel
        Private _overlayTitle As Label
        Private _overlayDetail As Label
        Private _retryButton As Button
        Private _statusDot As Label
        Private _statusLabel As Label
        Private _siteLabel As Label

        Private _initializing As Boolean
        Private _initialized As Boolean
        Private _browserEventsWired As Boolean
        Private _browserProcessFailed As Boolean
        Private _layingOutAddress As Boolean

        Public Sub New()
            BuildUi()
            WireUiEvents()
        End Sub

        <DllImport("dwmapi.dll")>
        Private Shared Function DwmSetWindowAttribute(hwnd As IntPtr, attribute As Integer, ByRef attributeValue As Integer, attributeSize As Integer) As Integer
        End Function

        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            Try
                Dim enabled As Integer = 1
                Dim size As Integer = Marshal.SizeOf(Of Integer)()
                If DwmSetWindowAttribute(Handle, 20, enabled, size) <> 0 Then
                    DwmSetWindowAttribute(Handle, 19, enabled, size)
                End If
            Catch ex As Exception
                ' Older Windows builds may not support a dark title bar; keep the default frame.
            End Try
        End Sub

#Region "UI construction"

        Private Sub BuildUi()
            AutoScaleDimensions = New SizeF(96.0F, 96.0F)
            AutoScaleMode = AutoScaleMode.Dpi
            Text = "Google Earth Connector"
            StartPosition = FormStartPosition.CenterScreen
            WindowState = FormWindowState.Maximized
            MinimumSize = New Size(960, 640)
            ClientSize = New Size(1440, 900)
            BackColor = Navy900
            ForeColor = TextPrimary
            Font = New Font("Segoe UI", 9.0F, FontStyle.Regular, GraphicsUnit.Point)
            DoubleBuffered = True

            _toolTip.AutoPopDelay = 8000
            _toolTip.InitialDelay = 350
            _toolTip.ReshowDelay = 100
            _toolTip.ShowAlways = True

            _layout = New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .BackColor = Navy900,
                .Margin = Padding.Empty,
                .Padding = Padding.Empty,
                .ColumnCount = 1,
                .RowCount = 3
            }
            _layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
            _layout.RowStyles.Add(New RowStyle(SizeType.Absolute, ToolbarHeight))
            _layout.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))
            _layout.RowStyles.Add(New RowStyle(SizeType.Absolute, FooterHeight))

            _toolbar = BuildToolbar()
            _content = BuildContent()
            _footer = BuildFooter()

            _layout.Controls.Add(_toolbar, 0, 0)
            _layout.Controls.Add(_content, 0, 1)
            _layout.Controls.Add(_footer, 0, 2)
            Controls.Add(_layout)

            UpdateNavigationButtons()
        End Sub

        Private Function BuildToolbar() As TableLayoutPanel
            Dim bar As New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .BackColor = Navy800,
                .Margin = Padding.Empty,
                .Padding = New Padding(16, 0, 16, 0),
                .ColumnCount = 5,
                .RowCount = 1
            }
            bar.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
            bar.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
            bar.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
            bar.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
            bar.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
            bar.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))

            _brandLabel = New Label With {
                .AutoSize = True,
                .Text = "GOOGLE EARTH",
                .Font = New Font("Segoe UI", 11.0F, FontStyle.Bold, GraphicsUnit.Point),
                .ForeColor = TextPrimary,
                .BackColor = Color.Transparent,
                .Margin = New Padding(0, 0, 16, 0),
                .Anchor = AnchorStyles.Left
            }

            _navFlow = New FlowLayoutPanel With {
                .AutoSize = True,
                .AutoSizeMode = AutoSizeMode.GrowAndShrink,
                .WrapContents = False,
                .FlowDirection = FlowDirection.LeftToRight,
                .BackColor = Navy800,
                .Margin = New Padding(0, 0, 6, 0),
                .Anchor = AnchorStyles.Left
            }

            _backButton = CreateNavButton(ChrW(&HE72B), "Back")
            _forwardButton = CreateNavButton(ChrW(&HE72A), "Forward")
            _refreshButton = CreateNavButton(ChrW(&HE72C), "Reload page")
            _homeButton = CreateNavButton(ChrW(&HE80F), "Open the Google Earth home page")
            _navFlow.Controls.Add(_backButton)
            _navFlow.Controls.Add(_forwardButton)
            _navFlow.Controls.Add(_refreshButton)
            _navFlow.Controls.Add(_homeButton)

            _searchPanel = New Panel With {
                .Dock = DockStyle.Fill,
                .BackColor = Color.White,
                .Margin = New Padding(12, 13, 10, 13),
                .Padding = Padding.Empty
            }
            _addressBox = New TextBox With {
                .BorderStyle = BorderStyle.None,
                .AutoSize = True,
                .Font = New Font("Segoe UI", 10.5F, FontStyle.Regular, GraphicsUnit.Point),
                .BackColor = Color.White,
                .ForeColor = Ink,
                .PlaceholderText = "Search a place, enter coordinates (lat, lng) or paste a URL",
                .TabIndex = 0,
                .AccessibleName = "Search Google Earth or enter an address"
            }
            _searchPanel.Controls.Add(_addressBox)

            _goButton = New Button With {
                .Text = "Go",
                .Size = New Size(72, 38),
                .Margin = New Padding(0, 0, 8, 0),
                .Anchor = AnchorStyles.None,
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Accent,
                .ForeColor = Color.White,
                .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold, GraphicsUnit.Point),
                .Cursor = Cursors.Hand,
                .UseVisualStyleBackColor = False,
                .TabIndex = 1
            }
            _goButton.FlatAppearance.BorderSize = 0
            _goButton.FlatAppearance.MouseOverBackColor = AccentHover
            _goButton.FlatAppearance.MouseDownBackColor = AccentPressed
            _toolTip.SetToolTip(_goButton, "Search or open the address")

            _openButton = New Button With {
                .Text = "Open in browser",
                .Size = New Size(148, 38),
                .Margin = Padding.Empty,
                .Anchor = AnchorStyles.None,
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Navy700,
                .ForeColor = TextPrimary,
                .Font = New Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point),
                .Cursor = Cursors.Hand,
                .UseVisualStyleBackColor = False,
                .TabIndex = 2
            }
            _openButton.FlatAppearance.BorderSize = 1
            _openButton.FlatAppearance.BorderColor = Color.FromArgb(42, 82, 118)
            _openButton.FlatAppearance.MouseOverBackColor = Navy600
            _openButton.FlatAppearance.MouseDownBackColor = Navy800
            _toolTip.SetToolTip(_openButton, "Open the current page in your default web browser")

            bar.Controls.Add(_brandLabel, 0, 0)
            bar.Controls.Add(_navFlow, 1, 0)
            bar.Controls.Add(_searchPanel, 2, 0)
            bar.Controls.Add(_goButton, 3, 0)
            bar.Controls.Add(_openButton, 4, 0)
            Return bar
        End Function

        Private Function CreateNavButton(glyph As String, tooltip As String) As Button
            Dim button As New Button With {
                .Text = glyph,
                .Font = New Font("Segoe MDL2 Assets", 11.0F, FontStyle.Regular, GraphicsUnit.Point),
                .Size = New Size(38, 38),
                .Margin = New Padding(2, 0, 2, 0),
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Navy800,
                .ForeColor = TextPrimary,
                .TabStop = False,
                .Cursor = Cursors.Hand,
                .UseVisualStyleBackColor = False
            }
            button.FlatAppearance.BorderSize = 0
            button.FlatAppearance.MouseOverBackColor = Navy600
            button.FlatAppearance.MouseDownBackColor = Navy700
            button.AccessibleName = tooltip
            _toolTip.SetToolTip(button, tooltip)
            Return button
        End Function

        Private Function BuildContent() As Panel
            _content = New Panel With {
                .Dock = DockStyle.Fill,
                .BackColor = Navy900,
                .Margin = Padding.Empty
            }

            _browser = New WebView2 With {
                .Dock = DockStyle.Fill,
                .DefaultBackgroundColor = Navy900
            }

            _overlay = New Panel With {
                .Dock = DockStyle.Fill,
                .BackColor = Navy900
            }
            _overlayCard = New Panel With {
                .Size = New Size(580, 260),
                .BackColor = Navy850
            }

            Dim accentBar As New Panel With {
                .Dock = DockStyle.Top,
                .Height = 4,
                .BackColor = Accent
            }
            _overlayTitle = New Label With {
                .AutoSize = False,
                .Location = New Point(34, 36),
                .Size = New Size(512, 40),
                .Font = New Font("Segoe UI", 17.0F, FontStyle.Bold, GraphicsUnit.Point),
                .ForeColor = TextPrimary,
                .BackColor = Color.Transparent,
                .Text = "Connecting to Google Earth"
            }
            _overlayDetail = New Label With {
                .AutoSize = False,
                .Location = New Point(36, 86),
                .Size = New Size(508, 88),
                .Font = New Font("Segoe UI", 10.0F, FontStyle.Regular, GraphicsUnit.Point),
                .ForeColor = TextMuted,
                .BackColor = Color.Transparent,
                .Text = "Loading the official Google Earth website…"
            }
            _retryButton = New Button With {
                .Text = "Try again",
                .Location = New Point(34, 192),
                .Size = New Size(132, 40),
                .FlatStyle = FlatStyle.Flat,
                .BackColor = Accent,
                .ForeColor = Color.White,
                .Font = New Font("Segoe UI", 10.0F, FontStyle.Bold, GraphicsUnit.Point),
                .Cursor = Cursors.Hand,
                .UseVisualStyleBackColor = False,
                .Visible = False,
                .TabIndex = 0
            }
            _retryButton.FlatAppearance.BorderSize = 0
            _retryButton.FlatAppearance.MouseOverBackColor = AccentHover
            _retryButton.FlatAppearance.MouseDownBackColor = AccentPressed

            _overlayCard.Controls.Add(accentBar)
            _overlayCard.Controls.Add(_overlayTitle)
            _overlayCard.Controls.Add(_overlayDetail)
            _overlayCard.Controls.Add(_retryButton)
            _overlay.Controls.Add(_overlayCard)

            _content.Controls.Add(_browser)
            _content.Controls.Add(_overlay)
            _overlay.BringToFront()
            Return _content
        End Function

        Private Function BuildFooter() As TableLayoutPanel
            Dim footer As New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .BackColor = Navy800,
                .Margin = Padding.Empty,
                .Padding = New Padding(14, 0, 14, 0),
                .ColumnCount = 2,
                .RowCount = 1
            }
            footer.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0F))
            footer.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
            footer.RowStyles.Add(New RowStyle(SizeType.Percent, 100.0F))

            Dim left As New FlowLayoutPanel With {
                .AutoSize = True,
                .AutoSizeMode = AutoSizeMode.GrowAndShrink,
                .WrapContents = False,
                .FlowDirection = FlowDirection.LeftToRight,
                .BackColor = Navy800,
                .Margin = Padding.Empty,
                .Anchor = AnchorStyles.Left
            }

            _statusDot = New Label With {
                .Text = "●",
                .AutoSize = True,
                .ForeColor = WarningColor,
                .BackColor = Color.Transparent,
                .Font = New Font("Segoe UI", 8.0F, FontStyle.Regular, GraphicsUnit.Point),
                .Margin = New Padding(0, 1, 6, 0)
            }
            _statusLabel = New Label With {
                .Text = "Starting…",
                .AutoSize = True,
                .ForeColor = TextMuted,
                .BackColor = Color.Transparent,
                .Font = New Font("Segoe UI", 9.0F, FontStyle.Regular, GraphicsUnit.Point),
                .Margin = Padding.Empty
            }
            left.Controls.Add(_statusDot)
            left.Controls.Add(_statusLabel)

            _siteLabel = New Label With {
                .Text = "Official website  ·  earth.google.com/web",
                .AutoSize = True,
                .ForeColor = TextMuted,
                .BackColor = Color.Transparent,
                .Font = New Font("Segoe UI", 9.0F, FontStyle.Regular, GraphicsUnit.Point),
                .Margin = Padding.Empty,
                .Anchor = AnchorStyles.Right
            }

            footer.Controls.Add(left, 0, 0)
            footer.Controls.Add(_siteLabel, 1, 0)
            Return footer
        End Function

#End Region

#Region "UI events"

        Private Sub WireUiEvents()
            AddHandler Shown, AddressOf MainForm_Shown
            AddHandler _content.Resize, AddressOf Content_Resize
            AddHandler _searchPanel.Layout, AddressOf SearchPanel_Layout
            AddHandler _addressBox.SizeChanged, AddressOf AddressBox_SizeChanged
            AddHandler _backButton.Click, AddressOf BackButton_Click
            AddHandler _forwardButton.Click, AddressOf ForwardButton_Click
            AddHandler _refreshButton.Click, AddressOf RefreshButton_Click
            AddHandler _homeButton.Click, AddressOf HomeButton_Click
            AddHandler _goButton.Click, AddressOf GoButton_Click
            AddHandler _openButton.Click, AddressOf OpenButton_Click
            AddHandler _retryButton.Click, AddressOf RetryButton_Click
            AddHandler _addressBox.KeyDown, AddressOf AddressBox_KeyDown
        End Sub

        Private Async Sub MainForm_Shown(sender As Object, e As EventArgs)
            CenterOverlay()
            LayoutAddressBox()
            UpdateNavigationButtons()
            Await InitializeEarthAsync()
        End Sub

        Private Sub Content_Resize(sender As Object, e As EventArgs)
            CenterOverlay()
        End Sub

        Private Sub SearchPanel_Layout(sender As Object, e As LayoutEventArgs)
            LayoutAddressBox()
        End Sub

        Private Sub AddressBox_SizeChanged(sender As Object, e As EventArgs)
            LayoutAddressBox()
        End Sub

        Private Sub LayoutAddressBox()
            If _layingOutAddress OrElse _searchPanel Is Nothing OrElse _addressBox Is Nothing Then Return
            _layingOutAddress = True
            Try
                Dim width As Integer = Math.Max(80, _searchPanel.ClientSize.Width - 24)
                Dim height As Integer = _addressBox.PreferredHeight
                Dim top As Integer = Math.Max(3, (_searchPanel.ClientSize.Height - height) \ 2)
                _addressBox.SetBounds(12, top, width, height)
            Finally
                _layingOutAddress = False
            End Try
        End Sub

        Private Sub CenterOverlay()
            If _overlayCard Is Nothing OrElse _content Is Nothing Then Return
            Dim x As Integer = Math.Max(16, (_content.ClientSize.Width - _overlayCard.Width) \ 2)
            Dim y As Integer = Math.Max(16, (_content.ClientSize.Height - _overlayCard.Height) \ 2)
            _overlayCard.Location = New Point(x, y)
        End Sub

        Private Sub AddressBox_KeyDown(sender As Object, e As KeyEventArgs)
            If e.KeyCode = Keys.Enter Then
                e.SuppressKeyPress = True
                e.Handled = True
                NavigateFromInput()
            ElseIf e.KeyCode = Keys.Escape Then
                e.SuppressKeyPress = True
                e.Handled = True
                Dim url As String = CurrentUrl()
                If IsHttpUri(url) Then _addressBox.Text = url
                _browser.Focus()
            End If
        End Sub

        Private Sub GoButton_Click(sender As Object, e As EventArgs)
            NavigateFromInput()
        End Sub

        Private Sub OpenButton_Click(sender As Object, e As EventArgs)
            Dim url As String = CurrentUrl()
            If Not IsHttpUri(url) Then url = EarthHomeUrl
            OpenExternal(url)
        End Sub

        Private Sub BackButton_Click(sender As Object, e As EventArgs)
            If _browser IsNot Nothing AndAlso _browser.CoreWebView2 IsNot Nothing AndAlso _browser.CoreWebView2.CanGoBack Then
                _browser.CoreWebView2.GoBack()
            End If
        End Sub

        Private Sub ForwardButton_Click(sender As Object, e As EventArgs)
            If _browser IsNot Nothing AndAlso _browser.CoreWebView2 IsNot Nothing AndAlso _browser.CoreWebView2.CanGoForward Then
                _browser.CoreWebView2.GoForward()
            End If
        End Sub

        Private Sub RefreshButton_Click(sender As Object, e As EventArgs)
            If _initialized AndAlso _browser.CoreWebView2 IsNot Nothing Then
                _browser.Reload()
            End If
        End Sub

        Private Sub HomeButton_Click(sender As Object, e As EventArgs)
            If _initialized AndAlso _browser.CoreWebView2 IsNot Nothing Then
                NavigateToEarthHome(showOverlay:=False)
            End If
        End Sub

        Private Async Sub RetryButton_Click(sender As Object, e As EventArgs)
            If _browserProcessFailed Then
                RestartApplication()
                Return
            End If

            If Not _initialized OrElse _browser.CoreWebView2 Is Nothing Then
                Await InitializeEarthAsync()
            Else
                NavigateToEarthHome(showOverlay:=True)
            End If
        End Sub

#End Region

#Region "WebView2 initialization and events"

        Private Async Function InitializeEarthAsync() As Task
            If _initializing Then Return
            _initializing = True
            Try
                ShowConnectingOverlay(
                    "Starting Microsoft Edge WebView2",
                    "Preparing the embedded browser runtime and a private profile for this app…")
                SetStatus("Starting embedded browser…", ConnectionState.Loading)

                Dim options As New CoreWebView2EnvironmentOptions()
                Directory.CreateDirectory(_userDataFolder)
                Dim environment As CoreWebView2Environment =
                    Await CoreWebView2Environment.CreateAsync(Nothing, _userDataFolder, options)
                Await _browser.EnsureCoreWebView2Async(environment)

                If Not _browserEventsWired Then
                    WireBrowserEvents()
                    _browserEventsWired = True
                End If

                _initialized = True
                _browserProcessFailed = False
                ConfigureBrowser()
                NavigateToEarthHome(showOverlay:=True)
            Catch ex As Exception
                _initialized = False
                ShowErrorOverlay(
                    "The embedded browser could not start",
                    "Microsoft Edge WebView2 could not be initialized." & Environment.NewLine &
                    ex.Message & Environment.NewLine & Environment.NewLine &
                    "Install the Microsoft Edge WebView2 Runtime, then choose Try again.")
                SetStatus("Embedded browser failed to start", ConnectionState.Failed)
            Finally
                _initializing = False
            End Try
        End Function

        Private Sub ConfigureBrowser()
            Dim settings As CoreWebView2Settings = _browser.CoreWebView2.Settings
            settings.IsStatusBarEnabled = False
            settings.AreDevToolsEnabled = False
            settings.IsZoomControlEnabled = True
            settings.AreDefaultContextMenusEnabled = True
        End Sub

        Private Sub WireBrowserEvents()
            Dim core As CoreWebView2 = _browser.CoreWebView2
            AddHandler core.NavigationStarting, AddressOf Browser_NavigationStarting
            AddHandler core.NavigationCompleted, AddressOf Browser_NavigationCompleted
            AddHandler core.SourceChanged, AddressOf Browser_SourceChanged
            AddHandler core.HistoryChanged, AddressOf Browser_HistoryChanged
            AddHandler core.NewWindowRequested, AddressOf Browser_NewWindowRequested
            AddHandler core.ContainsFullScreenElementChanged, AddressOf Browser_FullScreenChanged
            AddHandler core.ProcessFailed, AddressOf Browser_ProcessFailed
        End Sub

        Private Sub NavigateToEarthHome(showOverlay As Boolean)
            If _browser Is Nothing OrElse _browser.CoreWebView2 Is Nothing Then Return
            If showOverlay Then
                ShowConnectingOverlay(
                    "Connecting to Google Earth",
                    "Loading the official website at earth.google.com/web…")
            End If
            SetStatus("Connecting to earth.google.com…", ConnectionState.Loading)
            _browser.CoreWebView2.Navigate(EarthHomeUrl)
        End Sub

        Private Sub Browser_NavigationStarting(sender As Object, e As CoreWebView2NavigationStartingEventArgs)
            If Not IsAllowedEmbeddedUri(e.Uri) Then
                e.Cancel = True
                If IsHttpUri(e.Uri) Then OpenExternal(e.Uri)
                Return
            End If

            Dim host As String = HostOf(e.Uri)
            Dim label As String = If(host.Length > 0, host, "page")
            SetStatus("Loading " & label & "…", ConnectionState.Loading)
            If _retryButton.Visible Then
                ShowConnectingOverlay("Connecting…", "Loading " & label & "…")
            End If
        End Sub

        Private Sub Browser_NavigationCompleted(sender As Object, e As CoreWebView2NavigationCompletedEventArgs)
            If Not e.IsSuccess Then
                If e.WebErrorStatus = CoreWebView2WebErrorStatus.OperationCanceled Then Return

                _browserProcessFailed = False
                Dim failedHost As String = HostOf(CurrentUrl())
                Dim title As String = If(failedHost.Length = 0 OrElse IsEarthHost(failedHost),
                                         "Unable to load Google Earth",
                                         "Unable to load " & failedHost)
                ShowErrorOverlay(
                    title,
                    DescribeWebError(e.WebErrorStatus) & Environment.NewLine & Environment.NewLine &
                    "Check your network connection, then choose Try again.")
                SetStatus("Google Earth could not be loaded", ConnectionState.Failed)
                UpdateNavigationButtons()
                Return
            End If

            _overlay.Visible = False
            Dim host As String = HostOf(CurrentUrl())
            If IsEarthHost(host) Then
                SetStatus("Connected — Google Earth official website", ConnectionState.Connected)
            ElseIf host.Length > 0 Then
                SetStatus("Loaded — " & host, ConnectionState.Connected)
            Else
                SetStatus("Page loaded", ConnectionState.Connected)
            End If
            UpdateNavigationButtons()
        End Sub

        Private Sub Browser_SourceChanged(sender As Object, e As Object)
            Dim url As String = CurrentUrl()
            If url.Length = 0 OrElse url.StartsWith("about:", StringComparison.OrdinalIgnoreCase) Then Return
            _addressBox.Text = url
        End Sub

        Private Sub Browser_HistoryChanged(sender As Object, e As Object)
            UpdateNavigationButtons()
        End Sub

        Private Sub Browser_NewWindowRequested(sender As Object, e As CoreWebView2NewWindowRequestedEventArgs)
            e.Handled = True
            If IsHttpUri(e.Uri) Then OpenExternal(e.Uri)
        End Sub

        Private Sub Browser_FullScreenChanged(sender As Object, e As Object)
            If _browser Is Nothing OrElse _browser.CoreWebView2 Is Nothing Then Return
            Dim isFullScreen As Boolean = _browser.CoreWebView2.ContainsFullScreenElement
            Dim showChrome As Boolean = Not isFullScreen
            If _toolbar.Visible = showChrome AndAlso _footer.Visible = showChrome Then Return

            _toolbar.Visible = showChrome
            _footer.Visible = showChrome
            _layout.RowStyles(0).Height = If(showChrome, ToolbarHeight, 0.0F)
            _layout.RowStyles(2).Height = If(showChrome, FooterHeight, 0.0F)
            _layout.PerformLayout()
        End Sub

        Private Sub Browser_ProcessFailed(sender As Object, e As CoreWebView2ProcessFailedEventArgs)
            If e.ProcessFailedKind = CoreWebView2ProcessFailedKind.BrowserProcessExited Then
                _browserProcessFailed = True
                ShowErrorOverlay(
                    "The embedded browser stopped",
                    "The Microsoft Edge WebView2 browser process closed unexpectedly." & Environment.NewLine &
                    Environment.NewLine &
                    "Choose Restart app to launch a fresh connection to Google Earth.")
                _retryButton.Text = "Restart app"
                _retryButton.Width = 152
                SetStatus("Embedded browser process stopped", ConnectionState.Failed)
            ElseIf e.ProcessFailedKind = CoreWebView2ProcessFailedKind.RenderProcessExited Then
                _browserProcessFailed = False
                ShowErrorOverlay(
                    "The Google Earth page stopped responding",
                    "The page rendering process ended unexpectedly." & Environment.NewLine &
                    Environment.NewLine &
                    "Choose Try again to reload Google Earth.")
                SetStatus("Page rendering process stopped", ConnectionState.Failed)
            End If
        End Sub

#End Region

#Region "Navigation helpers"

        Private Sub NavigateFromInput()
            If Not _initialized OrElse _browser Is Nothing OrElse _browser.CoreWebView2 Is Nothing Then
                SetStatus("Embedded browser is still starting…", ConnectionState.Loading)
                Return
            End If

            Dim target As String = BuildTargetUrl(_addressBox.Text)
            _browser.Focus()
            _browser.CoreWebView2.Navigate(target)
        End Sub

        Private Sub UpdateNavigationButtons()
            Dim core As CoreWebView2 = Nothing
            If _browser IsNot Nothing Then core = _browser.CoreWebView2

            Dim canGoBack As Boolean = core IsNot Nothing AndAlso core.CanGoBack
            Dim canGoForward As Boolean = core IsNot Nothing AndAlso core.CanGoForward

            _backButton.Enabled = canGoBack
            _forwardButton.Enabled = canGoForward
            _backButton.ForeColor = If(canGoBack, TextPrimary, DisabledText)
            _forwardButton.ForeColor = If(canGoForward, TextPrimary, DisabledText)
        End Sub

        Private Sub ShowConnectingOverlay(title As String, detail As String)
            _overlayTitle.Text = title
            _overlayDetail.Text = detail
            _retryButton.Text = "Try again"
            _retryButton.Width = 132
            _retryButton.Visible = False
            _overlay.Visible = True
            _overlay.BringToFront()
            CenterOverlay()
        End Sub

        Private Sub ShowErrorOverlay(title As String, detail As String)
            _overlayTitle.Text = title
            _overlayDetail.Text = detail
            _retryButton.Text = "Try again"
            _retryButton.Width = 132
            _retryButton.Visible = True
            _overlay.Visible = True
            _overlay.BringToFront()
            CenterOverlay()
        End Sub

        Private Sub SetStatus(text As String, state As ConnectionState)
            _statusLabel.Text = text
            Select Case state
                Case ConnectionState.Loading
                    _statusDot.ForeColor = WarningColor
                Case ConnectionState.Connected
                    _statusDot.ForeColor = SuccessColor
                Case ConnectionState.Failed
                    _statusDot.ForeColor = ErrorColor
            End Select
        End Sub

        Private Function CurrentUrl() As String
            If _browser Is Nothing OrElse _browser.CoreWebView2 Is Nothing Then Return String.Empty
            Dim source As String = _browser.CoreWebView2.Source
            If String.IsNullOrWhiteSpace(source) Then Return String.Empty
            Return source
        End Function

        Private Sub OpenExternal(url As String)
            If Not IsHttpUri(url) Then Return
            Try
                Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
            Catch ex As Exception
                MessageBox.Show(
                    Me,
                    "The default web browser could not be opened." & Environment.NewLine & ex.Message,
                    "Google Earth Connector",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning)
            End Try
        End Sub

        Private Sub RestartApplication()
            Dim exePath As String = Environment.ProcessPath
            If Not String.IsNullOrEmpty(exePath) AndAlso File.Exists(exePath) Then
                Try
                    Process.Start(New ProcessStartInfo(exePath) With {.UseShellExecute = True})
                    Close()
                    Return
                Catch ex As Exception
                    MessageBox.Show(
                        Me,
                        "The app could not be restarted automatically." & Environment.NewLine & ex.Message,
                        "Google Earth Connector",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning)
                    Return
                End Try
            End If
            Application.Restart()
        End Sub

        Friend Shared Function BuildTargetUrl(input As String) As String
            Dim trimmed As String = If(input, String.Empty).Trim()
            If trimmed.Length = 0 Then Return EarthHomeUrl

            Dim absoluteUri As Uri = Nothing
            If (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) OrElse
                trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) AndAlso
               Uri.TryCreate(trimmed, UriKind.Absolute, absoluteUri) AndAlso
               (absoluteUri.Scheme = Uri.UriSchemeHttp OrElse absoluteUri.Scheme = Uri.UriSchemeHttps) Then
                Return absoluteUri.AbsoluteUri
            End If

            Dim latitude As Double
            Dim longitude As Double
            If TryParseCoordinates(trimmed, latitude, longitude) Then
                Return String.Format(
                    CultureInfo.InvariantCulture,
                    "https://earth.google.com/web/@{0:0.######},{1:0.######},0a,5000d,35y,0h,0t,0r",
                    latitude,
                    longitude)
            End If

            Return "https://earth.google.com/web/search/" & Uri.EscapeDataString(trimmed).Replace("%20", "+")
        End Function

        Friend Shared Function TryParseCoordinates(input As String, ByRef latitude As Double, ByRef longitude As Double) As Boolean
            latitude = 0.0
            longitude = 0.0
            If String.IsNullOrWhiteSpace(input) Then Return False

            Dim match As Match = CoordinatePattern.Match(input.Trim())
            If Not match.Success Then Return False

            Dim latValue As Double
            Dim lngValue As Double
            If Not Double.TryParse(match.Groups(1).Value, NumberStyles.Float, CultureInfo.InvariantCulture, latValue) Then Return False
            If Not Double.TryParse(match.Groups(2).Value, NumberStyles.Float, CultureInfo.InvariantCulture, lngValue) Then Return False
            If latValue < -90.0 OrElse latValue > 90.0 OrElse lngValue < -180.0 OrElse lngValue > 180.0 Then Return False

            latitude = latValue
            longitude = lngValue
            Return True
        End Function

        Private Shared Function GetUserDataFolder() As String
            Dim baseDir As String = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            If String.IsNullOrWhiteSpace(baseDir) Then
                baseDir = Path.Combine(Path.GetTempPath(), "GoogleEarthConnector")
            End If
            Return Path.Combine(baseDir, "GoogleEarthConnector", "WebView2")
        End Function

        Private Shared Function IsAllowedEmbeddedUri(uriString As String) As Boolean
            Dim uri As Uri = Nothing
            If Not Uri.TryCreate(uriString, UriKind.Absolute, uri) Then Return False
            Select Case uri.Scheme.ToLowerInvariant()
                Case "http", "https", "about", "blob", "data"
                    Return True
                Case Else
                    Return False
            End Select
        End Function

        Private Shared Function IsHttpUri(uriString As String) As Boolean
            Dim uri As Uri = Nothing
            Return Uri.TryCreate(uriString, UriKind.Absolute, uri) AndAlso
                   (uri.Scheme = Uri.UriSchemeHttp OrElse uri.Scheme = Uri.UriSchemeHttps)
        End Function

        Private Shared Function HostOf(url As String) As String
            Dim uri As Uri = Nothing
            If Uri.TryCreate(url, UriKind.Absolute, uri) Then Return uri.Host
            Return String.Empty
        End Function

        Private Shared Function IsEarthHost(host As String) As Boolean
            If String.IsNullOrEmpty(host) Then Return False
            Return host.Equals(EarthHost, StringComparison.OrdinalIgnoreCase) OrElse
                   host.EndsWith("." & EarthHost, StringComparison.OrdinalIgnoreCase)
        End Function

        Private Shared Function DescribeWebError(status As CoreWebView2WebErrorStatus) As String
            Select Case status.ToString()
                Case "HostNameNotResolved"
                    Return "The address could not be resolved. Check your internet connection or DNS settings."
                Case "CannotConnect", "ServerUnreachable", "Disconnected"
                    Return "No connection could be made to earth.google.com. Check your network, VPN, proxy, or firewall."
                Case "Timeout"
                    Return "The connection to earth.google.com timed out."
                Case "ConnectionAborted", "ConnectionReset"
                    Return "The connection was interrupted while loading the page."
                Case Else
                    Return "Browser error: " & status.ToString() & "."
            End Select
        End Function

#End Region
    End Class
End Namespace
