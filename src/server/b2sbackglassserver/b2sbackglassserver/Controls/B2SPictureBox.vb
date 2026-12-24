Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.IO
Imports System.Windows.Forms

Public Class B2SPictureBox

    Inherits B2SBaseBox

    Public NotInheritable Class SparseAnimationTile
        Public ReadOnly Image As Bitmap
        Public ReadOnly Offset As Point

        Public Sub New(ByVal image As Bitmap, ByVal offset As Point)
            Me.Image = image
            Me.Offset = offset
        End Sub
    End Class

    Public Enum ePictureBoxType
        StandardImage = 0
        SelfRotatingImage = 1
        MechRotatingImage = 2
    End Enum
    Public Enum eSnippitRotationDirection
        Clockwise = 0
        AntiClockwise = 1
    End Enum
    Public Enum eSnippitRotationStopBehaviour
        SpinOff = 0
        StopImmediatelly = 1
        RunAnimationTillEnd = 2
        RunAnimationToFirstStep = 3
    End Enum


    Protected Overrides Sub OnPaint(e As System.Windows.Forms.PaintEventArgs)
        ' rectangle area for painting
        Dim rect As Rectangle = New Rectangle(0, 0, Me.Width - 1, Me.Height - 1)

        ' draw dashed frame
        Dim pen As Pen = New Pen(Brushes.LightGray)
        pen.DashPattern = New Single() {3.0F, 3.0F}
        e.Graphics.DrawRectangle(pen, rect)
        pen.Dispose()

        ' draw text
        'If Not String.IsNullOrEmpty(Me.Text) Then
        '	TextRenderer.DrawText(e.Graphics, Me.Text, Me.Font, rect, Color.White, TextFormatFlags.WordBreak Or TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
        'End If
    End Sub

    Public Sub New()
        ' set some drawing styles
        Me.SetStyle(ControlStyles.SupportsTransparentBackColor, True)
        'Me.SetStyle(ControlStyles.ResizeRedraw Or ControlStyles.SupportsTransparentBackColor, True)
        'Me.DoubleBuffered = True
        Me.SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.DoubleBuffer, True)

        ' backcolor needs to be transparent
        Me.BackColor = Color.Transparent

        ' do not show the control
        MyBase.Visible = False

        nativeRotationTimer = New Timer()
        AddHandler nativeRotationTimer.Tick, AddressOf NativeRotationTimer_Tick
        motionPathTimer = New Timer() With {.Interval = 16}
        AddHandler motionPathTimer.Tick, AddressOf MotionPathTimer_Tick
        troughCollisionTimer = New Timer() With {.Interval = 16}
        AddHandler troughCollisionTimer.Tick, AddressOf TroughCollisionTimer_Tick
        motionPathSourceRespawnTimer = New Timer() With {.Interval = 16}
        AddHandler motionPathSourceRespawnTimer.Tick, AddressOf MotionPathSourceRespawnTimer_Tick
        pivotRotationTimer = New Timer() With {.Interval = 16}
        AddHandler pivotRotationTimer.Tick, AddressOf PivotRotationTimer_Tick
        flasherPulseTimer = New Timer()
        AddHandler flasherPulseTimer.Tick, AddressOf FlasherPulseTimer_Tick
    End Sub

    Public Property PictureBoxType() As ePictureBoxType = ePictureBoxType.StandardImage

    Public Property GroupName() As String = String.Empty

    Public Property Intensity() As Integer = 1
    Public Property InitialState() As Integer = 0
    Public Property DualMode() As B2SData.eDualMode = B2SData.eDualMode.Both
    Public Property ZOrder() As Integer = 0

    Public Property IsImageSnippit() As Boolean = False
    Public Property ArtworkPixelLighting() As Boolean = False
    Public Property SeparateLightLayer() As Boolean = False
    Private sparseAnimationTilesValue As Generic.List(Of SparseAnimationTile) = Nothing
    Private sparseAnimationSourceSizeValue As Size = Size.Empty

    Public ReadOnly Property HasSparseAnimationFrame As Boolean
        Get
            Return sparseAnimationTilesValue IsNot Nothing AndAlso sparseAnimationTilesValue.Count > 0 AndAlso
                   sparseAnimationSourceSizeValue.Width > 0 AndAlso sparseAnimationSourceSizeValue.Height > 0
        End Get
    End Property

    Public ReadOnly Property SparseAnimationTiles As Generic.List(Of SparseAnimationTile)
        Get
            Return sparseAnimationTilesValue
        End Get
    End Property

    Public Sub SetSparseAnimationFrame(ByVal tiles As Generic.List(Of SparseAnimationTile), ByVal sourceSize As Size)
        DisposeSparseAnimationFrame()
        sparseAnimationTilesValue = tiles
        sparseAnimationSourceSizeValue = sourceSize
    End Sub

    Public Function SparseAnimationTileBounds(ByVal tile As SparseAnimationTile) As RectangleF
        If tile Is Nothing OrElse tile.Image Is Nothing OrElse sparseAnimationSourceSizeValue.Width <= 0 OrElse
           sparseAnimationSourceSizeValue.Height <= 0 Then Return RectangleF.Empty
        Dim scaleX As Single = Me.RectangleF.Width / sparseAnimationSourceSizeValue.Width
        Dim scaleY As Single = Me.RectangleF.Height / sparseAnimationSourceSizeValue.Height
        Return New RectangleF(Me.RectangleF.Left + tile.Offset.X * scaleX,
                              Me.RectangleF.Top + tile.Offset.Y * scaleY,
                              tile.Image.Width * scaleX,
                              tile.Image.Height * scaleY)
    End Function

    Private Sub DisposeSparseAnimationFrame()
        If sparseAnimationTilesValue IsNot Nothing Then
            For Each tile As SparseAnimationTile In sparseAnimationTilesValue
                If tile IsNot Nothing AndAlso tile.Image IsNot Nothing Then tile.Image.Dispose()
            Next
            sparseAnimationTilesValue.Clear()
            sparseAnimationTilesValue = Nothing
        End If
        sparseAnimationSourceSizeValue = Size.Empty
    End Sub
    Public Property DynamicFrontLighting() As Boolean = False
    Public Property DynamicFrontShowLight() As Boolean = False
    Public Property DynamicFrontTargetSnippetID() As Integer = 0
    Public ReadOnly DynamicFrontTargetSnippetIDs As New Generic.HashSet(Of Integer)()
    Public Property DynamicFrontTargetSelectionDefined() As Boolean = False
    Public Property DynamicFrontLightField() As Image = Nothing
    Public Property DynamicLightExposure() As Integer = 100
    Public Property DynamicLightColor() As Color = Color.White
    Public Property DynamicFlasherStyle() As Integer = 1
    Public Property DynamicSaturation() As Integer = 100
    Public Property DynamicHighlightProtection() As Integer = 0
    Public Property DynamicDarkAreaLift() As Integer = 0
    Public Property DynamicTransmissionContrast() As Integer = 140
    Public Property DynamicLightTemperature() As Integer = 4000
    Public Property PreservePhysicsArtworkAspect() As Boolean = False
    Public Property PreservePhysicsArtworkArea() As Boolean = False
    Public Property HasFullResolutionSnippet() As Boolean = False
    Public Property PhysicsSelectionMaskAlpha() As Byte()
    Public Property PhysicsSelectionMaskSize() As Size = Size.Empty
    Public ReadOnly Property VisualArtworkBounds As RectangleF
        Get
            Dim bounds As RectangleF = Me.RectangleF
            If Not PreservePhysicsArtworkAspect OrElse bounds.IsEmpty OrElse Me.Width <= 0 OrElse Me.Height <= 0 Then Return bounds
            Dim scaleX As Single = bounds.Width / Me.Width
            Dim scaleY As Single = bounds.Height / Me.Height
            ' A gravity trough is authored against the full Designer canvas. If
            ' that canvas is stretched differently in X and Y at runtime, keep
            ' the round ball's transformed area instead of shrinking it to the
            ' smaller axis. Other physics artwork retains its established rule.
            Dim scale As Single = If(PreservePhysicsArtworkArea,
                                     CSng(Math.Sqrt(Math.Max(0.0F, scaleX * scaleY))),
                                     Math.Min(scaleX, scaleY))
            Dim width As Single = Me.Width * scale, height As Single = Me.Height * scale
            Dim anchorX As Single = If(PivotRotation, RotationPivotX, 0.5F)
            Dim anchorY As Single = If(PivotRotation, RotationPivotY, 0.5F)
            Return New RectangleF(bounds.Left + bounds.Width * anchorX - width * anchorX,
                                  bounds.Top + bounds.Height * anchorY - height * anchorY,
                                  width, height)
        End Get
    End Property
    Public Property SnippitRotationStopBehaviour() As eSnippitRotationStopBehaviour = eSnippitRotationStopBehaviour.SpinOff
    Public Property RotationAngle() As Single = 0.0F
    Public Property RotationDirection() As eSnippitRotationDirection = eSnippitRotationDirection.Clockwise
    Public Property AutoStartRotation() As Boolean = False
    ' True only for the new single-bitmap rotation format. Older self/mech
    ' entries still use the server's generated frame cache.
    Public Property NativeRotation() As Boolean = False
    Public Property NativeRotationSteps() As Integer = 24
    Public Property NativeRotationInterval() As Integer = 50
    Public Property PivotRotation() As Boolean = False
    Public Property PivotDownAngle() As Single = 0.0F
    Public Property PivotUpAngle() As Single = -30.0F
    Public Property PivotMoveDuration() As Integer = 80
    Public Property PivotRandomStrength As Single = 0.0F
    Public Property PivotAutomaticOscillation() As Boolean = False
    Public Property PivotPhysicsEnabled() As Boolean = False
    Public Property PivotPhysicsWeight() As Single = 1.0F
    Public Property PivotPhysicsFriction() As Single = 1.25F
    Public Property PivotPhysicsGrip() As Single = 0.5F
    Public Property PivotPhysicsResponseMode() As Integer = 0
    Public Property PivotPhysicsKnockdownAngle() As Single = 90.0F
    Public Property PivotPhysicsKnockdownDuration() As Integer = 180
    Public Property PivotPhysicsResetDelay() As Integer = 1000
    ' Knock down then reset: degrees of the bounce when it returns to rest (0 = no bounce).
    Public Property PivotPhysicsBounce() As Single = 0.0F
    ' Degrees it swings past the rest angle first (0 = none). With it, the return speeds up into the swing.
    Public Property PivotPhysicsBounceForward() As Single = 0.0F
    ' Milliseconds of the forward swing (the back hops take three times as long).
    Public Property PivotPhysicsBounceTime() As Integer = PivotPunchMath.DefaultBounceTime
    ' Optional counterweight of a free-spin physics pivot: offset of the weight
    ' from the hinge in the unrotated authored image, and gravity strength.
    Public Property PivotWeightEnabled() As Boolean = False
    Public Property PivotWeightArm() As PointF = PointF.Empty
    Public Property PivotWeightStrength() As Single = 50.0F
    Public Property PhysicsCollisionMaskAlpha() As Byte()
    Public Property PhysicsCollisionMaskSize() As Size = Size.Empty
    Public Property PhysicsCollisionContour() As PointF()
    Public Property PhysicsAngularVelocity() As Single = 0.0F
    Private pivotAutomaticActive As Boolean = False

    ' Reverse trigger: rest while the trigger is on, move up while it is off.
    Public Property PivotTriggerReverse() As Boolean = False

    ' Positions (B2S Pro only, PivotPositions attribute): a disc that turns on
    ' its pivot to one of PivotPositionCount evenly spaced positions. Trigger
    ' PivotPositionFirstID + k turning on sends it forward to position k + 1.
    ' 0 = not used, every other pivot behaves exactly as before.
    Public Property PivotPositionCount() As Integer = 0
    Public Property PivotPositionFirstID() As Integer = 0
    ' 1 = clockwise, -1 = counter-clockwise.
    Public Property PivotPositionDirection() As Integer = 1
    Private pivotPositionCurrent As Integer = 0
    Private pivotPositionAngle As Single = 0.0F
    ' Arc (PivotPositionArc="1"): the first ID sits at PivotPositionArcStart, the
    ' last at PivotPositionArcEnd, the rest evenly between; the pointer moves
    ' straight to each position, either way. False = the full-turn disc above.
    Public Property PivotPositionArc() As Boolean = False
    Public Property PivotPositionArcStart() As Single = 0.0F
    Public Property PivotPositionArcEnd() As Single = 0.0F

    ' Starts the disc at the position its artwork shows (1-based), unturned.
    Public Sub InitializePivotPositions(ByVal drawnPosition As Integer)
        If PivotPositionCount < 2 Then Return
        pivotPositionCurrent = Math.Max(0, Math.Min(PivotPositionCount - 1, drawnPosition - 1))
        pivotPositionAngle = 0.0F
        RotationAngle = 0.0F
    End Sub

    Public Sub SetPivotPositionTrigger(ByVal id As Integer, ByVal enabled As Boolean)
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(Sub() SetPivotPositionTrigger(id, enabled)))
            Return
        End If
        ' Only a trigger turning on moves the disc; off commands leave it where it is.
        If Not enabled OrElse PivotPositionCount < 2 Then Return
        Dim index As Integer = id - PivotPositionFirstID
        If index < 0 OrElse index >= PivotPositionCount Then Return
        If PivotPositionArc Then
            pivotPositionCurrent = index
            pivotPositionAngle = PivotPositionArcStart + (PivotPositionArcEnd - PivotPositionArcStart) * index / (PivotPositionCount - 1)
            SetPivotRotationTarget(pivotPositionAngle, PivotMoveDuration)
            Return
        End If
        ' Always turn forward, like a motor-driven wheel. The same position
        ' reported again does not move it.
        Dim forward As Integer = ((index - pivotPositionCurrent) Mod PivotPositionCount + PivotPositionCount) Mod PivotPositionCount
        If forward = 0 Then Return
        pivotPositionCurrent = index
        ' Keep the running angle small; whole turns look the same.
        If Math.Abs(pivotPositionAngle) >= 3600.0F Then
            Dim turns As Single = CSng(Math.Truncate(pivotPositionAngle / 360.0F)) * 360.0F
            pivotPositionAngle -= turns
            RotationAngle -= turns
        End If
        pivotPositionAngle += If(PivotPositionDirection < 0, -1.0F, 1.0F) * forward * 360.0F / PivotPositionCount
        SetPivotRotationTarget(pivotPositionAngle, PivotMoveDuration)
    End Sub

    Public Sub SetPivotTriggerState(ByVal enabled As Boolean)
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(Sub() SetPivotTriggerState(enabled)))
            Return
        End If
        If PivotTriggerReverse Then enabled = Not enabled
        If PivotAutomaticOscillation Then
            If enabled = pivotAutomaticActive Then Return
            pivotAutomaticActive = enabled
            ' Automatic pivots swing between the configured limits, but rest in
            ' the unrotated pose shown on the designer's main canvas.
            SetPivotRotationTarget(If(enabled, PivotUpAngle, 0.0F), PivotMoveDuration)
            Return
        End If
        SetPivotRotationTarget(If(enabled, PivotUpAngle, PivotDownAngle), PivotMoveDuration)
    End Sub
    Public Property RotationPivotX() As Single = 0.5F
    Public Property RotationPivotY() As Single = 0.5F
    Public Property RotationTipX() As Single = 0.9F
    Public Property RotationTipY() As Single = 0.5F

    Public Sub ConfigurePhysicsCollisionOutline(ByVal source As Image)
        PhysicsCollisionMaskAlpha = Nothing
        PhysicsCollisionMaskSize = Size.Empty
        PhysicsCollisionContour = Nothing
        If source Is Nothing OrElse Me.Width <= 0 OrElse Me.Height <= 0 Then Return

        Dim maskWidth As Integer = Math.Max(1, Math.Min(512, Me.Width))
        Dim maskHeight As Integer = Math.Max(1, Math.Min(512, Me.Height))
        Dim alpha(maskWidth * maskHeight - 1) As Byte
        Dim hasSolid As Boolean = False

        Using bitmap As New Bitmap(maskWidth, maskHeight, Imaging.PixelFormat.Format32bppArgb)
            Using graphics As Graphics = Graphics.FromImage(bitmap)
                graphics.CompositingMode = CompositingMode.SourceCopy
                graphics.CompositingQuality = CompositingQuality.HighQuality
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality
                graphics.Clear(Color.Transparent)
                graphics.DrawImage(source, New Rectangle(0, 0, maskWidth, maskHeight))
            End Using

            Dim data As Imaging.BitmapData = bitmap.LockBits(New Rectangle(0, 0, maskWidth, maskHeight),
                                                              Imaging.ImageLockMode.ReadOnly,
                                                              Imaging.PixelFormat.Format32bppArgb)
            Try
                Dim row(maskWidth * 4 - 1) As Byte
                For y As Integer = 0 To maskHeight - 1
                    Runtime.InteropServices.Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length)
                    For x As Integer = 0 To maskWidth - 1
                        Dim value As Byte = If(row(x * 4 + 3) > 0, CByte(255), CByte(0))
                        alpha(y * maskWidth + x) = value
                        If value <> 0 Then hasSolid = True
                    Next
                Next
            Finally
                bitmap.UnlockBits(data)
            End Try
        End Using

        If hasSolid Then
            PhysicsCollisionMaskAlpha = alpha
            PhysicsCollisionMaskSize = New Size(maskWidth, maskHeight)
            PhysicsCollisionContour = B2SData.BuildPhysicsContour(
                alpha, maskWidth, maskHeight, RotationPivotX, RotationPivotY)
        End If
    End Sub
    ' Zero preserves the legacy behavior where visibility follows the trigger state.
    Public Property FlasherPulseDuration() As Integer = 0
    Public Property MotionPathDuration() As Integer = 3000
    Public Property MotionPathLoop() As Boolean = False
    Public Property MotionPathSwitchID() As Integer = 0
    Public Property MotionPathStopSwitchID() As Integer = 0
    Public Property MotionPathStopLampID() As Integer = 0
    Public Property MotionPathStopSolenoidID() As Integer = 0
    Public Property MotionPathResumeSwitchID() As Integer = 0
    Public Property MotionPathResumeLampID() As Integer = 0
    Public Property MotionPathResumeSolenoidID() As Integer = 0
    Public Property MotionPathRemoveSwitchID() As Integer = 0
    Public Property MotionPathSolenoidID() As Integer = 0
    Public Property MotionPathLampID() As Integer = 0
    Public Property MotionPathB2SID() As Integer = 0
    Public Property MotionPathStopB2SID() As Integer = 0
    Public Property MotionPathResumeB2SID() As Integer = 0
    Public Property MotionPathQueueTriggers() As Boolean = False
    Public Property MotionPathRollEnabled() As Boolean = False
    Public Property MotionPathRollAngle() As Single = 0.0F
    Public Property MotionPathSequenceGroup() As String = String.Empty
    Public Property MotionPathSequenceOrder() As Integer = 0
    Public Property MotionPathDrainAll() As Boolean = False
    Public Property MotionPathGravityDrop() As Boolean = False
    Public Property MotionPathRespawnEnabled() As Boolean = False
    Public Property MotionPathRespawnPoint() As PointF = PointF.Empty
    Public Property MotionPathRespawnDuration() As Integer = 350
    Public Property MotionPathExitDuration() As Integer = 3000
    Public Property MotionPathRemoveSolenoidID() As Integer = 0
    Public Property MotionPathRemoveLampID() As Integer = 0
    Public Property MotionPathRemoveB2SID() As Integer = 0
    Public ReadOnly Property MotionPathPoints() As List(Of PointF)
        Get
            Return _motionPathPoints
        End Get
    End Property

    Friend Sub SwapMotionPathEntryRouteWith(ByVal other As B2SPictureBox)
        If other Is Nothing OrElse other Is Me Then Return

        Dim thisAuthoredRoute As New List(Of PointF)(_motionPathPoints)
        _motionPathPoints.Clear()
        _motionPathPoints.AddRange(other._motionPathPoints)
        other._motionPathPoints.Clear()
        other._motionPathPoints.AddRange(thisAuthoredRoute)

        ' Entry routes are converted to screen coordinates once and cached. A
        ' gravity-return ball must inherit the cached route for its newly assigned
        ' slot as well as the authored route, otherwise it returns to its old slot.
        Dim thisRuntimeRoute As List(Of PointF) = motionPathRuntimeEntryPoints
        motionPathRuntimeEntryPoints = other.motionPathRuntimeEntryPoints
        other.motionPathRuntimeEntryPoints = thisRuntimeRoute
    End Sub

    Public ReadOnly Property MotionPathExitPoints() As List(Of PointF)
        Get
            Return _motionPathExitPoints
        End Get
    End Property
    Public ReadOnly Property MotionPathArrivalSpeed() As Single
        Get
            Return _motionPathArrivalSpeed
        End Get
    End Property
    Public ReadOnly Property HasPersistentMotionPathSource() As Boolean
        Get
            Return motionPathSequenceSourceAnchor AndAlso _motionPathPoints.Count >= 2
        End Get
    End Property
    Public ReadOnly Property MotionPathSourceRectangle() As RectangleF
        Get
            If motionPathSourceRespawnActive Then Return motionPathSourceRespawnBounds
            If Not motionPathSourceBounds.IsEmpty Then Return motionPathSourceBounds
            Return Me.RectangleF
        End Get
    End Property
    Public ReadOnly Property VisualRotationAngle() As Single
        Get
            ' Attached to (joint): an attached pivot also turns by its parent's angle.
            ' Leads: every piece of a leading chain takes its angle from the straight lead path instead.
            Dim ownAngle As Single = RotationAngle
            If PivotLeadEnd IsNot Nothing Then
                Dim angles As Double() = PivotLeadEnd.LeadChainAngles()
                If angles IsNot Nothing AndAlso PivotLeadIndex < angles.Length Then ownAngle = CSng(angles(PivotLeadIndex))
            End If
            Return ownAngle + If(MotionPathRollEnabled, MotionPathRollAngle, 0.0F) +
                   If(PivotAttachParent IsNot Nothing, PivotAttachParent.VisualRotationAngle, 0.0F)
        End Get
    End Property

    ' Leads (PivotPunch attribute, B2S Pro only): set on the end piece of a chain of attached pivots
    ' (2, 3, 4 or more joints). Its leading point (the green reference point) travels in a straight line
    ' from its home position to the target (PivotPunchX/Y, this image's fractions) while the chain's
    ' first pivot swings from its Rest/down to its Other/up angle, and back; every joint follows it.
    Public Property PivotPunch() As Boolean = False
    Public Property PivotPunchX() As Single = 0.9F
    Public Property PivotPunchY() As Single = 0.5F
    Public Property PunchRestAngle() As Single = 0.0F
    Public Property PunchEndAngle() As Single = 0.0F
    ' On every piece of a leading chain: the end piece that leads it, and this piece's place (0 = first).
    Public Property PivotLeadEnd() As B2SPictureBox = Nothing
    Public Property PivotLeadIndex() As Integer = 0
    Public ReadOnly PivotLeadChain As New List(Of B2SPictureBox)()
    ' End piece only: each chain piece's own angle for the current swing of the first pivot.
    Public Function LeadChainAngles() As Double()
        If Not PivotPunch OrElse PivotLeadChain.Count < 2 Then Return Nothing
        Dim root As B2SPictureBox = PivotLeadChain(0)
        If root.Width <= 0 OrElse root.Height <= 0 Then Return Nothing
        Dim rootRect As RectangleF = root.RectangleF, endRect As RectangleF = Me.RectangleF
        If rootRect.Width <= 0 OrElse rootRect.Height <= 0 OrElse endRect.Width <= 0 OrElse endRect.Height <= 0 Then Return Nothing
        Dim span As Double = root.PunchEndAngle - root.PunchRestAngle
        Dim progress As Double = If(Math.Abs(span) < 0.001R, 0.0R, (root.RotationAngle - root.PunchRestAngle) / span)
        progress = Math.Max(0.0R, Math.Min(1.0R, progress))
        Dim n As Integer = PivotLeadChain.Count
        ' Authored coordinates (before the screen scaling), as the pivots turn.
        Dim scaleX As Double = rootRect.Width / root.Width, scaleY As Double = rootRect.Height / root.Height
        Dim hingeX(n) As Double, hingeY(n) As Double
        For i As Integer = 0 To n - 1
            Dim r As RectangleF = PivotLeadChain(i).RectangleF
            hingeX(i) = r.Left + r.Width * PivotLeadChain(i).RotationPivotX
            hingeY(i) = r.Top + r.Height * PivotLeadChain(i).RotationPivotY
        Next
        hingeX(n) = endRect.Left + endRect.Width * RotationTipX : hingeY(n) = endRect.Top + endRect.Height * RotationTipY
        Dim linkX(n - 1) As Double, linkY(n - 1) As Double, rest(n - 1) As Double, own(n - 1) As Double
        For i As Integer = 0 To n - 1
            linkX(i) = (hingeX(i + 1) - hingeX(i)) / scaleX : linkY(i) = (hingeY(i + 1) - hingeY(i)) / scaleY
            rest(i) = PivotLeadChain(i).PunchRestAngle
        Next
        Dim targetX As Double = (endRect.Left + endRect.Width * PivotPunchX - hingeX(0)) / scaleX
        Dim targetY As Double = (endRect.Top + endRect.Height * PivotPunchY - hingeY(0)) / scaleY
        If Not PivotPunchMath.SolveChain(linkX, linkY, rest, targetX, targetY, progress, own) Then Return Nothing
        Return own
    End Function
    ' Attached to (joint), B2S Pro only (PivotAttachTo attribute): the pivot this one rides on.
    ' Empty name = not attached; every other pivot behaves exactly as before.
    Public Property PivotAttachName() As String = String.Empty
    Public Property PivotAttachParent() As B2SPictureBox = Nothing
    Public ReadOnly PivotAttachChildren As New List(Of B2SPictureBox)()
    Private lastAttachedRedraw As Rectangle = Rectangle.Empty

    ' How far the parent's swing has moved this pivot's joint point, in screen pixels.
    ' The parent turns in authored coordinates before the screen scaling, as it is drawn.
    Public Function AttachedHingeShift() As PointF
        Dim parent As B2SPictureBox = PivotAttachParent
        If parent Is Nothing OrElse parent.Width <= 0 OrElse parent.Height <= 0 Then Return PointF.Empty
        Dim pr As RectangleF = parent.RectangleF
        Dim cr As RectangleF = Me.RectangleF
        If pr.Width <= 0 OrElse pr.Height <= 0 Then Return PointF.Empty
        Dim scaleX As Double = pr.Width / parent.Width, scaleY As Double = pr.Height / parent.Height
        Dim parentShift As PointF = parent.AttachedHingeShift()
        Dim parentHingeX As Double = pr.Left + pr.Width * parent.RotationPivotX
        Dim parentHingeY As Double = pr.Top + pr.Height * parent.RotationPivotY
        Dim hingeX As Double = cr.Left + cr.Width * RotationPivotX
        Dim hingeY As Double = cr.Top + cr.Height * RotationPivotY
        Dim dx As Double = (hingeX - parentHingeX) / scaleX, dy As Double = (hingeY - parentHingeY) / scaleY
        Dim radians As Double = parent.VisualRotationAngle * Math.PI / 180.0R
        Dim cosine As Double = Math.Cos(radians), sine As Double = Math.Sin(radians)
        Dim movedX As Double = parentHingeX + parentShift.X + (dx * cosine - dy * sine) * scaleX
        Dim movedY As Double = parentHingeY + parentShift.Y + (dx * sine + dy * cosine) * scaleY
        Return New PointF(CSng(movedX - hingeX), CSng(movedY - hingeY))
    End Function
    Public ReadOnly Property MotionPathSourceRollAngle() As Single
        Get
            Return If(MotionPathRollEnabled, _motionPathSourceRollAngle, 0.0F)
        End Get
    End Property
    Public ReadOnly Property MotionPathSourceImage() As Image
        Get
            Return If(_motionPathSourceImage, Me.BackgroundImage)
        End Get
    End Property
    Public ReadOnly Property IsMotionPathSourceSeparate() As Boolean
        Get
            If Not HasPersistentMotionPathSource OrElse Not motionPathSequenceSourceVisible Then Return False
            Dim source As RectangleF = MotionPathSourceRectangle
            Return Not Me.Visible OrElse
                   Math.Abs(source.Left - Me.RectangleF.Left) > 0.5F OrElse
                   Math.Abs(source.Top - Me.RectangleF.Top) > 0.5F OrElse
                   Math.Abs(source.Width - Me.RectangleF.Width) > 0.5F OrElse
                   Math.Abs(source.Height - Me.RectangleF.Height) > 0.5F
        End Get
    End Property
    Public Event MotionPathCompleted As EventHandler
    Public Event MotionPathLaunchSegmentCompleted As EventHandler
    Public Event MotionPathSourceRespawnCompleted As EventHandler

    Private nativeRotationTimer As Timer
    ' Remember the last external trigger state. Some controller update paths can
    ' report the same energized output more than once; treating every report as
    ' a new start resets the stopwatch and makes triggered rotation crawl.
    Private nativeRotationCommandedOn As Boolean = False
    Private nativeRotationProgress As Single = 0.0F
    Private nativeRotationClock As New Stopwatch()
    Private nativeSlowDownSteps As Double = 0.0
    Private nativeRunTillEnd As Boolean = False
    Private nativeRunToFirstStep As Boolean = False
    Private Const NativeRotationRefreshInterval As Integer = 16
    Private motionPathTimer As Timer
    Private troughCollisionTimer As Timer
    Private troughCollisionClock As New Stopwatch()
    Private troughCollisionBaseBounds As RectangleF = RectangleF.Empty
    Private troughCollisionDirection As PointF = PointF.Empty
    Private troughCollisionAmplitude As Single = 0.0F
    Private troughCollisionDelay As Integer = 0
    Private Const TroughCollisionDuration As Integer = 180
    Private motionPathSourceRespawnTimer As Timer
    Private flasherPulseTimer As Timer
    Private flasherPulseActive As Boolean = False
    Private motionPathSourceRespawnClock As New Stopwatch()
    Private pivotRotationTimer As Timer
    Private pivotRotationClock As New Stopwatch()
    Private pivotRotationStartAngle As Single
    Private pivotRotationTargetAngle As Single
    Private pivotRotationDuration As Integer = 80
    Private physicsPivotElapsed As Double
    Private physicsPivotMoving As Boolean
    Private physicsPivotNeedsRedraw As Boolean
    Private physicsResponseState As Integer
    Private physicsResponseElapsed As Double
    Private physicsResponseStartAngle As Single
    Private physicsResponseRestAngle As Single
    Friend Property PhysicsPreviousAngle As Single
    Private motionPathClock As New Stopwatch()
    Private ReadOnly _motionPathPoints As New List(Of PointF)()
    Private ReadOnly _motionPathExitPoints As New List(Of PointF)()
    Private motionPathRuntimePoints As List(Of PointF) = Nothing
    Private motionPathRuntimeEntryPoints As List(Of PointF) = Nothing
    Private motionPathRuntimeExitPoints As List(Of PointF) = Nothing
    Private motionPathStartRectangle As RectangleF
    Private motionPathSourceBounds As RectangleF = RectangleF.Empty
    Private motionPathRuntimeRespawnPoint As PointF = PointF.Empty
    Private motionPathSourceRespawnBounds As RectangleF = RectangleF.Empty
    Private motionPathSourceRespawnStartBounds As RectangleF = RectangleF.Empty
    Private motionPathSourceRespawnEndBounds As RectangleF = RectangleF.Empty
    Private motionPathSourceRespawnActive As Boolean = False
    Private _motionPathSourceRollAngle As Single = 0.0F
    Private _motionPathSourceImage As Image = Nothing
    Private motionPathSequenceSourceAnchor As Boolean = False
    Private motionPathSequenceSourceVisible As Boolean = False
    Private motionPathLaunchSegmentReported As Boolean = True
    Private motionPathLaunchSegmentProgress As Single = 1.0F
    Private motionPathRuntimePrepared As Boolean = False
    Private motionPathPaused As Boolean = False
    Private motionPathQueuedStarts As Integer = 0
    Private motionPathActiveDuration As Integer = 3000
    Private motionPathStartDelay As Integer = 0
    Private motionPathActiveLoop As Boolean = False
    Private motionPathExternalShift As Boolean = False
    Private motionPathExternalStartVelocity As PointF = PointF.Empty
    Private motionPathExternalEndVelocity As PointF = PointF.Empty
    Private motionPathExternalLastVelocity As PointF = PointF.Empty
    Private _motionPathArrivalSpeed As Single = 0.0F
    Public Sub SetNativeRotationState(ByVal enabled As Boolean)
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New Action(Of Boolean)(AddressOf SetNativeRotationState), enabled)
            Return
        End If
        If nativeRotationCommandedOn = enabled Then
            If enabled AndAlso Not nativeRotationTimer.Enabled Then StartNativeRotation()
            Return
        End If
        nativeRotationCommandedOn = enabled
        If enabled Then
            StartNativeRotation()
        Else
            StopNativeRotation()
        End If
    End Sub

    Public Sub SetNativeMechPosition(ByVal position As Integer)
        If Not NativeRotation OrElse PictureBoxType <> ePictureBoxType.MechRotatingImage Then Return
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New Action(Of Integer)(AddressOf SetNativeMechPosition), position)
            Return
        End If

        nativeRotationTimer.Stop()
        ' VPinMAME mech callbacks report an absolute mechanical angle. Do not
        ' reinterpret that degree value as an index into the Designer's legacy
        ' frame count (for example, Mod 16); doing so makes the artwork jump
        ' around the wheel and land on the wrong award.
        Dim normalizedPosition As Integer = position Mod 360
        If normalizedPosition < 0 Then normalizedPosition += 360
        Dim angle As Single = CSng(normalizedPosition)
        ' A mechanical position identifies a wheel segment, while the source
        ' artwork starts on the segment boundary. Move the artwork back by half
        ' one configured position so the selected segment is centered beneath
        ' the fixed pointer. For a 16-position wheel this is 11.25 degrees.
        Dim alignmentOffset As Single = 180.0F / Math.Max(2, NativeRotationSteps)
        Dim directedAngle As Single = If(RotationDirection = eSnippitRotationDirection.AntiClockwise, -angle, angle)
        RotationAngle = directedAngle - alignmentOffset
        Me.Visible = True
        InvalidateNativeRotation()
    End Sub

    Public Sub StartNativeRotation()
        If Not NativeRotation Then Return
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(AddressOf StartNativeRotation))
            Return
        End If

        nativeRotationCommandedOn = True
        ' A renewed ON command cancels any stop that was requested while the
        ' timer was still running. The trigger state, not the pending stop,
        ' owns playback while the ROM output remains energized.
        nativeSlowDownSteps = 0.0
        nativeRunTillEnd = False
        nativeRunToFirstStep = False
        If nativeRotationTimer.Enabled Then Return

        NativeRotationSteps = Math.Max(2, Math.Min(360, NativeRotationSteps))
        NativeRotationInterval = Math.Max(10, Math.Min(500, NativeRotationInterval))
        nativeRotationTimer.Stop()
        ' The authored interval controls angular speed. Repaint independently at
        ' display cadence so one source image rotates smoothly without building
        ' or swapping a cache of duplicate bitmaps.
        nativeRotationTimer.Interval = NativeRotationRefreshInterval
        nativeRotationClock.Restart()
        Me.Visible = True
        InvalidateNativeRotation()
        nativeRotationTimer.Start()
    End Sub

    Public Sub StopNativeRotation()
        If Not NativeRotation Then Return
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(AddressOf StopNativeRotation))
            Return
        End If
        nativeRotationCommandedOn = False
        If Not nativeRotationTimer.Enabled Then Return

        Select Case SnippitRotationStopBehaviour
            Case eSnippitRotationStopBehaviour.SpinOff
                nativeSlowDownSteps = 1.0
            Case eSnippitRotationStopBehaviour.RunAnimationTillEnd
                nativeRunTillEnd = True
            Case eSnippitRotationStopBehaviour.RunAnimationToFirstStep
                nativeRunToFirstStep = True
            Case Else
                nativeRotationTimer.Stop()
                nativeRotationClock.Reset()
        End Select
    End Sub

    Private Sub NativeRotationTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)
        Dim stepAngle As Single = 360.0F / Math.Max(4, NativeRotationSteps)
        Dim elapsedMilliseconds As Double = nativeRotationClock.Elapsed.TotalMilliseconds
        nativeRotationClock.Restart()
        Dim speedFactor As Double = 1.0
        Dim slowDownTickCount As Integer = 0
        If nativeSlowDownSteps > 0.0 Then
            ' Express slowdown progress in authored intervals so changing only
            ' the repaint cadence preserves the existing Spin Off duration.
            slowDownTickCount = 25 + CInt(Math.Ceiling(900.0 / Math.Max(1, NativeRotationInterval)))
            speedFactor = Math.Max(0.0, 1.0 - CDbl(nativeSlowDownSteps - 1) / Math.Max(1, slowDownTickCount))
        End If
        Dim nextProgress As Single = nativeRotationProgress + CSng(stepAngle * elapsedMilliseconds / Math.Max(1, NativeRotationInterval) * speedFactor)
        Dim completedRotation As Boolean = (nextProgress >= 360.0F)
        nativeRotationProgress = nextProgress Mod 360.0F

        RotationAngle = If(RotationDirection = eSnippitRotationDirection.AntiClockwise, -nativeRotationProgress, nativeRotationProgress)
        Me.Visible = True
        InvalidateNativeRotation()

        If nativeSlowDownSteps > 0.0 Then
            nativeSlowDownSteps += elapsedMilliseconds / Math.Max(1, NativeRotationInterval)
            If nativeSlowDownSteps >= slowDownTickCount + 1.0 Then
                nativeRotationTimer.Stop()
                nativeRotationClock.Reset()
                nativeSlowDownSteps = 0.0
            End If
        ElseIf nativeRunTillEnd AndAlso completedRotation Then
            nativeRunTillEnd = False
            nativeRotationTimer.Stop()
            nativeRotationClock.Reset()
        ElseIf nativeRunToFirstStep AndAlso completedRotation Then
            nativeRunToFirstStep = False
            RotationAngle = 0.0F
            nativeRotationTimer.Stop()
            nativeRotationClock.Reset()
            InvalidateNativeRotation()
        End If
    End Sub

    Private Sub InvalidateNativeRotation()
        If Me.Parent Is Nothing Then Return
        If PivotRotation Then
            Dim pivotX As Single = Me.RectangleF.Left + Me.RectangleF.Width * RotationPivotX
            Dim pivotY As Single = Me.RectangleF.Top + Me.RectangleF.Height * RotationPivotY
            Dim leftDistance As Single = Me.RectangleF.Width * RotationPivotX
            Dim rightDistance As Single = Me.RectangleF.Width * (1.0F - RotationPivotX)
            Dim topDistance As Single = Me.RectangleF.Height * RotationPivotY
            Dim bottomDistance As Single = Me.RectangleF.Height * (1.0F - RotationPivotY)
            Dim radius As Single = CSng(Math.Sqrt(Math.Max(leftDistance, rightDistance) ^ 2 + Math.Max(topDistance, bottomDistance) ^ 2)) + 8.0F
            If PivotAutomaticOscillation AndAlso Me.Width > 0 AndAlso Me.Height > 0 Then
                ' This pivot rotates in authored coordinates before the unequal
                ' screen scales. Its repaint radius must contain that larger arc.
                Dim authoredX As Single = Me.Width * Math.Max(RotationPivotX, 1.0F - RotationPivotX)
                Dim authoredY As Single = Me.Height * Math.Max(RotationPivotY, 1.0F - RotationPivotY)
                Dim largestScale As Single = Math.Max(Me.RectangleF.Width / Me.Width,
                                                      Me.RectangleF.Height / Me.Height)
                radius = CSng(Math.Sqrt(authoredX * authoredX + authoredY * authoredY)) * largestScale + 8.0F
            End If
            If PivotAttachParent IsNot Nothing Then
                ' Attached: the joint moves with the parent, so redraw around where it is now.
                Dim shift As PointF = AttachedHingeShift()
                pivotX += shift.X : pivotY += shift.Y
            End If
            Dim redrawBounds As Rectangle = Rectangle.Ceiling(New RectangleF(pivotX - radius, pivotY - radius, radius * 2.0F, radius * 2.0F))
            If PivotAttachParent IsNot Nothing Then
                ' ...and where it was last time, so the old pose is cleared.
                Dim current As Rectangle = redrawBounds
                If Not lastAttachedRedraw.IsEmpty Then redrawBounds = Rectangle.Union(redrawBounds, lastAttachedRedraw)
                lastAttachedRedraw = current
            End If
            Me.Parent.Invalidate(redrawBounds)
            ' Pivot strokes are brief and expose transparent pixels outside the
            ' source rectangle. Finish this local composite before the next
            ' timer angle so intermediate frames cannot retain a clipped edge.
            Me.Parent.Update()
            ' Pivots attached to this one move with it.
            For Each child As B2SPictureBox In PivotAttachChildren
                child.InvalidateNativeRotation()
            Next
        Else
            Me.Parent.Invalidate(Rectangle.Round(Me.RectangleF))
        End If
    End Sub

    Public Sub StartMotionPath()
        StartMotionPathCore(False, False)
    End Sub

    Friend Sub StartMotionPathFromCurrentPosition()
        StartMotionPathCore(False, True)
    End Sub

    Public Sub SetMotionPathSequenceSourceAnchor(ByVal enabled As Boolean)
        If motionPathSequenceSourceAnchor = enabled Then Return
        Dim oldSource As Rectangle = MotionPathPaintBounds(MotionPathSourceRectangle, MotionPathSourceRollAngle)
        motionPathSequenceSourceAnchor = enabled
        motionPathSequenceSourceVisible = enabled
        If Not enabled Then
            StopMotionPathSourceRespawn()
            motionPathSourceBounds = RectangleF.Empty
            _motionPathSourceImage = Nothing
        End If
        If Me.Parent IsNot Nothing AndAlso Not oldSource.IsEmpty Then Me.Parent.Invalidate(oldSource)
    End Sub

    Public Sub SetMotionPathSequenceSourceImage(ByVal image As Image)
        If Object.ReferenceEquals(_motionPathSourceImage, image) Then Return
        Dim dirty As Rectangle = MotionPathPaintBounds(MotionPathSourceRectangle, MotionPathSourceRollAngle)
        _motionPathSourceImage = image
        If Me.Parent IsNot Nothing AndAlso Not dirty.IsEmpty Then
            dirty.Inflate(2, 2)
            Me.Parent.Invalidate(dirty)
        End If
    End Sub

    Public Sub SetMotionPathSequenceSourceVisible(ByVal visible As Boolean)
        If Not motionPathSequenceSourceAnchor OrElse motionPathSequenceSourceVisible = visible Then Return
        Dim oldSource As Rectangle = MotionPathPaintBounds(MotionPathSourceRectangle, MotionPathSourceRollAngle)
        If Not visible Then StopMotionPathSourceRespawn()
        motionPathSequenceSourceVisible = visible
        If Me.Parent IsNot Nothing Then
            Dim dirty As Rectangle = Rectangle.Union(oldSource, MotionPathPaintBounds(MotionPathSourceRectangle, MotionPathSourceRollAngle))
            dirty.Inflate(2, 2)
            Me.Parent.Invalidate(dirty)
        End If
    End Sub

    Public Function StartMotionPathSequenceSourceRespawn() As Boolean
        If Not motionPathSequenceSourceAnchor OrElse Not MotionPathRespawnEnabled OrElse
           Not motionPathRuntimePrepared OrElse motionPathSourceBounds.IsEmpty OrElse Me.Parent Is Nothing Then Return False

        Dim width As Single = motionPathSourceBounds.Width
        Dim height As Single = motionPathSourceBounds.Height
        Dim startBounds As New RectangleF(motionPathRuntimeRespawnPoint.X - width / 2.0F,
                                          motionPathRuntimeRespawnPoint.Y - height / 2.0F,
                                          width, height)
        If Math.Abs(startBounds.Left - motionPathSourceBounds.Left) < 0.5F AndAlso
           Math.Abs(startBounds.Top - motionPathSourceBounds.Top) < 0.5F Then Return False

        StopMotionPathSourceRespawn()
        motionPathSourceRespawnStartBounds = startBounds
        motionPathSourceRespawnEndBounds = motionPathSourceBounds
        motionPathSourceRespawnBounds = startBounds
        motionPathSourceRespawnActive = True
        motionPathSequenceSourceVisible = True
        Dim dirty As Rectangle = Rectangle.Union(MotionPathPaintBounds(startBounds, MotionPathSourceRollAngle),
                                                 MotionPathPaintBounds(motionPathSourceBounds, MotionPathSourceRollAngle))
        dirty.Inflate(2, 2)
        Me.Parent.Invalidate(dirty)
        motionPathSourceRespawnClock.Restart()
        motionPathSourceRespawnTimer.Start()
        Return True
    End Function

    Private Sub StopMotionPathSourceRespawn()
        If motionPathSourceRespawnTimer IsNot Nothing Then motionPathSourceRespawnTimer.Stop()
        motionPathSourceRespawnClock.Reset()
        motionPathSourceRespawnActive = False
        motionPathSourceRespawnBounds = RectangleF.Empty
    End Sub

    Private Sub MotionPathSourceRespawnTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)
        If Not motionPathSourceRespawnActive OrElse Me.Parent Is Nothing Then
            StopMotionPathSourceRespawn()
            Return
        End If
        Dim duration As Integer = Math.Max(50, Math.Min(5000, MotionPathRespawnDuration))
        Dim progress As Single = CSng(Math.Min(1.0, motionPathSourceRespawnClock.Elapsed.TotalMilliseconds / duration))
        Dim eased As Single = 1.0F - CSng(Math.Pow(1.0F - progress, 3.0F))
        Dim oldVisualBounds As Rectangle = MotionPathPaintBounds(motionPathSourceRespawnBounds, _motionPathSourceRollAngle)
        Dim nextBounds As New RectangleF(
            motionPathSourceRespawnStartBounds.Left + (motionPathSourceRespawnEndBounds.Left - motionPathSourceRespawnStartBounds.Left) * eased,
            motionPathSourceRespawnStartBounds.Top + (motionPathSourceRespawnEndBounds.Top - motionPathSourceRespawnStartBounds.Top) * eased,
            motionPathSourceRespawnEndBounds.Width,
            motionPathSourceRespawnEndBounds.Height)
        AdvanceMotionPathRoll(RectangleCenter(motionPathSourceRespawnBounds), RectangleCenter(nextBounds),
                              motionPathSourceRespawnEndBounds.Size, _motionPathSourceRollAngle)
        motionPathSourceRespawnBounds = nextBounds
        Dim dirty As Rectangle = Rectangle.Union(oldVisualBounds, MotionPathPaintBounds(motionPathSourceRespawnBounds, _motionPathSourceRollAngle))
        dirty.Inflate(2, 2)
        Me.Parent.Invalidate(dirty)
        If progress >= 1.0F Then
            motionPathSourceRespawnBounds = motionPathSourceRespawnEndBounds
            motionPathSourceRespawnTimer.Stop()
            motionPathSourceRespawnClock.Reset()
            motionPathSourceRespawnActive = False
            RaiseEvent MotionPathSourceRespawnCompleted(Me, EventArgs.Empty)
        End If
    End Sub

    Public Sub SetPivotRotationTarget(ByVal targetAngle As Single, ByVal duration As Integer)
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(Sub() SetPivotRotationTarget(targetAngle, duration)))
            Return
        End If
        Dim physicsDriven As Boolean = B2SData.IsPhysicsPivot(Me)
        If physicsDriven Then B2SData.SynchronizePhysics()
        pivotRotationTimer.Stop()
        pivotRotationClock.Reset()
        PhysicsAngularVelocity = 0.0F
        pivotRotationStartAngle = RotationAngle
        pivotRotationTargetAngle = targetAngle
        pivotRotationDuration = Math.Max(10, Math.Min(If(PivotAutomaticOscillation, 5000, 1000), duration))
        PivotRotation = True
        NativeRotation = True
        Me.Visible = True
        physicsPivotElapsed = 0.0R
        physicsPivotMoving = physicsDriven
        If Not physicsDriven Then
            pivotRotationClock.Start()
            pivotRotationTimer.Start()
            InvalidateNativeRotation()
        Else
            physicsPivotNeedsRedraw = True
        End If
    End Sub

    Friend Sub AdvancePhysicsPivot(ByVal elapsed As Double)
        PhysicsPreviousAngle = RotationAngle
        If PivotPhysicsEnabled AndAlso PivotPhysicsResponseMode > 0 Then
            AdvancePivotPhysicsResponse(elapsed)
            PhysicsAngularVelocity = If(elapsed > 0.0R, CSng((RotationAngle - PhysicsPreviousAngle) / elapsed), 0.0F)
            Return
        End If
        If physicsPivotMoving Then
            physicsPivotElapsed += elapsed * 1000.0R
            Dim progress As Single = CSng(Math.Min(1.0R, physicsPivotElapsed / pivotRotationDuration))
            Dim eased As Single = progress * progress * (3.0F - 2.0F * progress)
            RotationAngle = pivotRotationStartAngle + (pivotRotationTargetAngle - pivotRotationStartAngle) * eased
            If progress >= 1.0F Then
                RotationAngle = pivotRotationTargetAngle
                physicsPivotMoving = False
                If PivotAutomaticOscillation AndAlso pivotAutomaticActive Then
                    SetPivotRotationTarget(If(Math.Abs(pivotRotationTargetAngle - PivotUpAngle) < 0.01F,
                                              PivotDownAngle, PivotUpAngle), PivotMoveDuration)
                End If
            End If
            physicsPivotNeedsRedraw = True
            Return
        End If
        If PivotPhysicsEnabled AndAlso PivotWeightEnabled Then
            Dim weightedAngle As Single = RotationAngle
            Dim weightedVelocity As Single = PhysicsAngularVelocity
            If B2SData.AdvanceWeightedPivot(weightedAngle, weightedVelocity, elapsed, PivotWeightArm.X, PivotWeightArm.Y,
                                            PivotWeightStrength, PivotPhysicsFriction) Then
                RotationAngle = weightedAngle
                physicsPivotNeedsRedraw = True
            End If
            PhysicsAngularVelocity = weightedVelocity
            Return
        End If
        If Not PivotPhysicsEnabled OrElse elapsed <= 0.0R OrElse Math.Abs(PhysicsAngularVelocity) < 0.0001F Then Return
        RotationAngle = CSng((RotationAngle + PhysicsAngularVelocity * elapsed) Mod 360.0R)
        Dim damping As Double = Math.Exp(-Math.Max(0.0F, PivotPhysicsFriction) * elapsed)
        PhysicsAngularVelocity = CSng(PhysicsAngularVelocity * damping)
        If Math.Abs(PhysicsAngularVelocity) < 0.01F Then PhysicsAngularVelocity = 0.0F
        physicsPivotNeedsRedraw = True
    End Sub

    Public Sub ApplyPivotPhysicsAngularImpulse(ByVal deltaDegreesPerSecond As Single)
        If Not PivotPhysicsEnabled OrElse Single.IsNaN(deltaDegreesPerSecond) OrElse Single.IsInfinity(deltaDegreesPerSecond) Then Return
        pivotRotationTimer.Stop()
        pivotRotationClock.Reset()
        physicsPivotMoving = False
        If PivotPhysicsResponseMode > 0 Then
            If physicsResponseState <> 0 Then Return
            PhysicsAngularVelocity = 0.0F
            physicsResponseRestAngle = RotationAngle
            physicsResponseStartAngle = RotationAngle
            physicsResponseElapsed = 0.0R
            physicsResponseState = 1
            PivotRotation = True
            NativeRotation = True
            Me.Visible = True
            physicsPivotNeedsRedraw = True
            Return
        End If
        PhysicsAngularVelocity = Math.Max(-2160.0F, Math.Min(2160.0F, PhysicsAngularVelocity + deltaDegreesPerSecond))
        PivotRotation = True
        NativeRotation = True
        Me.Visible = True
        physicsPivotNeedsRedraw = True
    End Sub

    Private Sub AdvancePivotPhysicsResponse(ByVal elapsed As Double)
        If elapsed <= 0.0R OrElse physicsResponseState = 0 OrElse physicsResponseState = 2 Then Return
        physicsResponseElapsed += elapsed * 1000.0R
        If physicsResponseState = 1 Then
            Dim duration As Double = Math.Max(10, Math.Min(5000, PivotPhysicsKnockdownDuration))
            Dim progress As Single = CSng(Math.Min(1.0R, physicsResponseElapsed / duration))
            Dim eased As Single = progress * progress * (3.0F - 2.0F * progress)
            RotationAngle = physicsResponseStartAngle + (PivotPhysicsKnockdownAngle - physicsResponseStartAngle) * eased
            If progress >= 1.0F Then
                RotationAngle = PivotPhysicsKnockdownAngle
                physicsResponseElapsed = 0.0R
                physicsResponseState = If(PivotPhysicsResponseMode = 2, 3, 2)
            End If
            physicsPivotNeedsRedraw = True
            Return
        End If
        If physicsResponseState = 3 Then
            If physicsResponseElapsed < Math.Max(0, Math.Min(30000, PivotPhysicsResetDelay)) Then Return
            physicsResponseStartAngle = RotationAngle
            physicsResponseElapsed = 0.0R
            physicsResponseState = 4
        End If
        If physicsResponseState = 4 Then
            Dim duration As Double = Math.Max(10, Math.Min(5000, PivotPhysicsKnockdownDuration))
            Dim progress As Single = CSng(Math.Min(1.0R, physicsResponseElapsed / duration))
            Dim eased As Single = If(PivotPhysicsBounceForward > 0.0F, progress * progress, progress * progress * (3.0F - 2.0F * progress))
            RotationAngle = physicsResponseStartAngle + (physicsResponseRestAngle - physicsResponseStartAngle) * eased
            If progress >= 1.0F Then
                RotationAngle = physicsResponseRestAngle
                physicsResponseElapsed = 0.0R
                physicsResponseState = If(PivotPhysicsBounce > 0.0F OrElse PivotPhysicsBounceForward > 0.0F, 5, 0)
            End If
            physicsPivotNeedsRedraw = True
            Return
        End If
        If physicsResponseState = 5 Then
            RotationAngle = physicsResponseRestAngle + PivotPunchMath.ReturnBounceOffset(physicsResponseElapsed, PivotPhysicsKnockdownAngle, physicsResponseRestAngle, PivotPhysicsBounce, PivotPhysicsBounceForward, PivotPhysicsBounceTime)
            If physicsResponseElapsed >= PivotPunchMath.ReturnBounceTime(PivotPhysicsBounce, PivotPhysicsBounceForward, PivotPhysicsBounceTime) Then
                RotationAngle = physicsResponseRestAngle
                physicsResponseElapsed = 0.0R
                physicsResponseState = 0
            End If
            physicsPivotNeedsRedraw = True
        End If
    End Sub

    Friend Sub PresentPhysicsPivot()
        If Not physicsPivotNeedsRedraw Then Return
        physicsPivotNeedsRedraw = False
        InvalidateNativeRotation()
    End Sub

    Private Sub PivotRotationTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)
        Dim progress As Single = CSng(Math.Min(1.0, pivotRotationClock.Elapsed.TotalMilliseconds / pivotRotationDuration))
        Dim eased As Single = progress * progress * (3.0F - 2.0F * progress)
        RotationAngle = pivotRotationStartAngle + (pivotRotationTargetAngle - pivotRotationStartAngle) * eased
        InvalidateNativeRotation()
        If progress >= 1.0F Then
            pivotRotationTimer.Stop()
            pivotRotationClock.Reset()
            RotationAngle = pivotRotationTargetAngle
            If PivotAutomaticOscillation AndAlso pivotAutomaticActive Then
                SetPivotRotationTarget(If(Math.Abs(pivotRotationTargetAngle - PivotUpAngle) < 0.01F,
                                          PivotDownAngle, PivotUpAngle), PivotMoveDuration)
            End If
        End If
    End Sub

    Public Sub StartMotionPathExit()
        StartMotionPathCore(True, False)
    End Sub

    Friend Function MotionPathExitRuntimeRoute() As List(Of PointF)
        Dim route As New List(Of PointF)()
        If _motionPathExitPoints Is Nothing OrElse _motionPathExitPoints.Count < 2 Then Return route
        Dim startCenter As PointF = MotionPathCenter
        Dim authoredStart As PointF = _motionPathExitPoints(0)
        Dim scaleX As Single = If(Me.Width > 0, Me.RectangleF.Width / Me.Width, 1.0F)
        Dim scaleY As Single = If(Me.Height > 0, Me.RectangleF.Height / Me.Height, 1.0F)
        route.Add(startCenter)
        For index As Integer = 1 To _motionPathExitPoints.Count - 1
            route.Add(New PointF(startCenter.X + (_motionPathExitPoints(index).X - authoredStart.X) * scaleX,
                                 startCenter.Y + (_motionPathExitPoints(index).Y - authoredStart.Y) * scaleY))
        Next
        Return route
    End Function

    Friend Sub StartMotionPathDrainAll(ByVal runtimeRoute As List(Of PointF), ByVal duration As Integer)
        If runtimeRoute Is Nothing OrElse runtimeRoute.Count < 2 OrElse Me.Parent Is Nothing Then Return
        If Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Dim routeCopy As New List(Of PointF)(runtimeRoute)
            Me.Parent.BeginInvoke(New MethodInvoker(Sub() StartMotionPathDrainAll(routeCopy, duration)))
            Return
        End If
        StopTroughCollisionImpulse(True)
        motionPathTimer.Stop()
        motionPathClock.Reset()
        motionPathPaused = False
        motionPathExternalShift = False
        motionPathStartRectangle = Me.RectangleF
        motionPathRuntimePoints = New List(Of PointF)(runtimeRoute)
        motionPathActiveDuration = Math.Max(250, Math.Min(30000, duration))
        motionPathStartDelay = 0
        motionPathActiveLoop = False
        motionPathLaunchSegmentReported = True
        SetMotionPathCenter(motionPathRuntimePoints(0))
        Me.Visible = True
        motionPathClock.Start()
        motionPathTimer.Start()
    End Sub

    Public ReadOnly Property MotionPathCenter() As PointF
        Get
            Return New PointF(Me.RectangleF.Left + Me.RectangleF.Width / 2.0F,
                              Me.RectangleF.Top + Me.RectangleF.Height / 2.0F)
        End Get
    End Property

    Public Sub SetMotionPathPosition(ByVal center As PointF, Optional ByVal advanceRoll As Boolean = False)
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(Sub() SetMotionPathPosition(center, advanceRoll)))
            Return
        End If
        StopTroughCollisionImpulse(True)
        ' Slot normalization is authoritative. A survivor shift and the exit
        ' path can finish on adjacent timer ticks; cancel the survivor timer so
        ' it cannot move the normalized object back onto an occupied slot.
        motionPathTimer.Stop()
        motionPathClock.Reset()
        motionPathPaused = False
        motionPathActiveLoop = False
        motionPathStartDelay = 0
        motionPathLaunchSegmentReported = True
        motionPathStartRectangle = Me.RectangleF
        SetMotionPathCenter(center, advanceRoll)
    End Sub

    Public Sub StartMotionPathShift(ByVal target As PointF, ByVal duration As Integer,
                                    Optional ByVal delayMilliseconds As Integer = 0)
        If Me.Parent Is Nothing Then Return
        If Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(Sub() StartMotionPathShift(target, duration, delayMilliseconds)))
            Return
        End If
        StopTroughCollisionImpulse(True)
        motionPathTimer.Stop()
        motionPathClock.Reset()
        motionPathPaused = False
        motionPathExternalShift = False
        motionPathLaunchSegmentReported = True
        motionPathStartRectangle = Me.RectangleF
        motionPathRuntimePoints = New List(Of PointF) From {MotionPathCenter, target}
        motionPathActiveDuration = Math.Max(250, Math.Min(30000, duration))
        motionPathStartDelay = Math.Max(0, delayMilliseconds)
        motionPathActiveLoop = False
        Me.Visible = True
        motionPathClock.Start()
        motionPathTimer.Start()
    End Sub

    Public Sub StartExternalGridShift(ByVal target As PointF, ByVal duration As Integer, Optional ByVal lookAhead As Nullable(Of PointF) = Nothing)
        If Me.Parent Is Nothing Then Return
        If Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(Sub() StartExternalGridShift(target, duration, lookAhead)))
            Return
        End If
        Dim startCenter As PointF = MotionPathCenter
        Dim startVelocity As PointF = motionPathExternalLastVelocity
        If motionPathExternalShift AndAlso motionPathTimer.Enabled AndAlso motionPathRuntimePoints IsNot Nothing AndAlso motionPathRuntimePoints.Count >= 2 Then
            Dim oldProgress As Single = CSng(Math.Min(1.0, motionPathClock.Elapsed.TotalMilliseconds / Math.Max(1, motionPathActiveDuration)))
            startCenter = ExternalGridPoint(oldProgress)
            startVelocity = ExternalGridVelocity(oldProgress)
            SetMotionPathCenter(startCenter, True)
        End If
        motionPathTimer.Stop()
        motionPathClock.Reset()
        motionPathPaused = False
        motionPathLaunchSegmentReported = True
        motionPathStartRectangle = Me.RectangleF
        motionPathRuntimePoints = New List(Of PointF) From {startCenter, target}
        motionPathActiveDuration = Math.Max(10, Math.Min(1000, duration))
        motionPathStartDelay = 0
        motionPathActiveLoop = False
        motionPathExternalShift = True
        motionPathExternalStartVelocity = LimitExternalGridVelocity(startVelocity, startCenter, target, motionPathActiveDuration)
        Dim nextPoint As PointF = If(lookAhead.HasValue, lookAhead.Value, target)
        motionPathExternalEndVelocity = New PointF((nextPoint.X - target.X) / motionPathActiveDuration,
                                                    (nextPoint.Y - target.Y) / motionPathActiveDuration)
        motionPathExternalLastVelocity = motionPathExternalStartVelocity
        Me.Visible = True
        motionPathClock.Start()
        motionPathTimer.Start()
    End Sub

    Private Sub StartMotionPathCore(ByVal useExitPath As Boolean, ByVal startFromCurrentPosition As Boolean)
        Dim sourcePoints As List(Of PointF) = If(useExitPath, _motionPathExitPoints, _motionPathPoints)
        If sourcePoints.Count < 2 OrElse Me.Parent Is Nothing Then Return
        If Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            If useExitPath Then
                Me.Parent.BeginInvoke(New MethodInvoker(AddressOf StartMotionPathExit))
            ElseIf startFromCurrentPosition Then
                Me.Parent.BeginInvoke(New MethodInvoker(AddressOf StartMotionPathFromCurrentPosition))
            Else
                Me.Parent.BeginInvoke(New MethodInvoker(AddressOf StartMotionPath))
            End If
            Return
        End If

        If Not useExitPath AndAlso MotionPathQueueTriggers AndAlso (motionPathTimer.Enabled OrElse motionPathPaused) Then
            motionPathQueuedStarts = Math.Min(32, motionPathQueuedStarts + 1)
            Return
        End If

        StopTroughCollisionImpulse(True)
        motionPathTimer.Stop()
        motionPathClock.Reset()
        motionPathPaused = False
        motionPathExternalShift = False
        motionPathActiveDuration = Math.Max(250, Math.Min(30000, If(useExitPath, MotionPathExitDuration, MotionPathDuration)))
        motionPathStartDelay = 0
        motionPathActiveLoop = Not useExitPath AndAlso MotionPathLoop
        If Not motionPathRuntimePrepared Then
            motionPathStartRectangle = Me.RectangleF
            If motionPathSequenceSourceAnchor AndAlso motionPathSourceBounds.IsEmpty Then
                ' Sequence member 1 is also the authored source artwork. Preserve
                ' its final screen-scaled start rectangle before that control moves.
                motionPathSourceBounds = motionPathStartRectangle
            End If
            Dim originalWidth As Single = Math.Max(1.0F, Me.Width)
            Dim originalHeight As Single = Math.Max(1.0F, Me.Height)
            Dim scaleX As Single = motionPathStartRectangle.Width / originalWidth
            Dim scaleY As Single = motionPathStartRectangle.Height / originalHeight
            Dim originalCenter As New PointF(Me.Left + originalWidth / 2.0F, Me.Top + originalHeight / 2.0F)
            Dim runtimeCenter As New PointF(motionPathStartRectangle.Left + motionPathStartRectangle.Width / 2.0F,
                                            motionPathStartRectangle.Top + motionPathStartRectangle.Height / 2.0F)
            motionPathRuntimeEntryPoints = New List(Of PointF)(_motionPathPoints.Count)
            For Each point As PointF In _motionPathPoints
                motionPathRuntimeEntryPoints.Add(New PointF(runtimeCenter.X + (point.X - originalCenter.X) * scaleX,
                                                              runtimeCenter.Y + (point.Y - originalCenter.Y) * scaleY))
            Next
            motionPathRuntimeExitPoints = New List(Of PointF)(_motionPathExitPoints.Count)
            For Each point As PointF In _motionPathExitPoints
                motionPathRuntimeExitPoints.Add(New PointF(runtimeCenter.X + (point.X - originalCenter.X) * scaleX,
                                                             runtimeCenter.Y + (point.Y - originalCenter.Y) * scaleY))
            Next
            motionPathRuntimeRespawnPoint = New PointF(runtimeCenter.X + (MotionPathRespawnPoint.X - originalCenter.X) * scaleX,
                                                       runtimeCenter.Y + (MotionPathRespawnPoint.Y - originalCenter.Y) * scaleY)
            motionPathRuntimePrepared = True
        End If
        motionPathRuntimePoints = If(useExitPath, motionPathRuntimeExitPoints, motionPathRuntimeEntryPoints)
        If Not useExitPath AndAlso startFromCurrentPosition Then
            Dim routeFromCurrentPosition As New List(Of PointF) From {MotionPathCenter}
            For Each point As PointF In motionPathRuntimeEntryPoints
                Dim previous As PointF = routeFromCurrentPosition(routeFromCurrentPosition.Count - 1)
                Dim dx As Single = point.X - previous.X
                Dim dy As Single = point.Y - previous.Y
                If dx * dx + dy * dy > 0.0001F Then routeFromCurrentPosition.Add(point)
            Next
            motionPathRuntimePoints = routeFromCurrentPosition
        End If
        If Not useExitPath Then
            _motionPathArrivalSpeed = CSng(MotionPathLength(motionPathRuntimePoints) / Math.Max(1, motionPathActiveDuration))
        End If
        motionPathLaunchSegmentReported = useExitPath
        motionPathLaunchSegmentProgress = If(useExitPath, 1.0F, FirstMotionPathSegmentCompletion(motionPathRuntimePoints))
        SetMotionPathCenter(motionPathRuntimePoints(0))
        Me.Visible = True
        motionPathClock.Start()
        motionPathTimer.Start()
    End Sub

    Public Sub StartTroughCollisionImpulse(ByVal direction As PointF, ByVal amplitude As Single,
                                            Optional ByVal delayMilliseconds As Integer = 0)
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(Sub() StartTroughCollisionImpulse(direction, amplitude, delayMilliseconds)))
            Return
        End If
        StopTroughCollisionImpulse(True)
        Dim length As Double = Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y)
        If length <= 0.001R OrElse amplitude <= 0.0F Then Return
        troughCollisionBaseBounds = Me.RectangleF
        troughCollisionDirection = New PointF(CSng(direction.X / length), CSng(direction.Y / length))
        troughCollisionAmplitude = amplitude
        troughCollisionDelay = Math.Max(0, delayMilliseconds)
        troughCollisionClock.Restart()
        troughCollisionTimer.Start()
    End Sub

    Private Sub TroughCollisionTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)
        Dim elapsed As Double = troughCollisionClock.Elapsed.TotalMilliseconds
        If elapsed < troughCollisionDelay Then Return
        Dim progress As Single = CSng((elapsed - troughCollisionDelay) / TroughCollisionDuration)
        If progress >= 1.0F Then
            StopTroughCollisionImpulse(True)
            Return
        End If
        Dim offset As Single = CSng(troughCollisionAmplitude * Math.Sin(Math.PI * progress) * Math.Exp(-1.2R * progress))
        Dim baseCenter As PointF = RectangleCenter(troughCollisionBaseBounds)
        SetTroughCollisionCenter(New PointF(baseCenter.X + troughCollisionDirection.X * offset,
                                            baseCenter.Y + troughCollisionDirection.Y * offset))
    End Sub

    Private Sub StopTroughCollisionImpulse(ByVal restorePosition As Boolean)
        If troughCollisionTimer IsNot Nothing Then troughCollisionTimer.Stop()
        troughCollisionClock.Reset()
        If restorePosition AndAlso Not troughCollisionBaseBounds.IsEmpty Then
            Dim oldBounds As Rectangle = MotionPathPaintBounds(Me.RectangleF, VisualRotationAngle)
            Me.RectangleF = troughCollisionBaseBounds
            If Me.Parent IsNot Nothing Then
                Dim dirty As Rectangle = Rectangle.Union(oldBounds, MotionPathPaintBounds(Me.RectangleF, VisualRotationAngle))
                dirty.Inflate(2, 2)
                Me.Parent.Invalidate(dirty)
            End If
        End If
        troughCollisionBaseBounds = RectangleF.Empty
        troughCollisionDirection = PointF.Empty
        troughCollisionAmplitude = 0.0F
        troughCollisionDelay = 0
    End Sub

    Private Sub SetTroughCollisionCenter(ByVal center As PointF)
        Dim previousCenter As PointF = MotionPathCenter
        Dim oldBounds As Rectangle = MotionPathPaintBounds(Me.RectangleF, VisualRotationAngle)
        AdvanceMotionPathRoll(previousCenter, center, troughCollisionBaseBounds.Size, MotionPathRollAngle)
        Me.RectangleF = New RectangleF(center.X - troughCollisionBaseBounds.Width / 2.0F,
                                       center.Y - troughCollisionBaseBounds.Height / 2.0F,
                                       troughCollisionBaseBounds.Width,
                                       troughCollisionBaseBounds.Height)
        If Me.Parent IsNot Nothing Then
            Dim dirty As Rectangle = Rectangle.Union(oldBounds, MotionPathPaintBounds(Me.RectangleF, VisualRotationAngle))
            dirty.Inflate(2, 2)
            Me.Parent.Invalidate(dirty)
        End If
    End Sub

    Public Sub StopMotionPath()
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(AddressOf StopMotionPath))
            Return
        End If
        If motionPathTimer.Enabled Then
            motionPathTimer.Stop()
            motionPathClock.Stop()
            motionPathPaused = True
        End If
    End Sub

    Public Sub ResumeMotionPath()
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New MethodInvoker(AddressOf ResumeMotionPath))
            Return
        End If
        If Not motionPathPaused OrElse motionPathRuntimePoints Is Nothing OrElse motionPathRuntimePoints.Count < 2 Then Return
        motionPathPaused = False
        motionPathClock.Start()
        motionPathTimer.Start()
    End Sub

    Private Sub MotionPathTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)
        If motionPathRuntimePoints Is Nothing OrElse motionPathRuntimePoints.Count < 2 Then
            motionPathTimer.Stop()
            motionPathClock.Reset()
            Return
        End If
        Dim elapsedMilliseconds As Double = motionPathClock.Elapsed.TotalMilliseconds
        If elapsedMilliseconds < motionPathStartDelay Then Return
        Dim progress As Single = CSng(Math.Min(1.0, (elapsedMilliseconds - motionPathStartDelay) / motionPathActiveDuration))
        If motionPathExternalShift Then
            SetMotionPathCenter(ExternalGridPoint(progress), True)
            motionPathExternalLastVelocity = ExternalGridVelocity(progress)
        Else
            SetMotionPathCenter(PointAlongMotionPath(progress), True)
            If Not motionPathLaunchSegmentReported AndAlso progress >= motionPathLaunchSegmentProgress Then
                motionPathLaunchSegmentReported = True
                RaiseEvent MotionPathLaunchSegmentCompleted(Me, EventArgs.Empty)
            End If
        End If
        If progress >= 1.0F Then
            If motionPathActiveLoop Then
                motionPathClock.Restart()
            Else
                motionPathTimer.Stop()
                motionPathClock.Reset()
                motionPathPaused = False
                RaiseEvent MotionPathCompleted(Me, EventArgs.Empty)
                If MotionPathQueueTriggers AndAlso motionPathQueuedStarts > 0 Then
                    motionPathQueuedStarts -= 1
                    StartMotionPath()
                End If
            End If
        End If
    End Sub

    Private Function ExternalGridPoint(ByVal progress As Single) As PointF
        Dim p0 As PointF = motionPathRuntimePoints(0)
        Dim p1 As PointF = motionPathRuntimePoints(1)
        Dim t As Single = Math.Max(0.0F, Math.Min(1.0F, progress))
        Dim t2 As Single = t * t
        Dim t3 As Single = t2 * t
        Dim duration As Single = Math.Max(1, motionPathActiveDuration)
        Dim h00 As Single = 2.0F * t3 - 3.0F * t2 + 1.0F
        Dim h10 As Single = t3 - 2.0F * t2 + t
        Dim h01 As Single = -2.0F * t3 + 3.0F * t2
        Dim h11 As Single = t3 - t2
        Return New PointF(h00 * p0.X + h10 * duration * motionPathExternalStartVelocity.X + h01 * p1.X + h11 * duration * motionPathExternalEndVelocity.X,
                          h00 * p0.Y + h10 * duration * motionPathExternalStartVelocity.Y + h01 * p1.Y + h11 * duration * motionPathExternalEndVelocity.Y)
    End Function

    Private Function ExternalGridVelocity(ByVal progress As Single) As PointF
        Dim p0 As PointF = motionPathRuntimePoints(0)
        Dim p1 As PointF = motionPathRuntimePoints(1)
        Dim t As Single = Math.Max(0.0F, Math.Min(1.0F, progress))
        Dim t2 As Single = t * t
        Dim duration As Single = Math.Max(1, motionPathActiveDuration)
        Dim dh00 As Single = 6.0F * t2 - 6.0F * t
        Dim dh10 As Single = 3.0F * t2 - 4.0F * t + 1.0F
        Dim dh01 As Single = -6.0F * t2 + 6.0F * t
        Dim dh11 As Single = 3.0F * t2 - 2.0F * t
        Return New PointF((dh00 * p0.X + dh10 * duration * motionPathExternalStartVelocity.X + dh01 * p1.X + dh11 * duration * motionPathExternalEndVelocity.X) / duration,
                          (dh00 * p0.Y + dh10 * duration * motionPathExternalStartVelocity.Y + dh01 * p1.Y + dh11 * duration * motionPathExternalEndVelocity.Y) / duration)
    End Function

    Private Function LimitExternalGridVelocity(ByVal velocity As PointF, ByVal fromPoint As PointF, ByVal toPoint As PointF, ByVal duration As Integer) As PointF
        Dim dx As Double = toPoint.X - fromPoint.X
        Dim dy As Double = toPoint.Y - fromPoint.Y
        Dim distance As Double = Math.Sqrt(dx * dx + dy * dy)
        Dim speed As Double = Math.Sqrt(velocity.X * velocity.X + velocity.Y * velocity.Y)
        Dim maximum As Double = Math.Max(0.01, distance * 2.0 / Math.Max(1, duration))
        If speed <= maximum OrElse speed <= 0 Then Return velocity
        Dim scale As Single = CSng(maximum / speed)
        Return New PointF(velocity.X * scale, velocity.Y * scale)
    End Function

    Private Function PointAlongMotionPath(ByVal progress As Single) As PointF
        Dim lengths As New List(Of Double)(motionPathRuntimePoints.Count - 1)
        Dim total As Double = 0
        Dim segmentCount As Integer = motionPathRuntimePoints.Count - 1 + If(motionPathActiveLoop, 1, 0)
        For index As Integer = 0 To segmentCount - 1
            Dim fromPoint As PointF = motionPathRuntimePoints(index Mod motionPathRuntimePoints.Count)
            Dim toPoint As PointF = motionPathRuntimePoints((index + 1) Mod motionPathRuntimePoints.Count)
            Dim dx As Double = toPoint.X - fromPoint.X
            Dim dy As Double = toPoint.Y - fromPoint.Y
            Dim length As Double = Math.Sqrt(dx * dx + dy * dy)
            lengths.Add(length)
            total += length
        Next
        If total <= 0 Then Return motionPathRuntimePoints(0)
        Dim target As Double = Math.Max(0.0, Math.Min(1.0, progress)) * total
        For index As Integer = 0 To lengths.Count - 1
            If target <= lengths(index) OrElse index = lengths.Count - 1 Then
                Dim part As Single = If(lengths(index) <= 0, 0.0F, CSng(target / lengths(index)))
                Dim fromPoint As PointF = motionPathRuntimePoints(index Mod motionPathRuntimePoints.Count)
                Dim toPoint As PointF = motionPathRuntimePoints((index + 1) Mod motionPathRuntimePoints.Count)
                Return New PointF(fromPoint.X + (toPoint.X - fromPoint.X) * part,
                                  fromPoint.Y + (toPoint.Y - fromPoint.Y) * part)
            End If
            target -= lengths(index)
        Next
        Return motionPathRuntimePoints(motionPathRuntimePoints.Count - 1)
    End Function

    Private Shared Function MotionPathLength(ByVal points As List(Of PointF)) As Double
        If points Is Nothing OrElse points.Count < 2 Then Return 0.0R
        Dim total As Double = 0.0R
        For index As Integer = 0 To points.Count - 2
            Dim dx As Double = points(index + 1).X - points(index).X
            Dim dy As Double = points(index + 1).Y - points(index).Y
            total += Math.Sqrt(dx * dx + dy * dy)
        Next
        Return total
    End Function

    Private Function FirstMotionPathSegmentCompletion(ByVal points As List(Of PointF)) As Single
        If points Is Nothing OrElse points.Count < 2 Then Return 1.0F
        Dim total As Double = 0.0
        Dim firstDistinctEnd As Double = -1.0
        For index As Integer = 0 To points.Count - 2
            Dim dx As Double = points(index + 1).X - points(index).X
            Dim dy As Double = points(index + 1).Y - points(index).Y
            Dim length As Double = Math.Sqrt(dx * dx + dy * dy)
            total += length
            If firstDistinctEnd < 0.0 AndAlso length > 0.001 Then firstDistinctEnd = total
        Next
        If total <= 0.001 OrElse firstDistinctEnd < 0.0 Then Return 1.0F
        Return CSng(Math.Max(0.0, Math.Min(1.0, firstDistinctEnd / total)))
    End Function

    ' ---- B2S Pro Path Animation runtime (shared\PathAnimation.vb) ----
    ' Only snippets loaded with PathAnim="1" ever get settings here; every
    ' other picture box keeps PathAnim = Nothing and none of this runs.
    Public Property PathAnim As PathAnimSettings = Nothing
    Private pathMover As PathAnimMover
    Private pathTimer As Timer
    Private ReadOnly pathClock As New Stopwatch()
    Private pathLastMs As Double
    Private pathPrepared As Boolean
    Private pathOriginalCenter As PointF
    Private pathRuntimeCenter As PointF
    Private pathScaleX As Single = 1.0F
    Private pathScaleY As Single = 1.0F
    Private pathSize As SizeF
    ' Magnet: the snippet this one picks up and carries (PathAnim.CarryID).
    Private ReadOnly pathMagnet As New PathAnimMagnet()
    Private pathMagnetRider As B2SPictureBox
    ' True on a snippet some path snippet can carry: it moves at runtime, so
    ' it is kept out of the still-image cache like path snippets themselves.
    Public Property IsPathMagnetRider As Boolean = False

    Public ReadOnly Property HasPathAnim As Boolean
        Get
            Return PathAnim IsNot Nothing
        End Get
    End Property

    ' Heading measured on the artwork (image pixels), the same as the Designer.
    ' The screen stretch is applied after the turn when the snippet is drawn,
    ' so the snippet keeps its authored shape relative to the artwork beneath
    ' it whatever the backglass window size.
    Public ReadOnly Property PathAnimAngle As Single
        Get
            If pathMover Is Nothing OrElse Not pathPrepared Then Return 0.0F
            Return pathMover.Angle()
        End Get
    End Property

    ' Image-to-screen stretch of the backglass (screen px per image px).
    Public ReadOnly Property PathAnimScale As SizeF
        Get
            Return New SizeF(pathScaleX, pathScaleY)
        End Get
    End Property

    ' True when the artwork has to be drawn turned.
    Public ReadOnly Property PathAnimTransformed As Boolean
        Get
            Return pathMover IsNot Nothing AndAlso pathPrepared AndAlso
                   PathAnim.Rotate AndAlso Math.Abs(PathAnimAngle) > 0.01F
        End Get
    End Property

    Public Sub StartPathAnimation()
        If PathAnim Is Nothing Then Return
        If pathTimer Is Nothing Then
            pathTimer = New Timer() With {.Interval = 16}
            AddHandler pathTimer.Tick, AddressOf PathTimer_Tick
        End If
        pathMover = New PathAnimMover(PathAnim, New PathAnimGeometry(PathAnim.Points, PathAnim.Closed, PathAnim.Smooth))
        ' Width/Height are the authored image-pixel size; its front trips track switches.
        pathMover.SnippetSize = New SizeF(Me.Width, Me.Height)
        pathMagnet.Reset()
        pathMagnetRider = Nothing
        If PathAnim.CarryID > 0 Then
            Dim rider As B2SPictureBox = Nothing
            If B2SData.Illuminations.TryGetValue("PictureBox" & PathAnim.CarryID.ToString(), rider) AndAlso rider IsNot Me Then
                pathMagnetRider = rider
                rider.IsPathMagnetRider = True
            End If
        End If
        pathPrepared = False
        pathClock.Restart()
        pathLastMs = 0
        pathTimer.Start()
    End Sub

    ' Backglass-image pixels to screen, the same mapping the path uses.
    Private Function PathImageToScreen(ByVal p As PointF) As PointF
        Return New PointF(pathRuntimeCenter.X + (p.X - pathOriginalCenter.X) * pathScaleX,
                          pathRuntimeCenter.Y + (p.Y - pathOriginalCenter.Y) * pathScaleY)
    End Function

    Private Function PathScreenToImage(ByVal p As PointF) As PointF
        Return New PointF(pathOriginalCenter.X + (p.X - pathRuntimeCenter.X) / pathScaleX,
                          pathOriginalCenter.Y + (p.Y - pathRuntimeCenter.Y) / pathScaleY)
    End Function

    ' Magnet: picks the rider up by touch, keeps a carried rider at its spot
    ' relative to this snippet. A picked-up physics ball stops simulating.
    Private Sub UpdatePathMagnet()
        If pathMagnetRider Is Nothing OrElse Not pathPrepared OrElse pathMover Is Nothing Then Return
        If pathScaleX <= 0 OrElse pathScaleY <= 0 Then Return
        Dim center As PointF = pathMover.Position
        Dim angle As Single = pathMover.Angle()
        If Not pathMagnet.Carrying Then
            Dim r As RectangleF = pathMagnetRider.RectangleF
            If r.Width <= 0 OrElse r.Height <= 0 Then Return
            Dim topLeft As PointF = PathScreenToImage(r.Location)
            Dim riderBounds As New RectangleF(topLeft.X, topLeft.Y, r.Width / pathScaleX, r.Height / pathScaleY)
            If Not pathMagnet.Update(center, pathMover.SnippetSize, angle, riderBounds) Then Return
            B2SData.HoldPhysicsBall(pathMagnetRider)
        End If
        pathMagnetRider.SetMotionPathPosition(PathImageToScreen(pathMagnet.RiderCenter(center, angle)))
    End Sub

    ' Magnet: lets the rider go where it is; a physics ball falls from rest.
    Private Sub DropPathMagnetRider()
        If pathMagnetRider Is Nothing OrElse Not pathMagnet.Carrying Then Return
        pathMagnet.Drop()
        B2SData.ReleasePhysicsBall(pathMagnetRider)
        If PathAnim.ReturnAfterDrop Then
            ' Magnet off on the way back to start.
            pathMagnet.StartReturn()
            pathMover.Home()
        End If
    End Sub

    Public Sub StopPathAnimation()
        If pathTimer IsNot Nothing Then pathTimer.Stop()
    End Sub

    Friend Sub CollectPathAnimTriggerIDs(ByVal triggerType As Integer, ByVal ids As Generic.HashSet(Of Integer))
        If PathAnim Is Nothing Then Return
        Dim triggers As New Generic.List(Of PathAnimTrigger)()
        Select Case PathAnim.Mode
            Case PathAnimDriveMode.GoToStop : triggers.AddRange(PathAnim.StopTriggers)
            Case PathAnimDriveMode.StepStops : triggers.Add(PathAnim.ForwardTrigger)
            Case PathAnimDriveMode.RunStop : triggers.Add(PathAnim.RunTrigger)
            Case PathAnimDriveMode.PositionValue : triggers.Add(PathAnim.ValueTrigger)
            Case PathAnimDriveMode.PopDrop : triggers.Add(PathAnim.RunTrigger)
        End Select
        triggers.Add(PathAnim.HomeTrigger)
        If PathAnim.CarryID > 0 Then triggers.Add(PathAnim.DropTrigger)
        For Each t As PathAnimTrigger In triggers
            If t.IsSet AndAlso CInt(t.Type) = triggerType Then ids.Add(t.ID)
        Next
    End Sub

    Private Shared Function PathTriggerMatches(ByVal t As PathAnimTrigger, ByVal triggerType As Integer, ByVal id As Integer) As Boolean
        Return t.IsSet AndAlso CInt(t.Type) = triggerType AndAlso t.ID = id
    End Function

    Public Sub HandlePathAnimTrigger(ByVal triggerType As Integer, ByVal id As Integer, ByVal value As Integer, ByVal previous As Integer)
        If PathAnim Is Nothing Then Return
        If Me.Parent IsNot Nothing AndAlso Me.Parent.IsHandleCreated AndAlso Me.Parent.InvokeRequired Then
            Me.Parent.BeginInvoke(New Action(Of Integer, Integer, Integer, Integer)(AddressOf HandlePathAnimTrigger), triggerType, id, value, previous)
            Return
        End If
        If pathMover Is Nothing Then Return
        Dim rising As Boolean = (previous = 0 AndAlso value <> 0)
        Dim acted As Boolean = False
        Select Case PathAnim.Mode
            Case PathAnimDriveMode.GoToStop
                If rising Then
                    For index As Integer = 0 To PathAnim.StopTriggers.Count - 1
                        If PathTriggerMatches(PathAnim.StopTriggers(index), triggerType, id) Then
                            pathMover.GoToStop(index + 1)
                            acted = True
                            Exit For
                        End If
                    Next
                End If
            Case PathAnimDriveMode.StepStops
                If rising AndAlso PathTriggerMatches(PathAnim.ForwardTrigger, triggerType, id) Then pathMover.StepBy(1) : acted = True
            Case PathAnimDriveMode.RunStop
                ' Motor: runs while the trigger is on, stops when it goes off.
                If PathTriggerMatches(PathAnim.RunTrigger, triggerType, id) Then
                    If rising Then
                        pathMover.Run() : acted = True
                    ElseIf value = 0 Then
                        pathMover.Halt() : acted = True
                    End If
                End If
            Case PathAnimDriveMode.PositionValue
                If value > 0 AndAlso PathTriggerMatches(PathAnim.ValueTrigger, triggerType, id) Then pathMover.GoToStop(value) : acted = True
            Case PathAnimDriveMode.PopDrop
                ' Pop up / drop: to the end while the trigger is on, back to the start when it turns off.
                If PathTriggerMatches(PathAnim.RunTrigger, triggerType, id) Then
                    If rising Then
                        pathMover.GoToStop(pathMover.StopCount) : acted = True
                    ElseIf value = 0 AndAlso previous <> 0 Then
                        pathMover.GoToStop(1) : acted = True
                    End If
                End If
        End Select
        If rising AndAlso PathTriggerMatches(PathAnim.HomeTrigger, triggerType, id) Then pathMover.Home() : acted = True
        If rising AndAlso PathAnim.CarryID > 0 AndAlso PathTriggerMatches(PathAnim.DropTrigger, triggerType, id) AndAlso pathMagnet.Carrying Then
            DropPathMagnetRider() : acted = True
        End If
        If acted AndAlso pathTimer IsNot Nothing Then
            If Not pathTimer.Enabled Then pathLastMs = pathClock.Elapsed.TotalMilliseconds
            pathTimer.Start()
            ' A jump moves at once (Pop up / drop can jump back at its own speed).
            If PathAnim.Speed <= 0 OrElse PathAnim.Mode = PathAnimDriveMode.PopDrop Then ApplyPathPosition()
        End If
    End Sub

    Private Sub PathTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)
        If pathMover Is Nothing Then
            pathTimer.Stop()
            Return
        End If
        Dim now As Double = pathClock.Elapsed.TotalMilliseconds
        Dim elapsed As Double = Math.Min(100.0, now - pathLastMs)
        pathLastMs = now
        If Not pathPrepared Then
            If Me.Parent Is Nothing OrElse Me.RectangleF.Width <= 0 OrElse Me.RectangleF.Height <= 0 OrElse Me.Width <= 0 OrElse Me.Height <= 0 Then Return
            ' Same image-to-screen mapping as the Motion Path runtime: the
            ' control keeps unscaled Left/Top/Width/Height, RectangleF is the
            ' screen rectangle.
            pathSize = Me.RectangleF.Size
            pathScaleX = Me.RectangleF.Width / Me.Width
            pathScaleY = Me.RectangleF.Height / Me.Height
            pathOriginalCenter = New PointF(Me.Left + Me.Width / 2.0F, Me.Top + Me.Height / 2.0F)
            pathRuntimeCenter = New PointF(Me.RectangleF.X + Me.RectangleF.Width / 2.0F, Me.RectangleF.Y + Me.RectangleF.Height / 2.0F)
            pathPrepared = True
            ApplyPathPosition()
        End If
        If pathMover.Advance(elapsed) Then
            ApplyPathPosition()
        ElseIf Not pathMagnet.Carrying Then
            ' Parked and empty: a rider can still roll into the magnet. A parked
            ' carrier already holding its rider has nothing to repaint.
            UpdatePathMagnet()
        End If
        ' Back at the start after a drop: the magnet is on again.
        If pathMagnet.Returning AndAlso Not pathMover.IsMoving Then pathMagnet.ReturnFinished()
        ' Keep checking for a touch while the magnet is empty.
        Dim magnetWaiting As Boolean = pathMagnetRider IsNot Nothing AndAlso Not pathMagnet.Carrying
        If Not pathMover.IsMoving AndAlso Not magnetWaiting Then pathTimer.Stop()
    End Sub

    Private Sub ApplyPathPosition()
        If Not pathPrepared OrElse pathMover Is Nothing Then Return
        Dim p As PointF = pathMover.Position
        Dim centerX As Single = pathRuntimeCenter.X + (p.X - pathOriginalCenter.X) * pathScaleX
        Dim centerY As Single = pathRuntimeCenter.Y + (p.Y - pathOriginalCenter.Y) * pathScaleY
        Dim oldBounds As Rectangle = PathAnimPaintBounds()
        Dim x As Single = centerX - pathSize.Width / 2.0F
        Dim y As Single = centerY - pathSize.Height / 2.0F
        ' Whole pixels keep the prepared full-resolution image reusable while
        ' an unturned snippet moves.
        If Not PathAnim.Rotate Then
            x = CSng(Math.Round(x))
            y = CSng(Math.Round(y))
        End If
        Me.RectangleF = New RectangleF(x, y, pathSize.Width, pathSize.Height)
        If Me.Parent IsNot Nothing Then
            Dim newBounds As Rectangle = PathAnimPaintBounds()
            Dim dirty As Rectangle = If(oldBounds.IsEmpty, newBounds, Rectangle.Union(oldBounds, newBounds))
            dirty.Inflate(2, 2)
            Me.Parent.Invalidate(dirty)
        End If
        UpdatePathMagnet()
        ' Magnet auto-drop: let go on arriving at the end of the path.
        If pathMover.TakeEndReached() AndAlso PathAnim.DropAtEnd AndAlso pathMagnet.Carrying Then DropPathMagnetRider()
        ' Track switches the snippet just crossed go to the table, through the
        ' same route as a physics ball's switch zones.
        For Each switchID As Integer In pathMover.TakeSwitchHits()
            B2SData.PulsePhysicsSwitch(switchID)
        Next
    End Sub

    ' Area the snippet can cover, including any turn.
    Friend Function PathAnimPaintBounds() As Rectangle
        Dim r As RectangleF = Me.RectangleF
        If r.Width <= 0 OrElse r.Height <= 0 Then Return Rectangle.Empty
        If PathAnim IsNot Nothing AndAlso PathAnim.Rotate Then
            ' The turned rectangle's sides are stretched by at most the larger
            ' backglass scale, so it stays inside its image diagonal times that.
            Dim imageW As Single = If(pathScaleX > 0, r.Width / pathScaleX, r.Width)
            Dim imageH As Single = If(pathScaleY > 0, r.Height / pathScaleY, r.Height)
            Dim diagonal As Single = CSng(Math.Sqrt(imageW * imageW + imageH * imageH))
            Dim largest As Single = Math.Max(If(pathScaleX > 0, pathScaleX, 1.0F), If(pathScaleY > 0, pathScaleY, 1.0F))
            Dim reachX As Single = diagonal * largest
            Dim reachY As Single = diagonal * largest
            Dim cx As Single = r.X + r.Width / 2.0F
            Dim cy As Single = r.Y + r.Height / 2.0F
            Dim turned As Rectangle = Rectangle.Ceiling(New RectangleF(cx - reachX / 2.0F, cy - reachY / 2.0F, reachX, reachY))
            turned.Inflate(2, 2)
            Return turned
        End If
        Dim plain As Rectangle = Rectangle.Ceiling(r)
        plain.Inflate(1, 1)
        Return plain
    End Function

    Private Sub SetMotionPathCenter(ByVal center As PointF, Optional ByVal advanceRoll As Boolean = False)
        Dim previousCenter As PointF = MotionPathCenter
        Dim oldBounds As Rectangle = MotionPathPaintBounds(Me.VisualArtworkBounds, VisualRotationAngle)
        If advanceRoll Then AdvanceMotionPathRoll(previousCenter, center, Me.RectangleF.Size, MotionPathRollAngle)
        Me.RectangleF = New RectangleF(center.X - motionPathStartRectangle.Width / 2.0F,
                                       center.Y - motionPathStartRectangle.Height / 2.0F,
                                       motionPathStartRectangle.Width,
                                       motionPathStartRectangle.Height)
        If Me.Parent IsNot Nothing Then
            Dim dirty As Rectangle = Rectangle.Union(oldBounds, MotionPathPaintBounds(Me.VisualArtworkBounds, VisualRotationAngle))
            dirty.Inflate(2, 2)
            Me.Parent.Invalidate(dirty)
        End If
    End Sub

    Private Sub AdvanceMotionPathRoll(ByVal previousCenter As PointF, ByVal currentCenter As PointF,
                                      ByVal visualSize As SizeF, ByRef angle As Single)
        If Not MotionPathRollEnabled Then Return
        Dim dx As Single = currentCenter.X - previousCenter.X
        Dim dy As Single = currentCenter.Y - previousCenter.Y
        Dim distance As Double = Math.Sqrt(dx * dx + dy * dy)
        If distance <= 0.0001R Then Return
        Dim direction As Single = If(Math.Abs(dx) >= Math.Abs(dy), Math.Sign(dx), Math.Sign(dy))
        If direction = 0.0F Then Return
        Dim radius As Single = Math.Max(1.0F, Math.Min(visualSize.Width, visualSize.Height) / 2.0F)
        angle = CSng((angle + direction * distance / radius * 180.0R / Math.PI) Mod 360.0R)
    End Sub

    Private Shared Function RectangleCenter(ByVal bounds As RectangleF) As PointF
        Return New PointF(bounds.Left + bounds.Width / 2.0F, bounds.Top + bounds.Height / 2.0F)
    End Function

    Private Shared Function RotationPaintBounds(ByVal bounds As RectangleF, ByVal angle As Single) As Rectangle
        If bounds.IsEmpty OrElse Math.Abs(angle) < 0.001F Then Return Rectangle.Round(bounds)
        Dim radians As Double = angle * Math.PI / 180.0R
        Dim width As Single = CSng(Math.Abs(bounds.Width * Math.Cos(radians)) + Math.Abs(bounds.Height * Math.Sin(radians)))
        Dim height As Single = CSng(Math.Abs(bounds.Width * Math.Sin(radians)) + Math.Abs(bounds.Height * Math.Cos(radians)))
        Dim center As PointF = RectangleCenter(bounds)
        Return Rectangle.Ceiling(New RectangleF(center.X - width / 2.0F, center.Y - height / 2.0F, width, height))
    End Function

    Private Function MotionPathPaintBounds(ByVal bounds As RectangleF, ByVal angle As Single) As Rectangle
        ' Motion-path rolling uses a shape-preserving transform: the ball's
        ' authored silhouette never rotates. Reusing ordinary rotated-rectangle
        ' bounds here can under-invalidate the fixed width near 90 degrees.
        If MotionPathRollEnabled AndAlso Not NativeRotation Then
            Dim radians As Double = angle * Math.PI / 180.0R
            Dim factor As Single = CSng(Math.Abs(Math.Cos(radians)) + Math.Abs(Math.Sin(radians)))
            Dim center As PointF = RectangleCenter(bounds)
            Dim transformed As Rectangle = Rectangle.Ceiling(New RectangleF(
                center.X - bounds.Width * factor / 2.0F,
                center.Y - bounds.Height * factor / 2.0F,
                bounds.Width * factor,
                bounds.Height * factor))
            Dim rollingBounds As Rectangle = Rectangle.Union(Rectangle.Ceiling(bounds), transformed)
            rollingBounds.Inflate(4, 4)
            Return rollingBounds
        End If
        Return RotationPaintBounds(bounds, angle)
    End Function

    Protected Overrides Sub Dispose(ByVal disposing As Boolean)
        If disposing AndAlso flasherPulseTimer IsNot Nothing Then
            flasherPulseTimer.Stop()
            RemoveHandler flasherPulseTimer.Tick, AddressOf FlasherPulseTimer_Tick
            flasherPulseTimer.Dispose()
            flasherPulseTimer = Nothing
        End If
        If disposing AndAlso pivotRotationTimer IsNot Nothing Then
            pivotRotationTimer.Stop()
            RemoveHandler pivotRotationTimer.Tick, AddressOf PivotRotationTimer_Tick
            pivotRotationTimer.Dispose()
            pivotRotationTimer = Nothing
        End If
        If disposing AndAlso motionPathTimer IsNot Nothing Then
            motionPathTimer.Stop()
            motionPathClock.Reset()
            RemoveHandler motionPathTimer.Tick, AddressOf MotionPathTimer_Tick
            motionPathTimer.Dispose()
            motionPathTimer = Nothing
        End If
        If disposing AndAlso troughCollisionTimer IsNot Nothing Then
            troughCollisionTimer.Stop()
            troughCollisionClock.Reset()
            RemoveHandler troughCollisionTimer.Tick, AddressOf TroughCollisionTimer_Tick
            troughCollisionTimer.Dispose()
            troughCollisionTimer = Nothing
        End If
        If disposing AndAlso motionPathSourceRespawnTimer IsNot Nothing Then
            motionPathSourceRespawnTimer.Stop()
            motionPathSourceRespawnClock.Reset()
            RemoveHandler motionPathSourceRespawnTimer.Tick, AddressOf MotionPathSourceRespawnTimer_Tick
            motionPathSourceRespawnTimer.Dispose()
            motionPathSourceRespawnTimer = Nothing
        End If
        If disposing AndAlso nativeRotationTimer IsNot Nothing Then
            nativeRotationTimer.Stop()
            nativeRotationClock.Reset()
            RemoveHandler nativeRotationTimer.Tick, AddressOf NativeRotationTimer_Tick
            nativeRotationTimer.Dispose()
            nativeRotationTimer = Nothing
        End If
        If disposing AndAlso DynamicFrontLightField IsNot Nothing Then
            DynamicFrontLightField.Dispose()
            DynamicFrontLightField = Nothing
        End If
        If disposing Then DisposeSparseAnimationFrame()
        MyBase.Dispose(disposing)
    End Sub

    Private _Visible As Boolean
    Public Shadows Property Visible(Optional ByVal _SetThruAnimation As Boolean = False) As Boolean
        Get
            Return _Visible
        End Get
        Set(ByVal value As Boolean)
            If FlasherPulseDuration > 0 Then
                If value Then
                    SetVisibleState(True, _SetThruAnimation)
                    flasherPulseActive = True
                    RestartFlasherPulseTimer()
                    Return
                ElseIf flasherPulseActive Then
                    ' A momentary ROM/B2S pulse commonly returns OFF immediately.
                    ' Keep the artwork visible for the authored pulse duration.
                    Return
                End If
            End If
            SetVisibleState(value, _SetThruAnimation)
        End Set
    End Property

    Private Sub SetVisibleState(ByVal value As Boolean, ByVal setThruAnimationValue As Boolean)
        If _Visible = value Then Return
        SetThruAnimation = setThruAnimationValue
        _Visible = value
        If Me.Parent IsNot Nothing Then
            If HasSparseAnimationFrame Then
                Using dirty As New Region()
                    dirty.MakeEmpty()
                    For Each tile As SparseAnimationTile In sparseAnimationTilesValue
                        Dim tileBounds As RectangleF = SparseAnimationTileBounds(tile)
                        If Not tileBounds.IsEmpty Then dirty.Union(Rectangle.Ceiling(tileBounds))
                    Next
                    Me.Parent.Invalidate(dirty)
                End Using
            Else
                Dim dirty As Rectangle = Rectangle.Round(Me.RectangleF)
                If HasPersistentMotionPathSource Then dirty = Rectangle.Union(dirty, Rectangle.Round(MotionPathSourceRectangle))
                Me.Parent.Invalidate(dirty)
            End If
        End If
    End Sub

    Private Sub RestartFlasherPulseTimer()
        If flasherPulseTimer Is Nothing OrElse Me.IsDisposed Then Return
        If Me.IsHandleCreated AndAlso Me.InvokeRequired Then
            Try
                Me.BeginInvoke(New MethodInvoker(AddressOf RestartFlasherPulseTimer))
            Catch ex As InvalidOperationException
                flasherPulseActive = False
            End Try
            Return
        End If

        flasherPulseTimer.Stop()
        flasherPulseTimer.Interval = Math.Max(50, Math.Min(5000, FlasherPulseDuration))
        flasherPulseTimer.Start()
    End Sub

    Private Sub FlasherPulseTimer_Tick(ByVal sender As Object, ByVal e As EventArgs)
        If flasherPulseTimer IsNot Nothing Then flasherPulseTimer.Stop()
        flasherPulseActive = False
        SetVisibleState(False, False)
    End Sub
    Public Property SetThruAnimation() As Boolean = False

    Private _BackgroundImage As Image
    Public Shadows Property BackgroundImage() As Image
        Get
            Return _BackgroundImage
        End Get
        Set(ByVal value As Image)
            If _BackgroundImage Is Nothing OrElse Not _BackgroundImage.Equals(value) Then
                _BackgroundImage = value
                ' do a invalidate at the parent form
                If Me.Parent IsNot Nothing Then
                    Dim dirty As Rectangle = Rectangle.Round(Me.RectangleF)
                    If HasPersistentMotionPathSource Then dirty = Rectangle.Union(dirty, Rectangle.Round(MotionPathSourceRectangle))
                    Me.Parent.Invalidate(dirty)
                End If
            End If
        End Set
    End Property

    Private _OffImage As Image
    Public Property OffImage() As Image
        Get
            Return _OffImage
        End Get
        Set(ByVal value As Image)
            _OffImage = value
        End Set
    End Property

End Class
