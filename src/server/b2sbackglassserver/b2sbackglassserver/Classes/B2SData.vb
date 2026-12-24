#Disable Warning BC42016, BC42017, BC42018, BC42019, BC42032
Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports System.Text.RegularExpressions
Imports System.IO.Pipes
Imports System.Threading

Public Partial Class B2SData


    Public Shared Sub PlayPhysicsSound(ByVal soundName As String, Optional ByVal soundVolume As Single = 1.0F)
        soundVolume = Math.Max(0.0F, Math.Min(2.0F, soundVolume))
        If String.IsNullOrWhiteSpace(soundName) OrElse Not Sounds.ContainsKey(soundName) Then Return
        My.Computer.Audio.Play(PhysicsSoundVolume.Apply(Sounds(soundName), soundVolume), AudioPlayMode.Background)
    End Sub

    Public Shared Property SwitchPulsePipeName As String = String.Empty
    Public Shared Property PhysicsLauncherPipeName As String = String.Empty
    Public Shared Property TesterSwitchesEnabled As Boolean = False
    Public Shared Property UsedMotionPathSwitchIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathStopSwitchIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathResumeSwitchIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathRemoveSwitchIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property PivotSwitchIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedAnimationSwitchIDs As New AnimationCollection()
    Public Shared Property UsedRandomAnimationSwitchIDs As New AnimationCollection()
    Private Shared ReadOnly PhysicsLauncherSwitchIDs As New Generic.SortedList(Of Integer, Generic.List(Of PhysicsBallState))()
    Public Shared Property UsedRomSwitchIDs As New Generic.SortedList(Of Integer, B2SBaseBox())
#If B2S = "DLL" Then
    Private Shared switchPipeThread As Thread
    Private Shared switchPipeStopping As Boolean
    ' In EXE mode the DLL does not load the backglass, so it cannot know which
    ' lamp/solenoid/B2S IDs are physics launchers. The EXE announces them once
    ' after loading (message -6). Until then every ON event is forwarded; after
    ' it, only the announced IDs are (none at all for legacy backglasses).
    Private Shared ReadOnly forwardedLauncherKeys As New Generic.HashSet(Of Long)()
    Private Shared launcherFilterReceived As Boolean = False

    Private Shared Function LauncherKey(ByVal triggerType As Integer, ByVal triggerID As Integer) As Long
        Return (CLng(triggerType) << 32) Or (CLng(triggerID) And &HFFFFFFFFL)
    End Function

    Public Shared Sub StartPhysicsLauncherBridge(ByVal pipeName As String)
        ' The DLL sends launcher triggers; the EXE owns the receiving bridge.
    End Sub

    Public Shared Sub StartSwitchPulseBridge(ByVal pipeName As String)
        StopSwitchPulseBridge()
        If String.IsNullOrWhiteSpace(pipeName) Then Return
        SwitchPulsePipeName = pipeName
        PhysicsLauncherPipeName = pipeName & "_Launcher"
        SyncLock forwardedLauncherKeys
            forwardedLauncherKeys.Clear()
            launcherFilterReceived = False
        End SyncLock
        switchPipeStopping = False
        switchPipeThread = New Thread(AddressOf ListenForSwitchPulses) With {.IsBackground = True, .Name = "B2S switch pulse bridge"}
        switchPipeThread.Start()
    End Sub

    Public Shared Sub StopSwitchPulseBridge()
        switchPipeStopping = True
        Dim name As String = SwitchPulsePipeName
        If name.Length > 0 Then
            Try
                Using client As New NamedPipeClientStream(".", name, PipeDirection.Out)
                    client.Connect(25)
                    Using writer As New BinaryWriter(client)
                        writer.Write(0)
                    End Using
                End Using
            Catch
            End Try
        End If
        SwitchPulsePipeName = String.Empty
        PhysicsLauncherPipeName = String.Empty
        TesterSwitchesEnabled = False
    End Sub

    Private Shared Sub ListenForSwitchPulses()
        While Not switchPipeStopping
            Try
                Using server As New NamedPipeServerStream(SwitchPulsePipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.None)
                    server.WaitForConnection()
                    Using reader As New BinaryReader(server)
                        Dim switchID As Integer = reader.ReadInt32()
                        If switchID = -6 Then
                            ' launcher ID announcement: count, then (triggerType, triggerID) pairs
                            Dim count As Integer = reader.ReadInt32()
                            Dim keys As New Generic.List(Of Long)()
                            For index As Integer = 1 To Math.Max(0, Math.Min(count, 4096))
                                Dim triggerType As Integer = reader.ReadInt32()
                                Dim triggerID As Integer = reader.ReadInt32()
                                keys.Add(LauncherKey(triggerType, triggerID))
                            Next
                            SyncLock forwardedLauncherKeys
                                forwardedLauncherKeys.Clear()
                                forwardedLauncherKeys.UnionWith(keys)
                                launcherFilterReceived = True
                            End SyncLock
                        ElseIf Not switchPipeStopping Then
                            If switchID = -5 Then
                                TesterSwitchesEnabled = True
                            ElseIf switchID > 0 Then
                                B2SAnimation.SetSwitch(switchID)
                            End If
                        End If
                    End Using
                End Using
            Catch
                If Not switchPipeStopping Then Thread.Sleep(10)
            End Try
        End While
    End Sub

    Public Shared Sub PulsePhysicsSwitch(ByVal switchID As Integer)
        If switchID > 0 Then B2SAnimation.SetSwitch(switchID)
    End Sub

    Private Shared Sub SendPhysicsLauncherTrigger(ByVal triggerType As Integer, ByVal triggerID As Integer, ByVal value As Integer)
        If (value = 0 AndAlso triggerType <> -5) OrElse String.IsNullOrWhiteSpace(PhysicsLauncherPipeName) Then Return
        If triggerType <> -5 Then
            SyncLock forwardedLauncherKeys
                If launcherFilterReceived AndAlso Not forwardedLauncherKeys.Contains(LauncherKey(triggerType, triggerID)) Then Return
            End SyncLock
        End If
        Try
            Using client As New NamedPipeClientStream(".", PhysicsLauncherPipeName, PipeDirection.Out)
                client.Connect(100)
                Using writer As New BinaryWriter(client)
                    writer.Write(triggerType)
                    writer.Write(triggerID)
                    writer.Write(value)
                End Using
            End Using
        Catch
        End Try
    End Sub

    Public Shared Sub SendTesterSwitchState(ByVal switchID As Integer, ByVal state As Boolean)
        SendPhysicsLauncherTrigger(-5, switchID, If(state, 1, 0))
    End Sub
#Else
    Private Shared launcherPipeThread As Thread
    Private Shared launcherPipeStopping As Boolean
    Private Shared ReadOnly testerSwitchQueue As New Generic.Queue(Of Generic.KeyValuePair(Of Integer, Boolean))()
    Private Shared testerSwitchAnnounced As Boolean = False
    ' Launcher triggers arrive on the pipe thread; they are queued and fired on
    ' the UI thread (B2STimer) where the physics timer also runs.
    Private Shared ReadOnly physicsLauncherQueue As New Generic.Queue(Of Integer())()

    Public Shared Sub StartPhysicsLauncherBridge(ByVal pipeName As String)
        If String.IsNullOrWhiteSpace(pipeName) Then Return
        PhysicsLauncherPipeName = pipeName
        launcherPipeStopping = False
        launcherPipeThread = New Thread(AddressOf ListenForPhysicsLauncherTriggers) With {.IsBackground = True, .Name = "B2S physics launcher bridge"}
        launcherPipeThread.Start()
    End Sub

    Private Shared Sub ListenForPhysicsLauncherTriggers()
        While Not launcherPipeStopping
            Try
                Using server As New NamedPipeServerStream(PhysicsLauncherPipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.None)
                    server.WaitForConnection()
                    Using reader As New BinaryReader(server)
                        Dim triggerType As Integer = reader.ReadInt32()
                        Dim triggerID As Integer = reader.ReadInt32()
                        Dim value As Integer = reader.ReadInt32()
                        If Not launcherPipeStopping Then
                            If triggerType = -5 Then
                                SyncLock testerSwitchQueue
                                    testerSwitchQueue.Enqueue(New Generic.KeyValuePair(Of Integer, Boolean)(triggerID, value <> 0))
                                End SyncLock
                            Else
                                SyncLock physicsLauncherQueue
                                    physicsLauncherQueue.Enqueue(New Integer() {triggerType, triggerID, value})
                                End SyncLock
                            End If
                        End If
                    End Using
                End Using
            Catch
                If Not launcherPipeStopping Then Thread.Sleep(10)
            End Try
        End While
    End Sub

    Public Shared Sub AnnounceTesterSwitches()
        If testerSwitchAnnounced OrElse String.IsNullOrWhiteSpace(SwitchPulsePipeName) Then Return
        Try
            Using client As New NamedPipeClientStream(".", SwitchPulsePipeName, PipeDirection.Out)
                client.Connect(100)
                Using writer As New BinaryWriter(client)
                    writer.Write(-5)
                End Using
            End Using
            testerSwitchAnnounced = True
        Catch
        End Try
    End Sub

    Public Shared Sub FireQueuedPhysicsLaunchers()
        Do
            Dim item As Integer() = Nothing
            SyncLock physicsLauncherQueue
                If physicsLauncherQueue.Count = 0 Then Return
                item = physicsLauncherQueue.Dequeue()
            End SyncLock
            FirePhysicsLaunchers(item(0), item(1), item(2))
        Loop
    End Sub

    ' Tells the DLL which lamp/solenoid/B2S IDs are launchers, so it forwards only
    ' those (an empty list for legacy backglasses, which have no launchers).
    Public Shared Sub AnnouncePhysicsLaunchers()
        If String.IsNullOrWhiteSpace(SwitchPulsePipeName) Then Return
        Dim pairs As New Generic.List(Of Integer())()
        For Each triggerType As Integer In New Integer() {1, 2, 3}
            For Each triggerID As Integer In GetPhysicsLauncherIDs(triggerType)
                pairs.Add(New Integer() {triggerType, triggerID})
            Next
        Next
        Try
            Using client As New NamedPipeClientStream(".", SwitchPulsePipeName, PipeDirection.Out)
                client.Connect(100)
                Using writer As New BinaryWriter(client)
                    writer.Write(-6)
                    writer.Write(pairs.Count)
                    For Each pair As Integer() In pairs
                        writer.Write(pair(0))
                        writer.Write(pair(1))
                    Next
                End Using
            End Using
        Catch
        End Try
    End Sub

    Public Shared Function TryDequeueTesterSwitchState(ByRef switchID As Integer, ByRef state As Boolean) As Boolean
        SyncLock testerSwitchQueue
            If testerSwitchQueue.Count = 0 Then Return False
            Dim item As Generic.KeyValuePair(Of Integer, Boolean) = testerSwitchQueue.Dequeue()
            switchID = item.Key
            state = item.Value
            Return True
        End SyncLock
    End Function

    Public Shared Sub PulsePhysicsSwitch(ByVal switchID As Integer)
        If switchID <= 0 OrElse String.IsNullOrWhiteSpace(SwitchPulsePipeName) Then Return
        Try
            Using client As New NamedPipeClientStream(".", SwitchPulsePipeName, PipeDirection.Out)
                client.Connect(100)
                Using writer As New BinaryWriter(client)
                    writer.Write(switchID)
                End Using
            End Using
        Catch
        End Try
    End Sub
#End If

    Public Enum eDMDType
        NotDefined = 0
        NoB2SDMD = 1
        B2SAlwaysOnSecondMonitor = 2
        B2SAlwaysOnThirdMonitor = 3
        B2SOnSecondOrThirdMonitor = 4
    End Enum
    Public Enum eDualMode
        Both = 0
        Authentic = 1
        Fantasy = 2
    End Enum
#If B2S = "DLL" Then
    Private Shared _vpinmame As Object = Nothing
    Public Shared VPMHasTimeFence As Boolean = False
    Public Shared ReadOnly Property VPinMAME() As Object
        Get
            If _vpinmame Is Nothing OrElse IsStopped Then
                _vpinmame = CreateObject("VPinMAME.Controller")
                VPMHasTimeFence = _vpinmame.GetType.GetProperty("TimeFence") IsNot Nothing
                If IsStopped Then
                    _vpinmame.GameName = stoppedGameName
                    IsStopped = False
                End If
            End If
            Return _vpinmame
        End Get
    End Property

    Private Shared IsStopped As Boolean = False
    Private Shared stoppedGameName As String = String.Empty
    Public Shared Sub [Stop]()
        If _vpinmame IsNot Nothing Then
            stoppedGameName = _vpinmame.GameName
            _vpinmame.Stop()
            _vpinmame = Nothing
        End If
        IsStopped = True
    End Sub


    Private Shared IsLampsInfoDirty As Boolean = True
    Private Shared IsSolenoidsInfoDirty As Boolean = True
    Private Shared IsGIStringsInfoDirty As Boolean = True
    Private Shared IsLEDInfoDirty As Boolean = True
    Public Shared Property IsInfoDirty() As Boolean
        Get
            Return (IsLampsInfoDirty OrElse IsSolenoidsInfoDirty OrElse IsGIStringsInfoDirty OrElse IsLEDInfoDirty)
        End Get
        Set(ByVal value As Boolean)
            IsLampsInfoDirty = value
            IsSolenoidsInfoDirty = value
            IsGIStringsInfoDirty = value
            IsLEDInfoDirty = value
        End Set
    End Property

    Public Shared ReadOnly Property IsBackglassRunning() As Boolean
        Get
            Return (LaunchBackglass AndAlso IsBackglassVisible)
        End Get
    End Property

    Private Shared _LaunchBackglass As Boolean = True
    Public Shared Property LaunchBackglass() As Boolean
        Get
            Return _LaunchBackglass
        End Get
        Set(ByVal value As Boolean)
            _LaunchBackglass = value
            IsInfoDirty = True
        End Set
    End Property
    Private Shared _IsBackglassVisible As Boolean = False
    Public Shared Property IsBackglassVisible() As Boolean
        Get
            Return _IsBackglassVisible
        End Get
        Set(ByVal value As Boolean)
            _IsBackglassVisible = value
            IsInfoDirty = True
        End Set
    End Property
    Private Shared Property _IsBackglassStartedAsEXE() As Boolean = False
    Public Shared Property IsBackglassStartedAsEXE() As Boolean
        Get
            Return _IsBackglassStartedAsEXE
        End Get
        Set(ByVal value As Boolean)
            _IsBackglassStartedAsEXE = value
            IsInfoDirty = True
        End Set
    End Property
