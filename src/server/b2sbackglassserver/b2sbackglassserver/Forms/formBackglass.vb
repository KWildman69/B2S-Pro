#Disable Warning BC42016, BC42017, BC42018, BC42019, BC42032
Imports System.Drawing
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Windows.Forms
Imports Microsoft.Win32

Public Class formBackglass
    Inherits System.Windows.Forms.Form
    Private Declare Function SetForegroundWindow Lib "user32.dll" (ByVal hwnd As IntPtr) As Integer
    Private Declare Function IsWindow Lib "user32.dll" (ByVal hwnd As IntPtr) As Boolean


    Private B2SScreen As B2SScreen = Nothing  '  was New B2SScreen(), delayed to do later  - Westworld, 2016-11-18
    Private B2SLED As B2SLED = New B2SLED()
    Private B2SAnimation As B2SAnimation = New B2SAnimation()
    Private ReadOnly testerSwitchOnUntil(255) As DateTime
    Private ReadOnly testerSwitchPendingOff(255) As Boolean

    Public Sub SetTesterSwitchState(ByVal switchID As Integer, ByVal state As Boolean)
        If Me.InvokeRequired Then
            Me.BeginInvoke(New Action(Of Integer, Boolean)(AddressOf SetTesterSwitchState), switchID, state)
            Return
        End If
        If switchID < 1 OrElse switchID > 255 OrElse Not B2SData.UsedRomSwitchIDs.ContainsKey(switchID) Then Return
        ApplySwitchTriggers(switchID, state)
        If state Then
            testerSwitchPendingOff(switchID) = False
            testerSwitchOnUntil(switchID) = DateTime.UtcNow.AddMilliseconds(150)
            For Each box As B2SBaseBox In B2SData.UsedRomSwitchIDs(switchID)
                Dim switchPicture As B2SPictureBox = TryCast(box, B2SPictureBox)
                If switchPicture IsNot Nothing AndAlso Not switchPicture.NativeRotation Then switchPicture.Visible = Not switchPicture.RomInverted
            Next
        ElseIf DateTime.UtcNow < testerSwitchOnUntil(switchID) Then
            testerSwitchPendingOff(switchID) = True
        Else
            For Each box As B2SBaseBox In B2SData.UsedRomSwitchIDs(switchID)
                Dim switchPicture As B2SPictureBox = TryCast(box, B2SPictureBox)
                If switchPicture IsNot Nothing AndAlso Not switchPicture.NativeRotation Then switchPicture.Visible = switchPicture.RomInverted
            Next
        End If
    End Sub

    Public Sub FlushTesterSwitchOffs()
        For switchID As Integer = 1 To 255
            If testerSwitchPendingOff(switchID) AndAlso DateTime.UtcNow >= testerSwitchOnUntil(switchID) Then
                testerSwitchPendingOff(switchID) = False
                SetTesterSwitchState(switchID, False)
            End If
        Next
    End Sub

    Private ReadOnly switchTriggerKnown(255) As Boolean
    Private ReadOnly switchTriggerState(255) As Boolean
    Private ReadOnly switchRandomRunning As New Generic.Dictionary(Of Integer, String)()

    Private Sub RegisterMotionControlRoutes()
        For Each picture As B2SPictureBox In B2SData.Illuminations.Values.Concat(B2SData.DMDIlluminations.Values)
            If picture.MotionPathPoints.Count >= 2 AndAlso picture.MotionPathStopLampID > 0 Then
                If Not B2SData.UsedMotionPathStopLampIDs.ContainsKey(picture.MotionPathStopLampID) Then B2SData.UsedMotionPathStopLampIDs.Add(picture.MotionPathStopLampID, New Generic.List(Of B2SPictureBox)())
                B2SData.UsedMotionPathStopLampIDs(picture.MotionPathStopLampID).Add(picture)
            End If
            If picture.MotionPathPoints.Count >= 2 AndAlso picture.MotionPathResumeLampID > 0 Then
                If Not B2SData.UsedMotionPathResumeLampIDs.ContainsKey(picture.MotionPathResumeLampID) Then B2SData.UsedMotionPathResumeLampIDs.Add(picture.MotionPathResumeLampID, New Generic.List(Of B2SPictureBox)())
                B2SData.UsedMotionPathResumeLampIDs(picture.MotionPathResumeLampID).Add(picture)
            End If
            If picture.MotionPathPoints.Count >= 2 AndAlso picture.MotionPathStopSolenoidID > 0 Then
                If Not B2SData.UsedMotionPathStopSolenoidIDs.ContainsKey(picture.MotionPathStopSolenoidID) Then B2SData.UsedMotionPathStopSolenoidIDs.Add(picture.MotionPathStopSolenoidID, New Generic.List(Of B2SPictureBox)())
                B2SData.UsedMotionPathStopSolenoidIDs(picture.MotionPathStopSolenoidID).Add(picture)
            End If
            If picture.MotionPathPoints.Count >= 2 AndAlso picture.MotionPathResumeSolenoidID > 0 Then
                If Not B2SData.UsedMotionPathResumeSolenoidIDs.ContainsKey(picture.MotionPathResumeSolenoidID) Then B2SData.UsedMotionPathResumeSolenoidIDs.Add(picture.MotionPathResumeSolenoidID, New Generic.List(Of B2SPictureBox)())
                B2SData.UsedMotionPathResumeSolenoidIDs(picture.MotionPathResumeSolenoidID).Add(picture)
            End If
        Next
    End Sub

    Private Sub RegisterSwitchTriggerRoutes()
        Array.Clear(switchTriggerKnown, 0, switchTriggerKnown.Length)
        Array.Clear(switchTriggerState, 0, switchTriggerState.Length)
        switchRandomRunning.Clear()
        For Each picture As B2SPictureBox In B2SData.Illuminations.Values.Concat(B2SData.DMDIlluminations.Values)
            If picture.MotionPathPoints.Count >= 2 AndAlso picture.MotionPathSwitchID > 0 Then
                If Not B2SData.UsedMotionPathSwitchIDs.ContainsKey(picture.MotionPathSwitchID) Then B2SData.UsedMotionPathSwitchIDs.Add(picture.MotionPathSwitchID, New Generic.List(Of B2SPictureBox)())
                B2SData.UsedMotionPathSwitchIDs(picture.MotionPathSwitchID).Add(picture)
            End If
            If picture.MotionPathPoints.Count >= 2 AndAlso picture.MotionPathStopSwitchID > 0 Then
                If Not B2SData.UsedMotionPathStopSwitchIDs.ContainsKey(picture.MotionPathStopSwitchID) Then B2SData.UsedMotionPathStopSwitchIDs.Add(picture.MotionPathStopSwitchID, New Generic.List(Of B2SPictureBox)())
                B2SData.UsedMotionPathStopSwitchIDs(picture.MotionPathStopSwitchID).Add(picture)
            End If
            If picture.MotionPathPoints.Count >= 2 AndAlso picture.MotionPathResumeSwitchID > 0 Then
                If Not B2SData.UsedMotionPathResumeSwitchIDs.ContainsKey(picture.MotionPathResumeSwitchID) Then B2SData.UsedMotionPathResumeSwitchIDs.Add(picture.MotionPathResumeSwitchID, New Generic.List(Of B2SPictureBox)())
                B2SData.UsedMotionPathResumeSwitchIDs(picture.MotionPathResumeSwitchID).Add(picture)
            End If
            If (picture.MotionPathExitPoints.Count >= 2 OrElse picture.MotionPathGravityDrop) AndAlso picture.MotionPathRemoveSwitchID > 0 Then
                If Not B2SData.UsedMotionPathRemoveSwitchIDs.ContainsKey(picture.MotionPathRemoveSwitchID) Then B2SData.UsedMotionPathRemoveSwitchIDs.Add(picture.MotionPathRemoveSwitchID, New Generic.List(Of B2SPictureBox)())
                B2SData.UsedMotionPathRemoveSwitchIDs(picture.MotionPathRemoveSwitchID).Add(picture)
            End If
        Next
        Dim switchIDs As New Generic.HashSet(Of Integer)(B2SData.UsedRomSwitchIDs.Keys)
        switchIDs.UnionWith(B2SData.UsedMotionPathSwitchIDs.Keys)
        switchIDs.UnionWith(B2SData.UsedMotionPathStopSwitchIDs.Keys)
        switchIDs.UnionWith(B2SData.UsedMotionPathResumeSwitchIDs.Keys)
        switchIDs.UnionWith(B2SData.UsedMotionPathRemoveSwitchIDs.Keys)
        switchIDs.UnionWith(B2SData.PivotSwitchIDs.Keys)
        switchIDs.UnionWith(B2SData.UsedAnimationSwitchIDs.Keys)
        switchIDs.UnionWith(B2SData.UsedRandomAnimationSwitchIDs.Keys)
        switchIDs.UnionWith(B2SData.GetPhysicsLauncherIDs(5))
        switchIDs.UnionWith(B2SData.PathAnimTriggerIDs(4))
        For Each id As Integer In switchIDs
            If id > 0 AndAlso id <= 255 AndAlso Not B2SData.UsedRomSwitchIDs.ContainsKey(id) Then B2SData.UsedRomSwitchIDs.Add(id, New B2SBaseBox() {})
        Next
#If B2S = "EXE" Then
        If switchIDs.Count > 0 Then B2SData.AnnounceTesterSwitches()
        B2SData.AnnouncePhysicsLaunchers()
        ' The DLL suppresses initial OFF tester messages in EXE mode.
        ' Initialize new switch animation routes here so inverted joins start OFF.
        For Each id As Integer In switchIDs
            If id > 0 AndAlso id <= 255 Then ApplySwitchTriggers(id, False)
        Next
#End If
    End Sub

    Private Sub ApplySwitchTriggers(ByVal id As Integer, ByVal state As Boolean)
        If switchTriggerKnown(id) AndAlso switchTriggerState(id) = state Then Return
        Dim rising As Boolean = state AndAlso (Not switchTriggerKnown(id) OrElse Not switchTriggerState(id))
        switchTriggerKnown(id) = True : switchTriggerState(id) = state
        For Each box As B2SBaseBox In B2SData.UsedRomSwitchIDs(id)
            Dim picture As B2SPictureBox = TryCast(box, B2SPictureBox)
            If picture IsNot Nothing AndAlso picture.NativeRotation Then picture.SetNativeRotationState(state Xor picture.RomInverted)
        Next
        B2SData.SetPivotTriggerState(B2SData.PivotSwitchIDs, id, If(state, 1, 0))
        B2SData.PathAnimTriggerChanged(4, id, If(state, 1, 0))
        If rising Then
            B2SData.FirePhysicsLaunchers(5, id, 1)
            If B2SData.UsedMotionPathSwitchIDs.ContainsKey(id) Then B2SData.StartMotionPaths(B2SData.UsedMotionPathSwitchIDs(id))
            If B2SData.UsedMotionPathRemoveSwitchIDs.ContainsKey(id) Then B2SData.RemoveMotionPaths(B2SData.UsedMotionPathRemoveSwitchIDs(id))
            If B2SData.UsedMotionPathStopSwitchIDs.ContainsKey(id) Then
                For Each picture As B2SPictureBox In B2SData.UsedMotionPathStopSwitchIDs(id)
                    picture.StopMotionPath()
                Next
            End If
            If B2SData.UsedMotionPathResumeSwitchIDs.ContainsKey(id) Then
                For Each picture As B2SPictureBox In B2SData.UsedMotionPathResumeSwitchIDs(id)
                    picture.ResumeMotionPath()
                Next
            End If
        End If
        If B2SData.UsedAnimationSwitchIDs.ContainsKey(id) Then
            For Each animation As B2SData.AnimationInfo In B2SData.UsedAnimationSwitchIDs(id)
                If state Xor animation.Inverted Then
                    StartAnimation(animation.AnimationName)
                Else
                    StopAnimation(animation.AnimationName)
                End If
            Next
        End If
        If B2SData.UsedRandomAnimationSwitchIDs.ContainsKey(id) Then
            If state Then
                Dim choices = B2SData.UsedRandomAnimationSwitchIDs(id)
                If Not choices.Any(Function(animation) IsAnimationRunning(animation.AnimationName)) Then
                    Dim choice = choices(RandomStarter(choices.Length))
                    switchRandomRunning(id) = choice.AnimationName
                    StartAnimation(choice.AnimationName)
                End If
            ElseIf switchRandomRunning.ContainsKey(id) Then
                StopAnimation(switchRandomRunning(id))
                switchRandomRunning.Remove(id)
            End If
        End If
    End Sub

    Private formDMD As formDMD = Nothing
    Private formSettings As formSettings = Nothing
    Private formMode As formMode = Nothing

    Private startupTimer As Timer = Nothing

#If B2S = "DLL" Then

    Private snifferTimer As Timer = Nothing
    Private snifferLamps As B2SSnifferPanel = Nothing
    Private snifferSolenoids As B2SSnifferPanel = Nothing
    Private snifferGIStrings As B2SSnifferPanel = Nothing
    Private chkSniffer As CheckBox = Nothing
    Private Const snifferTimerInterval As Integer = 311
#Else
    Private tableTimer As Timer = Nothing
    Private B2STimer As Timer = Nothing
    Private tableHandle As Integer = 0
#End If

    Private rotateTimer As Timer = Nothing
    Private rotateSlowDownSteps As Integer = 0
    Private rotateRunTillEnd As Boolean = False
    Private rotateRunToFirstStep As Boolean = False
    Private rotateAngle As Single = 0
    Private rotateTimerInterval As Integer = 0

    Private Class SparseImageTile
        Public Image As Bitmap
        Public Offset As Point
        Public Sub New(ByVal image As Bitmap, ByVal offset As Point)
            Me.Image = image
            Me.Offset = offset
        End Sub
    End Class
    Private sparseImageTiles As New Generic.Dictionary(Of Image, Generic.List(Of SparseImageTile))()
    Private denseImages As New Generic.HashSet(Of Image)()
    Private ReadOnly staticPhysicsImages As New StaticPhysicsImageCache()
    Private ReadOnly nativeRotationDynamicLightingWorkspace As New DynamicArtworkLighting.Workspace()
    Private b2sProTransparentCanvasBacking As Nullable(Of Color) = Nothing

    Private Sub ApplyB2SProTransparentCanvasBacking(ByVal imagesNode As Xml.XmlElement)
        ' Legacy directB2S files have no marker and keep the established black
        ' form backing. New B2S Pro exports opt in to the same neutral backing
        ' shown by the Designer preview so transparent canvas openings do not
        ' collapse to black at runtime.
        b2sProTransparentCanvasBacking = Nothing
        Me.BackColor = Color.Black
        If imagesNode Is Nothing OrElse imagesNode.Attributes("B2SProTransparentCanvasBacking") Is Nothing Then Return

        Dim parts() As String = imagesNode.Attributes("B2SProTransparentCanvasBacking").InnerText.Split("."c)
        If parts.Length <> 3 Then Return
        Dim red As Byte
        Dim green As Byte
        Dim blue As Byte
        If Byte.TryParse(parts(0), red) AndAlso Byte.TryParse(parts(1), green) AndAlso Byte.TryParse(parts(2), blue) Then
            b2sProTransparentCanvasBacking = Color.FromArgb(red, green, blue)
            Me.BackColor = b2sProTransparentCanvasBacking.Value
        End If
    End Sub

    Private Const MA_NOACTIVATE As System.Int32 = 3
    Private Const WM_MOUSEACTIVATE As Integer = &H21

#Region " Properties "
    <Runtime.InteropServices.DllImport("user32.dll")>
    Private Shared Function GetUpdateRgn(ByVal hWnd As IntPtr, ByVal hRgn As IntPtr, ByVal bErase As Boolean) As Integer
    End Function
    <Runtime.InteropServices.DllImport("gdi32.dll")>
    Private Shared Function CreateRectRgn(ByVal left As Integer, ByVal top As Integer, ByVal right As Integer, ByVal bottom As Integer) As IntPtr
    End Function
    <Runtime.InteropServices.DllImport("gdi32.dll")>
    Private Shared Function DeleteObject(ByVal handle As IntPtr) As Boolean
    End Function
    Private Const WM_PAINT As Integer = &HF
    ' B2S Pro files: the exact area Windows asked to repaint. Windows merges
    ' separate dirty areas (a rotating snippet and a flashing light) into one
    ' bounding rectangle for the paint event; painting only the real areas
    ' keeps a native rotation from stalling while lights flash.
    Private pendingUpdateRegion As Region
    Private currentPaintRegion As Region

    Protected Overrides Sub WndProc(ByRef m As Message)
        If m.Msg = WM_PAINT AndAlso B2SData.UnifiedLayerDeck Then CaptureUpdateRegion()
        'Don't allow the window to be activated by swallowing the mouse event.
        If B2SSettings.FormNoFocus And m.Msg = WM_MOUSEACTIVATE Then
            m.Result = New IntPtr(MA_NOACTIVATE)
            Return
        End If
        MyBase.WndProc(m)
    End Sub

    Private Sub CaptureUpdateRegion()
        Dim hrgn As IntPtr = CreateRectRgn(0, 0, 0, 0)
        If hrgn = IntPtr.Zero Then Return
        Try
            If GetUpdateRgn(Me.Handle, hrgn, False) > 1 Then
                If pendingUpdateRegion IsNot Nothing Then pendingUpdateRegion.Dispose()
                pendingUpdateRegion = Region.FromHrgn(hrgn)
            End If
        Finally
            DeleteObject(hrgn)
        End Try
    End Sub

    Private Sub ReleasePaintRegion()
        If currentPaintRegion IsNot Nothing Then
            currentPaintRegion.Dispose()
            currentPaintRegion = Nothing
        End If
    End Sub
#End Region 'Properties

#Region "constructor and closing"


    Public Sub New()

        InitializeComponent()

        ' set some styles
        Me.SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer, True)
        Me.DoubleBuffered = True

        ' set key preview to allow some key action
        Me.KeyPreview = True

#If B2S = "EXE" Then
        If My.Application.CommandLineArgs.Count > 0 Then
            B2SData.TableFileName = My.Application.CommandLineArgs(0).ToString

            Dim suppliedExtension As String = Path.GetExtension(B2SData.TableFileName)
            If suppliedExtension.Equals(B2SSettings.B2SProFileExtension, StringComparison.OrdinalIgnoreCase) OrElse
               suppliedExtension.Equals(B2SSettings.LegacyDirectB2SFileExtension, StringComparison.OrdinalIgnoreCase) Then
                B2SData.TableFileName = Path.GetFileNameWithoutExtension(B2SData.TableFileName)
                B2SSettings.PureEXE = True
                B2SSettings.GameName = String.Empty
                B2SSettings.B2SName = String.Empty
            Else
                Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S")
                    B2SSettings.GameName = regkey.GetValue("B2SGameName", String.Empty)
                    B2SSettings.B2SName = regkey.GetValue("B2SB2SName", String.Empty)
                End Using
            End If

            If My.Application.CommandLineArgs.Count > 1 Then
                If My.Application.CommandLineArgs(1).ToString = "1" Then
                    Me.TopMost = True
                End If
            End If
        Else
            MessageBox.Show("Please do not start the EXE this way.", My.Resources.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End
        End If
        If My.Application.CommandLineArgs.Count > 2 Then
            B2SData.SwitchPulsePipeName = My.Application.CommandLineArgs(2).ToString()
            B2SData.StartPhysicsLauncherBridge(B2SData.SwitchPulsePipeName & "_Launcher")
        End If

        ' get the game name
        'B2SSettings.GameName = "bguns_l8"
        'B2SSettings.GameName = "closeenc"
        'B2SSettings.B2SName = "Baseball"
        'B2SSettings.B2SName = "Spider-Man(Stern 2007) alt full dmdON127"
        'B2SSettings.GameName = "smanve_101"
        'B2SData.TableFileName = "Spider-Man(Stern 2007) alt full dmdON127"

        ' Westworld 2016-18-11 - TableFileName is empty in some cases when launched via PinballX, we use GameName as alternativ
        If String.IsNullOrEmpty(B2SData.TableFileName) Then
            B2SData.TableFileName = B2SSettings.GameName
        End If

        If B2SSettings.CPUAffinityMask > 0 Then
            Dim Proc = Process.GetCurrentProcess
            Proc.ProcessorAffinity = B2SSettings.CPUAffinityMask
        End If
#Else
        Me.TopMost = True
#End If

        B2SScreen = New B2SScreen()
        ' load settings
        B2SSettings.Load()
        ' get B2S xml and start
        Try
            LoadB2SData()
            B2SScreen.ReadB2SSettingsFromFile()
        Catch ex As Exception
#If B2S = "DLL" Then
            ' Server.vb catches this, shows the same startup error and closes the
            ' backglass cleanly (a Stop statement here breaks into a debugger).
            Throw
#Else
            If B2SSettings.ShowStartupError Then
                MessageBox.Show(ex.Message, My.Resources.AppTitle, Windows.Forms.MessageBoxButtons.OK, Windows.Forms.MessageBoxIcon.Error)
            End If
            End
#End If
        End Try
        ' initialize screen settings

        InitB2SScreen()

        ' Dynamic front lights must be active before untriggered motion paths start
        ' during ResizeSomeImages; otherwise an initially-on light misses the first
        ' two seconds of a moving snippet while normal startup lights are delayed.
        ShowStartupDynamicFrontLights()

        ' resize images
        ResizeSomeImages()

        ' show snippits
        ShowStartupSnippits()

        ' create 'image on' timer and start it
        startupTimer = New Timer()
        startupTimer.Interval = 2000
        AddHandler startupTimer.Tick, AddressOf StartupTimer_Tick
        startupTimer.Start()

#If B2S = "EXE" Then

        ' create 'table is still running' timer
        tableTimer = New Timer
        tableTimer.Interval = 207
        AddHandler tableTimer.Tick, AddressOf TableTimer_Tick

        ' create B2S data timer
        B2STimer = New Timer
        B2STimer.Interval = 13
        AddHandler B2STimer.Tick, AddressOf B2STimer_Tick
#End If

        ' create rotation timer
        rotateTimer = New Timer
        If rotateTimerInterval > 0 Then
            rotateTimer.Interval = rotateTimerInterval
        End If
        AddHandler rotateTimer.Tick, AddressOf RotateTimer_Tick

    End Sub
#If B2S = "DLL" Then
    Public Sub New(ByVal doNotLoadBackglassData As Boolean)

        InitializeComponent()

        ' set some styles
        Me.SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.OptimizedDoubleBuffer, True)
        Me.DoubleBuffered = True

        ' set key peview to allow some key reaction
        Me.KeyPreview = True

        ' initialize screen settings
        InitB2SScreen()

        ' clear some statistics data
        B2SStatistics.ClearAll()

        ' create sniffer control for lamps
        snifferLamps = New B2SSnifferPanel
        snifferLamps.Location = New Point(5, 5)
        snifferLamps.Size = New Size(Me.Width / 2 - 13, Me.Height / 3 * 2)
        snifferLamps.OnOffMode = True
        snifferLamps.Data = B2SStatistics.LampsStats
        snifferLamps.Text = "Lam."
        Me.Controls.Add(snifferLamps)
        ' create sniffer control for solenoids
        snifferSolenoids = New B2SSnifferPanel
        snifferSolenoids.Location = New Point(Me.Width / 2 - 2, 5)
        snifferSolenoids.Size = New Size(Me.Width / 2 - 13, Me.Height / 3 * 2)
        snifferSolenoids.OnOffMode = True
        snifferSolenoids.Data = B2SStatistics.SolenoidsStats
        snifferSolenoids.Text = "Sol."
        Me.Controls.Add(snifferSolenoids)
        ' create sniffer control for gi strings
        snifferGIStrings = New B2SSnifferPanel
        snifferGIStrings.Location = New Point(5, Me.Height / 3 * 2 + 10)
        snifferGIStrings.Size = New Size(Me.Width - 20, Me.Height / 3 - 45)
        snifferGIStrings.OnOffMode = False
        snifferGIStrings.Data = B2SStatistics.GIStringsStats
        snifferGIStrings.Rows = 5
        snifferGIStrings.Text = "GI"
        Me.Controls.Add(snifferGIStrings)
        ' create check box
        chkSniffer = New CheckBox()
        chkSniffer.Location = New Point(20, Me.Height - 30)
        chkSniffer.AutoSize = True
        chkSniffer.Text = "Show statistics backglass after restart"
        chkSniffer.Checked = True
        AddHandler chkSniffer.CheckedChanged, AddressOf chkSniffer_CheckedChanged
        Me.Controls.Add(chkSniffer)

        ' create sniffer timer
        snifferTimer = New Timer()
        snifferTimer.Interval = snifferTimerInterval
        AddHandler snifferTimer.Tick, AddressOf SnifferTimer_Tick
        snifferTimer.Start()

    End Sub
#End If

    Private Sub formBackglass_Shown(sender As Object, e As System.EventArgs) Handles Me.Shown

        B2SData.ResolvePivotAttachments()
        For Each pivot As B2SPictureBox In B2SData.StartupPivotPictures
            pivot.SetPivotTriggerState(True)
        Next

#If B2S = "EXE" Then
        If Not B2SSettings.FormToFront Then
            Me.SendToBack()
        End If
        SetFocusToVPPlayer()
#Else
        If Not B2SSettings.FormToFront Then
            Me.SendToBack()
        Else
            Dim StoreTopMost As Boolean = Me.TopMost

            Me.TopMost = True
            Me.BringToFront()
            SetFocusToVPPlayer()
            Me.TopMost = StoreTopMost
        End If
#End If

    End Sub

    Private Sub formBackglass_FormClosing(sender As Object, e As System.Windows.Forms.FormClosingEventArgs) Handles Me.FormClosing

        On Error Resume Next
        If rotateTimer IsNot Nothing Then rotateTimer.Stop()
        If startupTimer IsNot Nothing Then startupTimer.Stop()

#If B2S = "DLL" Then
        ' stop all timers as DLL
        If snifferTimer IsNot Nothing Then snifferTimer.Stop()
#Else
        ' stop all timers as EXE
        If tableTimer IsNot Nothing Then tableTimer.Stop()
        If B2STimer IsNot Nothing Then B2STimer.Stop()
#End If
        ' unload DMD form stuff
        If formDMD IsNot Nothing Then
            formDMD.Close()
            formDMD.Dispose()
        End If

        If B2SScreen.formbackground IsNot Nothing Then
            B2SScreen.formbackground.Close()
            B2SScreen.formbackground.Dispose()
        End If

        ' unload mode form
        If formMode IsNot Nothing Then
            formMode.Close()
            formMode.Dispose()
        End If

        ' unload backglass form stuff
        For Each picbox As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
            If picbox.Value IsNot Nothing Then
                If picbox.Value.BackgroundImage IsNot Nothing Then
                    picbox.Value.BackgroundImage.Dispose()
                    picbox.Value.BackgroundImage = Nothing
                End If
                If picbox.Value.OffImage IsNot Nothing Then
                    picbox.Value.OffImage.Dispose()
                    picbox.Value.OffImage = Nothing
                End If
                picbox.Value.Dispose()
            End If
        Next
        For Each led As KeyValuePair(Of String, Dream7Display) In B2SData.LEDDisplays
            led.Value.Dispose()
        Next
        For Each led As KeyValuePair(Of String, B2SLEDBox) In B2SData.LEDs
            led.Value.Dispose()
        Next
        For Each reel As KeyValuePair(Of String, B2SReelBox) In B2SData.Reels
            reel.Value.Dispose()
        Next
        If TopLightImage4Authentic IsNot Nothing Then
            TopLightImage4Authentic.Dispose()
            TopLightImage4Authentic = Nothing
        End If
        If TopLightImage4Fantasy IsNot Nothing Then
            TopLightImage4Fantasy.Dispose()
            TopLightImage4Fantasy = Nothing
        End If
        If SecondLightImage4Authentic IsNot Nothing Then
            SecondLightImage4Authentic.Dispose()
            SecondLightImage4Authentic = Nothing
        End If
        If SecondLightImage4Fantasy IsNot Nothing Then
            SecondLightImage4Fantasy.Dispose()
            SecondLightImage4Fantasy = Nothing
        End If
        If TopAndSecondLightImage4Authentic IsNot Nothing Then
            TopAndSecondLightImage4Authentic.Dispose()
            TopAndSecondLightImage4Authentic = Nothing
        End If
        If TopAndSecondLightImage4Fantasy IsNot Nothing Then
            TopAndSecondLightImage4Fantasy.Dispose()
            TopAndSecondLightImage4Fantasy = Nothing
        End If
        If DarkImage4Authentic IsNot Nothing Then
            DarkImage4Authentic.Dispose()
            DarkImage4Authentic = Nothing
        End If
        If DarkImage4Fantasy IsNot Nothing Then
            DarkImage4Fantasy.Dispose()
            DarkImage4Fantasy = Nothing
        End If
        If BackgroundImage IsNot Nothing Then
            BackgroundImage.Dispose()
            BackgroundImage = Nothing
        End If
        For Each tiles As Generic.List(Of SparseImageTile) In sparseImageTiles.Values
            For Each tile As SparseImageTile In tiles
                tile.Image.Dispose()
            Next
        Next
        staticPhysicsImages.Dispose()
        ReleaseRenderCaches()
        sparseImageTiles.Clear()
        denseImages.Clear()

        ' stop all animations
        StopAllAnimations()

        ' clean up some classes
        B2SData.ClearAll()
        B2SSettings.ClearAll()
        B2SStatistics.ClearAll()

    End Sub
    Private Sub formBackglass_Disposed(sender As Object, e As System.EventArgs) Handles Me.Disposed

        On Error Resume Next

        If rotateTimer IsNot Nothing Then RemoveHandler rotateTimer.Tick, AddressOf RotateTimer_Tick

        If startupTimer IsNot Nothing Then RemoveHandler startupTimer.Tick, AddressOf StartupTimer_Tick
#If B2S = "DLL" Then
        If snifferTimer IsNot Nothing Then RemoveHandler snifferTimer.Tick, AddressOf SnifferTimer_Tick
#Else
        If tableTimer IsNot Nothing Then RemoveHandler tableTimer.Tick, AddressOf TableTimer_Tick
        If B2STimer IsNot Nothing Then RemoveHandler B2STimer.Tick, AddressOf B2STimer_Tick
#End If

    End Sub
#End Region

#Region "painting"

    Private lastPaintError As String = Nothing

    Protected Overrides Sub OnPaint(e As System.Windows.Forms.PaintEventArgs)
        'If B2sSettings.HideBackglass Then hide this form
        If B2SSettings.HideB2SBackglass Then
            Me.Hide()
            Return
        End If
#If B2S = "DLL" Then
        If B2SStatistics.LogStatistics Then
            ' invalidate the statistics controls
            DrawSniffer()

            Return
        End If
#End If
        ' some rendering hints
        e.Graphics.PageUnit = GraphicsUnit.Pixel
        e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias

        ' Normal form background painting is intentionally suppressed below.
        ' Paint the B2S Pro opt-in backing here so transparent canvas pixels
        ' composite over the neutral backing instead of the native black surface.
        If b2sProTransparentCanvasBacking.HasValue Then
            Dim backingState As Drawing2D.GraphicsState = e.Graphics.Save()
            e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.None
            Using backingBrush As New SolidBrush(b2sProTransparentCanvasBacking.Value)
                e.Graphics.FillRectangle(backingBrush, e.ClipRectangle)
            End Using
            e.Graphics.Restore(backingState)
        End If

        ' draw background and illumination images
        If Me.BackgroundImage IsNot Nothing Then

            Try
            ' A repaint owns its clip region; release its native handle promptly.
            ReleasePaintRegion()
            If pendingUpdateRegion IsNot Nothing Then
                If B2SData.UnifiedLayerDeck Then
                    currentPaintRegion = pendingUpdateRegion
                    currentPaintRegion.Intersect(e.ClipRectangle)
                Else
                    pendingUpdateRegion.Dispose()
                End If
                pendingUpdateRegion = Nothing
            End If
            Using clip As Region = If(currentPaintRegion IsNot Nothing, currentPaintRegion.Clone(), New Region(e.ClipRectangle))
            For Each ledarea As KeyValuePair(Of String, B2SData.LEDAreaInfo) In B2SData.LEDAreas
                If Not ledarea.Value.IsOnDMD Then
                    clip.Exclude(ledarea.Value.Rect)
                End If
            Next
            e.Graphics.SetClip(clip, If(b2sProTransparentCanvasBacking.HasValue, Drawing2D.CombineMode.Intersect, Drawing2D.CombineMode.Replace))
            End Using

            Dim deck As Generic.List(Of B2SPictureBox) = OrderedIlluminationDeck()
            Dim canvasPosition As Integer = Math.Max(0, Math.Min(deck.Count, B2SData.CanvasLayerPosition))

            ' The same normal image stack is used on both sides. The canvas is
            ' only the fixed card inserted at the saved position.
            ' 3D reel displays: the strips between their digits get the window
            ' overlay at the score's place in the deck (none: unchanged paint).
            Dim reelGaps As Generic.List(Of ReelGapOverlay) = If(B2SData.UnifiedLayerDeck, ReelGapOverlay.Collect(Me), Nothing)
            Dim hasReelGaps As Boolean = reelGaps IsNot Nothing AndAlso reelGaps.Count > 0
            If B2SData.UnifiedLayerDeck Then
                If hasReelGaps Then
                    DrawDeckSegmentWithReelGaps(e, deck.Where(Function(image) image.ZOrder <= B2SData.CanvasLayerPosition).ToList(),
                                                reelGaps.Where(Function(gap) gap.ZOrder <= B2SData.CanvasLayerPosition))
                Else
                    DrawIlluminationDeckSegmentCached(e, deck.Where(Function(image) image.ZOrder <= B2SData.CanvasLayerPosition))
                End If
            Else
                DrawIlluminationDeckSegment(e, deck.Take(canvasPosition))
            End If
            e.Graphics.DrawImage(Me.BackgroundImage, 0, 0)
            If B2SData.UnifiedLayerDeck Then
                If hasReelGaps Then
                    DrawDeckSegmentWithReelGaps(e, deck.Where(Function(image) image.ZOrder > B2SData.CanvasLayerPosition).ToList(),
                                                reelGaps.Where(Function(gap) gap.ZOrder > B2SData.CanvasLayerPosition))
                Else
                    DrawIlluminationDeckSegmentCached(e, deck.Where(Function(image) image.ZOrder > B2SData.CanvasLayerPosition))
                End If
            Else
                DrawIlluminationDeckSegment(e, deck.Skip(canvasPosition))
            End If

            ' Score displays are child controls over the custom-painted canvas.
            ' Repaint them immediately after a full-screen animation frame so a
            ' pending parent redraw cannot temporarily erase their segments.
            ' B2S Pro files only; legacy files keep the original 3.0.11 paint.
            ReleasePaintRegion()
            If B2SData.UnifiedLayerDeck Then RepaintScoreControls(e.ClipRectangle)

            lastPaintError = Nothing
            Catch ex As Exception
                If lastPaintError <> ex.Message Then
                    lastPaintError = ex.Message
                    Diagnostics.Trace.TraceError("B2S backglass paint failed: " & ex.ToString())
                End If
            Finally
                ' Never leave a paint's update region behind after an exception.
                ReleasePaintRegion()
            End Try

        End If
    End Sub

    Private Function OrderedIlluminationDeck() As Generic.List(Of B2SPictureBox)
        Dim result As New Generic.List(Of B2SPictureBox)()
        Dim added As New Generic.HashSet(Of B2SPictureBox)()

        If Not B2SData.UseZOrder Then
            For Each entry As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
                If entry.Value IsNot Nothing AndAlso added.Add(entry.Value) Then result.Add(entry.Value)
            Next
            Return result
        End If

        For Each entry As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
            If entry.Value IsNot Nothing AndAlso entry.Value.ZOrder = 0 AndAlso added.Add(entry.Value) Then result.Add(entry.Value)
        Next
        For Each ordered As KeyValuePair(Of Integer, B2SPictureBox()) In B2SData.ZOrderImages
            For Each image As B2SPictureBox In ordered.Value
                If image IsNot Nothing AndAlso added.Add(image) Then result.Add(image)
            Next
        Next
        Return result
    End Function

    Private Sub RepaintScoreControls(ByVal clipRectangle As Rectangle)
        For Each display As KeyValuePair(Of String, Dream7Display) In B2SData.LEDDisplays
            If display.Value.Parent Is Me AndAlso display.Value.Visible AndAlso clipRectangle.IntersectsWith(display.Value.Bounds) Then
                display.Value.Invalidate()
                display.Value.Update()
            End If
        Next
        For Each led As KeyValuePair(Of String, B2SLEDBox) In B2SData.LEDs
            If led.Value.Parent Is Me AndAlso led.Value.Visible AndAlso clipRectangle.IntersectsWith(led.Value.Bounds) Then
                led.Value.Invalidate()
                led.Value.Update()
            End If
        Next
        For Each reel As KeyValuePair(Of String, B2SReelBox) In B2SData.Reels
            If reel.Value.Parent Is Me AndAlso reel.Value.Visible AndAlso clipRectangle.IntersectsWith(reel.Value.Bounds) Then
                reel.Value.Invalidate()
                reel.Value.Update()
            End If
        Next
    End Sub

    Private Sub DrawUnifiedLayersAboveScore(ByVal scoreControl As Control, ByVal scoreZOrder As Integer, ByVal e As PaintEventArgs)
        ' Scores on the DMD window use the DMD deck and the DMD image.
        If formDMD IsNot Nothing AndAlso scoreControl IsNot Nothing AndAlso scoreControl.Parent Is formDMD Then
            formDMD.DrawUnifiedLayersAboveScore(scoreControl, scoreZOrder, e)
            Return
        End If
        If Not B2SData.UnifiedLayerDeck OrElse scoreControl Is Nothing OrElse scoreControl.Parent IsNot Me OrElse Me.BackgroundImage Is Nothing Then Return
        Dim state As Drawing2D.GraphicsState = e.Graphics.Save()
        Try
            e.Graphics.CompositingMode = Drawing2D.CompositingMode.SourceOver
            e.Graphics.ResetTransform()
            e.Graphics.TranslateTransform(-scoreControl.Left, -scoreControl.Top)
            e.Graphics.SetClip(scoreControl.Bounds, Drawing2D.CombineMode.Replace)
            Using overlayArgs As New PaintEventArgs(e.Graphics, scoreControl.Bounds)
                Dim deck As Generic.List(Of B2SPictureBox) = OrderedIlluminationDeck()
                Dim canvasRank As Integer = Math.Max(0, B2SData.CanvasLayerPosition)
                DrawIlluminationDeckSegment(overlayArgs, deck.Where(Function(image) image.ZOrder > scoreZOrder AndAlso image.ZOrder <= canvasRank))
                If scoreZOrder <= canvasRank Then e.Graphics.DrawImage(Me.BackgroundImage, 0, 0)
                DrawIlluminationDeckSegment(overlayArgs, deck.Where(Function(image) image.ZOrder > Math.Max(scoreZOrder, canvasRank)))
            End Using
        Finally
            e.Graphics.Restore(state)
        End Try
    End Sub

    ' B2S Pro "Digits only" reel: everything behind the score, painted into its
    ' window before the see-through digit (the mirror of DrawUnifiedLayersAboveScore).
    Private Sub DrawUnifiedLayersBelowScore(ByVal scoreControl As Control, ByVal scoreZOrder As Integer, ByVal e As PaintEventArgs)
        If formDMD IsNot Nothing AndAlso scoreControl IsNot Nothing AndAlso scoreControl.Parent Is formDMD Then
            formDMD.DrawUnifiedLayersBelowScore(scoreControl, scoreZOrder, e)
            Return
        End If
        If Not B2SData.UnifiedLayerDeck OrElse scoreControl Is Nothing OrElse scoreControl.Parent IsNot Me OrElse Me.BackgroundImage Is Nothing Then Return
        Dim state As Drawing2D.GraphicsState = e.Graphics.Save()
        Try
            e.Graphics.CompositingMode = Drawing2D.CompositingMode.SourceOver
            e.Graphics.ResetTransform()
            e.Graphics.TranslateTransform(-scoreControl.Left, -scoreControl.Top)
            e.Graphics.SetClip(scoreControl.Bounds, Drawing2D.CombineMode.Replace)
            If b2sProTransparentCanvasBacking.HasValue Then
                Using backingBrush As New SolidBrush(b2sProTransparentCanvasBacking.Value)
                    e.Graphics.FillRectangle(backingBrush, scoreControl.Bounds)
                End Using
            End If
            Using underlayArgs As New PaintEventArgs(e.Graphics, scoreControl.Bounds)
                Dim deck As Generic.List(Of B2SPictureBox) = OrderedIlluminationDeck()
                Dim canvasRank As Integer = Math.Max(0, B2SData.CanvasLayerPosition)
                DrawIlluminationDeckSegment(underlayArgs, deck.Where(Function(image) image.ZOrder < scoreZOrder AndAlso image.ZOrder <= canvasRank))
                If scoreZOrder > canvasRank Then e.Graphics.DrawImage(Me.BackgroundImage, 0, 0)
                DrawIlluminationDeckSegment(underlayArgs, deck.Where(Function(image) image.ZOrder > canvasRank AndAlso image.ZOrder < scoreZOrder))
            End Using
        Finally
            e.Graphics.Restore(state)
        End Try
    End Sub

    Private Sub ApplyUnifiedScoreControlOrder()
        If Not B2SData.UnifiedLayerDeck Then Return
        Dim controls As New Generic.List(Of Control)()
        For Each display As Dream7Display In B2SData.LEDDisplays.Values
            If display.Parent Is Me Then controls.Add(display)
        Next
        For Each led As B2SLEDBox In B2SData.LEDs.Values
            If led.Parent Is Me Then controls.Add(led)
        Next
        For Each reel As B2SReelBox In B2SData.Reels.Values
            If reel.Parent Is Me Then controls.Add(reel)
        Next
        controls.Sort(Function(left, right) UnifiedScoreZOrder(left).CompareTo(UnifiedScoreZOrder(right)))
        For Each control As Control In controls
            control.BringToFront()
        Next
    End Sub

    Private Function UnifiedScoreZOrder(ByVal control As Control) As Integer
        If TypeOf control Is Dream7Display Then Return DirectCast(control, Dream7Display).UnifiedLayerZOrder
        If TypeOf control Is B2SLEDBox Then Return DirectCast(control, B2SLEDBox).UnifiedLayerZOrder
        If TypeOf control Is B2SReelBox Then Return DirectCast(control, B2SReelBox).UnifiedLayerZOrder
        Return 0
    End Function

    Private Sub DrawIlluminationDeckSegment(ByVal e As PaintEventArgs,
                                            ByVal items As IEnumerable(Of B2SPictureBox))
        ' Preserve the proven front renderer exactly on both sides of the canvas.
        For Each image As B2SPictureBox In items
            If image.DynamicFrontLighting AndAlso image.DynamicFrontShowLight AndAlso
               Not image.SeparateLightLayer AndAlso Not image.IsImageSnippit Then
                DrawImage(e, image, True)
            End If
        Next
        For Each image As B2SPictureBox In items
            DrawImage(e, image)
        Next
    End Sub

    ' B2S Pro files: consecutive still snippets are composed once into one
    ' picture and reused, so a rotating snippet below them does not redraw each
    ' one every frame. The picture is rebuilt whenever any of them changes
    ' (visibility, image, position, ROM state); a run that keeps changing is
    ' drawn directly instead.
    Private NotInheritable Class StaticRunCache
        Public Key As Object()
        Public Image As Bitmap
        Public Bounds As Rectangle
    End Class
    Private NotInheritable Class StaticRunState
        Public ReadOnly Variants As New Generic.List(Of StaticRunCache)()
        Public ReadOnly BuildTimes As New Generic.Queue(Of Long)()
        Public BypassUntil As Long
    End Class
    Private ReadOnly staticRunStates As New Generic.Dictionary(Of String, StaticRunState)()
    Private ReadOnly staticRunClock As Diagnostics.Stopwatch = Diagnostics.Stopwatch.StartNew()

    Private Shared Function IsStaticRunCandidate(ByVal picbox As B2SPictureBox) As Boolean
        Return picbox IsNot Nothing AndAlso picbox.IsImageSnippit AndAlso Not picbox.NativeRotation AndAlso
               Not picbox.MotionPathRollEnabled AndAlso Not picbox.IsMotionPathSourceSeparate AndAlso
               Not picbox.HasSparseAnimationFrame AndAlso picbox.PhysicsSelectionMaskAlpha Is Nothing AndAlso
               Not picbox.DynamicFrontLighting AndAlso Not B2SData.HasPhysicsBalls AndAlso Not picbox.HasPathAnim AndAlso
               Not picbox.IsPathMagnetRider
    End Function

    ' The same visibility rules DrawImage applies, without the repaint-area test.
    Private Function WouldDrawIgnoringClip(ByVal picbox As B2SPictureBox) As Boolean
        Dim drawme As Boolean = Not B2SSettings.AllOut AndAlso Not picbox.IsDisposed AndAlso picbox.Visible AndAlso
                                Not PicturePaintBounds(picbox).IsEmpty
        If drawme AndAlso picbox.RomID <> 0 AndAlso Not picbox.SetThruAnimation Then
            drawme = (picbox.RomID <> TopRomID OrElse picbox.RomIDType <> TopRomIDType OrElse picbox.RomInverted <> TopRomInverted) AndAlso (picbox.RomID <> SecondRomID OrElse picbox.RomIDType <> SecondRomIDType OrElse picbox.RomInverted <> SecondRomInverted)
        End If
        If drawme AndAlso B2SData.DualBackglass Then
            drawme = (picbox.DualMode = B2SData.eDualMode.Both OrElse picbox.DualMode = B2SSettings.CurrentDualMode)
        End If
        Return drawme
    End Function

    ' One deck segment with the reel gap overlays inserted at their scores'
    ' places: the items up to each gap's rank, the gap, then the rest. The
    ' dynamic front-light pass still covers the whole segment first.
    Private Sub DrawDeckSegmentWithReelGaps(ByVal e As PaintEventArgs,
                                            ByVal items As Generic.List(Of B2SPictureBox),
                                            ByVal gaps As IEnumerable(Of ReelGapOverlay))
        Dim gapList As New Generic.List(Of ReelGapOverlay)(gaps)
        If gapList.Count = 0 Then
            DrawIlluminationDeckSegmentCached(e, items)
            Return
        End If
        For Each image As B2SPictureBox In items
            If image.DynamicFrontLighting AndAlso image.DynamicFrontShowLight AndAlso
               Not image.SeparateLightLayer AndAlso Not image.IsImageSnippit Then
                DrawImage(e, image, True)
            End If
        Next
        Dim start As Integer = 0
        For Each gap As ReelGapOverlay In gapList
            Dim finish As Integer = start
            While finish < items.Count AndAlso items(finish).ZOrder <= gap.ZOrder
                finish += 1
            End While
            DrawIlluminationDeckSegmentCached(e, items.GetRange(start, finish - start), False)
            gap.Draw(e.Graphics)
            start = finish
        Next
        DrawIlluminationDeckSegmentCached(e, items.GetRange(start, items.Count - start), False)
    End Sub

    Private Sub DrawIlluminationDeckSegmentCached(ByVal e As PaintEventArgs,
                                                  ByVal items As IEnumerable(Of B2SPictureBox),
                                                  Optional ByVal frontLightPass As Boolean = True)
        Dim list As New Generic.List(Of B2SPictureBox)(items)
        If frontLightPass Then
            For Each image As B2SPictureBox In list
                If image.DynamicFrontLighting AndAlso image.DynamicFrontShowLight AndAlso
                   Not image.SeparateLightLayer AndAlso Not image.IsImageSnippit Then
                    DrawImage(e, image, True)
                End If
            Next
        End If
        Dim index As Integer = 0
        While index < list.Count
            Dim runEnd As Integer = index
            While runEnd < list.Count AndAlso IsStaticRunCandidate(list(runEnd))
                runEnd += 1
            End While
            If runEnd - index >= 2 Then
                DrawStaticRun(e, list.GetRange(index, runEnd - index))
                index = runEnd
            Else
                DrawImage(e, list(index))
                index += 1
            End If
        End While
    End Sub

    Private Sub DrawStaticRun(ByVal e As PaintEventArgs, ByVal run As Generic.List(Of B2SPictureBox))
        Dim runId As String = run(0).Name & "+" & run.Count.ToString()
        Dim state As StaticRunState = Nothing
        If Not staticRunStates.TryGetValue(runId, state) Then
            state = New StaticRunState()
            staticRunStates(runId) = state
        End If
        Dim now As Long = staticRunClock.ElapsedMilliseconds
        If now < state.BypassUntil Then
            For Each picbox As B2SPictureBox In run
                DrawImage(e, picbox)
            Next
            Return
        End If

        Dim key As New Generic.List(Of Object)()
        key.Add(Me.ClientSize) : key.Add(B2SData.IsOffImageVisible) : key.Add(B2SScreen.BackglassCutOff) : key.Add(e.Graphics.DpiX)
        Dim bounds As Rectangle = Rectangle.Empty
        For Each picbox As B2SPictureBox In run
            Dim drawme As Boolean = WouldDrawIgnoringClip(picbox)
            key.Add(picbox) : key.Add(drawme) : key.Add(picbox.BackgroundImage) : key.Add(picbox.OffImage)
            key.Add(picbox.RectangleF) : key.Add(picbox.VisualArtworkBounds)
            If drawme Then bounds = If(bounds.IsEmpty, PicturePaintBounds(picbox), Rectangle.Union(bounds, PicturePaintBounds(picbox)))
        Next
        Dim keyArray As Object() = key.ToArray()

        Dim hit As StaticRunCache = Nothing
        For Each cached As StaticRunCache In state.Variants
            If cached.Key.Length <> keyArray.Length Then Continue For
            Dim same As Boolean = True
            For k As Integer = 0 To keyArray.Length - 1
                If Not Object.Equals(cached.Key(k), keyArray(k)) Then
                    same = False
                    Exit For
                End If
            Next
            If same Then
                hit = cached
                Exit For
            End If
        Next

        If hit Is Nothing Then
            ' A run that keeps changing (moving or rapidly switching snippets)
            ' gains nothing from a cache; draw it directly for a while.
            state.BuildTimes.Enqueue(now)
            While state.BuildTimes.Count > 0 AndAlso now - state.BuildTimes.Peek() > 2000
                state.BuildTimes.Dequeue()
            End While
            If state.BuildTimes.Count > 6 Then
                state.BypassUntil = now + 5000
                state.BuildTimes.Clear()
                For Each cached As StaticRunCache In state.Variants
                    If cached.Image IsNot Nothing Then cached.Image.Dispose()
                Next
                state.Variants.Clear()
                For Each picbox As B2SPictureBox In run
                    DrawImage(e, picbox)
                Next
                Return
            End If

            hit = New StaticRunCache() With {.Key = keyArray, .Bounds = bounds}
            If Not bounds.IsEmpty Then
                hit.Image = New Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb)
                hit.Image.SetResolution(e.Graphics.DpiX, e.Graphics.DpiY)
                Dim savedRegion As Region = currentPaintRegion
                currentPaintRegion = Nothing
                Try
                    Using g As Graphics = Graphics.FromImage(hit.Image)
                        g.Clear(Color.Transparent)
                        g.PageUnit = GraphicsUnit.Pixel
                        g.SmoothingMode = e.Graphics.SmoothingMode
                        g.TranslateTransform(-bounds.X, -bounds.Y)
                        Using runArgs As New PaintEventArgs(g, bounds)
                            For Each picbox As B2SPictureBox In run
                                DrawImage(runArgs, picbox)
                            Next
                        End Using
                    End Using
                Finally
                    currentPaintRegion = savedRegion
                End Try
            End If
            state.Variants.Insert(0, hit)
            While state.Variants.Count > 4
                Dim oldest As StaticRunCache = state.Variants(state.Variants.Count - 1)
                If oldest.Image IsNot Nothing Then oldest.Image.Dispose()
                state.Variants.RemoveAt(state.Variants.Count - 1)
            End While
        End If

        If hit.Image Is Nothing Then Return
        Dim area As Rectangle = Rectangle.Intersect(hit.Bounds, e.ClipRectangle)
        If area.IsEmpty OrElse (currentPaintRegion IsNot Nothing AndAlso Not currentPaintRegion.IsVisible(area)) Then Return
        Dim graphicsState As Drawing2D.GraphicsState = e.Graphics.Save()
        e.Graphics.InterpolationMode = Drawing2D.InterpolationMode.NearestNeighbor
        e.Graphics.PixelOffsetMode = Drawing2D.PixelOffsetMode.Half
        e.Graphics.CompositingMode = Drawing2D.CompositingMode.SourceOver
        e.Graphics.DrawImage(hit.Image, area, area.X - hit.Bounds.X, area.Y - hit.Bounds.Y, area.Width, area.Height, GraphicsUnit.Pixel)
        e.Graphics.Restore(graphicsState)
    End Sub

    Protected Overrides Sub OnPaintBackground(e As System.Windows.Forms.PaintEventArgs)

        ' maybe no background painting here
        If B2SStatistics.LogStatistics Then
            MyBase.OnPaintBackground(e)
        End If

    End Sub

    Private Sub DrawImage(e As System.Windows.Forms.PaintEventArgs, picbox As B2SPictureBox,
                          Optional ByVal drawingDynamicFrontBase As Boolean = False)

        If picbox IsNot Nothing Then

            DrawPersistentMotionPathSource(e, picbox)

            Dim paintBounds As Rectangle = PicturePaintBounds(picbox)
            Dim drawme As Boolean = (Not B2SSettings.AllOut AndAlso picbox IsNot Nothing AndAlso Not picbox.IsDisposed AndAlso picbox.Visible AndAlso e.ClipRectangle.IntersectsWith(paintBounds) AndAlso (currentPaintRegion Is Nothing OrElse currentPaintRegion.IsVisible(paintBounds)))
            Dim snippetCutOffState As Drawing2D.GraphicsState = Nothing
            If drawme AndAlso B2SScreen.BackglassCutOff <> Nothing Then
                ' Only backglasses from the current Designer (UnifiedLayerDeck) clip
                ' snippets at the grill; legacy files keep the 3.0.11 all-or-nothing check.
                If picbox.IsImageSnippit AndAlso B2SData.UnifiedLayerDeck Then
                    ' A transparent snippet margin may overlap the grill even when
                    ' its artwork does not. Clip that margin at the grill boundary;
                    ' do not suppress the complete snippet.
                    snippetCutOffState = e.Graphics.Save()
                    e.Graphics.ExcludeClip(B2SScreen.BackglassCutOff)
                Else
                    drawme = Not B2SScreen.BackglassCutOff.IntersectsWith(paintBounds)
                End If
            End If
            If drawme AndAlso picbox.RomID <> 0 AndAlso Not picbox.SetThruAnimation Then
                drawme = (picbox.RomID <> TopRomID OrElse picbox.RomIDType <> TopRomIDType OrElse picbox.RomInverted <> TopRomInverted) AndAlso (picbox.RomID <> SecondRomID OrElse picbox.RomIDType <> SecondRomIDType OrElse picbox.RomInverted <> SecondRomInverted)
            End If
            If drawme AndAlso B2SData.DualBackglass Then
                drawme = (picbox.DualMode = B2SData.eDualMode.Both OrElse picbox.DualMode = B2SSettings.CurrentDualMode)
            End If

            ' maybe write a drawing log
            If B2SSettings.IsPaintingLogOn AndAlso Not String.IsNullOrEmpty(B2SSettings.LogPath) Then
                ' write to log file
                On Error Resume Next
                Dim log As IO.StreamWriter = New IO.StreamWriter(IO.Path.Combine(B2SSettings.LogPath, "Drawing.txt"), True)
                log.WriteLine(DateTime.Now & ": " & picbox.Name & ", Visible=" & picbox.Visible.ToString() & ", DrawMe=" & drawme.ToString() & ", Rect=" & Rectangle.Round(picbox.RectangleF).ToString())
                log.Flush()
                log.Close()
            End If

            If drawme Then
                If drawingDynamicFrontBase Then
                    If picbox.BackgroundImage IsNot Nothing Then
                        Dim tiles As Generic.List(Of SparseImageTile) = GetSparseImageTiles(picbox.BackgroundImage)
                        If tiles Is Nothing Then
                            e.Graphics.DrawImage(picbox.BackgroundImage, picbox.RectangleF.Location)
                        Else
                            For Each tile As SparseImageTile In tiles
                                e.Graphics.DrawImageUnscaled(tile.Image,
                                    CInt(picbox.RectangleF.Left) + tile.Offset.X,
                                    CInt(picbox.RectangleF.Top) + tile.Offset.Y)
                            Next
                        End If
                    End If
                    If snippetCutOffState IsNot Nothing Then e.Graphics.Restore(snippetCutOffState)
                    Return
                End If
                If picbox.DynamicFrontLighting AndAlso picbox.DynamicFrontLightField IsNot Nothing AndAlso Not picbox.IsImageSnippit Then
                    If picbox.SeparateLightLayer AndAlso picbox.BackgroundImage IsNot Nothing Then
                        Dim tiles As Generic.List(Of SparseImageTile) = GetSparseImageTiles(picbox.BackgroundImage)
                        If tiles Is Nothing Then
                            e.Graphics.DrawImage(picbox.BackgroundImage, picbox.RectangleF.Location)
                        Else
                            For Each tile As SparseImageTile In tiles
                                e.Graphics.DrawImageUnscaled(tile.Image,
                                    CInt(picbox.RectangleF.Left) + tile.Offset.X,
                                    CInt(picbox.RectangleF.Top) + tile.Offset.Y)
                            Next
                        End If
                    End If
                    DrawDynamicFrontLight(e.Graphics, picbox)
                    Return
                End If
                If picbox.HasSparseAnimationFrame Then
                    DrawSparseInfinityFrame(e.Graphics, picbox, e.ClipRectangle)
                    If snippetCutOffState IsNot Nothing Then e.Graphics.Restore(snippetCutOffState)
                    Return
                End If
                Dim drawImage As Image = picbox.BackgroundImage
                If B2SData.OnAndOffImage Then
                    If B2SData.IsOffImageVisible AndAlso picbox.OffImage IsNot Nothing Then
                        drawImage = picbox.OffImage
                    End If
                End If
                If drawImage IsNot Nothing AndAlso picbox.PhysicsSelectionMaskAlpha IsNot Nothing Then
                    Dim frameBounds As Rectangle
                    Using frame As Bitmap = CreatePhysicsMaskedFrame(picbox, drawImage, frameBounds)
                        e.Graphics.DrawImageUnscaled(frame, frameBounds.Location)
                    End Using
                ElseIf drawImage IsNot Nothing AndAlso picbox.NativeRotation AndAlso UsesSharedRotationFrame(picbox) Then
                    DrawSharedRotationFrame(e, picbox, drawImage)
                ElseIf drawImage IsNot Nothing AndAlso (picbox.NativeRotation OrElse picbox.MotionPathRollEnabled) Then
                    Dim state As Drawing2D.GraphicsState = e.Graphics.Save()
                    e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.HighSpeed
                    e.Graphics.InterpolationMode = Drawing2D.InterpolationMode.Bilinear
                    e.Graphics.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighSpeed
                    Dim visualBounds As RectangleF = picbox.VisualArtworkBounds
                    Dim destination As PointF() = If(picbox.NativeRotation,
                                                     NativeRotationDestinationPoints(picbox, visualBounds),
                                                     BallRollDestinationPoints(visualBounds, picbox.VisualRotationAngle))
                    e.Graphics.DrawImage(drawImage, destination,
                                         New RectangleF(0, 0, drawImage.Width, drawImage.Height),
                                         GraphicsUnit.Pixel)
                    e.Graphics.Restore(state)
                ElseIf drawImage IsNot Nothing AndAlso picbox.PathAnimTransformed Then
                    ' Path Animation snippet turned to follow its path.
                    DrawTurnedPathSnippet(e.Graphics, picbox, drawImage, PointF.Empty)
                ElseIf drawImage IsNot Nothing AndAlso picbox.HasFullResolutionSnippet Then
                    DrawFullResolutionSnippet(e.Graphics, picbox, drawImage)
                ElseIf drawImage IsNot Nothing AndAlso picbox.PreservePhysicsArtworkAspect Then
                    e.Graphics.DrawImage(drawImage, picbox.VisualArtworkBounds)
                ElseIf drawImage IsNot Nothing Then
                    If B2SData.HasPhysicsBalls AndAlso staticPhysicsImages.Draw(e.Graphics, drawImage, picbox.RectangleF.Location) Then
                        If snippetCutOffState IsNot Nothing Then e.Graphics.Restore(snippetCutOffState)
                        Return
                    End If
                    Dim tiles As Generic.List(Of SparseImageTile) = GetSparseImageTiles(drawImage)
                    If tiles Is Nothing Then
                        e.Graphics.DrawImage(drawImage, picbox.RectangleF.Location)
                    Else
                        For Each tile As SparseImageTile In tiles
                            e.Graphics.DrawImageUnscaled(tile.Image,
                                CInt(picbox.RectangleF.Left) + tile.Offset.X,
                                CInt(picbox.RectangleF.Top) + tile.Offset.Y)
                        Next
                    End If
                End If
            End If
            If snippetCutOffState IsNot Nothing Then e.Graphics.Restore(snippetCutOffState)

        End If

    End Sub

    ' B2S Pro full-resolution snippets keep their source pixels and are shown
    ' with HighQualityBicubic. Resampling the full-size source on every
    ' repaint cost ~72 ms per full-canvas overlay, so artwork moved by
    ' B2SSetPos (Nags) ran at 4-5 frames per second. Resample once per source
    ' image, size and sub-pixel phase with the same filter, then draw those
    ' prepared pixels unscaled. Only full-resolution snippets use this path.
    Private Class ScaledSnippetCacheEntry
        Public Source As Image
        Public Size As SizeF
        Public PhaseX As Single
        Public PhaseY As Single
        Public Image As Bitmap
    End Class
    Private ReadOnly scaledSnippetCache As New Generic.Dictionary(Of B2SPictureBox, ScaledSnippetCacheEntry())()

    Private Sub DrawFullResolutionSnippet(ByVal target As Graphics, ByVal picbox As B2SPictureBox, ByVal source As Image)
        Dim bounds As RectangleF = picbox.VisualArtworkBounds
        If bounds.Width <= 0 OrElse bounds.Height <= 0 Then Return
        Dim originX As Single = CSng(Math.Floor(bounds.X))
        Dim originY As Single = CSng(Math.Floor(bounds.Y))
        Dim phaseX As Single = bounds.X - originX
        Dim phaseY As Single = bounds.Y - originY

        Dim entries As ScaledSnippetCacheEntry() = Nothing
        If Not scaledSnippetCache.TryGetValue(picbox, entries) Then
            entries = New ScaledSnippetCacheEntry(1) {}
            scaledSnippetCache(picbox) = entries
        End If
        Dim slot As Integer = -1
        For index As Integer = 0 To entries.Length - 1
            If entries(index) IsNot Nothing AndAlso entries(index).Source Is source Then slot = index : Exit For
        Next
        Dim entry As ScaledSnippetCacheEntry = If(slot >= 0, entries(slot), Nothing)
        If entry Is Nothing OrElse entry.Size <> bounds.Size OrElse entry.PhaseX <> phaseX OrElse entry.PhaseY <> phaseY Then
            If slot < 0 Then
                slot = If(entries(0) Is Nothing, 0, 1)
            End If
            If entries(slot) IsNot Nothing AndAlso entries(slot).Image IsNot Nothing Then entries(slot).Image.Dispose()
            Dim width As Integer = Math.Max(1, CInt(Math.Ceiling(phaseX + bounds.Width)))
            Dim height As Integer = Math.Max(1, CInt(Math.Ceiling(phaseY + bounds.Height)))
            Dim prepared As New Bitmap(width, height, PixelFormat.Format32bppPArgb)
            Using g As Graphics = Graphics.FromImage(prepared)
                g.Clear(Color.Transparent)
                g.PageUnit = GraphicsUnit.Pixel
                g.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic
                g.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighQuality
                g.DrawImage(source, New RectangleF(phaseX, phaseY, bounds.Width, bounds.Height))
            End Using
            entry = New ScaledSnippetCacheEntry() With {.Source = source, .Size = bounds.Size, .PhaseX = phaseX, .PhaseY = phaseY, .Image = prepared}
            entries(slot) = entry
        End If

        Dim state As Drawing2D.GraphicsState = target.Save()
        target.InterpolationMode = Drawing2D.InterpolationMode.NearestNeighbor
        target.PixelOffsetMode = Drawing2D.PixelOffsetMode.Half
        target.DrawImage(entry.Image, New Rectangle(CInt(originX), CInt(originY), entry.Image.Width, entry.Image.Height),
                         0, 0, entry.Image.Width, entry.Image.Height, GraphicsUnit.Pixel)
        target.Restore(state)
    End Sub

    Private Sub DrawDynamicFrontLight(ByVal targetGraphics As Graphics, ByVal light As B2SPictureBox)
        If targetGraphics Is Nothing OrElse light Is Nothing OrElse light.DynamicFrontLightField Is Nothing Then Return
        Dim lightBounds As Rectangle = Rectangle.Round(light.RectangleF)
        If lightBounds.Width <= 0 OrElse lightBounds.Height <= 0 Then Return

        ' B2S Pro: light the snippets from the bottom layer up, and hide each lit
        ' copy wherever a snippet above it covers it (see DrawDynamicLitPicture).
        ' Legacy files keep the original order and drawing.
        Dim covers As Generic.List(Of DynamicLightCover) = Nothing
        Dim candidates As Generic.IEnumerable(Of B2SPictureBox) = B2SData.Illuminations.Values
        If B2SData.UnifiedLayerDeck Then
            covers = DynamicLightCovers(light, lightBounds)
            candidates = B2SData.Illuminations.Values.OrderBy(Function(item) If(item Is Nothing, 0, item.ZOrder)).ToList()
        End If

        For Each snippet As B2SPictureBox In candidates
            If snippet Is Nothing OrElse snippet.IsDisposed OrElse Not snippet.IsImageSnippit OrElse
               Not snippet.Visible OrElse snippet.BackgroundImage Is Nothing OrElse
               snippet.ZOrder >= light.ZOrder Then Continue For
            If light.DynamicFrontTargetSelectionDefined Then
                If Not light.DynamicFrontTargetSnippetIDs.Any(
                    Function(targetID) String.Equals(snippet.Name, "PictureBox" & targetID.ToString(), StringComparison.Ordinal)) Then Continue For
            ElseIf light.DynamicFrontTargetSnippetID > 0 AndAlso
                   Not String.Equals(snippet.Name, "PictureBox" & light.DynamicFrontTargetSnippetID.ToString(), StringComparison.Ordinal) Then
                Continue For
            End If
            If B2SData.DualBackglass AndAlso snippet.DualMode <> B2SData.eDualMode.Both AndAlso
               snippet.DualMode <> B2SSettings.CurrentDualMode Then Continue For

            ' A turned Path Animation snippet reaches past its unturned box; light
            ' the whole area it covers.
            Dim snippetBounds As Rectangle = DynamicLightSnippetBounds(snippet)
            Dim overlap As Rectangle = Rectangle.Intersect(lightBounds, snippetBounds)
            If overlap.Width <= 0 OrElse overlap.Height <= 0 Then Continue For
            ' Skip snippets outside the area being repainted: anything drawn there
            ' is clipped away, so relighting them only costs time.
            If Not targetGraphics.IsVisible(overlap) Then Continue For

            ' A still (or parked) snippet under an unchanged light gives the same
            ' lit picture every time: reuse it instead of relighting each repaint.
            Dim cacheable As Boolean = B2SData.UnifiedLayerDeck AndAlso Not snippet.NativeRotation AndAlso
                                       Not snippet.PathAnimTransformed AndAlso Not snippet.MotionPathRollEnabled
            Dim litKey As String = Nothing
            If cacheable Then
                litKey = DynamicLitKey(light, snippet, lightBounds, snippetBounds, overlap)
                Dim cachedLit As DynamicLitCache = Nothing
                If dynamicLitPictures.TryGetValue(light.Name & "|" & snippet.Name, cachedLit) AndAlso
                   cachedLit.Image Is snippet.BackgroundImage AndAlso cachedLit.Field Is light.DynamicFrontLightField AndAlso
                   String.Equals(cachedLit.Key, litKey, StringComparison.Ordinal) Then
                    DrawDynamicLitPicture(targetGraphics, cachedLit.Lit, overlap, snippet, covers)
                    Continue For
                End If
            End If

            Using sourceCrop As Bitmap = CreateCurrentSnippetCrop(snippet, snippetBounds, overlap)
                If sourceCrop Is Nothing Then Continue For
                Using fieldCrop As Bitmap = GetDynamicFieldCrop(light, snippet, lightBounds, overlap)
                    Dim illuminatedImage As Bitmap
                    ' Path Animation snippets move every frame like native rotation, so
                    ' they use the same pixel-identical, multi-core workspace renderer.
                    If snippet.NativeRotation OrElse snippet.HasPathAnim Then
                        illuminatedImage = DynamicArtworkLighting.RenderWithWorkspace(
                            sourceCrop, fieldCrop, light.DynamicLightExposure, light.DynamicLightColor,
                            light.DynamicFlasherStyle, light.DynamicSaturation,
                            light.DynamicHighlightProtection, light.DynamicDarkAreaLift,
                            light.DynamicTransmissionContrast, light.DynamicLightTemperature,
                            nativeRotationDynamicLightingWorkspace)
                    Else
                        illuminatedImage = DynamicArtworkLighting.Render(
                            sourceCrop, fieldCrop, light.DynamicLightExposure, light.DynamicLightColor,
                            light.DynamicFlasherStyle, light.DynamicSaturation,
                            light.DynamicHighlightProtection, light.DynamicDarkAreaLift,
                            light.DynamicTransmissionContrast, light.DynamicLightTemperature)
                    End If
                    If cacheable Then
                        ' Keep this lit picture for the next repaint (replaces the old one).
                        Dim cacheName As String = light.Name & "|" & snippet.Name
                        Dim previous As DynamicLitCache = Nothing
                        If dynamicLitPictures.TryGetValue(cacheName, previous) AndAlso previous.Lit IsNot Nothing Then previous.Lit.Dispose()
                        dynamicLitPictures(cacheName) = New DynamicLitCache() With {
                            .Key = litKey, .Image = snippet.BackgroundImage, .Field = light.DynamicFrontLightField, .Lit = illuminatedImage}
                        DrawDynamicLitPicture(targetGraphics, illuminatedImage, overlap, snippet, covers)
                    Else
                        Using illuminated As Bitmap = illuminatedImage
                            DrawDynamicLitPicture(targetGraphics, illuminated, overlap, snippet, covers)
                        End Using
                    End If
                End Using
            End Using
        Next
    End Sub

    ' The screen area a dynamic light treats as the snippet. A turned Path
    ' Animation snippet uses its turned area. In B2S Pro files a turning
    ' (native rotation) snippet, such as a pivot pointer, also reaches past
    ' its unturned box, so its turned area is added. Everything else, and
    ' every legacy file, keeps the unturned box.
    Private Function DynamicLightSnippetBounds(ByVal snippet As B2SPictureBox) As Rectangle
        If snippet.PathAnimTransformed Then Return snippet.PathAnimPaintBounds()
        Dim unturned As Rectangle = Rectangle.Round(snippet.RectangleF)
        If Not B2SData.UnifiedLayerDeck OrElse Not snippet.NativeRotation Then Return unturned
        Dim turned As Rectangle = PicturePaintBounds(snippet)
        If turned.Width <= 0 OrElse turned.Height <= 0 Then Return unturned
        Return Rectangle.Union(unturned, turned)
    End Function

    ' Last lit picture of a still snippet under one dynamic light (B2S Pro).
    Private NotInheritable Class DynamicLitCache
        Public Key As String
        Public Image As Image
        Public Field As Image
        Public Lit As Bitmap
    End Class
    Private ReadOnly dynamicLitPictures As New Generic.Dictionary(Of String, DynamicLitCache)()

    ' B2S Pro: the screen area an image snippet covers under one dynamic light,
    ' and (filled only when needed) its alpha there.
    Private NotInheritable Class DynamicLightCover
        Public Snippet As B2SPictureBox
        Public SnippetBounds As Rectangle
        Public Bounds As Rectangle
        Public Alpha As Byte()
        Public AlphaRead As Boolean
    End Class

    ' Every visible image snippet below the light that reaches into its area.
    ' These are drawn by the normal paint before the light, so they can hide
    ' parts of the snippets beneath them.
    Private Function DynamicLightCovers(ByVal light As B2SPictureBox, ByVal lightBounds As Rectangle) As Generic.List(Of DynamicLightCover)
        Dim covers As New Generic.List(Of DynamicLightCover)()
        For Each candidate As B2SPictureBox In B2SData.Illuminations.Values
            If candidate Is Nothing OrElse candidate.IsDisposed OrElse Not candidate.IsImageSnippit OrElse
               Not candidate.Visible OrElse candidate.BackgroundImage Is Nothing OrElse
               candidate.ZOrder >= light.ZOrder Then Continue For
            If B2SData.DualBackglass AndAlso candidate.DualMode <> B2SData.eDualMode.Both AndAlso
               candidate.DualMode <> B2SSettings.CurrentDualMode Then Continue For
            Dim candidateBounds As Rectangle = DynamicLightSnippetBounds(candidate)
            Dim area As Rectangle = Rectangle.Intersect(lightBounds, candidateBounds)
            If area.Width <= 0 OrElse area.Height <= 0 Then Continue For
            covers.Add(New DynamicLightCover() With {.Snippet = candidate, .SnippetBounds = candidateBounds, .Bounds = area})
        Next
        Return covers
    End Function

    Private Sub ReadDynamicLightCoverAlpha(ByVal cover As DynamicLightCover)
        If cover.AlphaRead Then Return
        cover.AlphaRead = True
        Using crop As Bitmap = CreateCurrentSnippetCrop(cover.Snippet, cover.SnippetBounds, cover.Bounds)
            If crop Is Nothing Then Return
            Dim width As Integer = cover.Bounds.Width
            Dim height As Integer = cover.Bounds.Height
            Dim alpha(width * height - 1) As Byte
            Dim data As BitmapData = crop.LockBits(New Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb)
            Try
                Dim row(width * 4 - 1) As Byte
                For y As Integer = 0 To height - 1
                    Runtime.InteropServices.Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length)
                    For x As Integer = 0 To width - 1
                        alpha(y * width + x) = row(x * 4 + 3)
                    Next
                Next
            Finally
                crop.UnlockBits(data)
            End Try
            cover.Alpha = alpha
        End Using
    End Sub

    ' Draws a snippet's lit copy. The lit copy goes on top of the finished
    ' picture, so in B2S Pro files it is hidden wherever a snippet above it
    ' (and below the light) covers it; otherwise a lit Grandstand or a lit
    ' lower horse shows through the horses in front of it. covers is Nothing
    ' for legacy files, which keep the original drawing.
    Private Sub DrawDynamicLitPicture(ByVal target As Graphics, ByVal lit As Bitmap, ByVal overlap As Rectangle,
                                      ByVal snippet As B2SPictureBox, ByVal covers As Generic.List(Of DynamicLightCover))
        If lit Is Nothing Then Return
        Dim above As New Generic.List(Of DynamicLightCover)()
        If covers IsNot Nothing Then
            For Each cover As DynamicLightCover In covers
                If cover.Snippet IsNot snippet AndAlso cover.Snippet.ZOrder > snippet.ZOrder AndAlso
                   cover.Bounds.IntersectsWith(overlap) Then above.Add(cover)
            Next
        End If
        If above.Count = 0 Then
            target.DrawImageUnscaled(lit, overlap.Location)
            Return
        End If

        ' Only the part being repainted is needed.
        Dim visible As RectangleF = target.VisibleClipBounds
        Dim left As Integer = CInt(Math.Max(overlap.Left, Math.Floor(Math.Max(CDbl(overlap.Left), visible.Left)) - 1))
        Dim top As Integer = CInt(Math.Max(overlap.Top, Math.Floor(Math.Max(CDbl(overlap.Top), visible.Top)) - 1))
        Dim right As Integer = CInt(Math.Min(overlap.Right, Math.Ceiling(Math.Min(CDbl(overlap.Right), visible.Right)) + 1))
        Dim bottom As Integer = CInt(Math.Min(overlap.Bottom, Math.Ceiling(Math.Min(CDbl(overlap.Bottom), visible.Bottom)) + 1))
        If right <= left OrElse bottom <= top Then Return
        Dim area As Rectangle = Rectangle.FromLTRB(left, top, right, bottom)
        Dim width As Integer = area.Width
        Dim height As Integer = area.Height
        Dim rowBytes As Integer = width * 4
        Dim pixels(rowBytes * height - 1) As Byte
        Dim source As BitmapData = lit.LockBits(New Rectangle(area.X - overlap.X, area.Y - overlap.Y, width, height),
                                                ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb)
        Try
            For y As Integer = 0 To height - 1
                Runtime.InteropServices.Marshal.Copy(IntPtr.Add(source.Scan0, y * source.Stride), pixels, y * rowBytes, rowBytes)
            Next
        Finally
            lit.UnlockBits(source)
        End Try

        For Each cover As DynamicLightCover In above
            Dim common As Rectangle = Rectangle.Intersect(area, cover.Bounds)
            If common.Width <= 0 OrElse common.Height <= 0 Then Continue For
            ReadDynamicLightCoverAlpha(cover)
            If cover.Alpha Is Nothing Then Continue For
            For y As Integer = common.Top To common.Bottom - 1
                Dim coverRow As Integer = (y - cover.Bounds.Y) * cover.Bounds.Width - cover.Bounds.X
                Dim pixelRow As Integer = (y - area.Y) * width - area.X
                For x As Integer = common.Left To common.Right - 1
                    Dim covered As Integer = cover.Alpha(coverRow + x)
                    If covered = 0 Then Continue For
                    Dim p As Integer = (pixelRow + x) * 4 + 3
                    pixels(p) = CByte((pixels(p) * (255 - covered) + 127) \ 255)
                Next
            Next
        Next

        Using piece As New Bitmap(width, height, PixelFormat.Format32bppArgb)
            Dim output As BitmapData = piece.LockBits(New Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb)
            Try
                For y As Integer = 0 To height - 1
                    Runtime.InteropServices.Marshal.Copy(pixels, y * rowBytes, IntPtr.Add(output.Scan0, y * output.Stride), rowBytes)
                Next
            Finally
                piece.UnlockBits(output)
            End Try
            target.DrawImageUnscaled(piece, area.Location)
        End Using
    End Sub

    ' Everything else the lit picture depends on: the areas and the light's settings.
    Private Shared Function DynamicLitKey(ByVal light As B2SPictureBox, ByVal snippet As B2SPictureBox,
                                          ByVal lightBounds As Rectangle, ByVal snippetBounds As Rectangle,
                                          ByVal overlap As Rectangle) As String
        Return lightBounds.ToString() & snippetBounds.ToString() & overlap.ToString() & "|" &
               light.DynamicLightExposure & "|" & light.DynamicLightColor.ToArgb() & "|" & light.DynamicFlasherStyle & "|" &
               light.DynamicSaturation & "|" & light.DynamicHighlightProtection & "|" & light.DynamicDarkAreaLift & "|" &
               light.DynamicTransmissionContrast & "|" & light.DynamicLightTemperature & "|" & snippet.NativeRotation & "|" &
               (snippet.NativeRotation OrElse snippet.HasPathAnim)
    End Function

    ' B2S Pro files: a light's glow shape over a native-rotation snippet depends
    ' only on the light's field image, its bounds and the overlap, none of which
    ' change while the snippet turns. Build it once and hand out copies.
    Private NotInheritable Class DynamicFieldCropCache
        Public Field As Image
        Public LightBounds As Rectangle
        Public Overlap As Rectangle
        Public Crop As Bitmap
    End Class
    Private ReadOnly dynamicFieldCrops As New Generic.Dictionary(Of String, DynamicFieldCropCache)()

    Private Shared Function BuildDynamicFieldCrop(ByVal light As B2SPictureBox, ByVal lightBounds As Rectangle,
                                                  ByVal overlap As Rectangle) As Bitmap
        Dim fieldCrop As New Bitmap(overlap.Width, overlap.Height, PixelFormat.Format32bppArgb)
        Using fieldGraphics As Graphics = Graphics.FromImage(fieldCrop)
            fieldGraphics.Clear(Color.Transparent)
            fieldGraphics.DrawImage(light.DynamicFrontLightField,
                                    New Rectangle(Point.Empty, fieldCrop.Size),
                                    New RectangleF((overlap.X - lightBounds.X) * light.DynamicFrontLightField.Width / CSng(lightBounds.Width),
                                                   (overlap.Y - lightBounds.Y) * light.DynamicFrontLightField.Height / CSng(lightBounds.Height),
                                                   overlap.Width * light.DynamicFrontLightField.Width / CSng(lightBounds.Width),
                                                   overlap.Height * light.DynamicFrontLightField.Height / CSng(lightBounds.Height)),
                                    GraphicsUnit.Pixel)
        End Using
        Return fieldCrop
    End Function

    ' Returns a bitmap the caller owns and disposes.
    Private Function GetDynamicFieldCrop(ByVal light As B2SPictureBox, ByVal snippet As B2SPictureBox,
                                         ByVal lightBounds As Rectangle, ByVal overlap As Rectangle) As Bitmap
        If Not (B2SData.UnifiedLayerDeck AndAlso snippet.NativeRotation) Then Return BuildDynamicFieldCrop(light, lightBounds, overlap)
        Dim key As String = light.Name & "|" & snippet.Name
        Dim entry As DynamicFieldCropCache = Nothing
        If Not dynamicFieldCrops.TryGetValue(key, entry) OrElse entry.Field IsNot light.DynamicFrontLightField OrElse
           entry.LightBounds <> lightBounds OrElse entry.Overlap <> overlap Then
            If entry IsNot Nothing AndAlso entry.Crop IsNot Nothing Then entry.Crop.Dispose()
            entry = New DynamicFieldCropCache() With {.Field = light.DynamicFrontLightField, .LightBounds = lightBounds,
                                                      .Overlap = overlap, .Crop = BuildDynamicFieldCrop(light, lightBounds, overlap)}
            dynamicFieldCrops(key) = entry
        End If
        Return entry.Crop.Clone(New Rectangle(0, 0, entry.Crop.Width, entry.Crop.Height), PixelFormat.Format32bppArgb)
    End Function

    ' B2S Pro files: a native-rotation snippet that dynamic lights target is
    ' rotated once per position into a shared frame. The frame is drawn to the
    ' screen and each light cuts its part from it, instead of every light
    ' rotating the whole snippet again. A light whose frame does not match the
    ' snippet's current position uses the original per-light crop.
    Private NotInheritable Class SharedRotationFrame
        Public Source As Image
        Public Destination As PointF()
        Public Bounds As Rectangle
        Public Frame As Bitmap
    End Class
    Private ReadOnly sharedRotationFrames As New Generic.Dictionary(Of B2SPictureBox, SharedRotationFrame)()
    Private ReadOnly sharedRotationTargets As New Generic.Dictionary(Of B2SPictureBox, Boolean)()

    ' B2S Pro only: a native-rotation snippet that at least one dynamic light targets.
    Private Function UsesSharedRotationFrame(ByVal snippet As B2SPictureBox) As Boolean
        If Not B2SData.UnifiedLayerDeck OrElse Not snippet.IsImageSnippit Then Return False
        Dim result As Boolean
        If sharedRotationTargets.TryGetValue(snippet, result) Then Return result
        For Each pair As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
            Dim light As B2SPictureBox = pair.Value
            If light Is Nothing OrElse Not light.DynamicFrontLighting OrElse light.IsImageSnippit OrElse light.ZOrder <= snippet.ZOrder Then Continue For
            If light.DynamicFrontTargetSelectionDefined Then
                If light.DynamicFrontTargetSnippetIDs.Any(Function(id) String.Equals(snippet.Name, "PictureBox" & id.ToString(), StringComparison.Ordinal)) Then result = True
            ElseIf light.DynamicFrontTargetSnippetID > 0 Then
                If String.Equals(snippet.Name, "PictureBox" & light.DynamicFrontTargetSnippetID.ToString(), StringComparison.Ordinal) Then result = True
            Else
                result = True
            End If
            If result Then Exit For
        Next
        sharedRotationTargets(snippet) = result
        Return result
    End Function

    Private Shared Function SamePoints(ByVal a As PointF(), ByVal b As PointF()) As Boolean
        If a Is Nothing OrElse b Is Nothing OrElse a.Length <> b.Length Then Return False
        For i As Integer = 0 To a.Length - 1
            If a(i) <> b(i) Then Return False
        Next
        Return True
    End Function

    Private Sub DrawSharedRotationFrame(ByVal e As PaintEventArgs, ByVal picbox As B2SPictureBox, ByVal drawImage As Image)
        Dim destination As PointF() = NativeRotationDestinationPoints(picbox, picbox.VisualArtworkBounds)
        Dim bounds As Rectangle = PicturePaintBounds(picbox)
        If bounds.Width <= 0 OrElse bounds.Height <= 0 Then Return
        Dim entry As SharedRotationFrame = Nothing
        sharedRotationFrames.TryGetValue(picbox, entry)
        If entry Is Nothing OrElse entry.Source IsNot drawImage OrElse entry.Bounds <> bounds OrElse Not SamePoints(entry.Destination, destination) Then
            If entry Is Nothing Then
                entry = New SharedRotationFrame()
                sharedRotationFrames(picbox) = entry
            End If
            If entry.Frame Is Nothing OrElse entry.Frame.Width <> bounds.Width OrElse entry.Frame.Height <> bounds.Height Then
                If entry.Frame IsNot Nothing Then entry.Frame.Dispose()
                entry.Frame = New Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb)
            End If
            entry.Frame.SetResolution(e.Graphics.DpiX, e.Graphics.DpiY)
            Using g As Graphics = Graphics.FromImage(entry.Frame)
                g.Clear(Color.Transparent)
                g.PageUnit = GraphicsUnit.Pixel
                g.SmoothingMode = Drawing2D.SmoothingMode.HighSpeed
                g.InterpolationMode = Drawing2D.InterpolationMode.Bilinear
                g.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighSpeed
                g.TranslateTransform(-bounds.X, -bounds.Y)
                g.DrawImage(drawImage, destination, New RectangleF(0, 0, drawImage.Width, drawImage.Height), GraphicsUnit.Pixel)
            End Using
            entry.Source = drawImage
            entry.Destination = destination
            entry.Bounds = bounds
        End If
        Dim area As Rectangle = Rectangle.Intersect(bounds, e.ClipRectangle)
        If area.IsEmpty Then Return
        Dim state As Drawing2D.GraphicsState = e.Graphics.Save()
        e.Graphics.InterpolationMode = Drawing2D.InterpolationMode.NearestNeighbor
        e.Graphics.PixelOffsetMode = Drawing2D.PixelOffsetMode.Half
        e.Graphics.CompositingMode = Drawing2D.CompositingMode.SourceOver
        e.Graphics.DrawImage(entry.Frame, area, area.X - bounds.X, area.Y - bounds.Y, area.Width, area.Height, GraphicsUnit.Pixel)
        e.Graphics.Restore(state)
    End Sub

    ' Returns Nothing unless the shared frame shows the snippet's current position.
    Private Function CropFromSharedRotationFrame(ByVal snippet As B2SPictureBox, ByVal overlap As Rectangle) As Bitmap
        Dim entry As SharedRotationFrame = Nothing
        If Not B2SData.UnifiedLayerDeck OrElse Not sharedRotationFrames.TryGetValue(snippet, entry) OrElse entry.Frame Is Nothing Then Return Nothing
        If entry.Source IsNot snippet.BackgroundImage Then Return Nothing
        If Not SamePoints(entry.Destination, NativeRotationDestinationPoints(snippet, snippet.VisualArtworkBounds)) Then Return Nothing
        Dim crop As New Bitmap(overlap.Width, overlap.Height, PixelFormat.Format32bppArgb)
        Using g As Graphics = Graphics.FromImage(crop)
            g.Clear(Color.Transparent)
            Dim source As Rectangle = Rectangle.Intersect(New Rectangle(overlap.X - entry.Bounds.X, overlap.Y - entry.Bounds.Y, overlap.Width, overlap.Height),
                                                          New Rectangle(Point.Empty, entry.Frame.Size))
            If source.Width > 0 AndAlso source.Height > 0 Then
                g.CompositingMode = Drawing2D.CompositingMode.SourceCopy
                g.InterpolationMode = Drawing2D.InterpolationMode.NearestNeighbor
                g.PixelOffsetMode = Drawing2D.PixelOffsetMode.Half
                g.DrawImage(entry.Frame, New Rectangle(source.X + entry.Bounds.X - overlap.X, source.Y + entry.Bounds.Y - overlap.Y, source.Width, source.Height),
                            source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel)
            End If
        End Using
        Return crop
    End Function

    ' Releases the B2S Pro paint caches (still-snippet runs, glow-shape crops,
    ' shared rotation frames and the pending paint regions) when the backglass closes.
    Private Sub ReleaseRenderCaches()
        For Each state As StaticRunState In staticRunStates.Values
            For Each cached As StaticRunCache In state.Variants
                If cached.Image IsNot Nothing Then cached.Image.Dispose()
            Next
            state.Variants.Clear()
        Next
        staticRunStates.Clear()
        For Each entry As DynamicFieldCropCache In dynamicFieldCrops.Values
            If entry.Crop IsNot Nothing Then entry.Crop.Dispose()
        Next
        dynamicFieldCrops.Clear()
        For Each entry As DynamicLitCache In dynamicLitPictures.Values
            If entry.Lit IsNot Nothing Then entry.Lit.Dispose()
        Next
        dynamicLitPictures.Clear()
        For Each entry As SharedRotationFrame In sharedRotationFrames.Values
            If entry.Frame IsNot Nothing Then entry.Frame.Dispose()
        Next
        sharedRotationFrames.Clear()
        sharedRotationTargets.Clear()
        ReleasePaintRegion()
        If pendingUpdateRegion IsNot Nothing Then
            pendingUpdateRegion.Dispose()
            pendingUpdateRegion = Nothing
        End If
    End Sub

    ' Path Animation: draws a turned snippet exactly as it appears on screen.
    ' Used by the normal paint and by dynamic lights that redraw the snippet,
    ' so both always match. The snippet stays a true rectangle at any heading:
    ' its length gets the backglass stretch in the direction it points and its
    ' width the stretch across that direction, then it is turned to that
    ' direction on screen (stretching after turning would shear it). origin is
    ' the screen point drawn at the target's (0,0).
    Private Shared Sub DrawTurnedPathSnippet(ByVal target As Graphics, ByVal picbox As B2SPictureBox,
                                             ByVal image As Image, ByVal origin As PointF)
        Dim state As Drawing2D.GraphicsState = target.Save()
        target.SmoothingMode = Drawing2D.SmoothingMode.HighQuality
        target.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBilinear
        target.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighQuality
        Dim bounds As RectangleF = picbox.RectangleF
        Dim stretch As SizeF = picbox.PathAnimScale
        If stretch.Width <= 0 OrElse stretch.Height <= 0 Then stretch = New SizeF(1.0F, 1.0F)
        Dim imageW As Single = bounds.Width / stretch.Width
        Dim imageH As Single = bounds.Height / stretch.Height
        Dim radians As Double = picbox.PathAnimAngle * Math.PI / 180.0
        Dim alongX As Double = stretch.Width * Math.Cos(radians)
        Dim alongY As Double = stretch.Height * Math.Sin(radians)
        Dim lengthScale As Single = CSng(Math.Sqrt(alongX * alongX + alongY * alongY))
        Dim acrossX As Double = stretch.Width * Math.Sin(radians)
        Dim acrossY As Double = stretch.Height * Math.Cos(radians)
        Dim widthScale As Single = CSng(Math.Sqrt(acrossX * acrossX + acrossY * acrossY))
        Dim screenAngle As Single = CSng(Math.Atan2(alongY, alongX) * 180.0 / Math.PI)
        Dim drawW As Single = imageW * lengthScale
        Dim drawH As Single = imageH * widthScale
        target.TranslateTransform(bounds.X + bounds.Width / 2.0F - origin.X, bounds.Y + bounds.Height / 2.0F - origin.Y)
        target.RotateTransform(screenAngle)
        target.DrawImage(image, New RectangleF(-drawW / 2.0F, -drawH / 2.0F, drawW, drawH))
        target.Restore(state)
    End Sub

    Private Function CreateCurrentSnippetCrop(ByVal snippet As B2SPictureBox,
                                              ByVal snippetBounds As Rectangle,
                                              ByVal overlap As Rectangle) As Bitmap
        If snippet Is Nothing OrElse snippet.BackgroundImage Is Nothing OrElse
           overlap.Width <= 0 OrElse overlap.Height <= 0 Then Return Nothing

        If snippet.PathAnimTransformed Then
            ' Path Animation: a light redraws the turned snippet the same way
            ' the normal paint does, not straight in its unturned box.
            Dim pathCrop As New Bitmap(overlap.Width, overlap.Height, PixelFormat.Format32bppArgb)
            Using graphics As Graphics = Graphics.FromImage(pathCrop)
                graphics.Clear(Color.Transparent)
                DrawTurnedPathSnippet(graphics, snippet, snippet.BackgroundImage, New PointF(overlap.X, overlap.Y))
            End Using
            Return pathCrop
        End If

        If Not snippet.NativeRotation Then
            ' Preserve the established moving/static snippet path. Only native
            ' one-image rotation bypasses the full-size intermediate frame.
            Using snippetFrame As Bitmap = CreateCurrentSnippetFrame(snippet, snippetBounds.Size)
                If snippetFrame Is Nothing Then Return Nothing
                Dim crop As New Bitmap(overlap.Width, overlap.Height, PixelFormat.Format32bppArgb)
                Using graphics As Graphics = Graphics.FromImage(crop)
                    graphics.Clear(Color.Transparent)
                    graphics.DrawImage(snippetFrame,
                                       New Rectangle(Point.Empty, crop.Size),
                                       New Rectangle(overlap.X - snippetBounds.X, overlap.Y - snippetBounds.Y,
                                                     overlap.Width, overlap.Height),
                                       GraphicsUnit.Pixel)
                End Using
                Return crop
            End Using
        End If

        Dim fromFrame As Bitmap = CropFromSharedRotationFrame(snippet, overlap)
        If fromFrame IsNot Nothing Then Return fromFrame
        Dim nativeCrop As New Bitmap(overlap.Width, overlap.Height, PixelFormat.Format32bppArgb)
        Using graphics As Graphics = Graphics.FromImage(nativeCrop)
            graphics.Clear(Color.Transparent)
            graphics.SmoothingMode = Drawing2D.SmoothingMode.HighSpeed
            graphics.InterpolationMode = Drawing2D.InterpolationMode.Bilinear
            graphics.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighSpeed
            ' The turn is placed from the unturned box; snippetBounds can be the
            ' larger turned area (DynamicLightSnippetBounds).
            Dim unturned As Rectangle = Rectangle.Round(snippet.RectangleF)
            Dim localBounds As New RectangleF(0, 0, unturned.Width, unturned.Height)
            Dim destination As PointF() = NativeRotationDestinationPoints(snippet, localBounds)
            Dim cropX As Integer = overlap.X - unturned.X
            Dim cropY As Integer = overlap.Y - unturned.Y
            For index As Integer = 0 To destination.Length - 1
                destination(index).X -= cropX
                destination(index).Y -= cropY
            Next
            graphics.DrawImage(snippet.BackgroundImage, destination,
                               New RectangleF(0, 0, snippet.BackgroundImage.Width, snippet.BackgroundImage.Height),
                               GraphicsUnit.Pixel)
        End Using
        Return nativeCrop
    End Function

    Private Function CreateCurrentSnippetFrame(ByVal snippet As B2SPictureBox, ByVal targetSize As Size) As Bitmap
        If snippet Is Nothing OrElse snippet.BackgroundImage Is Nothing OrElse targetSize.Width <= 0 OrElse targetSize.Height <= 0 Then Return Nothing
        Dim frame As New Bitmap(targetSize.Width, targetSize.Height, PixelFormat.Format32bppArgb)
        Try
            Using graphics As Graphics = Graphics.FromImage(frame)
                graphics.Clear(Color.Transparent)
                graphics.SmoothingMode = Drawing2D.SmoothingMode.HighSpeed
                graphics.InterpolationMode = Drawing2D.InterpolationMode.Bilinear
                graphics.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighSpeed
                If snippet.MotionPathRollEnabled Then
                    Dim localBounds As New RectangleF(0, 0, targetSize.Width, targetSize.Height)
                    Dim destination As PointF() = BallRollDestinationPoints(localBounds, snippet.VisualRotationAngle)
                    graphics.DrawImage(snippet.BackgroundImage, destination,
                                       New RectangleF(0, 0, snippet.BackgroundImage.Width, snippet.BackgroundImage.Height),
                                       GraphicsUnit.Pixel)
                Else
                    graphics.DrawImage(snippet.BackgroundImage, New Rectangle(Point.Empty, targetSize))
                End If
            End Using
            Return frame
        Catch
            frame.Dispose()
            Throw
        End Try
    End Function

    Private Function CreatePhysicsMaskedFrame(ByVal picbox As B2SPictureBox, ByVal source As Image,
                                               ByRef frameBounds As Rectangle) As Bitmap
        Dim visualBounds As RectangleF = picbox.VisualArtworkBounds
        Dim points As PointF() = BallRollDestinationPoints(visualBounds, picbox.VisualRotationAngle)
        Dim fourth As New PointF(points(1).X + points(2).X - points(0).X, points(1).Y + points(2).Y - points(0).Y)
        Dim left As Single = Math.Min(Math.Min(points(0).X, points(1).X), Math.Min(points(2).X, fourth.X))
        Dim top As Single = Math.Min(Math.Min(points(0).Y, points(1).Y), Math.Min(points(2).Y, fourth.Y))
        Dim right As Single = Math.Max(Math.Max(points(0).X, points(1).X), Math.Max(points(2).X, fourth.X))
        Dim bottom As Single = Math.Max(Math.Max(points(0).Y, points(1).Y), Math.Max(points(2).Y, fourth.Y))
        frameBounds = Rectangle.FromLTRB(CInt(Math.Floor(left)), CInt(Math.Floor(top)),
                                         CInt(Math.Ceiling(right)), CInt(Math.Ceiling(bottom)))
        frameBounds.Width = Math.Max(1, frameBounds.Width)
        frameBounds.Height = Math.Max(1, frameBounds.Height)
        Dim frame As New Bitmap(frameBounds.Width, frameBounds.Height, PixelFormat.Format32bppArgb)
        Try
            Dim localPoints(points.Length - 1) As PointF
            For index As Integer = 0 To points.Length - 1
                localPoints(index) = New PointF(points(index).X - frameBounds.Left, points(index).Y - frameBounds.Top)
            Next
            Using graphics As Graphics = Graphics.FromImage(frame)
                graphics.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic
                graphics.DrawImage(source, localPoints, New RectangleF(0, 0, source.Width, source.Height), GraphicsUnit.Pixel)
            End Using
            Dim maskSize As Size = picbox.PhysicsSelectionMaskSize
            Dim maskAlpha As Byte() = picbox.PhysicsSelectionMaskAlpha
            Dim maskScaleX As Single = Math.Max(Single.Epsilon, B2SScreen.BackglassRescaleFactor.Width)
            Dim maskScaleY As Single = Math.Max(Single.Epsilon, B2SScreen.BackglassRescaleFactor.Height)
            Dim data As BitmapData = frame.LockBits(New Rectangle(Point.Empty, frame.Size), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb)
            Try
                Dim row(frame.Width * 4 - 1) As Byte
                For y As Integer = 0 To frame.Height - 1
                    Dim rowPointer As IntPtr = IntPtr.Add(data.Scan0, y * data.Stride)
                    Runtime.InteropServices.Marshal.Copy(rowPointer, row, 0, row.Length)
                    Dim maskY As Integer = CInt(Math.Floor((frameBounds.Top + y + 0.5F) * maskScaleY))
                    For x As Integer = 0 To frame.Width - 1
                        Dim maskX As Integer = CInt(Math.Floor((frameBounds.Left + x + 0.5F) * maskScaleX))
                        Dim alpha As Integer = 0
                        If maskX >= 0 AndAlso maskY >= 0 AndAlso maskX < maskSize.Width AndAlso maskY < maskSize.Height Then
                            alpha = maskAlpha(maskY * maskSize.Width + maskX)
                        End If
                        row(x * 4 + 3) = CByte((CInt(row(x * 4 + 3)) * alpha + 127) \ 255)
                    Next
                    Runtime.InteropServices.Marshal.Copy(row, 0, rowPointer, row.Length)
                Next
            Finally
                frame.UnlockBits(data)
            End Try
            Return frame
        Catch
            frame.Dispose()
            Throw
        End Try
    End Function

    Private Sub DrawPersistentMotionPathSource(e As PaintEventArgs, picbox As B2SPictureBox)
        If picbox Is Nothing OrElse Not picbox.IsMotionPathSourceSeparate OrElse
           B2SSettings.AllOut OrElse picbox.MotionPathSourceImage Is Nothing Then Return

        Dim sourceBounds As Rectangle = Rectangle.Round(picbox.MotionPathSourceRectangle)
        If sourceBounds.IsEmpty OrElse Not e.ClipRectangle.IntersectsWith(sourceBounds) Then Return
        If B2SScreen.BackglassCutOff <> Nothing AndAlso B2SScreen.BackglassCutOff.IntersectsWith(sourceBounds) Then Return
        If B2SData.DualBackglass AndAlso picbox.DualMode <> B2SData.eDualMode.Both AndAlso picbox.DualMode <> B2SSettings.CurrentDualMode Then Return

        Dim drawImage As Image = picbox.MotionPathSourceImage
        If B2SData.OnAndOffImage AndAlso B2SData.IsOffImageVisible AndAlso picbox.OffImage IsNot Nothing Then drawImage = picbox.OffImage
        If drawImage Is Nothing Then Return

        If picbox.MotionPathRollEnabled AndAlso Math.Abs(picbox.MotionPathSourceRollAngle) > 0.001F Then
            Dim state As Drawing2D.GraphicsState = e.Graphics.Save()
            e.Graphics.SmoothingMode = Drawing2D.SmoothingMode.HighSpeed
            e.Graphics.InterpolationMode = Drawing2D.InterpolationMode.Bilinear
            e.Graphics.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighSpeed
            e.Graphics.DrawImage(drawImage, BallRollDestinationPoints(picbox.MotionPathSourceRectangle, picbox.MotionPathSourceRollAngle),
                                 New RectangleF(0, 0, drawImage.Width, drawImage.Height), GraphicsUnit.Pixel)
            e.Graphics.Restore(state)
            Return
        End If

        If picbox.HasFullResolutionSnippet Then
            Dim state As Drawing2D.GraphicsState = e.Graphics.Save()
            e.Graphics.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic
            e.Graphics.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighQuality
            e.Graphics.DrawImage(drawImage, picbox.MotionPathSourceRectangle)
            e.Graphics.Restore(state)
            Return
        End If

        Dim tiles As Generic.List(Of SparseImageTile) = GetSparseImageTiles(drawImage)
        If tiles Is Nothing Then
            e.Graphics.DrawImage(drawImage, picbox.MotionPathSourceRectangle.Location)
        Else
            For Each tile As SparseImageTile In tiles
                e.Graphics.DrawImageUnscaled(tile.Image, sourceBounds.Left + tile.Offset.X, sourceBounds.Top + tile.Offset.Y)
            Next
        End If
    End Sub

    Private Function PicturePaintBounds(ByVal picbox As B2SPictureBox) As Rectangle
        If picbox Is Nothing OrElse picbox.RectangleF.IsEmpty Then Return Rectangle.Empty
        If picbox.HasPathAnim Then Return picbox.PathAnimPaintBounds()
        Dim visualBounds As RectangleF = picbox.VisualArtworkBounds
        If picbox.MotionPathRollEnabled AndAlso Not picbox.NativeRotation Then
            Dim radians As Double = picbox.VisualRotationAngle * Math.PI / 180.0R
            Dim factor As Single = CSng(Math.Abs(Math.Cos(radians)) + Math.Abs(Math.Sin(radians)))
            Dim centerX As Single = visualBounds.Left + visualBounds.Width / 2.0F
            Dim centerY As Single = visualBounds.Top + visualBounds.Height / 2.0F
            Dim transformed As Rectangle = Rectangle.Ceiling(New RectangleF(
                centerX - visualBounds.Width * factor / 2.0F,
                centerY - visualBounds.Height * factor / 2.0F,
                visualBounds.Width * factor,
                visualBounds.Height * factor))
            Dim rollingBounds As Rectangle = Rectangle.Union(Rectangle.Ceiling(visualBounds), transformed)
            rollingBounds.Inflate(4, 4)
            Return rollingBounds
        End If
        If (Not picbox.NativeRotation AndAlso Not picbox.MotionPathRollEnabled) OrElse Math.Abs(picbox.VisualRotationAngle) < 0.001F Then Return Rectangle.Round(visualBounds)

        Dim points As PointF() = If(picbox.NativeRotation,
                                    NativeRotationDestinationPoints(picbox, visualBounds),
                                    RotationDestinationPoints(visualBounds, picbox.VisualRotationAngle))
        If points Is Nothing OrElse points.Length < 3 Then Return Rectangle.Round(visualBounds)
        Dim fourth As New PointF(points(1).X + points(2).X - points(0).X,
                                 points(1).Y + points(2).Y - points(0).Y)
        Dim left As Single = Math.Min(Math.Min(points(0).X, points(1).X), Math.Min(points(2).X, fourth.X))
        Dim top As Single = Math.Min(Math.Min(points(0).Y, points(1).Y), Math.Min(points(2).Y, fourth.Y))
        Dim right As Single = Math.Max(Math.Max(points(0).X, points(1).X), Math.Max(points(2).X, fourth.X))
        Dim bottom As Single = Math.Max(Math.Max(points(0).Y, points(1).Y), Math.Max(points(2).Y, fourth.Y))
        Dim result As Rectangle = Rectangle.Ceiling(RectangleF.FromLTRB(left, top, right, bottom))
        result.Inflate(2, 2)
        Return result
    End Function

    Private Function GetSparseImageTiles(ByVal image As Image) As Generic.List(Of SparseImageTile)
        Const minimumSparseImagePixels As Integer = 1000000
        Const tileSize As Integer = 128
        If image Is Nothing OrElse image.Width * image.Height < minimumSparseImagePixels Then Return Nothing

        If sparseImageTiles.ContainsKey(image) Then Return sparseImageTiles(image)
        If denseImages.Contains(image) Then Return Nothing
        Dim bitmap As Bitmap = TryCast(image, Bitmap)
        If bitmap Is Nothing Then Return Nothing

        Dim tiles As New Generic.List(Of SparseImageTile)()
        Dim fullRect As New Rectangle(0, 0, bitmap.Width, bitmap.Height)
        Dim converted As Bitmap = Nothing
        If bitmap.PixelFormat <> PixelFormat.Format32bppArgb AndAlso
           bitmap.PixelFormat <> PixelFormat.Format32bppPArgb Then
            converted = New Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppArgb)
            Using g As Graphics = Graphics.FromImage(converted)
                g.DrawImageUnscaled(bitmap, 0, 0)
            End Using
            bitmap = converted
        End If

        Dim visibleTileRects As New Generic.List(Of Rectangle)()
        Dim data As BitmapData = bitmap.LockBits(fullRect, ImageLockMode.ReadOnly, bitmap.PixelFormat)
        Try
            Dim stride As Integer = Math.Abs(data.Stride)
            Dim bytes(stride * bitmap.Height - 1) As Byte
            Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length)
            For top As Integer = 0 To bitmap.Height - 1 Step tileSize
                For left As Integer = 0 To bitmap.Width - 1 Step tileSize
                    Dim width As Integer = Math.Min(tileSize, bitmap.Width - left)
                    Dim height As Integer = Math.Min(tileSize, bitmap.Height - top)
                    Dim hasVisiblePixel As Boolean = False
                    For y As Integer = top To top + height - 1
                        Dim row As Integer = y * stride
                        For x As Integer = left To left + width - 1
                            If bytes(row + x * 4 + 3) <> 0 Then
                                hasVisiblePixel = True
                                Exit For
                            End If
                        Next
                        If hasVisiblePixel Then Exit For
                    Next
                    If hasVisiblePixel Then
                        visibleTileRects.Add(New Rectangle(left, top, width, height))
                    End If
                Next
            Next
        Finally
            bitmap.UnlockBits(data)
        End Try

        ' The source bitmap must be unlocked before GDI+ can copy from it.
        For Each tileRect As Rectangle In visibleTileRects
            Dim tile As New Bitmap(tileRect.Width, tileRect.Height, PixelFormat.Format32bppPArgb)
            Using g As Graphics = Graphics.FromImage(tile)
                g.DrawImage(bitmap, New Rectangle(0, 0, tileRect.Width, tileRect.Height),
                            tileRect, GraphicsUnit.Pixel)
            End Using
            tiles.Add(New SparseImageTile(tile, tileRect.Location))
        Next
        If converted IsNot Nothing Then converted.Dispose()

        ' Dense images are faster as one normal draw. Sparse animation frames
        ' win when fewer than half their tiles contain any visible pixels.
        Dim totalTileCount As Integer = CInt(Math.Ceiling(image.Width / CDbl(tileSize)) *
                                             Math.Ceiling(image.Height / CDbl(tileSize)))
        If tiles.Count * 2 >= totalTileCount Then
            For Each tile As SparseImageTile In tiles
                tile.Image.Dispose()
            Next
            denseImages.Add(image)
            Return Nothing
        End If
        sparseImageTiles.Add(image, tiles)
        Return tiles
    End Function

    Private Function CreateSparseInfinityFrame(ByVal image As Image) As Generic.List(Of B2SPictureBox.SparseAnimationTile)
        Const tileSize As Integer = 128
        Dim source As Bitmap = TryCast(image, Bitmap)
        If source Is Nothing OrElse source.Width <= 0 OrElse source.Height <= 0 Then Return Nothing

        Dim converted As Bitmap = Nothing
        If source.PixelFormat <> PixelFormat.Format32bppArgb AndAlso source.PixelFormat <> PixelFormat.Format32bppPArgb Then
            converted = New Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb)
            Using graphics As Graphics = Graphics.FromImage(converted)
                graphics.DrawImageUnscaled(source, 0, 0)
            End Using
            source = converted
        End If

        Dim visibleBounds As New Generic.List(Of Rectangle)()
        Dim fullBounds As New Rectangle(0, 0, source.Width, source.Height)
        Dim data As BitmapData = source.LockBits(fullBounds, ImageLockMode.ReadOnly, source.PixelFormat)
        Try
            Dim stride As Integer = Math.Abs(data.Stride)
            Dim bytes(stride * source.Height - 1) As Byte
            Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length)
            For tileTop As Integer = 0 To source.Height - 1 Step tileSize
                For tileLeft As Integer = 0 To source.Width - 1 Step tileSize
                    Dim tileRight As Integer = Math.Min(source.Width, tileLeft + tileSize)
                    Dim tileBottom As Integer = Math.Min(source.Height, tileTop + tileSize)
                    Dim minX As Integer = tileRight, minY As Integer = tileBottom
                    Dim maxX As Integer = -1, maxY As Integer = -1
                    For y As Integer = tileTop To tileBottom - 1
                        Dim row As Integer = y * stride
                        For x As Integer = tileLeft To tileRight - 1
                            If bytes(row + x * 4 + 3) <> 0 Then
                                minX = Math.Min(minX, x)
                                minY = Math.Min(minY, y)
                                maxX = Math.Max(maxX, x)
                                maxY = Math.Max(maxY, y)
                            End If
                        Next
                    Next
                    If maxX >= minX AndAlso maxY >= minY Then
                        visibleBounds.Add(Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1))
                    End If
                Next
            Next
        Finally
            source.UnlockBits(data)
        End Try

        Dim tiles As New Generic.List(Of B2SPictureBox.SparseAnimationTile)()
        For Each bounds As Rectangle In visibleBounds
            Dim tile As New Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb)
            Using graphics As Graphics = Graphics.FromImage(tile)
                graphics.DrawImage(source, New Rectangle(0, 0, bounds.Width, bounds.Height), bounds, GraphicsUnit.Pixel)
            End Using
            tiles.Add(New B2SPictureBox.SparseAnimationTile(tile, bounds.Location))
        Next
        If converted IsNot Nothing Then converted.Dispose()
        Return tiles
    End Function

    Private Sub DrawSparseInfinityFrame(ByVal graphics As Graphics, ByVal picbox As B2SPictureBox, ByVal clipRectangle As Rectangle)
        If picbox Is Nothing OrElse Not picbox.HasSparseAnimationFrame Then Return
        Dim state As Drawing2D.GraphicsState = graphics.Save()
        Try
            graphics.InterpolationMode = Drawing2D.InterpolationMode.Bilinear
            graphics.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighSpeed
            For Each tile As B2SPictureBox.SparseAnimationTile In picbox.SparseAnimationTiles
                Dim destination As RectangleF = picbox.SparseAnimationTileBounds(tile)
                If destination.IsEmpty OrElse Not clipRectangle.IntersectsWith(Rectangle.Ceiling(destination)) Then Continue For
                If Math.Abs(destination.Width - tile.Image.Width) < 0.01F AndAlso
                   Math.Abs(destination.Height - tile.Image.Height) < 0.01F Then
                    graphics.DrawImageUnscaled(tile.Image, CInt(Math.Round(destination.X)), CInt(Math.Round(destination.Y)))
                Else
                    graphics.DrawImage(tile.Image, destination)
                End If
            Next
        Finally
            graphics.Restore(state)
        End Try
    End Sub

    Private Function RotationDestinationPoints(ByVal rect As RectangleF, ByVal angle As Single,
                                               Optional ByVal pivotX As Single = 0.5F,
                                               Optional ByVal pivotY As Single = 0.5F) As PointF()
        Dim radians As Double = angle * Math.PI / 180.0R
        Dim cosine As Double = Math.Cos(radians)
        Dim sine As Double = Math.Sin(radians)
        Dim centerX As Single = rect.Left + rect.Width * pivotX
        Dim centerY As Single = rect.Top + rect.Height * pivotY
        Return New PointF() {
            RotationDestinationPoint(centerX, centerY, rect.Width, rect.Height, -pivotX, -pivotY, cosine, sine),
            RotationDestinationPoint(centerX, centerY, rect.Width, rect.Height, 1.0R - pivotX, -pivotY, cosine, sine),
            RotationDestinationPoint(centerX, centerY, rect.Width, rect.Height, -pivotX, 1.0R - pivotY, cosine, sine)
        }
    End Function

    Private Function BallRollDestinationPoints(ByVal rect As RectangleF, ByVal angle As Single) As PointF()
        Dim radians As Double = angle * Math.PI / 180.0R
        Dim cosine As Double = Math.Cos(radians)
        Dim sine As Double = Math.Sin(radians)
        Dim centerX As Single = rect.Left + rect.Width / 2.0F
        Dim centerY As Single = rect.Top + rect.Height / 2.0F
        Return New PointF() {
            BallRollDestinationPoint(centerX, centerY, rect.Width, rect.Height, -0.5R, -0.5R, cosine, sine),
            BallRollDestinationPoint(centerX, centerY, rect.Width, rect.Height, 0.5R, -0.5R, cosine, sine),
            BallRollDestinationPoint(centerX, centerY, rect.Width, rect.Height, -0.5R, 0.5R, cosine, sine)
        }
    End Function

    Private Function BallRollDestinationPoint(ByVal centerX As Single, ByVal centerY As Single,
                                              ByVal width As Single, ByVal height As Single,
                                              ByVal x As Double, ByVal y As Double,
                                              ByVal cosine As Double, ByVal sine As Double) As PointF
        Return New PointF(CSng(centerX + width * (x * cosine - y * sine)),
                          CSng(centerY + height * (x * sine + y * cosine)))
    End Function

    Private Function RotationDestinationPoint(ByVal centerX As Single, ByVal centerY As Single,
                                              ByVal width As Single, ByVal height As Single,
                                              ByVal x As Double, ByVal y As Double,
                                              ByVal cosine As Double, ByVal sine As Double) As PointF
        Dim pixelX As Double = width * x
        Dim pixelY As Double = height * y
        Return New PointF(CSng(centerX + pixelX * cosine - pixelY * sine),
                          CSng(centerY + pixelX * sine + pixelY * cosine))
    End Function

#If B2S = "DLL" Then

    Private Sub DrawSniffer()

        ' invalidate the statistics controls
        snifferLamps.Invalidate()
        snifferSolenoids.Invalidate()
        snifferGIStrings.Invalidate()

    End Sub
#End If
#End Region

#Region "some timer events"

#If B2S = "DLL" Then
    Private Sub SnifferTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)

        If B2SStatistics.LogStatistics Then
            Me.Invalidate()
        End If

    End Sub
#End If
    Private Sub StartupTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)

        startupTimer.Stop()

        ' set focus to the VP player
        SetFocusToVPPlayer()

        ' maybe show some 'startup on' images
        ShowStartupImages()

        ' start autostarted animations
        B2SAnimation.AutoStart()

        ' Start continuous native rotations directly from their one source image.
        StartContinuousNativeRotations()
        If B2SData.RotatingPictureBox.ContainsKey(0) AndAlso B2SData.RotatingPictureBox(0).AutoStartRotation Then StartRotation()

        ' set focus to the VP player
        SetFocusToVPPlayer()

#If B2S = "EXE" Then
        ' start B2S data timer
        B2STimer.Start()

        ' start table check timer
        tableTimer.Start()
#End If
    End Sub

    Private Sub StartContinuousNativeRotations()
        For Each illumination As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
            If illumination.Value.NativeRotation AndAlso illumination.Value.AutoStartRotation Then
                illumination.Value.StartNativeRotation()
            End If
        Next
        For Each illumination As KeyValuePair(Of String, B2SPictureBox) In B2SData.DMDIlluminations
            If illumination.Value.NativeRotation AndAlso illumination.Value.AutoStartRotation Then
                illumination.Value.StartNativeRotation()
            End If
        Next
    End Sub

#If B2S = "EXE" Then
    Private Sub TableTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)

        If tableHandle <> 0 AndAlso Not IsWindow(tableHandle) Then
            ' get out here
            tableTimer.Stop()
            Me.Close()
            Me.Dispose()
        End If

    End Sub
    Private Sub B2STimer_Tick(ByVal sender As Object, ByVal e As EventArgs)

        ' poll registry data
        PollingData()
        B2SData.FireQueuedPhysicsLaunchers()
        Dim testerSwitchID As Integer = 0
        Dim testerSwitchState As Boolean = False
        While B2SData.TryDequeueTesterSwitchState(testerSwitchID, testerSwitchState)
            SetTesterSwitchState(testerSwitchID, testerSwitchState)
        End While
        FlushTesterSwitchOffs()

    End Sub

#End If
    Private Sub RotateTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)

        Static currentAngleS As Single = 0
        Static currentAngle As Integer = 0

        ' Native self rotation keeps one bitmap and changes only its paint
        ' transform. Legacy mechanical rotation continues to use indexed images.
        If B2SData.RotatingPictureBox.ContainsKey(0) AndAlso
           B2SData.RotatingPictureBox(0).NativeRotation Then

            B2SData.RotatingPictureBox(0).RotationAngle = If(B2SData.RotatingPictureBox(0).RotationDirection = B2SPictureBox.eSnippitRotationDirection.AntiClockwise, -currentAngle, currentAngle)
            B2SData.RotatingPictureBox(0).Visible = True
            B2SData.RotatingPictureBox(0).Parent.Invalidate(Rectangle.Round(B2SData.RotatingPictureBox(0).RectangleF))

            currentAngleS += rotateAngle
            If currentAngleS >= 360 Then currentAngleS = 0
            currentAngle = CInt(currentAngleS)

        ElseIf B2SData.RotatingImages.ContainsKey(0) AndAlso B2SData.RotatingImages(0).ContainsKey(currentAngle) Then

            B2SData.RotatingPictureBox(0).BackgroundImage = B2SData.RotatingImages(0)(currentAngle)
            B2SData.RotatingPictureBox(0).Visible = True

            currentAngleS += rotateAngle
            If currentAngleS >= 360 Then currentAngleS = 0
            currentAngle = CInt(currentAngleS)

        Else

            rotateTimer.Stop()

        End If

        ' mabye slow down the rotation or stop it at a certain step
        If rotateSlowDownSteps > 0 Then

            Const lastStep As Integer = 25
            Const add2IntervalPerStep As Integer = 3

            If rotateSlowDownSteps >= lastStep Then
                rotateTimer.Stop()
                rotateSlowDownSteps = 0
                rotateTimer.Interval = rotateTimerInterval
            Else
                rotateSlowDownSteps += 1
                rotateTimer.Interval += add2IntervalPerStep
            End If

        ElseIf rotateRunTillEnd Then

            If currentAngleS + rotateAngle >= 360 Then
                rotateTimer.Stop()
            End If

        ElseIf rotateRunToFirstStep Then

            If currentAngleS = 0 Then
                rotateTimer.Stop()
            End If

        End If

    End Sub

#End Region

#Region "polling action B2SBackglassServerEXE"
#If B2S = "EXE" Then
    Private isVisibleStateSet As Boolean = False
    Private lastTopVisible As Boolean = False
    Private lastSecondVisible As Boolean = False

    Private pollingInit As Boolean = False
    Private lamps(400) As Integer
    Private solenoids(400) As Integer
    Private motionPathSolenoids(400) As Integer
    Private motionPathLamps(400) As Integer
    Private motionPathB2SStates(250) As Integer
    Private gistrings(400) As Integer
    Private b2sSets(400) As Integer
    Private mechs(5) As Integer
    Private leds(100) As Integer

    Private animations As Generic.Dictionary(Of String, Integer) = Nothing
    Private lastRandomStartedAnimation As String = String.Empty

    Private rotation As Integer = 0

    Private sounds As Generic.Dictionary(Of String, Integer) = Nothing

    Private Sub PollingData()

        ' initialize the value storage - this storage is to avoid too much update traffic
        InitializePollArrays()

        ' open registry sub key
        Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S", True)

            ' get current data
            Dim lampsData As String = GetLampsPollingData(regkey)
            Dim solenoidsData As String = GetSolenoidsPollingData(regkey)
            Dim gistringsData As String = GetGIStringsPollingData(regkey)
            Dim b2sSetsData As String = GetB2SSetsPollingData(regkey)
            Dim mechsData As Integer() = GetMechPollingData(regkey)
            Dim animationsdata As String = GetAnimationsPollingData(regkey)
            Dim rotationsdata As String = GetRotationsPollingData(regkey)
            Dim soundsdata As String = GetSoundsPollingData(regkey)

            ' first of all have a look at the both top images
            Dim topVisible As Boolean = lastTopVisible
            topVisible = GetLampsTopVisible(lampsData, topVisible)
            topVisible = GetSolenoidsTopVisible(solenoidsData, topVisible)
            topVisible = GetGIStringsTopVisible(gistringsData, topVisible)
            topVisible = GetB2SSetsTopVisible(b2sSetsData, topVisible)
            Dim secondVisible As Boolean = lastSecondVisible
            secondVisible = GetLampsSecondVisible(lampsData, secondVisible)
            secondVisible = GetSolenoidsSecondVisible(solenoidsData, secondVisible)
            secondVisible = GetGIStringsSecondVisible(gistringsData, secondVisible)
            secondVisible = GetB2SSetsSecondVisible(b2sSetsData, secondVisible)
            ' maybe show or hide top images
            If lastTopVisible <> topVisible OrElse lastSecondVisible <> secondVisible OrElse Not isVisibleStateSet Then
                B2SData.IsOffImageVisible = False
                isVisibleStateSet = True
                lastTopVisible = topVisible
                lastSecondVisible = secondVisible
                If topVisible AndAlso secondVisible Then
                    BackgroundImage = TopAndSecondLightImage
                ElseIf topVisible Then
                    BackgroundImage = TopLightImage
                ElseIf secondVisible Then
                    BackgroundImage = SecondLightImage
                Else
                    BackgroundImage = DarkImage
                    B2SData.IsOffImageVisible = True
                End If
            End If

            ' get thru all lamps
            GetThruAllLamps(lampsData)

            ' get thru all solenoids
            GetThruAllSolenoids(solenoidsData)

            ' get thru all gistrings
            GetThruAllGIStrings(gistringsData)

            ' get thru all B2SSetData
            GetThruAllB2SData(b2sSetsData)

            ' get thru all mechs
            GetThruAllMechs(mechsData)

            ' get thru all LEDs
            GetThruAllLEDs(regkey)

            ' get thru all animations
            GetThruAllAnimations(regkey, animationsdata)

            ' get thru all rotations
            GetThruAllRotations(regkey, rotationsdata)

            ' get thru all sounds
            GetThruAllSounds(regkey, soundsdata)

            ' maybe hide score display
            GetThruAllScoreDisplays(regkey)

            ' maybe show or hide some illus by groupname
            GetThruAllIlluGroups(regkey)

            ' maybe position something
            GetThruAllPositions(regkey)

        End Using

    End Sub

    Private Sub InitializePollArrays()

        If Not pollingInit Then

            pollingInit = True

            For I As Integer = 0 To 250
                lamps(I) = 0
            Next
            For I As Integer = 0 To 250
                solenoids(I) = 0
            Next
            For I As Integer = 0 To 250
                gistrings(I) = 0
            Next
            For I As Integer = 0 To 250
                b2sSets(I) = 0
            Next
            For I As Integer = 0 To 5
                mechs(I) = -1
            Next
            For I As Integer = 0 To 100
                leds(I) = 0
            Next
            animations = New Generic.Dictionary(Of String, Integer)
            sounds = New Generic.Dictionary(Of String, Integer)

        End If

    End Sub

    Private Function GetLampsPollingData(ByVal regkey As RegistryKey) As String

        Dim lampsData As String = String.Empty

        If B2SData.UseRomLamps OrElse B2SData.UseAnimationLamps OrElse B2SData.UsedMotionPathLampIDs.Count > 0 OrElse B2SData.UsedMotionPathRemoveLampIDs.Count > 0 OrElse B2SData.UsedMotionPathStopLampIDs.Count > 0 OrElse B2SData.UsedMotionPathResumeLampIDs.Count > 0 OrElse B2SData.GetPhysicsLauncherIDs(2).Length > 0 OrElse B2SData.PivotLampIDs.Count > 0 OrElse B2SData.PathAnimTriggerIDs(2).Count > 0 Then
            lampsData = regkey.GetValue("B2SLamps", New String("0", 401))
            'If B2SSettings.IsROMControlled AndAlso lampsData.Contains("2") Then
            '    regkey.SetValue("B2SLamps", lampsData.Replace("2", "0"))
            'End If
        End If

        Return lampsData

    End Function
    Private Function GetSolenoidsPollingData(ByVal regkey As RegistryKey) As String

        Dim solenoidsData As String = String.Empty

        If B2SData.UseRomSolenoids OrElse B2SData.UseAnimationSolenoids OrElse B2SData.UsedMotionPathSolenoidIDs.Count > 0 OrElse B2SData.UsedMotionPathRemoveSolenoidIDs.Count > 0 OrElse B2SData.UsedMotionPathStopSolenoidIDs.Count > 0 OrElse B2SData.UsedMotionPathResumeSolenoidIDs.Count > 0 OrElse B2SData.GetPhysicsLauncherIDs(1).Length > 0 OrElse B2SData.PivotSolenoidIDs.Count > 0 OrElse B2SData.PathAnimTriggerIDs(1).Count > 0 Then
            solenoidsData = regkey.GetValue("B2SSolenoids", New String("0", 251))
            If B2SSettings.IsROMControlled AndAlso solenoidsData.Contains("2") Then
                regkey.SetValue("B2SSolenoids", solenoidsData.Replace("2", "0"))
            End If
        End If

        Return solenoidsData

    End Function
    Private Function GetGIStringsPollingData(ByVal regkey As RegistryKey) As String

        Dim gistringsData As String = String.Empty

        If B2SData.UseRomGIStrings OrElse B2SData.UseAnimationGIStrings Then
            gistringsData = regkey.GetValue("B2SGIStrings", New String("0", 251))
        End If

        Return gistringsData

    End Function
    Private Function GetB2SSetsPollingData(ByVal regkey As RegistryKey) As String

        Dim b2sSetsData As String = String.Empty

        If B2SData.UseRomLamps OrElse B2SData.UseAnimationLamps OrElse B2SData.UsedMotionPathB2SIDs.Count > 0 OrElse B2SData.UsedMotionPathStopB2SIDs.Count > 0 OrElse B2SData.UsedMotionPathResumeB2SIDs.Count > 0 OrElse B2SData.UsedMotionPathRemoveB2SIDs.Count > 0 OrElse B2SData.GetPhysicsLauncherIDs(3).Length > 0 OrElse B2SData.PivotB2SIDs.Count > 0 OrElse B2SData.PathAnimTriggerIDs(3).Count > 0 Then
            b2sSetsData = regkey.GetValue("B2SSetData", New String(Chr(0), 251))
            'If B2SSettings.IsROMControlled AndAlso b2sSetsData.Contains("2") Then
            '    regkey.SetValue("B2SSetData", b2sSetsData.Replace("2", "0"))
            'End If
        End If

        Return b2sSetsData

    End Function
    Private Function GetMechPollingData(ByVal regkey As RegistryKey) As Integer()

        Dim mechsData As Integer() = New Integer() {-1, -1, -1, -1, -1, -1}

        If B2SData.UseRomMechs Then
            For i As Integer = 1 To Math.Min(B2SData.UsedRomMechIDs.Count, 5)
                mechsData(i) = regkey.GetValue("B2SMechs" & i.ToString(), -1)
            Next
        End If

        Return mechsData

    End Function
    Private Function GetAnimationsPollingData(ByVal regkey As RegistryKey) As String

        Dim animationsdata As String = String.Empty

        If B2SAnimation.AreThereAnimations Then
            animationsdata = regkey.GetValue("B2SAnimations", String.Empty)
        End If

        Return animationsdata

    End Function
    Private Function GetRotationsPollingData(ByVal regkey As RegistryKey) As String

        Dim rotationsdata As String = String.Empty

        rotationsdata = regkey.GetValue("B2SRotations", String.Empty)

        Return rotationsdata

    End Function
    Private Function GetSoundsPollingData(ByVal regkey As RegistryKey) As String

        Dim soundsdata As String = String.Empty

        soundsdata = regkey.GetValue("B2SSounds", String.Empty)

        Return soundsdata

    End Function

    Private Function GetLampsTopVisible(ByVal lampsData As String, ByVal currentTopVisible As Boolean) As Boolean

        Dim topVisible As Boolean = currentTopVisible

        If B2SData.UseRomLamps AndAlso TopRomIDType = B2SBaseBox.eRomIDType.Lamp Then
            Dim lampid As Integer = TopRomID
            Dim currentvalue As Integer = CInt(lampsData.Substring(lampid, 1))
            If lamps(lampid) <> currentvalue Then
                If Not B2SData.UsedRomLampIDs.ContainsKey(lampid) AndAlso Not B2SData.UsedAnimationLampIDs.ContainsKey(lampid) AndAlso Not B2SData.UsedRandomAnimationLampIDs.ContainsKey(lampid) Then lamps(lampid) = currentvalue
                topVisible = (currentvalue <> 0)
                If TopRomInverted Then topVisible = Not topVisible
            End If
        End If

        Return topVisible

    End Function
    Private Function GetSolenoidsTopVisible(ByVal solenoidsData As String, ByVal currentTopVisible As Boolean) As Boolean

        Dim topVisible As Boolean = currentTopVisible

        If B2SData.UseRomSolenoids AndAlso TopRomIDType = B2SBaseBox.eRomIDType.Solenoid Then
            Dim solenoidid As Integer = TopRomID
            Dim currentvalue As Integer = CInt(solenoidsData.Substring(solenoidid, 1))
            If solenoids(solenoidid) <> currentvalue Then
                If Not B2SData.UsedRomSolenoidIDs.ContainsKey(solenoidid) AndAlso Not B2SData.UsedAnimationSolenoidIDs.ContainsKey(solenoidid) AndAlso Not B2SData.UsedRandomAnimationSolenoidIDs.ContainsKey(solenoidid) Then solenoids(solenoidid) = currentvalue
                topVisible = (currentvalue <> 0)
                If TopRomInverted Then topVisible = Not topVisible
            End If
        End If

        Return topVisible

    End Function
    Private Function GetGIStringsTopVisible(ByVal gistringsData As String, ByVal currentTopVisible As Boolean) As Boolean

        Dim topVisible As Boolean = currentTopVisible

        If B2SData.UseRomGIStrings AndAlso TopRomIDType = B2SBaseBox.eRomIDType.GIString Then
            Dim gistringid As Integer = TopRomID
            Dim currentvalue As Integer = CInt(gistringsData.Substring(gistringid, 1))
            If gistrings(gistringid) <> currentvalue Then
                If Not B2SData.UsedRomGIStringIDs.ContainsKey(gistringid) AndAlso Not B2SData.UsedAnimationGIStringIDs.ContainsKey(gistringid) AndAlso Not B2SData.UsedRandomAnimationGIStringIDs.ContainsKey(gistringid) Then gistrings(gistringid) = currentvalue
                topVisible = (currentvalue > 4)
                If TopRomInverted Then topVisible = Not topVisible
            End If
        End If

        Return topVisible

    End Function
    Private Function GetB2SSetsTopVisible(ByVal b2sSetsData As String, ByVal currentTopVisible As Boolean) As Boolean

        Dim topVisible As Boolean = currentTopVisible

        If B2SData.UseRomLamps AndAlso TopRomIDType = B2SBaseBox.eRomIDType.Lamp Then
            Dim b2ssetid As Integer = TopRomID
            Dim currentvalue As Integer = Asc(b2sSetsData.Substring(b2ssetid, 1))
            If b2sSets(b2ssetid) <> currentvalue Then
                If Not B2SData.UsedRomLampIDs.ContainsKey(b2ssetid) AndAlso Not B2SData.UsedAnimationLampIDs.ContainsKey(b2ssetid) AndAlso Not B2SData.UsedRandomAnimationLampIDs.ContainsKey(b2ssetid) Then b2sSets(b2ssetid) = currentvalue
                topVisible = (currentvalue <> 0)
                If TopRomInverted Then topVisible = Not topVisible
            End If
        End If

        Return topVisible

    End Function
    Private Function GetLampsSecondVisible(ByVal lampsData As String, ByVal currentSecondVisible As Boolean) As Boolean

        Dim secondVisible As Boolean = currentSecondVisible

        If B2SData.UseRomLamps AndAlso SecondRomIDType = B2SBaseBox.eRomIDType.Lamp Then
            Dim lampid As Integer = SecondRomID
            Dim currentvalue As Integer = CInt(lampsData.Substring(lampid, 1))
            If lamps(lampid) <> currentvalue Then
                If Not B2SData.UsedRomLampIDs.ContainsKey(lampid) AndAlso Not B2SData.UsedAnimationLampIDs.ContainsKey(lampid) AndAlso Not B2SData.UsedRandomAnimationLampIDs.ContainsKey(lampid) Then lamps(lampid) = currentvalue
                secondVisible = (currentvalue <> 0)
                If SecondRomInverted Then secondVisible = Not secondVisible
            End If
        End If

        Return secondVisible

    End Function
    Private Function GetSolenoidsSecondVisible(ByVal solenoidsData As String, ByVal currentSecondVisible As Boolean) As Boolean

        Dim secondVisible As Boolean = currentSecondVisible

        If B2SData.UseRomSolenoids AndAlso SecondRomIDType = B2SBaseBox.eRomIDType.Solenoid Then
            Dim solenoidid As Integer = SecondRomID
            Dim currentvalue As Integer = CInt(solenoidsData.Substring(solenoidid, 1))
            If solenoids(solenoidid) <> currentvalue Then
                If Not B2SData.UsedRomSolenoidIDs.ContainsKey(solenoidid) AndAlso Not B2SData.UsedAnimationSolenoidIDs.ContainsKey(solenoidid) AndAlso Not B2SData.UsedRandomAnimationSolenoidIDs.ContainsKey(solenoidid) Then solenoids(solenoidid) = currentvalue
                secondVisible = (currentvalue <> 0)
                If SecondRomInverted Then secondVisible = Not secondVisible
            End If
        End If

        Return secondVisible

    End Function
    Private Function GetGIStringsSecondVisible(ByVal gistringsData As String, ByVal currentSecondVisible As Boolean) As Boolean

        Dim secondVisible As Boolean = currentSecondVisible

        If B2SData.UseRomGIStrings AndAlso SecondRomIDType = B2SBaseBox.eRomIDType.GIString Then
            Dim gistringid As Integer = SecondRomID
            Dim currentvalue As Integer = CInt(gistringsData.Substring(gistringid, 1))
            If gistrings(gistringid) <> currentvalue Then
                If Not B2SData.UsedRomGIStringIDs.ContainsKey(gistringid) AndAlso Not B2SData.UsedAnimationGIStringIDs.ContainsKey(gistringid) AndAlso Not B2SData.UsedRandomAnimationGIStringIDs.ContainsKey(gistringid) Then gistrings(gistringid) = currentvalue
                secondVisible = (currentvalue > 4)
                If SecondRomInverted Then secondVisible = Not secondVisible
            End If
        End If

        Return secondVisible

    End Function
    Private Function GetB2SSetsSecondVisible(ByVal b2sSetsData As String, ByVal currentSecondVisible As Boolean) As Boolean

        Dim secondVisible As Boolean = currentSecondVisible

        If B2SData.UseRomLamps AndAlso SecondRomIDType = B2SBaseBox.eRomIDType.Lamp Then
            Dim b2ssetid As Integer = SecondRomID
            Dim currentvalue As Integer = Asc(b2sSetsData.Substring(b2ssetid, 1))
            If b2sSets(b2ssetid) <> currentvalue Then
                If Not B2SData.UsedRomLampIDs.ContainsKey(b2ssetid) AndAlso Not B2SData.UsedAnimationLampIDs.ContainsKey(b2ssetid) AndAlso Not B2SData.UsedRandomAnimationLampIDs.ContainsKey(b2ssetid) Then b2sSets(b2ssetid) = currentvalue
                secondVisible = (currentvalue <> 0)
                If SecondRomInverted Then secondVisible = Not secondVisible
            End If
        End If

        Return secondVisible

    End Function

    Private Sub GetThruAllLamps(ByVal lampsData As String)

        Dim pivotLampIDs As New Generic.HashSet(Of Integer)(B2SData.UsedMotionPathLampIDs.Keys)
        pivotLampIDs.UnionWith(B2SData.UsedMotionPathRemoveLampIDs.Keys)
        pivotLampIDs.UnionWith(B2SData.UsedMotionPathStopLampIDs.Keys)
        pivotLampIDs.UnionWith(B2SData.UsedMotionPathResumeLampIDs.Keys)
        pivotLampIDs.UnionWith(B2SData.GetPhysicsLauncherIDs(2))
        pivotLampIDs.UnionWith(B2SData.PivotLampIDs.Keys)
        pivotLampIDs.UnionWith(B2SData.PathAnimTriggerIDs(2))
        For Each lampid As Integer In pivotLampIDs
            If lampid < lampsData.Length AndAlso lampid < motionPathLamps.Length Then
                Dim currentvalue As Integer = CInt(lampsData.Substring(lampid, 1))
                If motionPathLamps(lampid) <> currentvalue Then
                    motionPathLamps(lampid) = currentvalue
                    B2SData.SetPivotTriggerState(B2SData.PivotLampIDs, lampid, currentvalue)
                    B2SData.FirePhysicsLaunchers(2, lampid, currentvalue)
                    B2SData.PathAnimTriggerChanged(2, lampid, currentvalue)
                    If currentvalue <> 0 Then
                        If B2SData.UsedMotionPathLampIDs.ContainsKey(lampid) Then B2SData.StartMotionPaths(B2SData.UsedMotionPathLampIDs(lampid))
                        If B2SData.UsedMotionPathRemoveLampIDs.ContainsKey(lampid) Then B2SData.RemoveMotionPaths(B2SData.UsedMotionPathRemoveLampIDs(lampid))
                        If B2SData.UsedMotionPathStopLampIDs.ContainsKey(lampid) Then
                            For Each picture As B2SPictureBox In B2SData.UsedMotionPathStopLampIDs(lampid)
                                picture.StopMotionPath()
                            Next
                        End If
                        If B2SData.UsedMotionPathResumeLampIDs.ContainsKey(lampid) Then
                            For Each picture As B2SPictureBox In B2SData.UsedMotionPathResumeLampIDs(lampid)
                                picture.ResumeMotionPath()
                            Next
                        End If
                    End If
                End If
            End If
        Next

        If B2SData.UseRomLamps Then
            For Each lampid As Integer In B2SData.UsedRomLampIDs.Keys
                If lampid < lampsData.Length And lampid < lamps.Length Then
                    Dim currentvalue As Integer = CInt(lampsData.Substring(lampid, 1))
                    If lamps(lampid) <> currentvalue Then
                        If Not B2SData.UsedRomReelLampIDs.ContainsKey(lampid) AndAlso Not B2SData.UsedAnimationLampIDs.ContainsKey(lampid) AndAlso Not B2SData.UsedRandomAnimationLampIDs.ContainsKey(lampid) Then lamps(lampid) = currentvalue
                        If B2SData.UsedRomLampIDs.ContainsKey(lampid) Then
                            For Each picbox As B2SPictureBox In B2SData.UsedRomLampIDs(lampid)
                                If picbox IsNot Nothing AndAlso (Not B2SData.UseIlluminationLocks OrElse String.IsNullOrEmpty(picbox.GroupName) OrElse Not B2SData.IlluminationLocks.ContainsKey(picbox.GroupName)) Then
                                    If picbox.RomIDValue > 0 Then
                                        picbox.Visible = (picbox.RomIDValue = currentvalue)
                                    Else
                                        Dim visible As Boolean = (currentvalue <> 0)
                                        If picbox.RomInverted Then visible = Not visible
                                        If picbox.NativeRotation Then
                                            picbox.SetNativeRotationState(visible)
                                        ElseIf B2SData.UseRotatingImage AndAlso B2SData.RotatingPictureBox(0) IsNot Nothing AndAlso picbox.Equals(B2SData.RotatingPictureBox(0)) Then
                                            If visible Then
                                                StartRotation()
                                            Else
                                                StopRotation()
                                            End If
                                        Else
                                            picbox.Visible = visible
                                        End If
                                    End If
                                End If
                            Next
                        End If
                    End If
                End If
            Next
        End If
        If B2SData.UseRomReelLamps Then
            For Each lampid As Integer In B2SData.UsedRomReelLampIDs.Keys
                If lampid < lampsData.Length And lampid < lamps.Length Then
                    Dim currentvalue As Integer = CInt(lampsData.Substring(lampid, 1))
                    If lamps(lampid) <> currentvalue Then
                        If Not B2SData.UsedAnimationLampIDs.ContainsKey(lampid) AndAlso Not B2SData.UsedRandomAnimationLampIDs.ContainsKey(lampid) Then lamps(lampid) = currentvalue
                        If B2SData.UsedRomReelLampIDs.ContainsKey(lampid) Then
                            For Each reelbox As B2SReelBox In B2SData.UsedRomReelLampIDs(lampid)
                                If reelbox IsNot Nothing AndAlso (Not B2SData.UseIlluminationLocks OrElse String.IsNullOrEmpty(reelbox.GroupName) OrElse Not B2SData.IlluminationLocks.ContainsKey(reelbox.GroupName)) Then
                                    If reelbox.RomIDValue > 0 Then
                                        reelbox.Illuminated = (reelbox.RomIDValue = currentvalue)
                                    Else
                                        Dim illuminated As Boolean = (currentvalue <> 0)
                                        If reelbox.RomInverted Then illuminated = Not illuminated
                                        reelbox.Illuminated = illuminated
                                    End If
                                End If
                            Next
                        End If
                    End If
                End If
            Next
        End If
        If B2SData.UseAnimationLamps Then
            For Each lampid As Integer In B2SData.UsedAnimationLampIDs.Keys
                If lampid < lampsData.Length And lampid < lamps.Length Then
                    Dim currentvalue As Integer = CInt(lampsData.Substring(lampid, 1))
                    If lamps(lampid) <> currentvalue Then
                        If Not B2SData.UsedRandomAnimationLampIDs.ContainsKey(lampid) Then lamps(lampid) = currentvalue
                        If B2SData.UsedAnimationLampIDs.ContainsKey(lampid) Then
                            For Each animation As B2SData.AnimationInfo In B2SData.UsedAnimationLampIDs(lampid)
                                Dim start As Boolean = (currentvalue <> 0)
                                If animation.Inverted Then start = Not start
                                If start Then
                                    StartAnimation(animation.AnimationName)
                                Else
                                    StopAnimation(animation.AnimationName)
                                End If
                            Next
                        End If
                    End If
                End If
            Next
            ' random animation start
            For Each lampid As Integer In B2SData.UsedRandomAnimationLampIDs.Keys
                If lampid < lampsData.Length And lampid < lamps.Length Then
                    Dim currentvalue As Integer = CInt(lampsData.Substring(lampid, 1))
                    If lamps(lampid) <> currentvalue Then
                        lamps(lampid) = currentvalue
                        If B2SData.UsedRandomAnimationLampIDs.ContainsKey(lampid) Then
                            Dim start As Boolean = (currentvalue <> 0)
                            Dim isrunning As Boolean = False
                            If start Then
                                For Each matchinganimation As B2SData.AnimationInfo In B2SData.UsedRandomAnimationLampIDs(lampid)
                                    If IsAnimationRunning(matchinganimation.AnimationName) Then
                                        isrunning = True
                                        Exit For
                                    End If
                                Next
                            End If
                            If start Then
                                If Not isrunning Then
                                    Dim random As Integer = RandomStarter(B2SData.UsedRandomAnimationLampIDs(lampid).Length)
                                    Dim animation As B2SData.AnimationInfo = B2SData.UsedRandomAnimationLampIDs(lampid)(random)
                                    lastRandomStartedAnimation = animation.AnimationName
                                    StartAnimation(lastRandomStartedAnimation)
                                End If
                            Else
                                If Not String.IsNullOrEmpty(lastRandomStartedAnimation) Then
                                    StopAnimation(lastRandomStartedAnimation)
                                    lastRandomStartedAnimation = String.Empty
                                End If
                            End If
                        End If
                    End If
                End If
            Next
        End If

    End Sub

    Private Sub GetThruAllSolenoids(ByVal solenoidsData As String)

        Dim pivotSolenoidIDs As New Generic.HashSet(Of Integer)(B2SData.UsedMotionPathSolenoidIDs.Keys)
        pivotSolenoidIDs.UnionWith(B2SData.UsedMotionPathRemoveSolenoidIDs.Keys)
        pivotSolenoidIDs.UnionWith(B2SData.UsedMotionPathStopSolenoidIDs.Keys)
        pivotSolenoidIDs.UnionWith(B2SData.UsedMotionPathResumeSolenoidIDs.Keys)
        pivotSolenoidIDs.UnionWith(B2SData.PivotSolenoidIDs.Keys)
        pivotSolenoidIDs.UnionWith(B2SData.GetPhysicsLauncherIDs(1))
        pivotSolenoidIDs.UnionWith(B2SData.PathAnimTriggerIDs(1))
        For Each solenoidid As Integer In pivotSolenoidIDs
            If solenoidid < solenoidsData.Length Then
                Dim currentvalue As Integer = CInt(solenoidsData.Substring(solenoidid, 1))
                If motionPathSolenoids(solenoidid) <> currentvalue Then
                    motionPathSolenoids(solenoidid) = currentvalue
                    B2SData.FirePhysicsLaunchers(1, solenoidid, currentvalue)
                    B2SData.SetPivotTriggerState(B2SData.PivotSolenoidIDs, solenoidid, currentvalue)
                    B2SData.PathAnimTriggerChanged(1, solenoidid, currentvalue)
                    If currentvalue <> 0 Then
                        If B2SData.UsedMotionPathSolenoidIDs.ContainsKey(solenoidid) Then B2SData.StartMotionPaths(B2SData.UsedMotionPathSolenoidIDs(solenoidid))
                        If B2SData.UsedMotionPathRemoveSolenoidIDs.ContainsKey(solenoidid) Then B2SData.RemoveMotionPaths(B2SData.UsedMotionPathRemoveSolenoidIDs(solenoidid))
                        If B2SData.UsedMotionPathStopSolenoidIDs.ContainsKey(solenoidid) Then
                            For Each picture As B2SPictureBox In B2SData.UsedMotionPathStopSolenoidIDs(solenoidid)
                                picture.StopMotionPath()
                            Next
                        End If
                        If B2SData.UsedMotionPathResumeSolenoidIDs.ContainsKey(solenoidid) Then
                            For Each picture As B2SPictureBox In B2SData.UsedMotionPathResumeSolenoidIDs(solenoidid)
                                picture.ResumeMotionPath()
                            Next
                        End If
                    End If
                End If
            End If
        Next

        If B2SData.UseRomSolenoids Then
            For Each solenoidid As Integer In B2SData.UsedRomSolenoidIDs.Keys
                If solenoidid < solenoidsData.Length Then
                    Dim currentvalue As Integer = CInt(solenoidsData.Substring(solenoidid, 1))
                    If solenoids(solenoidid) <> currentvalue Then
                        If Not B2SData.UsedAnimationSolenoidIDs.ContainsKey(solenoidid) AndAlso Not B2SData.UsedRandomAnimationSolenoidIDs.ContainsKey(solenoidid) Then solenoids(solenoidid) = currentvalue
                        If B2SData.UsedRomSolenoidIDs.ContainsKey(solenoidid) Then
                            For Each picbox As B2SPictureBox In B2SData.UsedRomSolenoidIDs(solenoidid)
                                'If picbox IsNot Nothing Then
                                If picbox IsNot Nothing AndAlso (Not B2SData.UseIlluminationLocks OrElse String.IsNullOrEmpty(picbox.GroupName) OrElse Not B2SData.IlluminationLocks.ContainsKey(picbox.GroupName)) Then
                                    Dim visible As Boolean = (currentvalue <> 0)
                                    If picbox.RomInverted Then visible = Not visible
                                    If picbox.NativeRotation Then
                                        picbox.SetNativeRotationState(visible)
                                    ElseIf B2SData.UseRotatingImage AndAlso B2SData.RotatingPictureBox(0) IsNot Nothing AndAlso picbox.Equals(B2SData.RotatingPictureBox(0)) Then
                                        If visible Then
                                            StartRotation()
                                        Else
                                            StopRotation()
                                        End If
                                    Else
                                        picbox.Visible = visible
                                    End If
                                End If
                            Next
                        End If
                    End If
                End If
            Next
        End If
        If B2SData.UseAnimationSolenoids Then
            For Each solenoidid As Integer In B2SData.UsedAnimationSolenoidIDs.Keys
                If solenoidid < solenoidsData.Length Then
                    Dim currentvalue As Integer = CInt(solenoidsData.Substring(solenoidid, 1))
                    If solenoids(solenoidid) <> currentvalue Then
                        If Not B2SData.UsedRandomAnimationSolenoidIDs.ContainsKey(solenoidid) Then solenoids(solenoidid) = currentvalue
                        If B2SData.UsedAnimationSolenoidIDs.ContainsKey(solenoidid) Then
                            For Each animation As B2SData.AnimationInfo In B2SData.UsedAnimationSolenoidIDs(solenoidid)
                                Dim start As Boolean = (currentvalue <> 0)
                                If animation.Inverted Then start = Not start
                                If start Then
                                    StartAnimation(animation.AnimationName)
                                Else
                                    StopAnimation(animation.AnimationName)
                                End If
                            Next
                        End If
                    End If
                End If
            Next
            ' random animation start
            For Each solenoidid As Integer In B2SData.UsedRandomAnimationSolenoidIDs.Keys
                If solenoidid < solenoidsData.Length Then
                    Dim currentvalue As Integer = CInt(solenoidsData.Substring(solenoidid, 1))
                    If solenoids(solenoidid) <> currentvalue Then
                        solenoids(solenoidid) = currentvalue
                        If B2SData.UsedRandomAnimationSolenoidIDs.ContainsKey(solenoidid) Then
                            Dim start As Boolean = (currentvalue <> 0)
                            Dim isrunning As Boolean = False
                            If start Then
                                For Each matchinganimation As B2SData.AnimationInfo In B2SData.UsedRandomAnimationSolenoidIDs(solenoidid)
                                    If IsAnimationRunning(matchinganimation.AnimationName) Then
                                        isrunning = True
                                        Exit For
                                    End If
                                Next
                            End If
                            If start Then
                                If Not isrunning Then
                                    Dim random As Integer = RandomStarter(B2SData.UsedRandomAnimationSolenoidIDs(solenoidid).Length)
                                    Dim animation As B2SData.AnimationInfo = B2SData.UsedRandomAnimationSolenoidIDs(solenoidid)(random)
                                    lastRandomStartedAnimation = animation.AnimationName
                                    StartAnimation(lastRandomStartedAnimation)
                                End If
                            Else
                                If Not String.IsNullOrEmpty(lastRandomStartedAnimation) Then
                                    StopAnimation(lastRandomStartedAnimation)
                                    lastRandomStartedAnimation = String.Empty
                                End If
                            End If
                        End If
                    End If
                End If
            Next
        End If

    End Sub

    Private Sub GetThruAllGIStrings(ByVal gistringsData As String)

        If B2SData.UseRomGIStrings Then
            For Each gistringid As Integer In B2SData.UsedRomGIStringIDs.Keys
                If gistringid < gistringsData.Length Then
                    Dim currentvalue As Integer = CInt(gistringsData.Substring(gistringid, 1))
                    If gistrings(gistringid) <> currentvalue Then
                        If Not B2SData.UsedAnimationGIStringIDs.ContainsKey(gistringid) AndAlso Not B2SData.UsedRandomAnimationGIStringIDs.ContainsKey(gistringid) Then gistrings(gistringid) = currentvalue
                        If B2SData.UsedRomGIStringIDs.ContainsKey(gistringid) AndAlso B2SData.UsedRomGIStringIDs(gistringid) IsNot Nothing Then
                            For Each picbox As B2SPictureBox In B2SData.UsedRomGIStringIDs(gistringid)
                                If picbox IsNot Nothing AndAlso (Not B2SData.UseIlluminationLocks OrElse String.IsNullOrEmpty(picbox.GroupName) OrElse Not B2SData.IlluminationLocks.ContainsKey(picbox.GroupName)) Then
                                    Dim visible As Boolean = (currentvalue > 4)
                                    If picbox.RomInverted Then visible = Not visible
                                    If picbox.NativeRotation Then
                                        picbox.SetNativeRotationState(visible)
                                    ElseIf B2SData.UseRotatingImage AndAlso B2SData.RotatingPictureBox(0) IsNot Nothing AndAlso picbox.Equals(B2SData.RotatingPictureBox(0)) Then
                                        If visible Then
                                            StartRotation()
                                        Else
                                            StopRotation()
                                        End If
                                    Else
                                        picbox.Visible = visible
                                    End If
                                End If
                            Next
                        End If
                    End If
                End If
            Next
        End If
        If B2SData.UseAnimationGIStrings Then
            For Each gistringid As Integer In B2SData.UsedAnimationGIStringIDs.Keys
                If gistringid < gistringsData.Length Then
                    Dim currentvalue As Integer = CInt(gistringsData.Substring(gistringid, 1))
                    If gistrings(gistringid) <> currentvalue Then
                        If Not B2SData.UsedRandomAnimationGIStringIDs.ContainsKey(gistringid) Then gistrings(gistringid) = currentvalue
                        If B2SData.UsedAnimationGIStringIDs.ContainsKey(gistringid) Then
                            For Each animation As B2SData.AnimationInfo In B2SData.UsedAnimationGIStringIDs(gistringid)
                                Dim start As Boolean = (currentvalue > 4)
                                If animation.Inverted Then start = Not start
                                If start Then
                                    StartAnimation(animation.AnimationName)
                                Else
                                    StopAnimation(animation.AnimationName)
                                End If
                            Next
                        End If
                    End If
                End If
            Next
            ' random animation start
            For Each gistringid As Integer In B2SData.UsedRandomAnimationGIStringIDs.Keys
                If gistringid < gistringsData.Length Then
                    Dim currentvalue As Integer = CInt(gistringsData.Substring(gistringid, 1))
                    If gistrings(gistringid) <> currentvalue Then
                        gistrings(gistringid) = currentvalue
                        If B2SData.UsedRandomAnimationGIStringIDs.ContainsKey(gistringid) Then
                            Dim start As Boolean = (currentvalue > 4)
                            Dim isrunning As Boolean = False
                            If start Then
                                For Each matchinganimation As B2SData.AnimationInfo In B2SData.UsedRandomAnimationGIStringIDs(gistringid)
                                    If IsAnimationRunning(matchinganimation.AnimationName) Then
                                        isrunning = True
                                        Exit For
                                    End If
                                Next
                            End If
                            If start Then
                                If Not isrunning Then
                                    Dim random As Integer = RandomStarter(B2SData.UsedRandomAnimationGIStringIDs(gistringid).Length)
                                    Dim animation As B2SData.AnimationInfo = B2SData.UsedRandomAnimationGIStringIDs(gistringid)(random)
                                    lastRandomStartedAnimation = animation.AnimationName
                                    StartAnimation(lastRandomStartedAnimation)
                                End If
                            Else
                                If Not String.IsNullOrEmpty(lastRandomStartedAnimation) Then
                                    StopAnimation(lastRandomStartedAnimation)
                                    lastRandomStartedAnimation = String.Empty
                                End If
                            End If
                        End If
                    End If
                End If
            Next
        End If

    End Sub

    Private Sub GetThruAllB2SData(ByVal b2sSetData As String)

        Dim motionTriggerIDs As New Generic.HashSet(Of Integer)(B2SData.UsedMotionPathB2SIDs.Keys)
        motionTriggerIDs.UnionWith(B2SData.UsedMotionPathStopB2SIDs.Keys)
        motionTriggerIDs.UnionWith(B2SData.UsedMotionPathResumeB2SIDs.Keys)
        motionTriggerIDs.UnionWith(B2SData.UsedMotionPathRemoveB2SIDs.Keys)
        motionTriggerIDs.UnionWith(B2SData.PivotB2SIDs.Keys)
        motionTriggerIDs.UnionWith(B2SData.GetPhysicsLauncherIDs(3))
        motionTriggerIDs.UnionWith(B2SData.PathAnimTriggerIDs(3))
        For Each b2ssetid As Integer In motionTriggerIDs
            If b2ssetid < b2sSetData.Length AndAlso b2ssetid < motionPathB2SStates.Length Then
                Dim currentvalue As Integer = Asc(b2sSetData.Substring(b2ssetid, 1))
                Dim previousValue As Integer = motionPathB2SStates(b2ssetid)
                If previousValue <> currentvalue Then
                    motionPathB2SStates(b2ssetid) = currentvalue
                    B2SData.FirePhysicsLaunchers(3, b2ssetid, currentvalue)
                    B2SData.SetPivotTriggerState(B2SData.PivotB2SIDs, b2ssetid, currentvalue)
                    B2SData.PathAnimTriggerChanged(3, b2ssetid, currentvalue)
                    If previousValue = 0 AndAlso currentvalue <> 0 Then
                        If B2SData.UsedMotionPathB2SIDs.ContainsKey(b2ssetid) Then
                            B2SData.StartMotionPaths(B2SData.UsedMotionPathB2SIDs(b2ssetid))
                        End If
                        If B2SData.UsedMotionPathRemoveB2SIDs.ContainsKey(b2ssetid) Then
                            B2SData.RemoveMotionPaths(B2SData.UsedMotionPathRemoveB2SIDs(b2ssetid))
                        End If
                        If B2SData.UsedMotionPathStopB2SIDs.ContainsKey(b2ssetid) Then
                            For Each picbox As B2SPictureBox In B2SData.UsedMotionPathStopB2SIDs(b2ssetid)
                                If picbox IsNot Nothing Then picbox.StopMotionPath()
                            Next
                        End If
                        If B2SData.UsedMotionPathResumeB2SIDs.ContainsKey(b2ssetid) Then
                            For Each picbox As B2SPictureBox In B2SData.UsedMotionPathResumeB2SIDs(b2ssetid)
                                If picbox IsNot Nothing Then picbox.ResumeMotionPath()
                            Next
                        End If
                    End If
                End If
            End If
        Next

        If B2SData.UseRomLamps Then
            For Each b2ssetid As Integer In B2SData.UsedRomLampIDs.Keys
                If b2ssetid < b2sSetData.Length Then
                    Dim currentvalue As Integer = Asc(b2sSetData.Substring(b2ssetid, 1))
                    If b2sSets(b2ssetid) <> currentvalue Then
                        If Not B2SData.UsedRomReelLampIDs.ContainsKey(b2ssetid) AndAlso Not B2SData.UsedAnimationLampIDs.ContainsKey(b2ssetid) AndAlso Not B2SData.UsedRandomAnimationLampIDs.ContainsKey(b2ssetid) Then b2sSets(b2ssetid) = currentvalue
                        If B2SData.UsedRomLampIDs.ContainsKey(b2ssetid) Then
                            For Each picbox As B2SPictureBox In B2SData.UsedRomLampIDs(b2ssetid)
                                If picbox IsNot Nothing AndAlso (Not B2SData.UseIlluminationLocks OrElse String.IsNullOrEmpty(picbox.GroupName) OrElse Not B2SData.IlluminationLocks.ContainsKey(picbox.GroupName)) Then
                                    If picbox.RomIDValue > 0 Then
                                        picbox.Visible = (picbox.RomIDValue = currentvalue)
                                    Else
                                        Dim visible As Boolean = (currentvalue <> 0)
                                        If picbox.RomInverted Then visible = Not visible
                                        If picbox.NativeRotation Then
                                            picbox.SetNativeRotationState(visible)
                                        ElseIf B2SData.UseRotatingImage AndAlso B2SData.RotatingPictureBox(0) IsNot Nothing AndAlso picbox.Equals(B2SData.RotatingPictureBox(0)) Then
                                            If visible Then
                                                StartRotation()
                                            Else
                                                StopRotation()
                                            End If
                                        Else
                                            picbox.Visible = visible
                                        End If
                                    End If
                                End If
                            Next
                        End If
                    End If
                End If
            Next
        End If
        If B2SData.UseRomReelLamps Then
            For Each b2ssetid As Integer In B2SData.UsedRomReelLampIDs.Keys
                If b2ssetid < b2sSetData.Length Then
                    Dim currentvalue As Integer = Asc(b2sSetData.Substring(b2ssetid, 1))
                    If b2sSets(b2ssetid) <> currentvalue Then
                        If Not B2SData.UsedAnimationLampIDs.ContainsKey(b2ssetid) AndAlso Not B2SData.UsedRandomAnimationLampIDs.ContainsKey(b2ssetid) Then b2sSets(b2ssetid) = currentvalue
                        If B2SData.UsedRomReelLampIDs.ContainsKey(b2ssetid) Then
                            For Each reelbox As B2SReelBox In B2SData.UsedRomReelLampIDs(b2ssetid)
                                If reelbox IsNot Nothing AndAlso (Not B2SData.UseIlluminationLocks OrElse String.IsNullOrEmpty(reelbox.GroupName) OrElse Not B2SData.IlluminationLocks.ContainsKey(reelbox.GroupName)) Then
                                    If reelbox.RomIDValue > 0 Then
                                        reelbox.Illuminated = (reelbox.RomIDValue = currentvalue)
                                    Else
                                        Dim illuminated As Boolean = (currentvalue <> 0)
                                        If reelbox.RomInverted Then illuminated = Not illuminated
                                        reelbox.Illuminated = illuminated
                                    End If
                                End If
                            Next
                        End If
                    End If
                End If
            Next
        End If
        If B2SData.UseAnimationLamps Then
            For Each b2ssetid As Integer In B2SData.UsedAnimationLampIDs.Keys
                If b2ssetid < b2sSetData.Length Then
                    Dim currentvalue As Integer = Asc(b2sSetData.Substring(b2ssetid, 1))
                    If b2sSets(b2ssetid) <> currentvalue Then
                        If Not B2SData.UsedRandomAnimationLampIDs.ContainsKey(b2ssetid) Then b2sSets(b2ssetid) = currentvalue
                        If B2SData.UsedAnimationLampIDs.ContainsKey(b2ssetid) Then
                            For Each animation As B2SData.AnimationInfo In B2SData.UsedAnimationLampIDs(b2ssetid)
                                Dim start As Boolean = (currentvalue <> 0)
                                If animation.Inverted Then start = Not start
                                If start Then
                                    StartAnimation(animation.AnimationName)
                                Else
                                    StopAnimation(animation.AnimationName)
                                End If
                            Next
                        End If
                    End If
                End If
            Next
            ' random animation start
            For Each b2ssetid As Integer In B2SData.UsedRandomAnimationLampIDs.Keys
                If b2ssetid < b2sSetData.Length Then
                    Dim currentvalue As Integer = Asc(b2sSetData.Substring(b2ssetid, 1))
                    If b2sSets(b2ssetid) <> currentvalue Then
                        b2sSets(b2ssetid) = currentvalue
                        If B2SData.UsedRandomAnimationLampIDs.ContainsKey(b2ssetid) Then
                            Dim start As Boolean = (currentvalue <> 0)
                            Dim isrunning As Boolean = False
                            If start Then
                                For Each matchinganimation As B2SData.AnimationInfo In B2SData.UsedRandomAnimationLampIDs(b2ssetid)
                                    If IsAnimationRunning(matchinganimation.AnimationName) Then
                                        isrunning = True
                                        Exit For
                                    End If
                                Next
                            End If
                            If start Then
                                If Not isrunning Then
                                    Dim random As Integer = RandomStarter(B2SData.UsedRandomAnimationLampIDs(b2ssetid).Length)
                                    Dim animation As B2SData.AnimationInfo = B2SData.UsedRandomAnimationLampIDs(b2ssetid)(random)
                                    lastRandomStartedAnimation = animation.AnimationName
                                    StartAnimation(lastRandomStartedAnimation)
                                End If
                            Else
                                If Not String.IsNullOrEmpty(lastRandomStartedAnimation) Then
                                    StopAnimation(lastRandomStartedAnimation)
                                    lastRandomStartedAnimation = String.Empty
                                End If
                            End If
                        End If
                    End If
                End If
            Next
        End If

    End Sub

    Private Sub GetThruAllMechs(ByVal mechsData As Integer())

        If B2SData.UseRomMechs Then
            For Each mechid As Integer In B2SData.UsedRomMechIDs.Keys
                If mechid >= 1 AndAlso mechid <= 5 Then
                    Dim currentvalue As Integer = mechsData(mechid)
                    If mechs(mechid) <> currentvalue Then
                        mechs(mechid) = currentvalue
                        If B2SData.UsedRomMechIDs.ContainsKey(mechid) Then
                            Dim rotatingPicture As B2SPictureBox = Nothing
                            If B2SData.RotatingPictureBox.ContainsKey(mechid) Then rotatingPicture = B2SData.RotatingPictureBox(mechid)
                            If rotatingPicture IsNot Nothing AndAlso rotatingPicture.NativeRotation AndAlso rotatingPicture.PictureBoxType = B2SPictureBox.ePictureBoxType.MechRotatingImage Then
                                rotatingPicture.SetNativeMechPosition(currentvalue)
                            ElseIf rotatingPicture IsNot Nothing AndAlso B2SData.RotatingImages.ContainsKey(mechid) AndAlso B2SData.RotatingImages(mechid) IsNot Nothing AndAlso B2SData.RotatingImages(mechid).Count > 0 AndAlso B2SData.RotatingImages(mechid).ContainsKey(currentvalue) Then
                                rotatingPicture.BackgroundImage = B2SData.RotatingImages(mechid)(currentvalue)
                                rotatingPicture.Visible = True
                            End If
                        End If
                    End If
                End If
            Next
        End If

    End Sub

    Private Sub GetThruAllLEDs(ByVal regkey As RegistryKey)

        If B2SData.UseLEDs OrElse B2SData.UseLEDDisplays OrElse B2SData.UseReels Then
            For digit As Integer = 1 To B2SData.ScoreMaxDigit
                Dim currentvalue As Integer = regkey.GetValue("B2SLED" & digit.ToString(), 0)
                If leds(digit) <> currentvalue Then
                    leds(digit) = currentvalue
                    If B2SData.LEDs.ContainsKey("LEDBox" & digit.ToString()) AndAlso B2SSettings.UsedLEDType = B2SSettings.eLEDTypes.Rendered Then
                        ' rendered LEDs are used
                        Dim ledname As String = "LEDBox" & digit.ToString()
                        B2SData.LEDs(ledname).Value = currentvalue
                    ElseIf B2SData.LEDDisplayDigits.ContainsKey(digit - 1) AndAlso B2SSettings.UsedLEDType = B2SSettings.eLEDTypes.Dream7 Then
                        ' Dream 7 displays are used
                        With B2SData.LEDDisplayDigits(digit - 1)
                            .LEDDisplay.SetValue(.Digit, currentvalue)
                        End With
                    ElseIf B2SData.Reels.ContainsKey("ReelBox" & digit.ToString()) Then
                        ' reels are used
                        Dim reelname As String = "ReelBox" & digit.ToString()
                        Dim reelbox As B2SReelBox = B2SData.Reels(reelname)
                        If B2SSettings.IsROMControlled Then
                            reelbox.Value = currentvalue 'ConvertLEDValue4Reels(currentvalue)
                        Else
                            If reelbox.ScoreType = B2SReelBox.eScoreType.Scores Then
                                reelbox.Text(True) = ConvertLEDValue4Reels(currentvalue)
                            Else
                                reelbox.Text(False) = currentvalue
                            End If
                        End If
                    End If
                End If
            Next
        End If

    End Sub

    Private Sub GetThruAllAnimations(ByVal regkey As RegistryKey, ByVal animationsdata As String)

        If B2SAnimation.AreThereAnimations Then
            If Not String.IsNullOrEmpty(animationsdata) Then
                Dim writeAnimationsData As Boolean = False
                For Each animationinfo As String In animationsdata.Split(Chr(1))
                    If Not String.IsNullOrEmpty(animationinfo) Then
                        Dim animationname As String = animationinfo.Substring(0, animationinfo.Length - 2)
                        Dim animationstate As Integer = CInt(animationinfo.Substring(animationinfo.Length - 1))
                        If animations.ContainsKey(animationname) Then
                            If animations(animationname) <> animationstate Then
                                animations(animationname) = animationstate
                                If animationstate = 1 OrElse animationstate = 2 Then
                                    B2SAnimation.StartAnimation(animationname, (animationstate = 2))
                                ElseIf animationstate = 0 Then
                                    B2SAnimation.StopAnimation(animationname)
                                End If
                                writeAnimationsData = True
                                animationsdata = animationsdata.Replace(animationinfo, animationname & "=9")
                            End If
                        Else
                            animations.Add(animationname, animationstate)
                            If animationstate = 1 OrElse animationstate = 2 Then
                                B2SAnimation.StartAnimation(animationname, (animationstate = 2))
                            ElseIf animationstate = 0 Then
                                B2SAnimation.StopAnimation(animationname)
                            End If
                            writeAnimationsData = True
                            animationsdata = animationsdata.Replace(animationinfo, animationname & "=9")
                        End If
                    End If
                Next
                If writeAnimationsData Then
                    regkey.SetValue("B2SAnimations", animationsdata)
                End If
            End If
        End If

    End Sub

    Private Sub GetThruAllRotations(ByVal regkey As RegistryKey, ByVal rotationsdata As String)

        If Not String.IsNullOrEmpty(rotationsdata) Then
            Dim rotationstate As Integer = CInt(rotationsdata)
            If rotation <> rotationstate Then
                rotation = rotationstate
                If rotationstate = 1 Then
                    StartRotation()
                ElseIf rotationstate = 0 Then
                    StopRotation()
                End If
            End If
        End If

    End Sub

    Private Sub GetThruAllSounds(ByVal regkey As RegistryKey, ByVal soundsdata As String)

        If Not String.IsNullOrEmpty(soundsdata) Then
            Dim writeSoundsData As Boolean = False
            For Each soundinfo As String In soundsdata.Split(Chr(1))
                If Not String.IsNullOrEmpty(soundinfo) Then
                    Dim soundname As String = soundinfo.Substring(0, soundinfo.Length - 2)
                    Dim soundstate As Integer = CInt(soundinfo.Substring(soundinfo.Length - 1))
                    If sounds.ContainsKey(soundname) Then
                        If sounds(soundname) <> soundstate Then
                            sounds(soundname) = soundstate
                            If soundstate = 1 Then
                                PlaySound(soundname)
                            ElseIf soundstate = 0 Then
                                StopSound(soundname)
                            End If
                            writeSoundsData = True
                            soundsdata = soundsdata.Replace(soundinfo, soundname & "=9")
                        End If
                    Else
                        sounds.Add(soundname, soundstate)
                        If soundstate = 1 Then
                            PlaySound(soundname)
                        ElseIf soundstate = 0 Then
                            StopSound(soundname)
                        End If
                        writeSoundsData = True
                        soundsdata = soundsdata.Replace(soundinfo, soundname & "=9")
                    End If
                End If
            Next
            If writeSoundsData Then
                regkey.SetValue("B2SSounds", soundsdata)
            End If
        End If

    End Sub

    Private Sub GetThruAllScoreDisplays(ByVal regkey As RegistryKey)

        Dim hide As Integer = regkey.GetValue("B2SHideScoreDisplays", -1)
        If hide <> -1 Then
            regkey.DeleteValue("B2SHideScoreDisplays", False)
            If hide = 0 Then
                ' show all score displays
                ShowScoreDisplays()
            ElseIf hide = 1 Then
                ' hide all score display
                HideScoreDisplays()
            End If
        End If

    End Sub

    Private Sub GetThruAllIlluGroups(ByVal regkey As RegistryKey)

        Dim illugroups As String = regkey.GetValue("B2SIlluGroupsByName", String.Empty)
        If Not String.IsNullOrEmpty(illugroups) Then
            regkey.DeleteValue("B2SIlluGroupsByName", False)
            ' get thru all illu groups
            For Each illugroupinfo As String In illugroups.Split(Chr(1))
                ' only do the lightning stuff if the group has a name
                If Not String.IsNullOrEmpty(illugroupinfo) And illugroupinfo.Contains("=") Then
                    Dim pos As Integer = illugroupinfo.IndexOf("=")
                    Dim groupname As String = illugroupinfo.Substring(0, pos)
                    Dim value As Integer = CInt(illugroupinfo.Substring(pos + 1))
                    Dim handledByExternalMotion As Boolean = B2SData.TryMoveExternalPositionGrid(groupname, value)
                    If Not handledByExternalMotion Then handledByExternalMotion = B2SData.TryMoveExternalPivot(groupname, value)
                    If Not handledByExternalMotion AndAlso B2SData.IlluminationGroups.ContainsKey(groupname) Then
                        ' get all matching picture boxes
                        For Each picbox As B2SPictureBox In B2SData.IlluminationGroups(groupname)
                            If picbox.RomIDValue > 0 Then
                                picbox.Visible = (picbox.RomIDValue = value)
                            Else
                                picbox.Visible = (value <> 0)
                            End If
                        Next
                    End If
                End If
            Next
        End If

    End Sub

    Private Sub GetThruAllPositions(ByVal regkey As RegistryKey)
        Try

            Dim ledPositions As String = regkey.GetValue("B2SPositions", String.Empty)
            If Not String.IsNullOrEmpty(ledPositions) AndAlso ledPositions.Contains(",") Then
                Dim id As Integer = 0
                Dim xpos As Integer = 0
                Dim ypos As Integer = 0

                regkey.DeleteValue("B2SPositions", False)
                ' get thru all positions
                For Each ledPosition As String In ledPositions.Split(Chr(1))
                    If Not String.IsNullOrEmpty(ledPosition) Then
                        Dim items() As String = ledPosition.Split(","c)
                        id = CInt(items(0))
                        xpos = CInt(items(1))
                        ypos = CInt(items(2))
                        MySetPos(id, xpos, ypos)
                    End If
                Next
            End If
        Catch ex As Exception

        End Try

    End Sub

    Private Sub MySetPos(ByVal id As Integer, ByVal xpos As Integer, ByVal ypos As Integer)

        If B2SData.UsedRomLampIDs.ContainsKey(id) Then
            Dim rescaleBackglass As SizeF
            GetScaleFactor(rescaleBackglass)

            For Each picbox As B2SPictureBox In B2SData.UsedRomLampIDs(id)
                If picbox IsNot Nothing AndAlso (Not B2SData.UseIlluminationLocks OrElse String.IsNullOrEmpty(picbox.GroupName) OrElse Not B2SData.IlluminationLocks.ContainsKey(picbox.GroupName)) Then
                    If picbox.Left <> xpos OrElse picbox.Top <> ypos Then
                        If (picbox.InvokeRequired) Then
                            picbox.BeginInvoke(Sub()
                                                   picbox.Left = xpos
                                                   picbox.Top = ypos
                                                   picbox.RectangleF = New RectangleF(CInt(picbox.Left / rescaleBackglass.Width), CInt(picbox.Top / rescaleBackglass.Height), picbox.RectangleF.Width, picbox.RectangleF.Height)
                                                   If picbox.Parent IsNot Nothing Then picbox.Parent.Invalidate()
                                               End Sub)
                        Else
                            picbox.Left = xpos
                            picbox.Top = ypos
                            picbox.RectangleF = New RectangleF(CInt(picbox.Left / rescaleBackglass.Width), CInt(picbox.Top / rescaleBackglass.Height), picbox.RectangleF.Width, picbox.RectangleF.Height)
                            If picbox.Parent IsNot Nothing Then picbox.Parent.Invalidate()
                        End If
                    End If
                End If
            Next
        End If

    End Sub

    Private Function ConvertLEDValue4Reels(ByVal ledvalue As Integer) As Integer

        Dim ret As Integer = 0
        Select Case ledvalue
            Case 0, 63 : ret = 0
            Case 6 : ret = 1
            Case 91 : ret = 2
            Case 79 : ret = 3
            Case 102 : ret = 4
            Case 109 : ret = 5
            Case 125 : ret = 6
            Case 7 : ret = 7
            Case 127 : ret = 8
            Case 111 : ret = 9
        End Select
        Return ret

    End Function

#End If
#End Region

#Region "settings action"

    Public Sub formBackglass_MouseClick(sender As Object, e As System.Windows.Forms.MouseEventArgs) Handles Me.MouseClick

        If e.Button = Windows.Forms.MouseButtons.Right Then
            formBackglass_KeyUp(Me, New KeyEventArgs(Keys.S))
        End If

    End Sub

    Private Sub formBackglass_KeyUp(sender As Object, e As System.Windows.Forms.KeyEventArgs) Handles Me.KeyUp

        If B2SStatistics.LogStatistics Then Return


        If e.KeyCode = Keys.S Then

            If formSettings IsNot Nothing Then
                Try
                    formSettings.Dispose()
                    formSettings = Nothing
                Catch
                End Try
            End If
            formSettings = New formSettings()
            formSettings.B2SScreen = B2SScreen
            formSettings.B2SAnimation = B2SAnimation
            formSettings.formBackglass = Me
            formSettings.Show(Me)

        ElseIf e.KeyCode = Keys.D1 Then
            StartAnimation("Ball1")
        ElseIf e.KeyCode = Keys.D2 Then
            StartAnimation("Ball2")
        ElseIf e.KeyCode = Keys.D3 Then
            StartAnimation("Ball3")
        ElseIf e.KeyCode = Keys.D4 Then
            StartAnimation("Ball4")
        ElseIf e.KeyCode = Keys.D5 Then
            StartAnimation("Ball5")

        ElseIf e.KeyCode = Keys.M OrElse e.KeyCode = Keys.A OrElse e.KeyCode = Keys.F Then

            If B2SData.DualBackglass Then
                If e.KeyCode = Keys.M Then
                    B2SSettings.CurrentDualMode = If(B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy, B2SSettings.eDualMode.Authentic, B2SSettings.eDualMode.Fantasy)
                ElseIf e.KeyCode = Keys.A Then
                    B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Authentic
                ElseIf e.KeyCode = Keys.F Then
                    B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy
                End If
#If B2S = "DLL" Then
                B2SSettings.Save(, , True)
#Else
                B2SSettings.Save(, True)
#End If
                Me.BackgroundImage = DarkImage
                Me.Invalidate()
                ShowStartupImages()
                B2SAnimation.RestartAnimations()
                If formMode IsNot Nothing Then
                    Try
                        formMode.Dispose()
                        formMode = Nothing
                    Catch
                    End Try
                End If
                formMode = New formMode()
                formMode.Show(Me)
                Me.Focus()
            End If

        ElseIf e.KeyCode = Keys.I OrElse e.KeyCode = Keys.Print OrElse e.KeyCode = Keys.PrintScreen Then

            ' do a screenshot and save it
            If String.IsNullOrEmpty(B2SSettings.ScreenshotPath) Then
                MessageBox.Show("Please enter a valid screenshot path here at the settings.", My.Resources.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            Else
                Dim imageformat As Imaging.ImageFormat = Imaging.ImageFormat.Png
                Dim extension As String = ".png"
                Select Case B2SSettings.ScreenshotFileType
                    Case B2SSettings.eImageFileType.JPG : imageformat = Imaging.ImageFormat.Jpeg : extension = ".jpg"
                    Case B2SSettings.eImageFileType.GIF : imageformat = Imaging.ImageFormat.Gif : extension = ".gif"
                    Case B2SSettings.eImageFileType.BMP : imageformat = Imaging.ImageFormat.Bmp : extension = ".bmp"
                End Select
                Dim screenshotFilename As String = IO.Path.Combine(B2SSettings.ScreenshotPath, IO.Path.GetFileNameWithoutExtension(B2SData.BackglassFileName) & extension)
                B2SScreen.MakeScreenShot(screenshotFilename, imageformat)
                My.Computer.Audio.Play(My.Resources.camera1, AudioPlayMode.Background)
            End If
#If B2S = "EXE" Then
        ElseIf e.KeyCode = Keys.Escape Then

            ' stop the app
            End
#End If
        End If


    End Sub
#If B2S = "DLL" Then
    Private Sub chkSniffer_CheckedChanged(sender As System.Object, e As System.EventArgs)
        B2SSettings.IsStatisticsBackglassOn = chkSniffer.Checked
        B2SSettings.Save(, True)
    End Sub
#End If
#End Region


#Region "public methods"

    Private _backgroundimage As Image
    Public Overrides Property BackgroundImage() As Image
        Get
            Return _backgroundimage
        End Get
        Set(ByVal value As Image)
            If value Is Nothing Then
                _backgroundimage = Nothing
            ElseIf Not value.Equals(_backgroundimage) Then
                _backgroundimage = value
                Me.Invalidate()
            End If
        End Set
    End Property

    Public Sub StartAnimation(ByVal name As String, Optional ByVal playreverse As Boolean = False)

        B2SAnimation.StartAnimation(name, playreverse)

    End Sub
    Public Sub StopAnimation(ByVal name As String)

        B2SAnimation.StopAnimation(name)

    End Sub
    Public Sub StopAllAnimations()

        B2SAnimation.StopAllAnimations()

    End Sub

    Public Function IsAnimationRunning(ByVal name As String) As Boolean

        Return B2SAnimation.IsAnimationRunning(name)

    End Function

    Public Sub StartRotation()

        If B2SData.RotatingPictureBox IsNot Nothing AndAlso B2SData.RotatingPictureBox.ContainsKey(0) AndAlso B2SData.RotatingPictureBox(0) IsNot Nothing Then
            If rotateAngle > 0 AndAlso rotateTimerInterval > 0 Then
                If rotateTimer.Enabled Then rotateTimer.Stop()
                rotateSlowDownSteps = 0
                rotateTimer.Interval = rotateTimerInterval
                rotateTimer.Start()
            End If
        End If

    End Sub
    Public Sub StopRotation()

        If B2SData.RotatingPictureBox IsNot Nothing AndAlso B2SData.RotatingPictureBox.ContainsKey(0) AndAlso B2SData.RotatingPictureBox(0) IsNot Nothing Then
            If rotateTimer.Enabled Then
                If B2SData.RotatingPictureBox(0).SnippitRotationStopBehaviour = B2SPictureBox.eSnippitRotationStopBehaviour.SpinOff Then
                    rotateSlowDownSteps = 1
                ElseIf B2SData.RotatingPictureBox(0).SnippitRotationStopBehaviour = B2SPictureBox.eSnippitRotationStopBehaviour.RunAnimationTillEnd Then
                    rotateRunTillEnd = True
                ElseIf B2SData.RotatingPictureBox(0).SnippitRotationStopBehaviour = B2SPictureBox.eSnippitRotationStopBehaviour.RunAnimationToFirstStep Then
                    rotateRunToFirstStep = True
                Else
                    rotateTimer.Stop()
                End If
            End If
        End If

    End Sub

    Private SelectedLEDType As B2SSettings.eLEDTypes = B2SSettings.eLEDTypes.Undefined
    Public Sub ShowScoreDisplays()

        If SelectedLEDType = B2SSettings.eLEDTypes.Undefined Then SelectedLEDType = GetLEDType()
        If SelectedLEDType = B2SSettings.eLEDTypes.Dream7 Then
            For Each leddisplay As KeyValuePair(Of String, Dream7Display) In B2SData.LEDDisplays
                leddisplay.Value.Visible = True
            Next
        ElseIf SelectedLEDType = B2SSettings.eLEDTypes.Rendered Then
            For Each led As KeyValuePair(Of String, B2SLEDBox) In B2SData.LEDs
                led.Value.Visible = True
            Next
        End If

    End Sub
    Public Sub HideScoreDisplays()

        If SelectedLEDType = B2SSettings.eLEDTypes.Undefined Then SelectedLEDType = GetLEDType()
        If SelectedLEDType = B2SSettings.eLEDTypes.Dream7 Then
            For Each leddisplay As KeyValuePair(Of String, Dream7Display) In B2SData.LEDDisplays
                leddisplay.Value.Visible = False
            Next
        ElseIf SelectedLEDType = B2SSettings.eLEDTypes.Rendered Then
            For Each led As KeyValuePair(Of String, B2SLEDBox) In B2SData.LEDs
                led.Value.Visible = False
            Next
        End If

    End Sub
    Private Function GetLEDType() As B2SSettings.eLEDTypes
        Dim ret As B2SSettings.eLEDTypes = B2SSettings.eLEDTypes.Undefined
        If B2SData.LEDDisplays.Count > 0 Then
            For Each leddisplay As KeyValuePair(Of String, Dream7Display) In B2SData.LEDDisplays
                If leddisplay.Value.Visible Then ret = B2SSettings.eLEDTypes.Dream7
                Exit For
            Next
        ElseIf B2SData.LEDs.Count > 0 Then
            For Each led As KeyValuePair(Of String, B2SLEDBox) In B2SData.LEDs
                If led.Value.Visible Then ret = B2SSettings.eLEDTypes.Rendered
                Exit For
            Next
        End If
        Return ret
    End Function

    Public Sub PlaySound(ByVal soundname As String)

        If B2SData.Sounds.ContainsKey(soundname) Then
            My.Computer.Audio.Play(B2SData.Sounds(soundname), AudioPlayMode.Background)
        End If

    End Sub
    Public Sub StopSound(ByVal soundname As String)

        If B2SData.Sounds.ContainsKey(soundname) Then
            My.Computer.Audio.Stop()
        End If

    End Sub

    Public Sub GetScaleFactor(ByRef scale As SizeF)

        scale = B2SScreen.BackglassRescaleFactor

    End Sub
#End Region


#Region "load B2S data and more B2S stuff"

    Private Sub LoadB2SData()

        B2SData.BackglassFileName = FindBackglassFile(B2SSettings.B2SProFileExtension)
        If String.IsNullOrEmpty(B2SData.BackglassFileName) Then
            B2SData.BackglassFileName = FindBackglassFile(B2SSettings.LegacyDirectB2SFileExtension)
        End If

        If String.IsNullOrEmpty(B2SData.BackglassFileName) Then
            Dim expectedB2SPro As String = IO.Path.Combine(IO.Directory.GetCurrentDirectory(), B2SData.TableFileName & B2SSettings.B2SProFileExtension)
            Dim expectedLegacy As String = IO.Path.Combine(IO.Directory.GetCurrentDirectory(), B2SData.TableFileName & B2SSettings.LegacyDirectB2SFileExtension)
            Throw New Exception("File '" & expectedB2SPro & "' and legacy file '" & expectedLegacy & "' not found. Please rename or download a matching backglass file.")
        End If

        Dim XML As Xml.XmlDocument = New Xml.XmlDocument

        ' maybe load XML file
        Try
            XML.Load(B2SData.BackglassFileName)
        Catch ex As Exception
            MessageBox.Show("The following error occurred opening the file '" & Path.GetFileName(B2SData.BackglassFileName) & "':" & vbCrLf & vbCrLf & ex.Message, My.Resources.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
        End Try

        ' try to get into the file and read some XML
        If XML Is Nothing OrElse XML.SelectSingleNode("DirectB2SData") Is Nothing Then

            Throw New Exception("File '" & B2SData.BackglassFileName & "' is not a valid B2S backglass file.")

        Else

            B2SSettings.BackglassFileVersion = XML.SelectSingleNode("DirectB2SData").Attributes("Version").InnerText
#If B2S = "DLL" Then
            ' write backglass file version to registry
            Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S", True)
                regkey.SetValue("B2SBackglassFileVersion", B2SSettings.BackglassFileVersion, RegistryValueKind.String)
            End Using
#End If
            ' current backglass version is not allowed to be larger than server version and to be smaller minimum B2S version
            If B2SSettings.BackglassFileVersion > B2SVersionInfo.B2S_VERSION_STRING Then

                Throw New Exception("B2S.Server version (" & B2SVersionInfo.B2S_VERSION_STRING & ") doesn't match backglass file version (" & B2SSettings.BackglassFileVersion & "). " & vbCrLf & vbCrLf &
                                    "Please update the B2S.Server.")

            ElseIf B2SSettings.BackglassFileVersion < B2SSettings.MinimumDirectB2SVersion Then

                Throw New Exception("Backglass file version (" & B2SSettings.BackglassFileVersion & ") doesn't match the minimum supported version. " & vbCrLf & vbCrLf &
                                    "Please update the backglass file.")

            Else

                ' get top node
                Dim topnode As Xml.XmlElement = XML.SelectSingleNode("DirectB2SData")

                ' clear all data
                B2SData.ClearAll(True)
                B2SStatistics.ClearAll()

                ' get some basic info
                B2SData.TableName = topnode.SelectSingleNode("Name").Attributes("Value").InnerText
                B2SData.TableType = topnode.SelectSingleNode("TableType").Attributes("Value").InnerText
                B2SData.DMDType = topnode.SelectSingleNode("DMDType").Attributes("Value").InnerText
                If topnode.SelectSingleNode("DMDDefaultLocation") IsNot Nothing Then
                    B2SData.DMDDefaultLocation = New Point(CInt(topnode.SelectSingleNode("DMDDefaultLocation").Attributes("LocX").InnerText), CInt(topnode.SelectSingleNode("DMDDefaultLocation").Attributes("LocY").InnerText))
                End If
                B2SData.GrillHeight = Math.Max(CInt(topnode.SelectSingleNode("GrillHeight").Attributes("Value").InnerText), 0)
                If topnode.SelectSingleNode("GrillHeight").Attributes("Small") IsNot Nothing AndAlso B2SData.GrillHeight > 0 Then
                    B2SData.SmallGrillHeight = Math.Max(CInt(topnode.SelectSingleNode("GrillHeight").Attributes("Small").InnerText), 0)
                End If
                If topnode.SelectSingleNode("DualBackglass") IsNot Nothing Then
                    B2SData.DualBackglass = (topnode.SelectSingleNode("DualBackglass").Attributes("Value").InnerText = "1")
                End If

                ' maybe set current dual mode to get for sure
                If Not B2SData.DualBackglass Then
                    B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Authentic
                End If

                ' get skip defaults
                If topnode.SelectSingleNode("LampsDefaultSkipFrames") IsNot Nothing AndAlso Not B2SSettings.IsGameNameFound Then
                    B2SSettings.LampsSkipFrames = CInt(topnode.SelectSingleNode("LampsDefaultSkipFrames").Attributes("Value").InnerText)
                End If
                If topnode.SelectSingleNode("SolenoidsDefaultSkipFrames") IsNot Nothing AndAlso Not B2SSettings.IsGameNameFound Then
                    B2SSettings.SolenoidsSkipFrames = CInt(topnode.SelectSingleNode("SolenoidsDefaultSkipFrames").Attributes("Value").InnerText)
                End If
                If topnode.SelectSingleNode("GIStringsDefaultSkipFrames") IsNot Nothing AndAlso Not B2SSettings.IsGameNameFound Then
                    B2SSettings.GIStringsSkipFrames = CInt(topnode.SelectSingleNode("GIStringsDefaultSkipFrames").Attributes("Value").InnerText)
                End If
                If topnode.SelectSingleNode("LEDsDefaultSkipFrames") IsNot Nothing AndAlso Not B2SSettings.IsGameNameFound Then
                    B2SSettings.LEDsSkipFrames = CInt(topnode.SelectSingleNode("LEDsDefaultSkipFrames").Attributes("Value").InnerText)
                End If
                If Not B2SSettings.IsGameNameFound Then
                    If B2SSettings.LampsSkipFrames = 0 Then B2SSettings.LampsSkipFrames = 1
                    If B2SSettings.SolenoidsSkipFrames = 0 Then B2SSettings.SolenoidsSkipFrames = 3
                    If B2SSettings.GIStringsSkipFrames = 0 Then B2SSettings.GIStringsSkipFrames = 3
                End If

                ' get all illumination infos
                Dim illuminationNode As Xml.XmlElement = TryCast(topnode.SelectSingleNode("Illumination"), Xml.XmlElement)
                B2SData.UnifiedLayerDeck = (illuminationNode IsNot Nothing AndAlso
                                            illuminationNode.Attributes("UnifiedLayerDeck") IsNot Nothing AndAlso
                                            illuminationNode.Attributes("UnifiedLayerDeck").InnerText = "1")
                If illuminationNode IsNot Nothing AndAlso illuminationNode.Attributes("CanvasLayerPosition") IsNot Nothing Then
                    B2SData.CanvasLayerPosition = Math.Max(0, CInt(illuminationNode.Attributes("CanvasLayerPosition").InnerText))
                Else
                    B2SData.CanvasLayerPosition = 0
                End If
                Dim dmdCanvasLayerPosition As Integer = 0
                If illuminationNode IsNot Nothing AndAlso illuminationNode.Attributes("DMDCanvasLayerPosition") IsNot Nothing Then
                    Integer.TryParse(illuminationNode.Attributes("DMDCanvasLayerPosition").InnerText, dmdCanvasLayerPosition)
                End If
                B2SData.DMDCanvasLayerPosition = Math.Max(0, dmdCanvasLayerPosition)
                If illuminationNode IsNot Nothing AndAlso topnode.SelectNodes("Illumination/Bulb") IsNot Nothing Then
                    For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Illumination/Bulb")
                        Dim parent As String = innerNode.Attributes("Parent").InnerText
                        Dim id As Integer = CInt(innerNode.Attributes("ID").InnerText)
                        Dim romid As Integer = 0
                        Dim romidtype As Integer = 0
                        Dim romidvalue As Integer = 0
                        Dim rominverted As Boolean = False
                        If innerNode.Attributes("B2SID") IsNot Nothing Then
                            romid = CInt(innerNode.Attributes("B2SID").InnerText)
                            If innerNode.Attributes("B2SValue") IsNot Nothing Then
                                romidvalue = CInt(innerNode.Attributes("B2SValue").InnerText)
                            End If
                            romidtype = 1
                        Else
                            romid = CInt(innerNode.Attributes("RomID").InnerText)
                            romidtype = CInt(innerNode.Attributes("RomIDType").InnerText)
                            If innerNode.Attributes("RomInverted") IsNot Nothing Then
                                rominverted = (innerNode.Attributes("RomInverted").InnerText = "1")
                            End If
                        End If
                        Dim intensity As Integer = CInt(innerNode.Attributes("Intensity").InnerText)
                        Dim initialstate As Integer = CInt(innerNode.Attributes("InitialState").InnerText)
                        Dim flasherPulseDuration As Integer = 0
                        If innerNode.Attributes("FlasherPulseDuration") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("FlasherPulseDuration").InnerText, flasherPulseDuration)
                            If flasherPulseDuration > 0 Then flasherPulseDuration = Math.Max(50, Math.Min(5000, flasherPulseDuration))
                        End If
                        Dim dualmode As Integer = 0
                        If innerNode.Attributes("DualMode") IsNot Nothing Then
                            dualmode = CInt(innerNode.Attributes("DualMode").InnerText)
                        End If
                        Dim name As String = innerNode.Attributes("Name").InnerText
                        Dim isimagesnippit As Boolean = False
                        If innerNode.Attributes("IsImageSnippit") IsNot Nothing Then
                            isimagesnippit = (innerNode.Attributes("IsImageSnippit").InnerText = "1")
                        End If
                        Dim artworkPixelLighting As Boolean = (innerNode.Attributes("ArtworkPixelLighting") IsNot Nothing AndAlso
                                                               innerNode.Attributes("ArtworkPixelLighting").InnerText = "1")
                        Dim separateLightLayer As Boolean = (innerNode.Attributes("SeparateLightLayer") IsNot Nothing AndAlso
                                                            innerNode.Attributes("SeparateLightLayer").InnerText = "1")
                        Dim dynamicFrontLighting As Boolean = (innerNode.Attributes("DynamicFrontLighting") IsNot Nothing AndAlso
                                                               innerNode.Attributes("DynamicFrontLighting").InnerText = "1")
                        Dim dynamicFrontShowLight As Boolean = (innerNode.Attributes("DynamicFrontShowLight") IsNot Nothing AndAlso
                                                               innerNode.Attributes("DynamicFrontShowLight").InnerText = "1")
                        Dim dynamicFrontTargetSnippetID As Integer = 0
                        If innerNode.Attributes("DynamicFrontTargetSnippetID") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("DynamicFrontTargetSnippetID").InnerText, dynamicFrontTargetSnippetID)
                            dynamicFrontTargetSnippetID = Math.Max(0, dynamicFrontTargetSnippetID)
                        End If
                        Dim dynamicFrontTargetSelectionDefined As Boolean = (innerNode.Attributes("DynamicFrontTargetSnippetIDs") IsNot Nothing)
                        Dim dynamicFrontTargetSnippetIDs As New Generic.HashSet(Of Integer)()
                        If dynamicFrontTargetSelectionDefined Then
                            For Each token As String In innerNode.Attributes("DynamicFrontTargetSnippetIDs").InnerText.Split("|"c)
                                Dim targetID As Integer = 0
                                If Integer.TryParse(token.Trim(), targetID) AndAlso targetID > 0 Then dynamicFrontTargetSnippetIDs.Add(targetID)
                            Next
                        End If
                        Dim zorder As Integer = 0
                        If innerNode.Attributes("ZOrder") IsNot Nothing Then
                            zorder = CInt(innerNode.Attributes("ZOrder").InnerText)
                        End If
                        Dim picboxtype As B2SPictureBox.ePictureBoxType = B2SPictureBox.ePictureBoxType.StandardImage
                        Dim picboxrotatesteps As Integer = 0
                        Dim picboxrotateinterval As Integer = 0
                        Dim picboxrotationdirection As B2SPictureBox.eSnippitRotationDirection = B2SPictureBox.eSnippitRotationDirection.Clockwise
                        Dim picboxrotationstopbehaviour As B2SPictureBox.eSnippitRotationStopBehaviour = B2SPictureBox.eSnippitRotationStopBehaviour.SpinOff
                        Dim automaticrotationcontinuous As Boolean = False
                        Dim nativerotation As Boolean = False
                        If innerNode.Attributes("SnippitType") IsNot Nothing Then
                            picboxtype = CInt(innerNode.Attributes("SnippitType").InnerText)
                            If innerNode.Attributes("SnippitRotatingSteps") IsNot Nothing Then
                                picboxrotatesteps = CInt(innerNode.Attributes("SnippitRotatingSteps").InnerText)
                            ElseIf innerNode.Attributes("SnippitRotatingAngle") IsNot Nothing Then
                                Try
                                    picboxrotatesteps = CInt(360 / CInt(innerNode.Attributes("SnippitRotatingAngle").InnerText))
                                Catch
                                End Try
                            End If
                            If innerNode.Attributes("SnippitRotatingInterval") IsNot Nothing Then
                                picboxrotateinterval = CInt(innerNode.Attributes("SnippitRotatingInterval").InnerText)
                            End If
                            If innerNode.Attributes("SnippitRotatingDirection") IsNot Nothing Then
                                picboxrotationdirection = CInt(innerNode.Attributes("SnippitRotatingDirection").InnerText)
                            End If
                            If innerNode.Attributes("SnippitRotatingStopBehaviour") IsNot Nothing Then
                                picboxrotationstopbehaviour = CInt(innerNode.Attributes("SnippitRotatingStopBehaviour").InnerText)
                            End If
                        End If
                        If picboxtype = B2SPictureBox.ePictureBoxType.StandardImage AndAlso
                           innerNode.Attributes("AutomaticRotationEnabled") IsNot Nothing Then
                            nativerotation = (innerNode.Attributes("AutomaticRotationEnabled").InnerText = "1")
                        End If
                        If nativerotation AndAlso innerNode.Attributes("AutomaticRotationContinuous") IsNot Nothing Then
                            automaticrotationcontinuous = (innerNode.Attributes("AutomaticRotationContinuous").InnerText = "1")
                        End If
                        If nativerotation AndAlso picboxtype <> B2SPictureBox.ePictureBoxType.MechRotatingImage Then
                            If innerNode.Attributes("AutomaticRotationTriggerID") IsNot Nothing Then
                                romid = Math.Max(0, CInt(innerNode.Attributes("AutomaticRotationTriggerID").InnerText))
                            End If
                            If innerNode.Attributes("AutomaticRotationTriggerType") IsNot Nothing Then
                                Dim triggerType As Integer = CInt(innerNode.Attributes("AutomaticRotationTriggerType").InnerText)
                                romidtype = If(triggerType = CInt(B2SBaseBox.eRomIDType.Solenoid),
                                               B2SBaseBox.eRomIDType.Solenoid,
                                               If(triggerType = CInt(B2SBaseBox.eRomIDType.Switch), B2SBaseBox.eRomIDType.Switch, B2SBaseBox.eRomIDType.Lamp))
                            End If
                            If automaticrotationcontinuous Then
                                romid = 0
                                romidtype = B2SBaseBox.eRomIDType.NotDefined
                            End If
                            If innerNode.Attributes("AutomaticRotationSteps") IsNot Nothing Then
                                picboxrotatesteps = Math.Max(4, Math.Min(360, CInt(innerNode.Attributes("AutomaticRotationSteps").InnerText)))
                            End If
                            If innerNode.Attributes("AutomaticRotationInterval") IsNot Nothing Then
                                picboxrotateinterval = Math.Max(10, Math.Min(500, CInt(innerNode.Attributes("AutomaticRotationInterval").InnerText)))
                            End If
                            If innerNode.Attributes("AutomaticRotationDirection") IsNot Nothing Then
                                picboxrotationdirection = CInt(innerNode.Attributes("AutomaticRotationDirection").InnerText)
                            End If
                            If innerNode.Attributes("AutomaticRotationStopBehaviour") IsNot Nothing Then
                                picboxrotationstopbehaviour = CInt(innerNode.Attributes("AutomaticRotationStopBehaviour").InnerText)
                            End If
                        End If
                        Dim motionPathDuration As Integer = 3000
                        Dim motionPathLoop As Boolean = False
                        Dim motionPathSolenoidID As Integer = 0
                        Dim motionPathLampID As Integer = 0
                        Dim motionPathB2SID As Integer = 0
                        Dim motionPathStopB2SID As Integer = 0
                        Dim motionPathResumeB2SID As Integer = 0
                        Dim motionPathQueueTriggers As Boolean = False
                        Dim motionPathRollEnabled As Boolean = False
                        Dim motionPathSequenceGroup As String = String.Empty
                        Dim motionPathSequenceOrder As Integer = 0
                        Dim motionPathDrainAll As Boolean = False
                        Dim motionPathGravityDrop As Boolean = False
                        Dim motionPathRespawnEnabled As Boolean = False
                        Dim motionPathRespawnPoint As PointF = PointF.Empty
                        Dim motionPathRespawnDuration As Integer = 350
                        Dim motionPathExitDuration As Integer = 3000
                        Dim motionPathRemoveSolenoidID As Integer = 0
                        Dim motionPathRemoveLampID As Integer = 0
                        Dim motionPathRemoveB2SID As Integer = 0
                        Dim motionPathExitPoints As List(Of PointF) = Nothing
                        Dim motionPathPoints As List(Of PointF) = Nothing
                        Dim externalGridName As String = String.Empty
                        Dim externalGridRepresentative As Boolean = False
                        Dim externalGridDuration As Integer = 45
                        Dim externalPivotGroup As String = String.Empty
                        Dim externalPivotRepresentative As Boolean = False
                        Dim externalPivotAngle As Single = 0.0F
                        Dim externalPivotDuration As Integer = 80
                        Dim externalPivotX As Single = 0.5F
                        Dim externalPivotY As Single = 0.5F
                        Dim externalPivotTipX As Single = 0.9F
                        Dim externalPivotTipY As Single = 0.5F
                        Dim pivotAnimation As Boolean = False
                        Dim pivotAutomaticOscillation As Boolean = False
                        Dim pivotPhysicsEnabled As Boolean = False
                        Dim pivotPhysicsWeight As Single = 1.0F
                        Dim pivotPhysicsFriction As Single = 1.25F
                        Dim pivotPhysicsGrip As Single = 0.5F
                        Dim pivotPhysicsResponseMode As Integer = 0
                        Dim pivotPhysicsKnockdownAngle As Single = 90.0F
                        Dim pivotPhysicsKnockdownDuration As Integer = 180
                        Dim pivotPhysicsResetDelay As Integer = 1000
                        Dim pivotPhysicsBounce As Single = 0.0F
                        Dim pivotPhysicsBounceForward As Single = 0.0F
                        Dim pivotPhysicsBounceTime As Integer = PivotPunchMath.DefaultBounceTime
                        Dim pivotDownAngle As Single = 0.0F
                        Dim pivotUpAngle As Single = -30.0F
                        Dim pivotDownTrigger As String = String.Empty
                        Dim pivotUpTrigger As String = String.Empty
                        Dim pivotStrikeTarget As String = String.Empty
                        Dim pivotStrikeStrength As Single = 100.0F
                        Dim pivotTriggerReverse As Boolean = False
                        Dim pivotStartUp As Boolean = False
                        Dim pivotAttachTo As String = String.Empty
                        Dim pivotPunch As Boolean = False
                        Dim pivotPunchX As Single = 0.9F
                        Dim pivotPunchY As Single = 0.5F
                        Dim pivotWeight As Boolean = False
                        Dim pivotWeightX As Single = 0.5F
                        Dim pivotWeightY As Single = 1.0F
                        Dim pivotWeightStrength As Single = 50.0F
                        Dim pivotStrikeContact As Boolean = True
                        Dim pivotStrikeDirection As Integer = 1
                        Dim pivotTriggerType As Integer = 1
                        Dim pivotTriggerID As Integer = 0
                        Dim pivotPositions As Integer = 0
                        Dim pivotPositionStart As Integer = 1
                        Dim pivotPositionDirection As Integer = 1
                        Dim pivotPositionArc As Boolean = False
                        Dim physicsBall As Boolean = False
                        Dim physicsFlipperName As String = String.Empty
                        Dim physicsPivotTargetNames As New List(Of String)()
                        Dim physicsBounds As RectangleF = RectangleF.Empty
                        Dim physicsGravity As Single = 650.0F
                        Dim physicsFlipperStrength As Single = 1.0F
                        Dim physicsBoundaryBounce As Single = 0.12F
                        Dim physicsFloorPoints As List(Of PointF) = Nothing
                        Dim physicsBoundaryPaths As List(Of List(Of PointF)) = Nothing
                        Dim physicsBoundarySegmentBounces As List(Of List(Of Single)) = Nothing
                        Dim physicsObstacles As List(Of RectangleF) = Nothing
                        Dim physicsObstacleBounces As List(Of Single) = Nothing
                        Dim physicsSwitchZones As List(Of B2SData.PhysicsSwitchZone) = Nothing
                        Dim physicsLauncher As B2SData.PhysicsLauncher = Nothing
                        Dim physicsLauncher2 As B2SData.PhysicsLauncher = Nothing
                        If innerNode.Attributes("ExternalGridName") IsNot Nothing Then
                            externalGridName = innerNode.Attributes("ExternalGridName").InnerText.Trim()
                        End If
                        If innerNode.Attributes("ExternalGridRepresentative") IsNot Nothing Then
                            externalGridRepresentative = (innerNode.Attributes("ExternalGridRepresentative").InnerText = "1")
                        End If
                        If innerNode.Attributes("ExternalGridDuration") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("ExternalGridDuration").InnerText, externalGridDuration)
                            externalGridDuration = Math.Max(10, Math.Min(1000, externalGridDuration))
                        End If
                        If innerNode.Attributes("ExternalPivotGroup") IsNot Nothing Then externalPivotGroup = innerNode.Attributes("ExternalPivotGroup").InnerText.Trim()
                        If innerNode.Attributes("ExternalPivotRepresentative") IsNot Nothing Then externalPivotRepresentative = (innerNode.Attributes("ExternalPivotRepresentative").InnerText = "1")
                        If innerNode.Attributes("ExternalPivotAngle") IsNot Nothing Then Single.TryParse(innerNode.Attributes("ExternalPivotAngle").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, externalPivotAngle)
                        If innerNode.Attributes("ExternalPivotDuration") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("ExternalPivotDuration").InnerText, externalPivotDuration)
                        If innerNode.Attributes("ExternalPivotX") IsNot Nothing Then Single.TryParse(innerNode.Attributes("ExternalPivotX").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, externalPivotX)
                        If innerNode.Attributes("ExternalPivotY") IsNot Nothing Then Single.TryParse(innerNode.Attributes("ExternalPivotY").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, externalPivotY)
                        If innerNode.Attributes("PivotAnimation") IsNot Nothing Then pivotAnimation = (innerNode.Attributes("PivotAnimation").InnerText = "1")
                        If innerNode.Attributes("PivotAutomaticOscillation") IsNot Nothing Then pivotAutomaticOscillation = (innerNode.Attributes("PivotAutomaticOscillation").InnerText = "1")
                        If innerNode.Attributes("PivotPhysicsEnabled") IsNot Nothing Then pivotPhysicsEnabled = (innerNode.Attributes("PivotPhysicsEnabled").InnerText = "1")
                        If pivotAnimation AndAlso pivotPhysicsEnabled Then nativerotation = True
                        If innerNode.Attributes("PivotPhysicsWeight") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotPhysicsWeight").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotPhysicsWeight)
                        If innerNode.Attributes("PivotPhysicsFriction") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotPhysicsFriction").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotPhysicsFriction)
                        If innerNode.Attributes("PivotPhysicsGrip") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotPhysicsGrip").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotPhysicsGrip)
                        If innerNode.Attributes("PivotPhysicsResponseMode") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PivotPhysicsResponseMode").InnerText, pivotPhysicsResponseMode)
                        If innerNode.Attributes("PivotPhysicsKnockdownAngle") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotPhysicsKnockdownAngle").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotPhysicsKnockdownAngle)
                        If innerNode.Attributes("PivotPhysicsKnockdownDuration") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PivotPhysicsKnockdownDuration").InnerText, pivotPhysicsKnockdownDuration)
                        If innerNode.Attributes("PivotPhysicsResetDelay") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PivotPhysicsResetDelay").InnerText, pivotPhysicsResetDelay)
                        If innerNode.Attributes("PivotPhysicsBounce") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotPhysicsBounce").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotPhysicsBounce)
                        If innerNode.Attributes("PivotPhysicsBounceForward") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotPhysicsBounceForward").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotPhysicsBounceForward)
                        If innerNode.Attributes("PivotPhysicsBounceTime") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PivotPhysicsBounceTime").InnerText, pivotPhysicsBounceTime)
                        If innerNode.Attributes("PivotX") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotX").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, externalPivotX)
                        If innerNode.Attributes("PivotY") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotY").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, externalPivotY)
                        If innerNode.Attributes("PivotTipX") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotTipX").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, externalPivotTipX)
                        If innerNode.Attributes("PivotTipY") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotTipY").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, externalPivotTipY)
                        If innerNode.Attributes("PivotDownAngle") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotDownAngle").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotDownAngle)
                        If innerNode.Attributes("PivotUpAngle") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotUpAngle").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotUpAngle)
                        If innerNode.Attributes("PivotDuration") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PivotDuration").InnerText, externalPivotDuration)
                        If innerNode.Attributes("PivotDownTrigger") IsNot Nothing Then pivotDownTrigger = innerNode.Attributes("PivotDownTrigger").InnerText.Trim()
                        If innerNode.Attributes("PivotUpTrigger") IsNot Nothing Then pivotUpTrigger = innerNode.Attributes("PivotUpTrigger").InnerText.Trim()
                        If innerNode.Attributes("PivotStrikeTarget") IsNot Nothing Then pivotStrikeTarget = innerNode.Attributes("PivotStrikeTarget").InnerText.Trim()
                        If innerNode.Attributes("PivotStrikeStrength") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotStrikeStrength").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotStrikeStrength)
                        If innerNode.Attributes("PivotTriggerReverse") IsNot Nothing Then pivotTriggerReverse = (innerNode.Attributes("PivotTriggerReverse").InnerText.Trim() = "1")
                        If innerNode.Attributes("PivotStartUp") IsNot Nothing Then pivotStartUp = (innerNode.Attributes("PivotStartUp").InnerText.Trim() = "1")
                        If innerNode.Attributes("PivotAttachTo") IsNot Nothing Then pivotAttachTo = innerNode.Attributes("PivotAttachTo").InnerText.Trim()
                        If innerNode.Attributes("PivotPunch") IsNot Nothing Then pivotPunch = (innerNode.Attributes("PivotPunch").InnerText.Trim() = "1")
                        If innerNode.Attributes("PivotPunchX") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotPunchX").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotPunchX)
                        If innerNode.Attributes("PivotPunchY") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotPunchY").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotPunchY)
                        If innerNode.Attributes("PivotWeight") IsNot Nothing Then pivotWeight = (innerNode.Attributes("PivotWeight").InnerText.Trim() = "1")
                        If innerNode.Attributes("PivotWeightX") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotWeightX").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotWeightX)
                        If innerNode.Attributes("PivotWeightY") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotWeightY").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotWeightY)
                        If innerNode.Attributes("PivotWeightStrength") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PivotWeightStrength").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotWeightStrength)
                        If innerNode.Attributes("PivotStrikeContact") IsNot Nothing Then pivotStrikeContact = (innerNode.Attributes("PivotStrikeContact").InnerText.Trim() <> "0")
                        If innerNode.Attributes("PivotStrikeDirection") IsNot Nothing AndAlso innerNode.Attributes("PivotStrikeDirection").InnerText.Trim() = "-1" Then pivotStrikeDirection = -1
                        If innerNode.Attributes("PivotTriggerType") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PivotTriggerType").InnerText, pivotTriggerType)
                        If innerNode.Attributes("PivotTriggerID") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PivotTriggerID").InnerText, pivotTriggerID)
                        ' Positions (B2S Pro only; absent attribute = unchanged pivot).
                        If innerNode.Attributes("PivotPositions") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PivotPositions").InnerText, pivotPositions)
                        If innerNode.Attributes("PivotPositionStart") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PivotPositionStart").InnerText, pivotPositionStart)
                        If innerNode.Attributes("PivotPositionDirection") IsNot Nothing AndAlso innerNode.Attributes("PivotPositionDirection").InnerText.Trim() = "-1" Then pivotPositionDirection = -1
                        If innerNode.Attributes("PivotPositionArc") IsNot Nothing AndAlso innerNode.Attributes("PivotPositionArc").InnerText.Trim() = "1" Then pivotPositionArc = True
                        If innerNode.Attributes("PhysicsBall") IsNot Nothing Then physicsBall = (innerNode.Attributes("PhysicsBall").InnerText = "1")
                        If innerNode.Attributes("PhysicsFlipperName") IsNot Nothing Then physicsFlipperName = innerNode.Attributes("PhysicsFlipperName").InnerText.Trim()
                        If innerNode.Attributes("PhysicsPivotTargetNames") IsNot Nothing Then
                            physicsPivotTargetNames.AddRange(innerNode.Attributes("PhysicsPivotTargetNames").InnerText.Split("|"c).Select(Function(target) target.Trim()).Where(Function(target) target.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
                        ElseIf physicsFlipperName.Length > 0 Then
                            physicsPivotTargetNames.Add(physicsFlipperName)
                        End If
                        If innerNode.Attributes("PhysicsBounds") IsNot Nothing Then physicsBounds = ParsePhysicsBounds(innerNode.Attributes("PhysicsBounds").InnerText)
                        If innerNode.Attributes("PhysicsGravity") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsGravity").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsGravity)
                        If innerNode.Attributes("PhysicsFlipperStrength") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsFlipperStrength").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsFlipperStrength)
                        If innerNode.Attributes("PhysicsBoundaryBounce") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsBoundaryBounce").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsBoundaryBounce)
                        If innerNode.Attributes("PhysicsFloorPoints") IsNot Nothing Then physicsFloorPoints = ParseMotionPathPoints(innerNode.Attributes("PhysicsFloorPoints").InnerText)
                        If innerNode.Attributes("PhysicsBoundaries") IsNot Nothing Then physicsBoundaryPaths = ParsePhysicsBoundaries(innerNode.Attributes("PhysicsBoundaries").InnerText)
                        If innerNode.Attributes("PhysicsBoundarySegmentBounces") IsNot Nothing Then physicsBoundarySegmentBounces = ParsePhysicsBoundarySegmentBounces(innerNode.Attributes("PhysicsBoundarySegmentBounces").InnerText)
                        If innerNode.Attributes("PhysicsObstacles") IsNot Nothing Then physicsObstacles = ParsePhysicsObstacles(innerNode.Attributes("PhysicsObstacles").InnerText)
                        If innerNode.Attributes("PhysicsObstacleBounces") IsNot Nothing Then physicsObstacleBounces = ParsePhysicsObstacleBounces(innerNode.Attributes("PhysicsObstacleBounces").InnerText)
                        If innerNode.Attributes("PhysicsSwitchZones") IsNot Nothing Then physicsSwitchZones = ParsePhysicsSwitchZones(innerNode.Attributes("PhysicsSwitchZones").InnerText)
                        If physicsSwitchZones IsNot Nothing AndAlso innerNode.Attributes("PhysicsSwitchAngles") IsNot Nothing Then
                            ApplyPhysicsSwitchAngles(innerNode.Attributes("PhysicsSwitchAngles").InnerText, physicsSwitchZones)
                        End If
                        If physicsSwitchZones IsNot Nothing AndAlso innerNode.Attributes("PhysicsSwitchSoundNames") IsNot Nothing Then
                            ApplyPhysicsSwitchSounds(innerNode.Attributes("PhysicsSwitchSoundNames").InnerText, physicsSwitchZones)
                        End If
                        If physicsSwitchZones IsNot Nothing AndAlso innerNode.Attributes("PhysicsSwitchSoundVolumes") IsNot Nothing Then
                            ApplyPhysicsSwitchSoundVolumes(innerNode.Attributes("PhysicsSwitchSoundVolumes").InnerText, physicsSwitchZones)
                        End If
                        If physicsSwitchZones IsNot Nothing AndAlso innerNode.Attributes("PhysicsSwitchLights") IsNot Nothing Then
                            ApplyPhysicsSwitchLights(innerNode.Attributes("PhysicsSwitchLights").InnerText,
                                                     If(innerNode.Attributes("PhysicsSwitchLightTimes") IsNot Nothing, innerNode.Attributes("PhysicsSwitchLightTimes").InnerText, String.Empty),
                                                     physicsSwitchZones)
                        End If
                        If innerNode.Attributes("PhysicsLauncherEnabled") IsNot Nothing AndAlso innerNode.Attributes("PhysicsLauncherEnabled").InnerText = "1" Then
                            physicsLauncher = New B2SData.PhysicsLauncher With {.TriggerType = 1, .Angle = -90.0F, .Strength = 900.0F}
                            If innerNode.Attributes("PhysicsLauncherFollowPivot") IsNot Nothing Then physicsLauncher.FollowPivot = (innerNode.Attributes("PhysicsLauncherFollowPivot").InnerText = "1")
                            If innerNode.Attributes("PhysicsLauncherTriggerType") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PhysicsLauncherTriggerType").InnerText, physicsLauncher.TriggerType)
                            If innerNode.Attributes("PhysicsLauncherTriggerID") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PhysicsLauncherTriggerID").InnerText, physicsLauncher.TriggerID)
                            Dim launcherX As Single = 0.0F, launcherY As Single = 0.0F
                            If innerNode.Attributes("PhysicsLauncherX") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncherX").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, launcherX)
                            If innerNode.Attributes("PhysicsLauncherY") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncherY").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, launcherY)
                            physicsLauncher.Origin = New PointF(launcherX, launcherY)
                            If innerNode.Attributes("PhysicsLauncherAngle") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncherAngle").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsLauncher.Angle)
                            If innerNode.Attributes("PhysicsLauncherStrength") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncherStrength").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsLauncher.Strength)
                            If innerNode.Attributes("PhysicsLauncherRandomAngle") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncherRandomAngle").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsLauncher.RandomAngle)
                            If innerNode.Attributes("PhysicsLauncherRandomStrength") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncherRandomStrength").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsLauncher.RandomStrength)
                            physicsLauncher.CaptureRadius = 45.0F
                            If innerNode.Attributes("PhysicsLauncherCaptureRadius") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncherCaptureRadius").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsLauncher.CaptureRadius)
                            ' Optional second launcher on the same ball (absent attribute = one launcher, unchanged).
                            If innerNode.Attributes("PhysicsLauncher2Enabled") IsNot Nothing AndAlso innerNode.Attributes("PhysicsLauncher2Enabled").InnerText = "1" Then
                                physicsLauncher2 = New B2SData.PhysicsLauncher With {.TriggerType = 1, .Angle = -90.0F, .Strength = 900.0F, .CaptureRadius = 45.0F}
                                If innerNode.Attributes("PhysicsLauncher2TriggerType") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PhysicsLauncher2TriggerType").InnerText, physicsLauncher2.TriggerType)
                                If innerNode.Attributes("PhysicsLauncher2TriggerID") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("PhysicsLauncher2TriggerID").InnerText, physicsLauncher2.TriggerID)
                                Dim launcher2X As Single = launcherX, launcher2Y As Single = launcherY
                                If innerNode.Attributes("PhysicsLauncher2X") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncher2X").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, launcher2X)
                                If innerNode.Attributes("PhysicsLauncher2Y") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncher2Y").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, launcher2Y)
                                physicsLauncher2.Origin = New PointF(launcher2X, launcher2Y)
                                If innerNode.Attributes("PhysicsLauncher2Angle") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncher2Angle").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsLauncher2.Angle)
                                If innerNode.Attributes("PhysicsLauncher2Strength") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncher2Strength").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsLauncher2.Strength)
                                If innerNode.Attributes("PhysicsLauncher2RandomAngle") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncher2RandomAngle").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsLauncher2.RandomAngle)
                                If innerNode.Attributes("PhysicsLauncher2RandomStrength") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncher2RandomStrength").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsLauncher2.RandomStrength)
                                If innerNode.Attributes("PhysicsLauncher2CaptureRadius") IsNot Nothing Then Single.TryParse(innerNode.Attributes("PhysicsLauncher2CaptureRadius").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, physicsLauncher2.CaptureRadius)
                            End If
                        End If
                        If (physicsBoundaryPaths Is Nothing OrElse physicsBoundaryPaths.Count = 0) AndAlso physicsFloorPoints IsNot Nothing AndAlso physicsFloorPoints.Count >= 2 Then
                            physicsBoundaryPaths = New List(Of List(Of PointF)) From {physicsFloorPoints}
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathDuration") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathDuration").InnerText, motionPathDuration)
                            motionPathDuration = Math.Max(250, Math.Min(30000, motionPathDuration))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathPoints") IsNot Nothing Then
                            motionPathPoints = ParseMotionPathPoints(innerNode.Attributes("MotionPathPoints").InnerText)
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathLoop") IsNot Nothing Then
                            motionPathLoop = (innerNode.Attributes("MotionPathLoop").InnerText = "1")
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathSolenoidID") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathSolenoidID").InnerText, motionPathSolenoidID)
                            motionPathSolenoidID = Math.Max(0, Math.Min(255, motionPathSolenoidID))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathLampID") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathLampID").InnerText, motionPathLampID)
                            motionPathLampID = Math.Max(0, Math.Min(255, motionPathLampID))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathB2SID") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathB2SID").InnerText, motionPathB2SID)
                            motionPathB2SID = Math.Max(0, Math.Min(250, motionPathB2SID))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathStopB2SID") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathStopB2SID").InnerText, motionPathStopB2SID)
                            motionPathStopB2SID = Math.Max(0, Math.Min(250, motionPathStopB2SID))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathResumeB2SID") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathResumeB2SID").InnerText, motionPathResumeB2SID)
                            motionPathResumeB2SID = Math.Max(0, Math.Min(250, motionPathResumeB2SID))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathQueueTriggers") IsNot Nothing Then
                            motionPathQueueTriggers = (innerNode.Attributes("MotionPathQueueTriggers").InnerText = "1")
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathRollEnabled") IsNot Nothing Then
                            motionPathRollEnabled = (innerNode.Attributes("MotionPathRollEnabled").InnerText = "1")
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathSequenceGroup") IsNot Nothing Then
                            motionPathSequenceGroup = innerNode.Attributes("MotionPathSequenceGroup").InnerText.Trim()
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathSequenceOrder") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathSequenceOrder").InnerText, motionPathSequenceOrder)
                            motionPathSequenceOrder = Math.Max(0, Math.Min(999, motionPathSequenceOrder))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathDrainAll") IsNot Nothing Then
                            motionPathDrainAll = (innerNode.Attributes("MotionPathDrainAll").InnerText = "1")
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathGravityDrop") IsNot Nothing Then
                            motionPathGravityDrop = (innerNode.Attributes("MotionPathGravityDrop").InnerText = "1")
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathRespawnEnabled") IsNot Nothing Then
                            motionPathRespawnEnabled = (innerNode.Attributes("MotionPathRespawnEnabled").InnerText = "1")
                        End If
                        If isimagesnippit AndAlso motionPathRespawnEnabled Then
                            Dim respawnX As Single = 0.0F, respawnY As Single = 0.0F
                            If innerNode.Attributes("MotionPathRespawnX") IsNot Nothing Then Single.TryParse(innerNode.Attributes("MotionPathRespawnX").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, respawnX)
                            If innerNode.Attributes("MotionPathRespawnY") IsNot Nothing Then Single.TryParse(innerNode.Attributes("MotionPathRespawnY").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, respawnY)
                            If innerNode.Attributes("MotionPathRespawnDuration") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("MotionPathRespawnDuration").InnerText, motionPathRespawnDuration)
                            motionPathRespawnPoint = New PointF(respawnX, respawnY)
                            motionPathRespawnDuration = Math.Max(50, Math.Min(5000, motionPathRespawnDuration))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathExitDuration") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathExitDuration").InnerText, motionPathExitDuration)
                            motionPathExitDuration = Math.Max(250, Math.Min(30000, motionPathExitDuration))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathRemoveSolenoidID") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathRemoveSolenoidID").InnerText, motionPathRemoveSolenoidID)
                            motionPathRemoveSolenoidID = Math.Max(0, Math.Min(255, motionPathRemoveSolenoidID))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathRemoveLampID") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathRemoveLampID").InnerText, motionPathRemoveLampID)
                            motionPathRemoveLampID = Math.Max(0, Math.Min(255, motionPathRemoveLampID))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathRemoveB2SID") IsNot Nothing Then
                            Integer.TryParse(innerNode.Attributes("MotionPathRemoveB2SID").InnerText, motionPathRemoveB2SID)
                            motionPathRemoveB2SID = Math.Max(0, Math.Min(250, motionPathRemoveB2SID))
                        End If
                        If isimagesnippit AndAlso innerNode.Attributes("MotionPathExitPoints") IsNot Nothing Then
                            motionPathExitPoints = ParseMotionPathPoints(innerNode.Attributes("MotionPathExitPoints").InnerText)
                        End If
                        Dim visible As Boolean = (CInt(innerNode.Attributes("Visible").InnerText) = 1)
                        Dim loc As Point = New Point(CInt(innerNode.Attributes("LocX").InnerText), CInt(innerNode.Attributes("LocY").InnerText))
                        Dim size As Size = New Size(CInt(innerNode.Attributes("Width").InnerText), CInt(innerNode.Attributes("Height").InnerText))
                        Dim infinityAnimationFrame As Boolean = isimagesnippit AndAlso
                            name.StartsWith("PA_InfinityLights", StringComparison.OrdinalIgnoreCase)
                        Dim fullResolutionAttribute As Xml.XmlAttribute = innerNode.Attributes("RuntimeSnippitImage")
                        ' Newer exports name the stored picture to use instead of
                        ' repeating it as a second RuntimeSnippitImage copy.
                        Dim sharedSnippetPicture As Boolean = False
                        If fullResolutionAttribute Is Nothing AndAlso innerNode.Attributes("RuntimeSnippitSource") IsNot Nothing Then
                            Dim storedPicture As String = innerNode.Attributes("RuntimeSnippitSource").InnerText
                            If storedPicture = "Image" OrElse storedPicture = "DesignerSourceImage" Then
                                fullResolutionAttribute = innerNode.Attributes(storedPicture)
                                sharedSnippetPicture = fullResolutionAttribute IsNot Nothing AndAlso innerNode.Attributes("RuntimeSnippitSourceExact") Is Nothing
                            End If
                        End If
                        Dim fullResolutionSnippet As Boolean = isimagesnippit AndAlso Not infinityAnimationFrame AndAlso Not nativerotation AndAlso
                            picboxtype = B2SPictureBox.ePictureBoxType.StandardImage AndAlso fullResolutionAttribute IsNot Nothing
                        Dim useRuntimeSnippetImage As Boolean = fullResolutionAttribute IsNot Nothing AndAlso
                            (fullResolutionSnippet OrElse infinityAnimationFrame)
                        Dim image As Image = Base64ToImage(If(useRuntimeSnippetImage, fullResolutionAttribute.InnerText, innerNode.Attributes("Image").InnerText))
                        If sharedSnippetPicture AndAlso useRuntimeSnippetImage AndAlso image IsNot Nothing Then
                            ' Same copy the Designer compared, so the pixels and the
                            ' resolution match a separately stored picture exactly.
                            ' Byte-identical pictures (Exact) load as they always did.
                            Dim loaded As New Bitmap(image)
                            image.Dispose()
                            image = loaded
                        End If
                        Dim infinityFrameSize As Size = If(image Is Nothing, Size.Empty, image.Size)
                        Dim infinityFrameTiles As Generic.List(Of B2SPictureBox.SparseAnimationTile) = Nothing
                        If infinityAnimationFrame AndAlso image IsNot Nothing Then
                            infinityFrameTiles = CreateSparseInfinityFrame(image)
                            If infinityFrameTiles IsNot Nothing AndAlso infinityFrameTiles.Count > 0 Then
                                image.Dispose()
                                image = Nothing
                            End If
                        End If
                        Dim dynamicFrontLightField As Image = Nothing
                        If dynamicFrontLighting AndAlso innerNode.Attributes("DynamicFrontLightField") IsNot Nothing Then
                            dynamicFrontLightField = Base64ToImage(innerNode.Attributes("DynamicFrontLightField").InnerText)
                        End If
                        Dim offimage As Image = Nothing
                        If innerNode.Attributes("OffImage") IsNot Nothing Then
                            offimage = Base64ToImage(innerNode.Attributes("OffImage").InnerText)
                        End If
                        ' B2S Pro Path Animation: only for an image snippet that has no
                        ' other movement. Like a rolling ball, its canvas is not cropped
                        ' so the authored center stays the path's reference point.
                        Dim snippetPathAnim As PathAnimSettings = Nothing
                        If isimagesnippit AndAlso Not nativerotation AndAlso Not pivotAnimation AndAlso
                           (motionPathPoints Is Nothing OrElse motionPathPoints.Count < 2) Then
                            snippetPathAnim = PathAnimSettings.ReadFrom(innerNode)
                        End If
                        Dim preserveRollingCanvas As Boolean = (isimagesnippit AndAlso motionPathRollEnabled) OrElse snippetPathAnim IsNot Nothing
                        If image IsNot Nothing AndAlso picboxtype = B2SPictureBox.ePictureBoxType.StandardImage AndAlso Not nativerotation AndAlso Not preserveRollingCanvas AndAlso Not fullResolutionSnippet Then
                            ' Events of overlapping pictures get merged #76, crop image transparency
                            image = CropImageToTransparency(image, offimage, loc, size)
                        End If
                        ' create new picturebox control
                        Dim picbox As B2SPictureBox = New B2SPictureBox()
                        Dim IsOnBackglass As Boolean = (parent = "Backglass")
                        picbox.Name = "PictureBox" & id.ToString()
                        Dim pivotRandomStrength As Single = 0.0F
                        If innerNode.Attributes("PivotRandomStrength") IsNot Nothing Then
                            Single.TryParse(innerNode.Attributes("PivotRandomStrength").InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, pivotRandomStrength)
                        End If
                        If Single.IsNaN(pivotRandomStrength) OrElse Single.IsInfinity(pivotRandomStrength) Then pivotRandomStrength = 0.0F
                        picbox.PivotRandomStrength = Math.Max(0.0F, Math.Min(100.0F, pivotRandomStrength))
                        picbox.GroupName = name
                        picbox.Location = loc
                        picbox.Size = size
                        ' Pivot triggers own both ON and OFF states; do not also route
                        ' this image through legacy visibility switching.
                        picbox.RomID = If(pivotAnimation, 0, romid)
                        picbox.RomIDType = romidtype
                        picbox.RomIDValue = romidvalue
                        picbox.RomInverted = rominverted
                        picbox.Intensity = intensity
                        picbox.InitialState = initialstate
                        picbox.FlasherPulseDuration = flasherPulseDuration
                        picbox.DualMode = dualmode
                        picbox.BackgroundImage = image
                        If infinityFrameTiles IsNot Nothing AndAlso infinityFrameTiles.Count > 0 Then
                            picbox.SetSparseAnimationFrame(infinityFrameTiles, infinityFrameSize)
                        End If
                        picbox.OffImage = offimage
                        picbox.IsImageSnippit = isimagesnippit
                        picbox.ArtworkPixelLighting = artworkPixelLighting
                        picbox.SeparateLightLayer = separateLightLayer
                        picbox.DynamicFrontLighting = dynamicFrontLighting AndAlso dynamicFrontLightField IsNot Nothing
                        picbox.DynamicFrontShowLight = picbox.DynamicFrontLighting AndAlso dynamicFrontShowLight
                        picbox.DynamicFrontTargetSnippetID = dynamicFrontTargetSnippetID
                        picbox.DynamicFrontTargetSelectionDefined = dynamicFrontTargetSelectionDefined
                        picbox.DynamicFrontTargetSnippetIDs.Clear()
                        picbox.DynamicFrontTargetSnippetIDs.UnionWith(dynamicFrontTargetSnippetIDs)
                        picbox.DynamicFrontLightField = dynamicFrontLightField
                        If picbox.DynamicFrontLighting Then
                            If innerNode.Attributes("DynamicLightExposure") IsNot Nothing Then picbox.DynamicLightExposure = Math.Max(0, Math.Min(1600, CInt(innerNode.Attributes("DynamicLightExposure").InnerText)))
                            If innerNode.Attributes("DynamicLightColor") IsNot Nothing Then picbox.DynamicLightColor = String2Color(innerNode.Attributes("DynamicLightColor").InnerText)
                            If innerNode.Attributes("DynamicFlasherStyle") IsNot Nothing Then picbox.DynamicFlasherStyle = CInt(innerNode.Attributes("DynamicFlasherStyle").InnerText)
                            If innerNode.Attributes("DynamicSaturation") IsNot Nothing Then picbox.DynamicSaturation = Math.Max(0, Math.Min(200, CInt(innerNode.Attributes("DynamicSaturation").InnerText)))
                            If innerNode.Attributes("DynamicHighlightProtection") IsNot Nothing Then picbox.DynamicHighlightProtection = Math.Max(0, Math.Min(100, CInt(innerNode.Attributes("DynamicHighlightProtection").InnerText)))
                            If innerNode.Attributes("DynamicDarkAreaLift") IsNot Nothing Then picbox.DynamicDarkAreaLift = Math.Max(0, Math.Min(100, CInt(innerNode.Attributes("DynamicDarkAreaLift").InnerText)))
                            If innerNode.Attributes("DynamicTransmissionContrast") IsNot Nothing Then picbox.DynamicTransmissionContrast = Math.Max(0, Math.Min(300, CInt(innerNode.Attributes("DynamicTransmissionContrast").InnerText)))
                            If innerNode.Attributes("DynamicLightTemperature") IsNot Nothing Then picbox.DynamicLightTemperature = Math.Max(2000, Math.Min(6500, CInt(innerNode.Attributes("DynamicLightTemperature").InnerText)))
                        End If
                        ' This image retains source pixels and the complete authored rectangle.
                        picbox.HasFullResolutionSnippet = fullResolutionSnippet
                        ' Pivot artwork must use the background's X/Y scaling so its saved
                        ' editor placement stays exact. A ball keeps a round visual while
                        ' its center follows those same scaled coordinates.
                        picbox.PreservePhysicsArtworkAspect = physicsBall
                        picbox.PreservePhysicsArtworkArea = physicsBall
                        If physicsBall AndAlso innerNode.Attributes("PhysicsSelectionMaskData") IsNot Nothing Then
                            Dim physicsMaskSize As Size = Size.Empty
                            picbox.PhysicsSelectionMaskAlpha = DecodePhysicsSelectionMask(innerNode.Attributes("PhysicsSelectionMaskData").InnerText,
                                                                                          physicsMaskSize)
                            picbox.PhysicsSelectionMaskSize = physicsMaskSize
                        End If
                        picbox.SnippitRotationStopBehaviour = picboxrotationstopbehaviour
                        picbox.RotationDirection = picboxrotationdirection
                        picbox.AutoStartRotation = automaticrotationcontinuous
                        picbox.NativeRotation = nativerotation
                        picbox.NativeRotationSteps = Math.Max(2, picboxrotatesteps)
                        picbox.NativeRotationInterval = Math.Max(10, picboxrotateinterval)
                        picbox.RotationPivotX = If(pivotAnimation, externalPivotX, Math.Max(0.0F, Math.Min(1.0F, externalPivotX)))
                        picbox.RotationPivotY = If(pivotAnimation, externalPivotY, Math.Max(0.0F, Math.Min(1.0F, externalPivotY)))
                        picbox.RotationTipX = Math.Max(0.0F, Math.Min(1.0F, externalPivotTipX))
                        picbox.RotationTipY = Math.Max(0.0F, Math.Min(1.0F, externalPivotTipY))
                        picbox.PivotPhysicsEnabled = pivotPhysicsEnabled AndAlso pivotAnimation
                        picbox.PivotPhysicsWeight = Math.Max(0.1F, Math.Min(100.0F, pivotPhysicsWeight))
                        picbox.PivotPhysicsFriction = Math.Max(0.0F, Math.Min(20.0F, pivotPhysicsFriction))
                        picbox.PivotPhysicsGrip = Math.Max(0.0F, Math.Min(1.0F, pivotPhysicsGrip))
                        picbox.PivotPhysicsResponseMode = Math.Max(0, Math.Min(2, pivotPhysicsResponseMode))
                        picbox.PivotPhysicsKnockdownAngle = Math.Max(-360.0F, Math.Min(360.0F, pivotPhysicsKnockdownAngle))
                        picbox.PivotPhysicsKnockdownDuration = Math.Max(10, Math.Min(5000, pivotPhysicsKnockdownDuration))
                        picbox.PivotPhysicsResetDelay = Math.Max(0, Math.Min(30000, pivotPhysicsResetDelay))
                        picbox.PivotPhysicsBounce = If(Single.IsNaN(pivotPhysicsBounce), 0.0F, Math.Max(0.0F, Math.Min(90.0F, pivotPhysicsBounce)))
                        picbox.PivotPhysicsBounceForward = If(Single.IsNaN(pivotPhysicsBounceForward), 0.0F, Math.Max(0.0F, Math.Min(90.0F, pivotPhysicsBounceForward)))
                        picbox.PivotPhysicsBounceTime = Math.Max(20, Math.Min(2000, pivotPhysicsBounceTime))
                        picbox.PivotWeightEnabled = pivotWeight AndAlso picbox.PivotPhysicsEnabled
                        picbox.PivotWeightArm = New PointF((pivotWeightX - externalPivotX) * picbox.Width, (pivotWeightY - externalPivotY) * picbox.Height)
                        picbox.PivotWeightStrength = Math.Max(1.0F, Math.Min(100.0F, pivotWeightStrength))
                        If pivotAnimation AndAlso image IsNot Nothing Then picbox.ConfigurePhysicsCollisionOutline(image)
                        picbox.MotionPathDuration = motionPathDuration
                        picbox.MotionPathLoop = motionPathLoop
                        If innerNode.Attributes("MotionPathSwitchID") IsNot Nothing Then picbox.MotionPathSwitchID = Math.Max(0, Math.Min(255, CInt(innerNode.Attributes("MotionPathSwitchID").InnerText)))
                        If innerNode.Attributes("MotionPathStopSwitchID") IsNot Nothing Then picbox.MotionPathStopSwitchID = Math.Max(0, Math.Min(255, CInt(innerNode.Attributes("MotionPathStopSwitchID").InnerText)))
                        If innerNode.Attributes("MotionPathStopLampID") IsNot Nothing Then picbox.MotionPathStopLampID = Math.Max(0, Math.Min(255, CInt(innerNode.Attributes("MotionPathStopLampID").InnerText)))
                        If innerNode.Attributes("MotionPathStopSolenoidID") IsNot Nothing Then picbox.MotionPathStopSolenoidID = Math.Max(0, Math.Min(255, CInt(innerNode.Attributes("MotionPathStopSolenoidID").InnerText)))
                        If innerNode.Attributes("MotionPathResumeSwitchID") IsNot Nothing Then picbox.MotionPathResumeSwitchID = Math.Max(0, Math.Min(255, CInt(innerNode.Attributes("MotionPathResumeSwitchID").InnerText)))
                        If innerNode.Attributes("MotionPathResumeLampID") IsNot Nothing Then picbox.MotionPathResumeLampID = Math.Max(0, Math.Min(255, CInt(innerNode.Attributes("MotionPathResumeLampID").InnerText)))
                        If innerNode.Attributes("MotionPathResumeSolenoidID") IsNot Nothing Then picbox.MotionPathResumeSolenoidID = Math.Max(0, Math.Min(255, CInt(innerNode.Attributes("MotionPathResumeSolenoidID").InnerText)))
                        If innerNode.Attributes("MotionPathRemoveSwitchID") IsNot Nothing Then picbox.MotionPathRemoveSwitchID = Math.Max(0, Math.Min(255, CInt(innerNode.Attributes("MotionPathRemoveSwitchID").InnerText)))
                        picbox.MotionPathSolenoidID = motionPathSolenoidID
                        picbox.MotionPathLampID = motionPathLampID
                        picbox.MotionPathB2SID = motionPathB2SID
                        picbox.MotionPathStopB2SID = motionPathStopB2SID
                        picbox.MotionPathResumeB2SID = motionPathResumeB2SID
                        picbox.MotionPathQueueTriggers = motionPathQueueTriggers
                        picbox.MotionPathRollEnabled = motionPathRollEnabled
                        picbox.MotionPathSequenceGroup = motionPathSequenceGroup
                        picbox.MotionPathSequenceOrder = motionPathSequenceOrder
                        picbox.MotionPathDrainAll = motionPathDrainAll
                        picbox.MotionPathGravityDrop = motionPathGravityDrop
                        picbox.MotionPathRespawnEnabled = motionPathRespawnEnabled
                        picbox.MotionPathRespawnPoint = motionPathRespawnPoint
                        picbox.MotionPathRespawnDuration = motionPathRespawnDuration
                        picbox.MotionPathExitDuration = motionPathExitDuration
                        picbox.MotionPathRemoveSolenoidID = motionPathRemoveSolenoidID
                        picbox.MotionPathRemoveLampID = motionPathRemoveLampID
                        picbox.MotionPathRemoveB2SID = motionPathRemoveB2SID
                        If motionPathPoints IsNot Nothing AndAlso motionPathPoints.Count >= 2 Then
                            picbox.MotionPathPoints.AddRange(motionPathPoints)
                        End If
                        If motionPathExitPoints IsNot Nothing AndAlso motionPathExitPoints.Count >= 2 Then picbox.MotionPathExitPoints.AddRange(motionPathExitPoints)
                        B2SData.RegisterMotionPathSequence(picbox)
                        If snippetPathAnim IsNot Nothing AndAlso IsOnBackglass Then
                            picbox.PathAnim = snippetPathAnim
                            B2SData.PathAnimPictures.Add(picbox)
                        End If
                        picbox.ZOrder = zorder
                        picbox.PictureBoxType = picboxtype
                        If IsOnBackglass Then
                            picbox.Type = B2SBaseBox.eType.OnBackglass
                            Me.Controls.Add(picbox)
                            ' add to general collection
                            B2SData.Illuminations.Add(picbox)
                            ' maybe add ZOrder info
                            If zorder > 0 Then
                                B2SData.UseZOrder = True
                                B2SData.ZOrderImages.Add(picbox)
                            End If
                        Else
                            If Not B2SSettings.HideB2SDMD Then
                                CheckDMDForm()
                                picbox.Type = B2SBaseBox.eType.OnDMD
                                formDMD.Controls.Add(picbox)
                                ' add to general collection
                                B2SData.DMDIlluminations.Add(picbox)
                                ' maybe add ZOrder info
                                If zorder > 0 Then
                                    B2SData.UseDMDZOrder = True
                                    B2SData.ZOrderDMDImages.Add(picbox)
                                End If
                            End If
                        End If
                        picbox.BringToFront()
                        picbox.Visible = False

                        ' add illumination into group
                        B2SData.IlluminationGroups.Add(picbox)
                        If externalGridName.Length > 0 Then
                            B2SData.RegisterExternalPositionGrid(picbox, externalGridName, name, externalGridRepresentative, externalGridDuration)
                        End If
                        If externalPivotGroup.Length > 0 Then
                            B2SData.RegisterExternalPivot(picbox, externalPivotGroup, name, externalPivotRepresentative, externalPivotAngle, externalPivotDuration)
                        End If
                        If pivotAnimation Then
                            picbox.RotationPivotX = externalPivotX
                            picbox.RotationPivotY = externalPivotY
                            picbox.PivotAttachName = pivotAttachTo
                            ' Fist leads (PivotPunch="1", written only when ticked): saved angles give the start and timing.
                            picbox.PunchRestAngle = pivotDownAngle : picbox.PunchEndAngle = pivotUpAngle
                            picbox.PivotPunch = pivotPunch AndAlso pivotAttachTo.Length > 0
                            picbox.PivotPunchX = pivotPunchX : picbox.PivotPunchY = pivotPunchY
                            B2SData.RegisterPivotPicture(picbox)
                            ' A collision-driven pivot is stationary until its linked physics ball
                            ' transfers angular impulse. Legacy scripted pivots retain their existing
                            ' command/ROM registration path unchanged.
                            If Not picbox.PivotPhysicsEnabled Then
                                If pivotPositions >= 2 AndAlso (pivotTriggerType = 1 OrElse pivotTriggerType = 2 OrElse pivotTriggerType = 3 OrElse pivotTriggerType = 5) Then
                                    B2SData.RegisterPivotPositions(picbox, pivotTriggerType, pivotTriggerID, pivotPositions, pivotPositionStart, pivotPositionDirection, externalPivotDuration,
                                                                   pivotPositionArc, pivotDownAngle, pivotUpAngle)
                                ElseIf pivotTriggerType = 0 Then
                                    B2SData.RegisterSingleImagePivot(picbox, "Pivot:" & name, pivotDownTrigger, pivotDownAngle, pivotUpTrigger, pivotUpAngle, externalPivotDuration)
                                Else
                                    ' "Start in up position" is a turned-around flipper: rests up, moves down while the trigger is on.
                                    picbox.PivotTriggerReverse = (pivotTriggerReverse OrElse pivotStartUp) AndAlso pivotTriggerType <> 4
                                    B2SData.RegisterPivotTrigger(picbox, pivotTriggerType, pivotTriggerID, pivotDownAngle, pivotUpAngle, externalPivotDuration, pivotAutomaticOscillation, pivotStartUp)
                                End If
                            End If
                            ' Optional pivot-to-pivot strike (B2S Pro files only; absent attribute = unchanged).
                            If pivotStrikeTarget.Length > 0 Then
                                B2SData.RegisterPivotStrike(picbox, pivotStrikeTarget, pivotStrikeStrength, pivotStrikeContact,
                                                            pivotStrikeDirection, If(pivotUpAngle < pivotDownAngle, -1, 1))
                            End If
                        End If
                        If physicsBall AndAlso Not physicsBounds.IsEmpty Then
                            B2SData.RegisterPhysicsBall(picbox, physicsFlipperName, physicsBounds, physicsGravity,
                                                        physicsFlipperStrength, physicsBoundaryBounce, physicsBoundaryPaths, physicsObstacles, physicsSwitchZones, physicsLauncher,
                                                        physicsBoundarySegmentBounces, physicsObstacleBounces, physicsPivotTargetNames, physicsLauncher2)
                        End If
                        If picbox.MotionPathPoints.Count >= 2 AndAlso motionPathSolenoidID > 0 Then
                            If Not B2SData.UsedMotionPathSolenoidIDs.ContainsKey(motionPathSolenoidID) Then
                                B2SData.UsedMotionPathSolenoidIDs.Add(motionPathSolenoidID, New List(Of B2SPictureBox)())
                            End If
                            B2SData.UsedMotionPathSolenoidIDs(motionPathSolenoidID).Add(picbox)
                        End If
                        If picbox.MotionPathPoints.Count >= 2 AndAlso motionPathLampID > 0 Then
                            If Not B2SData.UsedMotionPathLampIDs.ContainsKey(motionPathLampID) Then
                                B2SData.UsedMotionPathLampIDs.Add(motionPathLampID, New List(Of B2SPictureBox)())
                            End If
                            B2SData.UsedMotionPathLampIDs(motionPathLampID).Add(picbox)
                        End If
                        If picbox.MotionPathPoints.Count >= 2 AndAlso motionPathB2SID > 0 Then
                            If Not B2SData.UsedMotionPathB2SIDs.ContainsKey(motionPathB2SID) Then
                                B2SData.UsedMotionPathB2SIDs.Add(motionPathB2SID, New List(Of B2SPictureBox)())
                            End If
                            B2SData.UsedMotionPathB2SIDs(motionPathB2SID).Add(picbox)
                        End If
                        If picbox.MotionPathPoints.Count >= 2 AndAlso motionPathStopB2SID > 0 Then
                            If Not B2SData.UsedMotionPathStopB2SIDs.ContainsKey(motionPathStopB2SID) Then
                                B2SData.UsedMotionPathStopB2SIDs.Add(motionPathStopB2SID, New List(Of B2SPictureBox)())
                            End If
                            B2SData.UsedMotionPathStopB2SIDs(motionPathStopB2SID).Add(picbox)
                        End If
                        If picbox.MotionPathPoints.Count >= 2 AndAlso motionPathResumeB2SID > 0 Then
                            If Not B2SData.UsedMotionPathResumeB2SIDs.ContainsKey(motionPathResumeB2SID) Then
                                B2SData.UsedMotionPathResumeB2SIDs.Add(motionPathResumeB2SID, New List(Of B2SPictureBox)())
                            End If
                            B2SData.UsedMotionPathResumeB2SIDs(motionPathResumeB2SID).Add(picbox)
                        End If
                        If (picbox.MotionPathExitPoints.Count >= 2 OrElse picbox.MotionPathGravityDrop) AndAlso motionPathRemoveSolenoidID > 0 Then
                            If Not B2SData.UsedMotionPathRemoveSolenoidIDs.ContainsKey(motionPathRemoveSolenoidID) Then B2SData.UsedMotionPathRemoveSolenoidIDs.Add(motionPathRemoveSolenoidID, New List(Of B2SPictureBox)())
                            B2SData.UsedMotionPathRemoveSolenoidIDs(motionPathRemoveSolenoidID).Add(picbox)
                        End If
                        If (picbox.MotionPathExitPoints.Count >= 2 OrElse picbox.MotionPathGravityDrop) AndAlso motionPathRemoveLampID > 0 Then
                            If Not B2SData.UsedMotionPathRemoveLampIDs.ContainsKey(motionPathRemoveLampID) Then B2SData.UsedMotionPathRemoveLampIDs.Add(motionPathRemoveLampID, New List(Of B2SPictureBox)())
                            B2SData.UsedMotionPathRemoveLampIDs(motionPathRemoveLampID).Add(picbox)
                        End If
                        If (picbox.MotionPathExitPoints.Count >= 2 OrElse picbox.MotionPathGravityDrop) AndAlso motionPathRemoveB2SID > 0 Then
                            If Not B2SData.UsedMotionPathRemoveB2SIDs.ContainsKey(motionPathRemoveB2SID) Then B2SData.UsedMotionPathRemoveB2SIDs.Add(motionPathRemoveB2SID, New List(Of B2SPictureBox)())
                            B2SData.UsedMotionPathRemoveB2SIDs(motionPathRemoveB2SID).Add(picbox)
                        End If

                        ' maybe do picture rotating
                        If picboxrotatesteps > 0 AndAlso nativerotation AndAlso picboxtype = B2SPictureBox.ePictureBoxType.MechRotatingImage Then
                            ' Native mechanical rotation keeps one bitmap and maps
                            ' each reported mech position directly to a paint angle.
                            B2SData.UseMechRotatingImage = True
                            If Not B2SData.RotatingPictureBox.ContainsKey(romid) Then
                                B2SData.RotatingPictureBox.Add(romid, picbox)
                            Else
                                B2SData.RotatingPictureBox(romid) = picbox
                            End If
                            picbox.SetNativeMechPosition(0)
                        ElseIf picboxrotatesteps > 0 AndAlso Not nativerotation Then
                            If picboxtype = B2SPictureBox.ePictureBoxType.SelfRotatingImage AndAlso B2SData.RotatingImages.Count = 0 Then
                                Me.rotateTimerInterval = picboxrotateinterval
                                RotateImage(picbox, picboxrotatesteps, picboxrotationdirection, B2SPictureBox.ePictureBoxType.SelfRotatingImage)
                            ElseIf picboxtype = B2SPictureBox.ePictureBoxType.MechRotatingImage AndAlso B2SData.RotatingImages.Count = 0 Then
                                RotateImage(picbox, picboxrotatesteps, picboxrotationdirection, B2SPictureBox.ePictureBoxType.MechRotatingImage, romidtype, romid)
                            End If
                        End If
                    Next
                End If

                ' get all score infos
                Dim dream7index As Integer = 1
                Dim renderedandreelindex As Integer = 1
                If topnode.SelectSingleNode("Scores") IsNot Nothing AndAlso topnode.SelectNodes("Scores/Score") IsNot Nothing Then

                    Dim rollinginterval As Integer = 0
                    If topnode.SelectSingleNode("Scores").Attributes("ReelRollingInterval") IsNot Nothing Then
                        rollinginterval = CInt(topnode.SelectSingleNode("Scores").Attributes("ReelRollingInterval").InnerText)
                    End If

                    For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Scores/Score")

                        Dim parent As String = innerNode.Attributes("Parent").InnerText
                        Dim id As Integer = CInt(innerNode.Attributes("ID").InnerText)
                        Dim scoreZOrder As Integer = 0
                        If innerNode.Attributes("ZOrder") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("ZOrder").InnerText, scoreZOrder)
                        Dim setid As Integer = 0
                        If innerNode.Attributes("ReelIlluImageSet") IsNot Nothing Then
                            setid = CInt(innerNode.Attributes("ReelIlluImageSet").InnerText)
                        End If
                        Dim reeltype As String = innerNode.Attributes("ReelType").InnerText
                        Dim keepDigitAspect As Boolean = innerNode.Attributes("KeepDigitAspect") IsNot Nothing AndAlso innerNode.Attributes("KeepDigitAspect").InnerText = "1"
                        Dim reelDigitWidth As Integer = 0
                        If innerNode.Attributes("ReelDigitWidth") IsNot Nothing Then Integer.TryParse(innerNode.Attributes("ReelDigitWidth").InnerText, reelDigitWidth)
                        reelDigitWidth = Math.Max(0, reelDigitWidth)
                        ' B2S Pro "Digits only" reel: see-through paper, no 3D look, the layers behind drawn in.
                        Dim digitsOnly As Boolean = B2SData.UnifiedLayerDeck AndAlso innerNode.Attributes("ReelDigitsOnly") IsNot Nothing AndAlso innerNode.Attributes("ReelDigitsOnly").InnerText = "1"
                        Dim digitsColor As Color = Color.Empty
                        If digitsOnly AndAlso innerNode.Attributes("ReelDigitsColor") IsNot Nothing Then digitsColor = String2Color(innerNode.Attributes("ReelDigitsColor").InnerText)
                        Dim reellitcolor As Color = String2Color(innerNode.Attributes("ReelLitColor").InnerText)
                        Dim reeldarkcolor As Color = String2Color(innerNode.Attributes("ReelDarkColor").InnerText)
                        Dim d7glow As Single = CSng(innerNode.Attributes("Glow").InnerText) / 100
                        Dim d7thickness As Single = CSng(innerNode.Attributes("Thickness").InnerText) / 100
                        Dim d7shear As Single = CSng(innerNode.Attributes("Shear").InnerText) / 100
                        Dim digits As Integer = CInt(innerNode.Attributes("Digits").InnerText)
                        Dim spacing As Integer = CInt(innerNode.Attributes("Spacing").InnerText)
                        Dim hidden As Boolean = False
                        If innerNode.Attributes("DisplayState") IsNot Nothing Then
                            hidden = (CInt(innerNode.Attributes("DisplayState").InnerText) = 1)
                        End If
                        Dim reel3DEnabled As Boolean = False
                        Dim reel3DBrightness As Integer = 100
                        Dim reel3DTemperature As Integer = 4000
                        Dim reel3DDepth As Integer = 100
                        Dim reel3DGlass As Integer = 55
                        Dim reel3DStyle As Integer = 0
                        Dim reel3DCurve As Integer = 100
                        Dim reel3DShadow As Integer = 100
                        Dim reel3DGlassStyle As Integer = 0
                        If innerNode.Attributes("Reel3DEnabled") IsNot Nothing Then reel3DEnabled = (innerNode.Attributes("Reel3DEnabled").InnerText = "1")
                        Dim parsedReel3DValue As Integer
                        If innerNode.Attributes("Reel3DBrightness") IsNot Nothing AndAlso Integer.TryParse(innerNode.Attributes("Reel3DBrightness").InnerText, parsedReel3DValue) Then reel3DBrightness = parsedReel3DValue
                        If innerNode.Attributes("Reel3DTemperature") IsNot Nothing AndAlso Integer.TryParse(innerNode.Attributes("Reel3DTemperature").InnerText, parsedReel3DValue) Then reel3DTemperature = parsedReel3DValue
                        If innerNode.Attributes("Reel3DDepth") IsNot Nothing AndAlso Integer.TryParse(innerNode.Attributes("Reel3DDepth").InnerText, parsedReel3DValue) Then reel3DDepth = parsedReel3DValue
                        If innerNode.Attributes("Reel3DGlass") IsNot Nothing AndAlso Integer.TryParse(innerNode.Attributes("Reel3DGlass").InnerText, parsedReel3DValue) Then reel3DGlass = parsedReel3DValue
                        ' B2S Pro Realistic reel style (absent = Classic, the original 3D look)
                        If innerNode.Attributes("Reel3DStyle") IsNot Nothing AndAlso Integer.TryParse(innerNode.Attributes("Reel3DStyle").InnerText, parsedReel3DValue) Then reel3DStyle = Math.Max(0, Math.Min(ReelBehindGlass.Style, parsedReel3DValue))
                        ' B2S Pro reel glass sliders (the Reel Glass Lab), used by every reel style.
                        ' Absent = the lab defaults for Behind glass, otherwise neutral (no change).
                        Dim behindGlassSettings As ReelBehindGlass.Settings = ReelBehindGlass.Settings.ReadFrom(innerNode, If(reel3DStyle = ReelBehindGlass.Style, New ReelBehindGlass.Settings(), ReelBehindGlass.Settings.Neutral()))
                        If innerNode.Attributes("Reel3DCurve") IsNot Nothing AndAlso Integer.TryParse(innerNode.Attributes("Reel3DCurve").InnerText, parsedReel3DValue) Then reel3DCurve = Math.Max(0, Math.Min(ReelRealistic.MaximumCurve, parsedReel3DValue))
                        If innerNode.Attributes("Reel3DShadow") IsNot Nothing AndAlso Integer.TryParse(innerNode.Attributes("Reel3DShadow").InnerText, parsedReel3DValue) Then reel3DShadow = Math.Max(0, Math.Min(200, parsedReel3DValue))
                        ' B2S Pro soft glass (absent = the original reflection lines)
                        If innerNode.Attributes("Reel3DGlassStyle") IsNot Nothing AndAlso Integer.TryParse(innerNode.Attributes("Reel3DGlassStyle").InnerText, parsedReel3DValue) Then reel3DGlassStyle = Math.Max(0, Math.Min(ReelGlass.MaximumStyle, parsedReel3DValue))
                        ' B2S Pro reel dividers (0 = off; only written by the Designer when on).
                        Dim reel3DDividerWidth As Integer = 0
                        If innerNode.Attributes("Reel3DDividers") IsNot Nothing AndAlso innerNode.Attributes("Reel3DDividers").InnerText = "1" Then
                            reel3DDividerWidth = ReelDivider.DefaultWidth
                            If innerNode.Attributes("Reel3DDividerWidth") IsNot Nothing AndAlso Integer.TryParse(innerNode.Attributes("Reel3DDividerWidth").InnerText, parsedReel3DValue) Then
                                reel3DDividerWidth = Math.Max(ReelDivider.MinimumWidth, Math.Min(ReelDivider.MaximumWidth, parsedReel3DValue))
                            End If
                        End If
                        reel3DBrightness = Math.Max(0, Math.Min(400, reel3DBrightness))
                        reel3DTemperature = Math.Max(2000, Math.Min(6500, reel3DTemperature))
                        reel3DDepth = Math.Max(0, Math.Min(200, reel3DDepth))
                        reel3DGlass = Math.Max(0, Math.Min(200, reel3DGlass))
                        Dim loc As Point = New Point(CInt(innerNode.Attributes("LocX").InnerText) - 1, CInt(innerNode.Attributes("LocY").InnerText))
                        Dim size As Size = New Size(CInt(innerNode.Attributes("Width").InnerText), CInt(innerNode.Attributes("Height").InnerText))
                        Dim b2sstartdigit As Integer = 0
                        Dim b2sscoretype As Integer = 0
                        Dim b2splayerno As Integer = 0
                        If innerNode.Attributes("B2SStartDigit") IsNot Nothing Then b2sstartdigit = CInt(innerNode.Attributes("B2SStartDigit").InnerText)
                        If innerNode.Attributes("B2SScoreType") IsNot Nothing Then b2sscoretype = CInt(innerNode.Attributes("B2SScoreType").InnerText)
                        If innerNode.Attributes("B2SPlayerNo") IsNot Nothing Then b2splayerno = CInt(innerNode.Attributes("B2SPlayerNo").InnerText)
                        Dim dream7b2sstartdigit As Integer = b2sstartdigit
                        Dim startdigit As Integer = If(b2sstartdigit > 0, b2sstartdigit, renderedandreelindex)
                        Dim romid As Integer = 0
                        Dim romidtype As Integer = 0
                        Dim romidvalue As Integer = 0
                        If innerNode.Attributes("ReelIlluB2SID") IsNot Nothing Then
                            romid = CInt(innerNode.Attributes("ReelIlluB2SID").InnerText)
                            If innerNode.Attributes("ReelIlluB2SValue") IsNot Nothing Then
                                romidvalue = CInt(innerNode.Attributes("ReelIlluB2SValue").InnerText)
                            End If
                            romidtype = 1
                        End If
                        Dim soundName As String = String.Empty

                        ' set some tmp vars
                        Dim isOnBackglass As Boolean = (parent = "Backglass")
                        Dim isDream7LEDs As Boolean = (reeltype.StartsWith("dream7", StringComparison.CurrentCultureIgnoreCase))
                        Dim isRenderedLEDs As Boolean = (reeltype.StartsWith("rendered", StringComparison.CurrentCultureIgnoreCase))
                        Dim isReels As Boolean = Not (isDream7LEDs OrElse isRenderedLEDs)
                        Dim glowbulb As SizeF = Nothing
                        Dim glow As Integer = d7glow
                        Dim ledtype As String = String.Empty

                        ' set led type
                        If isDream7LEDs Then
                            ledtype = reeltype.Substring(9)
                        ElseIf isRenderedLEDs Then
                            ledtype = reeltype.Substring(11)
                        End If

                        ' maybe get default glow value
                        If B2SSettings.DefaultGlow = -1 Then
                            B2SSettings.DefaultGlow = d7glow
                        End If

                        ' set preferred LED settings
                        If isRenderedLEDs OrElse isDream7LEDs Then
                            If B2SSettings.IsGameNameFound AndAlso B2SSettings.UsedLEDType <> B2SSettings.eLEDTypes.Undefined Then
                                isDream7LEDs = (B2SSettings.UsedLEDType = B2SSettings.eLEDTypes.Dream7)
                                isRenderedLEDs = (B2SSettings.UsedLEDType = B2SSettings.eLEDTypes.Rendered)
                            ElseIf B2SSettings.UsedLEDType = B2SSettings.eLEDTypes.Undefined Then
                                B2SSettings.UsedLEDType = If(isDream7LEDs, B2SSettings.eLEDTypes.Dream7, B2SSettings.eLEDTypes.Rendered)
                            End If
                            If B2SSettings.IsGameNameFound AndAlso B2SSettings.GlowIndex > -1 Then
                                glow = B2SSettings.GlowIndex * 8
                            End If
                            If B2SSettings.IsGameNameFound AndAlso B2SSettings.IsGlowBulbOn Then
                                glowbulb = New SizeF(0.1, 0.4)
                            End If
                        End If

                        ' maybe create Dream 7 LED display controls
                        If isDream7LEDs OrElse isRenderedLEDs Then
                            ' add some self rendered Dream7 LED segments
                            Dim led As Dream7Display = New Dream7Display()
                            led.Name = "LEDDisplay" & id.ToString()
                            led.UnifiedLayerZOrder = scoreZOrder
                            If B2SData.UnifiedLayerDeck Then
                                led.UnifiedLayerOverlay = Sub(control As Control, args As PaintEventArgs) DrawUnifiedLayersAboveScore(control, DirectCast(control, Dream7Display).UnifiedLayerZOrder, args)
                            End If
                            led.Location = loc
                            led.Size = size
                            Select Case ledtype
                                Case "7", "8"
                                    led.Type = SegmentNumberType.SevenSegment
                                Case "9", "10"
                                    led.Type = SegmentNumberType.TenSegment
                                Case "14"
                                    led.Type = SegmentNumberType.FourteenSegment
                                    'Case "16"
                                    'led.Type = SegmentNumberType.SixteenSegment
                            End Select
                            led.ScaleMode = ScaleMode.Stretch
                            led.Digits = digits
                            led.Spacing = spacing * 5
                            led.Hidden = hidden
                            ' color settings
                            'led.GlassColor = reellitcolor
                            'led.LightColor = Color.FromArgb(Math.Min(reellitcolor.R + 35, 255), Math.Min(reellitcolor.G + 35, 255), Math.Min(reellitcolor.B + 25, 255))
                            'led.GlassColorCenter = Color.FromArgb(Math.Min(reellitcolor.R + 50, 255), Math.Min(reellitcolor.G + 50, 255), Math.Min(reellitcolor.B + 50, 255))
                            led.LightColor = reellitcolor
                            led.GlassColor = Color.FromArgb(Math.Min(reellitcolor.R + 50, 255), Math.Min(reellitcolor.G + 50, 255), Math.Min(reellitcolor.B + 50, 255))
                            led.GlassColorCenter = Color.FromArgb(Math.Min(reellitcolor.R + 70, 255), Math.Min(reellitcolor.G + 70, 255), Math.Min(reellitcolor.B + 70, 255))
                            led.OffColor = reeldarkcolor
                            'led.BackColor = Color.FromArgb(5, 5, 5)
                            led.BackColor = Color.FromArgb(15, 15, 15)
                            led.GlassAlpha = 140
                            led.GlassAlphaCenter = 255
                            led.Thickness = d7thickness * 1.2
                            led.Shear = d7shear
                            led.Glow = glow
                            If glowbulb <> Nothing Then
                                led.BulbSize = glowbulb
                            End If
                            ' 'TAXI' patch to shear the third LED display
                            If id = 3 AndAlso B2SData.TableName = "Taxi" Then
                                led.Angle = 4
                                led.Shear = led.Shear / 2
                            End If

                            'led.OffsetWidth = -1 * CInt(d7shear * 30)

                            'led.BulbSize = New SizeF(0.1, 0.4)


                            'led.GlassColor = Color.FromArgb(254, 50, 25)
                            'led.LightColor = Color.FromArgb(254, 90, 50)
                            'led.GlassColorCenter = Color.FromArgb(254, 50, 25)
                            'led.GlassAlpha = 140
                            'led.GlassAlphaCenter = 255
                            'led.Glow = 9


                            'led.GlassColor = Color.FromArgb(255, 210, 50)
                            'led.LightColor = Color.FromArgb(255, 0, 0)
                            'led.GlassColorCenter = Color.FromArgb(255, 230, 65)
                            'led.OffColor = Color.FromArgb(20, 20, 20)
                            'led.GlassAlpha = 120
                            'led.GlassAlphaCenter = 255
                            'led.Glow = 15
                            'led.BulbSize = New SizeF(0.1, 0.4)
                            'led.Thickness = 30



                            ' B2S Pro: rotation and perspective set in the Designer (Nothing = straight on).
                            Dim dream7Transform As ScoreTransform = If(B2SData.UnifiedLayerDeck, ScoreTransform.Read(innerNode), Nothing)
                            If dream7Transform IsNot Nothing Then
                                led.ApplyScoreTransform(dream7Transform.DisplayQuad(New RectangleF(loc.X + 1, loc.Y, size.Width, size.Height)))
                            End If

                            ' add control to parent
                            If isOnBackglass Then
                                'led.Type = B2SBaseBox.eType.OnBackglass
                                Me.Controls.Add(led)
                                ' add to general collection
                                B2SData.LEDDisplays.Add(led.Name, led)
                            Else
                                If Not B2SSettings.HideB2SDMD Then
                                    CheckDMDForm()
                                    formDMD.Controls.Add(led)
                                    ' add to general collection
                                    B2SData.LEDDisplays.Add(led.Name, led)
                                End If
                            End If
                            If Not B2SData.UnifiedLayerDeck Then led.BringToFront()
                            led.Visible = isDream7LEDs AndAlso Not hidden
                            ' add digit location info
                            For i = 0 To digits - 1
                                If isOnBackglass OrElse Not B2SSettings.HideB2SDMD Then
                                    Dim leddisplayid As Integer = If(dream7b2sstartdigit > 0, dream7b2sstartdigit, dream7index)
                                    B2SData.LEDDisplayDigits.Add(leddisplayid - 1, New B2SData.LEDDisplayDigitLocation(led, i, id))
                                    B2SData.ScoreMaxDigit = leddisplayid
                                End If
                                dream7index += 1
                                If dream7b2sstartdigit > 0 Then dream7b2sstartdigit += 1
                            Next
                            ' add LED area (the backglass skips painting under it). A rotated or
                            ' perspective display no longer covers its flat rectangle; its control
                            ' region covers only the display, so no area is excluded for it.
                            If dream7Transform Is Nothing Then
                                B2SData.LEDAreas.Add("LEDArea" & id.ToString(), New B2SData.LEDAreaInfo(New Rectangle(loc, size), Not isOnBackglass))
                            End If
                            ' add or update player info collection
                            If b2splayerno > 0 Then
                                B2SData.IsAPlayerAdded = True
                                If Not B2SData.Players.ContainsKey(b2splayerno) Then
                                    B2SData.Players.Add(b2splayerno)
                                End If
                                B2SData.Players(b2splayerno).Add(New B2SPlayer.ControlInfo(startdigit, digits, B2SPlayer.eControlType.Dream7LEDDisplay, led))
                            End If
                        End If

                        ' create reel or led boxes
                        Dim width As Integer = CInt((size.Width - (digits - 1) * spacing / 2) / digits)
                        ' Reel divider centres in display pixels, from the same digit
                        ' positions as the boxes below (x - loc.X).
                        Dim reel3DDividerCenters As Double() = Nothing
                        If reel3DEnabled AndAlso reel3DDividerWidth > 0 AndAlso digits > 1 Then
                            Dim digitLefts(digits - 1) As Double
                            For d As Integer = 1 To digits
                                Dim digitX As Integer = loc.X + ((d - 1) * (width + spacing / 2))
                                digitLefts(d - 1) = digitX - loc.X
                            Next
                            reel3DDividerCenters = ReelDivider.Centers(digitLefts, width)
                        End If
                        For i As Integer = 1 To digits
                            Dim x As Integer = loc.X + ((i - 1) * (width + spacing / 2))
                            If isRenderedLEDs OrElse isDream7LEDs Then
                                ' add some self rendered LEDs
                                Dim led As B2SLEDBox = New B2SLEDBox()
                                led.ID = If(b2sstartdigit > 0, b2sstartdigit, renderedandreelindex)
                                led.DisplayID = id
                                led.Name = "LEDBox" & led.ID.ToString()
                                led.UnifiedLayerZOrder = scoreZOrder
                                If B2SData.UnifiedLayerDeck Then
                                    led.UnifiedLayerOverlay = Sub(control As Control, args As PaintEventArgs) DrawUnifiedLayersAboveScore(control, DirectCast(control, B2SLEDBox).UnifiedLayerZOrder, args)
                                End If
                                led.StartDigit = startdigit
                                led.Digits = digits
                                led.Hidden = hidden
                                led.Location = New Point(x, loc.Y)
                                led.Size = New Size(width, size.Height)
                                ' B2S Pro: rotation and perspective set in the Designer (Nothing = straight on).
                                Dim ledTransform As ScoreTransform = If(B2SData.UnifiedLayerDeck, ScoreTransform.Read(innerNode), Nothing)
                                If ledTransform IsNot Nothing Then
                                    ' Same digit slices as the reels (see the reel branch below).
                                    Dim displayQuad As PointF() = ledTransform.DisplayQuad(New RectangleF(loc.X + 1, loc.Y, size.Width, size.Height))
                                    Dim u0 As Single = (1.0F + (i - 1) * (width + spacing / 2.0F)) / size.Width
                                    Dim u1 As Single = Math.Min(1.0F, u0 + width / CSng(size.Width))
                                    Dim v0 As Single = 1.0F / size.Height
                                    led.ApplyScoreTransform(ScoreTransform.SubQuad(displayQuad, u0, u1, v0, 1.0F))
                                End If
                                Select Case ledtype
                                    Case "7", "8"
                                        led.LEDType = B2SLED.eLEDType.LED8
                                    Case "9", "10"
                                        led.LEDType = B2SLED.eLEDType.LED10
                                    Case "14"
                                        led.LEDType = B2SLED.eLEDType.LED14
                                        'Case "16"
                                        '    led.LEDType = B2SLED.eLEDType.LED16
                                End Select
                                led.LitLEDSegmentColor = reellitcolor
                                led.DarkLEDSegmentColor = reeldarkcolor
                                led.BackColor = Color.FromArgb(5, 5, 5) ' Color.Transparent 
                                If isOnBackglass Then
                                    led.Type = B2SBaseBox.eType.OnBackglass
                                    Me.Controls.Add(led)
                                    ' add to general collection
                                    B2SData.LEDs.Add(led.Name, led)
                                Else
                                    If Not B2SSettings.HideB2SDMD Then
                                        CheckDMDForm()
                                        led.Type = B2SBaseBox.eType.OnDMD
                                        formDMD.Controls.Add(led)
                                        ' add to general collection
                                        B2SData.LEDs.Add(led.Name, led)
                                    End If
                                End If
                                B2SData.ScoreMaxDigit = led.ID
                                If Not B2SData.UnifiedLayerDeck Then led.BringToFront()
                                led.Visible = isRenderedLEDs AndAlso Not hidden
                                ' add LED area
                                'B2SData.LEDAreas.Add("LEDArea" & id.ToString(), New B2SData.LEDAreaInfo(New Rectangle(loc, size), Not isOnBackglass))
                                ' add or update player info collection
                                ' no need to do this here since it's done at the dream7 LEDs
                                ' write reel info into registry
                                Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S", True)
                                    regkey.SetValue("B2SScoreDigit" & led.ID.ToString(), If(isDream7LEDs, "2", "1") & "," & CInt(led.LEDType).ToString() & "," & led.StartDigit.ToString() & "," & led.Digits, RegistryValueKind.String)
                                    regkey.SetValue("B2SScoreDisplay" & id.ToString(), startdigit.ToString(), RegistryValueKind.String)
                                End Using
                            ElseIf isReels Then
                                ' look for matching reel sound
                                soundName = String.Empty
                                If innerNode.Attributes("Sound" & i.ToString()) IsNot Nothing Then
                                    soundName = innerNode.Attributes("Sound" & i.ToString()).InnerText
                                    If String.IsNullOrEmpty(soundName) Then
                                        soundName = "stille"
                                    End If
                                End If
                                ' add reel or LED pictures
                                Dim reel As B2SReelBox = New B2SReelBox()
                                reel.ID = If(b2sstartdigit > 0, b2sstartdigit, renderedandreelindex)
                                reel.DisplayID = id
                                reel.SetID = setid
                                reel.Name = "ReelBox" & reel.ID.ToString()
                                reel.UnifiedLayerZOrder = scoreZOrder
                                If B2SData.UnifiedLayerDeck Then
                                    reel.UnifiedLayerOverlay = Sub(control As Control, args As PaintEventArgs) DrawUnifiedLayersAboveScore(control, DirectCast(control, B2SReelBox).UnifiedLayerZOrder, args)
                                End If
                                reel.StartDigit = startdigit
                                reel.Digits = digits
                                reel.RomID = romid
                                reel.RomIDType = romidtype
                                reel.RomIDValue = romidvalue
                                reel.KeepDigitAspect = keepDigitAspect
                                reel.ReelDigitWidth = reelDigitWidth
                                reel.Reel3DEnabled = reel3DEnabled AndAlso Not digitsOnly
                                reel.DigitsOnly = digitsOnly
                                reel.DigitsColor = digitsColor
                                If digitsOnly Then
                                    reel.UnifiedLayerUnderlay = Sub(control As Control, args As PaintEventArgs) DrawUnifiedLayersBelowScore(control, DirectCast(control, B2SReelBox).UnifiedLayerZOrder, args)
                                End If
                                reel.Reel3DBrightness = reel3DBrightness
                                reel.Reel3DTemperature = reel3DTemperature
                                reel.Reel3DDepth = reel3DDepth
                                reel.Reel3DGlass = reel3DGlass
                                reel.Reel3DStyle = reel3DStyle
                                reel.Reel3DCurve = reel3DCurve
                                reel.Reel3DShadow = reel3DShadow
                                reel.Reel3DGlassStyle = reel3DGlassStyle
                                reel.BehindGlass = behindGlassSettings
                                If reel3DDividerCenters IsNot Nothing Then
                                    reel.Reel3DDividerWidth = reel3DDividerWidth
                                    reel.Reel3DDividerCenters = reel3DDividerCenters
                                End If
                                reel.Reel3DDisplayWidth = size.Width
                                reel.Reel3DDisplayOffsetX = x - loc.X
                                reel.ReelDesignSize = New Size(width, size.Height)
                                reel.Location = New Point(x, loc.Y)
                                reel.Size = New Size(width, size.Height)
                                ' B2S Pro: rotation and perspective set in the Designer (Nothing = straight on).
                                Dim scoreTransform As ScoreTransform = If(B2SData.UnifiedLayerDeck, ScoreTransform.Read(innerNode), Nothing)
                                If scoreTransform IsNot Nothing Then
                                    ' Same layout as the Designer: each digit is a slice of the
                                    ' score rectangle (drawn from x = 1, y = 1) mapped onto its quad.
                                    Dim displayQuad As PointF() = scoreTransform.DisplayQuad(New RectangleF(loc.X + 1, loc.Y, size.Width, size.Height))
                                    Dim u0 As Single = (1.0F + (i - 1) * (width + spacing / 2.0F)) / size.Width
                                    Dim u1 As Single = Math.Min(1.0F, u0 + width / CSng(size.Width))
                                    Dim v0 As Single = 1.0F / size.Height
                                    reel.ApplyScoreTransform(ScoreTransform.SubQuad(displayQuad, u0, u1, v0, 1.0F))
                                    ' The strip up to the next digit (its 3D window overlay is drawn by the backglass).
                                    If i < digits Then
                                        Dim nextU0 As Single = Math.Min(1.0F, (1.0F + i * (width + spacing / 2.0F)) / size.Width)
                                        If nextU0 > u1 Then reel.Reel3DGapDesignQuad = ScoreTransform.SubQuad(displayQuad, u1, nextU0, v0, 1.0F)
                                    End If
                                End If
                                reel.ReelType = reeltype.Substring(0, reeltype.Length - 2)
                                reel.ScoreType = b2sscoretype
                                reel.SoundName = soundName
                                If rollinginterval >= 10 Then reel.RollingInterval = rollinginterval

                                If isOnBackglass Then
                                    reel.Type = B2SBaseBox.eType.OnBackglass
                                    Me.Controls.Add(reel)
                                    ' add to general collection
                                    B2SData.Reels.Add(reel)
                                Else
                                    If Not B2SSettings.HideB2SDMD Then
                                        CheckDMDForm()
                                        reel.Type = B2SBaseBox.eType.OnDMD
                                        formDMD.Controls.Add(reel)
                                        ' add to general collection
                                        B2SData.Reels.Add(reel)
                                    End If
                                End If
                                B2SData.ScoreMaxDigit = reel.ID
                                If Not B2SData.UnifiedLayerDeck Then reel.BringToFront()
                                reel.Visible = Not hidden
                                ' add or update reel display
                                If Not B2SData.ReelDisplays.ContainsKey(id) Then
                                    Dim reeldisplay As B2SReelDisplay = New B2SReelDisplay
                                    reeldisplay.StartDigit = startdigit
                                    reeldisplay.Digits = digits
                                    reeldisplay.Reels.Add(reel.ID, reel)
                                    B2SData.ReelDisplays.Add(id, reeldisplay)
                                Else
                                    B2SData.ReelDisplays(id).Reels.Add(reel.ID, reel)
                                End If
                                ' add or update player info collection
                                If b2splayerno > 0 Then
                                    B2SData.IsAPlayerAdded = True
                                    If Not B2SData.Players.ContainsKey(b2splayerno) Then
                                        B2SData.Players.Add(b2splayerno)
                                    End If
                                    B2SData.Players(b2splayerno).Add(New B2SPlayer.ControlInfo(startdigit, digits, B2SPlayer.eControlType.ReelDisplay, B2SData.ReelDisplays(id)))
                                End If
                                ' write reel info into registry
                                Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S", True)
                                    regkey.SetValue("B2SScoreDigit" & reel.ID.ToString(), "3,0," & reel.StartDigit.ToString() & "," & reel.Digits, RegistryValueKind.String)
                                    regkey.SetValue("B2SScoreDisplay" & id.ToString(), startdigit.ToString(), RegistryValueKind.String)
                                End Using
                            End If

                            renderedandreelindex += 1
                            If b2sstartdigit > 0 Then b2sstartdigit += 1

                        Next

                        dream7index = renderedandreelindex

                    Next
                    ApplyUnifiedScoreControlOrder()
#If B2S = "EXE" Then
                    ' write player info into registry
                    For Each controls As KeyValuePair(Of Integer, B2SPlayer.ControlCollection) In B2SData.Players
                        Dim player As String = String.Empty
                        For Each controlinfo As B2SPlayer.ControlInfo In controls.Value
                            With controlinfo
                                Dim type As String = "0"
                                If .LEDBox IsNot Nothing Then
                                    type = CInt(.LEDBox.LEDType).ToString()
                                ElseIf .LEDDisplay IsNot Nothing Then
                                    type = If(.LEDDisplay.Type = SegmentNumberType.TenSegment, "2", If(.LEDDisplay.Type = SegmentNumberType.FourteenSegment, "3", "1"))
                                End If
                                player &= ";" & If(.Type = B2SPlayer.eControlType.ReelDisplay OrElse .Type = B2SPlayer.eControlType.ReelBox, "3", "1") & "," &
                                          type & "," &
                                          controlinfo.StartDigit & "," &
                                          controlinfo.Digits
                            End With
                        Next
                        If Not String.IsNullOrEmpty(player) Then player = player.Substring(1)
                        Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S", True)
                            regkey.SetValue("B2SScorePlayer" & controls.Key.ToString(), player, RegistryValueKind.String)
                        End Using
                    Next
#End If
                End If

                ' maybe get all reel images
                If topnode.SelectSingleNode("Reels") IsNot Nothing Then

                    If topnode.SelectNodes("Reels/Image") IsNot Nothing AndAlso topnode.SelectNodes("Reels/Image").Count > 0 Then

                        For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Reels/Image")
                            Dim name As String = innerNode.Attributes("Name").InnerText
                            Dim image As Image = Base64ToImage(innerNode.Attributes("Image").InnerText)
                            If Not B2SData.ReelImages.ContainsKey(name) Then
                                B2SData.ReelImages.Add(name, image)
                            End If
                        Next

                    ElseIf topnode.SelectNodes("Reels/Images") IsNot Nothing AndAlso topnode.SelectNodes("Reels/Images/Image") IsNot Nothing AndAlso topnode.SelectNodes("Reels/Images/Image").Count > 0 Then

                        For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Reels/Images/Image")
                            Dim name As String = innerNode.Attributes("Name").InnerText
                            Dim image As Image = Base64ToImage(innerNode.Attributes("Image").InnerText)
                            If Not B2SData.ReelImages.ContainsKey(name) Then
                                B2SData.ReelImages.Add(name, image)
                            End If
                            ' maybe get the intermediate reel images
                            If innerNode.Attributes("CountOfIntermediates") IsNot Nothing Then
                                Dim countOfIntermediates As Integer = CInt(innerNode.Attributes("CountOfIntermediates").InnerText)
                                For i As Integer = 1 To countOfIntermediates
                                    Dim intname As String = name & "_" & i.ToString()
                                    Dim intimage As Image = Base64ToImage(innerNode.Attributes("IntermediateImage" & i.ToString()).InnerText)
                                    If Not B2SData.ReelIntermediateImages.ContainsKey(intname) Then
                                        B2SData.ReelIntermediateImages.Add(intname, intimage)
                                    End If
                                Next
                            End If
                        Next

                        If topnode.SelectNodes("Reels/IlluminatedImages") IsNot Nothing Then
                            If topnode.SelectNodes("Reels/IlluminatedImages/IlluminatedImage") IsNot Nothing AndAlso topnode.SelectNodes("Reels/IlluminatedImages/IlluminatedImage").Count > 0 Then
                                For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Reels/IlluminatedImages/IlluminatedImage")
                                    Dim name As String = innerNode.Attributes("Name").InnerText
                                    Dim image As Image = Base64ToImage(innerNode.Attributes("Image").InnerText)
                                    If Not B2SData.ReelIlluImages.ContainsKey(name) Then
                                        B2SData.ReelIlluImages.Add(name, image)
                                    End If
                                    ' maybe get the intermediate reel images
                                    If innerNode.Attributes("CountOfIntermediates") IsNot Nothing Then
                                        Dim countOfIntermediates As Integer = CInt(innerNode.Attributes("CountOfIntermediates").InnerText)
                                        For i As Integer = 1 To countOfIntermediates
                                            Dim intname As String = name & "_" & i.ToString()
                                            Dim intimage As Image = Base64ToImage(innerNode.Attributes("IntermediateImage" & i.ToString()).InnerText)
                                            If Not B2SData.ReelIntermediateIlluImages.ContainsKey(intname) Then
                                                B2SData.ReelIntermediateIlluImages.Add(intname, intimage)
                                            End If
                                        Next
                                    End If
                                Next
                            ElseIf topnode.SelectNodes("Reels/IlluminatedImages/Set") IsNot Nothing AndAlso topnode.SelectNodes("Reels/IlluminatedImages/Set/IlluminatedImage") IsNot Nothing AndAlso topnode.SelectNodes("Reels/IlluminatedImages/Set/IlluminatedImage").Count > 0 Then
                                For Each setnode As Xml.XmlElement In topnode.SelectNodes("Reels/IlluminatedImages/Set")
                                    Dim setid As Integer = CInt(setnode.Attributes("ID").InnerText)
                                    For Each innerNode As Xml.XmlElement In setnode.SelectNodes("IlluminatedImage")
                                        Dim name As String = innerNode.Attributes("Name").InnerText & "_" & setid.ToString()
                                        Dim image As Image = Base64ToImage(innerNode.Attributes("Image").InnerText)
                                        If Not B2SData.ReelIlluImages.ContainsKey(name) Then
                                            B2SData.ReelIlluImages.Add(name, image)
                                        End If
                                        ' maybe get the intermediate reel images
                                        If innerNode.Attributes("CountOfIntermediates") IsNot Nothing Then
                                            Dim countOfIntermediates As Integer = CInt(innerNode.Attributes("CountOfIntermediates").InnerText)
                                            For i As Integer = 1 To countOfIntermediates
                                                Dim intname As String = name & "_" & i.ToString()
                                                Dim intimage As Image = Base64ToImage(innerNode.Attributes("IntermediateImage" & i.ToString()).InnerText)
                                                If Not B2SData.ReelIntermediateIlluImages.ContainsKey(intname) Then
                                                    B2SData.ReelIntermediateIlluImages.Add(intname, intimage)
                                                End If
                                            Next
                                        End If
                                    Next
                                Next
                            End If
                        End If

                    End If

                End If

                ' maybe get all sounds
                If topnode.SelectSingleNode("Sounds") IsNot Nothing Then

                    If topnode.SelectNodes("Sounds/Sound") IsNot Nothing AndAlso topnode.SelectNodes("Sounds/Sound").Count > 0 Then
                        For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Sounds/Sound")
                            Dim name As String = innerNode.Attributes("Name").InnerText
                            Dim stream As IO.MemoryStream = Base64ToWav(innerNode.Attributes("Stream").InnerText)
                            If Not B2SData.Sounds.ContainsKey(name) Then
                                B2SData.Sounds.Add(name, stream.ToArray)
                            End If
                        Next
                    End If
                    For Each reel As KeyValuePair(Of String, B2SReelBox) In B2SData.Reels
                        If B2SData.Sounds.ContainsKey(reel.Value.SoundName) Then
                            reel.Value.Sound = B2SData.Sounds(reel.Value.SoundName)
                        End If
                    Next

                End If

                ' get background and maybe DMD image(s)
                If topnode.SelectSingleNode("Images") IsNot Nothing Then

                    ApplyB2SProTransparentCanvasBacking(DirectCast(topnode.SelectSingleNode("Images"), Xml.XmlElement))

                    ' backglass image
                    Dim offimagenode As Xml.XmlElement = topnode.SelectSingleNode("Images/BackglassOffImage")
                    If offimagenode IsNot Nothing Then
                        B2SData.OnAndOffImage = True
                        ' get on and off image
                        Dim offimage As Image = Base64ToImage(offimagenode.Attributes("Value").InnerText)
                        DarkImage4Authentic = offimage
                        If B2SData.DualBackglass Then
                            DarkImage4Fantasy = offimage
                        End If
                        Dim onimagenode As Xml.XmlElement = topnode.SelectSingleNode("Images/BackglassOnImage")
                        If onimagenode IsNot Nothing Then
                            Dim onimage As Image = Base64ToImage(onimagenode.Attributes("Value").InnerText)
                            TopLightImage4Authentic = onimage
                            If B2SData.DualBackglass Then
                                TopLightImage4Fantasy = onimage
                            End If
                            If onimagenode.Attributes("RomID") IsNot Nothing Then
                                TopRomID4Authentic = CInt(onimagenode.Attributes("RomID").InnerText)
                                TopRomIDType4Authentic = CInt(onimagenode.Attributes("RomIDType").InnerText)
                                TopRomInverted4Authentic = False
                                Select Case TopRomIDType4Authentic
                                    Case B2SBaseBox.eRomIDType.Lamp
                                        B2SData.UsedRomLampIDs4Authentic.Add(TopRomID4Authentic, Nothing)
                                    Case B2SBaseBox.eRomIDType.Solenoid
                                        B2SData.UsedRomSolenoidIDs4Authentic.Add(TopRomID4Authentic, Nothing)
                                    Case B2SBaseBox.eRomIDType.GIString
                                        B2SData.UsedRomGIStringIDs4Authentic.Add(TopRomID4Authentic, Nothing)
                                End Select
                                If B2SData.DualBackglass Then
                                    TopRomID4Fantasy = CInt(onimagenode.Attributes("RomID").InnerText)
                                    TopRomIDType4Fantasy = CInt(onimagenode.Attributes("RomIDType").InnerText)
                                    TopRomInverted4Fantasy = False
                                    Select Case TopRomIDType4Authentic
                                        Case B2SBaseBox.eRomIDType.Lamp
                                            B2SData.UsedRomLampIDs4Fantasy.Add(TopRomID4Fantasy, Nothing)
                                        Case B2SBaseBox.eRomIDType.Solenoid
                                            B2SData.UsedRomSolenoidIDs4Fantasy.Add(TopRomID4Fantasy, Nothing)
                                        Case B2SBaseBox.eRomIDType.GIString
                                            B2SData.UsedRomGIStringIDs4Fantasy.Add(TopRomID4Fantasy, Nothing)
                                    End Select
                                End If
                            End If
                        End If
                    Else
                        Dim imagenode As Xml.XmlElement = topnode.SelectSingleNode("Images/BackglassImage")
                        If imagenode IsNot Nothing Then
                            Dim image As Image = Base64ToImage(imagenode.Attributes("Value").InnerText)
                            DarkImage4Authentic = image
                            If B2SData.DualBackglass Then
                                DarkImage4Fantasy = image
                            End If
                        End If
                    End If
                    ' starting image is the dark image
                    Me.BackgroundImage = DarkImage

                    ' DMD image
                    Dim dmdimagenode As Xml.XmlElement = topnode.SelectSingleNode("Images/DMDImage")
                    If dmdimagenode IsNot Nothing Then
                        Dim image As Image = Base64ToImage(dmdimagenode.Attributes("Value").InnerText)
                        If image IsNot Nothing Then
                            If Not B2SSettings.HideB2SDMD Then
                                CheckDMDForm()
                                formDMD.BackgroundImage = image
                            End If
                        End If
                    End If

                End If

                ' get all animation info
                Dim animationpulseswitch As Boolean = False
                If topnode.SelectSingleNode("Animations") IsNot Nothing AndAlso topnode.SelectNodes("Animations/Animation") IsNot Nothing Then
                    For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Animations/Animation")
                        Dim name As String = innerNode.Attributes("Name").InnerText
                        Dim dualmode As B2SData.eDualMode = B2SData.eDualMode.Both
                        If innerNode.Attributes("DualMode") IsNot Nothing Then
                            dualmode = CInt(innerNode.Attributes("DualMode").InnerText)
                        End If
                        Dim interval As Integer = CInt(innerNode.Attributes("Interval").InnerText)
                        Dim loops As Integer = CInt(innerNode.Attributes("Loops").InnerText)
                        Dim idJoins As String = innerNode.Attributes("IDJoin").InnerText
                        Dim startAnimationAtBackglassStartup As Boolean = (innerNode.Attributes("StartAnimationAtBackglassStartup").InnerText = "1")
                        Dim lightsStateAtAnimationStart As B2SAnimation.eLightsStateAtAnimationStart = B2SAnimation.eLightsStateAtAnimationStart.NoChange
                        Dim lightsStateAtAnimationEnd As B2SAnimation.eLightsStateAtAnimationEnd = B2SAnimation.eLightsStateAtAnimationEnd.InvolvedLightsOff
                        Dim animationstopbehaviour As B2SAnimation.eAnimationStopBehaviour = B2S.B2SAnimation.eAnimationStopBehaviour.StopImmediatelly
                        Dim lockInvolvedLamps As Boolean = False
                        Dim hidescoredisplays As Boolean = False
                        Dim bringtofront As Boolean = False
                        Dim randomstart As Boolean = False
                        Dim randomquality As Integer = 1
                        If innerNode.Attributes("LightsStateAtAnimationStart") IsNot Nothing Then
                            lightsStateAtAnimationStart = CInt(innerNode.Attributes("LightsStateAtAnimationStart").InnerText)
                        ElseIf innerNode.Attributes("AllLightsOffAtAnimationStart") IsNot Nothing Then
                            lightsStateAtAnimationStart = If((innerNode.Attributes("AllLightsOffAtAnimationStart").InnerText = "1"), B2SAnimation.eLightsStateAtAnimationStart.LightsOff, B2SAnimation.eLightsStateAtAnimationStart.NoChange)
                        End If
                        If innerNode.Attributes("LightsStateAtAnimationEnd") IsNot Nothing Then
                            lightsStateAtAnimationEnd = CInt(innerNode.Attributes("LightsStateAtAnimationEnd").InnerText)
                        ElseIf innerNode.Attributes("ResetLightsAtAnimationEnd") IsNot Nothing Then
                            lightsStateAtAnimationEnd = If((innerNode.Attributes("ResetLightsAtAnimationEnd").InnerText = "1"), B2SAnimation.eLightsStateAtAnimationEnd.LightsReseted, B2SAnimation.eLightsStateAtAnimationEnd.Undefined)
                        End If
                        If innerNode.Attributes("AnimationStopBehaviour") IsNot Nothing Then
                            animationstopbehaviour = CInt(innerNode.Attributes("AnimationStopBehaviour").InnerText)
                        ElseIf innerNode.Attributes("RunAnimationTilEnd") IsNot Nothing Then
                            animationstopbehaviour = If((innerNode.Attributes("RunAnimationTilEnd").InnerText = "1"), B2SAnimation.eAnimationStopBehaviour.RunAnimationTillEnd, B2SAnimation.eAnimationStopBehaviour.StopImmediatelly)
                        End If
                        lockInvolvedLamps = (innerNode.Attributes("LockInvolvedLamps").InnerText = "1")
                        If innerNode.Attributes("HideScoreDisplays") IsNot Nothing Then
                            hidescoredisplays = (innerNode.Attributes("HideScoreDisplays").InnerText = "1")
                        End If
                        If innerNode.Attributes("BringToFront") IsNot Nothing Then
                            bringtofront = (innerNode.Attributes("BringToFront").InnerText = "1")
                        End If
                        If innerNode.Attributes("RandomStart") IsNot Nothing Then
                            randomstart = (innerNode.Attributes("RandomStart").InnerText = "1")
                        End If
                        If randomstart AndAlso innerNode.Attributes("RandomQuality") IsNot Nothing Then
                            randomquality = CInt(innerNode.Attributes("RandomQuality").InnerText)
                        End If
                        If lightsStateAtAnimationStart = B2SAnimation.eLightsStateAtAnimationStart.Undefined Then lightsStateAtAnimationStart = B2SAnimation.eLightsStateAtAnimationStart.NoChange
                        If lightsStateAtAnimationEnd = B2SAnimation.eLightsStateAtAnimationEnd.Undefined Then lightsStateAtAnimationEnd = B2SAnimation.eLightsStateAtAnimationEnd.InvolvedLightsOff
                        If animationstopbehaviour = B2SAnimation.eAnimationStopBehaviour.Undefined Then animationstopbehaviour = B2SAnimation.eAnimationStopBehaviour.StopImmediatelly
                        Dim entries As B2SAnimation.PictureBoxAnimationEntry() = Nothing
                        For Each stepnode As Xml.XmlElement In innerNode.SelectNodes("AnimationStep")
                            Dim [step] As Integer = CInt(stepnode.Attributes("Step").InnerText)
                            Dim [on] As String = stepnode.Attributes("On").InnerText
                            Dim waitLoopsAfterOn As Integer = CInt(stepnode.Attributes("WaitLoopsAfterOn").InnerText)
                            Dim off As String = stepnode.Attributes("Off").InnerText
                            Dim waitLoopsAfterOff As Integer = CInt(stepnode.Attributes("WaitLoopsAfterOff").InnerText)
                            Dim pulseswitch As Integer = 0
                            If stepnode.Attributes("PulseSwitch") IsNot Nothing Then
                                pulseswitch = CInt(stepnode.Attributes("PulseSwitch").InnerText)
                                If pulseswitch > 0 Then animationpulseswitch = True
                            End If
                            Dim entry As B2SAnimation.PictureBoxAnimationEntry = New B2SAnimation.PictureBoxAnimationEntry([on], waitLoopsAfterOn, off, waitLoopsAfterOff, , , , , pulseswitch)
                            If entries Is Nothing Then
                                ReDim entries(0)
                                entries(0) = entry
                            Else
                                ReDim Preserve entries(entries.Length)
                                entries(entries.Length - 1) = entry
                            End If
                        Next
                        ' maybe add animation
                        If interval > 0 AndAlso entries IsNot Nothing AndAlso entries.Length > 0 Then
                            B2SAnimation.AddAnimation(name, Me, formDMD, dualmode, interval, loops, startAnimationAtBackglassStartup, lightsStateAtAnimationStart, lightsStateAtAnimationEnd,
                                                      animationstopbehaviour, lockInvolvedLamps, hidescoredisplays, bringtofront, randomstart, randomquality,
                                                      entries)
                            ' maybe set slowdown
                            If B2SSettings.AnimationSlowDowns.ContainsKey(name) Then
                                B2SAnimation.AnimationSlowDown(name) = B2SSettings.AnimationSlowDowns(name)
                            End If
                            ' add join to ID
                            If Not String.IsNullOrEmpty(idJoins) Then
                                For Each idJoin As String In idJoins.Split(",")
                                    If Not String.IsNullOrEmpty(idJoin) Then
                                        Dim id0 As Integer = 0
                                        Dim id1 As Integer = 0
                                        Dim id2 As Integer = 0
                                        Dim id3 As Integer = 0
                                        If idJoin.Length >= 1 AndAlso IsNumeric(idJoin) Then id0 = CInt(idJoin)
                                        If idJoin.Length >= 2 AndAlso IsNumeric(idJoin.Substring(1)) Then id1 = CInt(idJoin.Substring(1))
                                        If idJoin.Length >= 3 AndAlso IsNumeric(idJoin.Substring(2)) Then id2 = CInt(idJoin.Substring(2))
                                        If idJoin.Length >= 4 AndAlso IsNumeric(idJoin.Substring(3)) Then id3 = CInt(idJoin.Substring(3))
                                        Select Case idJoin.Substring(0, 1).ToUpper
                                            Case "L"
                                                Dim animations As B2SData.AnimationCollection = If(randomstart, B2SData.UsedRandomAnimationLampIDs, B2SData.UsedAnimationLampIDs)
                                                If id1 > 0 Then For i As Integer = 1 To randomquality : animations.Add(id1, New B2SData.AnimationInfo(name, False)) : Next
                                            Case "W"
                                                Dim animations As B2SData.AnimationCollection = If(randomstart, B2SData.UsedRandomAnimationSwitchIDs, B2SData.UsedAnimationSwitchIDs)
                                                If id1 > 0 Then For i As Integer = 1 To randomquality : animations.Add(id1, New B2SData.AnimationInfo(name, False)) : Next
                                            Case "S"
                                                Dim animations As B2SData.AnimationCollection = If(randomstart, B2SData.UsedRandomAnimationSolenoidIDs, B2SData.UsedAnimationSolenoidIDs)
                                                If id1 > 0 Then For i As Integer = 1 To randomquality : animations.Add(id1, New B2SData.AnimationInfo(name, False)) : Next
                                            Case "G"
                                                Dim animations As B2SData.AnimationCollection = If(randomstart, B2SData.UsedRandomAnimationGIStringIDs, B2SData.UsedAnimationGIStringIDs)
                                                If idJoin.Substring(1, 1).ToUpper = "I" Then
                                                    If id2 > 0 Then animations.Add(id2, New B2SData.AnimationInfo(name, False))
                                                Else
                                                    If id1 > 0 Then animations.Add(id1, New B2SData.AnimationInfo(name, False))
                                                End If
                                            Case "I"
                                                If idJoin.Length >= 2 Then
                                                    Select Case idJoin.Substring(0, 2).ToUpper
                                                        Case "IL"
                                                            Dim animations As B2SData.AnimationCollection = If(randomstart, B2SData.UsedRandomAnimationLampIDs, B2SData.UsedAnimationLampIDs)
                                                            If id2 > 0 Then animations.Add(id2, New B2SData.AnimationInfo(name, True))
                                                        Case "IW"
                                                            Dim animations As B2SData.AnimationCollection = If(randomstart, B2SData.UsedRandomAnimationSwitchIDs, B2SData.UsedAnimationSwitchIDs)
                                                            If id2 > 0 Then animations.Add(id2, New B2SData.AnimationInfo(name, True))
                                                        Case "IS"
                                                            Dim animations As B2SData.AnimationCollection = If(randomstart, B2SData.UsedRandomAnimationSolenoidIDs, B2SData.UsedAnimationSolenoidIDs)
                                                            If id2 > 0 Then animations.Add(id2, New B2SData.AnimationInfo(name, True))
                                                        Case "IG"
                                                            Dim animations As B2SData.AnimationCollection = If(randomstart, B2SData.UsedRandomAnimationGIStringIDs, B2SData.UsedAnimationGIStringIDs)
                                                            If idJoin.Substring(2, 1).ToUpper = "I" Then
                                                                If id3 > 0 Then animations.Add(id3, New B2SData.AnimationInfo(name, True))
                                                            Else
                                                                If id2 > 0 Then animations.Add(id2, New B2SData.AnimationInfo(name, True))
                                                            End If
                                                        Case Else
                                                            Dim animations As B2SData.AnimationCollection = If(randomstart, B2SData.UsedRandomAnimationLampIDs, B2SData.UsedAnimationLampIDs)
                                                            If id1 > 0 Then animations.Add(id1, New B2SData.AnimationInfo(name, True))
                                                    End Select
                                                End If
                                            Case Else
                                                Dim animations As B2SData.AnimationCollection = If(randomstart, B2SData.UsedRandomAnimationLampIDs, B2SData.UsedAnimationLampIDs)
                                                If id0 > 0 Then animations.Add(id0, New B2SData.AnimationInfo(name, False))
                                        End Select
                                    End If
                                Next
                            End If
                        End If
                    Next
                End If

#If B2S = "EXE" Then
                Using regkey As RegistryKey = Registry.CurrentUser.OpenSubKey("Software\B2S", True)
                    regkey.SetValue("B2SSetSwitch", If(animationpulseswitch, 1, 0), RegistryValueKind.DWord)
                End Using
#End If
            End If

            RegisterMotionControlRoutes()
            RegisterSwitchTriggerRoutes()
            ' set info flags to dirty to load them
#If B2S = "DLL" Then
            B2SData.IsInfoDirty = True
#End If


        End If

    End Sub

    Private Function FindBackglassFile(ByVal fileExtension As String) As String
        Dim filename As String = B2SData.TableFileName & fileExtension
        Dim shortFilename As String = B2SData.ShortFileName(filename) & fileExtension
        Dim hyperpinFilename As String = filename
        Dim shorthyperpinFilename As String = filename

        B2SSettings.MatchingFileNames = Array.Empty(Of String)()

        ' Preserve the established table, game-name, HyperPin, and fuzzy-match
        ' sequence for each extension. The caller runs the complete sequence for
        ' .B2SPro first and only tries legacy .directb2s when no Pro file exists.
        If Not String.IsNullOrEmpty(B2SSettings.GameName) And Not IO.File.Exists(filename) AndAlso Not IO.File.Exists(shortFilename) Then
            If IO.File.Exists(B2SSettings.GameName & fileExtension) Then
                filename = B2SSettings.GameName & fileExtension
            End If
        End If

        If Not B2SSettings.DisableFuzzyMatching Then
            B2SScreen.debugLog.WriteLogEntry("FuzzyMatching " & fileExtension)
            If Not IO.File.Exists(filename) AndAlso Not IO.File.Exists(shortFilename) Then
                If B2SSettings.LocateHyperpinXMLFile() Then
                    hyperpinFilename = B2SSettings.HyperpinName & fileExtension
                    shorthyperpinFilename = B2SData.ShortFileName(hyperpinFilename) & fileExtension
                End If
                If Not IO.File.Exists(hyperpinFilename) AndAlso Not IO.File.Exists(shorthyperpinFilename) Then
                    If filename.Length >= 10 Then
                        B2SScreen.debugLog.WriteLogEntry("FuzzyMatching Search for FileName:" & Directory.GetCurrentDirectory() & "\" & Path.GetFileNameWithoutExtension(shortFilename) & "*" & fileExtension)
                        B2SSettings.MatchingFileNames = IO.Directory.GetFiles(Directory.GetCurrentDirectory(), Path.GetFileNameWithoutExtension(shortFilename) & "*" & fileExtension) _
                            .Select(Function(f) IO.Path.GetFileName(f)).ToArray()
                        Dim candidateFilenames As New List(Of String)(B2SSettings.MatchingFileNames)
                        Dim bestMatch As String = B2SData.FuzzyFileName.FindBestMatch(filename, candidateFilenames)

                        If Not String.IsNullOrEmpty(bestMatch) Then
                            shortFilename = bestMatch
                            B2SScreen.debugLog.WriteLogEntry("FuzzyMatching Selected FileName:" & shortFilename)
                        End If
                    End If
                End If
                B2SScreen.debugLog.WriteLogEntry("FuzzyMatching END")
            Else
                B2SScreen.debugLog.WriteLogEntry("FuzzyMatching END - Found matching filename")
            End If
        End If

        If IO.File.Exists(filename) Then Return filename
        If Not B2SSettings.DisableFuzzyMatching Then
            If IO.File.Exists(shortFilename) Then Return shortFilename
            If IO.File.Exists(hyperpinFilename) Then Return hyperpinFilename
            If IO.File.Exists(shorthyperpinFilename) Then Return shorthyperpinFilename
        End If
        Return String.Empty
    End Function

    Private Function NativeRotationDestinationPoints(ByVal picbox As B2SPictureBox,
                                                     ByVal rect As RectangleF) As PointF()
        If picbox.Width <= 0 OrElse picbox.Height <= 0 Then
            Return RotationDestinationPoints(rect, picbox.VisualRotationAngle,
                                             picbox.RotationPivotX, picbox.RotationPivotY)
        End If
        ' The designer rotates the authored image before the backglass is resized.
        ' Applying the unequal screen scales first changes both its arc and shape.
        Dim angle As Double = picbox.VisualRotationAngle * Math.PI / 180.0R
        Dim cosine As Double = Math.Cos(angle), sine As Double = Math.Sin(angle)
        Dim scaleX As Double = rect.Width / picbox.Width, scaleY As Double = rect.Height / picbox.Height
        Dim hingeX As Double = rect.Left + rect.Width * picbox.RotationPivotX
        Dim hingeY As Double = rect.Top + rect.Height * picbox.RotationPivotY
        If picbox.PivotAttachParent IsNot Nothing Then
            ' Attached to (joint): the joint point rides on the parent's swing.
            Dim shift As PointF = picbox.AttachedHingeShift()
            hingeX += shift.X : hingeY += shift.Y
        End If
        Dim left As Double = -picbox.Width * picbox.RotationPivotX
        Dim right As Double = picbox.Width * (1.0R - picbox.RotationPivotX)
        Dim top As Double = -picbox.Height * picbox.RotationPivotY
        Dim bottom As Double = picbox.Height * (1.0R - picbox.RotationPivotY)
        Return New PointF() {
            New PointF(CSng(hingeX + (left * cosine - top * sine) * scaleX),
                       CSng(hingeY + (left * sine + top * cosine) * scaleY)),
            New PointF(CSng(hingeX + (right * cosine - top * sine) * scaleX),
                       CSng(hingeY + (right * sine + top * cosine) * scaleY)),
            New PointF(CSng(hingeX + (left * cosine - bottom * sine) * scaleX),
                       CSng(hingeY + (left * sine + bottom * cosine) * scaleY))
        }
    End Function

    Private Sub InitB2SScreen()

        ' initialize screen settings
        If formDMD IsNot Nothing Then
            If B2SData.DMDType = B2SData.eDMDType.B2SAlwaysOnSecondMonitor Then
                B2SScreen.Start(Me, formDMD, B2SData.DMDDefaultLocation, B2SScreen.eDMDViewMode.ShowDMDOnlyAtDefaultLocation, B2SData.GrillHeight, B2SData.SmallGrillHeight)
            ElseIf B2SData.DMDType = B2SData.eDMDType.B2SAlwaysOnThirdMonitor Then
                B2SScreen.Start(Me, formDMD, B2SData.DMDDefaultLocation, B2SScreen.eDMDViewMode.DoNotShowDMDAtDefaultLocation, B2SData.GrillHeight, B2SData.SmallGrillHeight)
            ElseIf B2SData.DMDType = B2SData.eDMDType.B2SOnSecondOrThirdMonitor Then
                B2SScreen.Start(Me, formDMD, B2SData.DMDDefaultLocation, B2SScreen.eDMDViewMode.ShowDMD, B2SData.GrillHeight, B2SData.SmallGrillHeight)
            Else
                B2SScreen.Start(Me, B2SData.GrillHeight, B2SData.SmallGrillHeight)
            End If
        Else
            B2SScreen.Start(Me, B2SData.GrillHeight, B2SData.SmallGrillHeight)
        End If

    End Sub

    ' Full-canvas backglass images: B2S Pro files use the high-quality canvas filter;
    ' legacy files keep the original 3.0.11 Resized sampling.
    Private Function ResizeBackglassImage(ByVal image As Image) As Image
        If B2SData.UnifiedLayerDeck Then Return image.ResizedCanvas(B2SScreen.BackglassSize)
        Return image.Resized(B2SScreen.BackglassSize)
    End Function

    Private Sub ResizeSomeImages()

        ' resize images
        Dim xResizeFactor As Single = 1
        Dim yResizeFactor As Single = 1
        If DarkImage4Authentic IsNot Nothing Then
            Dim width As Integer = DarkImage4Authentic.Width
            Dim height As Integer = DarkImage4Authentic.Height
            Dim image As Image = ResizeBackglassImage(DarkImage4Authentic)
            DarkImage4Authentic.Dispose()
            DarkImage4Authentic = Nothing
            DarkImage4Authentic = image
            xResizeFactor = width / DarkImage4Authentic.Width
            yResizeFactor = height / DarkImage4Authentic.Height
        End If
        If DarkImage4Fantasy IsNot Nothing Then
            DarkImage4Fantasy = DarkImage4Authentic
        End If
        If TopLightImage4Authentic IsNot Nothing Then
            Dim image As Image = ResizeBackglassImage(TopLightImage4Authentic)
            TopLightImage4Authentic.Dispose()
            TopLightImage4Authentic = Nothing
            TopLightImage4Authentic = image
        End If
        If TopLightImage4Fantasy IsNot Nothing Then
            Dim image As Image = ResizeBackglassImage(TopLightImage4Fantasy)
            TopLightImage4Fantasy.Dispose()
            TopLightImage4Fantasy = Nothing
            TopLightImage4Fantasy = image
        End If
        If SecondLightImage4Authentic IsNot Nothing Then
            Dim image As Image = ResizeBackglassImage(SecondLightImage4Authentic)
            SecondLightImage4Authentic.Dispose()
            SecondLightImage4Authentic = Nothing
            SecondLightImage4Authentic = image
        End If
        If SecondLightImage4Fantasy IsNot Nothing Then
            Dim image As Image = ResizeBackglassImage(SecondLightImage4Fantasy)
            SecondLightImage4Fantasy.Dispose()
            SecondLightImage4Fantasy = Nothing
            SecondLightImage4Fantasy = image
        End If
        If TopAndSecondLightImage4Authentic IsNot Nothing Then
            Dim image As Image = ResizeBackglassImage(TopAndSecondLightImage4Authentic)
            TopAndSecondLightImage4Authentic.Dispose()
            TopAndSecondLightImage4Authentic = Nothing
            TopAndSecondLightImage4Authentic = image
        End If
        If TopAndSecondLightImage4Fantasy IsNot Nothing Then
            Dim image As Image = ResizeBackglassImage(TopAndSecondLightImage4Fantasy)
            TopAndSecondLightImage4Fantasy.Dispose()
            TopAndSecondLightImage4Fantasy = Nothing
            TopAndSecondLightImage4Fantasy = image
        End If
        Me.BackgroundImage = DarkImage

        ' now resize the detail images
        If xResizeFactor <> 1 OrElse yResizeFactor <> 1 Then
            For Each illu As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
                If illu.Value.PictureBoxType = B2SPictureBox.ePictureBoxType.StandardImage AndAlso
                   Not illu.Value.NativeRotation AndAlso Not illu.Value.PreservePhysicsArtworkAspect AndAlso Not illu.Value.HasFullResolutionSnippet Then
                    If illu.Value.BackgroundImage IsNot Nothing Then
                        Dim newsize As SizeF = New SizeF(illu.Value.BackgroundImage.Size.Width / xResizeFactor, illu.Value.BackgroundImage.Size.Height / yResizeFactor)
                        'Dim image As Image = illu.Value.BackgroundImage.ResizedF(newsize, True)
                        'Dim offimage As Image = illu.Value.OffImage.ResizedF(newsize, True)
                        Dim image As Image = illu.Value.BackgroundImage.Resized(Size.Round(newsize), True)
                        Dim offimage As Image = illu.Value.OffImage.Resized(Size.Round(newsize), True)
                        illu.Value.BackgroundImage = image
                        illu.Value.OffImage = offimage
                    End If
                End If
            Next
        End If

        ' B2S Pro files: store illumination images premultiplied. GDI+ draws
        ' premultiplied images faster; the composed pixels are identical.
        If B2SData.UnifiedLayerDeck Then
            For Each illu As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
                If illu.Value.BackgroundImage IsNot Nothing Then illu.Value.BackgroundImage = ToPremultipliedImage(illu.Value.BackgroundImage)
                If illu.Value.OffImage IsNot Nothing Then illu.Value.OffImage = ToPremultipliedImage(illu.Value.OffImage)
            Next
        End If

        ' and now rotate and resize the rotation images
        For Each rotatingImageColl As KeyValuePair(Of Integer, Generic.Dictionary(Of Integer, Image)) In B2SData.RotatingImages
            For I As Integer = 0 To 359
                If rotatingImageColl.Value.ContainsKey(I) Then
                    If xResizeFactor <> 1 OrElse yResizeFactor <> 1 Then
                        Dim image As Image = rotatingImageColl.Value(I)
                        image = image.Resized(New Size(image.Width / xResizeFactor, image.Height / yResizeFactor), True)
                        rotatingImageColl.Value.Remove(I)
                        rotatingImageColl.Value.Add(I, image)
                    End If
                End If
            Next
            ' maybe draw the starting rotate image
            If B2SData.UseRotatingImage OrElse B2SData.UseMechRotatingImage Then
                B2SData.RotatingPictureBox(rotatingImageColl.Key).BackgroundImage = rotatingImageColl.Value(0)
                B2SData.RotatingPictureBox(rotatingImageColl.Key).Visible = True
            End If
        Next

        For Each illumination As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
            If illumination.Value.NativeRotation AndAlso illumination.Value.AutoStartRotation Then
                illumination.Value.Visible = True
            End If
            If illumination.Value.MotionPathPoints.Count >= 2 AndAlso illumination.Value.MotionPathSolenoidID = 0 AndAlso illumination.Value.MotionPathLampID = 0 AndAlso illumination.Value.MotionPathB2SID = 0 AndAlso illumination.Value.MotionPathSwitchID = 0 Then illumination.Value.StartMotionPath()
        Next
        ' Path Animation snippets go to their start stop and wait for triggers.
        For Each picture As B2SPictureBox In B2SData.PathAnimPictures
            picture.StartPathAnimation()
        Next
        For Each illumination As KeyValuePair(Of String, B2SPictureBox) In B2SData.DMDIlluminations
            If illumination.Value.NativeRotation AndAlso illumination.Value.AutoStartRotation Then
                illumination.Value.Visible = True
            End If
            If illumination.Value.MotionPathPoints.Count >= 2 AndAlso illumination.Value.MotionPathSolenoidID = 0 AndAlso illumination.Value.MotionPathLampID = 0 AndAlso illumination.Value.MotionPathB2SID = 0 AndAlso illumination.Value.MotionPathSwitchID = 0 Then illumination.Value.StartMotionPath()
        Next

    End Sub

    Private Function ParseMotionPathPoints(ByVal value As String) As List(Of PointF)
        Dim points As New List(Of PointF)()
        If String.IsNullOrWhiteSpace(value) Then Return points
        For Each pair As String In value.Split(";"c)
            Dim parts() As String = pair.Split(","c)
            If parts.Length <> 2 Then Continue For
            Dim x As Single
            Dim y As Single
            If Single.TryParse(parts(0), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, x) AndAlso
               Single.TryParse(parts(1), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, y) Then
                points.Add(New PointF(x, y))
            End If
        Next
        Return points
    End Function

    Private Function ParsePhysicsBoundaries(ByVal value As String) As List(Of List(Of PointF))
        Dim paths As New List(Of List(Of PointF))()
        If String.IsNullOrWhiteSpace(value) Then Return paths
        For Each encoded As String In value.Split("|"c)
            Dim path As List(Of PointF) = ParseMotionPathPoints(encoded)
            If path.Count >= 2 Then paths.Add(path)
        Next
        Return paths
    End Function

    Private Function ParsePhysicsBoundarySegmentBounces(ByVal value As String) As List(Of List(Of Single))
        Dim paths As New List(Of List(Of Single))()
        If String.IsNullOrWhiteSpace(value) Then Return paths
        For Each encodedPath As String In value.Split("|"c)
            Dim segments As New List(Of Single)()
            For Each encodedSegment As String In encodedPath.Split(","c)
                Dim parsed As Single
                If Single.TryParse(encodedSegment, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, parsed) Then
                    segments.Add(Math.Max(-1.0F, Math.Min(3.0F, parsed)))
                Else
                    segments.Add(-1.0F)
                End If
            Next
            paths.Add(segments)
        Next
        Return paths
    End Function

    Private Shared Function ParsePhysicsObstacleBounces(ByVal value As String) As List(Of Single)
        Dim result As New List(Of Single)()
        If String.IsNullOrWhiteSpace(value) Then Return result
        For Each encoded As String In value.Split(","c)
            Dim parsed As Single
            If Not Single.TryParse(encoded, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, parsed) OrElse
                Single.IsNaN(parsed) OrElse Single.IsInfinity(parsed) OrElse parsed < 0.0F Then
                result.Add(-1.0F)
            Else
                result.Add(Math.Min(3.0F, parsed))
            End If
        Next
        Return result
    End Function

    Private Function ParsePhysicsObstacles(ByVal value As String) As List(Of RectangleF)
        Dim result As New List(Of RectangleF)()
        If String.IsNullOrWhiteSpace(value) Then Return result
        For Each encoded As String In value.Split("|"c)
            Dim parts As String() = encoded.Split(","c)
            Dim x, y, width, height As Single
            If parts.Length = 4 AndAlso Single.TryParse(parts(0), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, x) AndAlso
               Single.TryParse(parts(1), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, y) AndAlso
               Single.TryParse(parts(2), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, width) AndAlso
               Single.TryParse(parts(3), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, height) AndAlso width > 0 AndAlso height > 0 Then
                result.Add(New RectangleF(x, y, width, height))
            End If
        Next
        Return result
    End Function

    Private Function ParsePhysicsSwitchZones(ByVal value As String) As List(Of B2SData.PhysicsSwitchZone)
        Dim result As New List(Of B2SData.PhysicsSwitchZone)()
        If String.IsNullOrWhiteSpace(value) Then Return result
        For Each encoded As String In value.Split("|"c)
            Dim parts As String() = encoded.Split(","c)
            Dim x, y, width, height As Single
            Dim switchID As Integer
            If parts.Length = 5 AndAlso Single.TryParse(parts(0), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, x) AndAlso Single.TryParse(parts(1), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, y) AndAlso Single.TryParse(parts(2), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, width) AndAlso Single.TryParse(parts(3), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, height) AndAlso Integer.TryParse(parts(4), switchID) AndAlso width > 0 AndAlso height > 0 AndAlso switchID >= 0 Then
                result.Add(New B2SData.PhysicsSwitchZone With {.Bounds = New RectangleF(x, y, width, height), .SwitchID = Math.Min(255, switchID)})
            End If
        Next
        Return result
    End Function

    Private Sub ApplyPhysicsSwitchAngles(ByVal value As String, ByVal zones As List(Of B2SData.PhysicsSwitchZone))
        If String.IsNullOrWhiteSpace(value) OrElse zones Is Nothing Then Return
        Dim encoded As String() = value.Split("|"c)
        For index As Integer = 0 To Math.Min(encoded.Length, zones.Count) - 1
            Dim angle As Single
            If Single.TryParse(encoded(index), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, angle) Then
                angle = angle Mod 360.0F
                If angle > 180.0F Then angle -= 360.0F
                If angle <= -180.0F Then angle += 360.0F
                zones(index).Angle = angle
            End If
        Next
    End Sub

    Private Sub ApplyPhysicsSwitchSounds(ByVal value As String, ByVal zones As List(Of B2SData.PhysicsSwitchZone))
        If value Is Nothing OrElse zones Is Nothing Then Return
        Dim encoded As String() = value.Split(New Char() {"|"c}, StringSplitOptions.None)
        For index As Integer = 0 To Math.Min(encoded.Length, zones.Count) - 1
            zones(index).SoundName = encoded(index).Trim()
        Next
    End Sub

    Private Sub ApplyPhysicsSwitchSoundVolumes(ByVal value As String, ByVal zones As List(Of B2SData.PhysicsSwitchZone))
        If value Is Nothing OrElse zones Is Nothing Then Return
        Dim encoded As String() = value.Split(New Char() {"|"c}, StringSplitOptions.None)
        For index As Integer = 0 To Math.Min(encoded.Length, zones.Count) - 1
            Dim volumePercent As Integer
            If Integer.TryParse(encoded(index), Globalization.NumberStyles.Integer, Globalization.CultureInfo.InvariantCulture, volumePercent) Then
                zones(index).SoundVolume = Math.Max(0.0F, Math.Min(2.0F, volumePercent / 100.0F))
            End If
        Next
    End Sub

    ' PhysicsSwitchLights = "id,id|id|..." (designer IDs per zone),
    ' PhysicsSwitchLightTimes = "ms|ms|..." (how long they stay on).
    Private Sub ApplyPhysicsSwitchLights(ByVal value As String, ByVal times As String, ByVal zones As List(Of B2SData.PhysicsSwitchZone))
        If value Is Nothing OrElse zones Is Nothing Then Return
        Dim encoded As String() = value.Split(New Char() {"|"c}, StringSplitOptions.None)
        Dim encodedTimes As String() = If(times, String.Empty).Split(New Char() {"|"c}, StringSplitOptions.None)
        For index As Integer = 0 To Math.Min(encoded.Length, zones.Count) - 1
            Dim ids As New List(Of Integer)()
            For Each part As String In encoded(index).Split(","c)
                Dim id As Integer
                If Integer.TryParse(part.Trim(), Globalization.NumberStyles.Integer, Globalization.CultureInfo.InvariantCulture, id) AndAlso id > 0 AndAlso Not ids.Contains(id) Then ids.Add(id)
            Next
            zones(index).LightIDs = ids.ToArray()
            Dim time As Integer
            If index < encodedTimes.Length AndAlso Integer.TryParse(encodedTimes(index), Globalization.NumberStyles.Integer, Globalization.CultureInfo.InvariantCulture, time) Then
                zones(index).LightTime = Math.Max(50, Math.Min(600000, time))
            End If
        Next
    End Sub

    Private Function ParsePhysicsBounds(ByVal value As String) As RectangleF
        If String.IsNullOrWhiteSpace(value) Then Return RectangleF.Empty
        Dim parts() As String = value.Split(","c)
        If parts.Length <> 4 Then Return RectangleF.Empty
        Dim left As Single
        Dim top As Single
        Dim right As Single
        Dim bottom As Single
        If Not Single.TryParse(parts(0), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, left) OrElse
           Not Single.TryParse(parts(1), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, top) OrElse
           Not Single.TryParse(parts(2), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, right) OrElse
           Not Single.TryParse(parts(3), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, bottom) OrElse
           right <= left OrElse bottom <= top Then Return RectangleF.Empty
        Return RectangleF.FromLTRB(left, top, right, bottom)
    End Function

    Private Shared Function DecodePhysicsSelectionMask(ByVal value As String, ByRef maskSize As Size) As Byte()
        If String.IsNullOrEmpty(value) Then Return Nothing
        Using stream As New MemoryStream(Convert.FromBase64String(value))
            Using decoded As New Bitmap(stream)
                maskSize = decoded.Size
                Dim alpha(maskSize.Width * maskSize.Height - 1) As Byte
                Using bitmap As New Bitmap(maskSize.Width, maskSize.Height, PixelFormat.Format32bppArgb)
                    Using graphics As Graphics = Graphics.FromImage(bitmap)
                        graphics.CompositingMode = Drawing2D.CompositingMode.SourceCopy
                        ' Copy pixels explicitly: DrawImageUnscaled applies image/device DPI.
                        graphics.DrawImage(decoded, New Rectangle(Point.Empty, maskSize),
                                           0, 0, maskSize.Width, maskSize.Height, GraphicsUnit.Pixel)
                    End Using
                    Dim data As BitmapData = bitmap.LockBits(New Rectangle(Point.Empty, maskSize), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb)
                    Try
                        Dim row(maskSize.Width * 4 - 1) As Byte
                        For y As Integer = 0 To maskSize.Height - 1
                            Runtime.InteropServices.Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length)
                            For x As Integer = 0 To maskSize.Width - 1
                                alpha(y * maskSize.Width + x) = row(x * 4 + 3)
                            Next
                        Next
                    Finally
                        bitmap.UnlockBits(data)
                    End Try
                End Using
                Return alpha
            End Using
        End Using
    End Function

    Private Sub ShowStartupSnippits()
        Static isdone As Boolean = False
        If Not isdone Then
            isdone = True
            ' maybe show some 'startup on' snippits
            For Each picbox As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
                If picbox.Value.InitialState = 1 AndAlso picbox.Value.IsImageSnippit Then
                    picbox.Value.Visible = True
                End If
            Next
            ' maybe show some 'startup on' DMD snippits
            For Each picbox As KeyValuePair(Of String, B2SPictureBox) In B2SData.DMDIlluminations
                If picbox.Value.InitialState = 1 AndAlso picbox.Value.IsImageSnippit Then
                    picbox.Value.Visible = True
                End If
            Next
        End If
    End Sub
    Private Sub ShowStartupDynamicFrontLights()

        For Each picbox As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
            If picbox.Value.InitialState = 1 AndAlso
               picbox.Value.DynamicFrontLighting AndAlso
               Not picbox.Value.IsImageSnippit Then
                picbox.Value.Visible = True
            End If
        Next

    End Sub
    Private Sub ShowStartupImages()

        Static isdone As Boolean = False
        If Not isdone Then
            isdone = True
            ' maybe show some 'startup on' images
            Dim topIsOn As Boolean = False
            For Each picbox As KeyValuePair(Of String, B2SPictureBox) In B2SData.Illuminations
                If picbox.Value.InitialState = 1 AndAlso Not picbox.Value.IsImageSnippit Then
                    If TopRomID > 0 AndAlso picbox.Value.RomID = TopRomID AndAlso picbox.Value.RomIDType = TopRomIDType AndAlso picbox.Value.RomInverted = TopRomInverted Then
                        topIsOn = True
                        If TopLightImage IsNot Nothing AndAlso Not TopLightImage.Equals(Me.BackgroundImage) Then
                            Me.BackgroundImage = TopLightImage
                        End If
                    ElseIf Not topIsOn AndAlso SecondRomID > 0 AndAlso picbox.Value.RomID = SecondRomID AndAlso picbox.Value.RomIDType = SecondRomIDType AndAlso picbox.Value.RomInverted = SecondRomInverted Then
                        If SecondLightImage IsNot Nothing AndAlso Not SecondLightImage.Equals(Me.BackgroundImage) Then
                            Me.BackgroundImage = SecondLightImage
                        End If
                    Else
                        picbox.Value.Visible = True
                    End If
                End If
            Next
            ' Current-Designer backglasses also show 'startup on' DMD lights.
            ' Legacy files keep the original behavior (DMD lights are not
            ' switched on at startup).
            If B2SData.UnifiedLayerDeck Then
                For Each picbox As KeyValuePair(Of String, B2SPictureBox) In B2SData.DMDIlluminations
                    If picbox.Value.InitialState = 1 AndAlso Not picbox.Value.IsImageSnippit Then
                        picbox.Value.Visible = True
                    End If
                Next
            End If
        End If

    End Sub

    Private Sub RotateImage(ByVal picbox As B2SPictureBox,
                            ByVal rotationsteps As Integer,
                            ByVal rotationdirection As B2SPictureBox.eSnippitRotationDirection,
                            ByVal type As B2SPictureBox.ePictureBoxType,
                            Optional ByVal romidtype As Integer = 0,
                            Optional ByVal romid As Integer = 0)

        If picbox IsNot Nothing AndAlso rotationsteps > 0 Then

            ' store some data
            If romid = 0 Then
                B2SData.UseRotatingImage = True
            Else
                B2SData.UseMechRotatingImage = True
            End If
            If Not B2SData.RotatingPictureBox.ContainsKey(romid) Then
                B2SData.RotatingPictureBox.Add(romid, picbox)
            Else
                B2SData.RotatingPictureBox(romid) = picbox
            End If

            ' calc rotation angle
            Me.rotateAngle = 360 / rotationsteps

            ' Self-rotating pictures are painted dynamically from their single
            ' source bitmap. Mechanical rotation retains its indexed image cache.
            If type = B2SPictureBox.ePictureBoxType.SelfRotatingImage AndAlso picbox.NativeRotation Then Return

            ' rotate the image the whole circle
            Dim rotatingangleS As Single = 0
            Dim index As Integer = 0
            Do While rotatingangleS < 360
                Dim rotatingAngle As Integer = CInt(rotatingangleS)
                Dim image As Image = B2SData.RotatingPictureBox(romid).BackgroundImage.Rotated(If(rotationdirection = B2SPictureBox.eSnippitRotationDirection.AntiClockwise, rotatingAngle, 360 - rotatingAngle))
                If Not B2SData.RotatingImages.ContainsKey(romid) Then B2SData.RotatingImages.Add(romid, New Generic.Dictionary(Of Integer, Image))
                B2SData.RotatingImages(romid).Add(If(picbox.PictureBoxType = B2SPictureBox.ePictureBoxType.MechRotatingImage, index, rotatingAngle), image)
                rotatingangleS += Me.rotateAngle
                index += 1
            Loop

            ' set start image
            'B2SData.RotatingPictureBox(romid).BackgroundImage = B2SData.RotatingImages(romid)(0)
            'B2SData.RotatingPictureBox(romid).Visible = True

        End If

    End Sub

#End Region


#Region "image cache stuff"

    Public ReadOnly Property DarkImage() As Image
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return DarkImage4Fantasy
            Else
                Return DarkImage4Authentic
            End If
        End Get
    End Property
    Public ReadOnly Property TopLightImage() As Image
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return TopLightImage4Fantasy
            Else
                Return TopLightImage4Authentic
            End If
        End Get
    End Property
    Public ReadOnly Property SecondLightImage() As Image
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return SecondLightImage4Fantasy
            Else
                Return SecondLightImage4Authentic
            End If
        End Get
    End Property
    Public ReadOnly Property TopAndSecondLightImage() As Image
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return TopAndSecondLightImage4Fantasy
            Else
                Return TopAndSecondLightImage4Authentic
            End If
        End Get
    End Property
    Public Property DarkImage4Authentic() As Image = Nothing
    Public Property TopLightImage4Authentic() As Image = Nothing
    Public Property SecondLightImage4Authentic() As Image = Nothing
    Public Property TopAndSecondLightImage4Authentic() As Image = Nothing
    Public Property DarkImage4Fantasy() As Image = Nothing
    Public Property TopLightImage4Fantasy() As Image = Nothing
    Public Property SecondLightImage4Fantasy() As Image = Nothing
    Public Property TopAndSecondLightImage4Fantasy() As Image = Nothing

    Public ReadOnly Property TopRomID() As Integer
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return TopRomID4Fantasy
            Else
                Return TopRomID4Authentic
            End If
        End Get
    End Property
    Public ReadOnly Property TopRomIDType() As B2SBaseBox.eRomIDType
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return TopRomIDType4Fantasy
            Else
                Return TopRomIDType4Authentic
            End If
        End Get
    End Property
    Public ReadOnly Property TopRomInverted() As Boolean
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return TopRomInverted4Fantasy
            Else
                Return TopRomInverted4Authentic
            End If
        End Get
    End Property
    Public ReadOnly Property SecondRomID() As Integer
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return SecondRomID4Fantasy
            Else
                Return SecondRomID4Authentic
            End If
        End Get
    End Property
    Public ReadOnly Property SecondRomIDType() As B2SBaseBox.eRomIDType
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return SecondRomIDType4Fantasy
            Else
                Return SecondRomIDType4Authentic
            End If
        End Get
    End Property
    Public ReadOnly Property SecondRomInverted() As Boolean
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return SecondRomInverted4Fantasy
            Else
                Return SecondRomInverted4Authentic
            End If
        End Get
    End Property
    Public Property TopRomID4Authentic() As Integer = 0
    Public Property TopRomIDType4Authentic() As B2SBaseBox.eRomIDType = B2SBaseBox.eRomIDType.NotDefined
    Public Property TopRomInverted4Authentic() As Boolean = False
    Public Property SecondRomID4Authentic() As Integer = 0
    Public Property SecondRomIDType4Authentic() As B2SBaseBox.eRomIDType = B2SBaseBox.eRomIDType.NotDefined
    Public Property SecondRomInverted4Authentic() As Boolean = False
    Public Property TopRomID4Fantasy() As Integer = 0
    Public Property TopRomIDType4Fantasy() As B2SBaseBox.eRomIDType = B2SBaseBox.eRomIDType.NotDefined
    Public Property TopRomInverted4Fantasy() As Boolean = False
    Public Property SecondRomID4Fantasy() As Integer = 0
    Public Property SecondRomIDType4Fantasy() As B2SBaseBox.eRomIDType = B2SBaseBox.eRomIDType.NotDefined
    Public Property SecondRomInverted4Fantasy() As Boolean = False

#End Region


#Region "more private methods"

    Private Sub CheckDMDForm()
        If formDMD Is Nothing AndAlso Not B2SSettings.HideB2SDMD Then
            formDMD = New formDMD()
        End If
    End Sub

    Private Shared Function ToPremultipliedImage(ByVal image As Image) As Image
        Dim bitmap As Bitmap = TryCast(image, Bitmap)
        If bitmap Is Nothing OrElse bitmap.PixelFormat = PixelFormat.Format32bppPArgb Then Return image
        Dim converted As New Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppPArgb)
        converted.SetResolution(bitmap.HorizontalResolution, bitmap.VerticalResolution)
        Using g As Graphics = Graphics.FromImage(converted)
            g.CompositingMode = Drawing2D.CompositingMode.SourceCopy
            g.DrawImage(bitmap, New Rectangle(0, 0, bitmap.Width, bitmap.Height), 0, 0, bitmap.Width, bitmap.Height, GraphicsUnit.Pixel)
        End Using
        Return converted
    End Function

    Public Function GetBoundingRectangle(image As Bitmap) As Rectangle
        Dim rect As New Rectangle(0, 0, image.Width, image.Height)
        Dim bmpData As Imaging.BitmapData = image.LockBits(rect, Imaging.ImageLockMode.ReadOnly, Imaging.PixelFormat.Format32bppArgb)

        Dim stride As Integer = bmpData.Stride
        Dim scan0 As IntPtr = bmpData.Scan0

        Dim minX As Integer = image.Width
        Dim minY As Integer = image.Height
        Dim maxX As Integer = 0
        Dim maxY As Integer = 0

        Dim foundNonTransparent As Boolean = False

        Dim pixels(image.Height * stride - 1) As Byte
        System.Runtime.InteropServices.Marshal.Copy(scan0, pixels, 0, pixels.Length)

        For y As Integer = 0 To image.Height - 1
            For x As Integer = 0 To image.Width - 1
                Dim index As Integer = (y * stride) + (x * 4) ' 4 bytes per pixel (32bpp)
                Dim alpha As Byte = pixels(index + 3)

                If alpha <> 0 Then
                    foundNonTransparent = True
                    If x < minX Then minX = x
                    If y < minY Then minY = y
                    If x > maxX Then maxX = x
                    If y > maxY Then maxY = y
                End If
            Next
        Next

        image.UnlockBits(bmpData)

        If Not foundNonTransparent Then
            ' No non-transparent pixels found
            Return Rectangle.Empty
        End If

        Return New Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1)
    End Function

    Public Function CropImageToTransparency(image As Image, offimage As Image, ByRef loc As Point, ByRef size As Size) As Image
        Dim bitmap As Bitmap = CType(image, Bitmap)
        Dim boundingRect As Rectangle = GetBoundingRectangle(bitmap)

        If boundingRect = Rectangle.Empty Then
            ' Return an empty image or the original image as needed
            Return image
        End If

        Dim croppedImage As New Bitmap(boundingRect.Width, boundingRect.Height)

        If offimage IsNot Nothing Then
            Dim offbitmap As Bitmap = CType(offimage, Bitmap)
            Dim offboundingRect As Rectangle = GetBoundingRectangle(offbitmap)
            If offboundingRect = Rectangle.Empty Then
                ' Return an empty image or the original image as needed
                Return image
            End If
            ' Crop the image
            boundingRect = Rectangle.Union(boundingRect, offboundingRect)
            Using g As Graphics = Graphics.FromImage(croppedImage)
                g.DrawImage(offbitmap, New Rectangle(0, 0, boundingRect.Width, boundingRect.Height), boundingRect, GraphicsUnit.Pixel)
            End Using
            offimage = offbitmap
        End If

        Using g As Graphics = Graphics.FromImage(croppedImage)
            g.DrawImage(bitmap, New Rectangle(0, 0, boundingRect.Width, boundingRect.Height), boundingRect, GraphicsUnit.Pixel)
        End Using

        ' Update loc and size based on the new dimensions
        Dim sizeOrg As Size = size
        size = New Size(CInt(size.Width * (boundingRect.Width / image.Width)), CInt(size.Height * (boundingRect.Height / image.Height)))
        loc = New Point(loc.X + boundingRect.X, loc.Y + boundingRect.Y)

        Return croppedImage
    End Function
    Private Function Base64ToImage(data As String) As Image
        Dim image As Image = Nothing
        If data.Length > 0 Then
            Dim bytes() As Byte = Convert.FromBase64String(data)
            If bytes IsNot Nothing AndAlso bytes.Length > 0 Then
                With New System.Drawing.ImageConverter
                    image = CType(.ConvertFrom(bytes), Image)
                End With
            End If
        End If
        Return image
    End Function

    Public Function Base64ToWav(data As String) As IO.Stream
        If data.Length > 0 Then
            Dim bytes() As Byte = Convert.FromBase64String(data)
            Return New IO.MemoryStream(bytes)
        Else
            Return Nothing
        End If
    End Function

    Private Function String2Color(ByVal color As String) As Color
        Dim colorvalues As String() = color.Split(".")
        Return Drawing.Color.FromArgb(CInt(colorvalues(0)), CInt(colorvalues(1)), CInt(colorvalues(2)))
    End Function

    Private Sub SetFocusToVPPlayer()

        ' set focus to the VP player
        Dim proc As Processes = New Processes()
        SetForegroundWindow(proc.TableHandle)
#If B2S = "EXE" Then
        tableHandle = proc.TableHandle
#End If
    End Sub

    Private Function RandomStarter(ByVal top As Integer) As Integer

        ' Picks a random entry, avoiding a repeat of the last pick when there is
        ' more than one. With a single entry the original loop could never end.
        Static lastone As Integer = -1
        Static random As New Random()
        If top <= 1 Then
            lastone = 0
            Return 0
        End If
        Dim ret As Integer = -1
        Do Until ret >= 0 AndAlso ret < top AndAlso ret <> lastone
            ret = random.Next(top)
        Loop
        lastone = ret
        Return ret

    End Function
#End Region


End Class

' Cache the existing fractional-position/DPI rasterization of stationary images.
' Physics and native rotation retain their original rendering paths.
Friend Class StaticPhysicsImageCache
    Implements IDisposable
    Private Class Entry
        Public Raster As Bitmap
        Public Signature As String
    End Class
    Private ReadOnly entries As New Generic.Dictionary(Of Image, Entry)()
    Private bytes As Long
    Private Const MaximumBytes As Long = 67108864

    Public Function Draw(ByVal graphics As Graphics, ByVal source As Image, ByVal location As PointF) As Boolean
        If source Is Nothing OrElse source.Width * CLng(source.Height) >= 1000000 OrElse
           graphics.PageUnit <> GraphicsUnit.Pixel OrElse graphics.PageScale <> 1.0F Then Return False
        Using transform As Drawing2D.Matrix = graphics.Transform
            Dim matrix As Single() = transform.Elements
            If matrix(0) <> 1.0F OrElse matrix(1) <> 0.0F OrElse matrix(2) <> 0.0F OrElse
               matrix(3) <> 1.0F OrElse matrix(4) <> 0.0F OrElse matrix(5) <> 0.0F Then Return False
        End Using
        Dim origin As New Point(CInt(Math.Floor(location.X)) - 1, CInt(Math.Floor(location.Y)) - 1)
        Dim offset As New PointF(location.X - origin.X, location.Y - origin.Y)
        Dim signature As String = String.Join("|", New String() {
            graphics.DpiX.ToString("R"), graphics.DpiY.ToString("R"), offset.X.ToString("R"), offset.Y.ToString("R"),
            source.HorizontalResolution.ToString("R"), source.VerticalResolution.ToString("R"), source.Size.ToString(),
            CInt(graphics.InterpolationMode).ToString(), CInt(graphics.SmoothingMode).ToString(),
            CInt(graphics.PixelOffsetMode).ToString(), CInt(graphics.CompositingQuality).ToString()})
        Dim cached As Entry = Nothing
        If entries.TryGetValue(source, cached) AndAlso cached.Signature <> signature Then
            bytes -= CLng(cached.Raster.Width) * cached.Raster.Height * 4
            cached.Raster.Dispose()
            entries.Remove(source)
            cached = Nothing
        End If
        If cached Is Nothing Then
            Dim width As Integer = CInt(Math.Ceiling(source.Width * CDbl(graphics.DpiX) / source.HorizontalResolution + offset.X)) + 1
            Dim height As Integer = CInt(Math.Ceiling(source.Height * CDbl(graphics.DpiY) / source.VerticalResolution + offset.Y)) + 1
            Dim required As Long = CLng(width) * height * 4
            If width <= 0 OrElse height <= 0 OrElse required > MaximumBytes Then Return False
            If bytes + required > MaximumBytes Then Return False
            Dim raster As New Bitmap(width, height, PixelFormat.Format32bppPArgb)
            Try
                raster.SetResolution(graphics.DpiX, graphics.DpiY)
                Using target As Graphics = Graphics.FromImage(raster)
                    target.PageUnit = GraphicsUnit.Pixel
                    target.InterpolationMode = graphics.InterpolationMode
                    target.SmoothingMode = graphics.SmoothingMode
                    target.PixelOffsetMode = graphics.PixelOffsetMode
                    target.CompositingQuality = graphics.CompositingQuality
                    target.CompositingMode = Drawing2D.CompositingMode.SourceCopy
                    target.DrawImage(source, offset)
                End Using
                cached = New Entry With {.Raster = raster, .Signature = signature}
                entries.Add(source, cached)
                bytes += required
            Catch
                raster.Dispose()
                Throw
            End Try
        End If
        graphics.DrawImageUnscaled(cached.Raster, origin)
        Return True
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
        For Each cached As Entry In entries.Values
            cached.Raster.Dispose()
        Next
        entries.Clear()
        bytes = 0
    End Sub
End Class
