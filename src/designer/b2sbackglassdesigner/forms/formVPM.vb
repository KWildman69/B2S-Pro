Imports System
Imports Microsoft.Win32
Imports System.Text
Imports System.Threading.Tasks

Public Class formVPM

    Private b2sserver As Object
    Private b2sPreviewProcess As Process
    Private b2sPreviewStartedAt As DateTime = DateTime.MaxValue
    Private b2sPreviewExistingProcessIds As New Generic.HashSet(Of Integer)()

    Private shutdownTask As Task
    Private closingPreview As Boolean
    Private closeAfterShutdown As Boolean

    ' B2S Pro: the original (non-ROM) preview runs the server in the project folder, so the
    ' <table name>.res next to the table in the VP tables folder (used by the server in VPX)
    ' is not seen there. For the preview run, a copy is placed next to the preview file, where
    ' the server looks first, with a marker file proving it is the designer's copy. It is
    ' removed when the preview stops. Without a .res in the tables folder nothing changes.
    Private Const PreviewResFileEnding As String = ".res"
    Private Const PreviewResMarkerSuffix As String = ".b2spro-preview-copy"
    Private previewResCopyPath As String = String.Empty

    ' B2S Pro: ROMs that the installed VPinMAME does not know (for example the ones run by the
    ' VPMU plugin) cannot run in the VPinMAME starter. For those the preview opens the matching
    ' table in the VPX program chosen for the ID Tester. All other ROMs use the starter as before.
    ' Only the backglass is wanted here, so the table window is kept small and off the screen,
    ' and the score view and topper windows are switched off (or moved away if a table turns them on).
    ' It must stay open: VPX does not show the backglass window when the table window is hidden.
    Private Const VPXTableWindowTitle As String = "Visual Pinball Player"
    Private Const VPXTableWindowTitleEnding As String = " - Visual Pinball" ' VPX 10.9.0 RC4: "<table file> - Visual Pinball"
    Private Shared ReadOnly VPXOtherWindowTitles As String() = {"Visual Pinball Score View", "Visual Pinball Topper"}
    Private Const VPXOffScreen As Integer = -20000
    Private Delegate Function EnumWindowsCallback(ByVal hWnd As IntPtr, ByVal lParam As IntPtr) As Boolean
    <Runtime.InteropServices.StructLayout(Runtime.InteropServices.LayoutKind.Sequential)>
    Private Structure WindowRect
        Public Left As Integer
        Public Top As Integer
        Public Right As Integer
        Public Bottom As Integer
    End Structure
    <Runtime.InteropServices.DllImport("user32.dll")>
    Private Shared Function EnumWindows(ByVal callback As EnumWindowsCallback, ByVal lParam As IntPtr) As Boolean
    End Function
    <Runtime.InteropServices.DllImport("user32.dll")>
    Private Shared Function GetWindowThreadProcessId(ByVal hWnd As IntPtr, ByRef processId As Integer) As Integer
    End Function
    <Runtime.InteropServices.DllImport("user32.dll", CharSet:=Runtime.InteropServices.CharSet.Unicode)>
    Private Shared Function GetWindowText(ByVal hWnd As IntPtr, ByVal text As StringBuilder, ByVal maxCount As Integer) As Integer
    End Function
    <Runtime.InteropServices.DllImport("user32.dll")>
    Private Shared Function GetWindowRect(ByVal hWnd As IntPtr, ByRef rect As WindowRect) As Boolean
    End Function
    <Runtime.InteropServices.DllImport("user32.dll")>
    Private Shared Function SetWindowPos(ByVal hWnd As IntPtr, ByVal after As IntPtr, ByVal x As Integer, ByVal y As Integer,
                                         ByVal width As Integer, ByVal height As Integer, ByVal flags As Integer) As Boolean
    End Function
    <Runtime.InteropServices.DllImport("user32.dll")>
    Private Shared Function PostMessage(ByVal hWnd As IntPtr, ByVal message As Integer, ByVal wParam As IntPtr, ByVal lParam As IntPtr) As Boolean
    End Function

    Private Shared Function FindVPXWindow(ByVal processId As Integer, ByVal windowTitle As String,
                                          Optional ByVal windowTitleEnding As String = Nothing) As IntPtr
        Dim found As IntPtr = IntPtr.Zero
        EnumWindows(Function(hWnd As IntPtr, lParam As IntPtr) As Boolean
                        Dim owner As Integer = 0
                        GetWindowThreadProcessId(hWnd, owner)
                        If owner <> processId Then Return True
                        Dim title As New StringBuilder(512)
                        GetWindowText(hWnd, title, title.Capacity)
                        If Not String.Equals(title.ToString(), windowTitle, StringComparison.Ordinal) AndAlso
                           (windowTitleEnding Is Nothing OrElse Not title.ToString().EndsWith(windowTitleEnding, StringComparison.Ordinal)) Then Return True
                        found = hWnd
                        Return False
                    End Function, IntPtr.Zero)
        Return found
    End Function

    Private Shared Sub MoveVPXWindowOffScreen(ByVal hWnd As IntPtr)
        Const NoSizeNoZOrderNoActivate As Integer = &H1 Or &H4 Or &H10
        Dim rect As WindowRect
        If hWnd <> IntPtr.Zero AndAlso GetWindowRect(hWnd, rect) AndAlso rect.Left > VPXOffScreen Then
            SetWindowPos(hWnd, IntPtr.Zero, VPXOffScreen, VPXOffScreen, 0, 0, NoSizeNoZOrderNoActivate)
        End If
    End Sub

    Private Shared Sub KeepOnlyVPXBackglassOnScreen(ByVal processId As Integer)
        Dim clock As Diagnostics.Stopwatch = Diagnostics.Stopwatch.StartNew()
        Try
            Using vpx As Process = Process.GetProcessById(processId)
                While Not vpx.HasExited
                    MoveVPXWindowOffScreen(FindVPXWindow(processId, VPXTableWindowTitle, VPXTableWindowTitleEnding))
                    For Each otherTitle As String In VPXOtherWindowTitles
                        MoveVPXWindowOffScreen(FindVPXWindow(processId, otherTitle))
                    Next
                    Threading.Thread.Sleep(If(clock.ElapsedMilliseconds < 60000, 15, 250))
                End While
            End Using
        Catch ex As Exception
            Debug.WriteLine("VPX table window watch ended: " & ex.Message)
        End Try
    End Sub

    ' A private copy of the user's VPX settings with a small, windowed table. The user's own
    ' settings file is only read. Without a settings file VPX starts with its defaults.
    Private Shared ReadOnly Property VPXPreviewSettingsPath As String
        Get
            Return IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                   "B2SPro", "Step2Preview", "VPinballX.ini")
        End Get
    End Property

    Private Shared Function CreateVPXPreviewSettings(ByVal vpxProgram As String) As String
        Dim source As String = IO.Path.Combine(IO.Path.GetDirectoryName(vpxProgram), "VPinballX.ini")
        If Not IO.File.Exists(source) Then
            Dim version As FileVersionInfo = FileVersionInfo.GetVersionInfo(vpxProgram)
            source = IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VPinballX",
                                     version.FileMajorPart & "." & version.FileMinorPart, "VPinballX.ini")
        End If
        If Not IO.File.Exists(source) Then Return String.Empty
        Dim text As String = IO.File.ReadAllText(source)
        For Each setting As String In New String() {"PlayfieldFullScreen = 0", "PlayfieldWidth = 320", "PlayfieldHeight = 180",
                                                     "BackglassOutput = 1", "ScoreViewOutput = 0", "TopperOutput = 0"}
            Dim name As String = setting.Substring(0, setting.IndexOf(" "c))
            text = System.Text.RegularExpressions.Regex.Replace(text, "(?m)^" & name & "[ \t]*=[^\r\n]*", setting)
        Next
        IO.Directory.CreateDirectory(IO.Path.GetDirectoryName(VPXPreviewSettingsPath))
        IO.File.WriteAllText(VPXPreviewSettingsPath, text, New UTF8Encoding(False))
        Return VPXPreviewSettingsPath
    End Function

    Private vpxPreviewProcess As Process
    Private vpxPreviewStopRequestedAt As DateTime = DateTime.MaxValue

    Friend Shared Function IsROMUnknownToVPinMAME(ByVal romName As String) As Boolean
        Dim controller As Object = Nothing
        Try
            controller = CreateObject("VPinMAME.Controller")
            controller.GameName = romName
            Return False
        Catch ex As Exception
            ' Only VPinMAME's own answer counts. Any other failure keeps the usual path.
            Return controller IsNot Nothing AndAlso
                   ex.Message.IndexOf("Game name not found", StringComparison.OrdinalIgnoreCase) >= 0
        Finally
            If controller IsNot Nothing AndAlso Runtime.InteropServices.Marshal.IsComObject(controller) Then
                Runtime.InteropServices.Marshal.FinalReleaseComObject(controller)
            End If
        End Try
    End Function

    Private Sub StartVPXPreview(ByVal vpxProgram As String, ByVal tablePath As String)
        Dim settingsArgument As String = String.Empty
        Try
            Dim previewSettings As String = CreateVPXPreviewSettings(vpxProgram)
            If Not String.IsNullOrEmpty(previewSettings) Then settingsArgument = "-Ini """ & previewSettings & """ "
        Catch ex As Exception
            Debug.WriteLine("VPX preview settings could not be prepared: " & ex.Message)
        End Try
        Try
            vpxPreviewProcess = Process.Start(New ProcessStartInfo() With {
                .FileName = vpxProgram,
                .Arguments = settingsArgument & "-Play """ & tablePath & """",
                .WorkingDirectory = IO.Path.GetDirectoryName(tablePath),
                .UseShellExecute = False
            })
            If vpxPreviewProcess Is Nothing Then Throw New IO.IOException("VPX did not start.")
        Catch ex As Exception
            vpxPreviewProcess = Nothing
            B2SMessageBox.Show("The table could not be started in VPX: " & ex.Message,
                               AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        End Try
        vpxPreviewStopRequestedAt = DateTime.MaxValue
        Dim vpxProcessId As Integer = vpxPreviewProcess.Id
        Dim watcher As New Threading.Thread(Sub() KeepOnlyVPXBackglassOnScreen(vpxProcessId)) With {.IsBackground = True}
        watcher.Start()
        txtInfo.AppendText("VPinMAME does not know ROM '" & cmbROMName.Text & "', so VPX is running it in the background. Only the backglass is shown." & Environment.NewLine &
                           "Lamp and solenoid counts are not shown for a VPX run." & Environment.NewLine)
        btnStart.Enabled = False
        btnStop.Enabled = True
        btnPause.Enabled = False
        btnResume.Enabled = False
        btnStop.Focus()
    End Sub

    ' VPX is asked to close, never killed, so that the ROM can save its settings and scores.
    Private Sub RequestVPXPreviewClose()
        Try
            If Not vpxPreviewProcess.HasExited Then
                Const CloseWindowMessage As Integer = &H10
                Dim tableWindow As IntPtr = FindVPXWindow(vpxPreviewProcess.Id, VPXTableWindowTitle, VPXTableWindowTitleEnding)
                If tableWindow <> IntPtr.Zero Then PostMessage(tableWindow, CloseWindowMessage, IntPtr.Zero, IntPtr.Zero)
            End If
        Catch ex As InvalidOperationException
            ' it ended by itself
        End Try
    End Sub

    Private Sub CheckVPXPreview()
        If vpxPreviewProcess Is Nothing Then Return
        If vpxPreviewProcess.HasExited Then
            vpxPreviewProcess.Dispose()
            vpxPreviewProcess = Nothing
            Try
                IO.File.Delete(VPXPreviewSettingsPath)
            Catch ex As Exception
                Debug.WriteLine("VPX preview settings could not be removed: " & ex.Message)
            End Try
            btnStart.Enabled = True
            btnStop.Enabled = False
        ElseIf vpxPreviewStopRequestedAt <> DateTime.MaxValue AndAlso
               DateTime.Now > vpxPreviewStopRequestedAt.AddSeconds(10) Then
            vpxPreviewStopRequestedAt = DateTime.MaxValue
            btnStop.Enabled = True
            txtInfo.AppendText("VPX is still closing. Press Stop again if the backglass stays open." & Environment.NewLine)
        End If
    End Sub

    Private Shared Sub RemovePreviewResCopy(ByVal copyPath As String)
        If String.IsNullOrEmpty(copyPath) Then Return
        Dim marker As String = copyPath & PreviewResMarkerSuffix
        If Not IO.File.Exists(marker) Then Return ' never remove a .res the designer did not place
        Try
            If IO.File.Exists(copyPath) Then IO.File.Delete(copyPath)
            IO.File.Delete(marker)
        Catch ex As Exception
            Debug.WriteLine("Preview .res copy could not be removed: " & ex.Message)
        End Try
    End Sub

    Private Shared Function PlacePreviewResCopy(ByVal previewFile As String, ByVal tablesFolder As String, ByVal tableName As String) As String
        Dim copyPath As String = IO.Path.ChangeExtension(previewFile, PreviewResFileEnding)
        RemovePreviewResCopy(copyPath) ' a copy left behind by an earlier run
        If String.IsNullOrWhiteSpace(tablesFolder) OrElse String.IsNullOrWhiteSpace(tableName) Then Return String.Empty
        Dim source As String = IO.Path.Combine(tablesFolder, tableName & PreviewResFileEnding)
        If Not IO.File.Exists(source) OrElse IO.File.Exists(copyPath) Then Return String.Empty
        IO.File.Copy(source, copyPath, False)
        IO.File.WriteAllText(copyPath & PreviewResMarkerSuffix, source)
        Return copyPath
    End Function

    Private Shared Async Function WaitForPreviewExitAsync(ByVal process As Process, ByVal timeoutMs As Integer) As Task(Of Boolean)
        Dim clock As Diagnostics.Stopwatch = Diagnostics.Stopwatch.StartNew()
        While Not process.HasExited
            If clock.ElapsedMilliseconds >= timeoutMs Then Return False
            Await Task.Delay(25)
        End While
        Return True
    End Function

    Private Function StopAndReleaseBackglassServerAsync() As Task
        If shutdownTask Is Nothing OrElse shutdownTask.IsCompleted Then shutdownTask = StopAndReleaseBackglassServerCoreAsync()
        Return shutdownTask
    End Function

    Private Async Function StopAndReleaseBackglassServerCoreAsync() As Task
        If b2sPreviewProcess IsNot Nothing Then
            Try
                If Not b2sPreviewProcess.HasExited Then
                    b2sPreviewProcess.CloseMainWindow()
                    If Not Await WaitForPreviewExitAsync(b2sPreviewProcess, 750) Then
                        b2sPreviewProcess.Kill()
                        Await WaitForPreviewExitAsync(b2sPreviewProcess, 1000)
                    End If
                End If
            Catch
            Finally
                b2sPreviewProcess.Dispose()
                b2sPreviewProcess = Nothing
            End Try
        End If
        ' Some server installations hand the preview window to a second EXE
        ' process. Stop every new server process created by this preview run,
        ' while leaving any server that was already running untouched.
        If b2sPreviewStartedAt <> DateTime.MaxValue Then
            For Each previewProcess As Process In Process.GetProcessesByName("B2SBackglassServerEXE")
                Try
                    If Not b2sPreviewExistingProcessIds.Contains(previewProcess.Id) AndAlso
                       previewProcess.StartTime >= b2sPreviewStartedAt.AddSeconds(-1) Then
                        previewProcess.CloseMainWindow()
                        If Not Await WaitForPreviewExitAsync(previewProcess, 500) Then
                            previewProcess.Kill()
                            Await WaitForPreviewExitAsync(previewProcess, 1000)
                        End If
                    End If
                Catch
                Finally
                    previewProcess.Dispose()
                End Try
            Next
            b2sPreviewStartedAt = DateTime.MaxValue
            b2sPreviewExistingProcessIds.Clear()
        End If
        RemovePreviewResCopy(previewResCopyPath)
        previewResCopyPath = String.Empty
        If b2sserver Is Nothing Then Return
        Try
            b2sserver.Stop()
        Catch
        End Try
        Try
            If Runtime.InteropServices.Marshal.IsComObject(b2sserver) Then
                Runtime.InteropServices.Marshal.FinalReleaseComObject(b2sserver)
            End If
        Catch
        Finally
            b2sserver = Nothing
        End Try
    End Function

    Private Function B2SServerExecutablePath() As String
        Dim designerDirectory As String = My.Application.Info.DirectoryPath
        Dim sameDirectoryExe As String = IO.Path.Combine(designerDirectory, "B2SBackglassServerEXE.exe")
        If IO.File.Exists(sameDirectoryExe) Then Return sameDirectoryExe

        Dim visualPinballDirectory As String = IO.Path.GetDirectoryName(designerDirectory)
        If Not String.IsNullOrEmpty(visualPinballDirectory) Then
            Dim siblingServerExe As String = IO.Path.Combine(visualPinballDirectory, "B2SServer", "B2SBackglassServerEXE.exe")
            If IO.File.Exists(siblingServerExe) Then Return siblingServerExe
        End If

        Try
            Using progIdKey As RegistryKey = Registry.ClassesRoot.OpenSubKey("B2S.Server\CLSID")
                If progIdKey Is Nothing Then Return String.Empty
                Dim clsid As String = CStr(progIdKey.GetValue(String.Empty, String.Empty))
                If String.IsNullOrEmpty(clsid) Then Return String.Empty
                Using serverKey As RegistryKey = Registry.ClassesRoot.OpenSubKey("CLSID\" & clsid & "\InprocServer32")
                    If serverKey Is Nothing Then Return String.Empty
                    Dim codeBase As String = CStr(serverKey.GetValue("CodeBase", String.Empty))
                    If String.IsNullOrEmpty(codeBase) Then Return String.Empty
                    Dim dllPath As String = New Uri(codeBase).LocalPath
                    Dim exePath As String = IO.Path.Combine(IO.Path.GetDirectoryName(dllPath), "B2SBackglassServerEXE.exe")
                    If IO.File.Exists(exePath) Then Return exePath
                End Using
            End Using
        Catch
        End Try
        Return String.Empty
    End Function

    Private noChanges As Boolean = False

    Private ReadOnly Property isVPinMAMEBackglass() As Boolean
        Get
            Return (Backglass.currentData IsNot Nothing AndAlso Backglass.currentData.CommType <> eCommType.B2S)
        End Get
    End Property

    Private Class statistic
        Public Count0 As Integer = 0
        Public Count1 As Integer = 0
        Public Count2 As Integer = 0
        Public Count3 As Integer = 0
        Public Count4 As Integer = 0
        Public Count5 As Integer = 0
        Public Count6 As Integer = 0
        Public Count7 As Integer = 0
        Public Count8 As Integer = 0
    End Class
    Private stats As Generic.SortedList(Of String, statistic) = New Generic.SortedList(Of String, statistic)

    Private Sub formVPM_Load(sender As System.Object, e As System.EventArgs) Handles MyBase.Load

        If isVPinMAMEBackglass Then
            LoadROMs()
            cmbROMName.Text = Backglass.currentData.GameName
        Else
            cmbROMName.Text = String.Empty
        End If
        cmbROMName.Enabled = isVPinMAMEBackglass
        chkDoubleSize.Enabled = isVPinMAMEBackglass
        chkShowDMDOnly.Enabled = isVPinMAMEBackglass
        chkShowFrame.Enabled = isVPinMAMEBackglass
        chkShowTitle.Enabled = isVPinMAMEBackglass

        txtVPTablesFolder.Text = DefaultVPTablesFolder
        chkCopyBackglassFileToVPTablesFolder.Checked = True

        If Registry.CurrentUser.OpenSubKey("Software") Is Nothing Then Registry.CurrentUser.CreateSubKey("Software")
        If Registry.CurrentUser.OpenSubKey("Software\B2S") Is Nothing Then Registry.CurrentUser.CreateSubKey("Software\B2S")
        If Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME") Is Nothing Then Registry.CurrentUser.CreateSubKey("Software\B2S\VPinMAME")
        Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME", True)
            regkey.SetValue("Info", "")
        End Using

        TimerInfos.Interval = 97
        TimerInfos.Start()

    End Sub
    Private Sub formVPM_Shown(sender As Object, e As System.EventArgs) Handles Me.Shown

        If isVPinMAMEBackglass Then
            cmbROMName.Focus()
        Else
            btnStart.Focus()
        End If

    End Sub
    Private Async Sub formVPM_FormClosing(sender As Object, e As System.Windows.Forms.FormClosingEventArgs) Handles Me.FormClosing

        If Not isVPinMAMEBackglass Then
            TimerInfos.Stop()
            If closeAfterShutdown Then Return
            e.Cancel = True
            If closingPreview Then Return
            closingPreview = True
            Await StopAndReleaseBackglassServerAsync()
            closeAfterShutdown = True
            ' Cleanup may complete synchronously; do not reenter this closing event.
            If Not IsDisposed AndAlso IsHandleCreated Then BeginInvoke(New MethodInvoker(AddressOf Close))
            Return
        End If

        TimerInfos.Stop()

        If vpxPreviewProcess IsNot Nothing Then
            RequestVPXPreviewClose()
            vpxPreviewProcess.Dispose()
            vpxPreviewProcess = Nothing
            Me.Dispose()
            Return
        End If

        For i As Integer = Process.GetProcessesByName("B2SVPinMAMEStarter").Count - 1 To 0 Step -1
            Process.GetProcessesByName("B2SVPinMAMEStarter")(i).Kill()
        Next

        btnStop.PerformClick()

        'btnStart.Enabled = True
        'btnStop.Enabled = False
        'btnPause.Enabled = False
        'btnResume.Enabled = False

        Me.Dispose()

    End Sub

    Friend Shared Function TryParsePreviewEvent(ByVal record As String, ByRef kind As String,
                                                ByRef eventID As Integer, ByRef state As Integer) As Boolean
        kind = String.Empty
        eventID = 0
        state = 0
        ' Test telemetry can contain incomplete or corrupt records. In particular,
        ' embedded NULs must never reach numeric conversion or the WinForms text box.
        If String.IsNullOrEmpty(record) OrElse record.IndexOf(ChrW(0)) >= 0 Then Return False
        Dim fields() As String = record.Split(","c)
        If fields.Length <> 3 Then Return False
        If fields(0) <> "L" AndAlso fields(0) <> "S" AndAlso fields(0) <> "G" Then Return False
        If Not Integer.TryParse(fields(1), Globalization.NumberStyles.Integer,
                                Globalization.CultureInfo.InvariantCulture, eventID) OrElse eventID < 0 Then Return False
        If Not Integer.TryParse(fields(2), Globalization.NumberStyles.Integer,
                                Globalization.CultureInfo.InvariantCulture, state) OrElse state < 0 Then Return False
        kind = fields(0)
        Return True
    End Function

    Private Sub TimerInfos_Tick(sender As System.Object, e As System.EventArgs) Handles TimerInfos.Tick

        CheckVPXPreview()

        If isVPinMAMEBackglass Then

            Dim regdata As String = String.Empty
            Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME", True)
                regdata = regkey.GetValue("Info")
                regkey.SetValue("Info", "")
            End Using

            Me.SuspendLayout()

            If Not String.IsNullOrEmpty(regdata) AndAlso txtInfo IsNot Nothing Then
                txtInfo.SuspendLayout()
                Dim sb As StringBuilder = New StringBuilder()
                sb.Append(txtInfo.Text)
                Dim infolines As String() = regdata.Split(";")
                For Each info As String In infolines
                    Dim kind As String = Nothing
                    Dim eventID As Integer, state As Integer
                    If TryParsePreviewEvent(info, kind, eventID, state) Then

                        ' add text info
                        Select Case kind
                            Case "L" : sb.Append("Lamp ")
                            Case "S" : sb.Append("Solenoid ")
                            Case "G" : sb.Append("G.I. string ")
                        End Select
                        sb.Append(eventID)
                        sb.Append(" is set to ")
                        sb.AppendLine(state.ToString(Globalization.CultureInfo.InvariantCulture))

                        ' collect data
                        Dim key As String = kind & eventID.ToString("D4", Globalization.CultureInfo.InvariantCulture)
                        Dim statistic As statistic = Nothing
                        If Not stats.ContainsKey(key) Then
                            statistic = New statistic()
                            stats.Add(key, statistic)
                        Else
                            statistic = stats(key)
                        End If
                        Select Case state
                            Case 0 : statistic.Count0 += 1
                            Case 1 : statistic.Count1 += 1
                            Case 2 : statistic.Count2 += 1
                            Case 3 : statistic.Count3 += 1
                            Case 4 : statistic.Count4 += 1
                            Case 5 : statistic.Count5 += 1
                            Case 6 : statistic.Count6 += 1
                            Case 7 : statistic.Count7 += 1
                            Case 8 : statistic.Count8 += 1
                        End Select

                    End If

                Next
                txtInfo.Text = sb.ToString()
                txtInfo.SelectionStart = txtInfo.Text.Length
                txtInfo.ScrollToCaret()
                txtInfo.ResumeLayout()

                ' show stats
                lvwStats.SuspendLayout()
                'lvwStats.Items.Clear()
                For Each statistic As KeyValuePair(Of String, statistic) In stats
                    With statistic
                        Dim found As Boolean = False
                        For Each item As ListViewItem In lvwStats.Items
                            If item.SubItems(0).Text.Equals(.Key) Then
                                found = True
                                item.SubItems(3).Text = .Value.Count0.ToString()
                                item.SubItems(4).Text = .Value.Count1.ToString()
                                Exit For
                            End If
                        Next
                        If Not found Then
                            lvwStats.Items.Add(New ListViewItem(New String() {.Key, CheckType(.Key.Substring(0, 1)), CInt(.Key.Substring(1)).ToString(), .Value.Count0.ToString(), .Value.Count1.ToString()}))
                        End If

                        'lvwStats.Items.Add(New ListViewItem(New String() {.Key, CheckType(.Key.Substring(0, 1)), CInt(.Key.Substring(1)).ToString(), .Value.Count0.ToString(), .Value.Count1.ToString()}))

                    End With
                Next
                lvwStats.ResumeLayout()

            End If

            Me.ResumeLayout()

        End If

    End Sub

    Private Sub ROMName_TextChanged(sender As Object, e As System.EventArgs) Handles cmbROMName.TextChanged
        Static currentROM As String = String.Empty
        If romsOnlyInFolder.Contains(cmbROMName.Text) Then Return ' VPinMAME has no settings for these
        If cmbROMName.Items.Contains(cmbROMName.Text) AndAlso Not currentROM.Equals(cmbROMName.Text) Then
            currentROM = cmbROMName.Text
            Dim controller As Object = CreateObject("VPinMAME.Controller")
            controller.GameName = cmbROMName.Text
            noChanges = True
            chkShowTitle.Checked = controller.ShowTitle
            chkShowFrame.Checked = controller.ShowFrame
            chkShowDMDOnly.Checked = controller.ShowDMDOnly
            chkDoubleSize.Checked = controller.DoubleSize
            noChanges = False
            controller = Nothing
        End If
    End Sub
    Private Async Sub Start_Click(sender As System.Object, e As System.EventArgs) Handles btnStart.Click

        ' Never reuse a preview COM instance. B2S Server can otherwise retain
        ' controls from the preceding DirectB2S load while showing the newly
        ' exported background, which makes score displays appear displaced.
        If Not isVPinMAMEBackglass Then
            Enabled = False
            Try
                Await StopAndReleaseBackglassServerAsync()
            Finally
                If Not IsDisposed Then Enabled = True
            End Try
            If closingPreview OrElse IsDisposed Then Return
        End If

        If isVPinMAMEBackglass AndAlso String.IsNullOrEmpty(cmbROMName.Text) Then

            B2SMessageBox.Show(My.Resources.MSG_SelectRomName, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            cmbROMName.Focus()

        ElseIf String.IsNullOrEmpty(txtVPTablesFolder.Text) OrElse Not IO.Directory.Exists(txtVPTablesFolder.Text) Then

            B2SMessageBox.Show(My.Resources.MSG_EnterValidVPTablesFolder, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            txtVPTablesFolder.Focus()

        Else

            ' A ROM that VPinMAME does not know runs in VPX with the matching table.
            Dim vpxProgram As String = String.Empty
            Dim vpxTablePath As String = String.Empty
            If isVPinMAMEBackglass AndAlso IsROMUnknownToVPinMAME(cmbROMName.Text) Then
                Dim tableTitle As String = Backglass.currentData.VSName
                vpxTablePath = IO.Path.Combine(txtVPTablesFolder.Text, tableTitle & ".vpx")
                If Not IO.File.Exists(vpxTablePath) Then
                    B2SMessageBox.Show("VPinMAME does not know the ROM '" & cmbROMName.Text & "'." & Environment.NewLine & Environment.NewLine &
                                       "Check the ROM name. If it is a ROM that only runs inside VPX, the table must be in the VP tables folder with the same name as the backglass:" & Environment.NewLine & vpxTablePath,
                                       AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                    Return
                End If
                If Not chkCopyBackglassFileToVPTablesFolder.Checked Then
                    B2SMessageBox.Show("This ROM runs inside VPX, and VPX loads the backglass from the VP tables folder." & Environment.NewLine &
                                       "Tick 'Copy backglass file to VP tables folder' and press Start again.",
                                       AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                    Return
                End If
                Try
                    vpxProgram = IDTester.SavedVPXProgram(Me)
                Catch ex As Exception
                    B2SMessageBox.Show("The saved VPX program could not be read: " & ex.Message,
                                       AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
                End Try
                If String.IsNullOrEmpty(vpxProgram) Then Return
            End If

            ' An original/EM preview deliberately leaves the selector blank.
            ' Assign it for every preview so a stale ROM name from the loaded
            ' project cannot be carried into the exported preview file.
            Backglass.currentData.GameName = cmbROMName.Text

            ' Reuse Step 1's successful export while the design revision still
            ' matches. If anything changed (or no file exists), rebuild so the
            ' preview can never launch stale artwork.
            Dim exportSucceeded As Boolean = Coding.HasCurrentB2SProFile()
            If Not exportSucceeded Then
                Cursor = Cursors.WaitCursor
                Try
                    Dim previewCoding As New Coding()
                    exportSucceeded = previewCoding.CreateB2SProFile()
                Catch ex As Exception
                    B2SMessageBox.Show("The current B2S Pro file could not be rebuilt: " & ex.Message,
                                       AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
                Finally
                    Cursor = Cursors.Default
                End Try
            End If
            If Not exportSucceeded Then Return

            If chkCopyBackglassFileToVPTablesFolder.Checked Then
                Try
                    Dim filename As String = Coding.CurrentB2SProFilePath
                    If String.IsNullOrWhiteSpace(filename) Then Throw New IO.FileNotFoundException("The current B2S Pro file was not found.")
                    Dim destination As String = IO.Path.Combine(txtVPTablesFolder.Text, Backglass.currentData.VSName & B2SProFileExtension)
                    Dim sourcePath As String = IO.Path.GetFullPath(filename)
                    Dim destinationPath As String = IO.Path.GetFullPath(destination)
                    If Not sourcePath.Equals(destinationPath, StringComparison.OrdinalIgnoreCase) Then
                        IO.File.Copy(sourcePath, destinationPath, True)
                    End If
                Catch ex As Exception
                    B2SMessageBox.Show(String.Format(My.Resources.MSG_CopyError, ex.Message), AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
                    If Not String.IsNullOrEmpty(vpxProgram) Then Return ' VPX would show the older file
                End Try
            End If

            If Not String.IsNullOrEmpty(vpxProgram) Then

                StartVPXPreview(vpxProgram, vpxTablePath)

            ElseIf isVPinMAMEBackglass Then

                ' start the VPinMAME starter
                Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME", True)
                    regkey.SetValue("GameName", cmbROMName.Text)
                    regkey.SetValue("Mode", "")
                End Using

                Dim starterPath As String = IO.Path.Combine(My.Application.Info.DirectoryPath, "B2SVPinMAMEStarter.exe")
                If Not IO.File.Exists(starterPath) Then
                    B2SMessageBox.Show("B2SVPinMAMEStarter.exe is missing from the B2S Pro folder." & Environment.NewLine &
                                       "Keep B2SVPinMAMEStarter.exe in the same folder as B2SPro.exe.",
                                       AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
                    Return
                End If
                Try
                    Using process As New Process()
                        process.StartInfo.FileName = starterPath
                        process.StartInfo.Arguments = """" & Backglass.currentData.VSName & """ """ & txtVPTablesFolder.Text & """"
                        process.Start()
                    End Using
                Catch ex As Exception
                    B2SMessageBox.Show("B2SVPinMAMEStarter.exe could not be started: " & ex.Message,
                                       AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
                    Return
                End Try

                btnStart.Enabled = False
                btnStop.Enabled = True
                btnPause.Enabled = True
                btnResume.Enabled = True
                btnStop.Focus()

            Else

                ' Run the test backglass out of process. Hosting B2S Server
                ' inside this per-monitor-DPI-aware designer changes WinForms'
                ' control coordinate origin while the background image remains
                ' stretched to the full screen. That moves every Dream7 score
                ' display downward even though the exported LocY is correct.
                Dim serverExe As String = B2SServerExecutablePath()
                Dim previewFile As String = Coding.CurrentB2SProFilePath
                If Not String.IsNullOrEmpty(serverExe) AndAlso IO.File.Exists(previewFile) Then
                    b2sPreviewExistingProcessIds.Clear()
                    For Each existingProcess As Process In Process.GetProcessesByName("B2SBackglassServerEXE")
                        Try
                            b2sPreviewExistingProcessIds.Add(existingProcess.Id)
                        Finally
                            existingProcess.Dispose()
                        End Try
                    Next
                    Try
                        previewResCopyPath = PlacePreviewResCopy(previewFile, txtVPTablesFolder.Text, Backglass.currentData.VSName)
                    Catch ex As Exception
                        previewResCopyPath = String.Empty
                        Debug.WriteLine("Preview .res copy could not be placed: " & ex.Message)
                    End Try
                    b2sPreviewStartedAt = DateTime.Now
                    b2sPreviewProcess = New Process()
                    b2sPreviewProcess.StartInfo.FileName = serverExe
                    b2sPreviewProcess.StartInfo.WorkingDirectory = IO.Path.GetDirectoryName(previewFile)
                    b2sPreviewProcess.StartInfo.Arguments = """" & previewFile & """ 1"
                    b2sPreviewProcess.StartInfo.UseShellExecute = False
                    b2sPreviewProcess.Start()
                Else
                    ' Compatibility fallback for legacy installations without
                    ' the separate server executable.
                    b2sserver = CreateObject("B2S.Server")
                    b2sserver.TableName = Backglass.currentData.VSName
                    b2sserver.WorkingDir = txtVPTablesFolder.Text
                    b2sserver.Run()
                End If

                btnStart.Enabled = False
                btnStop.Enabled = True
                btnPause.Enabled = False
                btnResume.Enabled = False
                btnStop.Focus()

            End If

        End If

    End Sub
    Private Async Sub Stop_Click(sender As System.Object, e As System.EventArgs) Handles btnStop.Click

        If vpxPreviewProcess IsNot Nothing Then
            btnStop.Enabled = False
            vpxPreviewStopRequestedAt = DateTime.Now
            RequestVPXPreviewClose()
            Return ' Start is enabled again when VPX has closed
        End If

        If isVPinMAMEBackglass Then

            Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME", True)
                regkey.SetValue("Mode", "Unload")
            End Using

        Else
            Enabled = False
            Try
                Await StopAndReleaseBackglassServerAsync()
            Finally
                If Not IsDisposed Then Enabled = True
            End Try
            If closingPreview OrElse IsDisposed Then Return

        End If

        btnStart.Enabled = True
        btnStop.Enabled = False
        btnPause.Enabled = False
        btnResume.Enabled = False
        btnStart.Focus()

    End Sub
    Private Sub Pause_Click(sender As System.Object, e As System.EventArgs) Handles btnPause.Click

        Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME", True)
            regkey.SetValue("Mode", "Pause")
        End Using

        btnPause.Enabled = False
        btnResume.Focus()

    End Sub
    Private Sub Resume_Click(sender As System.Object, e As System.EventArgs) Handles btnResume.Click

        Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME", True)
            regkey.SetValue("Mode", "Resume")
        End Using

        btnPause.Enabled = True
        btnPause.Focus()

    End Sub

    Private Sub ShowTitle_CheckedChanged(sender As System.Object, e As System.EventArgs) Handles chkShowTitle.CheckedChanged

        If noChanges Then Return
        Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME", True)
            regkey.SetValue("ShowTitle", If(chkShowTitle.Checked, "1", "0"))
        End Using

    End Sub
    Private Sub ShowFrame_CheckedChanged(sender As System.Object, e As System.EventArgs) Handles chkShowFrame.CheckedChanged

        If noChanges Then Return
        Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME", True)
            regkey.SetValue("ShowFrame", If(chkShowFrame.Checked, "1", "0"))
        End Using

    End Sub
    Private Sub ShowDMDOnly_CheckedChanged(sender As System.Object, e As System.EventArgs) Handles chkShowDMDOnly.CheckedChanged

        If noChanges Then Return
        Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME", True)
            regkey.SetValue("ShowDMDOnly", If(chkShowDMDOnly.Checked, "1", "0"))
        End Using

    End Sub
    Private Sub DoubleSize_CheckedChanged(sender As System.Object, e As System.EventArgs) Handles chkDoubleSize.CheckedChanged

        If noChanges Then Return
        Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S\VPinMAME", True)
            regkey.SetValue("DoubleSize", If(chkDoubleSize.Checked, "1", "0"))
        End Using

    End Sub

    Private Sub VPTablesFolder_TextChanged(sender As System.Object, e As System.EventArgs) Handles txtVPTablesFolder.TextChanged

        DefaultVPTablesFolder = txtVPTablesFolder.Text

    End Sub
    Private Sub VPTablesFolder_Click(sender As System.Object, e As System.EventArgs) Handles btnVPTablesFolder.Click

        Using fbd As FolderBrowserDialog = New FolderBrowserDialog()
            fbd.SelectedPath = txtVPTablesFolder.Text
            If fbd.ShowDialog(Me) Then
                txtVPTablesFolder.Text = fbd.SelectedPath
                DefaultVPTablesFolder = txtVPTablesFolder.Text
            End If
        End Using

    End Sub

    ' ROMs in VPinMAME's own ROM folder that are not in its game list, such as the VPMU ones.
    Private ReadOnly romsOnlyInFolder As New Generic.HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

    Private Sub AddROMsFromFolder(ByVal controller As Object)
        Try
            Dim known As New Generic.HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            For Each item As Object In cmbROMName.Items
                known.Add(item.ToString())
            Next
            Dim romPath As String = CStr(controller.Settings.Value("rompath"))
            For Each folder As String In romPath.Split(";"c)
                If String.IsNullOrWhiteSpace(folder) OrElse Not IO.Directory.Exists(folder.Trim()) Then Continue For
                For Each romFile As String In IO.Directory.GetFiles(folder.Trim(), "*.zip")
                    Dim romName As String = IO.Path.GetFileNameWithoutExtension(romFile)
                    If known.Add(romName) Then
                        romsOnlyInFolder.Add(romName)
                        cmbROMName.Items.Add(romName)
                    End If
                Next
            Next
        Catch ex As Exception
            Debug.WriteLine("ROM folder could not be read: " & ex.Message)
        End Try
    End Sub

    Private Sub LoadROMs()

        Dim controller As Object = Nothing
        Try
            If cmbROMName.Items.Count = 0 Then
                controller = CreateObject("VPinMAME.Controller")
                For Each machine As String In controller.Machines
                    cmbROMName.Items.Add(machine)
                Next
                AddROMsFromFolder(controller)
            End If
        Catch ex As Exception
            ' nothing to do
        Finally
            controller = Nothing
        End Try

    End Sub

    Private Function CheckType(ByVal type As String) As String
        Return If(type = "G", "GI", type)
    End Function

End Class