#End If

    Public Shared Property OnAndOffImage() As Boolean = False
    Public Shared Property IsOffImageVisible() As Boolean = False

    Public Shared ReadOnly Property UsedRomLampIDs() As Generic.SortedList(Of Integer, B2SBaseBox())
        Get
            Return If(B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy, UsedRomLampIDs4Fantasy, UsedRomLampIDs4Authentic)
        End Get
    End Property
    Public Shared ReadOnly Property UsedRomSolenoidIDs() As Generic.SortedList(Of Integer, B2SBaseBox())
        Get
            Return If(B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy, UsedRomSolenoidIDs4Fantasy, UsedRomSolenoidIDs4Authentic)
        End Get
    End Property
    Public Shared ReadOnly Property UsedRomGIStringIDs() As Generic.SortedList(Of Integer, B2SBaseBox())
        Get
            Return If(B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy, UsedRomGIStringIDs4Fantasy, UsedRomGIStringIDs4Authentic)
        End Get
    End Property
    Public Shared ReadOnly Property UsedRomMechIDs() As Generic.SortedList(Of Integer, B2SBaseBox())
        Get
            Return If(B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy, UsedRomMechIDs4Fantasy, UsedRomMechIDs4Authentic)
        End Get
    End Property
    Public Shared Property UsedRomLampIDs4Authentic() As Generic.SortedList(Of Integer, B2SBaseBox()) = New Generic.SortedList(Of Integer, B2SBaseBox())
    Public Shared Property UsedRomSolenoidIDs4Authentic() As Generic.SortedList(Of Integer, B2SBaseBox()) = New Generic.SortedList(Of Integer, B2SBaseBox())
    Public Shared Property UsedRomGIStringIDs4Authentic() As Generic.SortedList(Of Integer, B2SBaseBox()) = New Generic.SortedList(Of Integer, B2SBaseBox())
    Public Shared Property UsedRomMechIDs4Authentic() As Generic.SortedList(Of Integer, B2SBaseBox()) = New Generic.SortedList(Of Integer, B2SBaseBox())
    Public Shared Property UsedRomLampIDs4Fantasy() As Generic.SortedList(Of Integer, B2SBaseBox()) = New Generic.SortedList(Of Integer, B2SBaseBox())
    Public Shared Property UsedRomSolenoidIDs4Fantasy() As Generic.SortedList(Of Integer, B2SBaseBox()) = New Generic.SortedList(Of Integer, B2SBaseBox())
    Public Shared Property UsedMotionPathSolenoidIDs() As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)) = New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathLampIDs() As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)) = New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathB2SIDs() As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)) = New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathStopLampIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathResumeLampIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathStopSolenoidIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathResumeSolenoidIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathStopB2SIDs() As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)) = New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathResumeB2SIDs() As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)) = New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathRemoveSolenoidIDs() As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)) = New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathRemoveLampIDs() As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)) = New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared Property UsedMotionPathRemoveB2SIDs() As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)) = New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Private Shared ReadOnly MotionPathSequenceGroups As New Generic.Dictionary(Of String, MotionPathSequenceState)(StringComparer.OrdinalIgnoreCase)
    Private Shared ReadOnly ExternalPositionGrids As New Generic.Dictionary(Of String, ExternalPositionGridState)(StringComparer.OrdinalIgnoreCase)
    Private Shared ReadOnly ExternalPositionGridTargets As New Generic.Dictionary(Of String, ExternalPositionGridState)(StringComparer.OrdinalIgnoreCase)
    Private Shared ReadOnly ExternalPivotGroups As New Generic.Dictionary(Of String, ExternalPivotState)(StringComparer.OrdinalIgnoreCase)
    Private Shared ReadOnly ExternalPivotTargets As New Generic.Dictionary(Of String, ExternalPivotState)(StringComparer.OrdinalIgnoreCase)
    Public Shared ReadOnly PivotSolenoidIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared ReadOnly PivotLampIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared ReadOnly PivotB2SIDs As New Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox))()
    Public Shared ReadOnly StartupPivotPictures As New Generic.List(Of B2SPictureBox)()
    Private Shared ReadOnly PivotPicturesByName As New Generic.Dictionary(Of String, B2SPictureBox)(StringComparer.OrdinalIgnoreCase)
    Private Shared ReadOnly PhysicsBalls As New Generic.List(Of PhysicsBallState)()
    Private Shared ReadOnly PhysicsBallStatesByPicture As New Generic.Dictionary(Of B2SPictureBox, PhysicsBallState)()
    Private Shared ReadOnly physicsTimer As New Windows.Forms.Timer With {.Interval = 16}
    Private Shared ReadOnly physicsClock As New Diagnostics.Stopwatch()
    Private Shared physicsPendingSeconds As Double
    Private Shared physicsAdvancing As Boolean

    Private Shared Sub StartPhysicsClock()
        If physicsClock.IsRunning Then Return
        RemoveHandler physicsTimer.Tick, AddressOf PhysicsClockTick
        AddHandler physicsTimer.Tick, AddressOf PhysicsClockTick
        physicsClock.Restart()
        physicsTimer.Start()
    End Sub

    Private Shared Sub PhysicsClockTick(ByVal sender As Object, ByVal e As EventArgs)
        SynchronizePhysics()
        ExpireSwitchZoneLights()
    End Sub

    ' Lights/snippets a physics switch zone turned on: when each goes back,
    ' and whether it was showing before the zone lit it.
    Private Shared ReadOnly switchZoneLightUntil As New Generic.Dictionary(Of B2SPictureBox, DateTime)()
    Private Shared ReadOnly switchZoneLightWasVisible As New Generic.Dictionary(Of B2SPictureBox, Boolean)()

    Friend Shared Sub TurnOnSwitchZoneLights(ByVal ids As Integer(), ByVal milliseconds As Integer)
        If ids Is Nothing Then Return
        Dim offAt As DateTime = DateTime.UtcNow.AddMilliseconds(Math.Max(50, Math.Min(600000, milliseconds)))
        For Each id As Integer In ids
            Dim key As String = "PictureBox" & id.ToString(Globalization.CultureInfo.InvariantCulture)
            Dim picture As B2SPictureBox = Nothing
            If Not Illuminations.TryGetValue(key, picture) Then DMDIlluminations.TryGetValue(key, picture)
            ' Self-turning snippets are shown by their rotation, not Visible.
            If picture Is Nothing OrElse picture.IsDisposed OrElse picture.NativeRotation Then Continue For
            If Not switchZoneLightUntil.ContainsKey(picture) Then switchZoneLightWasVisible(picture) = picture.Visible
            switchZoneLightUntil(picture) = offAt
            picture.Visible = True
        Next
    End Sub

    Private Shared Sub ExpireSwitchZoneLights()
        If switchZoneLightUntil.Count = 0 Then Return
        Dim now As DateTime = DateTime.UtcNow
        Dim expired As Generic.List(Of B2SPictureBox) = switchZoneLightUntil.Where(Function(item) item.Value <= now).Select(Function(item) item.Key).ToList()
        For Each picture As B2SPictureBox In expired
            switchZoneLightUntil.Remove(picture)
            Dim wasVisible As Boolean = False
            switchZoneLightWasVisible.TryGetValue(picture, wasVisible)
            switchZoneLightWasVisible.Remove(picture)
            If Not picture.IsDisposed Then picture.Visible = wasVisible
        Next
    End Sub

    Friend Shared Sub SynchronizePhysics()
        If physicsAdvancing OrElse Not physicsClock.IsRunning Then Return
        Dim elapsed As Double = physicsClock.Elapsed.TotalSeconds
        physicsClock.Restart()
        AdvanceServerPhysics(elapsed)
    End Sub

    Private Shared Sub AdvanceServerPhysics(ByVal elapsed As Double)
        If physicsAdvancing OrElse elapsed <= 0.0R OrElse Double.IsNaN(elapsed) OrElse Double.IsInfinity(elapsed) Then Return
        physicsAdvancing = True
        Try
            Dim pivots As New Generic.HashSet(Of B2SPictureBox)()
            For Each state As PhysicsBallState In PhysicsBalls
                For Each pivot As B2SPictureBox In state.PhysicsPivots
                    pivots.Add(pivot)
                Next
            Next
            For Each link As PivotStrikeLink In PivotStrikeLinks
                pivots.Add(link.Driver)
                Dim strikeTarget As B2SPictureBox = link.Target
                If strikeTarget IsNot Nothing Then pivots.Add(strikeTarget)
            Next
            physicsPendingSeconds += elapsed
            Dim steps As Integer = CInt(Math.Floor((physicsPendingSeconds + 0.000000001R) / 0.001R))
            For index As Integer = 1 To steps
                For Each pivot As B2SPictureBox In pivots
                    pivot.AdvancePhysicsPivot(0.001R)
                Next
                For Each link As PivotStrikeLink In PivotStrikeLinks
                    link.Resolve(0.001R)
                Next
                For Each state As PhysicsBallState In PhysicsBalls
                    state.AdvanceServerStep()
                Next
            Next
            physicsPendingSeconds = Math.Max(0.0R, physicsPendingSeconds - steps * 0.001R)
            ' Present only the completed frame; painting every 1 ms substep
            ' blocks the UI thread and makes rendering feed back into catch-up.
            For Each state As PhysicsBallState In PhysicsBalls
                state.PresentServerFrame()
            Next
            For Each pivot As B2SPictureBox In pivots
                pivot.PresentPhysicsPivot()
            Next
        Finally
            physicsAdvancing = False
        End Try
    End Sub

    Friend Shared ReadOnly Property HasPhysicsBalls As Boolean
        Get
            Return PhysicsBalls.Count > 0
        End Get
    End Property

    Friend Shared Function IsPhysicsPivot(ByVal pivot As B2SPictureBox) As Boolean
        Return PhysicsBalls.Any(Function(state) state.PhysicsPivots.Contains(pivot)) OrElse
               PivotStrikeLinks.Any(Function(link) link.Driver Is pivot OrElse link.Target Is pivot)
    End Function

    ' A triggered pivot whose silhouette strikes a named physics pivot. Its
    ' motion runs in the same 1 ms physics step as the target so the strike
    ' uses the exact angle change of every step.
    Private NotInheritable Class PivotStrikeLink
        Public Driver As B2SPictureBox
        Public TargetName As String
        Public Strength As Single
        ' False: no-contact kick in Direction (1 clockwise, -1 counter-clockwise).
        Public Contact As Boolean = True
        Public Direction As Integer = 1
        Public UpSign As Integer = 1
        Private ReadOnly kick As New PivotKickState()
        Private driverShape As PivotStrikeShape
        Private targetShape As PivotStrikeShape
        Private shapeTarget As B2SPictureBox
        ' Attached (joint) driver: its drawn pose on the previous step.
        Private hasDrawnPose As Boolean
        Private lastDrawnAngle As Single
        Private lastHingeX As Single, lastHingeY As Single

        Public ReadOnly Property Target As B2SPictureBox
            Get
                Dim found As B2SPictureBox = FindPivotPicture(TargetName)
                If found Is Nothing OrElse found Is Driver OrElse Not found.PivotPhysicsEnabled Then Return Nothing
                Return found
            End Get
        End Property

        Public Sub Resolve(ByVal elapsed As Double)
            Dim strikeTarget As B2SPictureBox = Target
            If strikeTarget Is Nothing OrElse elapsed <= 0.0R Then Return
            If Not Contact Then
                Dim kickDelta As Single = (Driver.RotationAngle - Driver.PhysicsPreviousAngle) Mod 360.0F
                If kickDelta > 180.0F Then kickDelta -= 360.0F
                If kickDelta < -180.0F Then kickDelta += 360.0F
                Dim spin As Single = PivotKickAngularDelta(kick.Advance(kickDelta, elapsed, UpSign), Direction, Strength)
                If spin <> 0.0F Then strikeTarget.ApplyPivotPhysicsAngularImpulse(spin)
                Return
            End If
            If driverShape Is Nothing Then driverShape = ShapeOf(Driver)
            If targetShape Is Nothing OrElse shapeTarget IsNot strikeTarget Then
                targetShape = ShapeOf(strikeTarget)
                shapeTarget = strikeTarget
            End If
            If driverShape Is Nothing OrElse targetShape Is Nothing Then Return
            If Driver.PivotAttachParent IsNot Nothing Then
                ' Attached (joint) driver: strike where it is drawn (carried by the piece it rides on),
                ' with the speed of its own turn and of its moving joint.
                Dim shift As PointF = Driver.AttachedHingeShift()
                Dim r As RectangleF = Driver.RectangleF
                Dim drawn As New RectangleF(r.Left + shift.X, r.Top + shift.Y, r.Width, r.Height)
                Dim drawnAngle As Single = Driver.VisualRotationAngle
                Dim hingeX As Single = drawn.Left + drawn.Width * Driver.RotationPivotX
                Dim hingeY As Single = drawn.Top + drawn.Height * Driver.RotationPivotY
                If Not hasDrawnPose Then
                    hasDrawnPose = True : lastDrawnAngle = drawnAngle : lastHingeX = hingeX : lastHingeY = hingeY
                    Return
                End If
                Dim turn As Single = (drawnAngle - lastDrawnAngle) Mod 360.0F
                If turn > 180.0F Then turn -= 360.0F
                If turn < -180.0F Then turn += 360.0F
                Dim hingeVelocityX As Single = CSng((hingeX - lastHingeX) / elapsed), hingeVelocityY As Single = CSng((hingeY - lastHingeY) / elapsed)
                lastDrawnAngle = drawnAngle : lastHingeX = hingeX : lastHingeY = hingeY
                Dim attachedDelta As Single = PivotStrikeAngularDelta(driverShape, drawn, drawnAngle, CSng(turn / elapsed),
                                                                      targetShape, strikeTarget.RectangleF, strikeTarget.RotationAngle,
                                                                      strikeTarget.PhysicsAngularVelocity, Strength, hingeVelocityX, hingeVelocityY)
                If attachedDelta <> 0.0F Then strikeTarget.ApplyPivotPhysicsAngularImpulse(attachedDelta)
                Return
            End If
            Dim driverDelta As Single = (Driver.RotationAngle - Driver.PhysicsPreviousAngle) Mod 360.0F
            If driverDelta > 180.0F Then driverDelta -= 360.0F
            If driverDelta < -180.0F Then driverDelta += 360.0F
            Dim delta As Single = PivotStrikeAngularDelta(driverShape, Driver.RectangleF, Driver.RotationAngle, CSng(driverDelta / elapsed),
                                                          targetShape, strikeTarget.RectangleF, strikeTarget.RotationAngle,
                                                          strikeTarget.PhysicsAngularVelocity, Strength)
            If delta <> 0.0F Then strikeTarget.ApplyPivotPhysicsAngularImpulse(delta)
        End Sub

        Private Shared Function ShapeOf(ByVal pivot As B2SPictureBox) As PivotStrikeShape
            If pivot.PhysicsCollisionContour Is Nothing OrElse pivot.PhysicsCollisionMaskSize.IsEmpty Then Return Nothing
            Dim shape As New PivotStrikeShape(pivot.PhysicsCollisionContour, pivot.PhysicsCollisionMaskSize.Width,
                                              pivot.PhysicsCollisionMaskSize.Height, pivot.RotationPivotX, pivot.RotationPivotY)
            Return If(shape.IsUsable, shape, Nothing)
        End Function
    End Class
    Private Shared ReadOnly PivotStrikeLinks As New Generic.List(Of PivotStrikeLink)()

    Public Shared Sub RegisterPivotStrike(ByVal driver As B2SPictureBox, ByVal targetName As String, ByVal strength As Single,
                                          ByVal contact As Boolean, ByVal direction As Integer, ByVal upSign As Integer)
        If driver Is Nothing OrElse String.IsNullOrWhiteSpace(targetName) Then Return
        PivotStrikeLinks.Add(New PivotStrikeLink With {.Driver = driver, .TargetName = targetName.Trim(),
                                                       .Strength = Math.Max(1.0F, Math.Min(300.0F, strength)),
                                                       .Contact = contact, .Direction = If(direction < 0, -1, 1),
                                                       .UpSign = If(upSign < 0, -1, 1)})
        StartPhysicsClock()
    End Sub
    Private Shared ReadOnly PhysicsLauncherLampIDs As New Generic.SortedList(Of Integer, Generic.List(Of PhysicsBallState))()
    Private Shared ReadOnly PhysicsLauncherSolenoidIDs As New Generic.SortedList(Of Integer, Generic.List(Of PhysicsBallState))()
    Private Shared ReadOnly PhysicsLauncherB2SIDs As New Generic.SortedList(Of Integer, Generic.List(Of PhysicsBallState))()

    Public Shared Sub RegisterPivotPicture(ByVal pictureBox As B2SPictureBox)
        If pictureBox Is Nothing OrElse String.IsNullOrWhiteSpace(pictureBox.GroupName) Then Return
        PivotPicturesByName(pictureBox.GroupName.Trim()) = pictureBox
    End Sub

    Public Shared Sub RegisterPivotTrigger(ByVal pictureBox As B2SPictureBox, ByVal triggerType As Integer, ByVal triggerID As Integer,
                                           ByVal downAngle As Single, ByVal upAngle As Single, ByVal duration As Integer,
                                           Optional ByVal automaticOscillation As Boolean = False,
                                           Optional ByVal startUp As Boolean = False)
        If pictureBox Is Nothing OrElse (triggerType <> 4 AndAlso triggerID <= 0) Then Return
        pictureBox.PivotRotation = True : pictureBox.NativeRotation = True
        pictureBox.PivotDownAngle = downAngle : pictureBox.PivotUpAngle = upAngle
        pictureBox.PivotMoveDuration = Math.Max(10, Math.Min(5000, duration))
        pictureBox.PivotAutomaticOscillation = automaticOscillation OrElse triggerType = 4
        ' "Start in up position" (PivotStartUp="1", written only when ticked): load at the up angle.
        pictureBox.RotationAngle = If(pictureBox.PivotAutomaticOscillation, 0.0F, If(startUp, upAngle, downAngle))
        RegisterPivotPicture(pictureBox)
        If triggerType = 4 Then
            StartupPivotPictures.Add(pictureBox)
            Return
        End If
        Dim targets As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)) = If(triggerType = 5, PivotSwitchIDs, If(triggerType = 1, PivotSolenoidIDs, If(triggerType = 2, PivotLampIDs, PivotB2SIDs)))
        If Not targets.ContainsKey(triggerID) Then targets.Add(triggerID, New Generic.List(Of B2SPictureBox)())
        targets(triggerID).Add(pictureBox)
    End Sub

    ' Positions: IDs firstID .. firstID + count - 1 each turn the disc forward to
    ' their own position. Uses the same trigger lists (and therefore the same
    ' lamp/solenoid/B2S ID/switch delivery) as RegisterPivotTrigger.
    Public Shared Sub RegisterPivotPositions(ByVal pictureBox As B2SPictureBox, ByVal triggerType As Integer, ByVal firstID As Integer,
                                             ByVal count As Integer, ByVal drawnPosition As Integer, ByVal direction As Integer,
                                             ByVal duration As Integer, Optional ByVal arc As Boolean = False,
                                             Optional ByVal arcStart As Single = 0.0F, Optional ByVal arcEnd As Single = 0.0F)
        If pictureBox Is Nothing OrElse firstID <= 0 OrElse count < 2 Then Return
        pictureBox.PivotPositionArc = arc
        pictureBox.PivotPositionArcStart = arcStart
        pictureBox.PivotPositionArcEnd = arcEnd
        If triggerType <> 1 AndAlso triggerType <> 2 AndAlso triggerType <> 3 AndAlso triggerType <> 5 Then Return
        pictureBox.PivotRotation = True : pictureBox.NativeRotation = True
        pictureBox.PivotMoveDuration = Math.Max(10, Math.Min(5000, duration))
        pictureBox.PivotAutomaticOscillation = False
        pictureBox.PivotTriggerReverse = False
        pictureBox.PivotPositionCount = Math.Min(360, count)
        pictureBox.PivotPositionFirstID = firstID
        pictureBox.PivotPositionDirection = If(direction < 0, -1, 1)
        pictureBox.InitializePivotPositions(drawnPosition)
        RegisterPivotPicture(pictureBox)
        Dim targets As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)) = If(triggerType = 5, PivotSwitchIDs, If(triggerType = 1, PivotSolenoidIDs, If(triggerType = 2, PivotLampIDs, PivotB2SIDs)))
        For id As Integer = firstID To firstID + pictureBox.PivotPositionCount - 1
            If Not targets.ContainsKey(id) Then targets.Add(id, New Generic.List(Of B2SPictureBox)())
            targets(id).Add(pictureBox)
        Next
    End Sub

    ' Compatibility overload preserves the original physics prototype API and
    ' its exact restitution/strength defaults.
    Public Shared Sub RegisterPhysicsBall(ByVal pictureBox As B2SPictureBox, ByVal flipperName As String,
                                          ByVal bounds As RectangleF, ByVal gravity As Single,
                                          Optional ByVal floorPoints As Generic.List(Of PointF) = Nothing)
        RegisterPhysicsBall(pictureBox, flipperName, bounds, gravity, 1.0F, 0.12F, floorPoints)
    End Sub

    Public Shared Sub RegisterPhysicsBall(ByVal pictureBox As B2SPictureBox, ByVal flipperName As String,
                                          ByVal bounds As RectangleF, ByVal gravity As Single,
                                          ByVal flipperStrength As Single, ByVal boundaryBounce As Single,
                                          Optional ByVal floorPoints As Generic.List(Of PointF) = Nothing)
        Dim paths As New Generic.List(Of Generic.List(Of PointF))()
        If floorPoints IsNot Nothing AndAlso floorPoints.Count >= 2 Then paths.Add(floorPoints)
        RegisterPhysicsBall(pictureBox, flipperName, bounds, gravity, flipperStrength, boundaryBounce, paths)
    End Sub

    Public Shared Sub RegisterPhysicsBall(ByVal pictureBox As B2SPictureBox, ByVal flipperName As String,
                                          ByVal bounds As RectangleF, ByVal gravity As Single,
                                          ByVal flipperStrength As Single, ByVal boundaryBounce As Single,
                                          ByVal boundaryPaths As Generic.List(Of Generic.List(Of PointF)))
        RegisterPhysicsBall(pictureBox, flipperName, bounds, gravity, flipperStrength, boundaryBounce, boundaryPaths, Nothing)
    End Sub

    Public Shared Sub RegisterPhysicsBall(ByVal pictureBox As B2SPictureBox, ByVal flipperName As String,
                                          ByVal bounds As RectangleF, ByVal gravity As Single,
                                          ByVal flipperStrength As Single, ByVal boundaryBounce As Single,
                                          ByVal boundaryPaths As Generic.List(Of Generic.List(Of PointF)),
                                          ByVal obstacles As Generic.List(Of RectangleF))
        RegisterPhysicsBall(pictureBox, flipperName, bounds, gravity, flipperStrength, boundaryBounce, boundaryPaths, obstacles, Nothing)
    End Sub

    Public Shared Sub RegisterPhysicsBall(ByVal pictureBox As B2SPictureBox, ByVal flipperName As String,
                                          ByVal bounds As RectangleF, ByVal gravity As Single,
                                          ByVal flipperStrength As Single, ByVal boundaryBounce As Single,
                                          ByVal boundaryPaths As Generic.List(Of Generic.List(Of PointF)),
                                          ByVal obstacles As Generic.List(Of RectangleF),
                                          ByVal switchZones As Generic.List(Of PhysicsSwitchZone))
        RegisterPhysicsBall(pictureBox, flipperName, bounds, gravity, flipperStrength, boundaryBounce, boundaryPaths, obstacles, switchZones, Nothing)
    End Sub

    Public Shared Sub RegisterPhysicsBall(ByVal pictureBox As B2SPictureBox, ByVal flipperName As String,
                                          ByVal bounds As RectangleF, ByVal gravity As Single,
                                          ByVal flipperStrength As Single, ByVal boundaryBounce As Single,
                                          ByVal boundaryPaths As Generic.List(Of Generic.List(Of PointF)),
                                          ByVal obstacles As Generic.List(Of RectangleF),
                                          ByVal switchZones As Generic.List(Of PhysicsSwitchZone),
                                          ByVal launcher As PhysicsLauncher,
                                          Optional ByVal boundarySegmentBounces As Generic.List(Of Generic.List(Of Single)) = Nothing,
                                          Optional ByVal obstacleBounces As Generic.List(Of Single) = Nothing,
                                          Optional ByVal pivotTargetNames As Generic.List(Of String) = Nothing,
                                          Optional ByVal secondLauncher As PhysicsLauncher = Nothing)
        If pictureBox Is Nothing OrElse bounds.IsEmpty Then Return
        Dim normalizedFlipperName As String = If(pictureBox.MotionPathGravityDrop, String.Empty, If(flipperName, String.Empty).Trim())
        ' Gravity-trough balls remain live physics objects wherever they settle.
        ' They are returned through the entry path directly from that position;
        ' no capture or hidden parking launcher participates in this mode.
        Dim runtimeLauncher As PhysicsLauncher = If(pictureBox.MotionPathGravityDrop, Nothing, launcher)
        Dim runtimeSecondLauncher As PhysicsLauncher = If(runtimeLauncher Is Nothing, Nothing, secondLauncher)
        Dim state As New PhysicsBallState(pictureBox, normalizedFlipperName, bounds,
                                          Math.Max(0.0F, Math.Min(10000.0F, gravity)),
                                          Math.Max(0.0F, Math.Min(5.0F, flipperStrength)),
                                          Math.Max(0.0F, Math.Min(1.0F, boundaryBounce)), boundaryPaths, obstacles, switchZones, runtimeLauncher,
                                          boundarySegmentBounces, obstacleBounces, pivotTargetNames, runtimeSecondLauncher)
        PhysicsBalls.Add(state)
        PhysicsBallStatesByPicture(pictureBox) = state
        For Each routed As PhysicsLauncher In {runtimeLauncher, runtimeSecondLauncher}
            If routed Is Nothing OrElse routed.TriggerID <= 0 Then Continue For
            Dim routes = If(routed.TriggerType = 2, PhysicsLauncherLampIDs, If(routed.TriggerType = 5, PhysicsLauncherSwitchIDs, If(routed.TriggerType = 3, PhysicsLauncherB2SIDs, PhysicsLauncherSolenoidIDs)))
            If Not routes.ContainsKey(routed.TriggerID) Then routes.Add(routed.TriggerID, New Generic.List(Of PhysicsBallState)())
            If Not routes(routed.TriggerID).Contains(state) Then routes(routed.TriggerID).Add(state)
        Next
        If pictureBox.MotionPathGravityDrop Then
            state.DeactivateForMotionPath()
        Else
            state.Start()
        End If
    End Sub

    Private Shared Function ActivateGravityDrop(ByVal pictureBox As B2SPictureBox) As Boolean
        Dim state As PhysicsBallState = Nothing
        If pictureBox Is Nothing OrElse Not PhysicsBallStatesByPicture.TryGetValue(pictureBox, state) Then Return False
        state.ActivateAtCurrentPosition()
        StartPhysicsClock()
        Return True
    End Function

    Private Shared Sub DeactivateGravityDrop(ByVal pictureBox As B2SPictureBox)
        Dim state As PhysicsBallState = Nothing
        If pictureBox IsNot Nothing AndAlso PhysicsBallStatesByPicture.TryGetValue(pictureBox, state) Then
            state.DeactivateForMotionPath()
        End If
    End Sub

    ' Path Animation magnet: a picked-up physics ball stops simulating while it
    ' is carried (same hold the gravity-trough path uses). Non-physics snippets
    ' are unaffected.
    Public Shared Sub HoldPhysicsBall(ByVal pictureBox As B2SPictureBox)
        DeactivateGravityDrop(pictureBox)
    End Sub

    ' Path Animation magnet: a dropped physics ball resumes simulating from
    ' where it was let go, at rest; gravity takes it from there.
    Public Shared Sub ReleasePhysicsBall(ByVal pictureBox As B2SPictureBox)
        ActivateGravityDrop(pictureBox)
    End Sub

    Public Shared Function FirePhysicsLaunchers(ByVal triggerType As Integer, ByVal triggerID As Integer, ByVal value As Integer) As Boolean
        If value = 0 Then Return False
        Dim routes = If(triggerType = 2, PhysicsLauncherLampIDs, If(triggerType = 5, PhysicsLauncherSwitchIDs, If(triggerType = 3, PhysicsLauncherB2SIDs, PhysicsLauncherSolenoidIDs)))
        If Not routes.ContainsKey(triggerID) Then
