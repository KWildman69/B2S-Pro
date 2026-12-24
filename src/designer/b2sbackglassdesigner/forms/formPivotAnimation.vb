Imports System.Drawing.Drawing2D
Imports System.Diagnostics
Imports System.Windows.Forms

Public Class formPivotAnimation
    Inherits B2SThemedForm

    Private ReadOnly snippet As Illumination.BulbInfo
    Private ReadOnly canvas As New PivotCanvas()
    Private ReadOnly enabledBox As New CheckBox With {.Text = "Enable pivot animation", .AutoSize = True}
    Private ReadOnly physicsOnlyBox As New CheckBox With {.Text = "Physics impact only (one pivot point)", .AutoSize = True}
    Private ReadOnly automaticBox As New CheckBox With {.Text = "Automatic Pivot Point: swing while trigger is on", .AutoSize = True}
    Private ReadOnly downAngle As New NumericUpDown()
    Private ReadOnly upAngle As New NumericUpDown()
    Private ReadOnly duration As New NumericUpDown()
    Private ReadOnly randomStrength As New NumericUpDown()
    Private ReadOnly triggerType As New ComboBox()
    Private ReadOnly triggerID As New NumericUpDown()
    Private ReadOnly downTrigger As New TextBox()
    Private ReadOnly upTrigger As New TextBox()
    Private ReadOnly reverseBox As New CheckBox With {.Text = "Reverse trigger: rest while ON, move up while OFF", .AutoSize = True}
    Private ReadOnly startUpBox As New CheckBox With {.Text = "Start in up position: move down while ON", .AutoSize = True}
    ' Attached to (joint): this pivot rides on another pivot, like a forearm on an upper arm.
    Private ReadOnly attachTarget As New ComboBox()
    Private ReadOnly attachCandidates As New List(Of Illumination.BulbInfo)()
    ' Leads: the end piece's green reference point moves in a straight line to a target point.
    Private ReadOnly punchBox As New CheckBox With {.Text = "Leads: this point moves straight to a target", .AutoSize = False, .Width = 310, .Height = 30, .ForeColor = Color.White}
    Private ReadOnly placePunch As New Button With {.Text = "Place Target", .Width = 310, .Height = 31}
    Private punchPlaced As Boolean
    ' Test Lead: plays the whole chain (every attached piece) going to the target and back home.
    Private ReadOnly testLead As New Button With {.Text = "Test Lead", .Width = 310, .Height = 31}
    Private ReadOnly leadTimer As New Timer With {.Interval = 15}
    Private ReadOnly leadClock As New Stopwatch()
    Private leadRunning As Boolean
    Private leadDuration As Double
    ' Positions: a disc that turns forward to one of N positions, one trigger ID per position.
    Private ReadOnly positionCount As New NumericUpDown()
    Private ReadOnly positionStart As New NumericUpDown()
    Private ReadOnly positionDirection As New ComboBox()
    Private ReadOnly positionRangeLabel As New Label With {.ForeColor = Color.White, .Width = 310, .Height = 54}
    Private ReadOnly previewNextPosition As New Button With {.Text = "Preview Next Position", .Width = 310, .Height = 31}
    Private previewPositionStep As Boolean
    ' Arc: positions spread from the down angle (first ID) to the up angle (last ID).
    Private ReadOnly positionArcBox As New CheckBox With {.Text = "Swing between the two end angles (arc)", .AutoSize = False, .Width = 310, .Height = 30, .ForeColor = Color.White}
    Private previewArcIndex As Integer = -1
    Private previewArcStep As Integer = 1
    Private ReadOnly automaticPreview As New Button With {.Text = "Automatic Preview", .Width = 310, .Height = 31}
    Private ReadOnly previewTimer As New Timer With {.Interval = 15}
    Private ReadOnly previewClock As New Stopwatch()
    Private previewStartAngle As Single
    Private previewTargetAngle As Single
    Private previewRunning As Boolean
    Private previewLoops As Boolean
    ' Which one-time position preview is playing (True = Up, False = Down).
    Private previewOneShotUp As Boolean
    Private previewCurrentAngle As Single
    ' Pivot-to-pivot strike settings and the Test Strike simulation.
    Private ReadOnly strikeBox As New CheckBox With {.Text = "Strikes a physics pivot", .AutoSize = True}
    Private ReadOnly strikeTarget As New ComboBox()
    Private ReadOnly strikeStrength As New NumericUpDown()
    Private ReadOnly strikeContactBox As New CheckBox With {.Text = "Contact: shapes must touch", .AutoSize = True}
    Private ReadOnly strikeDirection As New ComboBox()
    Private ReadOnly strikeKick As New PhysicsPreview.B2SData.PivotKickState()
    Private ReadOnly testStrike As New Button With {.Text = "Test Strike", .Width = 310, .Height = 31}
    Private ReadOnly strikeTimer As New Timer With {.Interval = 15}
    Private ReadOnly strikeClock As New Stopwatch()
    Private ReadOnly strikeCandidates As New List(Of Illumination.BulbInfo)()
    Private strikeRunning As Boolean
    Private strikeTestTarget As Illumination.BulbInfo
    Private strikeDriverShape As PhysicsPreview.B2SData.PivotStrikeShape
    Private strikeTargetShape As PhysicsPreview.B2SData.PivotStrikeShape
    Private strikeTargetAngle As Single
    Private strikeTargetVelocity As Single
    Private strikeDriverAngle As Single
    Private strikeTimeMs As Double
    Private strikeLastClockMs As Double
    Private strikeDownValue As Single
    Private strikeUpValue As Single
    ' Counterweight for a physics-impact pivot, and its Test Spin.
    Private ReadOnly weightBox As New CheckBox With {.Text = "Counterweight: gravity pulls this point down", .AutoSize = True}
    Private ReadOnly weightStrength As New NumericUpDown()
    Private ReadOnly placeWeight As New Button With {.Text = "Place Counterweight", .Width = 310, .Height = 31}
    Private ReadOnly testSpin As New Button With {.Text = "Test Spin", .Width = 310, .Height = 31}
    Private ReadOnly weightLabel As New Label With {.Text = "Click Place Counterweight, then click the image where the weight sits (for example the boots). After a spin it rocks and always settles with that point hanging straight down.",
                                                    .ForeColor = Color.White, .Width = 310, .Height = 70}
    Private ReadOnly spinTimer As New Timer With {.Interval = 15}
    Private ReadOnly spinClock As New Stopwatch()
    Private spinRunning As Boolean
    Private spinAngle As Single
    Private spinVelocity As Single
    Private spinLastClockMs As Double
    Private spinTimeMs As Double
    ' Impact response of a physics-impact pivot: the same saved settings as the Physics Editor's Impact response.
    Private ReadOnly impactResponse As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Dock = DockStyle.Fill}
    Private ReadOnly knockdownAngle As New NumericUpDown()
    Private ReadOnly knockdownTime As New NumericUpDown()
    Private ReadOnly resetDelay As New NumericUpDown()
    Private ReadOnly bounceBox As New CheckBox With {.Text = "Bounce when it returns", .ForeColor = Color.White, .AutoSize = False, .Width = 310, .Height = 26}
    Private ReadOnly bounceHeight As New NumericUpDown()
    Private ReadOnly bounceForward As New NumericUpDown()
    Private ReadOnly bounceTime As New NumericUpDown()
    Private spinBody As PhysicsPreview.B2SPictureBox

    Public Sub New(ByVal source As Illumination.BulbInfo, ByVal backglassImage As Image,
                   Optional ByVal snippets As IEnumerable(Of Illumination.BulbInfo) = Nothing)
        snippet = source
        If snippets IsNot Nothing Then
            For Each candidate As Illumination.BulbInfo In snippets
                If candidate IsNot source AndAlso candidate.IsImageSnippit AndAlso candidate.Image IsNot Nothing AndAlso
                   candidate.SnippitInfo.PivotAnimationEnabled AndAlso Not String.IsNullOrWhiteSpace(candidate.Name) Then
                    strikeCandidates.Add(candidate)
                    attachCandidates.Add(candidate)
                End If
            Next
        End If
        Text = "Pivot Animation — " & If(String.IsNullOrWhiteSpace(source.Name), "Snippet", source.Name)
        StartPosition = FormStartPosition.CenterParent : Size = New Size(920, 650) : MinimumSize = New Size(800, 560)
        enabledBox.Checked = source.SnippitInfo.PivotAnimationEnabled
        physicsOnlyBox.Checked = source.SnippitInfo.PivotPhysicsEnabled
        automaticBox.Checked = source.SnippitInfo.PivotAutomaticOscillation
        SetupNumber(downAngle, -360D, 360D, source.SnippitInfo.PivotDownAngle, 1)
        SetupNumber(upAngle, -360D, 360D, source.SnippitInfo.PivotUpAngle, 1)
        SetupNumber(duration, 10D, 5000D, source.SnippitInfo.PivotDuration, 0)
        SetupNumber(randomStrength, 0D, 100D, source.SnippitInfo.PivotRandomStrength, 1)
        triggerType.DropDownStyle = ComboBoxStyle.DropDownList : triggerType.Dock = DockStyle.Fill
        triggerType.Items.AddRange(New Object() {"Named commands (advanced)", "ROM solenoid", "ROM lamp", "B2S ID", "Automatic when backglass starts", "SW"})
        Dim detectedNamedPair As Boolean = (Not source.SnippitInfo.PivotAnimationEnabled AndAlso source.Name.EndsWith("_down", StringComparison.OrdinalIgnoreCase))
        triggerType.SelectedIndex = If(detectedNamedPair, 0, Math.Max(0, Math.Min(5, source.SnippitInfo.PivotTriggerType)))
        SetupNumber(triggerID, 0D, 255D, source.SnippitInfo.PivotTriggerID, 0)
        downTrigger.Text = If(detectedNamedPair, source.Name, source.SnippitInfo.PivotDownTrigger)
        upTrigger.Text = If(detectedNamedPair, source.Name.Substring(0, source.Name.Length - 5) & "_up", source.SnippitInfo.PivotUpTrigger)
        downTrigger.MaxLength = 64 : upTrigger.MaxLength = 64
        canvas.BackglassImage = backglassImage
        canvas.SnippetBounds = New RectangleF(source.Location.X, source.Location.Y,
                                               Math.Max(1, source.Size.Width), Math.Max(1, source.Size.Height))
        canvas.SourceImage = source.Image : canvas.Pivot = New PointF(source.SnippitInfo.PivotX, source.SnippitInfo.PivotY)
        canvas.Tip = New PointF(source.SnippitInfo.PivotTipX, source.SnippitInfo.PivotTipY)
        canvas.PreviewAngle = 0.0F

        Dim sidebar As New Panel With {.Dock = DockStyle.Right, .Width = 350,
                                      .BackColor = Color.FromArgb(22, 25, 38)}
        Dim fields As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .Padding = New Padding(10),
                                                .FlowDirection = FlowDirection.TopDown, .WrapContents = False,
                                                .AutoScroll = True, .BackColor = Color.FromArgb(22, 25, 38)}
        enabledBox.ForeColor = Color.White : enabledBox.AutoSize = False : enabledBox.Width = 310 : enabledBox.Height = 26
        fields.Controls.Add(SectionHeader("ANIMATION"))
        fields.Controls.Add(enabledBox)
        physicsOnlyBox.ForeColor = Color.White : physicsOnlyBox.AutoSize = False : physicsOnlyBox.Width = 310 : physicsOnlyBox.Height = 30
        fields.Controls.Add(physicsOnlyBox)
        fields.Controls.Add(New Label With {.Text = "Physics impact only: place one hinge point. Ball contact controls the direction and speed.",
                                             .ForeColor = Color.White, .Width = 310, .Height = 42})
        impactResponse.Items.AddRange(New Object() {"Free spin", "Knock down and stay down", "Knock down then reset"})
        impactResponse.SelectedIndex = Math.Max(0, Math.Min(2, source.SnippitInfo.PivotPhysicsResponseMode))
        fields.Controls.Add(FieldRow("Impact response", impactResponse))
        SetupNumber(knockdownAngle, -360D, 360D, CDec(Math.Max(-360.0F, Math.Min(360.0F, source.SnippitInfo.PivotPhysicsKnockdownAngle))), 1)
        fields.Controls.Add(FieldRow("Knockdown angle", knockdownAngle))
        SetupNumber(knockdownTime, 10D, 5000D, CDec(Math.Max(10, Math.Min(5000, source.SnippitInfo.PivotPhysicsKnockdownDuration))), 0)
        fields.Controls.Add(FieldRow("Knockdown time (ms)", knockdownTime))
        SetupNumber(resetDelay, 0D, 30000D, CDec(Math.Max(0, Math.Min(30000, source.SnippitInfo.PivotPhysicsResetDelay))), 0)
        fields.Controls.Add(FieldRow("Reset delay (ms)", resetDelay))
        bounceBox.Checked = source.SnippitInfo.PivotPhysicsBounce > 0.0F OrElse source.SnippitInfo.PivotPhysicsBounceForward > 0.0F
        fields.Controls.Add(bounceBox)
        SetupNumber(bounceForward, 0D, 90D, CDec(Math.Max(0.0F, Math.Min(90.0F, source.SnippitInfo.PivotPhysicsBounceForward))), 1)
        fields.Controls.Add(FieldRow("Forward past start (deg)", bounceForward))
        SetupNumber(bounceHeight, 0D, 90D, CDec(If(bounceBox.Checked, Math.Max(0.0F, Math.Min(90.0F, source.SnippitInfo.PivotPhysicsBounce)), 5.0F)), 1)
        fields.Controls.Add(FieldRow("Back bounce (deg)", bounceHeight))
        SetupNumber(bounceTime, 20D, 2000D, CDec(Math.Max(20, Math.Min(2000, source.SnippitInfo.PivotPhysicsBounceTime))), 0)
        fields.Controls.Add(FieldRow("Bounce time (ms)", bounceTime))
        AddHandler bounceBox.CheckedChanged, Sub() UpdatePhysicsOnlyState()
        AddHandler impactResponse.SelectedIndexChanged, Sub() UpdatePhysicsOnlyState()
        weightBox.ForeColor = Color.White : weightBox.AutoSize = False : weightBox.Width = 310 : weightBox.Height = 30
        weightBox.Checked = source.SnippitInfo.PivotWeightEnabled
        fields.Controls.Add(weightBox)
        SetupNumber(weightStrength, 1D, 100D, CDec(source.SnippitInfo.PivotWeightStrength), 0)
        fields.Controls.Add(FieldRow("Weight strength", weightStrength))
        fields.Controls.Add(placeWeight)
        fields.Controls.Add(testSpin)
        fields.Controls.Add(weightLabel)
        canvas.WeightPoint = New PointF(source.SnippitInfo.PivotWeightX, source.SnippitInfo.PivotWeightY)
        AddHandler weightBox.CheckedChanged, Sub() UpdatePhysicsOnlyState()
        AddHandler placeWeight.Click, Sub()
                                          StopSpinTest()
                                          canvas.PlacingWeight = Not canvas.PlacingWeight
                                          placeWeight.Text = If(canvas.PlacingWeight, "Click the image to place the weight", "Place Counterweight")
                                      End Sub
        AddHandler canvas.WeightPlaced, Sub() placeWeight.Text = "Place Counterweight"
        AddHandler testSpin.Click, AddressOf ToggleSpinTest
        AddHandler spinTimer.Tick, AddressOf SpinTestTick
        automaticBox.ForeColor = Color.White : automaticBox.AutoSize = False : automaticBox.Width = 310 : automaticBox.Height = 40
        fields.Controls.Add(automaticBox)
        fields.Controls.Add(FieldRow("Rest/down angle", downAngle))
        fields.Controls.Add(FieldRow("Other/up limit", upAngle))
        fields.Controls.Add(FieldRow("Swing time (ms)", duration))
        fields.Controls.Add(FieldRow("Random strength (%)", randomStrength))
        fields.Controls.Add(New Label With {.Text = "Ball impact variation: 0% = fixed; 20% = 80–120% of normal strength.",
                                             .ForeColor = Color.White, .Width = 310, .Height = 36})
        fields.Controls.Add(SectionHeader("PIVOT POINTS AND PREVIEW"))
        Dim zoomIn As New Button With {.Text = "Zoom In (+)", .Width = 310, .Height = 31}
        Dim zoomOut As New Button With {.Text = "Zoom Out (-)", .Width = 310, .Height = 31}
        AddHandler zoomIn.Click, Sub() canvas.ZoomAt(1.25F, New Point(canvas.ClientSize.Width \ 2, canvas.ClientSize.Height \ 2))
        AddHandler zoomOut.Click, Sub() canvas.ZoomAt(0.8F, New Point(canvas.ClientSize.Width \ 2, canvas.ClientSize.Height \ 2))
        fields.Controls.Add(zoomIn) : fields.Controls.Add(zoomOut)
        Dim previewDown As New Button With {.Text = "Preview Down Position", .Width = 310, .Height = 31}
        Dim previewUp As New Button With {.Text = "Preview Up Position", .Width = 310, .Height = 31}
        AddHandler previewDown.Click, Sub() StartPositionPreview(CSng(downAngle.Value), False)
        AddHandler previewUp.Click, Sub()
                                            If Not automaticBox.Checked Then upAngle.Value = CDec(DirectedUpAngle())
                                            StartPositionPreview(CSng(upAngle.Value), True)
                                        End Sub
        fields.Controls.Add(previewDown) : fields.Controls.Add(previewUp) : fields.Controls.Add(automaticPreview)
        automaticPreview.Visible = automaticBox.Checked
        AddHandler automaticBox.CheckedChanged, Sub()
                                                    If Not automaticBox.Checked Then StopAutomaticPreview()
                                                    automaticPreview.Visible = automaticBox.Checked
                                                End Sub
        AddHandler automaticPreview.Click, AddressOf ToggleAutomaticPreview
        AddHandler previewTimer.Tick, AddressOf AutomaticPreviewTick
        AddHandler canvas.MouseDown, AddressOf CanvasPointEditStarted
        AddHandler downAngle.ValueChanged, AddressOf PreviewSettingsChanged
        AddHandler upAngle.ValueChanged, AddressOf PreviewSettingsChanged
        AddHandler duration.ValueChanged, AddressOf PreviewSettingsChanged
        fields.Controls.Add(SectionHeader("TRIGGER"))
        fields.Controls.Add(FieldRow("Trigger type", triggerType))
        fields.Controls.Add(FieldRow("Trigger ID", triggerID))
        reverseBox.ForeColor = Color.White : reverseBox.AutoSize = False : reverseBox.Width = 310 : reverseBox.Height = 30
        reverseBox.Checked = source.SnippitInfo.PivotTriggerReverse
        fields.Controls.Add(reverseBox)
        startUpBox.ForeColor = Color.White : startUpBox.AutoSize = False : startUpBox.Width = 310 : startUpBox.Height = 30
        startUpBox.Checked = source.SnippitInfo.PivotStartUp
        fields.Controls.Add(startUpBox)
        AddHandler automaticBox.CheckedChanged, Sub() UpdateStartUpEnabled()
        fields.Controls.Add(FieldRow("Down command", downTrigger))
        fields.Controls.Add(FieldRow("Up command", upTrigger))
        fields.Controls.Add(SectionHeader("POSITIONS (TURNING DISC)"))
        SetupNumber(positionCount, 0D, 360D, source.SnippitInfo.PivotPositionCount, 0)
        SetupNumber(positionStart, 1D, 360D, source.SnippitInfo.PivotPositionStart, 0)
        positionDirection.DropDownStyle = ComboBoxStyle.DropDownList
        positionDirection.Items.AddRange(New Object() {"Clockwise", "Counter-clockwise"})
        positionDirection.SelectedIndex = If(source.SnippitInfo.PivotPositionDirection < 0, 1, 0)
        fields.Controls.Add(FieldRow("Positions (0 = off)", positionCount))
        fields.Controls.Add(FieldRow("Shown as drawn", positionStart))
        fields.Controls.Add(FieldRow("Turn direction", positionDirection))
        positionArcBox.Checked = source.SnippitInfo.PivotPositionArc
        fields.Controls.Add(positionArcBox)
        fields.Controls.Add(positionRangeLabel)
        fields.Controls.Add(previewNextPosition)
        fields.Controls.Add(New Label With {.Text = "Put the pivot point in the centre of the disc. Each time a position's ID turns on, the disc turns forward to it in the swing time. Off commands are ignored." &
                                                     " Arc: the first ID sits on the Rest/down angle arm and the last ID on the Other/up limit arm (yellow lines); the pointer moves straight to each position, either way.",
                                             .ForeColor = Color.White, .Width = 310, .Height = 126})
        AddHandler positionCount.ValueChanged, Sub() UpdatePositionState()
        AddHandler positionStart.ValueChanged, Sub() UpdatePositionState()
        AddHandler positionArcBox.CheckedChanged, Sub()
                                                      previewArcIndex = -1
                                                      UpdatePositionState()
                                                  End Sub
        AddHandler downAngle.ValueChanged, Sub() UpdatePositionState()
        AddHandler upAngle.ValueChanged, Sub() UpdatePositionState()
        AddHandler triggerID.ValueChanged, Sub() UpdatePositionState()
        AddHandler previewNextPosition.Click, AddressOf PreviewNextPositionClicked
        fields.Controls.Add(SectionHeader("ATTACHED TO (JOINT)"))
        attachTarget.DropDownStyle = ComboBoxStyle.DropDownList
        attachTarget.Items.Add("(not attached)")
        For Each candidate As Illumination.BulbInfo In attachCandidates
            attachTarget.Items.Add(candidate.Name)
        Next
        Dim savedAttach As Integer = If(String.IsNullOrWhiteSpace(source.SnippitInfo.PivotAttachTo), -1,
                                        attachTarget.FindStringExact(source.SnippitInfo.PivotAttachTo.Trim()))
        attachTarget.SelectedIndex = If(savedAttach > 0, savedAttach, 0)
        fields.Controls.Add(FieldRow("Attached to", attachTarget))
        fields.Controls.Add(New Label With {.Text = "Pick the pivot this one rides on, like a forearm on an upper arm. Put this pivot's point on the joint (the elbow). It follows the other pivot's swing and turns by its own angles on top.",
                                             .ForeColor = Color.White, .Width = 310, .Height = 84})
        punchBox.Checked = source.SnippitInfo.PivotPunch AndAlso Not String.IsNullOrWhiteSpace(source.SnippitInfo.PivotAttachTo)
        punchPlaced = punchBox.Checked
        canvas.PunchPoint = New PointF(source.SnippitInfo.PivotPunchX, source.SnippitInfo.PivotPunchY)
        fields.Controls.Add(punchBox)
        fields.Controls.Add(placePunch)
        fields.Controls.Add(testLead)
        fields.Controls.Add(New Label With {.Text = "Leads, on the end piece of a chain (2, 3, 4 or more pieces, each attached to the one before): put the green reference point on the leading point (a fist, a foot), " &
                                                     "then click Place Target and click where it should go. When the first piece's trigger turns on, the point travels straight to the target in the first piece's swing time and back home when it turns off; every joint bends to follow. " &
                                                     "Only the first piece's Other/up limit is used (for its timing). Test Lead plays it here.",
                                             .ForeColor = Color.White, .Width = 310, .Height = 168})
        AddHandler attachTarget.SelectedIndexChanged, Sub() UpdatePunchState()
        AddHandler punchBox.CheckedChanged, Sub() UpdatePunchState()
        AddHandler placePunch.Click, Sub()
                                         StopLeadTest()
                                         canvas.PlacingPunch = Not canvas.PlacingPunch
                                         placePunch.Text = If(canvas.PlacingPunch, "Click where the point should go", "Place Target")
                                     End Sub
        AddHandler canvas.PunchPlaced, Sub()
                                           punchPlaced = True
                                           placePunch.Text = "Place Target"
                                       End Sub
        AddHandler testLead.Click, AddressOf ToggleLeadTest
        AddHandler leadTimer.Tick, AddressOf LeadTestTick
        UpdatePunchState()
        fields.Controls.Add(SectionHeader("STRIKE A PHYSICS PIVOT"))
        strikeBox.ForeColor = Color.White : strikeBox.AutoSize = False : strikeBox.Width = 310 : strikeBox.Height = 26
        fields.Controls.Add(strikeBox)
        strikeTarget.DropDownStyle = ComboBoxStyle.DropDownList
        For Each candidate As Illumination.BulbInfo In strikeCandidates
            strikeTarget.Items.Add(candidate.Name)
        Next
        Dim savedTarget As Integer = strikeTarget.FindStringExact(source.SnippitInfo.PivotStrikeTarget)
        strikeTarget.SelectedIndex = If(savedTarget >= 0, savedTarget, If(strikeTarget.Items.Count > 0, 0, -1))
        strikeBox.Checked = savedTarget >= 0
        SetupNumber(strikeStrength, 1D, 300D, CDec(source.SnippitInfo.PivotStrikeStrength), 0)
        fields.Controls.Add(FieldRow("Target pivot", strikeTarget))
        fields.Controls.Add(FieldRow("Strike strength (%)", strikeStrength))
        strikeContactBox.ForeColor = Color.White : strikeContactBox.AutoSize = False : strikeContactBox.Width = 310 : strikeContactBox.Height = 26
        strikeContactBox.Checked = source.SnippitInfo.PivotStrikeContact
        fields.Controls.Add(strikeContactBox)
        strikeDirection.DropDownStyle = ComboBoxStyle.DropDownList
        strikeDirection.Items.AddRange(New Object() {"Clockwise", "Counter-clockwise"})
        strikeDirection.SelectedIndex = If(source.SnippitInfo.PivotStrikeDirection < 0, 1, 0)
        fields.Controls.Add(FieldRow("Spin direction", strikeDirection))
        fields.Controls.Add(New Label With {.Text = "Contact on: this pivot's shape must hit the target to spin it. Contact off: each kick up spins the target (no touching needed); a faster kick spins it harder. Turn on Physics impact only for the target; its friction sets how fast it slows.",
                                             .ForeColor = Color.White, .Width = 310, .Height = 98})
        AddHandler strikeContactBox.CheckedChanged, Sub() UpdateStrikeState()
        fields.Controls.Add(testStrike)
        AddHandler strikeBox.CheckedChanged, Sub() UpdateStrikeState()
        AddHandler strikeTarget.SelectedIndexChanged, Sub() UpdateStrikeState()
        AddHandler testStrike.Click, AddressOf StartStrikeTest
        AddHandler strikeTimer.Tick, AddressOf StrikeTestTick
        Dim save As New Button With {.Text = "Save Pivot Animation", .DialogResult = DialogResult.OK, .Width = 310, .Height = 32}
        Dim cancel As New Button With {.Text = "Cancel", .DialogResult = DialogResult.Cancel, .Width = 310, .Height = 32}
        Dim actions As New TableLayoutPanel With {.Dock = DockStyle.Bottom, .Height = 44, .ColumnCount = 2,
                                                  .Padding = New Padding(10, 5, 10, 0)}
        actions.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 55.0F))
        actions.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 45.0F))
        save.Dock = DockStyle.Fill : cancel.Dock = DockStyle.Fill
        save.Margin = New Padding(0, 0, 4, 0) : cancel.Margin = New Padding(4, 0, 0, 0)
        actions.Controls.Add(save, 0, 0) : actions.Controls.Add(cancel, 1, 0)
        sidebar.Controls.Add(fields) : sidebar.Controls.Add(actions)
        AddHandler triggerType.SelectedIndexChanged, AddressOf TriggerTypeChanged
        AddHandler physicsOnlyBox.CheckedChanged, AddressOf PhysicsOnlyChanged
        AddHandler save.Click, AddressOf SaveValues
        Controls.Add(canvas) : Controls.Add(sidebar) : canvas.Dock = DockStyle.Fill
        AcceptButton = save : CancelButton = cancel
        TriggerTypeChanged(Nothing, EventArgs.Empty)
        UpdatePhysicsOnlyState()
    End Sub

    ' Positions work with on/off triggers only: ROM solenoid, ROM lamp, B2S ID and SW.
    Private Function PositionsActive() As Boolean
        Return Not physicsOnlyBox.Checked AndAlso ReverseTriggerAllowed() AndAlso positionCount.Value >= 2
    End Function

    Private Function ArcActive() As Boolean
        Return PositionsActive() AndAlso positionArcBox.Checked
    End Function

    ' Angle of arc position index (0 = first ID on the down arm, count - 1 = last ID on the up arm).
    Private Function ArcAngle(ByVal index As Integer) As Single
        Dim lastIndex As Integer = Math.Max(1, CInt(positionCount.Value) - 1)
        Return CSng(downAngle.Value) + (CSng(upAngle.Value) - CSng(downAngle.Value)) * index / lastIndex
    End Function

    Private Sub UpdatePositionState()
        Dim available As Boolean = Not physicsOnlyBox.Checked AndAlso ReverseTriggerAllowed()
        positionCount.Enabled = available
        Dim active As Boolean = PositionsActive()
        Dim arc As Boolean = ArcActive()
        positionArcBox.Enabled = active
        ' The arc's ends come from the two arms, so the drawn position and turn direction are not used.
        positionStart.Enabled = active AndAlso Not arc
        positionDirection.Enabled = active AndAlso Not arc
        previewNextPosition.Enabled = active
        canvas.ShowArms = arc
        canvas.ArmDownAngle = CSng(downAngle.Value)
        canvas.ArmUpAngle = CSng(upAngle.Value)
        If active Then
            positionStart.Maximum = positionCount.Value
            Dim lastID As Integer = CInt(triggerID.Value) + CInt(positionCount.Value) - 1
            If arc Then
                positionRangeLabel.Text = "ID " & CInt(triggerID.Value).ToString() & " = down arm (" & downAngle.Value.ToString("0.#") & "°), ID " &
                                          lastID.ToString() & " = up arm (" & upAngle.Value.ToString("0.#") & "°). Each step turns " &
                                          (Math.Abs(CDbl(upAngle.Value - downAngle.Value)) / CDbl(positionCount.Value - 1D)).ToString("0.##") & " degrees."
            Else
                positionRangeLabel.Text = "Position 1 = ID " & CInt(triggerID.Value).ToString() & ", position " & CInt(positionCount.Value).ToString() &
                                          " = ID " & lastID.ToString() & ". Each step turns " &
                                          (360.0R / CDbl(positionCount.Value)).ToString("0.##") & " degrees."
            End If
        ElseIf Not available Then
            positionRangeLabel.Text = "Positions need a ROM solenoid, ROM lamp, B2S ID or SW trigger."
        Else
            positionRangeLabel.Text = "Positions off: the pivot swings between its down and up angles."
        End If
        ' A turning disc has no down/up swing, automatic swing or reverse trigger.
        If active Then
            If automaticBox.Checked Then automaticBox.Checked = False
            StopAutomaticPreview()
        End If
        automaticBox.Enabled = Not physicsOnlyBox.Checked AndAlso Not active
        downAngle.Enabled = Not physicsOnlyBox.Checked AndAlso (Not active OrElse arc)
        upAngle.Enabled = Not physicsOnlyBox.Checked AndAlso (Not active OrElse arc)
        reverseBox.Enabled = Not physicsOnlyBox.Checked AndAlso ReverseTriggerAllowed() AndAlso Not active
        UpdateStartUpEnabled()
    End Sub

    Private Sub PreviewNextPositionClicked(ByVal sender As Object, ByVal e As EventArgs)
        If Not PositionsActive() Then Return
        StopSpinTest()
        StopStrikeTest(False)
        If previewRunning AndAlso previewLoops Then StopAutomaticPreview()
        previewTimer.Stop()
        previewClock.Reset()
        If ArcActive() Then
            ' Step along the arc and bounce back at each arm, like the pointer moving left and right.
            Dim lastIndex As Integer = CInt(positionCount.Value) - 1
            If previewArcIndex < 0 OrElse previewArcIndex > lastIndex Then
                previewArcIndex = 0 : previewArcStep = 1
            Else
                If previewArcIndex + previewArcStep > lastIndex OrElse previewArcIndex + previewArcStep < 0 Then previewArcStep = -previewArcStep
                previewArcIndex += previewArcStep
            End If
            previewRunning = True
            previewLoops = False
            previewPositionStep = True
            StartPreviewLeg(previewCurrentAngle, ArcAngle(previewArcIndex))
            Return
        End If
        Dim stepAngle As Single = CSng(360.0R / CDbl(positionCount.Value)) * If(positionDirection.SelectedIndex = 1, -1.0F, 1.0F)
        ' A click during a step adds one more position to where that step was going.
        Dim baseAngle As Single = If(previewRunning AndAlso previewPositionStep, previewTargetAngle, previewCurrentAngle)
        previewRunning = True
        previewLoops = False
        previewPositionStep = True
        StartPreviewLeg(previewCurrentAngle, baseAngle + stepAngle)
    End Sub

    Private Function SelectedStrikeTarget() As Illumination.BulbInfo
        If strikeTarget.SelectedIndex < 0 OrElse strikeTarget.SelectedIndex >= strikeCandidates.Count Then Return Nothing
        Return strikeCandidates(strikeTarget.SelectedIndex)
    End Function

    Private Sub UpdateStrikeState()
        Dim available As Boolean = Not physicsOnlyBox.Checked AndAlso strikeCandidates.Count > 0
        strikeBox.Enabled = available
        Dim active As Boolean = available AndAlso strikeBox.Checked
        strikeTarget.Enabled = active
        strikeStrength.Enabled = active
        strikeContactBox.Enabled = active
        strikeDirection.Enabled = active AndAlso Not strikeContactBox.Checked
        testStrike.Enabled = active AndAlso SelectedStrikeTarget() IsNot Nothing
        If Not active Then StopStrikeTest(False)
        Dim target As Illumination.BulbInfo = If(active, SelectedStrikeTarget(), Nothing)
        If target Is Nothing Then
            canvas.StrikeImage = Nothing
        Else
            canvas.StrikeImage = target.Image
            canvas.StrikeBounds = New RectangleF(target.Location.X, target.Location.Y,
                                                 Math.Max(1, target.Size.Width), Math.Max(1, target.Size.Height))
            canvas.StrikePivot = New PointF(target.SnippitInfo.PivotX, target.SnippitInfo.PivotY)
        End If
        If Not strikeRunning Then canvas.StrikeAngle = 0.0F
    End Sub

    ' Builds the same collision outline the Server builds from the authored size.
    Private Shared Function BuildStrikeShape(ByVal source As Image, ByVal authoredSize As Size,
                                             ByVal pivot As PointF) As PhysicsPreview.B2SData.PivotStrikeShape
        If source Is Nothing OrElse authoredSize.Width <= 0 OrElse authoredSize.Height <= 0 Then Return Nothing
        Dim maskWidth As Integer = Math.Max(1, Math.Min(512, authoredSize.Width))
        Dim maskHeight As Integer = Math.Max(1, Math.Min(512, authoredSize.Height))
        Dim alpha(maskWidth * maskHeight - 1) As Byte
        Dim hasSolid As Boolean = False
        Using bitmap As New Bitmap(maskWidth, maskHeight, System.Drawing.Imaging.PixelFormat.Format32bppArgb)
            Using graphics As Graphics = Graphics.FromImage(bitmap)
                graphics.CompositingMode = CompositingMode.SourceCopy
                graphics.CompositingQuality = CompositingQuality.HighQuality
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality
                graphics.Clear(Color.Transparent)
                graphics.DrawImage(source, New Rectangle(0, 0, maskWidth, maskHeight))
            End Using
            Dim data As System.Drawing.Imaging.BitmapData = bitmap.LockBits(New Rectangle(0, 0, maskWidth, maskHeight),
                System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb)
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
        If Not hasSolid Then Return Nothing
        Dim contour As PointF() = PhysicsPreview.B2SData.BuildPhysicsContour(alpha, maskWidth, maskHeight, pivot.X, pivot.Y)
        If contour Is Nothing Then Return Nothing
        Dim shape As New PhysicsPreview.B2SData.PivotStrikeShape(contour, maskWidth, maskHeight, pivot.X, pivot.Y)
        Return If(shape.IsUsable, shape, Nothing)
    End Function

    Private Sub StartStrikeTest(ByVal sender As Object, ByVal e As EventArgs)
        Dim target As Illumination.BulbInfo = SelectedStrikeTarget()
        If target Is Nothing Then Return
        StopStrikeTest(False)
        StopAutomaticPreview()
        strikeDownValue = CSng(downAngle.Value)
        strikeUpValue = If(automaticBox.Checked, CSng(upAngle.Value), DirectedUpAngle())
        If Math.Abs(strikeUpValue - strikeDownValue) < 0.1F Then
            MessageBox.Show(Me, "Choose two different angles so this pivot can swing into the target.", "Test Strike", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        strikeDriverShape = BuildStrikeShape(snippet.Image, snippet.Size, canvas.Pivot)
        strikeTargetShape = BuildStrikeShape(target.Image, target.Size, New PointF(target.SnippitInfo.PivotX, target.SnippitInfo.PivotY))
        If strikeContactBox.Checked AndAlso (strikeDriverShape Is Nothing OrElse strikeTargetShape Is Nothing) Then
            MessageBox.Show(Me, "One of the two images has no solid pixels to collide with.", "Test Strike", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        strikeTestTarget = target
        strikeKick.Reset()
        strikeTargetAngle = 0.0F
        strikeTargetVelocity = 0.0F
        strikeDriverAngle = strikeDownValue
        strikeTimeMs = 0.0R
        strikeLastClockMs = 0.0R
        strikeRunning = True
        testStrike.Text = "Stop Test"
        RemoveHandler testStrike.Click, AddressOf StartStrikeTest
        AddHandler testStrike.Click, AddressOf StopStrikeTestClicked
        SetPreviewAngle(strikeDriverAngle)
        canvas.StrikeAngle = 0.0F
        strikeClock.Restart()
        strikeTimer.Start()
    End Sub

    Private Sub StopStrikeTestClicked(ByVal sender As Object, ByVal e As EventArgs)
        StopStrikeTest(True)
    End Sub

    Private Sub StopStrikeTest(ByVal keepPose As Boolean)
        If Not strikeRunning Then Return
        strikeTimer.Stop()
        strikeClock.Reset()
        strikeRunning = False
        testStrike.Text = "Test Strike"
        RemoveHandler testStrike.Click, AddressOf StopStrikeTestClicked
        AddHandler testStrike.Click, AddressOf StartStrikeTest
        If Not keepPose Then
            canvas.StrikeAngle = 0.0F
            SetPreviewAngle(0.0F)
        End If
    End Sub

    ' Swing up then back down at the saved swing time, stepping 1 ms at a time
    ' like the Server: move both pivots, then resolve the strike.
    Private Function StrikeDriverAngleAt(ByVal timeMs As Double) As Single
        Dim swing As Double = CDbl(duration.Value)
        Dim legStart As Single, legEnd As Single, legTime As Double
        If timeMs < swing Then
            legStart = strikeDownValue : legEnd = strikeUpValue : legTime = timeMs
        Else
            legStart = strikeUpValue : legEnd = strikeDownValue : legTime = timeMs - swing
        End If
        Dim progress As Single = CSng(Math.Max(0.0R, Math.Min(1.0R, legTime / swing)))
        Dim eased As Single = progress * progress * (3.0F - 2.0F * progress)
        Return legStart + (legEnd - legStart) * eased
    End Function

    Private Sub StrikeTestTick(ByVal sender As Object, ByVal e As EventArgs)
        If Not strikeRunning OrElse strikeTestTarget Is Nothing Then Return
        Dim nowMs As Double = strikeClock.Elapsed.TotalMilliseconds
        Dim steps As Integer = CInt(Math.Min(100.0R, Math.Floor(nowMs - strikeLastClockMs)))
        If steps <= 0 Then Return
        strikeLastClockMs += steps
        Dim driverBounds As New RectangleF(snippet.Location.X, snippet.Location.Y, Math.Max(1, snippet.Size.Width), Math.Max(1, snippet.Size.Height))
        Dim targetBounds As New RectangleF(strikeTestTarget.Location.X, strikeTestTarget.Location.Y,
                                           Math.Max(1, strikeTestTarget.Size.Width), Math.Max(1, strikeTestTarget.Size.Height))
        Dim friction As Single = Math.Max(0.0F, strikeTestTarget.SnippitInfo.PivotPhysicsFriction)
        Const stepSeconds As Single = 0.001F
        For index As Integer = 1 To steps
            strikeTimeMs += 1.0R
            Dim previousDriverAngle As Single = strikeDriverAngle
            strikeDriverAngle = StrikeDriverAngleAt(strikeTimeMs)
            With strikeTestTarget.SnippitInfo
                AdvanceTestPivot(strikeTargetAngle, strikeTargetVelocity, stepSeconds, .PivotWeightEnabled,
                                 (.PivotWeightX - .PivotX) * targetBounds.Width, (.PivotWeightY - .PivotY) * targetBounds.Height,
                                 .PivotWeightStrength, friction)
            End With
            Dim delta As Single
            If strikeContactBox.Checked Then
                delta = PhysicsPreview.B2SData.PivotStrikeAngularDelta(
                    strikeDriverShape, driverBounds, strikeDriverAngle, (strikeDriverAngle - previousDriverAngle) / stepSeconds,
                    strikeTargetShape, targetBounds, strikeTargetAngle, strikeTargetVelocity, CSng(strikeStrength.Value))
            Else
                Dim kickSpeed As Single = strikeKick.Advance(strikeDriverAngle - previousDriverAngle, stepSeconds,
                                                             Math.Sign(strikeUpValue - strikeDownValue))
                delta = PhysicsPreview.B2SData.PivotKickAngularDelta(kickSpeed, If(strikeDirection.SelectedIndex = 1, -1, 1),
                                                                     CSng(strikeStrength.Value))
            End If
            If delta <> 0.0F Then strikeTargetVelocity = Math.Max(-2160.0F, Math.Min(2160.0F, strikeTargetVelocity + delta))
        Next
        SetPreviewAngle(strikeDriverAngle)
        canvas.StrikeAngle = strikeTargetAngle
        Dim swingDone As Boolean = strikeTimeMs >= 2.0R * CDbl(duration.Value)
        Dim targetResting As Boolean = strikeTargetVelocity = 0.0F
        If strikeTestTarget.SnippitInfo.PivotWeightEnabled Then
            With strikeTestTarget.SnippitInfo
                targetResting = targetResting AndAlso Math.Abs(PhysicsPreview.B2SData.PivotWeightAngularAcceleration(
                    strikeTargetAngle, (.PivotWeightX - .PivotX) * targetBounds.Width, (.PivotWeightY - .PivotY) * targetBounds.Height,
                    .PivotWeightStrength)) < 0.5F
            End With
        End If
        If swingDone AndAlso (targetResting OrElse strikeTimeMs > 2.0R * CDbl(duration.Value) + 15000.0R) Then
            StopStrikeTest(True)
        End If
    End Sub

    Private Sub PhysicsOnlyChanged(ByVal sender As Object, ByVal e As EventArgs)
        UpdatePhysicsOnlyState()
    End Sub

    Private Sub UpdatePhysicsOnlyState()
        Dim physicsOnly As Boolean = physicsOnlyBox.Checked
        If physicsOnly Then
            enabledBox.Checked = True
            automaticBox.Checked = False
            StopAutomaticPreview()
        End If
        canvas.PhysicsOnlyMode = physicsOnly
        automaticBox.Enabled = Not physicsOnly
        downAngle.Enabled = Not physicsOnly
        upAngle.Enabled = Not physicsOnly
        duration.Enabled = Not physicsOnly
        randomStrength.Enabled = Not physicsOnly
        triggerType.Enabled = Not physicsOnly
        triggerID.Enabled = Not physicsOnly AndAlso triggerType.SelectedIndex > 0 AndAlso triggerType.SelectedIndex <> 4
        downTrigger.Enabled = Not physicsOnly AndAlso triggerType.SelectedIndex = 0
        upTrigger.Enabled = downTrigger.Enabled
        reverseBox.Enabled = Not physicsOnly AndAlso ReverseTriggerAllowed()
        UpdateStartUpEnabled()
        automaticPreview.Visible = Not physicsOnly AndAlso automaticBox.Checked
        weightBox.Enabled = physicsOnly
        weightStrength.Enabled = physicsOnly AndAlso weightBox.Checked
        placeWeight.Enabled = physicsOnly AndAlso weightBox.Checked
        testSpin.Enabled = physicsOnly
        impactResponse.Enabled = physicsOnly
        knockdownAngle.Enabled = physicsOnly AndAlso impactResponse.SelectedIndex > 0
        knockdownTime.Enabled = knockdownAngle.Enabled
        resetDelay.Enabled = physicsOnly AndAlso impactResponse.SelectedIndex = 2
        bounceBox.Enabled = resetDelay.Enabled
        bounceHeight.Enabled = resetDelay.Enabled AndAlso bounceBox.Checked
        bounceForward.Enabled = bounceHeight.Enabled
        bounceTime.Enabled = bounceHeight.Enabled
        canvas.ShowWeight = physicsOnly AndAlso weightBox.Checked
        If Not canvas.ShowWeight Then
            canvas.PlacingWeight = False
            placeWeight.Text = "Place Counterweight"
        End If
        If Not physicsOnly Then StopSpinTest()
        UpdateStrikeState()
        UpdatePositionState()
    End Sub

    ' Spins this physics pivot at 900 deg/s and shows it slow down, using the
    ' counterweight and friction the Server uses.
    Private Sub ToggleSpinTest(ByVal sender As Object, ByVal e As EventArgs)
        If spinRunning Then
            StopSpinTest()
            Return
        End If
        StopStrikeTest(False)
        StopAutomaticPreview()
        canvas.PlacingWeight = False
        placeWeight.Text = "Place Counterweight"
        spinAngle = 0.0F
        spinVelocity = 900.0F
        spinTimeMs = 0.0R
        spinLastClockMs = 0.0R
        spinBody = Nothing
        If impactResponse.SelectedIndex > 0 Then
            ' Knock down (and reset): the same response the Server runs when this pivot is hit.
            spinBody = New PhysicsPreview.B2SPictureBox With {
                .PivotPhysicsEnabled = True, .RotationAngle = 0.0F,
                .PivotPhysicsResponseMode = impactResponse.SelectedIndex,
                .PivotPhysicsKnockdownAngle = CSng(knockdownAngle.Value),
                .PivotPhysicsKnockdownDuration = CInt(knockdownTime.Value),
                .PivotPhysicsResetDelay = CInt(resetDelay.Value),
                .PivotPhysicsBounce = SpinBounce(), .PivotPhysicsBounceForward = SpinForward(), .PivotPhysicsBounceTime = CInt(bounceTime.Value)}
            spinBody.ApplyPivotPhysicsAngularImpulse(900.0F)
        End If
        spinRunning = True
        testSpin.Text = "Stop Test Spin"
        SetPreviewAngle(0.0F)
        spinClock.Restart()
        spinTimer.Start()
    End Sub

    Private Function SpinBounce() As Single
        Return If(bounceBox.Checked AndAlso impactResponse.SelectedIndex = 2, CSng(bounceHeight.Value), 0.0F)
    End Function

    Private Function SpinForward() As Single
        Return If(bounceBox.Checked AndAlso impactResponse.SelectedIndex = 2, CSng(bounceForward.Value), 0.0F)
    End Function

    Private Sub StopSpinTest()
        If Not spinRunning Then Return
        spinTimer.Stop()
        spinClock.Reset()
        spinRunning = False
        spinBody = Nothing
        testSpin.Text = "Test Spin"
    End Sub

    Private Sub SpinTestTick(ByVal sender As Object, ByVal e As EventArgs)
        If Not spinRunning Then Return
        Dim nowMs As Double = spinClock.Elapsed.TotalMilliseconds
        Dim steps As Integer = CInt(Math.Min(100.0R, Math.Floor(nowMs - spinLastClockMs)))
        If steps <= 0 Then Return
        spinLastClockMs += steps
        If spinBody IsNot Nothing Then
            For index As Integer = 1 To steps
                spinTimeMs += 1.0R
                spinBody.AdvancePhysicsPivot(0.001R)
            Next
            spinAngle = spinBody.RotationAngle
            SetPreviewAngle(spinAngle)
            Dim settle As Double = 2.0R * CDbl(knockdownTime.Value) + If(impactResponse.SelectedIndex = 2, CDbl(resetDelay.Value), 0.0R) +
                                   PivotPunchMath.ReturnBounceTime(SpinBounce(), SpinForward(), CInt(bounceTime.Value)) + 200.0R
            If spinTimeMs > settle Then StopSpinTest()
            Return
        End If
        Dim friction As Single = Math.Max(0.0F, snippet.SnippitInfo.PivotPhysicsFriction)
        Dim moving As Boolean = True
        For index As Integer = 1 To steps
            spinTimeMs += 1.0R
            moving = AdvanceTestPivot(spinAngle, spinVelocity, 0.001R, weightBox.Checked,
                                      (canvas.WeightPoint.X - canvas.Pivot.X) * Math.Max(1, snippet.Size.Width),
                                      (canvas.WeightPoint.Y - canvas.Pivot.Y) * Math.Max(1, snippet.Size.Height),
                                      CSng(weightStrength.Value), friction)
        Next
        SetPreviewAngle(spinAngle)
        If Not moving OrElse spinTimeMs > 30000.0R Then StopSpinTest()
    End Sub

    ' One 1 ms free-spin step, matching the Server's AdvancePhysicsPivot.
    Private Shared Function AdvanceTestPivot(ByRef angle As Single, ByRef velocity As Single, ByVal elapsed As Double,
                                             ByVal useWeight As Boolean, ByVal armX As Single, ByVal armY As Single,
                                             ByVal strength As Single, ByVal friction As Single) As Boolean
        If useWeight Then
            Return PhysicsPreview.B2SData.AdvanceWeightedPivot(angle, velocity, elapsed, armX, armY, strength, friction)
        End If
        If Math.Abs(velocity) < 0.0001F Then Return False
        angle = CSng((angle + velocity * elapsed) Mod 360.0R)
        velocity = CSng(velocity * Math.Exp(-friction * elapsed))
        If Math.Abs(velocity) < 0.01F Then velocity = 0.0F
        Return True
    End Function

    Private Sub CanvasPointEditStarted(ByVal sender As Object, ByVal e As MouseEventArgs)
        If e.Button <> MouseButtons.Left Then Return
        StopLeadTest()
        StopSpinTest()
        StopStrikeTest(False)
        StopAutomaticPreview()
        SetPreviewAngle(0.0F)
    End Sub

    Private Sub ToggleAutomaticPreview(ByVal sender As Object, ByVal e As EventArgs)
        ' Only a running automatic swing is stopped here. A one-time Down/Up
        ' position preview falls through so the automatic swing starts.
        If previewRunning AndAlso previewLoops Then
            StopAutomaticPreview()
            Return
        End If
        If Not automaticBox.Checked Then Return
        StopLeadTest()
        StopStrikeTest(False)
        If downAngle.Value = upAngle.Value Then
            MessageBox.Show(Me, "Choose two different angles to preview the automatic swing.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        previewRunning = True
        previewLoops = True
        previewPositionStep = False
        automaticPreview.Text = "Stop Automatic Preview"
        SetPreviewAngle(CSng(downAngle.Value))
        StartPreviewLeg(CSng(downAngle.Value), CSng(upAngle.Value))
    End Sub

    Private Sub StartPositionPreview(ByVal targetAngle As Single, ByVal isUp As Boolean)
        StopLeadTest()
        StopSpinTest()
        If strikeRunning Then
            StopStrikeTest(False)
            previewCurrentAngle = 0.0F
        End If
        previewTimer.Stop()
        previewClock.Reset()
        previewRunning = True
        previewLoops = False
        previewPositionStep = False
        previewArcIndex = -1
        previewOneShotUp = isUp
        automaticPreview.Text = "Automatic Preview"
        StartPreviewLeg(previewCurrentAngle, targetAngle)
    End Sub

    Private Sub StartPreviewLeg(ByVal startAngle As Single, ByVal targetAngle As Single)
        previewStartAngle = startAngle
        previewTargetAngle = targetAngle
        previewClock.Restart()
        previewTimer.Start()
    End Sub

    Private Sub AutomaticPreviewTick(ByVal sender As Object, ByVal e As EventArgs)
        Dim progress As Single = CSng(Math.Min(1.0R, previewClock.Elapsed.TotalMilliseconds / CDbl(duration.Value)))
        Dim eased As Single = progress * progress * (3.0F - 2.0F * progress)
        SetPreviewAngle(previewStartAngle + (previewTargetAngle - previewStartAngle) * eased)
        If progress >= 1.0F Then
            SetPreviewAngle(previewTargetAngle)
            If previewLoops Then
                StartPreviewLeg(previewTargetAngle, If(Math.Abs(previewTargetAngle - CSng(upAngle.Value)) < 0.01F,
                                                        CSng(downAngle.Value), CSng(upAngle.Value)))
            Else
                previewTimer.Stop()
                previewClock.Reset()
                previewRunning = False
                previewPositionStep = False
            End If
        End If
    End Sub

    Private Sub PreviewSettingsChanged(ByVal sender As Object, ByVal e As EventArgs)
        If Not previewRunning Then Return
        ' A position step keeps its own target; the new swing time applies to the next step.
        If previewPositionStep Then Return
        If Not previewLoops Then
            ' One-time Down/Up preview: continue from the current angle to the
            ' requested position using the changed values.
            previewTimer.Stop()
            StartPreviewLeg(previewCurrentAngle, If(previewOneShotUp, CSng(upAngle.Value), CSng(downAngle.Value)))
            Return
        End If
        previewTimer.Stop()
        SetPreviewAngle(CSng(downAngle.Value))
        If downAngle.Value = upAngle.Value Then
            StopAutomaticPreview()
        Else
            StartPreviewLeg(CSng(downAngle.Value), CSng(upAngle.Value))
        End If
    End Sub

    Private Sub StopAutomaticPreview()
        previewTimer.Stop()
        previewClock.Reset()
        previewRunning = False
        previewLoops = False
        previewPositionStep = False
        previewArcIndex = -1
        automaticPreview.Text = "Automatic Preview"
        SetPreviewAngle(0.0F)
    End Sub

    Private Sub SetPreviewAngle(ByVal angle As Single)
        previewCurrentAngle = angle
        canvas.PreviewAngle = angle
    End Sub

    Protected Overrides Sub OnFormClosed(ByVal e As FormClosedEventArgs)
        StopLeadTest()
        leadTimer.Dispose()
        StopSpinTest()
        spinTimer.Dispose()
        StopStrikeTest(True)
        strikeTimer.Dispose()
        StopAutomaticPreview()
        previewTimer.Dispose()
        MyBase.OnFormClosed(e)
    End Sub

    Private Shared Sub SetupNumber(ByVal box As NumericUpDown, ByVal min As Decimal, ByVal max As Decimal, ByVal value As Decimal, ByVal decimals As Integer)
        box.Minimum = min : box.Maximum = max : box.DecimalPlaces = decimals : box.Value = Math.Max(min, Math.Min(max, value)) : box.Dock = DockStyle.Fill
    End Sub
    Private Shared Function FieldRow(ByVal caption As String, ByVal control As Control) As TableLayoutPanel
        Dim row As New TableLayoutPanel With {.Width = 310, .Height = 34, .ColumnCount = 2, .Margin = New Padding(3)}
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 48.0F))
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 52.0F))
        row.Controls.Add(New Label With {.Text = caption, .ForeColor = Color.White, .Dock = DockStyle.Fill,
                                         .TextAlign = ContentAlignment.MiddleLeft}, 0, 0)
        control.Dock = DockStyle.Fill
        row.Controls.Add(control, 1, 0)
        Return row
    End Function

    Private Shared Function SectionHeader(ByVal caption As String) As Label
        Return New Label With {.Text = caption, .ForeColor = Color.FromArgb(105, 220, 255),
                               .Font = New Font(SystemFonts.MessageBoxFont, FontStyle.Bold),
                               .AutoSize = False, .Width = 310, .Height = 26,
                               .TextAlign = ContentAlignment.BottomLeft, .Margin = New Padding(3, 10, 3, 2)}
    End Function
    Private Sub SaveValues(ByVal sender As Object, ByVal e As EventArgs)
        If Not physicsOnlyBox.Checked AndAlso enabledBox.Checked AndAlso triggerType.SelectedIndex = 0 AndAlso (String.IsNullOrWhiteSpace(upTrigger.Text) OrElse String.IsNullOrWhiteSpace(downTrigger.Text)) Then
            MessageBox.Show(Me, "Enter both the Up and Down command names.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : DialogResult = DialogResult.None : Return
        End If
        If Not physicsOnlyBox.Checked AndAlso enabledBox.Checked AndAlso triggerType.SelectedIndex > 0 AndAlso triggerType.SelectedIndex <> 4 AndAlso triggerID.Value <= 0 Then
            MessageBox.Show(Me, "Choose the trigger ID.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : DialogResult = DialogResult.None : Return
        End If
        If Not physicsOnlyBox.Checked AndAlso enabledBox.Checked AndAlso triggerType.SelectedIndex = 4 AndAlso Not automaticBox.Checked Then
            MessageBox.Show(Me, "Turn on Automatic Pivot Point for a swing that starts with the backglass.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : DialogResult = DialogResult.None : Return
        End If
        If Not physicsOnlyBox.Checked AndAlso enabledBox.Checked AndAlso automaticBox.Checked AndAlso triggerType.SelectedIndex = 0 Then
            MessageBox.Show(Me, "Automatic Pivot Point needs a ROM solenoid, ROM lamp, or B2S ID with an on/off state.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : DialogResult = DialogResult.None : Return
        End If
        If Not physicsOnlyBox.Checked AndAlso enabledBox.Checked AndAlso automaticBox.Checked AndAlso Math.Abs(CSng(upAngle.Value - downAngle.Value)) < 0.1F Then
            MessageBox.Show(Me, "Choose two different angles for the automatic swing.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : DialogResult = DialogResult.None : Return
        End If
        If enabledBox.Checked AndAlso ArcActive() AndAlso Math.Abs(CSng(upAngle.Value - downAngle.Value)) < 0.1F Then
            MessageBox.Show(Me, "Choose two different end angles for the arc.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : DialogResult = DialogResult.None : Return
        End If
        Dim strikeName As String = String.Empty
        If Not physicsOnlyBox.Checked AndAlso enabledBox.Checked AndAlso strikeBox.Checked Then
            Dim target As Illumination.BulbInfo = SelectedStrikeTarget()
            If target Is Nothing Then
                MessageBox.Show(Me, "Choose the target pivot for the strike.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : DialogResult = DialogResult.None : Return
            End If
            If Not target.SnippitInfo.PivotPhysicsEnabled AndAlso
               MessageBox.Show(Me, target.Name & " does not have Physics impact only turned on, so it will not spin until you turn it on." &
                               Environment.NewLine & Environment.NewLine & "Save anyway?", "Pivot Animation",
                               MessageBoxButtons.YesNo, MessageBoxIcon.Information) <> DialogResult.Yes Then
                DialogResult = DialogResult.None : Return
            End If
            strikeName = target.Name.Trim()
        End If
        Dim attachName As String = String.Empty
        If enabledBox.Checked AndAlso attachTarget.SelectedIndex > 0 AndAlso attachTarget.SelectedIndex - 1 < attachCandidates.Count Then
            Dim parent As Illumination.BulbInfo = attachCandidates(attachTarget.SelectedIndex - 1)
            ' Walk up the chain: an arm may not end up attached to itself.
            Dim walker As Illumination.BulbInfo = parent
            Dim steps As Integer = 0
            While walker IsNot Nothing AndAlso steps < 32
                If walker Is snippet OrElse String.Equals(walker.Name.Trim(), snippet.Name.Trim(), StringComparison.OrdinalIgnoreCase) Then
                    MessageBox.Show(Me, parent.Name & " is already attached to this pivot. Two pivots can't be attached to each other.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : DialogResult = DialogResult.None : Return
                End If
                Dim nextName As String = walker.SnippitInfo.PivotAttachTo
                If Not String.IsNullOrWhiteSpace(nextName) AndAlso String.Equals(nextName.Trim(), snippet.Name.Trim(), StringComparison.OrdinalIgnoreCase) Then
                    MessageBox.Show(Me, parent.Name & " is already attached to this pivot. Two pivots can't be attached to each other.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : DialogResult = DialogResult.None : Return
                End If
                walker = If(String.IsNullOrWhiteSpace(nextName), Nothing,
                            attachCandidates.FirstOrDefault(Function(c) String.Equals(c.Name.Trim(), nextName.Trim(), StringComparison.OrdinalIgnoreCase)))
                steps += 1
            End While
            attachName = parent.Name.Trim()
        End If
        Dim punch As Boolean = punchBox.Checked AndAlso attachName.Length > 0
        If punch AndAlso Not punchPlaced Then
            MessageBox.Show(Me, "Click Place Target, then click where the point should go.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : DialogResult = DialogResult.None : Return
        End If
        ' An arc keeps both arm angles exactly as set.
        If Not physicsOnlyBox.Checked AndAlso Not automaticBox.Checked AndAlso Not ArcActive() Then upAngle.Value = CDec(DirectedUpAngle())
        With snippet.SnippitInfo
            .PivotAttachTo = attachName
            .PivotPunch = punch
            If punch Then .PivotPunchX = canvas.PunchPoint.X : .PivotPunchY = canvas.PunchPoint.Y
            .PivotStrikeTarget = strikeName
            .PivotStrikeStrength = CSng(strikeStrength.Value)
            .PivotStrikeContact = strikeContactBox.Checked
            .PivotStrikeDirection = If(strikeDirection.SelectedIndex = 1, -1, 1)
            .PivotAnimationEnabled = enabledBox.Checked : .PivotX = canvas.Pivot.X : .PivotY = canvas.Pivot.Y
            .PivotTipX = canvas.Tip.X : .PivotTipY = canvas.Tip.Y
            .PivotDownAngle = CSng(downAngle.Value) : .PivotUpAngle = CSng(upAngle.Value) : .PivotDuration = CInt(duration.Value)
            .PivotAutomaticOscillation = automaticBox.Checked AndAlso Not physicsOnlyBox.Checked
            .PivotPhysicsEnabled = physicsOnlyBox.Checked
            .PivotWeightEnabled = physicsOnlyBox.Checked AndAlso weightBox.Checked
            .PivotWeightX = canvas.WeightPoint.X : .PivotWeightY = canvas.WeightPoint.Y
            .PivotWeightStrength = CSng(weightStrength.Value)
            .PivotPhysicsResponseMode = Math.Max(0, impactResponse.SelectedIndex)
            .PivotPhysicsKnockdownAngle = CSng(knockdownAngle.Value)
            .PivotPhysicsKnockdownDuration = CInt(knockdownTime.Value)
            .PivotPhysicsResetDelay = CInt(resetDelay.Value)
            .PivotPhysicsBounce = If(bounceBox.Checked, CSng(bounceHeight.Value), 0.0F)
            .PivotPhysicsBounceForward = If(bounceBox.Checked, CSng(bounceForward.Value), 0.0F)
            .PivotPhysicsBounceTime = CInt(bounceTime.Value)
            .PivotRandomStrength = CSng(randomStrength.Value)
            .PivotTriggerType = triggerType.SelectedIndex : .PivotTriggerID = CInt(triggerID.Value)
            .PivotDownTrigger = downTrigger.Text.Trim() : .PivotUpTrigger = upTrigger.Text.Trim()
            .PivotTriggerReverse = reverseBox.Checked AndAlso Not physicsOnlyBox.Checked AndAlso ReverseTriggerAllowed() AndAlso Not PositionsActive()
            .PivotStartUp = startUpBox.Checked AndAlso StartUpAllowed()
            .PivotPositionCount = If(PositionsActive(), CInt(positionCount.Value), 0)
            .PivotPositionStart = CInt(Math.Max(1D, Math.Min(positionCount.Value, positionStart.Value)))
            .PivotPositionDirection = If(positionDirection.SelectedIndex = 1, -1, 1)
            .PivotPositionArc = ArcActive()
        End With
    End Sub

    Private Function DirectedUpAngle() As Single
        Dim downValue As Single = CSng(downAngle.Value)
        Dim amount As Single = Math.Abs(CSng(upAngle.Value) - downValue)
        If amount < 0.1F Then amount = Math.Max(1.0F, Math.Abs(CSng(upAngle.Value)))
        Dim dx As Double = canvas.Tip.X - canvas.Pivot.X
        Dim dy As Double = canvas.Tip.Y - canvas.Pivot.Y
        If dx * dx + dy * dy < 0.0001 Then Return CSng(upAngle.Value)
        Dim positive As Single = downValue + amount
        Dim negative As Single = downValue - amount
        Return If(RotatedTipY(dx, dy, positive) < RotatedTipY(dx, dy, negative), positive, negative)
    End Function

    Private Shared Function RotatedTipY(ByVal dx As Double, ByVal dy As Double, ByVal angle As Single) As Double
        Dim radians As Double = angle * Math.PI / 180.0R
        Return dx * Math.Sin(radians) + dy * Math.Cos(radians)
    End Function

    ' Only on/off triggers can be reversed: ROM solenoid, ROM lamp, B2S ID and SW.
    Private Function ReverseTriggerAllowed() As Boolean
        Dim index As Integer = triggerType.SelectedIndex
        Return index = 1 OrElse index = 2 OrElse index = 3 OrElse index = 5
    End Function

    ' Start in up position: same on/off triggers as Reverse; not for automatic swing,
    ' physics-only or position pivots (they have their own resting pose).
    Private Function StartUpAllowed() As Boolean
        Return Not physicsOnlyBox.Checked AndAlso Not automaticBox.Checked AndAlso ReverseTriggerAllowed() AndAlso Not PositionsActive()
    End Function

    Private Sub UpdateStartUpEnabled()
        startUpBox.Enabled = StartUpAllowed()
    End Sub

    ' Leads is only for a pivot that is attached to another one (the end piece of a chain).
    Private Sub UpdatePunchState()
        StopLeadTest()
        Dim attached As Boolean = attachTarget.SelectedIndex > 0
        punchBox.Enabled = attached
        placePunch.Enabled = attached AndAlso punchBox.Checked
        testLead.Enabled = attached AndAlso punchBox.Checked
        canvas.ShowPunch = attached AndAlso punchBox.Checked
        If Not canvas.ShowPunch Then
            canvas.PlacingPunch = False
            placePunch.Text = "Place Target"
        End If
        ShowChainAsDrawn()
    End Sub

    ' The pieces this one is attached to, first pivot first (this snippet not included).
    Private Function LeadChainParents() As List(Of Illumination.BulbInfo)
        Dim parents As New List(Of Illumination.BulbInfo)()
        If attachTarget.SelectedIndex <= 0 OrElse attachTarget.SelectedIndex - 1 >= attachCandidates.Count Then Return parents
        Dim walker As Illumination.BulbInfo = attachCandidates(attachTarget.SelectedIndex - 1)
        While walker IsNot Nothing AndAlso walker IsNot snippet AndAlso parents.Count < 31 AndAlso Not parents.Contains(walker)
            parents.Insert(0, walker)
            Dim nextName As String = walker.SnippitInfo.PivotAttachTo
            walker = If(String.IsNullOrWhiteSpace(nextName), Nothing,
                        attachCandidates.FirstOrDefault(Function(c) String.Equals(c.Name.Trim(), nextName.Trim(), StringComparison.OrdinalIgnoreCase)))
        End While
        Return parents
    End Function

    Private Shared Function PieceBounds(ByVal piece As Illumination.BulbInfo) As RectangleF
        Return New RectangleF(piece.Location.X, piece.Location.Y, Math.Max(1, piece.Size.Width), Math.Max(1, piece.Size.Height))
    End Function

    ' With Leads on, the other pieces of the chain are shown where they are drawn.
    Private Sub ShowChainAsDrawn()
        canvas.ChainParts.Clear()
        canvas.EditShift = PointF.Empty
        If canvas.ShowPunch Then
            For Each piece As Illumination.BulbInfo In LeadChainParents()
                canvas.ChainParts.Add(New PivotCanvas.ChainPart With {.Image = piece.Image, .Bounds = PieceBounds(piece),
                                      .Pivot = New PointF(piece.SnippitInfo.PivotX, piece.SnippitInfo.PivotY)})
            Next
        End If
        canvas.Invalidate()
    End Sub

    ' Test Lead with a contact strike (Strikes a physics pivot + Contact): the same strike the Server runs,
    ' with this end piece where the chain draws it, and the target's own Impact response.
    Private leadStrikeBody As PhysicsPreview.B2SPictureBox
    Private leadStrikeDriverShape As PhysicsPreview.B2SData.PivotStrikeShape
    Private leadStrikeTargetShape As PhysicsPreview.B2SData.PivotStrikeShape
    Private leadStrikeTargetBounds As RectangleF
    Private leadStrikeTimeMs As Double
    Private leadStrikeSettle As Double
    Private leadPoseAngle As Single
    Private leadPoseShift As PointF

    ' Poses the whole chain for the first pivot's swing progress 0..1 (PivotPunchMath, as the Server).
    Private Function ShowLeadPose(ByVal progress As Double) As Boolean
        Dim parents As List(Of Illumination.BulbInfo) = LeadChainParents()
        If parents.Count = 0 Then Return False
        Dim n As Integer = parents.Count + 1
        Dim hingeX(n) As Double, hingeY(n) As Double
        For i As Integer = 0 To n - 2
            Dim r As RectangleF = PieceBounds(parents(i))
            hingeX(i) = r.X + r.Width * parents(i).SnippitInfo.PivotX : hingeY(i) = r.Y + r.Height * parents(i).SnippitInfo.PivotY
        Next
        Dim own As RectangleF = canvas.SnippetBounds
        hingeX(n - 1) = own.X + own.Width * canvas.Pivot.X : hingeY(n - 1) = own.Y + own.Height * canvas.Pivot.Y
        hingeX(n) = own.X + own.Width * canvas.Tip.X : hingeY(n) = own.Y + own.Height * canvas.Tip.Y
        Dim linkX(n - 1) As Double, linkY(n - 1) As Double, rest(n - 1) As Double, angles(n - 1) As Double
        For i As Integer = 0 To n - 1
            linkX(i) = hingeX(i + 1) - hingeX(i) : linkY(i) = hingeY(i + 1) - hingeY(i)
            rest(i) = If(i < n - 1, parents(i).SnippitInfo.PivotDownAngle, CSng(downAngle.Value))
        Next
        Dim targetX As Double = own.X + own.Width * canvas.PunchPoint.X - hingeX(0)
        Dim targetY As Double = own.Y + own.Height * canvas.PunchPoint.Y - hingeY(0)
        If Not PivotPunchMath.SolveChain(linkX, linkY, rest, targetX, targetY, progress, angles) Then Return False
        canvas.ChainParts.Clear()
        Dim absolute As Double = 0.0R, jointX As Double = hingeX(0), jointY As Double = hingeY(0)
        For i As Integer = 0 To n - 1
            absolute += angles(i)
            Dim shift As New PointF(CSng(jointX - hingeX(i)), CSng(jointY - hingeY(i)))
            If i < n - 1 Then
                canvas.ChainParts.Add(New PivotCanvas.ChainPart With {.Image = parents(i).Image, .Bounds = PieceBounds(parents(i)),
                                      .Pivot = New PointF(parents(i).SnippitInfo.PivotX, parents(i).SnippitInfo.PivotY),
                                      .Angle = CSng(absolute), .Shift = shift})
                Dim radians As Double = absolute * Math.PI / 180.0R
                Dim dx As Double = hingeX(i + 1) - hingeX(i), dy As Double = hingeY(i + 1) - hingeY(i)
                jointX += dx * Math.Cos(radians) - dy * Math.Sin(radians)
                jointY += dx * Math.Sin(radians) + dy * Math.Cos(radians)
            Else
                canvas.EditShift = shift
                leadPoseShift = shift
                leadPoseAngle = CSng(absolute)
                SetPreviewAngle(CSng(absolute))
            End If
        Next
        canvas.Invalidate()
        Return True
    End Function

    Private Sub ToggleLeadTest(ByVal sender As Object, ByVal e As EventArgs)
        If leadRunning Then
            StopLeadTest()
            Return
        End If
        Dim parents As List(Of Illumination.BulbInfo) = LeadChainParents()
        If parents.Count = 0 Then Return
        If Not punchPlaced Then
            MessageBox.Show(Me, "Click Place Target, then click where the point should go.", "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : Return
        End If
        Dim first As Illumination.BulbInfo = parents(0)
        If Math.Abs(first.SnippitInfo.PivotUpAngle - first.SnippitInfo.PivotDownAngle) < 0.001F Then
            MessageBox.Show(Me, first.Name & " is the first piece of the chain. Give it different Rest/down and Other/up angles: its swing time sets how fast the point moves.",
                            "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information) : Return
        End If
        StopSpinTest()
        StopStrikeTest(False)
        StopAutomaticPreview()
        canvas.PlacingPunch = False
        placePunch.Text = "Place Target"
        If Not ShowLeadPose(0.0R) Then
            MessageBox.Show(Me, "Each piece needs its pivot point away from the next piece's pivot point (and the green point away from this piece's pivot point).",
                            "Pivot Animation", MessageBoxButtons.OK, MessageBoxIcon.Information)
            ShowChainAsDrawn() : Return
        End If
        leadDuration = Math.Max(10, first.SnippitInfo.PivotDuration)
        StartLeadStrike()
        leadRunning = True
        testLead.Text = "Stop Test Lead"
        leadClock.Restart()
        leadTimer.Start()
    End Sub

    ' The contact strike of this end piece, when "Strikes a physics pivot" and "Contact" are ticked.
    Private Sub StartLeadStrike()
        leadStrikeBody = Nothing
        leadStrikeTimeMs = 0.0R
        leadStrikeSettle = 0.0R
        canvas.StrikeAngle = 0.0F
        Dim target As Illumination.BulbInfo = If(strikeBox.Checked AndAlso strikeBox.Enabled AndAlso strikeContactBox.Checked, SelectedStrikeTarget(), Nothing)
        If target Is Nothing Then Return
        If Not target.SnippitInfo.PivotPhysicsEnabled Then
            MessageBox.Show(Me, target.Name & " needs Physics turned on to be struck. The arm runs without the strike.",
                            "Test Lead", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        leadStrikeDriverShape = BuildStrikeShape(snippet.Image, snippet.Size, canvas.Pivot)
        leadStrikeTargetShape = BuildStrikeShape(target.Image, target.Size, New PointF(target.SnippitInfo.PivotX, target.SnippitInfo.PivotY))
        If leadStrikeDriverShape Is Nothing OrElse leadStrikeTargetShape Is Nothing Then Return
        leadStrikeTargetBounds = New RectangleF(target.Location.X, target.Location.Y, Math.Max(1, target.Size.Width), Math.Max(1, target.Size.Height))
        Dim info As Illumination.SnippitInfo = target.SnippitInfo
        leadStrikeBody = New PhysicsPreview.B2SPictureBox With {
            .PivotPhysicsEnabled = True, .RotationAngle = 0.0F,
            .PivotPhysicsFriction = info.PivotPhysicsFriction,
            .PivotPhysicsResponseMode = info.PivotPhysicsResponseMode,
            .PivotPhysicsKnockdownAngle = info.PivotPhysicsKnockdownAngle,
            .PivotPhysicsKnockdownDuration = info.PivotPhysicsKnockdownDuration,
            .PivotPhysicsResetDelay = info.PivotPhysicsResetDelay,
            .PivotPhysicsBounce = info.PivotPhysicsBounce,
            .PivotPhysicsBounceForward = info.PivotPhysicsBounceForward,
            .PivotPhysicsBounceTime = info.PivotPhysicsBounceTime,
            .PivotWeightEnabled = info.PivotWeightEnabled,
            .PivotWeightArm = New PointF((info.PivotWeightX - info.PivotX) * leadStrikeTargetBounds.Width, (info.PivotWeightY - info.PivotY) * leadStrikeTargetBounds.Height),
            .PivotWeightStrength = info.PivotWeightStrength}
        If info.PivotPhysicsResponseMode > 0 Then
            leadStrikeSettle = 2.0R * Math.Max(10, Math.Min(5000, info.PivotPhysicsKnockdownDuration)) +
                               If(info.PivotPhysicsResponseMode = 2, Math.Max(0, Math.Min(30000, info.PivotPhysicsResetDelay)) +
                               PivotPunchMath.ReturnBounceTime(info.PivotPhysicsBounce, info.PivotPhysicsBounceForward, info.PivotPhysicsBounceTime), 0) + 200.0R
        End If
    End Sub

    ' Out to the target in the swing time, a short hold, then back home (smoothstep, as the Server's pivot swing).
    Private Sub LeadTestTick(ByVal sender As Object, ByVal e As EventArgs)
        Const hold As Double = 300.0R
        Dim elapsed As Double = leadClock.Elapsed.TotalMilliseconds
        Dim armDone As Double = leadDuration * 2.0R + hold
        Dim progress As Double
        If elapsed < leadDuration Then
            progress = PivotPunchMath.SwingProgress(elapsed / leadDuration)
        ElseIf elapsed < leadDuration + hold Then
            progress = 1.0R
        Else
            progress = PivotPunchMath.SwingProgress(Math.Max(0.0R, 1.0R - (elapsed - leadDuration - hold) / leadDuration))
        End If
        Dim previousAngle As Single = leadPoseAngle, previousShift As PointF = leadPoseShift
        ShowLeadPose(progress)
        If leadStrikeBody IsNot Nothing Then
            ' 1 ms steps like the Server: move the target, then resolve the strike with this piece where it is drawn.
            Dim steps As Integer = CInt(Math.Min(100.0R, Math.Floor(elapsed - leadStrikeTimeMs)))
            Dim own As RectangleF = canvas.SnippetBounds
            Dim lastAngle As Single = previousAngle, lastShift As PointF = previousShift
            For k As Integer = 1 To steps
                Dim f As Single = CSng(k / steps)
                Dim angle As Single = previousAngle + (leadPoseAngle - previousAngle) * f
                Dim shift As New PointF(previousShift.X + (leadPoseShift.X - previousShift.X) * f, previousShift.Y + (leadPoseShift.Y - previousShift.Y) * f)
                leadStrikeBody.AdvancePhysicsPivot(0.001R)
                Dim bounds As New RectangleF(own.X + shift.X, own.Y + shift.Y, own.Width, own.Height)
                Dim delta As Single = PhysicsPreview.B2SData.PivotStrikeAngularDelta(
                    leadStrikeDriverShape, bounds, angle, (angle - lastAngle) / 0.001F,
                    leadStrikeTargetShape, leadStrikeTargetBounds, leadStrikeBody.RotationAngle, leadStrikeBody.PhysicsAngularVelocity,
                    CSng(strikeStrength.Value), (shift.X - lastShift.X) / 0.001F, (shift.Y - lastShift.Y) / 0.001F)
                If delta <> 0.0F Then leadStrikeBody.ApplyPivotPhysicsAngularImpulse(delta)
                lastAngle = angle : lastShift = shift
            Next
            leadStrikeTimeMs += Math.Max(0, steps)
            canvas.StrikeAngle = leadStrikeBody.RotationAngle
            canvas.Invalidate()
        End If
        Dim finish As Double = armDone
        If leadStrikeBody IsNot Nothing Then
            finish = If(leadStrikeSettle > 0.0R, armDone + leadStrikeSettle,
                        If(leadStrikeBody.PhysicsAngularVelocity = 0.0F, armDone, armDone + 15000.0R))
        End If
        If elapsed >= finish Then StopLeadTest()
    End Sub

    Private Sub StopLeadTest()
        If Not leadRunning Then Return
        leadTimer.Stop()
        leadClock.Reset()
        leadRunning = False
        testLead.Text = "Test Lead"
        leadStrikeBody = Nothing
        canvas.StrikeAngle = 0.0F
        ShowChainAsDrawn()
        SetPreviewAngle(0.0F)
    End Sub
    Private Sub TriggerTypeChanged(ByVal sender As Object, ByVal e As EventArgs)
        reverseBox.Enabled = Not physicsOnlyBox.Checked AndAlso ReverseTriggerAllowed()
        UpdateStartUpEnabled()
        If physicsOnlyBox.Checked Then
            triggerID.Enabled = False : downTrigger.Enabled = False : upTrigger.Enabled = False
            Return
        End If
        Dim named As Boolean = (triggerType.SelectedIndex = 0)
        If triggerType.SelectedIndex = 4 Then automaticBox.Checked = True
        triggerID.Enabled = triggerType.SelectedIndex > 0 AndAlso triggerType.SelectedIndex <> 4
        downTrigger.Enabled = named : upTrigger.Enabled = named
        UpdatePositionState()
    End Sub

    Private Class PivotCanvas
        Inherits Control
        Public Enum PointMode
            Hinge
            Tip
            Weight
            Punch
        End Enum
        ' Leads: the other pieces of the chain, drawn behind this one (backglass pixels; Shift moves the hinge).
        Public Class ChainPart
            Public Image As Image
            Public Bounds As RectangleF
            Public Pivot As PointF
            Public Angle As Single
            Public Shift As PointF
        End Class
        Public ReadOnly ChainParts As New List(Of ChainPart)()
        ' How far this piece's hinge is moved by the pieces it rides on (backglass pixels).
        Private editShiftValue As PointF
        Public Property EditShift As PointF
            Get
                Return editShiftValue
            End Get
            Set(value As PointF)
                editShiftValue = value : Invalidate()
            End Set
        End Property
        ' Leads: where the point goes (this image's fractions, as drawn; it does not turn).
        Private punchValue As New PointF(0.9F, 0.5F)
        Private showPunchValue As Boolean
        Public PlacingPunch As Boolean
        Public Event PunchPlaced As EventHandler
        Public Property PunchPoint As PointF
            Get
                Return punchValue
            End Get
            Set(value As PointF)
                punchValue = value : Invalidate()
            End Set
        End Property
        Public Property ShowPunch As Boolean
            Get
                Return showPunchValue
            End Get
            Set(value As Boolean)
                showPunchValue = value : Invalidate()
            End Set
        End Property
        ' Counterweight marker of a physics pivot.
        Private weightValue As New PointF(0.5F, 1.0F)
        Private showWeightValue As Boolean
        Public PlacingWeight As Boolean
        Public Event WeightPlaced As EventHandler
        Public Property WeightPoint As PointF
            Get
                Return weightValue
            End Get
            Set(value As PointF)
                weightValue = value : Invalidate()
            End Set
        End Property
        Public Property ShowWeight As Boolean
            Get
                Return showWeightValue
            End Get
            Set(value As Boolean)
                showWeightValue = value : Invalidate()
            End Set
        End Property
        ' The weight marker turns with the image around the hinge.
        Private Function WeightScreenPoint(ByVal r As RectangleF) As PointF
            Dim px As Single = r.X + pivotValue.X * r.Width, py As Single = r.Y + pivotValue.Y * r.Height
            Dim wx As Single = r.X + weightValue.X * r.Width - px, wy As Single = r.Y + weightValue.Y * r.Height - py
            Dim radians As Double = angleValue * Math.PI / 180.0R
            Return New PointF(CSng(px + wx * Math.Cos(radians) - wy * Math.Sin(radians)),
                              CSng(py + wx * Math.Sin(radians) + wy * Math.Cos(radians)))
        End Function
        Public BackglassImage As Image
        Public SnippetBounds As RectangleF
        Public SourceImage As Image
        ' Strike target shown behind the edited pivot (backglass coordinates).
        Private strikeImageValue As Image
        Public StrikeBounds As RectangleF
        Public StrikePivot As PointF
        Private strikeAngleValue As Single
        Public Property StrikeImage As Image
            Get
                Return strikeImageValue
            End Get
            Set(value As Image)
                strikeImageValue = value : Invalidate()
            End Set
        End Property
        Public Property StrikeAngle As Single
            Get
                Return strikeAngleValue
            End Get
            Set(value As Single)
                strikeAngleValue = value : Invalidate()
            End Set
        End Property
        Private pivotValue As New PointF(0.5F, 0.5F), tipValue As New PointF(0.9F, 0.5F), angleValue As Single
        Private editPointValue As PointMode = PointMode.Hinge
        Private draggingPoint As Nullable(Of PointMode) = Nothing
        Private dragOffset As PointF = PointF.Empty
        Private zoom As Single = 1.0F
        Private pan As PointF = PointF.Empty
        Private panning As Boolean
        Private lastPanPoint As Point
        Private physicsOnlyValue As Boolean
        Public Property PhysicsOnlyMode As Boolean
            Get
                Return physicsOnlyValue
            End Get
            Set(value As Boolean)
                physicsOnlyValue = value
                If value Then
                    editPointValue = PointMode.Hinge
                    draggingPoint = Nothing
                End If
                Invalidate()
            End Set
        End Property
        Public Property EditPoint As PointMode
            Get
                Return editPointValue
            End Get
            Set(value As PointMode)
                editPointValue = value : Invalidate()
            End Set
        End Property
        Public Property Pivot As PointF
            Get
                Return pivotValue
            End Get
            Set(value As PointF)
                pivotValue = value
                Invalidate()
            End Set
        End Property
        Public Property Tip As PointF
            Get
                Return tipValue
            End Get
            Set(value As PointF)
                tipValue = value : Invalidate()
            End Set
        End Property
        Public WriteOnly Property PreviewAngle As Single
            Set(value As Single)
                angleValue = value
                Invalidate()
            End Set
        End Property
        ' Arc arms: the reference line turned to the down angle and to the up angle.
        Private showArmsValue As Boolean, armDownValue As Single, armUpValue As Single
        Public Property ShowArms As Boolean
            Get
                Return showArmsValue
            End Get
            Set(value As Boolean)
                showArmsValue = value : Invalidate()
            End Set
        End Property
        Public Property ArmDownAngle As Single
            Get
                Return armDownValue
            End Get
            Set(value As Single)
                armDownValue = value : Invalidate()
            End Set
        End Property
        Public Property ArmUpAngle As Single
            Get
                Return armUpValue
            End Get
            Set(value As Single)
                armUpValue = value : Invalidate()
            End Set
        End Property
        Public Sub New()
            DoubleBuffered = True
            BackColor = Color.FromArgb(28, 28, 32)
            Cursor = Cursors.Cross
            TabStop = True
        End Sub
        Public Sub ZoomAt(ByVal factor As Single, ByVal center As Point)
            If BackglassImage Is Nothing Then Return
            Dim nextZoom As Single = Math.Max(1.0F, Math.Min(10.0F, zoom * factor))
            If Math.Abs(nextZoom - zoom) < 0.001F Then Return
            Dim before As RectangleF = BackglassRect()
            Dim authoredX As Single = (center.X - before.X) * BackglassImage.Width / before.Width
            Dim authoredY As Single = (center.Y - before.Y) * BackglassImage.Height / before.Height
            zoom = nextZoom
            Dim after As RectangleF = BackglassRect()
            pan = New PointF(pan.X + center.X - (after.X + authoredX * after.Width / BackglassImage.Width),
                             pan.Y + center.Y - (after.Y + authoredY * after.Height / BackglassImage.Height))
            Invalidate()
        End Sub
        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            MyBase.OnMouseEnter(e)
            Focus()
        End Sub

        Protected Overrides Sub OnMouseWheel(ByVal e As MouseEventArgs)
            MyBase.OnMouseWheel(e)
            If e.Delta <> 0 Then ZoomAt(CSng(Math.Pow(1.2R, e.Delta / 120.0R)), e.Location)
        End Sub
        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Focus()
            If e.Button = MouseButtons.Right OrElse e.Button = MouseButtons.Middle OrElse (e.Button = MouseButtons.Left AndAlso EditorZoomCanvas.IsSpaceHeld()) Then
                panning = True
                lastPanPoint = e.Location
                Capture = True
                Cursor = Cursors.SizeAll
                Return
            End If
            If e.Button <> MouseButtons.Left Then Return
            Dim r As RectangleF = ImageRect()
            If r.Width <= 0 OrElse r.Height <= 0 Then Return
            Dim hinge As New PointF(r.X + pivotValue.X * r.Width, r.Y + pivotValue.Y * r.Height)
            Dim reference As New PointF(r.X + tipValue.X * r.Width, r.Y + tipValue.Y * r.Height)
            Dim hingeDistance As Single = (e.X - hinge.X) * (e.X - hinge.X) + (e.Y - hinge.Y) * (e.Y - hinge.Y)
            Dim referenceDistance As Single = (e.X - reference.X) * (e.X - reference.X) + (e.Y - reference.Y) * (e.Y - reference.Y)
            Dim markerRadiusSquared As Single = 14.0F * 14.0F
            If showPunchValue Then
                Dim punchPoint As New PointF(r.X + punchValue.X * r.Width, r.Y + punchValue.Y * r.Height)
                Dim punchDistance As Single = (e.X - punchPoint.X) * (e.X - punchPoint.X) + (e.Y - punchPoint.Y) * (e.Y - punchPoint.Y)
                If PlacingPunch OrElse (punchDistance <= markerRadiusSquared AndAlso punchDistance < hingeDistance AndAlso punchDistance < referenceDistance) Then
                    draggingPoint = PointMode.Punch
                    If PlacingPunch Then
                        dragOffset = PointF.Empty
                        MoveSelectedPoint(e.Location)
                    Else
                        dragOffset = New PointF(punchPoint.X - e.X, punchPoint.Y - e.Y)
                    End If
                    Capture = True
                    Return
                End If
            End If
            If showWeightValue Then
                Dim weightPoint As PointF = WeightScreenPoint(r)
                Dim weightDistance As Single = (e.X - weightPoint.X) * (e.X - weightPoint.X) + (e.Y - weightPoint.Y) * (e.Y - weightPoint.Y)
                If PlacingWeight OrElse (weightDistance <= markerRadiusSquared AndAlso weightDistance < hingeDistance) Then
                    draggingPoint = PointMode.Weight
                    If PlacingWeight Then
                        dragOffset = PointF.Empty
                        MoveSelectedPoint(e.Location)
                    Else
                        dragOffset = New PointF(weightPoint.X - e.X, weightPoint.Y - e.Y)
                    End If
                    Capture = True
                    Return
                End If
            End If
            If hingeDistance <= markerRadiusSquared AndAlso hingeDistance <= referenceDistance Then
                draggingPoint = PointMode.Hinge
                dragOffset = New PointF(hinge.X - e.X, hinge.Y - e.Y)
            ElseIf Not physicsOnlyValue AndAlso referenceDistance <= markerRadiusSquared Then
                draggingPoint = PointMode.Tip
                dragOffset = New PointF(reference.X - e.X, reference.Y - e.Y)
            ElseIf physicsOnlyValue OrElse editPointValue = PointMode.Hinge OrElse r.Contains(e.Location) Then
                draggingPoint = If(physicsOnlyValue, PointMode.Hinge, editPointValue)
                dragOffset = PointF.Empty
                MoveSelectedPoint(e.Location)
            Else
                Return
            End If
            Capture = True
        End Sub
        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            If panning Then
                pan = New PointF(pan.X + e.X - lastPanPoint.X, pan.Y + e.Y - lastPanPoint.Y)
                lastPanPoint = e.Location
                Invalidate()
                Return
            End If
            If draggingPoint.HasValue AndAlso e.Button = MouseButtons.Left Then MoveSelectedPoint(e.Location)
        End Sub
        Protected Overrides Sub OnMouseUp(e As MouseEventArgs)
            MyBase.OnMouseUp(e)
            If panning Then
                panning = False
                Capture = False
                Cursor = Cursors.Cross
                Return
            End If
            If e.Button <> MouseButtons.Left OrElse Not draggingPoint.HasValue Then Return
            MoveSelectedPoint(e.Location)
            Dim placedWeight As Boolean = draggingPoint.Value = PointMode.Weight AndAlso PlacingWeight
            Dim placedPunch As Boolean = draggingPoint.Value = PointMode.Punch
            draggingPoint = Nothing
            Capture = False
            If placedWeight Then
                PlacingWeight = False
                RaiseEvent WeightPlaced(Me, EventArgs.Empty)
            End If
            If placedPunch Then
                PlacingPunch = False
                RaiseEvent PunchPlaced(Me, EventArgs.Empty)
            End If
        End Sub
        Private Sub MoveSelectedPoint(ByVal location As Point)
            If Not draggingPoint.HasValue Then Return
            Dim r As RectangleF = ImageRect()
            If r.Width <= 0 OrElse r.Height <= 0 Then Return
            Dim x As Single = (location.X + dragOffset.X - r.X) / r.Width
            Dim y As Single = (location.Y + dragOffset.Y - r.Y) / r.Height
            If draggingPoint.Value = PointMode.Tip Then
                x = Math.Max(0.0F, Math.Min(1.0F, x))
                y = Math.Max(0.0F, Math.Min(1.0F, y))
            End If
            Dim point As New PointF(x, y)
            If draggingPoint.Value = PointMode.Punch Then
                PunchPoint = point
            ElseIf draggingPoint.Value = PointMode.Weight Then
                WeightPoint = point
            ElseIf draggingPoint.Value = PointMode.Hinge Then
                Pivot = point
            Else
                Tip = point
            End If
        End Sub
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e) : If SourceImage Is Nothing Then Return
            Dim r = ImageRect(), px = r.X + pivotValue.X * r.Width, py = r.Y + pivotValue.Y * r.Height
            Dim tx = r.X + tipValue.X * r.Width, ty = r.Y + tipValue.Y * r.Height
            If BackglassImage IsNot Nothing Then e.Graphics.DrawImage(BackglassImage, BackglassRect())
            If strikeImageValue IsNot Nothing AndAlso BackglassImage IsNot Nothing Then
                Dim view As RectangleF = BackglassRect()
                Dim backglassScale As Single = view.Width / BackglassImage.Width
                Dim sr As New RectangleF(view.X + StrikeBounds.X * backglassScale, view.Y + StrikeBounds.Y * backglassScale,
                                         StrikeBounds.Width * backglassScale, StrikeBounds.Height * backglassScale)
                Dim sx As Single = sr.X + StrikePivot.X * sr.Width, sy As Single = sr.Y + StrikePivot.Y * sr.Height
                e.Graphics.SmoothingMode = SmoothingMode.HighQuality
                e.Graphics.TranslateTransform(sx, sy) : e.Graphics.RotateTransform(strikeAngleValue) : e.Graphics.TranslateTransform(-sx, -sy)
                e.Graphics.DrawImage(strikeImageValue, sr) : e.Graphics.ResetTransform()
                Using p As New Pen(Color.Orange, 2) : e.Graphics.DrawEllipse(p, sx - 6, sy - 6, 12, 12) : End Using
            End If
            Dim editShiftX As Single = 0.0F, editShiftY As Single = 0.0F
            If BackglassImage IsNot Nothing AndAlso BackglassImage.Width > 0 Then
                Dim view As RectangleF = BackglassRect()
                Dim chainScale As Single = view.Width / BackglassImage.Width
                editShiftX = editShiftValue.X * chainScale : editShiftY = editShiftValue.Y * chainScale
                For Each part As ChainPart In ChainParts
                    If part.Image Is Nothing Then Continue For
                    Dim cr As New RectangleF(view.X + part.Bounds.X * chainScale, view.Y + part.Bounds.Y * chainScale,
                                             part.Bounds.Width * chainScale, part.Bounds.Height * chainScale)
                    Dim hx As Single = cr.X + part.Pivot.X * cr.Width, hy As Single = cr.Y + part.Pivot.Y * cr.Height
                    e.Graphics.SmoothingMode = SmoothingMode.HighQuality
                    e.Graphics.TranslateTransform(hx + part.Shift.X * chainScale, hy + part.Shift.Y * chainScale)
                    e.Graphics.RotateTransform(part.Angle) : e.Graphics.TranslateTransform(-hx, -hy)
                    e.Graphics.DrawImage(part.Image, cr) : e.Graphics.ResetTransform()
                Next
            End If
            e.Graphics.SmoothingMode = SmoothingMode.HighQuality : e.Graphics.TranslateTransform(px + editShiftX, py + editShiftY) : e.Graphics.RotateTransform(angleValue) : e.Graphics.TranslateTransform(-px, -py)
            e.Graphics.DrawImage(SourceImage, r) : e.Graphics.ResetTransform()
            If showWeightValue Then
                Dim wp As PointF = WeightScreenPoint(r)
                Using p As New Pen(Color.Magenta, 2), b As New SolidBrush(Color.FromArgb(200, 255, 0, 200))
                    e.Graphics.DrawLine(p, px, py, wp.X, wp.Y)
                    e.Graphics.FillEllipse(b, wp.X - 7, wp.Y - 7, 14, 14)
                    e.Graphics.DrawEllipse(Pens.White, wp.X - 7, wp.Y - 7, 14, 14)
                End Using
            End If
            Using p As New Pen(Color.Cyan, 2) : e.Graphics.DrawEllipse(p, px - 8, py - 8, 16, 16) : e.Graphics.DrawLine(p, px - 12, py, px + 12, py) : e.Graphics.DrawLine(p, px, py - 12, px, py + 12) : End Using
            If Not physicsOnlyValue Then
                Using p As New Pen(Color.Lime, 2) : e.Graphics.DrawLine(p, px, py, tx, ty) : e.Graphics.DrawEllipse(p, tx - 7, ty - 7, 14, 14) : End Using
            End If
            If showPunchValue Then
                Dim kx As Single = r.X + punchValue.X * r.Width, ky As Single = r.Y + punchValue.Y * r.Height
                Using p As New Pen(Color.OrangeRed, 2) With {.DashStyle = DashStyle.Dash}
                    e.Graphics.DrawLine(p, tx, ty, kx, ky)
                End Using
                Using p As New Pen(Color.OrangeRed, 3)
                    e.Graphics.DrawEllipse(p, kx - 9, ky - 9, 18, 18)
                    e.Graphics.DrawLine(p, kx - 13, ky, kx + 13, ky) : e.Graphics.DrawLine(p, kx, ky - 13, kx, ky + 13)
                End Using
                e.Graphics.DrawString("target", Font, Brushes.OrangeRed, kx + 12, ky - 8)
            End If
            If showArmsValue AndAlso Not physicsOnlyValue Then
                Dim dx As Double = tx - px, dy As Double = ty - py
                Dim length As Double = Math.Sqrt(dx * dx + dy * dy)
                If length < 1.0R Then dx = 0.0R : dy = -60.0R : length = 60.0R
                Using p As New Pen(Color.Yellow, 2) With {.DashStyle = DashStyle.Dash}
                    For arm As Integer = 0 To 1
                        Dim armAngle As Single = If(arm = 0, armDownValue, armUpValue)
                        Dim radians As Double = armAngle * Math.PI / 180.0R
                        Dim ax As Single = CSng(px + dx * Math.Cos(radians) - dy * Math.Sin(radians))
                        Dim ay As Single = CSng(py + dx * Math.Sin(radians) + dy * Math.Cos(radians))
                        e.Graphics.DrawLine(p, px, py, ax, ay)
                        e.Graphics.DrawEllipse(p, ax - 6, ay - 6, 12, 12)
                        e.Graphics.DrawString(If(arm = 0, "first ID", "last ID"), Font, Brushes.Yellow, ax + 8, ay - 8)
                    Next
                End Using
            End If
            Dim instruction As String = If(physicsOnlyValue,
                                           "Click once to place the physics hinge. Wheel zooms, right-drag pans.",
                                           If(editPointValue = PointMode.Hinge, "Click to place hinge; drag markers. Wheel zooms, right-drag pans.", "Click to place reference; drag markers. Wheel zooms, right-drag pans."))
            e.Graphics.DrawString(instruction, Font, Brushes.White, 10, 10)
        End Sub
        Private Function ImageRect() As RectangleF
            If SourceImage Is Nothing Then Return RectangleF.Empty
            If BackglassImage IsNot Nothing Then
                Dim view As RectangleF = BackglassRect()
                Dim backglassScale As Single = view.Width / BackglassImage.Width
                Return New RectangleF(view.X + SnippetBounds.X * backglassScale, view.Y + SnippetBounds.Y * backglassScale,
                                      SnippetBounds.Width * backglassScale, SnippetBounds.Height * backglassScale)
            End If
            Dim scale = Math.Min((ClientSize.Width - 30.0F) / SourceImage.Width, (ClientSize.Height - 30.0F) / SourceImage.Height)
            Dim w = SourceImage.Width * scale, h = SourceImage.Height * scale
            Return New RectangleF((ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h)
        End Function
        Private Function BackglassRect() As RectangleF
            If BackglassImage Is Nothing Then Return RectangleF.Empty
            Dim fit As Single = Math.Max(0.01F, Math.Min((ClientSize.Width - 30.0F) / BackglassImage.Width,
                                                        (ClientSize.Height - 30.0F) / BackglassImage.Height))
            Dim width As Single = BackglassImage.Width * fit * zoom
            Dim height As Single = BackglassImage.Height * fit * zoom
            Return New RectangleF((ClientSize.Width - width) / 2.0F + pan.X,
                                  (ClientSize.Height - height) / 2.0F + pan.Y, width, height)
        End Function
    End Class
End Class