#If B2S = "DLL" Then
            SendPhysicsLauncherTrigger(triggerType, triggerID, value)
#End If
            Return False
        End If
        For Each state As PhysicsBallState In routes(triggerID)
            SynchronizePhysics()
            state.Launch(triggerType, triggerID)
        Next
        Return True
    End Function


    Public Shared Function GetPhysicsLauncherIDs(ByVal triggerType As Integer) As Integer()
        Return If(triggerType = 2, PhysicsLauncherLampIDs.Keys.ToArray(), If(triggerType = 5, PhysicsLauncherSwitchIDs.Keys.ToArray(), If(triggerType = 3, PhysicsLauncherB2SIDs.Keys.ToArray(), PhysicsLauncherSolenoidIDs.Keys.ToArray())))
    End Function

    Private Shared Function FindPivotPicture(ByVal name As String) As B2SPictureBox
        Dim pictureBox As B2SPictureBox = Nothing
        If Not String.IsNullOrWhiteSpace(name) Then PivotPicturesByName.TryGetValue(name.Trim(), pictureBox)
        Return pictureBox
    End Function

    ' Attached to (joint): links each attached pivot to the pivot it rides on, once all
    ' pictures are loaded. A missing parent or a loop leaves the pivot unattached.
    Public Shared Sub ResolvePivotAttachments()
        For Each pivot As B2SPictureBox In PivotPicturesByName.Values
            If String.IsNullOrWhiteSpace(pivot.PivotAttachName) OrElse pivot.PivotAttachParent IsNot Nothing Then Continue For
            Dim parent As B2SPictureBox = FindPivotPicture(pivot.PivotAttachName)
            If parent Is Nothing OrElse parent Is pivot Then Continue For
            Dim walker As B2SPictureBox = parent
            Dim loops As Boolean = False
            For depth As Integer = 0 To 31
                If walker Is Nothing Then Exit For
                If walker Is pivot Then loops = True : Exit For
                walker = walker.PivotAttachParent
            Next
            If loops Then Continue For
            pivot.PivotAttachParent = parent
            parent.PivotAttachChildren.Add(pivot)
            ' Drawn turned even when it has no trigger of its own and only follows the parent.
            pivot.PivotRotation = True : pivot.NativeRotation = True
        Next
        ' Leads: an end piece (PivotPunch) leads its whole chain, back to the first pivot.
        For Each leader As B2SPictureBox In PivotPicturesByName.Values
            If Not leader.PivotPunch OrElse leader.PivotAttachParent Is Nothing OrElse leader.PivotLeadEnd IsNot Nothing Then Continue For
            Dim chain As New Generic.List(Of B2SPictureBox)()
            Dim walker As B2SPictureBox = leader
            While walker IsNot Nothing AndAlso chain.Count < 32
                chain.Insert(0, walker)
                walker = walker.PivotAttachParent
            End While
            ' A piece led by another end piece is left as it is.
            If chain.Exists(Function(piece) piece.PivotLeadEnd IsNot Nothing) Then Continue For
            leader.PivotLeadChain.Clear()
            leader.PivotLeadChain.AddRange(chain)
            For index As Integer = 0 To chain.Count - 1
                chain(index).PivotLeadEnd = leader
                chain(index).PivotLeadIndex = index
            Next
        Next
    End Sub

    Public Shared Function SetPivotTriggerState(ByVal targets As Generic.SortedList(Of Integer, Generic.List(Of B2SPictureBox)), ByVal id As Integer, ByVal value As Integer) As Boolean
        If Not targets.ContainsKey(id) Then Return False
        For Each pictureBox As B2SPictureBox In targets(id)
            If pictureBox.PivotPositionCount >= 2 Then
                pictureBox.SetPivotPositionTrigger(id, value <> 0)
            Else
                pictureBox.SetPivotTriggerState(value <> 0)
            End If
        Next
        Return True
    End Function

    Public Shared Sub RegisterExternalPivot(ByVal pictureBox As B2SPictureBox, ByVal groupName As String,
                                            ByVal targetName As String, ByVal representative As Boolean,
                                            ByVal angle As Single, ByVal duration As Integer)
        If pictureBox Is Nothing OrElse String.IsNullOrWhiteSpace(groupName) OrElse String.IsNullOrWhiteSpace(targetName) Then Return
        Dim state As ExternalPivotState = Nothing
        If Not ExternalPivotGroups.TryGetValue(groupName.Trim(), state) Then
            state = New ExternalPivotState()
            ExternalPivotGroups.Add(groupName.Trim(), state)
        End If
        state.Register(pictureBox, targetName.Trim(), representative, angle, duration)
        ExternalPivotTargets(targetName.Trim()) = state
    End Sub

    Public Shared Sub RegisterSingleImagePivot(ByVal pictureBox As B2SPictureBox, ByVal groupName As String,
                                               ByVal downTarget As String, ByVal downAngle As Single,
                                               ByVal upTarget As String, ByVal upAngle As Single,
                                               ByVal duration As Integer)
        If pictureBox Is Nothing OrElse String.IsNullOrWhiteSpace(groupName) OrElse
           String.IsNullOrWhiteSpace(downTarget) OrElse String.IsNullOrWhiteSpace(upTarget) Then Return
        Dim state As New ExternalPivotState()
        state.Register(pictureBox, downTarget.Trim(), True, downAngle, duration)
        state.Register(pictureBox, upTarget.Trim(), False, upAngle, duration)
        ExternalPivotGroups(groupName.Trim()) = state
        ExternalPivotTargets(downTarget.Trim()) = state
        ExternalPivotTargets(upTarget.Trim()) = state
    End Sub

    Public Shared Function TryMoveExternalPivot(ByVal targetName As String, ByVal value As Integer) As Boolean
        If String.IsNullOrWhiteSpace(targetName) Then Return False
        Dim state As ExternalPivotState = Nothing
        If Not ExternalPivotTargets.TryGetValue(targetName.Trim(), state) Then Return False
        If value <> 0 Then state.MoveTo(targetName.Trim())
        Return True
    End Function

    Public Shared Sub RegisterExternalPositionGrid(ByVal pictureBox As B2SPictureBox,
                                                   ByVal gridName As String,
                                                   ByVal targetName As String,
                                                   ByVal representative As Boolean,
                                                   ByVal duration As Integer)
        If pictureBox Is Nothing OrElse String.IsNullOrWhiteSpace(gridName) OrElse String.IsNullOrWhiteSpace(targetName) Then Return
        gridName = gridName.Trim()
        targetName = targetName.Trim()
        Dim state As ExternalPositionGridState = Nothing
        If Not ExternalPositionGrids.TryGetValue(gridName, state) Then
            state = New ExternalPositionGridState()
            ExternalPositionGrids.Add(gridName, state)
        End If
        state.Register(pictureBox, targetName, representative, duration)
        ExternalPositionGridTargets(targetName) = state
    End Sub

    Public Shared Function TryMoveExternalPositionGrid(ByVal targetName As String, ByVal value As Integer) As Boolean
        If String.IsNullOrWhiteSpace(targetName) Then Return False
        Dim state As ExternalPositionGridState = Nothing
        If Not ExternalPositionGridTargets.TryGetValue(targetName.Trim(), state) Then Return False
        If value <> 0 Then state.MoveTo(targetName.Trim())
        Return True
    End Function

    Public Shared Sub RegisterMotionPathSequence(ByVal pictureBox As B2SPictureBox)
        If pictureBox Is Nothing OrElse String.IsNullOrWhiteSpace(pictureBox.MotionPathSequenceGroup) OrElse pictureBox.MotionPathSequenceOrder <= 0 Then Return
        Dim groupName As String = pictureBox.MotionPathSequenceGroup.Trim()
        If Not MotionPathSequenceGroups.ContainsKey(groupName) Then MotionPathSequenceGroups.Add(groupName, New MotionPathSequenceState())
        MotionPathSequenceGroups(groupName).Register(pictureBox)
    End Sub

    Public Shared Sub StartMotionPaths(ByVal pictureBoxes As IEnumerable(Of B2SPictureBox))
        If pictureBoxes Is Nothing Then Return
        Dim requestedGroups As New Generic.HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each pictureBox As B2SPictureBox In pictureBoxes
            If pictureBox Is Nothing Then Continue For
            Dim groupName As String = If(pictureBox.MotionPathSequenceGroup, String.Empty).Trim()
            If groupName.Length > 0 AndAlso pictureBox.MotionPathSequenceOrder > 0 AndAlso MotionPathSequenceGroups.ContainsKey(groupName) Then
                requestedGroups.Add(groupName)
            Else
                pictureBox.StartMotionPath()
            End If
        Next
        For Each groupName As String In requestedGroups
            MotionPathSequenceGroups(groupName).RequestStart()
        Next
    End Sub

    Public Shared Sub RemoveMotionPaths(ByVal pictureBoxes As IEnumerable(Of B2SPictureBox))
        If pictureBoxes Is Nothing Then Return
        Dim requestedGroups As New Generic.HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each pictureBox As B2SPictureBox In pictureBoxes
            If pictureBox Is Nothing Then Continue For
            Dim groupName As String = If(pictureBox.MotionPathSequenceGroup, String.Empty).Trim()
            If groupName.Length > 0 AndAlso pictureBox.MotionPathSequenceOrder > 0 AndAlso MotionPathSequenceGroups.ContainsKey(groupName) Then
                requestedGroups.Add(groupName)
            ElseIf pictureBox.MotionPathExitPoints.Count >= 2 Then
                pictureBox.StartMotionPathExit()
            End If
        Next
        For Each groupName As String In requestedGroups
            MotionPathSequenceGroups(groupName).RequestRemove()
        Next
    End Sub

    Private Class MotionPathSequenceState
        Private ReadOnly members As New Generic.List(Of B2SPictureBox)()
        Private ReadOnly activeEntries As New Generic.HashSet(Of B2SPictureBox)()
        Private ReadOnly occupiedMembers As New Generic.HashSet(Of B2SPictureBox)()
        Private ReadOnly pendingOperations As New Generic.Queue(Of Boolean)()
        Private ReadOnly compactionTargets As New Generic.List(Of PointF)()
        Private ReadOnly activeDrainAllRemovals As New Generic.HashSet(Of B2SPictureBox)()
        Private ReadOnly availableGravityMembers As New Generic.HashSet(Of B2SPictureBox)()
        Private ReadOnly gravityReturnRandom As New Random(Guid.NewGuid().GetHashCode())
        Private activeRemoval As B2SPictureBox = Nothing
        Private launchingMember As B2SPictureBox = Nothing
        Private sourceAnchor As B2SPictureBox = Nothing
        Private sourceReady As Boolean = True
        Private gravityReuseEnabled As Boolean

        Public Sub Register(ByVal pictureBox As B2SPictureBox)
            If pictureBox Is Nothing OrElse members.Contains(pictureBox) Then Return
            If pictureBox.MotionPathRollEnabled Then
                ' A stable golden-angle phase keeps striped trough balls from
                ' stopping in lockstep, even when their path lengths match.
                pictureBox.MotionPathRollAngle = CSng(((Math.Max(1, pictureBox.MotionPathSequenceOrder) - 1) * 137.507764R) Mod 360.0R)
            End If
            members.Add(pictureBox)
            members.Sort(Function(left As B2SPictureBox, right As B2SPictureBox)
                             Dim orderResult As Integer = left.MotionPathSequenceOrder.CompareTo(right.MotionPathSequenceOrder)
                             If orderResult <> 0 Then Return orderResult
                             Return String.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase)
                         End Function)
            ' The first ordered member supplies the artwork and authored source
            ' rectangle for the replenishing feeder shown at the path start.
            For Each member As B2SPictureBox In members
                member.SetMotionPathSequenceSourceAnchor(False)
            Next
            sourceAnchor = If(members.Count > 0, members(0), Nothing)
            If sourceAnchor IsNot Nothing Then
                sourceAnchor.SetMotionPathSequenceSourceAnchor(True)
                UpdateSourceAppearance()
                sourceAnchor.SetMotionPathSequenceSourceVisible(sourceReady)
            End If
        End Sub

        Public Sub RequestStart()
            If pendingOperations.Count > 0 Then
                QueueOperation(False)
                ProcessPendingOperations()
                Return
            End If
            If activeRemoval IsNot Nothing OrElse activeDrainAllRemovals.Count > 0 Then
                QueueOperation(False)
                Return
            End If
            If Not sourceReady Then
                If QueueEnabled() Then
                    QueueOperation(False)
                ElseIf launchingMember IsNot Nothing AndAlso activeEntries.Contains(launchingMember) Then
                    BeginEntry(launchingMember)
                End If
                Return
            End If
            If Not StartEntry() AndAlso GravityDropEnabled() AndAlso gravityReuseEnabled AndAlso availableGravityMembers.Count > 0 AndAlso QueueEnabled() Then QueueOperation(False)
        End Sub

        Public Sub RequestRemove()
            If pendingOperations.Count > 0 OrElse activeEntries.Count > 0 Then
                QueueOperation(True)
                ProcessPendingOperations()
                Return
            End If
            If activeDrainAllRemovals.Count > 0 Then
                If QueueEnabled() Then QueueOperation(True)
                Return
            End If
            If activeRemoval IsNot Nothing Then
                If QueueEnabled() Then QueueOperation(True) Else activeRemoval.StartMotionPathExit()
                Return
            End If
            If GravityDropEnabled() Then
                StartGravityDrop()
            ElseIf DrainAllEnabled() Then
                StartAllRemovals()
            Else
                StartRemoval()
            End If
        End Sub

        Private Sub QueueOperation(ByVal remove As Boolean)
            If QueueEnabled() AndAlso pendingOperations.Count < 32 Then pendingOperations.Enqueue(remove)
        End Sub

        Public Sub Clear()
            For Each member As B2SPictureBox In activeEntries
                RemoveHandler member.MotionPathCompleted, AddressOf EntryCompleted
                RemoveHandler member.MotionPathLaunchSegmentCompleted, AddressOf MemberLaunchSegmentCompleted
            Next
            If activeRemoval IsNot Nothing Then RemoveHandler activeRemoval.MotionPathCompleted, AddressOf RemovalCompleted
            For Each member As B2SPictureBox In activeDrainAllRemovals
                RemoveHandler member.MotionPathCompleted, AddressOf DrainAllRemovalCompleted
            Next
            If sourceAnchor IsNot Nothing Then RemoveHandler sourceAnchor.MotionPathSourceRespawnCompleted, AddressOf SourceRespawnCompleted
            activeEntries.Clear()
            activeRemoval = Nothing
            activeDrainAllRemovals.Clear()
            launchingMember = Nothing
            pendingOperations.Clear()
            compactionTargets.Clear()
            occupiedMembers.Clear()
            availableGravityMembers.Clear()
            gravityReuseEnabled = False
            For Each member As B2SPictureBox In members
                If member IsNot Nothing Then member.SetMotionPathSequenceSourceAnchor(False)
            Next
            If sourceAnchor IsNot Nothing Then sourceAnchor.SetMotionPathSequenceSourceImage(Nothing)
            sourceAnchor = Nothing
            sourceReady = True
            members.Clear()
        End Sub

        Private Function QueueEnabled() As Boolean
            For Each member As B2SPictureBox In members
                If member IsNot Nothing AndAlso member.MotionPathQueueTriggers Then Return True
            Next
            Return False
        End Function

        Private Function DrainAllEnabled() As Boolean
            For Each member As B2SPictureBox In members
                If member IsNot Nothing AndAlso member.MotionPathDrainAll Then Return True
            Next
            Return False
        End Function

        Private Function GravityDropEnabled() As Boolean
            For Each member As B2SPictureBox In members
                If member IsNot Nothing AndAlso member.MotionPathGravityDrop Then Return True
            Next
            Return False
        End Function

        Private Function StartEntry() As Boolean
            If Not sourceReady OrElse activeRemoval IsNot Nothing OrElse activeDrainAllRemovals.Count > 0 Then Return False
            Dim memberToStart As B2SPictureBox = Nothing
            Dim startFromCurrentPosition As Boolean = False
            If GravityDropEnabled() AndAlso gravityReuseEnabled Then
                Dim availableMembers As New Generic.List(Of B2SPictureBox)()
                For Each member As B2SPictureBox In availableGravityMembers
                    If Not occupiedMembers.Contains(member) AndAlso Not activeEntries.Contains(member) Then availableMembers.Add(member)
                Next
                If availableMembers.Count > 0 Then
                    memberToStart = availableMembers(gravityReturnRandom.Next(availableMembers.Count))
                    startFromCurrentPosition = True
                End If
                If memberToStart IsNot Nothing Then
                    availableGravityMembers.Remove(memberToStart)
                    AssignNextOpenEntrySlot(memberToStart)
                End If
            End If
            If memberToStart Is Nothing Then
                For Each member As B2SPictureBox In members
                    If (memberToStart Is Nothing OrElse member.MotionPathSequenceOrder < memberToStart.MotionPathSequenceOrder) AndAlso
                       Not occupiedMembers.Contains(member) AndAlso Not activeEntries.Contains(member) Then
                        memberToStart = member
                    End If
                Next
            End If
            If memberToStart Is Nothing Then Return False
            DeactivateGravityDrop(memberToStart)
            activeEntries.Add(memberToStart)
            RemoveHandler memberToStart.MotionPathCompleted, AddressOf EntryCompleted
            AddHandler memberToStart.MotionPathCompleted, AddressOf EntryCompleted
            BeginEntry(memberToStart, startFromCurrentPosition)
            Return True
        End Function

        Private Sub AssignNextOpenEntrySlot(ByVal capturedMember As B2SPictureBox)
            If capturedMember Is Nothing Then Return
            Dim slotOwner As B2SPictureBox = Nothing
            For Each member As B2SPictureBox In members
                If Not occupiedMembers.Contains(member) AndAlso Not activeEntries.Contains(member) AndAlso
                   (slotOwner Is Nothing OrElse member.MotionPathSequenceOrder < slotOwner.MotionPathSequenceOrder) Then slotOwner = member
            Next
            If slotOwner Is Nothing OrElse slotOwner Is capturedMember Then Return

            Dim capturedOrder As Integer = capturedMember.MotionPathSequenceOrder
            capturedMember.SwapMotionPathEntryRouteWith(slotOwner)
            capturedMember.MotionPathSequenceOrder = slotOwner.MotionPathSequenceOrder
            slotOwner.MotionPathSequenceOrder = capturedOrder
        End Sub

        Private Function StartRemoval() As Boolean
            If activeRemoval IsNot Nothing OrElse activeDrainAllRemovals.Count > 0 OrElse activeEntries.Count > 0 Then Return False
            For index As Integer = 0 To members.Count - 1
                If occupiedMembers.Contains(members(index)) AndAlso members(index).MotionPathExitPoints.Count >= 2 Then
                    activeRemoval = members(index)
                    Exit For
                End If
            Next
            If activeRemoval Is Nothing Then Return False
            RemoveHandler activeRemoval.MotionPathCompleted, AddressOf RemovalCompleted
            AddHandler activeRemoval.MotionPathCompleted, AddressOf RemovalCompleted
            StartCompactionShifts(activeRemoval)
            activeRemoval.StartMotionPathExit()
            Return True
        End Function

        Private Function StartAllRemovals() As Boolean
            If activeRemoval IsNot Nothing OrElse activeDrainAllRemovals.Count > 0 OrElse activeEntries.Count > 0 Then Return False
            Dim removals As New Generic.List(Of B2SPictureBox)()
            For Each member As B2SPictureBox In members
                If occupiedMembers.Contains(member) AndAlso member.MotionPathExitPoints.Count >= 2 Then removals.Add(member)
            Next
            If removals.Count = 0 Then Return False
            removals.Sort(Function(left As B2SPictureBox, right As B2SPictureBox)
                              Return left.MotionPathSequenceOrder.CompareTo(right.MotionPathSequenceOrder)
                          End Function)
            For Each member As B2SPictureBox In removals
                activeDrainAllRemovals.Add(member)
                RemoveHandler member.MotionPathCompleted, AddressOf DrainAllRemovalCompleted
                AddHandler member.MotionPathCompleted, AddressOf DrainAllRemovalCompleted
            Next
            Dim lead As B2SPictureBox = removals(0)
            Dim leadRoute As Generic.List(Of PointF) = lead.MotionPathExitRuntimeRoute()
            Dim leadLength As Double = RuntimePathLength(leadRoute)
            Dim leadSpeed As Double = If(leadLength > 0.001R,
                                         leadLength / Math.Max(250, lead.MotionPathExitDuration),
                                         0.0R)
            If leadSpeed <= 0.000001R Then
                For Each member As B2SPictureBox In removals
                    member.StartMotionPathExit()
                Next
                Return True
            End If
            For index As Integer = 0 To removals.Count - 1
                Dim member As B2SPictureBox = removals(index)
                Dim trainRoute As New Generic.List(Of PointF) From {member.MotionPathCenter}
                For precedingIndex As Integer = index - 1 To 0 Step -1
                    AddDistinctRuntimePoint(trainRoute, removals(precedingIndex).MotionPathCenter)
                Next
                For routeIndex As Integer = 1 To leadRoute.Count - 1
                    AddDistinctRuntimePoint(trainRoute, leadRoute(routeIndex))
                Next
                Dim memberDuration As Integer = CInt(Math.Round(RuntimePathLength(trainRoute) / leadSpeed))
                member.StartMotionPathDrainAll(trainRoute, memberDuration)
            Next
            Return True
        End Function

        Private Shared Sub AddDistinctRuntimePoint(ByVal route As Generic.List(Of PointF), ByVal point As PointF)
            If route.Count = 0 Then
                route.Add(point)
                Return
            End If
            Dim previous As PointF = route(route.Count - 1)
            Dim dx As Double = point.X - previous.X
            Dim dy As Double = point.Y - previous.Y
            If dx * dx + dy * dy > 0.0001R Then route.Add(point)
        End Sub

        Private Shared Function RuntimePathLength(ByVal route As Generic.List(Of PointF)) As Double
            Dim total As Double = 0.0R
            If route Is Nothing Then Return total
            For index As Integer = 0 To route.Count - 2
                Dim dx As Double = route(index + 1).X - route(index).X
                Dim dy As Double = route(index + 1).Y - route(index).Y
                total += Math.Sqrt(dx * dx + dy * dy)
            Next
            Return total
        End Function

        Private Function StartGravityDrop() As Boolean
            If activeRemoval IsNot Nothing OrElse activeDrainAllRemovals.Count > 0 OrElse activeEntries.Count > 0 Then Return False
            Dim released As New Generic.List(Of B2SPictureBox)()
            gravityReuseEnabled = True
            For Each member As B2SPictureBox In members
                If occupiedMembers.Contains(member) AndAlso ActivateGravityDrop(member) Then
                    released.Add(member)
                    availableGravityMembers.Add(member)
                End If
            Next
            If released.Count = 0 Then
                If availableGravityMembers.Count = 0 Then
                    gravityReuseEnabled = False
                    Return False
                End If
                compactionTargets.Clear()
                UpdateSourceAppearance()
                ProcessPendingOperations()
                Return True
            End If
            For Each member As B2SPictureBox In released
                occupiedMembers.Remove(member)
            Next
            compactionTargets.Clear()
            UpdateSourceAppearance()
            ProcessPendingOperations()
            Return True
        End Function

        Private Sub BeginEntry(ByVal member As B2SPictureBox, Optional ByVal startFromCurrentPosition As Boolean = False)
            If member Is Nothing Then Return
            launchingMember = member
            sourceReady = False
            If sourceAnchor IsNot Nothing Then
                sourceAnchor.SetMotionPathSequenceSourceImage(member.BackgroundImage)
                sourceAnchor.SetMotionPathSequenceSourceVisible(False)
            End If
            RemoveHandler member.MotionPathLaunchSegmentCompleted, AddressOf MemberLaunchSegmentCompleted
            AddHandler member.MotionPathLaunchSegmentCompleted, AddressOf MemberLaunchSegmentCompleted
            If startFromCurrentPosition Then
                member.StartMotionPathFromCurrentPosition()
            Else
                member.StartMotionPath()
            End If
        End Sub

        Private Sub MemberLaunchSegmentCompleted(ByVal sender As Object, ByVal e As EventArgs)
            Dim launchedMember As B2SPictureBox = TryCast(sender, B2SPictureBox)
            If launchedMember IsNot Nothing Then RemoveHandler launchedMember.MotionPathLaunchSegmentCompleted, AddressOf MemberLaunchSegmentCompleted
            If launchedMember Is launchingMember AndAlso activeEntries.Contains(launchedMember) Then
                BeginSourceRespawn()
            End If
        End Sub

        Private Sub BeginSourceRespawn()
            launchingMember = Nothing
            If sourceAnchor IsNot Nothing Then
                UpdateSourceAppearance()
                RemoveHandler sourceAnchor.MotionPathSourceRespawnCompleted, AddressOf SourceRespawnCompleted
                AddHandler sourceAnchor.MotionPathSourceRespawnCompleted, AddressOf SourceRespawnCompleted
                If sourceAnchor.StartMotionPathSequenceSourceRespawn() Then Return
                RemoveHandler sourceAnchor.MotionPathSourceRespawnCompleted, AddressOf SourceRespawnCompleted
            End If
            CompleteSourceRespawn()
        End Sub

        Private Sub SourceRespawnCompleted(ByVal sender As Object, ByVal e As EventArgs)
            Dim completedSource As B2SPictureBox = TryCast(sender, B2SPictureBox)
            If completedSource IsNot Nothing Then RemoveHandler completedSource.MotionPathSourceRespawnCompleted, AddressOf SourceRespawnCompleted
            CompleteSourceRespawn()
        End Sub

        Private Sub CompleteSourceRespawn()
            sourceReady = True
            If sourceAnchor IsNot Nothing Then sourceAnchor.SetMotionPathSequenceSourceVisible(True)
            ProcessPendingOperations()
        End Sub

        Private Sub ProcessPendingOperations()
            While pendingOperations.Count > 0
                Dim remove As Boolean = pendingOperations.Peek()
                If remove Then
                    If activeRemoval IsNot Nothing OrElse activeDrainAllRemovals.Count > 0 OrElse activeEntries.Count > 0 Then Return
                    pendingOperations.Dequeue()
                    If If(GravityDropEnabled(), StartGravityDrop(), If(DrainAllEnabled(), StartAllRemovals(), StartRemoval())) Then Return
                Else
                    If activeRemoval IsNot Nothing OrElse activeDrainAllRemovals.Count > 0 OrElse Not sourceReady Then Return
                    If StartEntry() Then
                        pendingOperations.Dequeue()
                        Return
                    End If
                    Return
                End If
            End While
        End Sub

        Private Sub StartCompactionShifts(ByVal removingMember As B2SPictureBox)
            compactionTargets.Clear()
            Dim occupiedInOrder As New Generic.List(Of B2SPictureBox)()
            For Each member As B2SPictureBox In members
                If occupiedMembers.Contains(member) Then occupiedInOrder.Add(member)
            Next
            If occupiedInOrder.Count = 0 OrElse occupiedInOrder(0) IsNot removingMember Then Return
            For index As Integer = 0 To occupiedInOrder.Count - 2
                compactionTargets.Add(occupiedInOrder(index).MotionPathCenter)
                occupiedInOrder(index + 1).StartMotionPathShift(compactionTargets(index),
                                                                 removingMember.MotionPathExitDuration,
                                                                 index * 48)
            Next
        End Sub

        Private Sub NormalizeCompactedSlots(ByVal remainingCount As Integer)
            ' The visible survivors have already rolled into their new slots.
            ' Normalization swaps those controls for the lower-numbered logical
            ' members so the next entry uses the correct open slot. Carry the
            ' survivor angles across that swap or striped balls visibly jump
            ' back to the replacement controls' original randomized phases.
            Dim survivorImages As New Generic.List(Of Image)()
            Dim survivorRollAngles As New Generic.List(Of Single)()
            Dim unusedImages As New Generic.List(Of Image)()
            Dim unusedRollAngles As New Generic.List(Of Single)()
            For Each member As B2SPictureBox In members
                If occupiedMembers.Contains(member) Then
                    survivorImages.Add(member.BackgroundImage)
                    survivorRollAngles.Add(member.MotionPathRollAngle)
                Else
                    unusedImages.Add(member.BackgroundImage)
                    unusedRollAngles.Add(member.MotionPathRollAngle)
                End If
            Next
            occupiedMembers.Clear()
            For index As Integer = 0 To members.Count - 1
                ' Cancel every survivor shift, including the newly freed hidden
                ' member. Otherwise a queued add can reuse that member while
                ' its old shift timer is still active and misclassify the old
                ' completion as the new entry completion.
                If index < remainingCount AndAlso index < survivorRollAngles.Count Then
                    members(index).BackgroundImage = survivorImages(index)
                    members(index).MotionPathRollAngle = survivorRollAngles(index)
                Else
                    Dim unusedIndex As Integer = index - remainingCount
                    If unusedIndex >= 0 AndAlso unusedIndex < unusedRollAngles.Count Then
                        members(index).BackgroundImage = unusedImages(unusedIndex)
                        members(index).MotionPathRollAngle = unusedRollAngles(unusedIndex)
                    End If
                End If
                members(index).SetMotionPathPosition(members(index).MotionPathCenter)
                If index < remainingCount Then
                    If index < compactionTargets.Count Then members(index).SetMotionPathPosition(compactionTargets(index))
                    members(index).Visible = True
                    occupiedMembers.Add(members(index))
                Else
                    members(index).Visible = False
                End If
            Next
            compactionTargets.Clear()
            UpdateSourceAppearance()
        End Sub

        Private Sub UpdateSourceAppearance()
            If sourceAnchor Is Nothing Then Return
            For Each member As B2SPictureBox In members
                If member IsNot Nothing AndAlso Not occupiedMembers.Contains(member) AndAlso
                   Not activeEntries.Contains(member) AndAlso member IsNot activeRemoval Then
                    sourceAnchor.SetMotionPathSequenceSourceImage(member.BackgroundImage)
                    Return
                End If
            Next
        End Sub

        Private Sub EntryCompleted(ByVal sender As Object, ByVal e As EventArgs)
            Dim completedMember As B2SPictureBox = TryCast(sender, B2SPictureBox)
            If completedMember IsNot Nothing Then
                RemoveHandler completedMember.MotionPathCompleted, AddressOf EntryCompleted
                RemoveHandler completedMember.MotionPathLaunchSegmentCompleted, AddressOf MemberLaunchSegmentCompleted
            End If
            If completedMember IsNot Nothing AndAlso activeEntries.Remove(completedMember) Then
                ApplyEntryCollision(completedMember)
                occupiedMembers.Add(completedMember)
                If completedMember Is launchingMember Then
                    BeginSourceRespawn()
                End If
            End If
            ProcessPendingOperations()
        End Sub

        Private Sub ApplyEntryCollision(ByVal incomingMember As B2SPictureBox)
            If incomingMember Is Nothing OrElse occupiedMembers.Count = 0 Then Return
            Dim impactedMembers As New Generic.List(Of B2SPictureBox)()
            For Each member As B2SPictureBox In members
                If occupiedMembers.Contains(member) Then impactedMembers.Add(member)
            Next
            impactedMembers.Sort(Function(left As B2SPictureBox, right As B2SPictureBox)
                                     Return right.MotionPathSequenceOrder.CompareTo(left.MotionPathSequenceOrder)
                                 End Function)
            If impactedMembers.Count = 0 Then Return

            Dim incomingCenter As PointF = incomingMember.MotionPathCenter
            Dim nearestCenter As PointF = impactedMembers(0).MotionPathCenter
            Dim direction As New PointF(nearestCenter.X - incomingCenter.X, nearestCenter.Y - incomingCenter.Y)
            Dim directionLength As Double = Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y)
            If directionLength <= 0.001R Then Return
            direction = New PointF(CSng(direction.X / directionLength), CSng(direction.Y / directionLength))

            Dim ballDiameter As Single = Math.Max(1.0F, Math.Min(incomingMember.RectangleF.Width, incomingMember.RectangleF.Height))
            Dim impactAmplitude As Single = incomingMember.MotionPathArrivalSpeed * 4.5F
            impactAmplitude = Math.Max(ballDiameter * 0.012F, Math.Min(ballDiameter * 0.04F, impactAmplitude)) * 30.0F

            incomingMember.StartTroughCollisionImpulse(New PointF(-direction.X, -direction.Y), impactAmplitude * 0.35F)
            Dim transferredAmplitude As Single = impactAmplitude
            For index As Integer = 0 To impactedMembers.Count - 1
                impactedMembers(index).StartTroughCollisionImpulse(direction, transferredAmplitude, index * 18)
                transferredAmplitude *= 0.58F
                If transferredAmplitude < 0.25F Then Exit For
            Next
        End Sub

        Private Sub RemovalCompleted(ByVal sender As Object, ByVal e As EventArgs)
            Dim completedMember As B2SPictureBox = TryCast(sender, B2SPictureBox)
            If completedMember IsNot Nothing Then RemoveHandler completedMember.MotionPathCompleted, AddressOf RemovalCompleted
            If completedMember Is activeRemoval Then
                occupiedMembers.Remove(completedMember)
                completedMember.Visible = False
                NormalizeCompactedSlots(occupiedMembers.Count)
                activeRemoval = Nothing
            End If
            ProcessPendingOperations()
        End Sub

        Private Sub DrainAllRemovalCompleted(ByVal sender As Object, ByVal e As EventArgs)
            Dim completedMember As B2SPictureBox = TryCast(sender, B2SPictureBox)
            If completedMember Is Nothing Then Return
            RemoveHandler completedMember.MotionPathCompleted, AddressOf DrainAllRemovalCompleted
            If Not activeDrainAllRemovals.Remove(completedMember) Then Return
            occupiedMembers.Remove(completedMember)
            completedMember.Visible = False
            If activeDrainAllRemovals.Count = 0 Then
                compactionTargets.Clear()
                UpdateSourceAppearance()
                ProcessPendingOperations()
            End If
        End Sub
    End Class
    Public Shared Property UsedRomGIStringIDs4Fantasy() As Generic.SortedList(Of Integer, B2SBaseBox()) = New Generic.SortedList(Of Integer, B2SBaseBox())
    Public Shared Property UsedRomMechIDs4Fantasy() As Generic.SortedList(Of Integer, B2SBaseBox()) = New Generic.SortedList(Of Integer, B2SBaseBox())

    Public Shared ReadOnly Property UsedTopRomIDType() As B2SBaseBox.eRomIDType
        Get
            Return If(B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy, UsedTopRomIDType4Fantasy, UsedTopRomIDType4Authentic)
        End Get
    End Property
    Public Shared ReadOnly Property UsedSecondRomIDType() As B2SBaseBox.eRomIDType
        Get
            Return If(B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy, UsedSecondRomIDType4Fantasy, UsedSecondRomIDType4Authentic)
        End Get
    End Property
    Public Shared Property UsedTopRomIDType4Authentic() As B2SBaseBox.eRomIDType = B2SBaseBox.eRomIDType.NotDefined
    Public Shared Property UsedSecondRomIDType4Authentic() As B2SBaseBox.eRomIDType = B2SBaseBox.eRomIDType.NotDefined
    Public Shared Property UsedTopRomIDType4Fantasy() As B2SBaseBox.eRomIDType = B2SBaseBox.eRomIDType.NotDefined
    Public Shared Property UsedSecondRomIDType4Fantasy() As B2SBaseBox.eRomIDType = B2SBaseBox.eRomIDType.NotDefined

    Public Shared Property UsedRomReelLampIDs() As Generic.SortedList(Of Integer, B2SReelBox()) = New Generic.SortedList(Of Integer, B2SReelBox())

    Public Shared Property UsedAnimationLampIDs() As AnimationCollection = New AnimationCollection()
    Public Shared Property UsedRandomAnimationLampIDs() As AnimationCollection = New AnimationCollection()
    Public Shared Property UsedAnimationSolenoidIDs() As AnimationCollection = New AnimationCollection()
    Public Shared Property UsedRandomAnimationSolenoidIDs() As AnimationCollection = New AnimationCollection()
    Public Shared Property UsedAnimationGIStringIDs() As AnimationCollection = New AnimationCollection()
    Public Shared Property UsedRandomAnimationGIStringIDs() As AnimationCollection = New AnimationCollection()

    Public Shared Property TableName() As String = String.Empty
    Public Shared Property TableFileName() As String = String.Empty
    Public Shared Property BackglassFileName() As String = String.Empty
    Public Shared Property TableType() As Integer = 0
    Public Shared Property DMDType() As Integer = 0
    Public Shared Property GrillHeight() As Integer = 0
    Public Shared Property SmallGrillHeight() As Integer = 0
    Public Shared Property DMDDefaultLocation() As Point = New Point(0, 0)
    Public Shared Property DualBackglass() As Boolean = False
#If B2S = "DLL" Then
    Private Shared Property _TestMode() As Boolean = False
    Public Shared Property TestMode() As Boolean
        Get
            Return _TestMode
        End Get
        Set(ByVal value As Boolean)
            _TestMode = value
            IsInfoDirty = True
        End Set
    End Property
#End If
    Public Class PictureBoxCollection
        Inherits Generic.SortedList(Of String, B2SPictureBox)

        Public Sub New()
            MyBase.New(StringComparer.OrdinalIgnoreCase)
        End Sub

        Public Shadows Sub Add(ByVal value As B2SPictureBox, Optional ByVal dualmode As B2SData.eDualMode = eDualMode.Both)
            If Not MyBase.ContainsKey(value.Name) Then MyBase.Add(value.Name, value)
            If value.RomID > 0 Then
#If B2S = "DLL" Then
                IsInfoDirty = True
#End If
                Dim UsedRomIDs4Authentic As Generic.SortedList(Of Integer, B2SBaseBox()) = Nothing
                Dim UsedRomIDs4Fantasy As Generic.SortedList(Of Integer, B2SBaseBox()) = Nothing
                If value.RomIDType = B2SBaseBox.eRomIDType.Lamp Then
                    UsedRomIDs4Authentic = UsedRomLampIDs4Authentic
                    UsedRomIDs4Fantasy = UsedRomLampIDs4Fantasy
                ElseIf value.RomIDType = B2SBaseBox.eRomIDType.Solenoid Then
                    UsedRomIDs4Authentic = UsedRomSolenoidIDs4Authentic
                    UsedRomIDs4Fantasy = UsedRomSolenoidIDs4Fantasy
                ElseIf value.RomIDType = B2SBaseBox.eRomIDType.GIString Then
                    UsedRomIDs4Authentic = UsedRomGIStringIDs4Authentic
                    UsedRomIDs4Fantasy = UsedRomGIStringIDs4Fantasy
                ElseIf value.RomIDType = B2SBaseBox.eRomIDType.Mech Then
                    UsedRomIDs4Authentic = UsedRomMechIDs4Authentic
                    UsedRomIDs4Fantasy = UsedRomMechIDs4Fantasy
                ElseIf value.RomIDType = B2SBaseBox.eRomIDType.Switch Then
                    If Not UsedRomSwitchIDs.ContainsKey(value.RomID) Then
                        UsedRomSwitchIDs.Add(value.RomID, New B2SBaseBox() {value})
                    Else
                        UsedRomSwitchIDs(value.RomID) = UsedRomSwitchIDs(value.RomID).Concat(New B2SBaseBox() {value}).ToArray()
                    End If
#If B2S = "EXE" Then
                    AnnounceTesterSwitches()
#End If
                End If
                If UsedRomIDs4Authentic IsNot Nothing AndAlso (dualmode = eDualMode.Both OrElse dualmode = eDualMode.Authentic) Then
                    If UsedRomIDs4Authentic.ContainsKey(value.RomID) Then
                        Dim baseboxes As B2SBaseBox() = UsedRomIDs4Authentic(value.RomID)
                        ReDim Preserve baseboxes(baseboxes.Length)
                        baseboxes(baseboxes.Length - 1) = value
                        UsedRomIDs4Authentic(value.RomID) = baseboxes
                    Else
                        Dim baseboxes As B2SBaseBox()
                        ReDim baseboxes(0)
                        baseboxes(0) = value
                        UsedRomIDs4Authentic.Add(value.RomID, baseboxes)
                    End If
                End If
                If UsedRomIDs4Fantasy IsNot Nothing AndAlso (dualmode = eDualMode.Both OrElse dualmode = eDualMode.Fantasy) Then
                    If UsedRomIDs4Fantasy.ContainsKey(value.RomID) Then
                        Dim baseboxes As B2SBaseBox() = UsedRomIDs4Fantasy(value.RomID)
                        ReDim Preserve baseboxes(baseboxes.Length)
                        baseboxes(baseboxes.Length - 1) = value
                        UsedRomIDs4Fantasy(value.RomID) = baseboxes
                    Else
                        Dim baseboxes As B2SBaseBox()
                        ReDim baseboxes(0)
                        baseboxes(0) = value
                        UsedRomIDs4Fantasy.Add(value.RomID, baseboxes)
                    End If
                End If
            End If
        End Sub
    End Class
    Public Class ReelBoxCollection
        Inherits Generic.Dictionary(Of String, B2SReelBox)

        Public Sub New()
            MyBase.New(StringComparer.OrdinalIgnoreCase)
        End Sub

        Public Shadows Sub Add(value As B2SReelBox)
            If Not MyBase.ContainsKey(value.Name) Then MyBase.Add(value.Name, value)
            If value.RomID > 0 Then
                If UsedRomReelLampIDs.ContainsKey(value.RomID) Then
                    Dim reelboxes As B2SReelBox() = UsedRomReelLampIDs(value.RomID)
                    ReDim Preserve reelboxes(reelboxes.Length)
                    reelboxes(reelboxes.Length - 1) = value
                    UsedRomReelLampIDs(value.RomID) = reelboxes
                Else
                    Dim reelboxes As B2SReelBox()
                    ReDim reelboxes(0)
                    reelboxes(0) = value
                    UsedRomReelLampIDs.Add(value.RomID, reelboxes)
                End If
            End If
        End Sub
    End Class
    Public Class ZOrderCollection
        Inherits Generic.SortedList(Of Integer, B2SPictureBox())

        Public Shadows Sub Add(value As B2SPictureBox)
            If value.ZOrder > 0 Then
                If MyBase.ContainsKey(value.ZOrder) Then
                    Dim pictureboxes As B2SPictureBox() = MyBase.Item(value.ZOrder)
                    ReDim Preserve pictureboxes(pictureboxes.Length)
                    pictureboxes(pictureboxes.Length - 1) = value
                    MyBase.Item(value.ZOrder) = pictureboxes
                Else
                    Dim pictureboxes As B2SPictureBox()
                    ReDim pictureboxes(0)
                    pictureboxes(0) = value
                    MyBase.Add(value.ZOrder, pictureboxes)
                End If
            End If
        End Sub
    End Class

    Public Class AnimationInfo
        Public AnimationName As String = String.Empty
        Public Inverted As Boolean = False

        Public Sub New(ByVal _name As String, ByVal _inverted As Boolean)
            AnimationName = _name
            Inverted = _inverted
        End Sub
    End Class
    Public Class AnimationCollection
        Inherits Generic.Dictionary(Of Integer, AnimationInfo())

        Public Shadows Sub Add(key As Integer, value As AnimationInfo)
#If B2S = "DLL" Then
            IsInfoDirty = True
#End If
            If Not Me.ContainsKey(key) Then
                MyBase.Add(key, New AnimationInfo() {value})
            Else
                Dim infos As AnimationInfo() = Me(key)
                ReDim Preserve infos(infos.Length)
                infos(infos.Length - 1) = value
                Me(key) = infos
            End If
        End Sub
    End Class

    Public Class IlluminationGroupCollection
        Inherits Generic.Dictionary(Of String, B2SPictureBox())

        Public Sub New()
            MyBase.New(StringComparer.OrdinalIgnoreCase)
        End Sub

        Public Shadows Sub Add(ByVal value As B2SPictureBox)
            If Not String.IsNullOrEmpty(value.GroupName) Then
                If Not Me.ContainsKey(value.GroupName) Then
                    MyBase.Add(value.GroupName, New B2SPictureBox() {value})
                Else
                    Dim picboxes As B2SPictureBox() = Me(value.GroupName)
                    ReDim Preserve picboxes(picboxes.Length)
                    picboxes(picboxes.Length - 1) = value
                    Me(value.GroupName) = picboxes
                End If
            End If
        End Sub
    End Class
#If B2S = "DLL" Then
    Public Shared ReadOnly Property GetLampsData() As Boolean
        Get
            Static ret As Boolean = False
            If IsLampsInfoDirty Then
                IsLampsInfoDirty = False
                ret = (IsBackglassRunning AndAlso
                       (IsBackglassStartedAsEXE OrElse UseRomLamps OrElse UsedMotionPathLampIDs.Count > 0 OrElse UsedMotionPathRemoveLampIDs.Count > 0 OrElse UsedMotionPathStopLampIDs.Count > 0 OrElse UsedMotionPathResumeLampIDs.Count > 0 OrElse PhysicsLauncherLampIDs.Count > 0 OrElse PivotLampIDs.Count > 0 OrElse UseAnimationLamps OrElse TestMode OrElse B2SSettings.IsLampsStateLogOn OrElse B2SStatistics.LogStatistics) AndAlso
                       Not B2SSettings.AllOff AndAlso Not B2SSettings.LampsOff)
            End If
            Return ret
        End Get
    End Property
    Public Shared ReadOnly Property GetSolenoidsData() As Boolean
        Get
            Static ret As Boolean = False
            If IsSolenoidsInfoDirty Then
                IsSolenoidsInfoDirty = False
                ret = (IsBackglassRunning AndAlso
                       (IsBackglassStartedAsEXE OrElse UseRomSolenoids OrElse UsedMotionPathSolenoidIDs.Count > 0 OrElse UsedMotionPathRemoveSolenoidIDs.Count > 0 OrElse UsedMotionPathStopSolenoidIDs.Count > 0 OrElse UsedMotionPathResumeSolenoidIDs.Count > 0 OrElse PhysicsLauncherSolenoidIDs.Count > 0 OrElse PivotSolenoidIDs.Count > 0 OrElse UseAnimationSolenoids OrElse TestMode OrElse B2SSettings.IsSolenoidsStateLogOn OrElse B2SStatistics.LogStatistics) AndAlso
                       Not B2SSettings.AllOff AndAlso Not B2SSettings.SolenoidsOff)
            End If
            Return ret
        End Get
    End Property
    Public Shared ReadOnly Property GetGIStringsData() As Boolean
        Get
            Static ret As Boolean = False
            If IsGIStringsInfoDirty Then
                IsGIStringsInfoDirty = False
                ret = (IsBackglassRunning AndAlso
                       (IsBackglassStartedAsEXE OrElse UseRomGIStrings OrElse UseAnimationGIStrings OrElse TestMode OrElse B2SSettings.IsGIStringsStateLogOn OrElse B2SStatistics.LogStatistics) AndAlso
                       Not B2SSettings.AllOff AndAlso Not B2SSettings.GIStringsOff)
            End If
            Return ret
        End Get
    End Property
    Public Shared ReadOnly Property GetLEDsData() As Boolean
        Get
            Static ret As Boolean = False
            If IsLEDInfoDirty Then
                IsLEDInfoDirty = False
                ret = (IsBackglassRunning AndAlso
                       (IsBackglassStartedAsEXE OrElse UseLEDs OrElse UseLEDDisplays OrElse UseReels OrElse B2SSettings.IsLEDsStateLogOn) AndAlso
                       Not B2SSettings.AllOff AndAlso Not B2SSettings.LEDsOff)
            End If
            Return ret
        End Get
    End Property
#End If
    Public Shared ReadOnly Property UseRomLamps() As Boolean
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return (UsedRomLampIDs4Fantasy.Count > 0 OrElse UsedTopRomIDType4Fantasy = B2SBaseBox.eRomIDType.Lamp OrElse UsedSecondRomIDType4Fantasy = B2SBaseBox.eRomIDType.Lamp)
            Else
                Return (UsedRomLampIDs4Authentic.Count > 0 OrElse UsedTopRomIDType4Authentic = B2SBaseBox.eRomIDType.Lamp OrElse UsedSecondRomIDType4Authentic = B2SBaseBox.eRomIDType.Lamp)
            End If
        End Get
    End Property
    Public Shared ReadOnly Property UseRomSolenoids() As Boolean
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return (UsedRomSolenoidIDs4Fantasy.Count > 0 OrElse UsedTopRomIDType4Fantasy = B2SBaseBox.eRomIDType.Solenoid OrElse UsedSecondRomIDType4Fantasy = B2SBaseBox.eRomIDType.Solenoid)
            Else
                Return (UsedRomSolenoidIDs4Authentic.Count > 0 OrElse UsedTopRomIDType4Authentic = B2SBaseBox.eRomIDType.Solenoid OrElse UsedSecondRomIDType4Authentic = B2SBaseBox.eRomIDType.Solenoid)
            End If
        End Get
    End Property
    Public Shared ReadOnly Property UseRomGIStrings() As Boolean
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return (UsedRomGIStringIDs4Fantasy.Count > 0 OrElse UsedTopRomIDType4Fantasy = B2SBaseBox.eRomIDType.GIString OrElse UsedSecondRomIDType4Fantasy = B2SBaseBox.eRomIDType.GIString)
            Else
                Return (UsedRomGIStringIDs4Authentic.Count > 0 OrElse UsedTopRomIDType4Authentic = B2SBaseBox.eRomIDType.GIString OrElse UsedSecondRomIDType4Authentic = B2SBaseBox.eRomIDType.GIString)
            End If
        End Get
    End Property
    Public Shared ReadOnly Property UseRomMechs() As Boolean
        Get
            If B2SSettings.CurrentDualMode = B2SSettings.eDualMode.Fantasy Then
                Return (UsedRomMechIDs4Fantasy.Count > 0)
            Else
                Return (UsedRomMechIDs4Authentic.Count > 0)
            End If
        End Get
    End Property

    Public Shared ReadOnly Property UseAnimationLamps() As Boolean
        Get
            Return (UsedAnimationLampIDs.Count > 0 OrElse UsedRandomAnimationLampIDs.Count > 0)
        End Get
    End Property
    Public Shared ReadOnly Property UseAnimationSolenoids() As Boolean
        Get
            Return (UsedAnimationSolenoidIDs.Count > 0 OrElse UsedRandomAnimationSolenoidIDs.Count > 0)
        End Get
    End Property
    Public Shared ReadOnly Property UseAnimationGIStrings() As Boolean
        Get
            Return (UsedAnimationGIStringIDs.Count > 0 OrElse UsedRandomAnimationGIStringIDs.Count > 0)
        End Get
    End Property

    Public Shared ReadOnly Property UseRomReelLamps() As Boolean
        Get
            Return (UsedRomReelLampIDs.Count > 0)
        End Get
    End Property

    Public Shared ReadOnly Property UseLEDs() As Boolean
        Get
            Return (LEDs.Count > 0)
        End Get
    End Property
    Public Shared ReadOnly Property UseLEDDisplays() As Boolean
        Get
            Return (LEDDisplays.Count > 0)
        End Get
    End Property

    Public Shared ReadOnly Property UseReels() As Boolean
        Get
            Return (Reels.Count > 0)
        End Get
    End Property

    Private Shared _ScoreMaxDigit As Integer = 0
    Public Shared Property ScoreMaxDigit() As Integer
        Get
            Return _ScoreMaxDigit
        End Get
        Set(value As Integer)
            If _ScoreMaxDigit < value Then
                _ScoreMaxDigit = value
            End If
        End Set
    End Property

    Public Shared Property Players() As B2SPlayer = New B2SPlayer()
    Public Shared Property IsAPlayerAdded() As Boolean = False

    Public Shared Property Reels() As ReelBoxCollection = New ReelBoxCollection
    Public Shared Property ReelDisplays() As Generic.Dictionary(Of Integer, B2SReelDisplay) = New Generic.Dictionary(Of Integer, B2SReelDisplay)
    Public Shared Property ReelImages() As Generic.Dictionary(Of String, Image) = New Generic.Dictionary(Of String, Image)(StringComparer.OrdinalIgnoreCase)
    Public Shared Property ReelIntermediateImages() As Generic.Dictionary(Of String, Image) = New Generic.Dictionary(Of String, Image)(StringComparer.OrdinalIgnoreCase)
    Public Shared Property ReelIlluImages() As Generic.Dictionary(Of String, Image) = New Generic.Dictionary(Of String, Image)(StringComparer.OrdinalIgnoreCase)
    Public Shared Property ReelIntermediateIlluImages() As Generic.Dictionary(Of String, Image) = New Generic.Dictionary(Of String, Image)(StringComparer.OrdinalIgnoreCase)

    Public Shared Property Sounds() As Generic.Dictionary(Of String, Byte()) = New Generic.Dictionary(Of String, Byte())(StringComparer.OrdinalIgnoreCase)

    Public Shared Property LEDs() As Generic.Dictionary(Of String, B2SLEDBox) = New Generic.Dictionary(Of String, B2SLEDBox)(StringComparer.OrdinalIgnoreCase)
    Public Shared Property LEDAreas() As Generic.Dictionary(Of String, LEDAreaInfo) = New Generic.Dictionary(Of String, LEDAreaInfo)(StringComparer.OrdinalIgnoreCase)
    Public Class LEDAreaInfo
        Public Rect As Rectangle = Nothing
        Public IsOnDMD As Boolean = False

        Public Sub New(ByVal _rect As Rectangle, ByVal _isOnDMD As Boolean)
            Rect = _rect
            IsOnDMD = _isOnDMD
        End Sub
    End Class

    Public Shared Property LEDDisplays() As Generic.Dictionary(Of String, Dream7Display) = New Generic.Dictionary(Of String, Dream7Display)(StringComparer.OrdinalIgnoreCase)
    Public Shared Property LEDDisplayDigits() As Generic.Dictionary(Of Integer, LEDDisplayDigitLocation) = New Generic.Dictionary(Of Integer, LEDDisplayDigitLocation)
    Public Class LEDDisplayDigitLocation
        Public LEDDisplay As Dream7Display = Nothing
        Public Digit As Integer = 0
        Public LEDDisplayID As Integer = 0

        Public Sub New(ByRef _leddisplay As Dream7Display, ByVal _digit As Integer, ByVal _ledDisplayID As Integer)
            LEDDisplay = _leddisplay
            Digit = _digit
            LEDDisplayID = _ledDisplayID
        End Sub
    End Class

    Public Shared Property Illuminations() As PictureBoxCollection = New PictureBoxCollection()
    Public Shared Property DMDIlluminations() As PictureBoxCollection = New PictureBoxCollection()

    Public Shared Property UseIlluminationLocks() As Boolean = False
    Public Shared Property IlluminationGroups() As IlluminationGroupCollection = New IlluminationGroupCollection()
    Public Shared Property IlluminationLocks() As Generic.Dictionary(Of String, Integer) = New Generic.Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)

    Public Shared Property UseZOrder() As Boolean = False
    Public Shared Property UseDMDZOrder() As Boolean = False
    Public Shared Property UnifiedLayerDeck() As Boolean = False
    Public Shared Property CanvasLayerPosition() As Integer = 0
    ' Number of back-most DMD ranks drawn behind the DMD image (current-Designer files only).
    Public Shared Property DMDCanvasLayerPosition() As Integer = 0
    Public Shared Property ZOrderImages() As ZOrderCollection = New ZOrderCollection()
    Public Shared Property ZOrderDMDImages() As ZOrderCollection = New ZOrderCollection()

    Public Shared Property UseRotatingImage() As Boolean = False
    Public Shared Property UseMechRotatingImage() As Boolean = False
    Public Shared Property RotatingImages() As Generic.Dictionary(Of Integer, Generic.Dictionary(Of Integer, Image)) = New Generic.Dictionary(Of Integer, Generic.Dictionary(Of Integer, Image))
    Public Shared Property RotatingPictureBox() As Generic.Dictionary(Of Integer, B2SPictureBox) = New Generic.Dictionary(Of Integer, B2SPictureBox)

    Public Shared Property IsHyperpinRunning() As Boolean = False

    Public Shared Property led8Seg() As Generic.List(Of PointF()) = New Generic.List(Of PointF())
    Public Shared Property led10Seg() As Generic.List(Of PointF()) = New Generic.List(Of PointF())
    Public Shared Property led14Seg() As Generic.List(Of PointF()) = New Generic.List(Of PointF())
    Public Shared Property led16Seg() As Generic.List(Of PointF()) = New Generic.List(Of PointF())
    Public Shared Property ledCoordMax() As Integer

    ' ---- B2S Pro Path Animation (shared\PathAnimation.vb) ----
    ' Snippets with PathAnim="1". Empty for every other backglass, so the
    ' routing below does nothing for legacy and existing B2S Pro files.
    Public Shared ReadOnly PathAnimPictures As New Generic.List(Of B2SPictureBox)()
    Private Shared ReadOnly pathAnimTriggerStates As New Generic.Dictionary(Of Integer, Integer)()

    ' IDs of one trigger type (1 solenoid, 2 lamp, 3 B2S ID, 4 switch) used by
    ' any Path Animation, so the EXE polling reads them.
    Public Shared Function PathAnimTriggerIDs(ByVal triggerType As Integer) As Generic.HashSet(Of Integer)
        Dim ids As New Generic.HashSet(Of Integer)()
        For Each picture As B2SPictureBox In PathAnimPictures
            picture.CollectPathAnimTriggerIDs(triggerType, ids)
        Next
        Return ids
    End Function

    ' Every caller reports the current value of a trigger; edges are found here.
    Public Shared Sub PathAnimTriggerChanged(ByVal triggerType As Integer, ByVal id As Integer, ByVal value As Integer)
        If PathAnimPictures.Count = 0 OrElse id <= 0 Then Return
        Dim key As Integer = triggerType * 100000 + id
        Dim previous As Integer = 0
        SyncLock pathAnimTriggerStates
            pathAnimTriggerStates.TryGetValue(key, previous)
            If previous = value Then Return
            pathAnimTriggerStates(key) = value
        End SyncLock
        For Each picture As B2SPictureBox In PathAnimPictures.ToArray()
            picture.HandlePathAnimTrigger(triggerType, id, value, previous)
        Next
    End Sub

    Public Shared Sub ClearAll(Optional ByVal donotclearnames As Boolean = False)
#If B2S = "DLL" Then
        IsInfoDirty = True
#End If
        For Each picture As B2SPictureBox In PathAnimPictures
            picture.StopPathAnimation()
        Next
        PathAnimPictures.Clear()
        SyncLock pathAnimTriggerStates
            pathAnimTriggerStates.Clear()
        End SyncLock
        If Not donotclearnames Then
            TableName = String.Empty
            TableFileName = String.Empty
            BackglassFileName = String.Empty
#If B2S = "DLL" Then
        Else
            LaunchBackglass = True
            IsBackglassVisible = False
            IsBackglassStartedAsEXE = False
#End If
        End If
        TableType = 0
        DMDType = 0
        GrillHeight = 0
        SmallGrillHeight = 0
        DMDDefaultLocation = New Point(0, 0)
        DualBackglass = False
        'TestMode = False ' do not add the test mode here
        UsedTopRomIDType4Authentic = B2SBaseBox.eRomIDType.NotDefined
        UsedTopRomIDType4Fantasy = B2SBaseBox.eRomIDType.NotDefined
        UsedSecondRomIDType4Authentic = B2SBaseBox.eRomIDType.NotDefined
        UsedSecondRomIDType4Fantasy = B2SBaseBox.eRomIDType.NotDefined
        UsedRomLampIDs4Authentic.Clear()
        UsedRomSolenoidIDs4Authentic.Clear()
        UsedRomGIStringIDs4Authentic.Clear()
        UsedRomMechIDs4Authentic.Clear()
        UsedMotionPathSwitchIDs.Clear()
        UsedMotionPathStopSwitchIDs.Clear()
        UsedMotionPathResumeSwitchIDs.Clear()
        UsedMotionPathRemoveSwitchIDs.Clear()
        switchZoneLightUntil.Clear()
        switchZoneLightWasVisible.Clear()
        PivotSwitchIDs.Clear()
        UsedAnimationSwitchIDs.Clear()
        UsedRandomAnimationSwitchIDs.Clear()
        PhysicsLauncherSwitchIDs.Clear()
        UsedRomSwitchIDs.Clear()
        TesterSwitchesEnabled = False
        UsedRomLampIDs4Fantasy.Clear()
        UsedRomSolenoidIDs4Fantasy.Clear()
        UsedMotionPathSolenoidIDs.Clear()
        UsedMotionPathLampIDs.Clear()
        UsedMotionPathB2SIDs.Clear()
        UsedMotionPathStopLampIDs.Clear()
        UsedMotionPathResumeLampIDs.Clear()
        UsedMotionPathStopSolenoidIDs.Clear()
        UsedMotionPathResumeSolenoidIDs.Clear()
        UsedMotionPathStopB2SIDs.Clear()
        UsedMotionPathResumeB2SIDs.Clear()
        UsedMotionPathRemoveSolenoidIDs.Clear()
        UsedMotionPathRemoveLampIDs.Clear()
        UsedMotionPathRemoveB2SIDs.Clear()
        For Each sequenceState As MotionPathSequenceState In MotionPathSequenceGroups.Values
            sequenceState.Clear()
        Next
        MotionPathSequenceGroups.Clear()
        ExternalPositionGrids.Clear()
        ExternalPositionGridTargets.Clear()
        ExternalPivotGroups.Clear()
        ExternalPivotTargets.Clear()
        PivotSolenoidIDs.Clear()
        PivotLampIDs.Clear()
        PivotB2SIDs.Clear()
        StartupPivotPictures.Clear()
        physicsTimer.Stop()
        physicsClock.Reset()
        physicsPendingSeconds = 0.0R
        PivotPicturesByName.Clear()
        PivotStrikeLinks.Clear()
        For Each state As PhysicsBallState In PhysicsBalls
            state.Dispose()
        Next
        PhysicsBalls.Clear()
        PhysicsBallStatesByPicture.Clear()
        PhysicsLauncherLampIDs.Clear()
        PhysicsLauncherSolenoidIDs.Clear()
        PhysicsLauncherB2SIDs.Clear()
        UsedRomGIStringIDs4Fantasy.Clear()
        UsedRomMechIDs4Fantasy.Clear()
        UsedRomReelLampIDs.Clear()
        UsedAnimationLampIDs.Clear()
        UsedRandomAnimationLampIDs.Clear()
        UsedAnimationSolenoidIDs.Clear()
        UsedRandomAnimationSolenoidIDs.Clear()
        UsedAnimationGIStringIDs.Clear()
        UsedRandomAnimationGIStringIDs.Clear()
        IsAPlayerAdded = False
        Players.Clear()
        For Each r In Reels : r.Value.Dispose() : Next
        Reels.Clear()
        For Each rd In ReelDisplays : rd.Value.Dispose() : Next
        ReelDisplays.Clear()
        ReelImages.Clear()
        ReelIntermediateImages.Clear()
        ReelIlluImages.Clear()
        ReelIntermediateIlluImages.Clear()
        'For Each s In Sounds : s.Value.Dispose() : Next
        Sounds.Clear()
        LEDs.Clear()
        LEDAreas.Clear()
        LEDDisplays.Clear()
        LEDDisplayDigits.Clear()
        Illuminations.Clear()
        DMDIlluminations.Clear()
        UseIlluminationLocks = False
        IlluminationGroups.Clear()
        IlluminationLocks.Clear()
        UseZOrder = False
        UseDMDZOrder = False
        CanvasLayerPosition = 0
        DMDCanvasLayerPosition = 0
        UnifiedLayerDeck = False
        ZOrderImages.Clear()
        ZOrderDMDImages.Clear()
        UseRotatingImage = False
        UseMechRotatingImage = False
        For Each r As KeyValuePair(Of Integer, Generic.Dictionary(Of Integer, Image)) In RotatingImages : r.Value.Clear() : Next
        RotatingImages.Clear()
        RotatingPictureBox.Clear()
    End Sub

    Private Class ExternalPositionGridState
        Private representative As B2SPictureBox
        Private duration As Integer = 45
        Private ReadOnly targets As New Generic.Dictionary(Of String, B2SPictureBox)(StringComparer.OrdinalIgnoreCase)
        Private pendingTargetName As String = String.Empty
        Private ReadOnly flushTimer As New Windows.Forms.Timer()

        Public Sub New()
            AddHandler flushTimer.Tick, AddressOf FlushPendingTarget
        End Sub

        Public Sub Register(ByVal pictureBox As B2SPictureBox, ByVal targetName As String, ByVal isRepresentative As Boolean, ByVal moveDuration As Integer)
            targets(targetName) = pictureBox
            If pictureBox IsNot representative Then pictureBox.Visible = False
            If isRepresentative Then representative = pictureBox
            duration = Math.Max(10, Math.Min(1000, moveDuration))
        End Sub

        Public Sub MoveTo(ByVal targetName As String)
            If representative Is Nothing OrElse Not targets.ContainsKey(targetName) Then Return
            flushTimer.Stop()
            ' Keep a short look-ahead window open beyond the movement duration.
            ' Natural gaps between source markers must not be mistaken for the
            ' end of motion or the renderer alternates between curved motion
            ' and single-marker catch-up steps.
            flushTimer.Interval = Math.Max(20, Math.Min(2000, duration * 2))
            If pendingTargetName.Length > 0 AndAlso targets.ContainsKey(pendingTargetName) Then
                representative.StartExternalGridShift(targets(pendingTargetName).MotionPathCenter,
                                                      duration,
                                                      targets(targetName).MotionPathCenter)
            End If
            pendingTargetName = targetName
            flushTimer.Start()
        End Sub

        Private Sub FlushPendingTarget(ByVal sender As Object, ByVal e As EventArgs)
            flushTimer.Stop()
            If representative Is Nothing OrElse pendingTargetName.Length = 0 OrElse Not targets.ContainsKey(pendingTargetName) Then Return
            Dim target As PointF = targets(pendingTargetName).MotionPathCenter
            pendingTargetName = String.Empty
            representative.StartExternalGridShift(target, duration, target)
        End Sub
    End Class

    Private Class ExternalPivotState
        Private representative As B2SPictureBox
        Private duration As Integer = 80
        Private ReadOnly angles As New Generic.Dictionary(Of String, Single)(StringComparer.OrdinalIgnoreCase)

        Public Sub Register(ByVal pictureBox As B2SPictureBox, ByVal targetName As String,
                            ByVal isRepresentative As Boolean, ByVal angle As Single, ByVal moveDuration As Integer)
            angles(targetName) = angle
            pictureBox.Visible = False
            If isRepresentative Then
                representative = pictureBox
                representative.PivotRotation = True
                representative.NativeRotation = True
                representative.RotationAngle = angle
            End If
            duration = Math.Max(10, Math.Min(1000, moveDuration))
        End Sub

        Public Sub MoveTo(ByVal targetName As String)
            If representative Is Nothing OrElse Not angles.ContainsKey(targetName) Then Return
            representative.SetPivotRotationTarget(angles(targetName), duration)
        End Sub
    End Class

    Shared Sub New()

        ' set coordinates maximum
        ledCoordMax = 103

        ' add led segments
        Const toleft As Integer = 8
        ' 8 segments
        led8Seg.Add({New PointF(22, 5), New PointF(26, 2), New PointF(88, 2), New PointF(92, 5), New PointF(85, 11), New PointF(29, 11)})
        led8Seg.Add({New PointF(93, 7), New PointF(96, 10), New PointF(96 - toleft, 46), New PointF(93 - toleft, 49), New PointF(87 - toleft, 43), New PointF(87, 12)})
        led8Seg.Add({New PointF(92 - toleft, 51), New PointF(95 - toleft, 54), New PointF(96 - 2 * toleft, 90), New PointF(93 - 2 * toleft, 93), New PointF(87 - 2 * toleft, 88), New PointF(86 - toleft, 57)})
        led8Seg.Add({New PointF(22 - 2 * toleft, 95), New PointF(29 - 2 * toleft, 89), New PointF(85 - 2 * toleft, 89), New PointF(92 - 2 * toleft, 95), New PointF(88 - 2 * toleft, 98), New PointF(26 - 2 * toleft, 98)})
        led8Seg.Add({New PointF(20 - toleft, 51), New PointF(26 - toleft, 57), New PointF(27 - 2 * toleft, 88), New PointF(21 - 2 * toleft, 93), New PointF(17 - 2 * toleft, 90), New PointF(17 - toleft, 54)})
        led8Seg.Add({New PointF(21, 7), New PointF(27, 12), New PointF(27 - toleft, 43), New PointF(21 - toleft, 49), New PointF(18 - toleft, 46), New PointF(18, 10)})
        led8Seg.Add({New PointF(23 - toleft, 50), New PointF(27 - toleft, 46), New PointF(86 - toleft, 46), New PointF(90 - toleft, 50), New PointF(86 - toleft, 54), New PointF(27 - toleft, 54)})
        ' 10 segments
        led10Seg.Add({New PointF(22, 5), New PointF(26, 2), New PointF(88, 2), New PointF(92, 5), New PointF(85, 11), New PointF(72, 11), New PointF(67, 6), New PointF(62, 11), New PointF(29, 11)})
        led10Seg.Add({New PointF(93, 7), New PointF(96, 10), New PointF(96 - toleft, 46), New PointF(93 - toleft, 49), New PointF(87 - toleft, 43), New PointF(87, 12)})
        led10Seg.Add({New PointF(92 - toleft, 51), New PointF(95 - toleft, 54), New PointF(96 - 2 * toleft, 90), New PointF(93 - 2 * toleft, 93), New PointF(87 - 2 * toleft, 88), New PointF(86 - toleft, 57)})
        led10Seg.Add({New PointF(22 - 2 * toleft, 95), New PointF(29 - 2 * toleft, 89), New PointF(61 - 2 * toleft, 89), New PointF(66 - 2 * toleft, 94), New PointF(71 - 2 * toleft, 89), New PointF(85 - 2 * toleft, 89), New PointF(92 - 2 * toleft, 95), New PointF(88 - 2 * toleft, 98), New PointF(26 - 2 * toleft, 98)})
        led10Seg.Add({New PointF(20 - toleft, 51), New PointF(26 - toleft, 57), New PointF(27 - 2 * toleft, 88), New PointF(21 - 2 * toleft, 93), New PointF(17 - 2 * toleft, 90), New PointF(17 - toleft, 54)})
        led10Seg.Add({New PointF(21, 7), New PointF(27, 12), New PointF(27 - toleft, 43), New PointF(21 - toleft, 49), New PointF(18 - toleft, 46), New PointF(18, 10)})
        led10Seg.Add({New PointF(23 - toleft, 50), New PointF(27 - toleft, 46), New PointF(63 - toleft, 46), New PointF(68 - toleft, 51), New PointF(73 - toleft, 46), New PointF(86 - toleft, 46), New PointF(90 - toleft, 50), New PointF(86 - toleft, 54), New PointF(72 - toleft, 54), New PointF(67 - toleft, 49), New PointF(62 - toleft, 54), New PointF(27 - toleft, 54)})
        led10Seg.Add({New PointF(67, 9), New PointF(71, 13), New PointF(71 - toleft, 45), New PointF(67 - toleft, 49), New PointF(63 - toleft, 45), New PointF(63, 13)})
        led10Seg.Add({New PointF(68, 7), New PointF(72, 11), New PointF(72 - toleft, 43), New PointF(68 - toleft, 47), New PointF(64 - toleft, 43), New PointF(64, 7)})
        led10Seg.Add({New PointF(66 - toleft, 51), New PointF(70 - toleft, 55), New PointF(70 - 2 * toleft, 88), New PointF(66 - 2 * toleft, 92), New PointF(62 - 2 * toleft, 88), New PointF(62 - toleft, 51)})
        ' 14 segments
        led14Seg.Add({New PointF(22, 5), New PointF(26, 2), New PointF(88, 2), New PointF(92, 5), New PointF(85, 11), New PointF(29, 11)})
        led14Seg.Add({New PointF(93, 7), New PointF(96, 10), New PointF(96 - toleft, 46), New PointF(93 - toleft, 49), New PointF(87 - toleft, 43), New PointF(87, 12)})
        led14Seg.Add({New PointF(92 - toleft, 51), New PointF(95 - toleft, 54), New PointF(96 - 2 * toleft, 90), New PointF(93 - 2 * toleft, 93), New PointF(87 - 2 * toleft, 88), New PointF(86 - toleft, 57)})
        led14Seg.Add({New PointF(22 - 2 * toleft, 95), New PointF(29 - 2 * toleft, 89), New PointF(85 - 2 * toleft, 89), New PointF(92 - 2 * toleft, 95), New PointF(88 - 2 * toleft, 98), New PointF(26 - 2 * toleft, 98)})
        led14Seg.Add({New PointF(20 - toleft, 51), New PointF(26 - toleft, 57), New PointF(27 - 2 * toleft, 88), New PointF(21 - 2 * toleft, 93), New PointF(17 - 2 * toleft, 90), New PointF(17 - toleft, 54)})
        led14Seg.Add({New PointF(21, 7), New PointF(27, 12), New PointF(27 - toleft, 43), New PointF(21 - toleft, 49), New PointF(18 - toleft, 46), New PointF(18, 10)})
        led14Seg.Add({New PointF(23 - toleft, 50), New PointF(27 - toleft, 46), New PointF(52 - toleft, 46), New PointF(55 - toleft, 50), New PointF(52 - toleft, 54), New PointF(27 - toleft, 54)})
        led14Seg.Add({New PointF(104 - 2 * toleft, 87), New PointF(109 - 2 * toleft, 90), New PointF(109 - 2 * toleft, 95), New PointF(104 - 2 * toleft, 99), New PointF(100 - 2 * toleft, 95), New PointF(100 - 2 * toleft, 90)})
        led14Seg.Add({New PointF(30, 13), New PointF(34, 17), New PointF(54 - toleft, 38), New PointF(51 - toleft, 43), New PointF(48 - toleft, 40), New PointF(27, 16)})
        led14Seg.Add({New PointF(57, 13), New PointF(61, 13), New PointF(61 - toleft, 46), New PointF(57 - toleft, 48), New PointF(53 - toleft, 46), New PointF(53, 13)})
        led14Seg.Add({New PointF(82, 13), New PointF(85, 16), New PointF(68 - toleft, 42), New PointF(65 - toleft, 44), New PointF(63 - toleft, 39), New PointF(77, 17)})
        led14Seg.Add({New PointF(58 - toleft, 50), New PointF(62 - toleft, 46), New PointF(86 - toleft, 46), New PointF(90 - toleft, 50), New PointF(86 - toleft, 54), New PointF(62 - toleft, 54)})
        led14Seg.Add({New PointF(82 - 2 * toleft, 85), New PointF(87 - 2 * toleft, 86), New PointF(67 - toleft, 57), New PointF(62 - toleft, 57), New PointF(62 - toleft, 60), New PointF(79 - 2 * toleft, 86)})
        led14Seg.Add({New PointF(57 - toleft, 52), New PointF(61 - toleft, 54), New PointF(61 - 2 * toleft, 88), New PointF(57 - 2 * toleft, 88), New PointF(53 - 2 * toleft, 88), New PointF(53 - toleft, 54)})
        led14Seg.Add({New PointF(30 - 2 * toleft, 83), New PointF(33 - 2 * toleft, 86), New PointF(50 - toleft, 60), New PointF(47 - toleft, 57), New PointF(42 - toleft, 61), New PointF(27 - 2 * toleft, 86)})
        led14Seg.Add({New PointF(102 - 2 * toleft, 97), New PointF(107 - 2 * toleft, 100), New PointF(107 - 2 * toleft, 105), New PointF(102 - 2 * toleft, 109), New PointF(98 - 2 * toleft, 105), New PointF(98 - 2 * toleft, 100)})
        ' 16 segments
        led16Seg.Add({New PointF(22, 5), New PointF(26, 2), New PointF(88, 2), New PointF(92, 5), New PointF(85, 11), New PointF(29, 11)})
        'led16Seg.Add({New PointF(93, 7), New PointF(96, 10), New PointF(96 - toleft, 46), New PointF(93 - toleft, 49), New PointF(87 - toleft, 43), New PointF(87, 12)})
        'led16Seg.Add({New PointF(92 - toleft, 51), New PointF(95 - toleft, 54), New PointF(96 - 2 * toleft, 90), New PointF(93 - 2 * toleft, 93), New PointF(87 - 2 * toleft, 88), New PointF(86 - toleft, 57)})
        'led16Seg.Add({New PointF(22 - 2 * toleft, 95), New PointF(29 - 2 * toleft, 89), New PointF(85 - 2 * toleft, 89), New PointF(92 - 2 * toleft, 95), New PointF(88 - 2 * toleft, 98), New PointF(26 - 2 * toleft, 98)})
        'led16Seg.Add({New PointF(20 - toleft, 51), New PointF(26 - toleft, 57), New PointF(27 - 2 * toleft, 88), New PointF(21 - 2 * toleft, 93), New PointF(17 - 2 * toleft, 90), New PointF(17 - toleft, 54)})
        'led16Seg.Add({New PointF(21, 7), New PointF(27, 12), New PointF(27 - toleft, 43), New PointF(21 - toleft, 49), New PointF(18 - toleft, 46), New PointF(18, 10)})
        'led16Seg.Add({New PointF(23 - toleft, 50), New PointF(27 - toleft, 46), New PointF(86 - toleft, 46), New PointF(90 - toleft, 50), New PointF(86 - toleft, 54), New PointF(27 - toleft, 54)})

    End Sub

    Public Shared Function ShortFileName(ByVal longFileName As String) As String
        ' Cut filename after the first parenthesis

        Dim dir As String = Path.GetDirectoryName(longFileName)
        Dim fileNameOnly As String = Path.GetFileNameWithoutExtension(longFileName)

        If fileNameOnly.Contains(")") Then
            Return Path.Combine(dir, longFileName.Substring(0, longFileName.IndexOf(")") + 1))
        End If

        Return longFileName

    End Function

    Public Class FuzzyFileName

        ' Optimized function to calculate the Levenshtein distance between two strings
        Public Shared Function LevenshteinDistance(ByVal s As String, ByVal t As String) As Integer
            Dim n As Integer = s.Length
            Dim m As Integer = t.Length

            ' If one of the strings is empty, return the length of the other string
            If n = 0 Then Return m
            If m = 0 Then Return n

            ' Ensure n <= m to use less space
            If n > m Then
                Dim temp As String = s
                s = t
                t = temp
                n = s.Length
                m = t.Length
            End If

            ' Create two work vectors of integer distances
            Dim previousRow(n) As Integer
            Dim currentRow(n) As Integer

            ' Initialize the previous row
            For i As Integer = 0 To n
                previousRow(i) = i
            Next

            ' Compute the distance
            For j As Integer = 1 To m
                currentRow(0) = j
                For i As Integer = 1 To n
                    Dim cost As Integer = If(s(i - 1) = t(j - 1), 0, 1)
                    currentRow(i) = Math.Min(Math.Min(currentRow(i - 1) + 1, previousRow(i) + 1), previousRow(i - 1) + cost)
                Next
                ' Swap the current and previous rows
                Dim tempRow() As Integer = previousRow
                previousRow = currentRow
                currentRow = tempRow
            Next

            Return previousRow(n)
        End Function

        ' Function to calculate the percentage match between two strings
        Public Shared Function PercentageMatch(ByVal s As String, ByVal t As String) As Double
            Dim maxLength As Integer = Math.Max(s.Length, t.Length)
            If maxLength = 0 Then
                Return 100.0
            End If

            Dim distance As Integer = LevenshteinDistance(s, t)
            Return (1.0 - CDbl(distance) / maxLength) * 100.0
        End Function

        ' Function to normalize a string
        Public Shared Function NormalizeString(ByVal input As String) As String
            ' Convert to lowercase, remove special characters, and trim whitespace
            Dim normalized As String = input.ToLower()
            normalized = Regex.Replace(normalized, "[^\w\s]", "")
            normalized = normalized.Trim()
            Return normalized
        End Function

        ' Function to tokenize a string
        Public Shared Function TokenizeString(ByVal input As String) As List(Of String)
            ' Split the string into words
            Dim tokens As List(Of String) = New List(Of String)(input.Split(New Char() {" "c}, StringSplitOptions.RemoveEmptyEntries))
            Return tokens
        End Function

        ' Function to calculate the Jaccard similarity between two sets of tokens
        Public Shared Function JaccardSimilarity(ByVal tokens1 As List(Of String), ByVal tokens2 As List(Of String)) As Double
            Dim intersection As Integer = tokens1.Intersect(tokens2).Count()
            Dim union As Integer = tokens1.Union(tokens2).Count()
            Return CDbl(intersection) / union
        End Function

        ' Function to find the best match among candidates
        Public Shared Function FindBestMatch(ByVal target As String, ByVal candidates As List(Of String)) As String
            Dim bestMatch As String = String.Empty
            Dim highestMatchScore As Double = 0.0

            ' Normalize and tokenize the target string
            Dim normalizedTarget As String = NormalizeString(target)
            Dim targetTokens As List(Of String) = TokenizeString(normalizedTarget)

            For Each candidate As String In candidates
                ' Normalize and tokenize the candidate string
                Dim normalizedCandidate As String = NormalizeString(candidate)
                Dim candidateTokens As List(Of String) = TokenizeString(normalizedCandidate)

                ' Calculate the Jaccard similarity
                Dim jaccardScore As Double = JaccardSimilarity(targetTokens, candidateTokens)

                ' Calculate the Levenshtein distance percentage match
                Dim levenshteinScore As Double = PercentageMatch(normalizedTarget, normalizedCandidate)

                ' Combine the scores (you can adjust the weights as needed)
                Dim combinedScore As Double = (jaccardScore + levenshteinScore) / 2

                If combinedScore > highestMatchScore Then
                    highestMatchScore = combinedScore
                    bestMatch = candidate
                End If
            Next

            Return bestMatch
        End Function
    End Class
End Class
