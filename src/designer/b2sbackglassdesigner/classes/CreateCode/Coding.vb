Imports System
Imports System.Text
Imports System.Drawing.Drawing2D
Imports System.Drawing.Text
Imports System.Linq

Public Class Coding

    Inherits HelperBase

    Private Shared lastExportedData As Backglass.Data = Nothing
    Private Shared lastExportedChangeVersion As Long = -1
    Private Shared lastExportedFile As String = String.Empty

    Public Shared Function HasCurrentB2SProFile() As Boolean
        If Backglass.currentData Is Nothing OrElse
           Not Object.ReferenceEquals(lastExportedData, Backglass.currentData) OrElse
           lastExportedChangeVersion <> Backglass.currentData.ChangeVersion OrElse
           String.IsNullOrEmpty(lastExportedFile) Then Return False
        Return IO.File.Exists(lastExportedFile)
    End Function

    Public Shared ReadOnly Property CurrentB2SProFilePath As String
        Get
            Return If(HasCurrentB2SProFile(), lastExportedFile, String.Empty)
        End Get
    End Property

    Public Shared Function CreateFullResolutionSnippet(ByVal bulb As Illumination.BulbInfo, ByVal canvas As Image,
                                                       Optional ByVal applySelectionMask As Boolean = True) As Image
        Dim result As Image = Illumination.Lights.CreateBrightnessAdjustedSnippet(bulb.Image, bulb.SnippitInfo.Brightness)
        If Object.ReferenceEquals(result, bulb.Image) Then result = New Bitmap(bulb.Image)
        Try
            Dim rect As New Rectangle(bulb.Location, bulb.Size)
            If applySelectionMask AndAlso Not String.IsNullOrEmpty(bulb.SelectionMaskData) Then
                Dim isInfinity As Boolean = Not String.IsNullOrEmpty(bulb.SnippitInfo.InfinityLightsGroup)
                Dim masked As Image = Illumination.Lights.CreateSelectionMaskedSnippet(result, bulb.SelectionMaskData, rect, True,
                                                                                        If(isInfinity, bulb.MaskRadius, 0),
                                                                                        If(isInfinity, bulb.MaskSmooth, 0),
                                                                                        If(isInfinity, bulb.MaskFeather, 0),
                                                                                        If(isInfinity, bulb.MaskShiftEdge, bulb.SnippitInfo.MaskShiftEdge),
                                                                                        If(isInfinity, 0, bulb.SnippitInfo.MaskEdgeSoftness),
                                                                                        If(isInfinity, 0, bulb.SnippitInfo.MaskOutwardDiffusion))
                If masked Is Nothing Then Throw New InvalidOperationException("Unable to preserve the snippet selection mask.")
                result.Dispose()
                result = masked
            ElseIf bulb.SnippitInfo.MaskShiftEdge <> 0 OrElse bulb.SnippitInfo.MaskEdgeSoftness <> 0 OrElse
                   bulb.SnippitInfo.MaskOutwardDiffusion <> 0 Then
                Dim refined As Image = Illumination.Lights.CreateAlphaRefinedSnippet(result,
                                                                                     0,
                                                                                     0,
                                                                                     0,
                                                                                     bulb.SnippitInfo.MaskShiftEdge,
                                                                                     bulb.SnippitInfo.MaskEdgeSoftness,
                                                                                     bulb.SnippitInfo.MaskOutwardDiffusion)
                If refined Is Nothing Then Throw New InvalidOperationException("Unable to refine the snippet alpha mask.")
                result.Dispose()
                result = refined
            End If
            Return result
        Catch
            result.Dispose()
            Throw
        End Try
    End Function

    ' A snippet's full-resolution picture is often one the export already holds.
    ' RuntimeSnippitSource then names that attribute ("Image" or
    ' "DesignerSourceImage") instead of storing the same picture twice.
    ' Returns an empty string when neither one shows exactly the same pixels.
    Private Shared Function StoredPictureEqualTo(ByVal nodeBulb As Xml.XmlElement, ByVal fullResolution As Image,
                                                 ByVal fullResolutionData As String) As String
        For Each attributeName As String In {"Image", "DesignerSourceImage"}
            Dim stored As String = nodeBulb.GetAttribute(attributeName)
            If String.IsNullOrEmpty(stored) OrElse Not stored.StartsWith("iVBORw0KGgo", StringComparison.Ordinal) Then Continue For
            Dim data() As Byte = Convert.FromBase64String(stored)
            If Not IsPlainColorPng(data) Then Continue For
            If String.Equals(stored, fullResolutionData, StringComparison.Ordinal) Then Return attributeName
            Using stream As New IO.MemoryStream(data), picture As Image = Image.FromStream(stream)
                If picture.Size <> fullResolution.Size Then Continue For
                ' The Server loads a shared picture through the same copy.
                Using loaded As New Bitmap(picture)
                    If HaveEqualPixels(loaded, fullResolution) Then Return attributeName
                End Using
            End Using
        Next
        Return String.Empty
    End Function

    ' Every runtime decodes 8-bit RGB(A) PNG without a color profile the same way.
    Private Shared Function IsPlainColorPng(ByVal data() As Byte) As Boolean
        If data.Length < 33 OrElse data(24) <> 8 OrElse (data(25) <> 2 AndAlso data(25) <> 6) Then Return False
        Dim position As Long = 8
        Do While position + 12 <= data.Length
            Dim index As Integer = CInt(position)
            Dim length As Long = (CLng(data(index)) << 24) Or (CLng(data(index + 1)) << 16) Or (CLng(data(index + 2)) << 8) Or data(index + 3)
            Select Case System.Text.Encoding.ASCII.GetString(data, index + 4, 4)
                Case "IDAT"
                    Return True
                Case "iCCP", "tRNS"
                    Return False
                Case "gAMA"
                    If position + 12 > data.Length Then Return False
                    Dim gamma As Long = (CLng(data(index + 8)) << 24) Or (CLng(data(index + 9)) << 16) Or (CLng(data(index + 10)) << 8) Or data(index + 11)
                    If gamma < 45400 OrElse gamma > 45500 Then Return False
            End Select
            position += length + 12
        Loop
        Return False
    End Function

    Private Shared Function HaveEqualPixels(ByVal first As Bitmap, ByVal second As Image) As Boolean
        Dim other As Bitmap = TryCast(second, Bitmap)
        If other Is Nothing OrElse first.Size <> other.Size Then Return False
        Dim area As New Rectangle(Point.Empty, first.Size)
        Dim firstRow(area.Width * 4 - 1) As Byte
        Dim secondRow(area.Width * 4 - 1) As Byte
        Dim firstData As Imaging.BitmapData = first.LockBits(area, Imaging.ImageLockMode.ReadOnly, Imaging.PixelFormat.Format32bppArgb)
        Try
            Dim secondData As Imaging.BitmapData = other.LockBits(area, Imaging.ImageLockMode.ReadOnly, Imaging.PixelFormat.Format32bppArgb)
            Try
                For y As Integer = 0 To area.Height - 1
                    Runtime.InteropServices.Marshal.Copy(New IntPtr(firstData.Scan0.ToInt64() + CLng(y) * firstData.Stride), firstRow, 0, firstRow.Length)
                    Runtime.InteropServices.Marshal.Copy(New IntPtr(secondData.Scan0.ToInt64() + CLng(y) * secondData.Stride), secondRow, 0, secondRow.Length)
                    For x As Integer = 0 To firstRow.Length - 1
                        If firstRow(x) <> secondRow(x) Then Return False
                    Next
                Next
            Finally
                other.UnlockBits(secondData)
            End Try
        Finally
            first.UnlockBits(firstData)
        End Try
        Return True
    End Function

    Private Const DirectB2SVersion As String = "1.27"
    Private Const DirectB2SVersionMaybeWithDataLost As String = "1.3"
    Private Const DirectB2SVersionWithImportFeature As String = "0.85" ' nicht ändern

    Private Shared Function PictureAnimationFrameGroup(ByVal frameName As String) As String
        If String.IsNullOrEmpty(frameName) OrElse Not frameName.StartsWith("PA_", StringComparison.OrdinalIgnoreCase) Then Return String.Empty
        Dim separator As Integer = frameName.LastIndexOf("_"c)
        If separator <= 2 OrElse separator >= frameName.Length - 1 Then Return String.Empty
        Dim frameNumber As Integer
        If Not Integer.TryParse(frameName.Substring(separator + 1), frameNumber) Then Return String.Empty
        Return frameName.Substring(0, separator + 1)
    End Function

    Public Event ReportProgress(ByVal sender As Object, ByVal e As CodingProgressEventArgs)
    Public Class CodingProgressEventArgs
        Inherits System.EventArgs

        Public Progress As Integer = 0

        Public Sub New(ByVal _progress As Integer)
            Progress = _progress
        End Sub
    End Class


#Region "directB2S stuff"

    ' main method(s)

    Public Function CreateB2SProFile(Optional ByVal outputFilename As String = "",
                                     Optional ByVal isRecoverySnapshot As Boolean = False) As Boolean

        ' A recovery copy must preserve work even while the design is incomplete.
        ' Normal saves and exports still run the existing validation checks.
        If Not isRecoverySnapshot AndAlso Not CheckData() Then Return False

        Dim ret As Boolean = True
        Dim generatedBackglassImage As Image = Nothing
        Dim generatedDmdImage As Image = Nothing

        RaiseEvent ReportProgress(Me, New CodingProgressEventArgs(0))

        Dim currentDir As String = IO.Directory.GetCurrentDirectory()

        Dim projectname As String = Backglass.currentData.Name
        Dim assemblyname As String = Backglass.currentData.VSName
        Dim defaultFile As String = IO.Path.Combine(ProjectPath, assemblyname & B2SProFileExtension)
        Dim requestedFile As String = If(String.IsNullOrWhiteSpace(outputFilename),
                                         defaultFile,
                                         IO.Path.GetFullPath(outputFilename))
        Dim exportedFile As String = B2SProFileName(requestedFile)

        ' Create only the requested runtime .B2SPro destination. Editable .b2s
        ' projects are written separately by the Designer project serializer.
        Dim exportDirectory As String = IO.Path.GetDirectoryName(exportedFile)
        If Not String.IsNullOrWhiteSpace(exportDirectory) Then IO.Directory.CreateDirectory(exportDirectory)
        Dim workingDirectory As String = If(String.IsNullOrWhiteSpace(exportDirectory), currentDir, exportDirectory)
        IO.Directory.SetCurrentDirectory(workingDirectory)
        Try

        ' create direct B2S file
        Dim XML As Xml.XmlDocument = New Xml.XmlDocument
        Dim nodeHeader As Xml.XmlElement = XML.CreateElement("DirectB2SData")
        Dim nodeAnimations As Xml.XmlElement = XML.CreateElement("Animations")
        Dim nodeScores As Xml.XmlElement = XML.CreateElement("Scores")
        Dim nodeReels As Xml.XmlElement = XML.CreateElement("Reels")
        Dim nodeIllumination As Xml.XmlElement = XML.CreateElement("Illumination")
        Dim nodeSounds As Xml.XmlElement = XML.CreateElement("Sounds")
        Dim nodeImages As Xml.XmlElement = XML.CreateElement("Images")
        XML.AppendChild(nodeHeader)
        nodeHeader.SetAttribute("Version", DirectB2SVersion)
        With Backglass.currentData

            .EnsureUnifiedLayerDeck()

            ' get scores and bulbs
            Dim savescores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo) = New Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo)
            Dim savebulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo) = New Generic.SortedList(Of Integer, Illumination.BulbInfo)
            For Each score As ReelAndLED.ScoreInfo In .Scores
                savescores.Add(score.ID, score)
            Next
            For Each score As ReelAndLED.ScoreInfo In .DMDScores
                ' IDs are only unique within their parent screen. Keep DMD scores
                ' in a separate key range while producing the combined XML list,
                ' matching the established bulb handling below.
                savescores.Add(score.ID + 1000000, score)
            Next
            For Each bulb As Illumination.BulbInfo In .Bulbs
                savebulbs.Add(bulb.ID, bulb)
            Next
            For Each bulb As Illumination.BulbInfo In .DMDBulbs
                savebulbs.Add(bulb.ID + 1000000, bulb)
            Next
            ' The B2S Server only activates its Z-order renderer for values greater
            ' than zero. The designer deliberately allows negative and zero layers,
            ' so writing those values directly (or omitting them) makes the server
            ' fall back to XML/name order. Translate the complete designer stack to
            ' positive, unique runtime ranks while preserving the preview order.
            Dim backglassRuntimeZOrders As Generic.Dictionary(Of Object, Integer) = BuildRuntimeVisualZOrders(.Bulbs, .Scores)
            Dim dmdRuntimeZOrders As Generic.Dictionary(Of Object, Integer) = BuildRuntimeVisualZOrders(.DMDBulbs, .DMDScores)
            Dim nextAutomaticRotationBulbID As Integer = 1
            For Each bulb As Illumination.BulbInfo In .Bulbs
                nextAutomaticRotationBulbID = Math.Max(nextAutomaticRotationBulbID, bulb.ID + 1)
            Next
            For Each bulb As Illumination.BulbInfo In .DMDBulbs
                nextAutomaticRotationBulbID = Math.Max(nextAutomaticRotationBulbID, bulb.ID + 1)
            Next

            ' add main data
            AddXMLAttribute(XML, nodeHeader, "Name", "Value", .Name)
            AddXMLAttribute(XML, nodeHeader, "TableType", "Value", CInt(.TableType).ToString())
            AddXMLAttribute(XML, nodeHeader, "DMDType", "Value", CInt(.DMDType).ToString())
            AddXMLAttribute(XML, nodeHeader, "DMDDefaultLocation", "LocX", Backglass.currentData.DMDDefaultLocation.X.ToString())
            AddXMLAttribute(XML, nodeHeader, "DMDDefaultLocation", "LocY", Backglass.currentData.DMDDefaultLocation.Y.ToString())
            AddXMLAttribute(XML, nodeHeader, "GrillHeight", "Value", CInt(.GrillHeight).ToString())
            If .AddedGrillOriginalHeight > 0 Then nodeHeader.SetAttribute("B2SProAddedGrillOriginalHeight", .AddedGrillOriginalHeight.ToString())
            If .SmallGrillHeight > 0 Then
                AddXMLAttribute(XML, nodeHeader, "GrillHeight", "Small", CInt(.SmallGrillHeight - .GrillHeight).ToString())
            End If

            ' add additional main data
            AddXMLAttribute(XML, nodeHeader, "ProjectGUID", "Value", .ProjectGUID)
            AddXMLAttribute(XML, nodeHeader, "ProjectGUID2", "Value", .ProjectGUID2)
            ' Public B2S Pro files must remain fully editable without embedding a
            ' second copy of the complete project artwork.  Keep the authoring
            ' mask itself as metadata; the runtime renderer continues using the
            ' already-generated images below.
            If Not String.IsNullOrEmpty(.GlobalIlluminationMaskData) Then
                Dim nodeGlobalMask As Xml.XmlElement = XML.CreateElement("GlobalIlluminationMask")
                nodeGlobalMask.SetAttribute("Data", .GlobalIlluminationMaskData)
                If Not String.IsNullOrEmpty(.GlobalIlluminationMaskSourceData) Then nodeGlobalMask.SetAttribute("SourceData", .GlobalIlluminationMaskSourceData)
                nodeGlobalMask.SetAttribute("Enabled", If(.GlobalIlluminationMaskEnabled, "1", "0"))
                nodeGlobalMask.SetAttribute("Inverted", If(.GlobalIlluminationMaskInverted, "1", "0"))
                nodeGlobalMask.SetAttribute("Threshold", Math.Max(0, Math.Min(255, .GlobalIlluminationMaskThreshold)).ToString())
                nodeHeader.AppendChild(nodeGlobalMask)
            End If
            AddXMLAttribute(XML, nodeHeader, "AssemblyGUID", "Value", .AssemblyGUID)
            AddXMLAttribute(XML, nodeHeader, "VSName", "Value", .VSName)
            AddXMLAttribute(XML, nodeHeader, "DualBackglass", "Value", If(.DualBackglass, "1", "0"))
            AddXMLAttribute(XML, nodeHeader, "Author", "Value", .Author)
            AddXMLAttribute(XML, nodeHeader, "Artwork", "Value", .Artwork)
            AddXMLAttribute(XML, nodeHeader, "GameName", "Value", .GameName)
            AddXMLAttribute(XML, nodeHeader, "AddEMDefaults", "Value", If(.AddEMDefaults, "1", "0"))
            AddXMLAttribute(XML, nodeHeader, "CommType", "Value", CInt(.CommType).ToString())
            AddXMLAttribute(XML, nodeHeader, "DestType", "Value", CInt(.DestType).ToString())
            AddXMLAttribute(XML, nodeHeader, "NumberOfPlayers", "Value", .NumberOfPlayers.ToString())
            AddXMLAttribute(XML, nodeHeader, "B2SDataCount", "Value", .B2SDataCount.ToString())
            AddXMLAttribute(XML, nodeHeader, "ReelType", "Value", .ReelType.ToString())
            AddXMLAttribute(XML, nodeHeader, "UseDream7LEDs", "Value", If(.UseDream7LEDs, "1", "0"))
            AddXMLAttribute(XML, nodeHeader, "D7Glow", "Value", (.D7Glow * 100).ToString())
            AddXMLAttribute(XML, nodeHeader, "D7Thickness", "Value", (.D7Thickness * 100).ToString())
            AddXMLAttribute(XML, nodeHeader, "D7Shear", "Value", (.D7Shear * 100).ToString())
            If .ReelColor <> Nothing Then
                AddXMLAttribute(XML, nodeHeader, "ReelColor", "Value", Color2String(.ReelColor))
            End If
            AddXMLAttribute(XML, nodeHeader, "ReelRollingDirection", "Value", CInt(.ReelRollingDirection).ToString())
            AddXMLAttribute(XML, nodeHeader, "ReelRollingInterval", "Value", .ReelRollingInterval.ToString())
            AddXMLAttribute(XML, nodeHeader, "ReelIntermediateImageCount", "Value", .ReelIntermediateImageCount.ToString())

            ' add animation
            nodeHeader.AppendChild(nodeAnimations)
            For Each item As Animation.AnimationHeader In .Animations
                ' Do not re-export generated runtime animations that were read
                ' from an older directB2S file, and do not write empty/zero-time
                ' animation headers. The DirectB2S scheduler can stop processing
                ' later startup animations when it encounters such an entry.
                Dim generatedRuntimeAnimation As Boolean = Not String.IsNullOrEmpty(item.Name) AndAlso
                    (item.Name.StartsWith("__B2SPro_Blink_", StringComparison.Ordinal) OrElse
                     item.Name.StartsWith("__B2SPro_AutomaticRotation_", StringComparison.Ordinal))
                If Not String.IsNullOrEmpty(item.Name) AndAlso
                   Not generatedRuntimeAnimation AndAlso
                   item.Interval > 0 AndAlso
                   item.AnimationSteps IsNot Nothing AndAlso item.AnimationSteps.Count > 0 Then
                    Dim nodeAnimation As Xml.XmlElement = XML.CreateElement("Animation")
                    nodeAnimations.AppendChild(nodeAnimation)
                    With item
                        nodeAnimation.SetAttribute("Name", .Name)
                        nodeAnimation.SetAttribute("Parent", "Backglass")
                        nodeAnimation.SetAttribute("DualMode", CInt(.DualMode).ToString())
                        nodeAnimation.SetAttribute("Interval", .Interval.ToString())
                        nodeAnimation.SetAttribute("Loops", .Loops.ToString())
                        nodeAnimation.SetAttribute("IDJoin", .IDJoin)
                        nodeAnimation.SetAttribute("StartAnimationAtBackglassStartup", If(.StartAnimationAtBackglassStartup, "1", "0"))
                        nodeAnimation.SetAttribute("LightsStateAtAnimationStart", CInt(.LightsStateAtAnimationStart).ToString())
                        nodeAnimation.SetAttribute("LightsStateAtAnimationEnd", CInt(.LightsStateAtAnimationEnd).ToString())
                        nodeAnimation.SetAttribute("AnimationStopBehaviour", CInt(.AnimationStopBehaviour).ToString())
                        nodeAnimation.SetAttribute("LockInvolvedLamps", If(.LockInvolvedLamps, "1", "0"))
                        nodeAnimation.SetAttribute("HideScoreDisplays", If(.HideScoreDisplays, "1", "0"))
                        nodeAnimation.SetAttribute("BringToFront", If(.BringToFront, "1", "0"))
                        If .RandomStart Then
                            nodeAnimation.SetAttribute("RandomStart", If(.RandomStart, "1", "0"))
                            nodeAnimation.SetAttribute("RandomQuality", .RandomQuality.ToString())
                        End If
                        ' add all steps to animation
                        For Each stepitem As Animation.AnimationStep In item.AnimationSteps
                            Dim nodeStep As Xml.XmlElement = XML.CreateElement("AnimationStep")
                            nodeAnimation.AppendChild(nodeStep)
                            With stepitem
                                nodeStep.SetAttribute("Step", .Step.ToString())
                                nodeStep.SetAttribute("On", .On)
                                nodeStep.SetAttribute("WaitLoopsAfterOn", .WaitLoopsAfterOn.ToString())
                                nodeStep.SetAttribute("Off", .Off)
                                nodeStep.SetAttribute("WaitLoopsAfterOff", .WaitLoopsAfterOff.ToString())
                                If .PulseSwitch > 0 Then
                                    nodeStep.SetAttribute("PulseSwitch", .PulseSwitch.ToString())
                                End If
                            End With
                        Next
                    End With
                End If
            Next
            For Each bulb As Illumination.BulbInfo In .Bulbs
                AppendBlinkAnimation(XML, nodeAnimations, bulb)
            Next
            For Each bulb As Illumination.BulbInfo In .DMDBulbs
                AppendBlinkAnimation(XML, nodeAnimations, bulb)
            Next

            ' Picture-animation frames are ordinary snippet pictures at
            ' runtime. Before the scheduler starts, the server shows every
            ' snippet whose InitialState is 1. Export one still reference frame
            ' for each startup PA group and keep all remaining PA frames off;
            ' triggered PA groups remain completely off until their trigger.
            Dim startupPictureAnimationFrames As New Generic.HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            For Each animation As Animation.AnimationHeader In .Animations
                If animation Is Nothing OrElse Not animation.StartAnimationAtBackglassStartup OrElse animation.AnimationSteps Is Nothing Then Continue For
                Dim firstFrameByGroup As New Generic.Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
                For Each animationStep As Animation.AnimationStep In animation.AnimationSteps
                    If animationStep Is Nothing OrElse String.IsNullOrEmpty(animationStep.On) Then Continue For
                    For Each rawName As String In animationStep.On.Split(","c)
                        Dim frameName As String = rawName.Trim()
                        Dim frameGroup As String = PictureAnimationFrameGroup(frameName)
                        If frameGroup.Length > 0 AndAlso Not firstFrameByGroup.ContainsKey(frameGroup) Then
                            firstFrameByGroup.Add(frameGroup, frameName)
                        End If
                    Next
                Next
                For Each firstFrame As String In firstFrameByGroup.Values
                    startupPictureAnimationFrames.Add(firstFrame)
                Next
            Next

            ' collect all intensities of the score displays
            Dim scoreimagesets As Generic.Dictionary(Of String, Integer) = New Generic.Dictionary(Of String, Integer)

            ' add scores
            nodeHeader.AppendChild(nodeScores)
            nodeScores.SetAttribute("ReelCountOfIntermediates", Backglass.currentData.ReelIntermediateImageCount.ToString())
            nodeScores.SetAttribute("ReelRollingDirection", Backglass.currentData.ReelRollingDirection.ToString())
            nodeScores.SetAttribute("ReelRollingInterval", Backglass.currentData.ReelRollingInterval.ToString())
            For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In savescores
                Dim nodeScore As Xml.XmlElement = XML.CreateElement("Score")
                nodeScores.AppendChild(nodeScore)
                With score.Value
                    nodeScore.SetAttribute("Parent", If((.ParentForm = eParentForm.DMD), "DMD", "Backglass"))
                    nodeScore.SetAttribute("ID", .ID)
                    If ReelLibraryChanges.KeepDigitAspect(score.Value) Then nodeScore.SetAttribute("KeepDigitAspect", "1")
                    If .ReelDigitWidth > 0 Then nodeScore.SetAttribute("ReelDigitWidth", .ReelDigitWidth.ToString())
                    If .DigitsOnly Then nodeScore.SetAttribute("ReelDigitsOnly", "1")
                    If .DigitsOnly AndAlso Not .DigitsColor.IsEmpty Then nodeScore.SetAttribute("ReelDigitsColor", Color2String(.DigitsColor))
                    ReelAndLED.ScoreInfo.WriteRomMechReel(nodeScore, score.Value)
                    If Backglass.currentData.CommType = eCommType.B2S Then
                        nodeScore.SetAttribute("B2SStartDigit", .B2SStartDigit.ToString())
                        nodeScore.SetAttribute("B2SScoreType", CInt(.B2SScoreType).ToString())
                        nodeScore.SetAttribute("B2SPlayerNo", CInt(.B2SPlayerNo).ToString())
                    End If
                    If IsReelImageRendered(score.Value.ReelType) OrElse IsReelImageDream7(score.Value.ReelType) Then
                        If Backglass.currentData.UseDream7LEDs Then
                            nodeScore.SetAttribute("ReelType", "Dream7" & .ReelType.ToString().Substring(8))
                        Else
                            nodeScore.SetAttribute("ReelType", .ReelType.ToString())
                        End If
                    Else
                        nodeScore.SetAttribute("ReelType", .ReelType)
                        If .ReelIlluLocation <> eReelIlluminationLocation.Off Then
                            Dim key As String = .ReelType & Chr(1) & .ReelIlluIntensity.ToString() & Chr(1) & CInt(.ReelIlluLocation).ToString()
                            If Not scoreimagesets.ContainsKey(key) Then
                                scoreimagesets.Add(key, scoreimagesets.Count + 1)
                            End If
                            Dim setid As Integer = scoreimagesets(key)
                            nodeScore.SetAttribute("ReelIlluImageSet", setid.ToString())
                        End If
                        nodeScore.SetAttribute("ReelIlluLocation", CInt(.ReelIlluLocation).ToString())
                        nodeScore.SetAttribute("ReelIlluIntensity", Math.Max(0, .ReelIlluIntensity).ToString())
                        nodeScore.SetAttribute("ReelIlluB2SID", .ReelIlluB2SID.ToString())
                        nodeScore.SetAttribute("ReelIlluB2SIDType", CInt(.ReelIlluB2SIDType).ToString())
                        nodeScore.SetAttribute("ReelIlluB2SValue", .ReelIlluB2SValue.ToString())
                    End If
                    nodeScore.SetAttribute("ReelLitColor", Color2String(.ReelColor))
                    nodeScore.SetAttribute("ReelDarkColor", Color2String(Color.FromArgb(15, 15, 15)))
                    nodeScore.SetAttribute("Glow", CInt(Backglass.currentData.D7Glow * 100).ToString())
                    nodeScore.SetAttribute("Thickness", CInt(Backglass.currentData.D7Thickness * 100).ToString())
                    nodeScore.SetAttribute("Shear", CInt(Backglass.currentData.D7Shear * 100).ToString())
                    nodeScore.SetAttribute("Digits", .Digits.ToString())
                    nodeScore.SetAttribute("Spacing", .Spacing.ToString())
                    nodeScore.SetAttribute("DisplayState", CInt(.DisplayState).ToString())
                    Dim runtimeZOrders As Generic.Dictionary(Of Object, Integer) = If(.ParentForm = eParentForm.DMD, dmdRuntimeZOrders, backglassRuntimeZOrders)
                    Dim runtimeZOrder As Integer = 0
                    If runtimeZOrders.TryGetValue(score.Value, runtimeZOrder) Then nodeScore.SetAttribute("ZOrder", runtimeZOrder.ToString())
                    nodeScore.SetAttribute("DesignerZOrder", .ZOrder.ToString())
                    nodeScore.SetAttribute("LayerOrder", .LayerOrder.ToString())
                    If Math.Abs(.RotationAngle) > 0.001F Then nodeScore.SetAttribute("RotationAngle", .RotationAngle.ToString(Globalization.CultureInfo.InvariantCulture))
                            If Math.Abs(.PerspectiveDepth) > 0.001F Then nodeScore.SetAttribute("PerspectiveDepth", .PerspectiveDepth.ToString(Globalization.CultureInfo.InvariantCulture))
                            If Math.Abs(.PerspectiveLeftScale - 1.0F) > 0.001F Then nodeScore.SetAttribute("PerspectiveLeftScale", .PerspectiveLeftScale.ToString(Globalization.CultureInfo.InvariantCulture))
                            If Math.Abs(.PerspectiveRightScale - 1.0F) > 0.001F Then nodeScore.SetAttribute("PerspectiveRightScale", .PerspectiveRightScale.ToString(Globalization.CultureInfo.InvariantCulture))
                    If .Reel3DEnabled Then
                        nodeScore.SetAttribute("Reel3DEnabled", "1")
                        nodeScore.SetAttribute("Reel3DBrightness", Math.Max(0, Math.Min(400, .Reel3DBrightness)).ToString())
                        nodeScore.SetAttribute("Reel3DTemperature", Math.Max(2000, Math.Min(6500, .Reel3DTemperature)).ToString())
                        nodeScore.SetAttribute("Reel3DDepth", Math.Max(0, Math.Min(200, .Reel3DDepth)).ToString())
                        nodeScore.SetAttribute("Reel3DGlass", Math.Max(0, Math.Min(200, .Reel3DGlass)).ToString())
                        ' Classic exports are unchanged; the realistic settings are written
                        ' once they differ from the defaults or are in use (editable round trip).
                        If .Reel3DStyle <> 0 OrElse .Reel3DCurve <> 100 OrElse .Reel3DShadow <> 100 Then
                            nodeScore.SetAttribute("Reel3DStyle", Math.Max(0, Math.Min(ReelBehindGlass.Style, .Reel3DStyle)).ToString())
                            nodeScore.SetAttribute("Reel3DCurve", Math.Max(0, Math.Min(ReelRealistic.MaximumCurve, .Reel3DCurve)).ToString())
                            nodeScore.SetAttribute("Reel3DShadow", Math.Max(0, Math.Min(200, .Reel3DShadow)).ToString())
                        End If
                        If .Reel3DGlassStyle <> 0 Then nodeScore.SetAttribute("Reel3DGlassStyle", Math.Max(0, Math.Min(ReelGlass.MaximumStyle, .Reel3DGlassStyle)).ToString())
                        If .Reel3DDividers Then
                            nodeScore.SetAttribute("Reel3DDividers", "1")
                            nodeScore.SetAttribute("Reel3DDividerWidth", Math.Max(ReelDivider.MinimumWidth, Math.Min(ReelDivider.MaximumWidth, .Reel3DDividerWidth)).ToString())
                        End If
                        ' Reel glass sliders: written for Behind glass and whenever they are in use.
                        If .BehindGlass IsNot Nothing AndAlso (.Reel3DStyle = ReelBehindGlass.Style OrElse Not .BehindGlass.IsNeutral()) Then .BehindGlass.WriteTo(nodeScore)
                    End If
                    nodeScore.SetAttribute("LocX", .Location.X)
                    nodeScore.SetAttribute("LocY", .Location.Y)
                    nodeScore.SetAttribute("Width", .Size.Width)
                    nodeScore.SetAttribute("Height", .Size.Height)
                    nodeScore.SetAttribute("Sound3", "10")
                    nodeScore.SetAttribute("Sound4", "100")
                    nodeScore.SetAttribute("Sound5", "1000")
                End With
            Next

            RaiseEvent ReportProgress(Me, New CodingProgressEventArgs(10))

            ' add EM reel images
            If Not String.IsNullOrEmpty(Backglass.currentData.ReelType) Then

                ' collect all necessary reel images
                Dim reelimages As Generic.Dictionary(Of String, Generic.Dictionary(Of String, Image)) = New Generic.Dictionary(Of String, Generic.Dictionary(Of String, Image))
                For Each reeltype As String In Backglass.currentData.ReelType.Split(",")
                    reeltype = reeltype.Trim()
                    Dim exportReel As Boolean = False
                    For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In savescores
                        If score.Value.ReelType = reeltype Then
                            exportReel = True
                        End If
                    Next

                    If exportReel AndAlso Not String.IsNullOrEmpty(reeltype) AndAlso reeltype.Length >= 2 AndAlso Not IsReelImageRendered(reeltype) AndAlso Not IsReelImageDream7(reeltype) Then
                        Dim isEMR_T As Boolean = (reeltype.StartsWith("EMR_T") OrElse reeltype.StartsWith(ImportedStartString & "EMR_T"))
                        Dim isEMR_CT As Boolean = (reeltype.StartsWith("EMR_CT") OrElse reeltype.StartsWith(ImportedStartString & "EMR_CT"))
                        Dim isLED As Boolean = (reeltype.StartsWith("LED") OrElse reeltype.StartsWith(ImportedStartString & "LED"))
                        If Not isEMR_T AndAlso Not isEMR_CT AndAlso Not isLED Then Continue For

                        Dim length As Integer = 2
                        If reeltype.Substring(reeltype.Length - 3, 1) = "_" Then length = 3
                        Dim reelname As String = reeltype.Substring(0, reeltype.Length - length)
                        If Not reelimages.ContainsKey(reelname) Then
                            reelimages.Add(reelname, New Generic.Dictionary(Of String, Image))
                        End If
                        Dim index As Integer = 0
                        Dim exportLimit As Integer = 25
                        Dim generatedCredits As Boolean = isEMR_CT AndAlso reeltype.StartsWith(ImportedStartString) AndAlso savescores.Any(Function(pair) pair.Value.ReelType = reeltype AndAlso ReelLibraryChanges.KeepDigitAspect(pair.Value))
                        If generatedCredits Then
                            exportLimit = GeneralData.currentData.ImportedCreditReelImageSets(CInt(reeltype.Substring(14).Replace("_00", ""))).Length - 1
                        End If
                        Do While True
                            Dim currentname As String
                            If isEMR_CT Then
                                currentname = reelname & "_" & index.ToString("D" & 2)
                            Else
                                currentname = reelname & "_" & If(index < 10, index.ToString("D" & length - 1), "Empty")
                            End If
                            Dim reelimage As Image = Nothing
                            If reeltype.StartsWith(ImportedStartString) Then
                                Try
                                    Select Case reeltype.Substring(8, 5)
                                        Case "EMR_T" : reelimage = GeneralData.currentData.ImportedReelImageSets(CInt(reeltype.Substring(13).Replace("_0", "")))(index)
                                        Case "EMR_C" : reelimage = GeneralData.currentData.ImportedCreditReelImageSets(CInt(reeltype.Substring(14).Replace("_00", "")))(index)
                                        Case "LED_T" : reelimage = GeneralData.currentData.ImportedLEDImageSets(CInt(reeltype.Substring(13).Replace("_0", "")))(index)
                                    End Select
                                Catch ex As IndexOutOfRangeException
                                    ' nothing to do for this error
                                Catch ex As Exception
                                    B2SMessageBox.Show("Key: " & reeltype & vbCrLf & vbCrLf & String.Format(My.Resources.MSG_CreateDirectB2SError, ex.Message), AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
                                End Try
                            Else
                                reelimage = My.Resources.ResourceManager.GetObject(currentname)
                            End If
                            If reelimage IsNot Nothing Then
                                If Not reelimages(reelname).ContainsKey(currentname) Then
                                    ' add standard image
                                    reelimages(reelname).Add(currentname, reelimage)
                                End If
                                ' maybe get out here
                                If index < 0 OrElse If(generatedCredits, index >= exportLimit, index > exportLimit) Then
                                    Exit Do
                                End If
                            ElseIf index > exportLimit Then ' Bound imported credit sets by their actual image count.
                                Exit Do
                            Else
                                ' do not add the empty image because it isn't needed
                                If isLED AndAlso index >= 0 Then
                                    index = -99
                                Else
                                    Exit Do
                                End If
                            End If
                            ' set to next index
                            index += 1
                        Loop
                    End If
                Next

                ' pick up all standard images into simple arrays
                Dim reelimagearrays As Generic.Dictionary(Of String, Image()) = New Generic.Dictionary(Of String, Image())
                For Each reeltype As KeyValuePair(Of String, Generic.Dictionary(Of String, Image)) In reelimages
                    reelimagearrays.Add(reeltype.Key, Nothing)
                    For Each reelimage As KeyValuePair(Of String, Image) In reeltype.Value
                        If reelimagearrays(reeltype.Key) Is Nothing Then
                            ReDim reelimagearrays(reeltype.Key)(0)
                            reelimagearrays(reeltype.Key)(0) = reelimage.Value
                        Else
                            ReDim Preserve reelimagearrays(reeltype.Key)(reelimagearrays(reeltype.Key).Length)
                            reelimagearrays(reeltype.Key)(reelimagearrays(reeltype.Key).Length - 1) = reelimage.Value
                        End If
                    Next
                Next

                ' create intermediate images
                Dim reelintermediates As Generic.Dictionary(Of String, Image()) = New Generic.Dictionary(Of String, Image())
                If Backglass.currentData.ReelIntermediateImageCount > 0 Then
                    For Each reeltype As KeyValuePair(Of String, Generic.Dictionary(Of String, Image)) In reelimages
                        Dim isLED As Boolean = (reeltype.Key.StartsWith("LED") OrElse reeltype.Key.StartsWith(ImportedStartString & "LED"))
                        If Not isLED Then
                            Dim i As Integer = 0
                            For Each reelimage As KeyValuePair(Of String, Image) In reeltype.Value
                                Dim currentimage As Image = reelimagearrays(reeltype.Key)(i)
                                Dim nextimage As Image = Nothing
                                If i >= reelimagearrays(reeltype.Key).Count - 1 Then
                                    nextimage = reelimagearrays(reeltype.Key)(0)
                                Else
                                    nextimage = reelimagearrays(reeltype.Key)(i + 1)
                                End If
                                reelintermediates.Add(reelimage.Key, CreateIntermediates(nextimage, currentimage, Backglass.currentData.ReelIntermediateImageCount, (Backglass.currentData.ReelRollingDirection = eReelRollingDirection.Up)))
                                i += 1
                            Next
                        End If
                    Next
                End If

                ' create and add base XML nodes
                nodeHeader.AppendChild(nodeReels)
                Dim nodeReelsImages As Xml.XmlElement = XML.CreateElement("Images")
                nodeReels.AppendChild(nodeReelsImages)
                Dim nodeReelsIlluImages As Xml.XmlElement = XML.CreateElement("IlluminatedImages")
                nodeReels.AppendChild(nodeReelsIlluImages)
                Dim nodeReelIlluImageSet As Xml.XmlElement() = Nothing
                ReDim nodeReelIlluImageSet(scoreimagesets.Count - 1)
                For i As Integer = 0 To scoreimagesets.Count - 1
                    nodeReelIlluImageSet(i) = XML.CreateElement("Set")
                    nodeReelsIlluImages.AppendChild(nodeReelIlluImageSet(i))
                    nodeReelIlluImageSet(i).SetAttribute("ID", (i + 1).ToString())
                Next

                ' add standard images with intermediates
                For Each reeltype As KeyValuePair(Of String, Generic.Dictionary(Of String, Image)) In reelimages
                    Dim isLED As Boolean = (reeltype.Key.StartsWith("LED") OrElse reeltype.Key.StartsWith(ImportedStartString & "LED"))
                    For Each reelimage As KeyValuePair(Of String, Image) In reeltype.Value
                        ' add new reel image node
                        Dim nodeReelImage As Xml.XmlElement = XML.CreateElement("Image")
                        nodeReelsImages.AppendChild(nodeReelImage)
                        nodeReelImage.SetAttribute("Name", reelimage.Key)
                        nodeReelImage.SetAttribute("CountOfIntermediates", If(isLED, "0", Backglass.currentData.ReelIntermediateImageCount.ToString()))
                        nodeReelImage.SetAttribute("Image", ImageToBase64(reelimage.Value))
                        If Not isLED Then
                            If reelintermediates.ContainsKey(reelimage.Key) Then
                                Dim i As Integer = 1
                                For Each intermediateimage As Image In reelintermediates(reelimage.Key)
                                    nodeReelImage.SetAttribute("IntermediateImage" & i.ToString(), ImageToBase64(intermediateimage))
                                    i += 1
                                Next
                            End If
                        End If
                    Next
                Next

                ' add all illuminated image sets
                For i As Integer = 0 To scoreimagesets.Count - 1
                    Dim keyinfo As String() = scoreimagesets.Keys(i).Split(Chr(1))
                    Dim setreeltype As String = keyinfo(0)
                    Dim length As Integer = 2
                    If setreeltype.Substring(setreeltype.Length - 3, 1) = "_" Then length = 3
                    setreeltype = setreeltype.Substring(0, setreeltype.Length - length)
                    Dim reelilluintensity As Integer = CInt(keyinfo(1))
                    Dim reelillulocation As eReelIlluminationLocation = CInt(keyinfo(2))
                    For Each reeltype As KeyValuePair(Of String, Generic.Dictionary(Of String, Image)) In reelimages
                        Dim isLED As Boolean = (reeltype.Key.StartsWith("LED") OrElse reeltype.Key.StartsWith(ImportedStartString & "LED"))
                        For Each reelimage As KeyValuePair(Of String, Image) In reeltype.Value
                            If reelimage.Key.StartsWith(setreeltype, StringComparison.CurrentCultureIgnoreCase) Then
                                Dim nodeReelIlluImage As Xml.XmlElement = XML.CreateElement("IlluminatedImage")
                                nodeReelIlluImageSet(i).AppendChild(nodeReelIlluImage)
                                nodeReelIlluImage.SetAttribute("Name", reelimage.Key)
                                nodeReelIlluImage.SetAttribute("CountOfIntermediates", If(isLED, "0", Backglass.currentData.ReelIntermediateImageCount.ToString()))
                                Dim illuminatedReelImage As Image = Backglass.currentTabPage.DrawIlluminatedReelImage(reelimage.Value, reelilluintensity, reelillulocation)
                                Try
                                    nodeReelIlluImage.SetAttribute("Image", ImageToBase64(illuminatedReelImage))
                                Finally
                                    If illuminatedReelImage IsNot Nothing AndAlso Not Object.ReferenceEquals(illuminatedReelImage, reelimage.Value) Then
                                        illuminatedReelImage.Dispose()
                                    End If
                                End Try
                                If Not isLED Then
                                    If reelintermediates.ContainsKey(reelimage.Key) Then
                                        Dim j As Integer = 1
                                        For Each intermediateimage As Image In reelintermediates(reelimage.Key)
                                            Dim illuminatedIntermediate As Image = Backglass.currentTabPage.DrawIlluminatedReelImage(intermediateimage, reelilluintensity, reelillulocation)
                                            Try
                                                nodeReelIlluImage.SetAttribute("IntermediateImage" & j.ToString(), ImageToBase64(illuminatedIntermediate))
                                            Finally
                                                If illuminatedIntermediate IsNot Nothing AndAlso Not Object.ReferenceEquals(illuminatedIntermediate, intermediateimage) Then
                                                    illuminatedIntermediate.Dispose()
                                                End If
                                            End Try
                                            j += 1
                                        Next
                                    End If
                                End If
                            End If
                        Next
                    Next
                Next

            End If

            RaiseEvent ReportProgress(Me, New CodingProgressEventArgs(20))

            ' create some illumination stuff
            Dim image As Image = Backglass.currentTabPage.IlluminatedImageOnlyWithAlwaysOnLights()

            ' The editor picture box can temporarily have no Image even though the project
            ' still has a valid main backglass image. Never write an empty Value attribute
            ' to the DirectB2S file: fall back to the project image, then to the source file.
            If image Is Nothing AndAlso .Image IsNot Nothing Then
                image = New Bitmap(.Image)
            End If
            If image Is Nothing AndAlso Not String.IsNullOrWhiteSpace(.ImageFileName) AndAlso IO.File.Exists(.ImageFileName) Then
                Using sourceImage As Image = Drawing.Image.FromFile(.ImageFileName)
                    image = New Bitmap(sourceImage)
                End Using
            End If
            If image Is Nothing Then
                IO.Directory.SetCurrentDirectory(currentDir)
                Throw New InvalidOperationException("The main backglass image could not be loaded. DirectB2S export was cancelled so a black backglass file is not created.")
            End If
            generatedBackglassImage = image

            Dim dmdimage As Image = Backglass.currentTabPage.IlluminatedDMDImageOnlyWithAlwaysOnLights()
            generatedDmdImage = dmdimage
            Dim offimage As Image = Backglass.currentTabPage.OffImage()
            Dim illuminationimage As Image = Backglass.currentTabPage.FirstStoredIlluminationImage()
            Dim thumbnailimage As Image = Backglass.currentData.ThumbnailImage

            RaiseEvent ReportProgress(Me, New CodingProgressEventArgs(40))

            ' Enhanced 2.7.7: always regenerate bulb images for DirectB2S export.
            ' The designer preview can already contain a cached image created before
            ' InFrontOfGlobalMask was changed. Reusing that cache caused front-layer
            ' lights to preview correctly but export as an old fully-masked (often
            ' transparent) image, so they disappeared in VPX. Mark every saved bulb
            ' dirty before collecting the runtime images; DrawImages will dispose and
            ' rebuild each cached entry with the current front/behind mask setting.
            For Each exportBulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In savebulbs
                exportBulb.Value.IsIlluminatedImageDirty = True
            Next

            Dim illuimages As Generic.SortedList(Of Integer, Illumination.Lights.ImageInfo) = Backglass.currentTabPage.IlluminatedImages(image, offimage)

            RaiseEvent ReportProgress(Me, New CodingProgressEventArgs(60))

            Dim illudmdimages As Generic.SortedList(Of Integer, Illumination.Lights.ImageInfo) = Backglass.currentTabPage.IlluminatedDMDImages(dmdimage)

            RaiseEvent ReportProgress(Me, New CodingProgressEventArgs(80))

            ' add illumination
            nodeIllumination.SetAttribute("UnifiedLayerDeck", "1")
            ' Runtime Z ranks are assigned across the complete Designer deck, including
            ' items that do not emit a runtime image. Keep the canvas at that same rank
            ' boundary instead of recounting only exported items, which would move the
            ' divider whenever a hidden or non-exporting item created a rank gap.
            nodeIllumination.SetAttribute("CanvasLayerPosition", .CanvasLayerPosition.ToString())
            ' The DMD deck has its own divider; written only when DMD items are
            ' placed behind the DMD image, so other exports are unchanged.
            If .DMDCanvasLayerPosition > 0 Then nodeIllumination.SetAttribute("DMDCanvasLayerPosition", .DMDCanvasLayerPosition.ToString())
            nodeHeader.AppendChild(nodeIllumination)
            For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In savebulbs
                With bulb.Value
                    If .InitialState <> 2 OrElse (.IsImageSnippit AndAlso .SnippitInfo.PivotAnimationEnabled) OrElse
                       (.BlinkEnabled AndAlso Not .IsImageSnippit AndAlso .IlluMode <> Illumination.eIlluMode.Flasher) Then
                        Dim imageinfo As Illumination.Lights.ImageInfo = Nothing
                        If bulb.Key >= 1000000 Then
                            If illudmdimages.ContainsKey(.ID) Then
                                imageinfo = illudmdimages(.ID)
                            End If
                        Else
                            If illuimages.ContainsKey(.ID) Then
                                imageinfo = illuimages(.ID)
                            End If
                        End If
                        If imageinfo IsNot Nothing Then
                            Dim nodeBulb As Xml.XmlElement = XML.CreateElement("Bulb")
                            nodeIllumination.AppendChild(nodeBulb)
                            ' add main illu info
                            nodeBulb.SetAttribute("Parent", If((.ParentForm = eParentForm.DMD), "DMD", "Backglass"))
                            nodeBulb.SetAttribute("ID", .ID)
                            Dim isRuntimeBlinker As Boolean = (.BlinkEnabled AndAlso Not .IsImageSnippit AndAlso .IlluMode <> Illumination.eIlluMode.Flasher)
                            nodeBulb.SetAttribute("Name", If(isRuntimeBlinker, BlinkRuntimeLightName(.ParentForm, .ID), .Name))
                            If isRuntimeBlinker Then
                                ' A designer light is allowed to have a blank name, but the
                                ' B2S animation scheduler addresses lights by name. Preserve
                                ' the designer value separately and give every timed blinker a
                                ' guaranteed, unique runtime name.
                                nodeBulb.SetAttribute("BlinkDesignerName", .Name)
                                nodeBulb.SetAttribute("BlinkEnabled", "1")
                                nodeBulb.SetAttribute("BlinkInterval", Math.Max(1, Math.Min(60000, .BlinkInterval)).ToString())
                            End If
                            If Backglass.currentData.CommType = eCommType.B2S Then
                                nodeBulb.SetAttribute("B2SID", .B2SID.ToString())
                                nodeBulb.SetAttribute("B2SIDType", CInt(.B2SIDType).ToString())
                                nodeBulb.SetAttribute("B2SValue", .B2SValue.ToString())
                            ElseIf .IsImageSnippit AndAlso .SnippitInfo.SnippitType = eSnippitType.MechRotatingImage Then
                                nodeBulb.SetAttribute("RomID", .SnippitInfo.SnippitMechID.ToString())
                                nodeBulb.SetAttribute("RomIDType", 4)
                            Else
                                nodeBulb.SetAttribute("RomID", .RomID.ToString())
                                nodeBulb.SetAttribute("RomIDType", CInt(.RomIDType).ToString())
                                nodeBulb.SetAttribute("RomInverted", If(.RomInverted, "1", "0"))
                            End If
                            Dim runtimeInitialState As Integer = .InitialState
                            If runtimeInitialState = 2 AndAlso .IsImageSnippit AndAlso .SnippitInfo.PivotAnimationEnabled Then runtimeInitialState = 1
                            If PictureAnimationFrameGroup(.Name).Length > 0 Then
                                runtimeInitialState = If(startupPictureAnimationFrames.Contains(.Name), 1, 0)
                            End If
                            nodeBulb.SetAttribute("InitialState", runtimeInitialState.ToString())
                            nodeBulb.SetAttribute("DualMode", CInt(.DualMode).ToString())
                            If .Intensity <= 0 Then .Intensity = 1
                            nodeBulb.SetAttribute("Intensity", .Intensity.ToString())
                            nodeBulb.SetAttribute("LightColor", Color2String(.LightColor))
                            nodeBulb.SetAttribute("DodgeColor", Color2String(.DodgeColor))
                            nodeBulb.SetAttribute("IlluMode", CInt(.IlluMode).ToString())
                            nodeBulb.SetAttribute("ArtworkPixelLighting", If(.ArtworkPixelLighting, "1", "0"))
                            nodeBulb.SetAttribute("SeparateLightLayer", If(.SeparateLightLayer, "1", "0"))
                            ' Preserve every Designer light/mask control directly on
                            ' the existing runtime object.  These attributes contain
                            ' no duplicate backglass image and are ignored by older
                            ' Servers, but allow a public B2S Pro file to round-trip.
                            nodeBulb.SetAttribute("LightPurpose", CInt(.LightPurpose).ToString())
                            nodeBulb.SetAttribute("GlowSpread", .GlowSpread.ToString())
                            nodeBulb.SetAttribute("GlowSoftness", .GlowSoftness.ToString())
                            nodeBulb.SetAttribute("GlowFalloff", .GlowFalloff.ToString())
                            nodeBulb.SetAttribute("LightDiffusion", .LightDiffusion.ToString())
                            nodeBulb.SetAttribute("LightTemperature", Math.Max(2000, Math.Min(6500, .LightTemperature)).ToString())
                            nodeBulb.SetAttribute("GlowIntensity", .GlowIntensity.ToString())
                            nodeBulb.SetAttribute("GlowBlendMode", .GlowBlendMode.ToString())
                            nodeBulb.SetAttribute("GlowPreviewQuality", .GlowPreviewQuality.ToString())
                            nodeBulb.SetAttribute("FlasherStyle", .FlasherStyle.ToString())
                            nodeBulb.SetAttribute("FlasherSaturation", .FlasherSaturation.ToString())
                            nodeBulb.SetAttribute("FlasherHighlightProtection", .FlasherHighlightProtection.ToString())
                            nodeBulb.SetAttribute("FlasherDarkAreaLift", .FlasherDarkAreaLift.ToString())
                            nodeBulb.SetAttribute("FlasherHotspotX", .FlasherHotspotX.ToString())
                            nodeBulb.SetAttribute("FlasherHotspotY", .FlasherHotspotY.ToString())
                            If Not String.IsNullOrEmpty(.SelectionMaskData) Then nodeBulb.SetAttribute("SelectionMaskData", .SelectionMaskData)
                            nodeBulb.SetAttribute("SelectionTolerance", .SelectionTolerance.ToString())
                            nodeBulb.SetAttribute("SelectionFeather", .SelectionFeather.ToString())
                            nodeBulb.SetAttribute("MaskRadius", .MaskRadius.ToString())
                            nodeBulb.SetAttribute("MaskSmartRadius", If(.MaskSmartRadius, "1", "0"))
                            nodeBulb.SetAttribute("MaskSmooth", .MaskSmooth.ToString())
                            nodeBulb.SetAttribute("MaskFeather", .MaskFeather.ToString())
                            nodeBulb.SetAttribute("MaskContrast", .MaskContrast.ToString())
                            nodeBulb.SetAttribute("MaskShiftEdge", .MaskShiftEdge.ToString())
                            nodeBulb.SetAttribute("ArtworkBrightness", .ArtworkBrightness.ToString())
                            nodeBulb.SetAttribute("ArtworkContrast", .ArtworkContrast.ToString())
                            nodeBulb.SetAttribute("ArtworkAdjustmentPasses", .ArtworkAdjustmentPasses.ToString())
                            If Not String.IsNullOrEmpty(.SnippitInfo.InfinityLightsGroup) Then nodeBulb.SetAttribute("InfinityLightsGroup", .SnippitInfo.InfinityLightsGroup)
                            If Not String.IsNullOrEmpty(.SnippitInfo.InfinityLightsSettings) Then nodeBulb.SetAttribute("InfinityLightsSettings", .SnippitInfo.InfinityLightsSettings)
                            If (.IlluMode = Illumination.eIlluMode.Flasher OrElse .LightPurpose = Illumination.eLightPurpose.Flasher) AndAlso .FlasherPulseDuration > 0 Then
                                nodeBulb.SetAttribute("FlasherPulseDuration", Math.Max(50, Math.Min(5000, .FlasherPulseDuration)).ToString())
                            End If
                            If .FlasherRadialSpikes > 0 Then
                                nodeBulb.SetAttribute("FlasherRadialSpikes", Math.Max(0, Math.Min(100, .FlasherRadialSpikes)).ToString())
                            End If
                            If Not .IsImageSnippit Then
                                nodeBulb.SetAttribute("LightRotationAngle", .LightRotationAngle.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                nodeBulb.SetAttribute("LightDesignLocX", .LocationX.X.ToString())
                                nodeBulb.SetAttribute("LightDesignLocY", .LocationX.Y.ToString())
                                nodeBulb.SetAttribute("LightDesignWidth", .SizeX.Width.ToString())
                                nodeBulb.SetAttribute("LightDesignHeight", .SizeX.Height.ToString())
                            End If
                            nodeBulb.SetAttribute("Visible", If(.Visible, "1", "0"))
                            nodeBulb.SetAttribute("InFrontOfGlobalMask", If(Not .GlobalMaskLayerExplicit OrElse .InFrontOfGlobalMask, "1", "0"))
                            nodeBulb.SetAttribute("GlobalMaskLayerExplicit", If(.GlobalMaskLayerExplicit, "1", "0"))
                            If .DynamicFrontLighting AndAlso Not .IsImageSnippit AndAlso imageinfo.Image IsNot Nothing Then
                                nodeBulb.SetAttribute("DynamicFrontLighting", "1")
                                nodeBulb.SetAttribute("DynamicFrontShowLight", If(.DynamicFrontShowLight, "1", "0"))
                                Dim selectedDynamicFrontTargetIDs As Integer() = .DynamicFrontTargetSnippetIDs.
                                    Where(Function(targetID) targetID > 0).Distinct().ToArray()
                                Dim legacyDynamicFrontTargetID As Integer = Math.Max(0, .DynamicFrontTargetSnippetID)
                                If .DynamicFrontTargetSelectionDefined Then
                                    legacyDynamicFrontTargetID = If(selectedDynamicFrontTargetIDs.Length > 0,
                                                                    selectedDynamicFrontTargetIDs(0), 0)
                                    nodeBulb.SetAttribute("DynamicFrontTargetSnippetIDs",
                                                          String.Join("|", selectedDynamicFrontTargetIDs.
                                                              Select(Function(targetID) targetID.ToString()).ToArray()))
                                End If
                                If legacyDynamicFrontTargetID > 0 Then
                                    nodeBulb.SetAttribute("DynamicFrontTargetSnippetID", legacyDynamicFrontTargetID.ToString())
                                End If
                                nodeBulb.SetAttribute("DynamicLightExposure", Math.Max(0, Math.Min(1600, .GlowIntensity)).ToString())
                                nodeBulb.SetAttribute("DynamicLightColor", Color2String(.LightColor))
                                nodeBulb.SetAttribute("DynamicFlasherStyle", .FlasherStyle.ToString())
                                nodeBulb.SetAttribute("DynamicSaturation", .FlasherSaturation.ToString())
                                nodeBulb.SetAttribute("DynamicHighlightProtection", .FlasherHighlightProtection.ToString())
                                nodeBulb.SetAttribute("DynamicDarkAreaLift", .FlasherDarkAreaLift.ToString())
                                nodeBulb.SetAttribute("DynamicTransmissionContrast", .ArtworkContrast.ToString())
                                nodeBulb.SetAttribute("DynamicLightTemperature", .LightTemperature.ToString())
                                Using field As Bitmap = CreateDynamicFrontLightField(bulb.Value, imageinfo, If(.ParentForm = eParentForm.DMD, dmdimage, image))
                                    If field Is Nothing Then Throw New InvalidOperationException("The dynamic front light field could not be generated for " & .Name & ".")
                                    nodeBulb.SetAttribute("DynamicFrontLightField", ImageToBase64(field))
                                End Using
                            End If

                            ' Timed blinkers are exported as the same ordinary bulb images
                            ' used by animations created in the Animation editor. The animation
                            ' controls visibility only; it must not replace or resize the bulb's
                            ' rendered artwork.
                            If Not .IsImageSnippit AndAlso imageinfo.Image IsNot Nothing Then
                                nodeBulb.SetAttribute("LocX", imageinfo.Rectangle.X.ToString())
                                nodeBulb.SetAttribute("LocY", imageinfo.Rectangle.Y.ToString())
                                nodeBulb.SetAttribute("Width", imageinfo.Image.Width.ToString())
                                nodeBulb.SetAttribute("Height", imageinfo.Image.Height.ToString())
                            Else
                                nodeBulb.SetAttribute("LocX", .LocationX.X)
                                nodeBulb.SetAttribute("LocY", .LocationX.Y)
                                nodeBulb.SetAttribute("Width", .SizeX.Width)
                                nodeBulb.SetAttribute("Height", .SizeX.Height)
                            End If
                            ' snippit stuff
                            Dim runtimeZOrders As Generic.Dictionary(Of Object, Integer) = If(.ParentForm = eParentForm.DMD, dmdRuntimeZOrders, backglassRuntimeZOrders)
                            Dim runtimeZOrder As Integer = 0
                            If runtimeZOrders.TryGetValue(bulb.Value, runtimeZOrder) Then
                                nodeBulb.SetAttribute("ZOrder", runtimeZOrder.ToString())
                            End If
                            ' ZOrder above is a positive runtime rank for the legacy
                            ' server. Keep the editable layer value separately so a
                            ' DirectB2S round trip does not replace the designer stack.
                            nodeBulb.SetAttribute("DesignerZOrder", .ZOrder.ToString())
                            nodeBulb.SetAttribute("LayerOrder", .LayerOrder.ToString())
                            nodeBulb.SetAttribute("IsImageSnippit", If(.IsImageSnippit, "1", "0"))
                            If .SnippitInfo.SnippitType <> eSnippitType.StandardImage Then
                                nodeBulb.SetAttribute("SnippitType", CInt(.SnippitInfo.SnippitType).ToString())
                                nodeBulb.SetAttribute("SnippitRotatingSteps", .SnippitInfo.SnippitRotatingSteps.ToString())
                                nodeBulb.SetAttribute("SnippitRotatingDirection", CInt(.SnippitInfo.SnippitRotatingDirection).ToString())
                                nodeBulb.SetAttribute("SnippitRotatingStopBehaviour", CInt(.SnippitInfo.SnippitRotatingStopBehaviour).ToString())
                                If .SnippitInfo.SnippitType = eSnippitType.SelfRotatingImage Then
                                    nodeBulb.SetAttribute("SnippitRotatingInterval", .SnippitInfo.SnippitRotatingInterval.ToString())
                                End If
                            End If
                            If .IsImageSnippit Then
                                nodeBulb.SetAttribute("DesignerSnippitBrightness", Math.Max(0, Math.Min(200, .SnippitInfo.Brightness)).ToString())
                                If .SnippitInfo.MaskEdgeSoftness <> 0 Then nodeBulb.SetAttribute("SnippitMaskEdgeSoftness", Math.Max(0, Math.Min(300, .SnippitInfo.MaskEdgeSoftness)).ToString())
                                If .SnippitInfo.MaskOutwardDiffusion <> 0 Then nodeBulb.SetAttribute("SnippitMaskOutwardDiffusion", Math.Max(0, Math.Min(300, .SnippitInfo.MaskOutwardDiffusion)).ToString())
                                If .SnippitInfo.MaskShiftEdge <> 0 Then nodeBulb.SetAttribute("SnippitMaskShiftEdge", Math.Max(-100, Math.Min(100, .SnippitInfo.MaskShiftEdge)).ToString())
                                If .IsImageSnippit Then
                                    nodeBulb.SetAttribute("PivotAnimation", If(.SnippitInfo.PivotAnimationEnabled, "1", "0"))
                                    nodeBulb.SetAttribute("PivotX", .SnippitInfo.PivotX.ToString(Globalization.CultureInfo.InvariantCulture))
                                    nodeBulb.SetAttribute("PivotY", .SnippitInfo.PivotY.ToString(Globalization.CultureInfo.InvariantCulture))
                                    nodeBulb.SetAttribute("PivotTipX", .SnippitInfo.PivotTipX.ToString(Globalization.CultureInfo.InvariantCulture))
                                    nodeBulb.SetAttribute("PivotTipY", .SnippitInfo.PivotTipY.ToString(Globalization.CultureInfo.InvariantCulture))
                                    nodeBulb.SetAttribute("PivotDownAngle", .SnippitInfo.PivotDownAngle.ToString(Globalization.CultureInfo.InvariantCulture))
                                    nodeBulb.SetAttribute("PivotUpAngle", .SnippitInfo.PivotUpAngle.ToString(Globalization.CultureInfo.InvariantCulture))
                                    nodeBulb.SetAttribute("PivotDuration", Math.Max(10, Math.Min(5000, .SnippitInfo.PivotDuration)).ToString())
                                    nodeBulb.SetAttribute("PivotRandomStrength", Math.Max(0.0F, Math.Min(100.0F, .SnippitInfo.PivotRandomStrength)).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                    If .SnippitInfo.PivotAutomaticOscillation Then nodeBulb.SetAttribute("PivotAutomaticOscillation", "1")
                                    If .SnippitInfo.PivotPhysicsEnabled Then nodeBulb.SetAttribute("PivotPhysicsEnabled", "1")
                                    nodeBulb.SetAttribute("PivotPhysicsWeight", Math.Max(0.1F, Math.Min(100.0F, .SnippitInfo.PivotPhysicsWeight)).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                    nodeBulb.SetAttribute("PivotPhysicsFriction", Math.Max(0.0F, Math.Min(20.0F, .SnippitInfo.PivotPhysicsFriction)).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                    nodeBulb.SetAttribute("PivotPhysicsGrip", Math.Max(0.0F, Math.Min(1.0F, .SnippitInfo.PivotPhysicsGrip)).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                    nodeBulb.SetAttribute("PivotPhysicsResponseMode", Math.Max(0, Math.Min(2, .SnippitInfo.PivotPhysicsResponseMode)).ToString())
                                    nodeBulb.SetAttribute("PivotPhysicsKnockdownAngle", Math.Max(-360.0F, Math.Min(360.0F, .SnippitInfo.PivotPhysicsKnockdownAngle)).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                    nodeBulb.SetAttribute("PivotPhysicsKnockdownDuration", Math.Max(10, Math.Min(5000, .SnippitInfo.PivotPhysicsKnockdownDuration)).ToString())
                                    nodeBulb.SetAttribute("PivotPhysicsResetDelay", Math.Max(0, Math.Min(30000, .SnippitInfo.PivotPhysicsResetDelay)).ToString())
                                    If .SnippitInfo.PivotPhysicsBounce > 0.0F Then nodeBulb.SetAttribute("PivotPhysicsBounce", Math.Min(90.0F, .SnippitInfo.PivotPhysicsBounce).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                    If .SnippitInfo.PivotPhysicsBounceForward > 0.0F Then nodeBulb.SetAttribute("PivotPhysicsBounceForward", Math.Min(90.0F, .SnippitInfo.PivotPhysicsBounceForward).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                    If .SnippitInfo.PivotPhysicsBounce > 0.0F OrElse .SnippitInfo.PivotPhysicsBounceForward > 0.0F Then nodeBulb.SetAttribute("PivotPhysicsBounceTime", Math.Max(20, Math.Min(2000, .SnippitInfo.PivotPhysicsBounceTime)).ToString())
                                    If .SnippitInfo.PivotPhysicsEnabled AndAlso .SnippitInfo.PivotWeightEnabled Then
                                        nodeBulb.SetAttribute("PivotWeight", "1")
                                        nodeBulb.SetAttribute("PivotWeightX", .SnippitInfo.PivotWeightX.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PivotWeightY", .SnippitInfo.PivotWeightY.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PivotWeightStrength", Math.Max(1.0F, Math.Min(100.0F, .SnippitInfo.PivotWeightStrength)).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                    End If
                                    nodeBulb.SetAttribute("PivotTriggerType", Math.Max(0, Math.Min(5, .SnippitInfo.PivotTriggerType)).ToString())
                                    nodeBulb.SetAttribute("PivotTriggerID", Math.Max(0, Math.Min(255, .SnippitInfo.PivotTriggerID)).ToString())
                                    nodeBulb.SetAttribute("PivotDownTrigger", .SnippitInfo.PivotDownTrigger.Trim())
                                    nodeBulb.SetAttribute("PivotUpTrigger", .SnippitInfo.PivotUpTrigger.Trim())
                                    If .SnippitInfo.PivotTriggerReverse Then nodeBulb.SetAttribute("PivotTriggerReverse", "1")
                                    If .SnippitInfo.PivotStartUp Then nodeBulb.SetAttribute("PivotStartUp", "1")
                                    If Not String.IsNullOrWhiteSpace(.SnippitInfo.PivotAttachTo) Then nodeBulb.SetAttribute("PivotAttachTo", .SnippitInfo.PivotAttachTo.Trim())
                                    If .SnippitInfo.PivotPunch AndAlso Not String.IsNullOrWhiteSpace(.SnippitInfo.PivotAttachTo) Then
                                        nodeBulb.SetAttribute("PivotPunch", "1")
                                        nodeBulb.SetAttribute("PivotPunchX", .SnippitInfo.PivotPunchX.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PivotPunchY", .SnippitInfo.PivotPunchY.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                    End If
                                    If .SnippitInfo.PivotPositionCount >= 2 Then
                                        nodeBulb.SetAttribute("PivotPositions", Math.Min(360, .SnippitInfo.PivotPositionCount).ToString())
                                        nodeBulb.SetAttribute("PivotPositionStart", Math.Max(1, Math.Min(.SnippitInfo.PivotPositionCount, .SnippitInfo.PivotPositionStart)).ToString())
                                        nodeBulb.SetAttribute("PivotPositionDirection", If(.SnippitInfo.PivotPositionDirection < 0, "-1", "1"))
                                        If .SnippitInfo.PivotPositionArc Then nodeBulb.SetAttribute("PivotPositionArc", "1")
                                    End If
                                    If .SnippitInfo.PivotAnimationEnabled AndAlso Not String.IsNullOrWhiteSpace(.SnippitInfo.PivotStrikeTarget) Then
                                        nodeBulb.SetAttribute("PivotStrikeTarget", .SnippitInfo.PivotStrikeTarget.Trim())
                                        nodeBulb.SetAttribute("PivotStrikeStrength", Math.Max(1.0F, Math.Min(300.0F, .SnippitInfo.PivotStrikeStrength)).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        If Not .SnippitInfo.PivotStrikeContact Then
                                            nodeBulb.SetAttribute("PivotStrikeContact", "0")
                                            nodeBulb.SetAttribute("PivotStrikeDirection", If(.SnippitInfo.PivotStrikeDirection < 0, "-1", "1"))
                                        End If
                                    End If
                                    If .SnippitInfo.PhysicsBall OrElse .SnippitInfo.PhysicsFloorPoints.Count >= 2 OrElse .SnippitInfo.PhysicsBoundaryPaths.Count > 0 Then
                                        nodeBulb.SetAttribute("PhysicsBall", If(.SnippitInfo.PhysicsBall, "1", "0"))
                                        If .SnippitInfo.PhysicsBall AndAlso Not String.IsNullOrEmpty(.SelectionMaskData) Then
                                            nodeBulb.SetAttribute("PhysicsSelectionMaskData", .SelectionMaskData)
                                        End If
                                        nodeBulb.SetAttribute("PhysicsFlipperName", .SnippitInfo.PhysicsFlipperName.Trim())
                                        If .SnippitInfo.PhysicsPivotTargetNames.Count > 0 Then nodeBulb.SetAttribute("PhysicsPivotTargetNames", String.Join("|", .SnippitInfo.PhysicsPivotTargetNames.Select(Function(name) name.Replace("|", " ").Trim()).Where(Function(name) name.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()))
                                        If Not String.IsNullOrWhiteSpace(.SnippitInfo.PhysicsBounds) Then nodeBulb.SetAttribute("PhysicsBounds", .SnippitInfo.PhysicsBounds.Trim())
                                        nodeBulb.SetAttribute("PhysicsGravity", Math.Max(0.0F, Math.Min(10000.0F, .SnippitInfo.PhysicsGravity)).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PhysicsFlipperStrength", Math.Max(0.0F, Math.Min(5.0F, .SnippitInfo.PhysicsFlipperStrength)).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PhysicsBoundaryBounce", Math.Max(0.0F, Math.Min(1.0F, .SnippitInfo.PhysicsBoundaryBounce)).ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        If .SnippitInfo.PhysicsFloorPoints.Count >= 2 Then nodeBulb.SetAttribute("PhysicsFloorPoints", SerializeMotionPathPoints(.SnippitInfo.PhysicsFloorPoints))
                                        If .SnippitInfo.PhysicsBoundaryPaths.Any(Function(path) path IsNot Nothing AndAlso path.Count >= 2) Then nodeBulb.SetAttribute("PhysicsBoundaries", SerializePhysicsBoundaries(.SnippitInfo.PhysicsBoundaryPaths))
                                        If .SnippitInfo.PhysicsBoundaryNames.Count > 0 Then nodeBulb.SetAttribute("PhysicsBoundaryNames", String.Join("|", .SnippitInfo.PhysicsBoundaryNames.Select(Function(name) name.Replace("|", " ").Trim()).ToArray()))
                                        If .SnippitInfo.PhysicsBoundaryLocks.Count > 0 Then nodeBulb.SetAttribute("PhysicsBoundaryLocks", String.Join("|", .SnippitInfo.PhysicsBoundaryLocks.Select(Function(locked) If(locked, "1", "0")).ToArray()))
                                        If .SnippitInfo.PhysicsBoundarySegmentBounces.Any(Function(values) values IsNot Nothing AndAlso values.Any(Function(value) value >= 0.0F)) Then
                                            nodeBulb.SetAttribute("PhysicsBoundarySegmentBounces", SerializePhysicsBoundarySegmentBounces(.SnippitInfo.PhysicsBoundaryPaths, .SnippitInfo.PhysicsBoundarySegmentBounces))
                                        End If
                                    If .SnippitInfo.PhysicsObstacles.Count > 0 Then nodeBulb.SetAttribute("PhysicsObstacles", SerializePhysicsObstacles(.SnippitInfo.PhysicsObstacles))
                                    If .SnippitInfo.PhysicsObstacleBounces.Count > 0 Then nodeBulb.SetAttribute("PhysicsObstacleBounces", String.Join(",", .SnippitInfo.PhysicsObstacleBounces.Select(Function(value) value.ToString("R", Globalization.CultureInfo.InvariantCulture)).ToArray()))
                                    If .SnippitInfo.PhysicsSwitchZones.Count > 0 Then
                                        nodeBulb.SetAttribute("PhysicsSwitchZones", SerializePhysicsSwitchZones(.SnippitInfo.PhysicsSwitchZones, .SnippitInfo.PhysicsSwitchIDs))
                                        If .SnippitInfo.PhysicsSwitchAngles.Any(Function(angle) Math.Abs(angle) >= 0.001F) Then
                                            nodeBulb.SetAttribute("PhysicsSwitchAngles", SerializePhysicsSwitchAngles(.SnippitInfo.PhysicsSwitchZones.Count, .SnippitInfo.PhysicsSwitchAngles))
                                        End If
                                        If .SnippitInfo.PhysicsSwitchSoundNames.Any(Function(name) Not String.IsNullOrWhiteSpace(name)) Then
                                            nodeBulb.SetAttribute("PhysicsSwitchSoundNames", SerializePhysicsSwitchStrings(.SnippitInfo.PhysicsSwitchZones.Count, .SnippitInfo.PhysicsSwitchSoundNames))
                                            nodeBulb.SetAttribute("PhysicsSwitchSoundVolumes", SerializePhysicsSwitchVolumes(.SnippitInfo.PhysicsSwitchZones.Count, .SnippitInfo.PhysicsSwitchSoundVolumes))
                                        End If
                                        If .SnippitInfo.PhysicsSwitchLightIDs.Any(Function(ids) Not String.IsNullOrWhiteSpace(ids)) Then
                                            nodeBulb.SetAttribute("PhysicsSwitchLights", SerializePhysicsSwitchStrings(.SnippitInfo.PhysicsSwitchZones.Count, .SnippitInfo.PhysicsSwitchLightIDs))
                                            nodeBulb.SetAttribute("PhysicsSwitchLightTimes", SerializePhysicsSwitchLightTimes(.SnippitInfo.PhysicsSwitchZones.Count, .SnippitInfo.PhysicsSwitchLightTimes))
                                        End If
                                    End If
                                    If .SnippitInfo.PhysicsLauncherEnabled Then
                                        nodeBulb.SetAttribute("PhysicsLauncherEnabled", "1")
                                        If .SnippitInfo.PhysicsLauncherFollowPivot Then nodeBulb.SetAttribute("PhysicsLauncherFollowPivot", "1")
                                        nodeBulb.SetAttribute("PhysicsLauncherTriggerType", .SnippitInfo.PhysicsLauncherTriggerType.ToString())
                                        nodeBulb.SetAttribute("PhysicsLauncherTriggerID", .SnippitInfo.PhysicsLauncherTriggerID.ToString())
                                        nodeBulb.SetAttribute("PhysicsLauncherX", .SnippitInfo.PhysicsLauncherX.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PhysicsLauncherY", .SnippitInfo.PhysicsLauncherY.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PhysicsLauncherAngle", .SnippitInfo.PhysicsLauncherAngle.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PhysicsLauncherStrength", .SnippitInfo.PhysicsLauncherStrength.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PhysicsLauncherRandomAngle", .SnippitInfo.PhysicsLauncherRandomAngle.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PhysicsLauncherRandomStrength", .SnippitInfo.PhysicsLauncherRandomStrength.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        nodeBulb.SetAttribute("PhysicsLauncherCaptureRadius", .SnippitInfo.PhysicsLauncherCaptureRadius.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        If .SnippitInfo.PhysicsLauncher2Enabled Then
                                            nodeBulb.SetAttribute("PhysicsLauncher2Enabled", "1")
                                            nodeBulb.SetAttribute("PhysicsLauncher2TriggerType", .SnippitInfo.PhysicsLauncher2TriggerType.ToString())
                                            nodeBulb.SetAttribute("PhysicsLauncher2TriggerID", .SnippitInfo.PhysicsLauncher2TriggerID.ToString())
                                            nodeBulb.SetAttribute("PhysicsLauncher2X", .SnippitInfo.PhysicsLauncher2X.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                            nodeBulb.SetAttribute("PhysicsLauncher2Y", .SnippitInfo.PhysicsLauncher2Y.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                            nodeBulb.SetAttribute("PhysicsLauncher2Angle", .SnippitInfo.PhysicsLauncher2Angle.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                            nodeBulb.SetAttribute("PhysicsLauncher2Strength", .SnippitInfo.PhysicsLauncher2Strength.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                            nodeBulb.SetAttribute("PhysicsLauncher2RandomAngle", .SnippitInfo.PhysicsLauncher2RandomAngle.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                            nodeBulb.SetAttribute("PhysicsLauncher2RandomStrength", .SnippitInfo.PhysicsLauncher2RandomStrength.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                            nodeBulb.SetAttribute("PhysicsLauncher2CaptureRadius", .SnippitInfo.PhysicsLauncher2CaptureRadius.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                        End If
                                    End If
                                    End If
                                End If
                                If .SnippitInfo.MotionPathRollEnabled Then nodeBulb.SetAttribute("MotionPathRollEnabled", "1")
                                If .SnippitInfo.MotionPathPoints.Count >= 2 Then
                                    nodeBulb.SetAttribute("MotionPathPoints", SerializeMotionPathPoints(.SnippitInfo.MotionPathPoints))
                                    nodeBulb.SetAttribute("MotionPathDuration", Math.Max(250, Math.Min(30000, .SnippitInfo.MotionPathDuration)).ToString())
                                    nodeBulb.SetAttribute("MotionPathLoop", If(.SnippitInfo.MotionPathLoop, "1", "0"))
                                    nodeBulb.SetAttribute("MotionPathSwitchID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathSwitchID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathStopSwitchID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathStopSwitchID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathStopLampID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathStopLampID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathStopSolenoidID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathStopSolenoidID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathResumeSwitchID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathResumeSwitchID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathResumeLampID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathResumeLampID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathResumeSolenoidID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathResumeSolenoidID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathRemoveSwitchID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathRemoveSwitchID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathSolenoidID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathSolenoidID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathLampID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathLampID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathB2SID", Math.Max(0, Math.Min(250, .SnippitInfo.MotionPathB2SID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathStopB2SID", Math.Max(0, Math.Min(250, .SnippitInfo.MotionPathStopB2SID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathResumeB2SID", Math.Max(0, Math.Min(250, .SnippitInfo.MotionPathResumeB2SID)).ToString())
                                    nodeBulb.SetAttribute("MotionPathQueueTriggers", If(.SnippitInfo.MotionPathQueueTriggers, "1", "0"))
                                    If Not String.IsNullOrWhiteSpace(.SnippitInfo.MotionPathSequenceGroup) Then
                                        nodeBulb.SetAttribute("MotionPathSequenceGroup", .SnippitInfo.MotionPathSequenceGroup.Trim())
                                        nodeBulb.SetAttribute("MotionPathSequenceOrder", Math.Max(1, Math.Min(999, .SnippitInfo.MotionPathSequenceOrder)).ToString())
                                        If .SnippitInfo.MotionPathDrainAll Then nodeBulb.SetAttribute("MotionPathDrainAll", "1")
                                        If .SnippitInfo.MotionPathGravityDrop Then nodeBulb.SetAttribute("MotionPathGravityDrop", "1")
                                        If .SnippitInfo.MotionPathRespawnEnabled Then
                                            nodeBulb.SetAttribute("MotionPathRespawnEnabled", "1")
                                            nodeBulb.SetAttribute("MotionPathRespawnX", .SnippitInfo.MotionPathRespawnPoint.X.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                            nodeBulb.SetAttribute("MotionPathRespawnY", .SnippitInfo.MotionPathRespawnPoint.Y.ToString("R", Globalization.CultureInfo.InvariantCulture))
                                            nodeBulb.SetAttribute("MotionPathRespawnDuration", Math.Max(50, Math.Min(5000, .SnippitInfo.MotionPathRespawnDuration)).ToString())
                                        End If
                                    End If
                                    If .SnippitInfo.MotionPathExitPoints.Count >= 2 OrElse .SnippitInfo.MotionPathGravityDrop Then
                                        If .SnippitInfo.MotionPathExitPoints.Count >= 2 Then
                                            nodeBulb.SetAttribute("MotionPathExitPoints", SerializeMotionPathPoints(.SnippitInfo.MotionPathExitPoints))
                                            nodeBulb.SetAttribute("MotionPathExitDuration", Math.Max(250, Math.Min(30000, .SnippitInfo.MotionPathExitDuration)).ToString())
                                        End If
                                        nodeBulb.SetAttribute("MotionPathRemoveSolenoidID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathRemoveSolenoidID)).ToString())
                                        nodeBulb.SetAttribute("MotionPathRemoveLampID", Math.Max(0, Math.Min(255, .SnippitInfo.MotionPathRemoveLampID)).ToString())
                                        nodeBulb.SetAttribute("MotionPathRemoveB2SID", Math.Max(0, Math.Min(250, .SnippitInfo.MotionPathRemoveB2SID)).ToString())
                                    End If
                                End If
                                ' Path Animation: written only when enabled on this snippet.
                                .SnippitInfo.PathAnim.WriteTo(nodeBulb)
                            End If
                            If .IsImageSnippit AndAlso .SnippitInfo.SnippitType = eSnippitType.StandardImage AndAlso .SnippitInfo.AutomaticRotationEnabled Then
                                nodeBulb.SetAttribute("AutomaticRotationEnabled", If(.SnippitInfo.AutomaticRotationEnabled, "1", "0"))
                                nodeBulb.SetAttribute("AutomaticRotationContinuous", If(.SnippitInfo.AutomaticRotationContinuous, "1", "0"))
                                nodeBulb.SetAttribute("AutomaticRotationTriggerID", Math.Max(0, .SnippitInfo.AutomaticRotationTriggerID).ToString())
                                nodeBulb.SetAttribute("AutomaticRotationTriggerType", CInt(If(.SnippitInfo.AutomaticRotationTriggerType = eRomIDType.B2SCommand, eRomIDType.B2SCommand, If(.SnippitInfo.AutomaticRotationTriggerType = eRomIDType.Switch, eRomIDType.Switch, If(.SnippitInfo.AutomaticRotationTriggerType = eRomIDType.Solenoid, eRomIDType.Solenoid, eRomIDType.Lamp)))).ToString())
                                nodeBulb.SetAttribute("AutomaticRotationSteps", .SnippitInfo.AutomaticRotationSteps.ToString())
                                nodeBulb.SetAttribute("AutomaticRotationInterval", .SnippitInfo.AutomaticRotationInterval.ToString())
                                nodeBulb.SetAttribute("AutomaticRotationDirection", CInt(.SnippitInfo.AutomaticRotationDirection).ToString())
                                nodeBulb.SetAttribute("AutomaticRotationStopBehaviour", CInt(.SnippitInfo.AutomaticRotationStopBehaviour).ToString())
                            End If
                            ' image and maybe off image
                            Dim fullResolutionSnippet As Image = Nothing
                            nodeBulb.SetAttribute("Image", If(imageinfo.Image IsNot Nothing, ImageToBase64(imageinfo.Image), ""))
                            If .IsImageSnippit AndAlso .Image IsNot Nothing AndAlso
                               .SnippitInfo.SnippitType = eSnippitType.StandardImage AndAlso
                               Not .SnippitInfo.AutomaticRotationEnabled AndAlso Not .SnippitInfo.PivotAnimationEnabled Then
                                ' Embedded designer data already stores the untouched source.
                                ' Older servers continue to use the existing Image fallback.
                                If imageinfo.Image IsNot Nothing AndAlso imageinfo.Image.Size <> .Size Then
                                    Using fallback As Image = imageinfo.Image.Resized(.Size)
                                        nodeBulb.SetAttribute("Image", ImageToBase64(fallback))
                                    End Using
                                End If
                                fullResolutionSnippet = CreateFullResolutionSnippet(bulb.Value, If(.ParentForm = eParentForm.DMD, dmdimage, image), Not .SnippitInfo.PhysicsBall)
                            End If
                            If imageinfo.OffImage IsNot Nothing Then
                                nodeBulb.SetAttribute("OffImage", ImageToBase64(imageinfo.OffImage))
                            End If
                            If .IsImageSnippit AndAlso .Image IsNot Nothing Then
                                Dim designerSourceImage As String = ImageToBase64(.Image)
                                If Not String.Equals(designerSourceImage, nodeBulb.GetAttribute("Image"), StringComparison.Ordinal) Then
                                    nodeBulb.SetAttribute("DesignerSourceImage", designerSourceImage)
                                End If
                            End If
                            If fullResolutionSnippet IsNot Nothing Then
                                Using fullResolutionSnippet
                                    Dim fullResolutionData As String = ImageToBase64(fullResolutionSnippet)
                                    Dim storedPicture As String = StoredPictureEqualTo(nodeBulb, fullResolutionSnippet, fullResolutionData)
                                    If storedPicture.Length > 0 Then
                                        nodeBulb.SetAttribute("RuntimeSnippitSource", storedPicture)
                                        If nodeBulb.GetAttribute(storedPicture) = fullResolutionData Then nodeBulb.SetAttribute("RuntimeSnippitSourceExact", "1")
                                    Else
                                        nodeBulb.SetAttribute("RuntimeSnippitImage", fullResolutionData)
                                    End If
                                End Using
                            End If

                            ' add additional illu info for reimport
                            nodeBulb.SetAttribute("Text", .Text)
                            nodeBulb.SetAttribute("TextAlignment", CInt(.TextAlignment).ToString())
                            nodeBulb.SetAttribute("FontName", .FontName)
                            nodeBulb.SetAttribute("FontSize", CInt(.FontSize * 100).ToString())
                            nodeBulb.SetAttribute("FontStyle", CInt(.FontStyle).ToString())
                            Illumination.TextShapeXml.Write(nodeBulb, .TextShape())
                            If .TextVertical Then nodeBulb.SetAttribute("TextVertical", "1")

                            ' Export one runtime-rotated image. The matching B2S Server draws
                            ' this canvas at the current angle instead of expanding it into a
                            ' large XML frame sequence or an in-memory bitmap cache.
                            If .IsImageSnippit AndAlso .SnippitInfo.SnippitType = eSnippitType.StandardImage AndAlso .SnippitInfo.AutomaticRotationEnabled AndAlso imageinfo.Image IsNot Nothing Then
                                nodeBulb.RemoveAttribute("B2SID")
                                nodeBulb.RemoveAttribute("B2SIDType")
                                nodeBulb.RemoveAttribute("B2SValue")
                                Dim continuousRotation As Boolean = (.SnippitInfo.AutomaticRotationContinuous OrElse .SnippitInfo.AutomaticRotationTriggerID <= 0)
                                nodeBulb.SetAttribute("RomID", If(continuousRotation, 0, Math.Max(0, .SnippitInfo.AutomaticRotationTriggerID)).ToString())
                                nodeBulb.SetAttribute("RomIDType", If(continuousRotation, 0, CInt(If(.SnippitInfo.AutomaticRotationTriggerType = eRomIDType.B2SCommand, eRomIDType.Lamp, .SnippitInfo.AutomaticRotationTriggerType))).ToString())
                                nodeBulb.SetAttribute("RomInverted", "0")
                                ' One-image rotation is its own Standard Image format.
                                ' It never carries a legacy rotating-snippet contract.
                                nodeBulb.RemoveAttribute("SnippitType")
                                nodeBulb.RemoveAttribute("SnippitRotatingSteps")
                                nodeBulb.RemoveAttribute("SnippitRotatingInterval")
                                nodeBulb.RemoveAttribute("SnippitRotatingDirection")
                                nodeBulb.RemoveAttribute("SnippitRotatingStopBehaviour")

                                Dim rotationSource As Image = imageinfo.Image
                                Dim disposeRotationSource As Boolean = False
                                Try
                                    Dim originalLocX As Integer = CInt(.LocationX.X)
                                    Dim originalLocY As Integer = CInt(.LocationX.Y)
                                    Dim originalWidth As Integer = Math.Max(1, CInt(.SizeX.Width))
                                    Dim originalHeight As Integer = Math.Max(1, CInt(.SizeX.Height))
                                    ' The server displays the snippet at SizeX, so generating
                                    ' rotation frames from the much larger source bitmap only
                                    ' wastes CPU, XML space and preview decode time. Scale once
                                    ' to the real runtime size before creating the square canvas.
                                    Using runtimeRotationSource As Image = CreateRuntimeSizedRotationSource(rotationSource, originalWidth, originalHeight)
                                    Using rotationCanvas As Image = CreateAutomaticRotationCanvas(runtimeRotationSource)
                                    ' Use the actual generated canvas size for both the
                                    ' embedded PNG and its runtime rectangle. Circular
                                    ' wheel art already lives on a square transparent
                                    ' canvas and must keep that square: expanding it to
                                    ' the diagonal can move the rectangle above the
                                    ' backglass and into the server's cutoff region.
                                    Dim displaySide As Integer = rotationCanvas.Width
                                    Dim frameLocX As Integer = CInt(Math.Round(originalLocX - ((displaySide - originalWidth) / 2.0R), MidpointRounding.AwayFromZero))
                                    Dim frameLocY As Integer = CInt(Math.Round(originalLocY - ((displaySide - originalHeight) / 2.0R), MidpointRounding.AwayFromZero))
                                    nodeBulb.SetAttribute("LocX", frameLocX.ToString())
                                    nodeBulb.SetAttribute("LocY", frameLocY.ToString())
                                    nodeBulb.SetAttribute("Width", displaySide.ToString())
                                    nodeBulb.SetAttribute("Height", displaySide.ToString())
                                    ' Keep the rotating artwork independent. Behind-canvas
                                    ' compositing must happen after rotation in the server;
                                    ' baking the canvas mask here makes that mask rotate too.
                                    nodeBulb.SetAttribute("Image", ImageToBase64(rotationCanvas))
                                    nodeBulb.RemoveAttribute("OffImage")
                                End Using
                                End Using
                                Finally
                                    If disposeRotationSource AndAlso rotationSource IsNot Nothing Then rotationSource.Dispose()
                                End Try
                            End If
                        End If
                    End If
                End With
            Next

            RaiseEvent ReportProgress(Me, New CodingProgressEventArgs(90))

            ' Embed motion-sensor WAVs once, regardless of how many zones use
            ' the same resource. Legacy files with no sensor sounds omit the
            ' Sounds node exactly as before.
            Dim physicsSounds As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
            For Each sensorBulb As Illumination.BulbInfo In savebulbs.Values
                For soundIndex As Integer = 0 To Math.Min(sensorBulb.SnippitInfo.PhysicsSwitchSoundNames.Count,
                                                          sensorBulb.SnippitInfo.PhysicsSwitchSoundData.Count) - 1
                    Dim soundName As String = If(sensorBulb.SnippitInfo.PhysicsSwitchSoundNames(soundIndex), String.Empty).Trim()
                    Dim soundData As String = If(sensorBulb.SnippitInfo.PhysicsSwitchSoundData(soundIndex), String.Empty).Trim()
                    If soundName.Length > 0 AndAlso soundData.Length > 0 AndAlso Not physicsSounds.ContainsKey(soundName) Then
                        physicsSounds.Add(soundName, soundData)
                    End If
                Next
            Next
            If physicsSounds.Count > 0 Then
                nodeHeader.AppendChild(nodeSounds)
                For Each sound As KeyValuePair(Of String, String) In physicsSounds
                    Dim nodeSound As Xml.XmlElement = XML.CreateElement("Sound")
                    nodeSounds.AppendChild(nodeSound)
                    nodeSound.SetAttribute("Name", sound.Key)
                    nodeSound.SetAttribute("Type", "wav")
                    nodeSound.SetAttribute("Stream", sound.Value)
                Next
            End If

            ' B2S Pro: carry the imported <Displays> element (VPX B2S plugin DMD positions) over unchanged
            If Not String.IsNullOrEmpty(.DisplaysXml) Then
                Dim displaysDoc As New Xml.XmlDocument()
                displaysDoc.LoadXml(.DisplaysXml)
                nodeHeader.AppendChild(XML.ImportNode(displaysDoc.DocumentElement, True))
            End If

            ' add images
            nodeHeader.AppendChild(nodeImages)
            ' B2S Pro previews transparent canvas openings over this neutral
            ' backing. Carry that intent into new directB2S exports so the
            ' server result matches the editor without changing legacy files.
            nodeImages.SetAttribute("B2SProTransparentCanvasBacking", "96.96.96")
            If offimage IsNot Nothing Then
                AddXMLAttribute(XML, nodeImages, "BackglassOffImage", "Value", ImageToBase64(offimage))
                AddXMLAttribute(XML, nodeImages, "BackglassOnImage", "Value", ImageToBase64(image))
                AddXMLAttribute(XML, nodeImages, "BackglassOnImage", "FileName", .ImageFileName)
                If Backglass.currentTabPage.OnImageRomID > 0 Then
                    AddXMLAttribute(XML, nodeImages, "BackglassOnImage", "RomID", Backglass.currentTabPage.OnImageRomID.ToString())
                    AddXMLAttribute(XML, nodeImages, "BackglassOnImage", "RomIDType", CInt(Backglass.currentTabPage.OnImageRomIDType).ToString())
                End If
            Else
                AddXMLAttribute(XML, nodeImages, "BackglassImage", "Value", ImageToBase64(image))
                AddXMLAttribute(XML, nodeImages, "BackglassImage", "FileName", .ImageFileName)
            End If
            If dmdimage IsNot Nothing Then
                AddXMLAttribute(XML, nodeImages, "DMDImage", "Value", ImageToBase64(dmdimage))
                AddXMLAttribute(XML, nodeImages, "DMDImage", "FileName", .DMDImageFileName)
            End If
            If illuminationimage IsNot Nothing Then
                AddXMLAttribute(XML, nodeImages, "IlluminationImage", "Value", ImageToBase64(illuminationimage))
            End If
            If thumbnailimage IsNot Nothing Then
                AddXMLAttribute(XML, nodeImages, "ThumbnailImage", "Value", ImageToBase64(thumbnailimage))
            End If

        End With

        ' Save beside the destination and replace it atomically. If serialization
        ' fails, the last known-good B2S Pro file remains untouched.
        Dim temporaryExport As String = IO.Path.Combine(workingDirectory,
                                                        "." & IO.Path.GetFileName(exportedFile) & "." & Guid.NewGuid().ToString("N") & ".tmp")
        Try
            XML.Save(temporaryExport)
            If IO.File.Exists(exportedFile) Then
                IO.File.Replace(temporaryExport, exportedFile, Nothing)
            Else
                IO.File.Move(temporaryExport, exportedFile)
            End If
        Finally
            If IO.File.Exists(temporaryExport) Then IO.File.Delete(temporaryExport)
        End Try

        If Not isRecoverySnapshot Then
            lastExportedData = Backglass.currentData
            lastExportedChangeVersion = Backglass.currentData.ChangeVersion
            lastExportedFile = exportedFile
        End If

        RaiseEvent ReportProgress(Me, New CodingProgressEventArgs(100))

        Return ret
        Finally
            If generatedDmdImage IsNot Nothing Then generatedDmdImage.Dispose()
            If generatedBackglassImage IsNot Nothing Then generatedBackglassImage.Dispose()
            IO.Directory.SetCurrentDirectory(currentDir)
        End Try

    End Function

    Public Function ImportBackglassFile(ByRef _backglassData As Backglass.Data,
                                        ByVal filename As String,
                                        Optional ByVal preserveEmbeddedVSName As Boolean = False) As Boolean

        Dim ret As Boolean = True

        If Not IO.File.Exists(filename) Then
            Return False
        End If

        Dim XML As Xml.XmlDocument = New Xml.XmlDocument
        Try
            XML.Load(filename)
        Catch ex As Exception
            B2SMessageBox.Show(String.Format(My.Resources.MSG_ImportError, ex.Message), AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try

        If XML IsNot Nothing AndAlso XML.SelectSingleNode("DirectB2SData") IsNot Nothing Then

            Dim version As String = XML.SelectSingleNode("DirectB2SData").Attributes("Version").InnerText
            If version < DirectB2SVersionWithImportFeature Then

                B2SMessageBox.Show(My.Resources.MSG_CannotImport, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)

            Else

                Dim topnode As Xml.XmlElement = XML.SelectNodes("DirectB2SData")(0)
                Dim importedPhysicsSounds As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
                For Each soundNode As Xml.XmlElement In topnode.SelectNodes("Sounds/Sound")
                    If soundNode.Attributes("Name") Is Nothing OrElse soundNode.Attributes("Stream") Is Nothing Then Continue For
                    Dim importedName As String = soundNode.Attributes("Name").InnerText.Trim()
                    If importedName.Length > 0 AndAlso Not importedPhysicsSounds.ContainsKey(importedName) Then
                        importedPhysicsSounds.Add(importedName, soundNode.Attributes("Stream").InnerText.Trim())
                    End If
                Next
                Dim designerDataNode As Xml.XmlNode = topnode.SelectSingleNode("B2SProDesignerData")
                If designerDataNode IsNot Nothing AndAlso
                   designerDataNode.Attributes("Encoding") IsNot Nothing AndAlso
                   designerDataNode.Attributes("Encoding").InnerText.Equals("base64-utf8", StringComparison.OrdinalIgnoreCase) Then
                    Try
                        Dim designerXML As New Xml.XmlDocument()
                        designerXML.LoadXml(Encoding.UTF8.GetString(Convert.FromBase64String(designerDataNode.InnerText)))
                        Dim projectSerializer As New Save()
                        ' A B2S Pro file owns the artwork-pixel light format. Files
                        ' saved before the flag existed upgrade their regular lights;
                        ' legacy directB2S fallback imports remain unchanged.
                        If projectSerializer.LoadData(_backglassData,
                                                      designerXML,
                                                      defaultArtworkPixelLighting:=True) AndAlso
                           _backglassData IsNot Nothing Then
                            ' Older B2S Pro files stored the editable Z value but
                            ' not the collection tie-break used by the Layers panel.
                            ' Their positive, unique runtime Z ranks still preserve
                            ' that exact stack, so use them only when the embedded
                            ' project has no complete saved stack of its own.
                            If Not HasCompleteDesignerBulbStackOrder(designerXML) Then
                                RestoreBulbStackFromRuntimeData(_backglassData, topnode)
                            End If
                            _backglassData.BackupName = String.Empty
                            If Not preserveEmbeddedVSName Then _backglassData.VSName = IO.Path.GetFileNameWithoutExtension(filename)
                            Return True
                        End If
                    Catch ex As Exception
                        Debug.WriteLine("Embedded B2S Pro designer data could not be loaded; using legacy directB2S import: " & ex.Message)
                    End Try
                End If

                If preserveEmbeddedVSName Then Return False

                If version >= DirectB2SVersionMaybeWithDataLost Then
                    B2SMessageBox.Show(My.Resources.MSG_ImportWarning, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                End If

                _backglassData = New Backglass.Data()
                Dim myanimations As Animation.AnimationHeaderCollection = New Animation.AnimationHeaderCollection()
                _backglassData.Animations = myanimations
                'Dim mydmdanimations As Animation.AnimationHeaderCollection = New Animation.AnimationHeaderCollection()
                '_backglassData.DMDAnimations = mydmdanimations
                Dim myscores As ReelAndLED.ScoreCollection = New ReelAndLED.ScoreCollection()
                _backglassData.Scores = myscores
                Dim mydmdscores As ReelAndLED.ScoreCollection = New ReelAndLED.ScoreCollection()
                _backglassData.DMDScores = mydmdscores
                Dim mybulbs As Illumination.BulbCollection = New Illumination.BulbCollection()
                _backglassData.Bulbs = mybulbs
                Dim mydmdbulbs As Illumination.BulbCollection = New Illumination.BulbCollection()
                _backglassData.DMDBulbs = mydmdbulbs
                Dim myimages As Images.ImageCollection = New Images.ImageCollection()
                _backglassData.Images = myimages
                With _backglassData
                    .BackupName = String.Empty
                    .ProjectGUID = topnode.SelectSingleNode("ProjectGUID").Attributes("Value").InnerText
                    .ProjectGUID2 = topnode.SelectSingleNode("ProjectGUID2").Attributes("Value").InnerText
                    .AssemblyGUID = topnode.SelectSingleNode("AssemblyGUID").Attributes("Value").InnerText
                    Dim globalMaskNode As Xml.XmlNode = topnode.SelectSingleNode("GlobalIlluminationMask")
                    If globalMaskNode IsNot Nothing Then
                        If globalMaskNode.Attributes("Data") IsNot Nothing Then .GlobalIlluminationMaskData = globalMaskNode.Attributes("Data").InnerText
                        If globalMaskNode.Attributes("SourceData") IsNot Nothing Then .GlobalIlluminationMaskSourceData = globalMaskNode.Attributes("SourceData").InnerText
                        If globalMaskNode.Attributes("Enabled") IsNot Nothing Then .GlobalIlluminationMaskEnabled = (globalMaskNode.Attributes("Enabled").InnerText <> "0")
                        If globalMaskNode.Attributes("Inverted") IsNot Nothing Then .GlobalIlluminationMaskInverted = (globalMaskNode.Attributes("Inverted").InnerText = "1")
                        If globalMaskNode.Attributes("Threshold") IsNot Nothing Then
                            Dim thresholdValue As Integer
                            If Integer.TryParse(globalMaskNode.Attributes("Threshold").InnerText, thresholdValue) Then .GlobalIlluminationMaskThreshold = Math.Max(0, Math.Min(255, thresholdValue))
                        End If
                    End If
                    .Name = topnode.SelectSingleNode("Name").Attributes("Value").InnerText
                    .LoadedName = .Name
                    .VSName = IO.Path.GetFileNameWithoutExtension(filename) ' topnode.SelectSingleNode("VSName").Attributes("Value").InnerText
                    If topnode.SelectSingleNode("DualBackglass") IsNot Nothing Then
                        .DualBackglass = (topnode.SelectSingleNode("DualBackglass").Attributes("Value").InnerText = "1")
                    End If
                    .Author = topnode.SelectSingleNode("Author").Attributes("Value").InnerText
                    If topnode.SelectSingleNode("Artwork") IsNot Nothing Then
                        .Artwork = topnode.SelectSingleNode("Artwork").Attributes("Value").InnerText
                    End If
                    .GameName = topnode.SelectSingleNode("GameName").Attributes("Value").InnerText
                    .TableType = CInt(topnode.SelectSingleNode("TableType").Attributes("Value").InnerText)
                    .AddEMDefaults = (topnode.SelectSingleNode("AddEMDefaults").Attributes("Value").InnerText = "1")
                    .DMDType = CInt(topnode.SelectSingleNode("DMDType").Attributes("Value").InnerText)
                    .CommType = CInt(topnode.SelectSingleNode("CommType").Attributes("Value").InnerText)
                    .DestType = CInt(topnode.SelectSingleNode("DestType").Attributes("Value").InnerText)
                    .NumberOfPlayers = CInt(topnode.SelectSingleNode("NumberOfPlayers").Attributes("Value").InnerText)
                    .B2SDataCount = CInt(topnode.SelectSingleNode("B2SDataCount").Attributes("Value").InnerText)
                    .ReelType = topnode.SelectSingleNode("ReelType").Attributes("Value").InnerText
                    .UseDream7LEDs = (topnode.SelectSingleNode("UseDream7LEDs").Attributes("Value").InnerText = "1")
                    .D7Glow = CSng(topnode.SelectSingleNode("D7Glow").Attributes("Value").InnerText) / 100
                    .D7Thickness = CSng(topnode.SelectSingleNode("D7Thickness").Attributes("Value").InnerText) / 100
                    .D7Shear = CSng(topnode.SelectSingleNode("D7Shear").Attributes("Value").InnerText) / 100
                    Try
                        .ReelColor = String2Color(topnode.SelectSingleNode("ReelColor").Attributes("Value").InnerText.Replace(";", "."))
                    Catch
                        .ReelColor = Color.OrangeRed
                    End Try
                    .ReelRollingDirection = CInt(topnode.SelectSingleNode("ReelRollingDirection").Attributes("Value").InnerText)
                    .ReelRollingInterval = CInt(topnode.SelectSingleNode("ReelRollingInterval").Attributes("Value").InnerText)
                    .ReelIntermediateImageCount = CInt(topnode.SelectSingleNode("ReelIntermediateImageCount").Attributes("Value").InnerText)
                    .GrillHeight = CInt(topnode.SelectSingleNode("GrillHeight").Attributes("Value").InnerText)
                If topnode.Attributes("B2SProAddedGrillOriginalHeight") IsNot Nothing Then Integer.TryParse(topnode.Attributes("B2SProAddedGrillOriginalHeight").Value, .AddedGrillOriginalHeight)
                    If topnode.SelectSingleNode("GrillHeight").Attributes("Small") IsNot Nothing Then
                        .SmallGrillHeight = CInt(topnode.SelectSingleNode("GrillHeight").Attributes("Small").InnerText)
                    End If
                    .DMDDefaultLocation = New Point(CInt(topnode.SelectSingleNode("DMDDefaultLocation").Attributes("LocX").InnerText), CInt(topnode.SelectSingleNode("DMDDefaultLocation").Attributes("LocY").InnerText))
                    ' B2S Pro: keep the DMD positions saved by the VPX B2S plugin (<Displays>)
                    Dim importedDisplaysNode As Xml.XmlNode = topnode.SelectSingleNode("Displays")
                    If importedDisplaysNode IsNot Nothing Then .DisplaysXml = importedDisplaysNode.OuterXml

                    ' get all animations
                    If topnode.SelectSingleNode("Animations") IsNot Nothing AndAlso topnode.SelectNodes("Animations/Animation") IsNot Nothing Then
                        For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Animations/Animation")
                            If innerNode.Attributes("Name") IsNot Nothing Then
                                Dim importedAnimationName As String = innerNode.Attributes("Name").InnerText
                                If importedAnimationName.StartsWith("__B2SPro_Blink_", StringComparison.Ordinal) OrElse
                                   importedAnimationName.StartsWith("__B2SPro_AutomaticRotation_", StringComparison.Ordinal) Then Continue For
                            End If
                            Dim ani As Animation.AnimationHeader = New Animation.AnimationHeader()
                            ani.Name = innerNode.Attributes("Name").InnerText
                            If innerNode.Attributes("DualMode") IsNot Nothing Then
                                ani.DualMode = CInt(innerNode.Attributes("DualMode").InnerText)
                            End If
                            ani.Interval = CInt(innerNode.Attributes("Interval").InnerText)
                            ani.Loops = CInt(innerNode.Attributes("Loops").InnerText)
                            If innerNode.Attributes("B2SJoin") IsNot Nothing Then
                                ani.IDJoin = innerNode.Attributes("B2SJoin").InnerText
                            Else
                                ani.IDJoin = innerNode.Attributes("IDJoin").InnerText
                            End If
                            If ani.IDJoin = "0" Then ani.IDJoin = String.Empty
                            ani.StartAnimationAtBackglassStartup = (innerNode.Attributes("StartAnimationAtBackglassStartup").InnerText = "1")
                            If innerNode.Attributes("LightsStateAtAnimationStart") IsNot Nothing Then
                                ani.LightsStateAtAnimationStart = CInt(innerNode.Attributes("LightsStateAtAnimationStart").InnerText)
                            Else
                                ani.LightsStateAtAnimationStart = If((innerNode.Attributes("AllLightsOffAtAnimationStart").InnerText = "1"), Animation.AnimationHeader.eLightsStateAtAnimationStart.LightsOff, Animation.AnimationHeader.eLightsStateAtAnimationStart.NoChange)
                            End If
                            If innerNode.Attributes("LightsStateAtAnimationEnd") IsNot Nothing Then
                                ani.LightsStateAtAnimationEnd = CInt(innerNode.Attributes("LightsStateAtAnimationEnd").InnerText)
                            ElseIf innerNode.Attributes("ResetLightsAtAnimationEnd") IsNot Nothing Then
                                ani.LightsStateAtAnimationEnd = If((innerNode.Attributes("ResetLightsAtAnimationEnd").InnerText = "1"), Animation.AnimationHeader.eLightsStateAtAnimationEnd.LightsReseted, Animation.AnimationHeader.eLightsStateAtAnimationEnd.Undefined)
                            End If
                            If innerNode.Attributes("RunAnimationTilEnd") IsNot Nothing Then
                                ani.AnimationStopBehaviour = If((innerNode.Attributes("RunAnimationTilEnd").InnerText = "1"), Animation.AnimationHeader.eAnimationStopBehaviour.RunAnimationTillEnd, Animation.AnimationHeader.eAnimationStopBehaviour.StopImmediatelly)
                            ElseIf innerNode.Attributes("AnimationStopBehaviour") IsNot Nothing Then
                                ani.AnimationStopBehaviour = CInt(innerNode.Attributes("AnimationStopBehaviour").InnerText)
                            End If
                            ani.LockInvolvedLamps = (innerNode.Attributes("LockInvolvedLamps").InnerText = "1")
                            If innerNode.Attributes("HideScoreDisplays") IsNot Nothing Then
                                ani.HideScoreDisplays = (innerNode.Attributes("HideScoreDisplays").InnerText = "1")
                            End If
                            If innerNode.Attributes("BringToFront") IsNot Nothing Then
                                ani.BringToFront = (innerNode.Attributes("BringToFront").InnerText = "1")
                            End If
                            If innerNode.Attributes("RandomStart") IsNot Nothing Then
                                ani.RandomStart = (innerNode.Attributes("RandomStart").InnerText = "1")
                                ani.RandomQuality = CInt(innerNode.Attributes("RandomQuality").InnerText)
                            End If
                            For Each stepnode As Xml.XmlElement In innerNode.SelectNodes("AnimationStep")
                                Dim animationstep As Animation.AnimationStep = New Animation.AnimationStep()
                                animationstep.Step = CInt(stepnode.Attributes("Step").InnerText)
                                animationstep.On = stepnode.Attributes("On").InnerText
                                animationstep.WaitLoopsAfterOn = CInt(stepnode.Attributes("WaitLoopsAfterOn").InnerText)
                                animationstep.Off = stepnode.Attributes("Off").InnerText
                                animationstep.WaitLoopsAfterOff = CInt(stepnode.Attributes("WaitLoopsAfterOff").InnerText)
                                If stepnode.Attributes("PulseSwitch") IsNot Nothing Then
                                    animationstep.PulseSwitch = CInt(stepnode.Attributes("PulseSwitch").InnerText)
                                End If
                                ani.AnimationSteps.Add(animationstep)
                            Next
                            myanimations.Add(ani)
                        Next
                    End If

                    ' get all score info
                    If topnode.SelectSingleNode("Scores") IsNot Nothing AndAlso topnode.SelectNodes("Scores/Score") IsNot Nothing Then
                        For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Scores/Score")
                            Dim score As ReelAndLED.ScoreInfo = New ReelAndLED.ScoreInfo()
                            score.ID = CInt(innerNode.Attributes("ID").InnerText)
                            score.ReelType = innerNode.Attributes("ReelType").InnerText.Replace("Dream7", "Rendered")
                            If innerNode.Attributes("KeepDigitAspect") IsNot Nothing Then score.KeepDigitAspect = (innerNode.Attributes("KeepDigitAspect").InnerText = "1")
                            If innerNode.Attributes("ReelDigitWidth") IsNot Nothing Then score.ReelDigitWidth = Math.Max(0, CInt(innerNode.Attributes("ReelDigitWidth").InnerText))
                            If innerNode.Attributes("ReelDigitsOnly") IsNot Nothing Then score.DigitsOnly = (innerNode.Attributes("ReelDigitsOnly").InnerText = "1")
                            If innerNode.Attributes("ReelDigitsColor") IsNot Nothing Then score.DigitsColor = String2Color(innerNode.Attributes("ReelDigitsColor").InnerText)
                            ReelAndLED.ScoreInfo.ReadRomMechReel(innerNode, score)
                            score.ReelColor = _backglassData.ReelColor
                            score.Digits = CInt(innerNode.Attributes("Digits").InnerText)
                            score.Spacing = CInt(innerNode.Attributes("Spacing").InnerText)
                            If innerNode.Attributes("DisplayState") IsNot Nothing Then score.DisplayState = CInt(innerNode.Attributes("DisplayState").InnerText)
                            If innerNode.Attributes("DesignerZOrder") IsNot Nothing Then
                                score.ZOrder = CInt(innerNode.Attributes("DesignerZOrder").InnerText)
                            ElseIf innerNode.Attributes("ZOrder") IsNot Nothing Then
                                score.ZOrder = CInt(innerNode.Attributes("ZOrder").InnerText)
                            End If
                            If innerNode.Attributes("LayerOrder") IsNot Nothing Then score.LayerOrder = CInt(innerNode.Attributes("LayerOrder").InnerText)
                            If innerNode.Attributes("RotationAngle") IsNot Nothing Then score.RotationAngle = Single.Parse(innerNode.Attributes("RotationAngle").InnerText, Globalization.CultureInfo.InvariantCulture)
                        If innerNode.Attributes("PerspectiveDepth") IsNot Nothing Then score.PerspectiveDepth = Single.Parse(innerNode.Attributes("PerspectiveDepth").InnerText, Globalization.CultureInfo.InvariantCulture)
                        If innerNode.Attributes("PerspectiveLeftScale") IsNot Nothing Then score.PerspectiveLeftScale = Single.Parse(innerNode.Attributes("PerspectiveLeftScale").InnerText, Globalization.CultureInfo.InvariantCulture)
                        If innerNode.Attributes("PerspectiveRightScale") IsNot Nothing Then score.PerspectiveRightScale = Single.Parse(innerNode.Attributes("PerspectiveRightScale").InnerText, Globalization.CultureInfo.InvariantCulture)
                            ' DirectB2S export and the Server use ReelLitColor. Keep
                            ' ReelColor as a compatibility fallback for older variants.
                            If innerNode.Attributes("ReelLitColor") IsNot Nothing Then
                                score.ReelColor = String2Color(innerNode.Attributes("ReelLitColor").InnerText.Replace(";", "."))
                            ElseIf innerNode.Attributes("ReelColor") IsNot Nothing Then
                                score.ReelColor = String2Color(innerNode.Attributes("ReelColor").InnerText.Replace(";", "."))
                            End If
                            If innerNode.Attributes("B2SStartDigit") IsNot Nothing Then score.B2SStartDigit = CInt(innerNode.Attributes("B2SStartDigit").InnerText)
                            If innerNode.Attributes("B2SScoreType") IsNot Nothing Then score.B2SScoreType = CInt(innerNode.Attributes("B2SScoreType").InnerText)
                            If innerNode.Attributes("B2SPlayerNo") IsNot Nothing Then score.B2SPlayerNo = CInt(innerNode.Attributes("B2SPlayerNo").InnerText)
                            If innerNode.Attributes("ReelIlluLocation") IsNot Nothing Then score.ReelIlluLocation = CInt(innerNode.Attributes("ReelIlluLocation").InnerText)
                            If innerNode.Attributes("ReelIlluB2SID") IsNot Nothing Then score.ReelIlluB2SID = CInt(innerNode.Attributes("ReelIlluB2SID").InnerText)
                            If innerNode.Attributes("ReelIlluB2SIDType") IsNot Nothing Then score.ReelIlluB2SIDType = CInt(innerNode.Attributes("ReelIlluB2SIDType").InnerText)
                            If innerNode.Attributes("ReelIlluB2SValue") IsNot Nothing Then score.ReelIlluB2SValue = CInt(innerNode.Attributes("ReelIlluB2SValue").InnerText)
                            If innerNode.Attributes("ReelIlluIntensity") IsNot Nothing Then score.ReelIlluIntensity = CInt(innerNode.Attributes("ReelIlluIntensity").InnerText)
                            If innerNode.Attributes("Reel3DEnabled") IsNot Nothing Then score.Reel3DEnabled = (innerNode.Attributes("Reel3DEnabled").InnerText = "1")
                            If innerNode.Attributes("Reel3DBrightness") IsNot Nothing Then score.Reel3DBrightness = Math.Max(0, Math.Min(400, CInt(innerNode.Attributes("Reel3DBrightness").InnerText)))
                            If innerNode.Attributes("Reel3DTemperature") IsNot Nothing Then score.Reel3DTemperature = Math.Max(2000, Math.Min(6500, CInt(innerNode.Attributes("Reel3DTemperature").InnerText)))
                            If innerNode.Attributes("Reel3DDepth") IsNot Nothing Then score.Reel3DDepth = Math.Max(0, Math.Min(200, CInt(innerNode.Attributes("Reel3DDepth").InnerText)))
                            If innerNode.Attributes("Reel3DGlass") IsNot Nothing Then score.Reel3DGlass = Math.Max(0, Math.Min(200, CInt(innerNode.Attributes("Reel3DGlass").InnerText)))
                            If innerNode.Attributes("Reel3DStyle") IsNot Nothing Then score.Reel3DStyle = Math.Max(0, Math.Min(ReelBehindGlass.Style, CInt(innerNode.Attributes("Reel3DStyle").InnerText)))
                            score.BehindGlass = ReelBehindGlass.Settings.ReadFrom(innerNode, If(score.Reel3DStyle = ReelBehindGlass.Style, New ReelBehindGlass.Settings(), ReelBehindGlass.Settings.Neutral()))
                            If innerNode.Attributes("Reel3DCurve") IsNot Nothing Then score.Reel3DCurve = Math.Max(0, Math.Min(ReelRealistic.MaximumCurve, CInt(innerNode.Attributes("Reel3DCurve").InnerText)))
                            If innerNode.Attributes("Reel3DShadow") IsNot Nothing Then score.Reel3DShadow = Math.Max(0, Math.Min(200, CInt(innerNode.Attributes("Reel3DShadow").InnerText)))
                            If innerNode.Attributes("Reel3DGlassStyle") IsNot Nothing Then score.Reel3DGlassStyle = Math.Max(0, Math.Min(ReelGlass.MaximumStyle, CInt(innerNode.Attributes("Reel3DGlassStyle").InnerText)))
                            If innerNode.Attributes("Reel3DDividers") IsNot Nothing Then score.Reel3DDividers = (innerNode.Attributes("Reel3DDividers").InnerText = "1")
                            If innerNode.Attributes("Reel3DDividerWidth") IsNot Nothing Then score.Reel3DDividerWidth = Math.Max(ReelDivider.MinimumWidth, Math.Min(ReelDivider.MaximumWidth, CInt(innerNode.Attributes("Reel3DDividerWidth").InnerText)))
                            score.Location = New Point(CInt(innerNode.Attributes("LocX").InnerText), CInt(innerNode.Attributes("LocY").InnerText))
                            score.Size = New Size(CInt(innerNode.Attributes("Width").InnerText), CInt(innerNode.Attributes("Height").InnerText))
                            If score.Size.Width < 10 Then score.Size.Width = 10
                            If score.Size.Height < 10 Then score.Size.Height = 10
                            If innerNode.Attributes("Parent") IsNot Nothing AndAlso innerNode.Attributes("Parent").InnerText.Equals("DMD") Then
                                score.ParentForm = eParentForm.DMD
                                mydmdscores.Add(score.ID, score)
                            Else
                                score.ParentForm = eParentForm.Backglass
                                myscores.Add(score.ID, score)
                            End If
                        Next
                    End If

                    ' get all reel images
                    If topnode.SelectSingleNode("Reels") IsNot Nothing AndAlso topnode.SelectNodes("Reels/Images") IsNot Nothing AndAlso topnode.SelectNodes("Reels/Images/Image") IsNot Nothing Then
                        B2SBackglassDesigner.formToolReelsAndLEDs.ReloadReels() ' this needs to be up to date in order to be able to see if we should import the stored reel images or not
                        For Each score In myscores
                            Dim length As Integer = 2
                            If score.ReelType.Substring(score.ReelType.Length - 3, 1) = "_" Then length = 3
                            Dim reelName = score.ReelType.Substring(0, score.ReelType.Length - length)
                            Dim isImportedEMR_T As Boolean = reelName.StartsWith(ImportedStartString & "EMR_T")
                            Dim isImportedEMR_CT As Boolean = reelName.StartsWith(ImportedStartString & "EMR_CT")
                            Dim isImportedLED As Boolean = reelName.StartsWith(ImportedStartString & "LED")
                            Dim existing = False

                            If isImportedEMR_T Then
                                Dim importedSets = GeneralData.currentData.ImportedReelImageSets
                                For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Reels/Images/Image")
                                    Dim imageName = innerNode.Attributes("Name").InnerText
                                    If imageName.StartsWith(reelName) Then
                                        Dim image As Image = Base64ToImage(innerNode.Attributes("Image").InnerText)
                                        For Each importedSet In importedSets
                                            If CompareImages(image, importedSet.Value(0)) Then
                                                existing = True
                                                score.ReelType = score.ReelType.Replace(reelName, "ImportedEMR_T" & importedSet.Key)
                                                .ReelType = .ReelType.Replace(reelName, "ImportedEMR_T" & importedSet.Key)
                                            End If
                                        Next
                                        Exit For
                                    End If
                                Next

                                If Not existing Then
                                    Dim images As Image() = Nothing
                                    For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Reels/Images/Image")
                                        Dim imageName = innerNode.Attributes("Name").InnerText
                                        If imageName.StartsWith(reelname) Then
                                            Dim image = Base64ToImage(innerNode.Attributes("Image").InnerText)
                                            ReDim Preserve images(If(images Is Nothing, 0, images.Length))
                                            images(images.Length - 1) = image
                                        End If
                                    Next
                                    If images IsNot Nothing Then
                                        GeneralData.currentData.AddImageSet(images, eImageSetType.ReelImages)
                                        score.ReelType = score.ReelType.Replace(reelname, "ImportedEMR_T" & GeneralData.currentData.ImportedReelImageSets.Count)
                                        .ReelType = .ReelType.Replace(reelname, "ImportedEMR_T" & GeneralData.currentData.ImportedReelImageSets.Count)
                                    End If
                                End If
                            ElseIf isImportedEMR_CT Then
                                Dim importedSets = GeneralData.currentData.ImportedCreditReelImageSets
                                For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Reels/Images/Image")
                                    Dim imageName = innerNode.Attributes("Name").InnerText
                                    If imageName.StartsWith(reelName) Then
                                        Dim image As Image = Base64ToImage(innerNode.Attributes("Image").InnerText)
                                        For Each importedSet In importedSets
                                            If CompareImages(image, importedSet.Value(0)) Then
                                                existing = True
                                                score.ReelType = score.ReelType.Replace(reelName, "ImportedEMR_CT" & importedSet.Key)
                                                .ReelType = .ReelType.Replace(reelName, "ImportedEMR_CT" & importedSet.Key)
                                            End If
                                        Next
                                        Exit For
                                    End If
                                Next

                                If Not existing Then
                                    Dim images As Image() = Nothing
                                    For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Reels/Images/Image")
                                        Dim imageName = innerNode.Attributes("Name").InnerText
                                        If imageName.StartsWith(reelName) Then
                                            Dim image = Base64ToImage(innerNode.Attributes("Image").InnerText)
                                            ReDim Preserve images(If(images Is Nothing, 0, images.Length))
                                            images(images.Length - 1) = image
                                        End If
                                    Next
                                    If images IsNot Nothing Then
                                        GeneralData.currentData.AddImageSet(images, eImageSetType.CreditReelImages)
                                        score.ReelType = score.ReelType.Replace(reelName, "ImportedEMR_CT" & GeneralData.currentData.ImportedCreditReelImageSets.Count)
                                        .ReelType = .ReelType.Replace(reelName, "ImportedEMR_CT" & GeneralData.currentData.ImportedCreditReelImageSets.Count)
                                    End If
                                End If
                            ElseIf isImportedLED Then
                                Dim importedSets = GeneralData.currentData.ImportedLEDImageSets
                                For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Reels/Images/Image")
                                    Dim imageName = innerNode.Attributes("Name").InnerText
                                    If imageName.StartsWith(reelName) Then
                                        Dim image As Image = Base64ToImage(innerNode.Attributes("Image").InnerText)
                                        For Each importedSet In importedSets
                                            If CompareImages(image, importedSet.Value(0)) Then
                                                existing = True
                                                score.ReelType = score.ReelType.Replace(reelName, "ImportedLED_T" & importedSet.Key)
                                                .ReelType = .ReelType.Replace(reelName, "ImportedLED_T" & importedSet.Key)
                                            End If
                                        Next
                                        Exit For
                                    End If
                                Next

                                If Not existing Then
                                    Dim images As Image() = Nothing
                                    For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Reels/Images/Image")
                                        Dim imageName = innerNode.Attributes("Name").InnerText
                                        If imageName.StartsWith(reelName) Then
                                            Dim image = Base64ToImage(innerNode.Attributes("Image").InnerText)
                                            ReDim Preserve images(If(images Is Nothing, 0, images.Length))
                                            images(images.Length - 1) = image
                                        End If
                                    Next
                                    If images IsNot Nothing Then
                                        GeneralData.currentData.AddImageSet(images, eImageSetType.LEDImages)
                                        score.ReelType = score.ReelType.Replace(reelName, "ImportedLED_T" & GeneralData.currentData.ImportedLEDImageSets.Count)
                                        .ReelType = .ReelType.Replace(reelName, "ImportedLED_T" & GeneralData.currentData.ImportedLEDImageSets.Count)
                                    End If
                                End If
                            End If
                        Next
                    End If

                    ' get all illumination info
                    Dim illuminationNode As Xml.XmlElement = TryCast(topnode.SelectSingleNode("Illumination"), Xml.XmlElement)
                    .UnifiedLayerDeck = (illuminationNode IsNot Nothing AndAlso
                                         illuminationNode.Attributes("UnifiedLayerDeck") IsNot Nothing AndAlso
                                         illuminationNode.Attributes("UnifiedLayerDeck").InnerText = "1")
                    Dim hasCanvasLayerPosition As Boolean = (illuminationNode IsNot Nothing AndAlso
                                                              illuminationNode.Attributes("CanvasLayerPosition") IsNot Nothing)
                    If hasCanvasLayerPosition Then
                        .CanvasLayerPosition = Math.Max(0, CInt(illuminationNode.Attributes("CanvasLayerPosition").InnerText))
                    End If
                    If illuminationNode IsNot Nothing AndAlso illuminationNode.Attributes("DMDCanvasLayerPosition") IsNot Nothing Then
                        .DMDCanvasLayerPosition = Math.Max(0, CInt(illuminationNode.Attributes("DMDCanvasLayerPosition").InnerText))
                    End If
                    If illuminationNode IsNot Nothing AndAlso topnode.SelectNodes("Illumination/Bulb") IsNot Nothing Then
                        Dim usedfonts As String = String.Empty
                        For Each innerNode As Xml.XmlElement In topnode.SelectNodes("Illumination/Bulb")
                            If innerNode.Attributes("B2SProAutomaticRotationFrame") IsNot Nothing Then Continue For
                            Dim bulb As Illumination.BulbInfo = New Illumination.BulbInfo()
                            bulb.ID = CInt(innerNode.Attributes("ID").InnerText)
                            bulb.Name = innerNode.Attributes("Name").InnerText
                            If innerNode.Attributes("BlinkDesignerName") IsNot Nothing Then bulb.Name = innerNode.Attributes("BlinkDesignerName").InnerText
                            bulb.Text = innerNode.Attributes("Text").InnerText
                            bulb.TextAlignment = innerNode.Attributes("TextAlignment").InnerText
                            bulb.FontName = innerNode.Attributes("FontName").InnerText
                            If Not String.IsNullOrEmpty(bulb.FontName) Then If Not usedfonts.Contains(bulb.FontName & ",") Then usedfonts &= bulb.FontName & ","
                            bulb.FontSize = CSng(innerNode.Attributes("FontSize").InnerText)
                            If bulb.FontSize >= 100 Then bulb.FontSize = bulb.FontSize / 100
                            bulb.FontStyle = CInt(innerNode.Attributes("FontStyle").InnerText)
                            Illumination.TextShapeXml.Read(innerNode, bulb)
                            bulb.TextVertical = (innerNode.Attributes("TextVertical") IsNot Nothing AndAlso innerNode.Attributes("TextVertical").InnerText = "1")
                            bulb.Visible = (CInt(innerNode.Attributes("Visible").InnerText) = 1)
                            bulb.Location = New Point(CInt(innerNode.Attributes("LocX").InnerText), CInt(innerNode.Attributes("LocY").InnerText))
                            bulb.Size = New Size(CInt(innerNode.Attributes("Width").InnerText), CInt(innerNode.Attributes("Height").InnerText))
                            bulb.LightRotationAngle = ReadPivotSingle(innerNode, "LightRotationAngle", 0.0F, -360.0F, 360.0F)
                            If innerNode.Attributes("LightDesignLocX") IsNot Nothing AndAlso
                               innerNode.Attributes("LightDesignLocY") IsNot Nothing AndAlso
                               innerNode.Attributes("LightDesignWidth") IsNot Nothing AndAlso
                               innerNode.Attributes("LightDesignHeight") IsNot Nothing Then
                                Dim designX As Integer, designY As Integer, designWidth As Integer, designHeight As Integer
                                If Integer.TryParse(innerNode.Attributes("LightDesignLocX").InnerText, designX) AndAlso
                                   Integer.TryParse(innerNode.Attributes("LightDesignLocY").InnerText, designY) AndAlso
                                   Integer.TryParse(innerNode.Attributes("LightDesignWidth").InnerText, designWidth) AndAlso
                                   Integer.TryParse(innerNode.Attributes("LightDesignHeight").InnerText, designHeight) AndAlso
                                   designWidth > 0 AndAlso designHeight > 0 Then
                                    bulb.Location = New Point(designX, designY)
                                    bulb.Size = New Size(designWidth, designHeight)
                                End If
                            End If
                            If bulb.Size.Width < 10 Then bulb.Size.Width = 10
                            If bulb.Size.Height < 10 Then bulb.Size.Height = 10
                            bulb.InitialState = CInt(innerNode.Attributes("InitialState").InnerText)
                            If innerNode.Attributes("DualMode") IsNot Nothing Then
                                bulb.DualMode = CInt(innerNode.Attributes("DualMode").InnerText)
                            End If
                            bulb.Intensity = CInt(innerNode.Attributes("Intensity").InnerText)
                            If innerNode.Attributes("ArtworkPixelLighting") IsNot Nothing Then
                                bulb.ArtworkPixelLighting = (innerNode.Attributes("ArtworkPixelLighting").InnerText = "1")
                            End If
                            If innerNode.Attributes("SeparateLightLayer") IsNot Nothing Then
                                bulb.SeparateLightLayer = (innerNode.Attributes("SeparateLightLayer").InnerText = "1")
                            End If
                            bulb.LightPurpose = CType(ReadPivotInteger(innerNode, "LightPurpose", CInt(Illumination.eLightPurpose.Lamp), 0, 1), Illumination.eLightPurpose)
                            bulb.GlowSpread = ReadPivotInteger(innerNode, "GlowSpread", bulb.GlowSpread, 0, 1000)
                            If innerNode.Attributes("InFrontOfGlobalMask") IsNot Nothing Then bulb.InFrontOfGlobalMask = (innerNode.Attributes("InFrontOfGlobalMask").InnerText = "1")
                            If innerNode.Attributes("GlobalMaskLayerExplicit") IsNot Nothing Then bulb.GlobalMaskLayerExplicit = (innerNode.Attributes("GlobalMaskLayerExplicit").InnerText = "1")
                            bulb.GlowSoftness = ReadPivotInteger(innerNode, "GlowSoftness", bulb.GlowSoftness, 0, 300)
                            bulb.GlowFalloff = ReadPivotInteger(innerNode, "GlowFalloff", bulb.GlowFalloff, 0, 300)
                            bulb.LightDiffusion = ReadPivotInteger(innerNode, "LightDiffusion", bulb.LightDiffusion, 0, 300)
                            bulb.LightTemperature = ReadPivotInteger(innerNode, "LightTemperature", 4000, 2000, 6500)
                            bulb.IlluMode = CType(ReadPivotInteger(innerNode, "IlluMode", CInt(bulb.IlluMode), 0, 1), Illumination.eIlluMode)
                            Dim maximumGlowIntensity As Integer = If(bulb.UsesArtworkPixelRenderer OrElse Not String.IsNullOrEmpty(bulb.Text), 1600, 800)
                            bulb.GlowIntensity = ReadPivotInteger(innerNode, "GlowIntensity", bulb.GlowIntensity, 0, maximumGlowIntensity)
                            bulb.GlowBlendMode = ReadPivotInteger(innerNode, "GlowBlendMode", bulb.GlowBlendMode, 0, 2)
                            bulb.GlowPreviewQuality = ReadPivotInteger(innerNode, "GlowPreviewQuality", bulb.GlowPreviewQuality, 0, 1)
                            ' Files without these attributes (legacy directB2S and pre-current
                            ' exports) keep the BulbInfo field defaults, as 1.0.10 imported them.
                            bulb.FlasherStyle = ReadPivotInteger(innerNode, "FlasherStyle", bulb.FlasherStyle, 0, 2)
                            bulb.FlasherSaturation = ReadPivotInteger(innerNode, "FlasherSaturation", bulb.FlasherSaturation, 0, 200)
                            bulb.FlasherHighlightProtection = ReadPivotInteger(innerNode, "FlasherHighlightProtection", bulb.FlasherHighlightProtection, 0, 100)
                            bulb.FlasherDarkAreaLift = ReadPivotInteger(innerNode, "FlasherDarkAreaLift", bulb.FlasherDarkAreaLift, 0, 100)
                            bulb.FlasherHotspotX = ReadPivotInteger(innerNode, "FlasherHotspotX", 50, 0, 100)
                            bulb.FlasherHotspotY = ReadPivotInteger(innerNode, "FlasherHotspotY", 50, 0, 100)
                            bulb.FlasherPulseDuration = ReadPivotInteger(innerNode, "FlasherPulseDuration", 0, 0, 5000)
                            If innerNode.Attributes("SelectionMaskData") IsNot Nothing Then bulb.SelectionMaskData = innerNode.Attributes("SelectionMaskData").InnerText
                            bulb.SelectionTolerance = ReadPivotInteger(innerNode, "SelectionTolerance", 20, 0, 255)
                            bulb.SelectionFeather = ReadPivotInteger(innerNode, "SelectionFeather", 0, 0, 100)
                            bulb.MaskRadius = ReadPivotInteger(innerNode, "MaskRadius", 18, 0, 100)
                            bulb.MaskSmartRadius = (ReadPivotInteger(innerNode, "MaskSmartRadius", 0, 0, 1) = 1)
                            bulb.MaskSmooth = ReadPivotInteger(innerNode, "MaskSmooth", 50, 0, 100)
                            bulb.MaskFeather = ReadPivotInteger(innerNode, "MaskFeather", 52, 0, 250)
                            bulb.MaskContrast = ReadPivotInteger(innerNode, "MaskContrast", 0, 0, 100)
                            bulb.MaskShiftEdge = ReadPivotInteger(innerNode, "MaskShiftEdge", 10, -100, 100)
                            bulb.FlasherRadialSpikes = ReadPivotInteger(innerNode, "FlasherRadialSpikes", 0, 0, 100)
                            bulb.ArtworkBrightness = ReadPivotInteger(innerNode, "ArtworkBrightness", 0, -150, 150)
                            bulb.ArtworkContrast = ReadPivotInteger(innerNode, "ArtworkContrast", 0, -100, 300)
                            bulb.ArtworkAdjustmentPasses = ReadPivotInteger(innerNode, "ArtworkAdjustmentPasses", 1, 1, 12)
                            If innerNode.Attributes("DynamicFrontLighting") IsNot Nothing Then
                                bulb.DynamicFrontLighting = (innerNode.Attributes("DynamicFrontLighting").InnerText = "1")
                            End If
                            If innerNode.Attributes("DynamicFrontShowLight") IsNot Nothing Then
                                bulb.DynamicFrontShowLight = (innerNode.Attributes("DynamicFrontShowLight").InnerText = "1")
                            End If
                            If innerNode.Attributes("DynamicFrontTargetSnippetID") IsNot Nothing Then
                                bulb.DynamicFrontTargetSnippetID = Math.Max(0, CInt(innerNode.Attributes("DynamicFrontTargetSnippetID").InnerText))
                            End If
                            bulb.DynamicFrontTargetSnippetIDs.Clear()
                            bulb.DynamicFrontTargetSelectionDefined = (innerNode.Attributes("DynamicFrontTargetSnippetIDs") IsNot Nothing)
                            If bulb.DynamicFrontTargetSelectionDefined Then
                                For Each token As String In innerNode.Attributes("DynamicFrontTargetSnippetIDs").InnerText.Split("|"c)
                                    Dim targetID As Integer = 0
                                    If Integer.TryParse(token.Trim(), targetID) AndAlso targetID > 0 AndAlso
                                       Not bulb.DynamicFrontTargetSnippetIDs.Contains(targetID) Then
                                        bulb.DynamicFrontTargetSnippetIDs.Add(targetID)
                                    End If
                                Next
                            End If
                            If innerNode.Attributes("LightColor") IsNot Nothing Then bulb.LightColor = String2Color(innerNode.Attributes("LightColor").InnerText)
                            If innerNode.Attributes("DodgeColor") IsNot Nothing Then bulb.DodgeColor = String2Color(innerNode.Attributes("DodgeColor").InnerText)
                            If innerNode.Attributes("DesignerZOrder") IsNot Nothing Then
                                bulb.ZOrder = CInt(innerNode.Attributes("DesignerZOrder").InnerText)
                            ElseIf innerNode.Attributes("ZOrder") IsNot Nothing Then
                                bulb.ZOrder = CInt(innerNode.Attributes("ZOrder").InnerText)
                            End If
                            If innerNode.Attributes("LayerOrder") IsNot Nothing Then bulb.LayerOrder = CInt(innerNode.Attributes("LayerOrder").InnerText)
                            bulb.IsImageSnippit = (innerNode.Attributes("IsImageSnippit").InnerText = "1")
                            If innerNode.Attributes("BlinkEnabled") IsNot Nothing Then bulb.BlinkEnabled = (innerNode.Attributes("BlinkEnabled").InnerText = "1")
                            If innerNode.Attributes("BlinkInterval") IsNot Nothing Then bulb.BlinkInterval = Math.Max(1, Math.Min(60000, CInt(innerNode.Attributes("BlinkInterval").InnerText)))
                            If bulb.IsImageSnippit Then
                                Dim designerSourceImage As Xml.XmlAttribute = innerNode.Attributes("DesignerSourceImage")
                                bulb.Image = Base64ToImage(If(designerSourceImage IsNot Nothing AndAlso designerSourceImage.InnerText.Length > 0,
                                                             designerSourceImage.InnerText,
                                                             innerNode.Attributes("Image").InnerText))
                            End If
                            If innerNode.Attributes("DesignerSnippitBrightness") IsNot Nothing Then
                                bulb.SnippitInfo.Brightness = Math.Max(0, Math.Min(200, CInt(innerNode.Attributes("DesignerSnippitBrightness").InnerText)))
                            End If
                            If innerNode.Attributes("SnippitMaskEdgeSoftness") IsNot Nothing Then bulb.SnippitInfo.MaskEdgeSoftness = Math.Max(0, Math.Min(300, CInt(innerNode.Attributes("SnippitMaskEdgeSoftness").InnerText)))
                            If innerNode.Attributes("SnippitMaskOutwardDiffusion") IsNot Nothing Then bulb.SnippitInfo.MaskOutwardDiffusion = Math.Max(0, Math.Min(300, CInt(innerNode.Attributes("SnippitMaskOutwardDiffusion").InnerText)))
                            If innerNode.Attributes("SnippitMaskShiftEdge") IsNot Nothing Then bulb.SnippitInfo.MaskShiftEdge = Math.Max(-100, Math.Min(100, CInt(innerNode.Attributes("SnippitMaskShiftEdge").InnerText)))
                            bulb.SnippitInfo.InfinityLightsGroup = If(innerNode.Attributes("InfinityLightsGroup") Is Nothing, String.Empty, innerNode.Attributes("InfinityLightsGroup").InnerText)
                            bulb.SnippitInfo.InfinityLightsSettings = If(innerNode.Attributes("InfinityLightsSettings") Is Nothing, String.Empty, innerNode.Attributes("InfinityLightsSettings").InnerText)
                            bulb.SnippitInfo.PivotAnimationEnabled = (innerNode.Attributes("PivotAnimation") IsNot Nothing AndAlso innerNode.Attributes("PivotAnimation").InnerText = "1")
                            bulb.SnippitInfo.PivotX = ReadPivotSingle(innerNode, "PivotX", 0.5F, -100000.0F, 100000.0F)
                            bulb.SnippitInfo.PivotY = ReadPivotSingle(innerNode, "PivotY", 0.5F, -100000.0F, 100000.0F)
                            bulb.SnippitInfo.PivotTipX = ReadPivotSingle(innerNode, "PivotTipX", 0.9F, 0.0F, 1.0F)
                            bulb.SnippitInfo.PivotTipY = ReadPivotSingle(innerNode, "PivotTipY", 0.5F, 0.0F, 1.0F)
                            bulb.SnippitInfo.PivotDownAngle = ReadPivotSingle(innerNode, "PivotDownAngle", 0.0F, -360.0F, 360.0F)
                            bulb.SnippitInfo.PivotUpAngle = ReadPivotSingle(innerNode, "PivotUpAngle", -30.0F, -360.0F, 360.0F)
                            If innerNode.Attributes("PivotDuration") IsNot Nothing Then bulb.SnippitInfo.PivotDuration = Math.Max(10, Math.Min(5000, CInt(innerNode.Attributes("PivotDuration").InnerText)))
                            bulb.SnippitInfo.PivotRandomStrength = ReadPivotSingle(innerNode, "PivotRandomStrength", 0.0F, 0.0F, 100.0F)
                            bulb.SnippitInfo.PivotAutomaticOscillation = ReadPivotInteger(innerNode, "PivotAutomaticOscillation", 0, 0, 1) = 1
                            bulb.SnippitInfo.PivotPhysicsEnabled = ReadPivotInteger(innerNode, "PivotPhysicsEnabled", 0, 0, 1) = 1
                            bulb.SnippitInfo.PivotPhysicsWeight = ReadPivotSingle(innerNode, "PivotPhysicsWeight", 1.0F, 0.1F, 100.0F)
                            bulb.SnippitInfo.PivotPhysicsFriction = ReadPivotSingle(innerNode, "PivotPhysicsFriction", 1.25F, 0.0F, 20.0F)
                            bulb.SnippitInfo.PivotPhysicsGrip = ReadPivotSingle(innerNode, "PivotPhysicsGrip", 0.5F, 0.0F, 1.0F)
                            bulb.SnippitInfo.PivotPhysicsResponseMode = ReadPivotInteger(innerNode, "PivotPhysicsResponseMode", 0, 0, 2)
                            bulb.SnippitInfo.PivotPhysicsKnockdownAngle = ReadPivotSingle(innerNode, "PivotPhysicsKnockdownAngle", 90.0F, -360.0F, 360.0F)
                            bulb.SnippitInfo.PivotPhysicsKnockdownDuration = ReadPivotInteger(innerNode, "PivotPhysicsKnockdownDuration", 180, 10, 5000)
                            bulb.SnippitInfo.PivotPhysicsResetDelay = ReadPivotInteger(innerNode, "PivotPhysicsResetDelay", 1000, 0, 30000)
                            bulb.SnippitInfo.PivotPhysicsBounce = ReadPivotSingle(innerNode, "PivotPhysicsBounce", 0.0F, 0.0F, 90.0F)
                            bulb.SnippitInfo.PivotPhysicsBounceForward = ReadPivotSingle(innerNode, "PivotPhysicsBounceForward", 0.0F, 0.0F, 90.0F)
                            bulb.SnippitInfo.PivotPhysicsBounceTime = ReadPivotInteger(innerNode, "PivotPhysicsBounceTime", 80, 20, 2000)
                            bulb.SnippitInfo.PivotWeightEnabled = ReadPivotInteger(innerNode, "PivotWeight", 0, 0, 1) = 1
                            bulb.SnippitInfo.PivotWeightX = ReadPivotSingle(innerNode, "PivotWeightX", 0.5F, -100000.0F, 100000.0F)
                            bulb.SnippitInfo.PivotWeightY = ReadPivotSingle(innerNode, "PivotWeightY", 1.0F, -100000.0F, 100000.0F)
                            bulb.SnippitInfo.PivotWeightStrength = ReadPivotSingle(innerNode, "PivotWeightStrength", 50.0F, 1.0F, 100.0F)
                            If innerNode.Attributes("PivotTriggerType") IsNot Nothing Then bulb.SnippitInfo.PivotTriggerType = Math.Max(0, Math.Min(5, CInt(innerNode.Attributes("PivotTriggerType").InnerText)))
                            If innerNode.Attributes("PivotTriggerID") IsNot Nothing Then bulb.SnippitInfo.PivotTriggerID = Math.Max(0, Math.Min(255, CInt(innerNode.Attributes("PivotTriggerID").InnerText)))
                            If innerNode.Attributes("PivotDownTrigger") IsNot Nothing Then bulb.SnippitInfo.PivotDownTrigger = innerNode.Attributes("PivotDownTrigger").InnerText.Trim()
                            If innerNode.Attributes("PivotUpTrigger") IsNot Nothing Then bulb.SnippitInfo.PivotUpTrigger = innerNode.Attributes("PivotUpTrigger").InnerText.Trim()
                            bulb.SnippitInfo.PivotTriggerReverse = ReadPivotInteger(innerNode, "PivotTriggerReverse", 0, 0, 1) = 1
                            bulb.SnippitInfo.PivotStartUp = ReadPivotInteger(innerNode, "PivotStartUp", 0, 0, 1) = 1
                            If innerNode.Attributes("PivotAttachTo") IsNot Nothing Then bulb.SnippitInfo.PivotAttachTo = innerNode.Attributes("PivotAttachTo").InnerText.Trim()
                            bulb.SnippitInfo.PivotPunch = ReadPivotInteger(innerNode, "PivotPunch", 0, 0, 1) = 1
                            bulb.SnippitInfo.PivotPunchX = ReadPivotSingle(innerNode, "PivotPunchX", 0.9F, -50.0F, 50.0F)
                            bulb.SnippitInfo.PivotPunchY = ReadPivotSingle(innerNode, "PivotPunchY", 0.5F, -50.0F, 50.0F)
                            bulb.SnippitInfo.PivotPositionCount = ReadPivotInteger(innerNode, "PivotPositions", 0, 0, 360)
                            If bulb.SnippitInfo.PivotPositionCount < 2 Then bulb.SnippitInfo.PivotPositionCount = 0
                            bulb.SnippitInfo.PivotPositionStart = ReadPivotInteger(innerNode, "PivotPositionStart", 1, 1, 360)
                            bulb.SnippitInfo.PivotPositionDirection = If(ReadPivotInteger(innerNode, "PivotPositionDirection", 1, -1, 1) < 0, -1, 1)
                            bulb.SnippitInfo.PivotPositionArc = bulb.SnippitInfo.PivotPositionCount >= 2 AndAlso ReadPivotInteger(innerNode, "PivotPositionArc", 0, 0, 1) = 1
                            If innerNode.Attributes("PivotStrikeTarget") IsNot Nothing Then bulb.SnippitInfo.PivotStrikeTarget = innerNode.Attributes("PivotStrikeTarget").InnerText.Trim()
                            bulb.SnippitInfo.PivotStrikeStrength = ReadPivotSingle(innerNode, "PivotStrikeStrength", 100.0F, 1.0F, 300.0F)
                            bulb.SnippitInfo.PivotStrikeContact = Not (innerNode.Attributes("PivotStrikeContact") IsNot Nothing AndAlso innerNode.Attributes("PivotStrikeContact").InnerText.Trim() = "0")
                            bulb.SnippitInfo.PivotStrikeDirection = If(ReadPivotInteger(innerNode, "PivotStrikeDirection", 1, -1, 1) < 0, -1, 1)
                            bulb.SnippitInfo.PhysicsBall = (innerNode.Attributes("PhysicsBall") IsNot Nothing AndAlso innerNode.Attributes("PhysicsBall").InnerText = "1")
                            If innerNode.Attributes("PhysicsFlipperName") IsNot Nothing Then bulb.SnippitInfo.PhysicsFlipperName = innerNode.Attributes("PhysicsFlipperName").InnerText.Trim()
                            bulb.SnippitInfo.PhysicsPivotTargetNames.Clear()
                            If innerNode.Attributes("PhysicsPivotTargetNames") IsNot Nothing Then
                                bulb.SnippitInfo.PhysicsPivotTargetNames.AddRange(innerNode.Attributes("PhysicsPivotTargetNames").InnerText.Split("|"c).Select(Function(name) name.Trim()).Where(Function(name) name.Length > 0))
                            ElseIf bulb.SnippitInfo.PhysicsFlipperName.Length > 0 Then
                                bulb.SnippitInfo.PhysicsPivotTargetNames.Add(bulb.SnippitInfo.PhysicsFlipperName)
                            End If
                            If innerNode.Attributes("PhysicsBounds") IsNot Nothing Then bulb.SnippitInfo.PhysicsBounds = innerNode.Attributes("PhysicsBounds").InnerText.Trim()
                            bulb.SnippitInfo.PhysicsGravity = ReadPivotSingle(innerNode, "PhysicsGravity", 800.0F, 0.0F, 10000.0F)
                            bulb.SnippitInfo.PhysicsFlipperStrength = ReadPivotSingle(innerNode, "PhysicsFlipperStrength", 1.0F, 0.0F, 5.0F)
                            bulb.SnippitInfo.PhysicsBoundaryBounce = ReadPivotSingle(innerNode, "PhysicsBoundaryBounce", 0.12F, 0.0F, 1.0F)
                            If innerNode.Attributes("PhysicsFloorPoints") IsNot Nothing Then
                                bulb.SnippitInfo.PhysicsFloorPoints.AddRange(ParseMotionPathPoints(innerNode.Attributes("PhysicsFloorPoints").InnerText))
                            End If
                            If innerNode.Attributes("PhysicsBoundaries") IsNot Nothing Then
                                bulb.SnippitInfo.PhysicsBoundaryPaths.AddRange(ParsePhysicsBoundaries(innerNode.Attributes("PhysicsBoundaries").InnerText))
                            ElseIf bulb.SnippitInfo.PhysicsFloorPoints.Count >= 2 Then
                                bulb.SnippitInfo.PhysicsBoundaryPaths.Add(New List(Of PointF)(bulb.SnippitInfo.PhysicsFloorPoints))
                            End If
                            If innerNode.Attributes("PhysicsBoundaryNames") IsNot Nothing Then bulb.SnippitInfo.PhysicsBoundaryNames.AddRange(innerNode.Attributes("PhysicsBoundaryNames").InnerText.Split("|"c))
                            If innerNode.Attributes("PhysicsBoundaryLocks") IsNot Nothing Then
                                For Each token As String In innerNode.Attributes("PhysicsBoundaryLocks").InnerText.Split("|"c)
                                    bulb.SnippitInfo.PhysicsBoundaryLocks.Add(token.Trim() = "1" OrElse token.Trim().Equals("true", StringComparison.OrdinalIgnoreCase))
                                Next
                            End If
                            If innerNode.Attributes("PhysicsBoundarySegmentBounces") IsNot Nothing Then
                                bulb.SnippitInfo.PhysicsBoundarySegmentBounces.AddRange(ParsePhysicsBoundarySegmentBounces(innerNode.Attributes("PhysicsBoundarySegmentBounces").InnerText))
                            End If
                            If innerNode.Attributes("PhysicsObstacles") IsNot Nothing Then bulb.SnippitInfo.PhysicsObstacles.AddRange(ParsePhysicsObstacles(innerNode.Attributes("PhysicsObstacles").InnerText))
                            If innerNode.Attributes("PhysicsObstacleBounces") IsNot Nothing Then bulb.SnippitInfo.PhysicsObstacleBounces.AddRange(ParsePhysicsObstacleBounces(innerNode.Attributes("PhysicsObstacleBounces").InnerText))
                            If innerNode.Attributes("PhysicsSwitchZones") IsNot Nothing Then ParsePhysicsSwitchZones(innerNode.Attributes("PhysicsSwitchZones").InnerText, bulb.SnippitInfo.PhysicsSwitchZones, bulb.SnippitInfo.PhysicsSwitchIDs)
                            If innerNode.Attributes("PhysicsSwitchAngles") IsNot Nothing Then ParsePhysicsSwitchAngles(innerNode.Attributes("PhysicsSwitchAngles").InnerText, bulb.SnippitInfo.PhysicsSwitchAngles)
                            If innerNode.Attributes("PhysicsSwitchSoundNames") IsNot Nothing Then bulb.SnippitInfo.PhysicsSwitchSoundNames.AddRange(ParsePhysicsSwitchStrings(innerNode.Attributes("PhysicsSwitchSoundNames").InnerText))
                            If innerNode.Attributes("PhysicsSwitchSoundVolumes") IsNot Nothing Then bulb.SnippitInfo.PhysicsSwitchSoundVolumes.AddRange(ParsePhysicsSwitchVolumes(innerNode.Attributes("PhysicsSwitchSoundVolumes").InnerText))
                            While bulb.SnippitInfo.PhysicsSwitchAngles.Count < bulb.SnippitInfo.PhysicsSwitchZones.Count
                                bulb.SnippitInfo.PhysicsSwitchAngles.Add(0.0F)
                            End While
                            While bulb.SnippitInfo.PhysicsSwitchAngles.Count > bulb.SnippitInfo.PhysicsSwitchZones.Count
                                bulb.SnippitInfo.PhysicsSwitchAngles.RemoveAt(bulb.SnippitInfo.PhysicsSwitchAngles.Count - 1)
                            End While
                            While bulb.SnippitInfo.PhysicsSwitchSoundNames.Count < bulb.SnippitInfo.PhysicsSwitchZones.Count : bulb.SnippitInfo.PhysicsSwitchSoundNames.Add(String.Empty) : End While
                            While bulb.SnippitInfo.PhysicsSwitchSoundNames.Count > bulb.SnippitInfo.PhysicsSwitchZones.Count : bulb.SnippitInfo.PhysicsSwitchSoundNames.RemoveAt(bulb.SnippitInfo.PhysicsSwitchSoundNames.Count - 1) : End While
                            While bulb.SnippitInfo.PhysicsSwitchSoundVolumes.Count < bulb.SnippitInfo.PhysicsSwitchZones.Count : bulb.SnippitInfo.PhysicsSwitchSoundVolumes.Add(100) : End While
                            While bulb.SnippitInfo.PhysicsSwitchSoundVolumes.Count > bulb.SnippitInfo.PhysicsSwitchZones.Count : bulb.SnippitInfo.PhysicsSwitchSoundVolumes.RemoveAt(bulb.SnippitInfo.PhysicsSwitchSoundVolumes.Count - 1) : End While
                            If innerNode.Attributes("PhysicsSwitchLights") IsNot Nothing Then bulb.SnippitInfo.PhysicsSwitchLightIDs.AddRange(ParsePhysicsSwitchStrings(innerNode.Attributes("PhysicsSwitchLights").InnerText))
                            If innerNode.Attributes("PhysicsSwitchLightTimes") IsNot Nothing Then bulb.SnippitInfo.PhysicsSwitchLightTimes.AddRange(ParsePhysicsSwitchLightTimes(innerNode.Attributes("PhysicsSwitchLightTimes").InnerText))
                            While bulb.SnippitInfo.PhysicsSwitchLightIDs.Count < bulb.SnippitInfo.PhysicsSwitchZones.Count : bulb.SnippitInfo.PhysicsSwitchLightIDs.Add(String.Empty) : End While
                            While bulb.SnippitInfo.PhysicsSwitchLightTimes.Count < bulb.SnippitInfo.PhysicsSwitchZones.Count : bulb.SnippitInfo.PhysicsSwitchLightTimes.Add(1000) : End While
                            While bulb.SnippitInfo.PhysicsSwitchLightIDs.Count > bulb.SnippitInfo.PhysicsSwitchZones.Count : bulb.SnippitInfo.PhysicsSwitchLightIDs.RemoveAt(bulb.SnippitInfo.PhysicsSwitchLightIDs.Count - 1) : End While
                            While bulb.SnippitInfo.PhysicsSwitchLightTimes.Count > bulb.SnippitInfo.PhysicsSwitchZones.Count : bulb.SnippitInfo.PhysicsSwitchLightTimes.RemoveAt(bulb.SnippitInfo.PhysicsSwitchLightTimes.Count - 1) : End While
                            For soundIndex As Integer = 0 To bulb.SnippitInfo.PhysicsSwitchZones.Count - 1
                                Dim importedSoundData As String = String.Empty
                                If importedPhysicsSounds.TryGetValue(bulb.SnippitInfo.PhysicsSwitchSoundNames(soundIndex), importedSoundData) Then
                                    bulb.SnippitInfo.PhysicsSwitchSoundData.Add(importedSoundData)
                                Else
                                    bulb.SnippitInfo.PhysicsSwitchSoundData.Add(String.Empty)
                                End If
                            Next
                            bulb.SnippitInfo.PhysicsLauncherEnabled = ReadPivotInteger(innerNode, "PhysicsLauncherEnabled", 0, 0, 1) = 1
                            bulb.SnippitInfo.PhysicsLauncherFollowPivot = ReadPivotInteger(innerNode, "PhysicsLauncherFollowPivot", 0, 0, 1) = 1
                            bulb.SnippitInfo.PhysicsLauncherTriggerType = ReadPivotInteger(innerNode, "PhysicsLauncherTriggerType", 1, 1, 5)
                            bulb.SnippitInfo.PhysicsLauncherTriggerID = ReadPivotInteger(innerNode, "PhysicsLauncherTriggerID", 0, 0, 255)
                            bulb.SnippitInfo.PhysicsLauncherX = ReadPivotSingle(innerNode, "PhysicsLauncherX", CSng(bulb.Location.X + bulb.Size.Width / 2.0F), -100000.0F, 100000.0F)
                            bulb.SnippitInfo.PhysicsLauncherY = ReadPivotSingle(innerNode, "PhysicsLauncherY", CSng(bulb.Location.Y + bulb.Size.Height / 2.0F), -100000.0F, 100000.0F)
                            bulb.SnippitInfo.PhysicsLauncherAngle = ReadPivotSingle(innerNode, "PhysicsLauncherAngle", -90.0F, -360.0F, 360.0F)
                            bulb.SnippitInfo.PhysicsLauncherStrength = ReadPivotSingle(innerNode, "PhysicsLauncherStrength", 900.0F, 0.0F, 10000.0F)
                            bulb.SnippitInfo.PhysicsLauncherRandomAngle = ReadPivotSingle(innerNode, "PhysicsLauncherRandomAngle", 0.0F, 0.0F, 180.0F)
                            bulb.SnippitInfo.PhysicsLauncherRandomStrength = ReadPivotSingle(innerNode, "PhysicsLauncherRandomStrength", 0.0F, 0.0F, 100.0F)
                            bulb.SnippitInfo.PhysicsLauncherCaptureRadius = ReadPivotSingle(innerNode, "PhysicsLauncherCaptureRadius", 45.0F, 5.0F, 500.0F)
                            bulb.SnippitInfo.PhysicsLauncher2Enabled = ReadPivotInteger(innerNode, "PhysicsLauncher2Enabled", 0, 0, 1) = 1
                            bulb.SnippitInfo.PhysicsLauncher2TriggerType = ReadPivotInteger(innerNode, "PhysicsLauncher2TriggerType", 3, 1, 5)
                            bulb.SnippitInfo.PhysicsLauncher2TriggerID = ReadPivotInteger(innerNode, "PhysicsLauncher2TriggerID", 0, 0, 255)
                            bulb.SnippitInfo.PhysicsLauncher2X = ReadPivotSingle(innerNode, "PhysicsLauncher2X", bulb.SnippitInfo.PhysicsLauncherX, -100000.0F, 100000.0F)
                            bulb.SnippitInfo.PhysicsLauncher2Y = ReadPivotSingle(innerNode, "PhysicsLauncher2Y", bulb.SnippitInfo.PhysicsLauncherY, -100000.0F, 100000.0F)
                            bulb.SnippitInfo.PhysicsLauncher2Angle = ReadPivotSingle(innerNode, "PhysicsLauncher2Angle", -90.0F, -360.0F, 360.0F)
                            bulb.SnippitInfo.PhysicsLauncher2Strength = ReadPivotSingle(innerNode, "PhysicsLauncher2Strength", 900.0F, 0.0F, 10000.0F)
                            bulb.SnippitInfo.PhysicsLauncher2RandomAngle = ReadPivotSingle(innerNode, "PhysicsLauncher2RandomAngle", 0.0F, 0.0F, 180.0F)
                            bulb.SnippitInfo.PhysicsLauncher2RandomStrength = ReadPivotSingle(innerNode, "PhysicsLauncher2RandomStrength", 0.0F, 0.0F, 100.0F)
                            bulb.SnippitInfo.PhysicsLauncher2CaptureRadius = ReadPivotSingle(innerNode, "PhysicsLauncher2CaptureRadius", 45.0F, 5.0F, 500.0F)
                            If innerNode.Attributes("MotionPathDuration") IsNot Nothing Then
                                Dim duration As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathDuration").InnerText, duration) Then
                                    bulb.SnippitInfo.MotionPathDuration = Math.Max(250, Math.Min(30000, duration))
                                End If
                            End If
                            If innerNode.Attributes("MotionPathLoop") IsNot Nothing Then
                                bulb.SnippitInfo.MotionPathLoop = (innerNode.Attributes("MotionPathLoop").InnerText = "1")
                            End If
                            bulb.SnippitInfo.MotionPathSwitchID = ReadPivotInteger(innerNode, "MotionPathSwitchID", 0, 0, 255)
                            bulb.SnippitInfo.MotionPathStopSwitchID = ReadPivotInteger(innerNode, "MotionPathStopSwitchID", 0, 0, 255)
                            bulb.SnippitInfo.MotionPathStopLampID = ReadPivotInteger(innerNode, "MotionPathStopLampID", 0, 0, 255)
                            bulb.SnippitInfo.MotionPathStopSolenoidID = ReadPivotInteger(innerNode, "MotionPathStopSolenoidID", 0, 0, 255)
                            bulb.SnippitInfo.MotionPathResumeSwitchID = ReadPivotInteger(innerNode, "MotionPathResumeSwitchID", 0, 0, 255)
                            bulb.SnippitInfo.MotionPathResumeLampID = ReadPivotInteger(innerNode, "MotionPathResumeLampID", 0, 0, 255)
                            bulb.SnippitInfo.MotionPathResumeSolenoidID = ReadPivotInteger(innerNode, "MotionPathResumeSolenoidID", 0, 0, 255)
                            bulb.SnippitInfo.MotionPathRemoveSwitchID = ReadPivotInteger(innerNode, "MotionPathRemoveSwitchID", 0, 0, 255)
                            If innerNode.Attributes("MotionPathSolenoidID") IsNot Nothing Then
                                Dim motionSolenoidID As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathSolenoidID").InnerText, motionSolenoidID) Then
                                    bulb.SnippitInfo.MotionPathSolenoidID = Math.Max(0, Math.Min(255, motionSolenoidID))
                                End If
                            End If
                            If innerNode.Attributes("MotionPathLampID") IsNot Nothing Then
                                Dim motionLampID As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathLampID").InnerText, motionLampID) Then
                                    bulb.SnippitInfo.MotionPathLampID = Math.Max(0, Math.Min(255, motionLampID))
                                End If
                            End If
                            If innerNode.Attributes("MotionPathB2SID") IsNot Nothing Then
                                Dim motionB2SID As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathB2SID").InnerText, motionB2SID) Then
                                    bulb.SnippitInfo.MotionPathB2SID = Math.Max(0, Math.Min(250, motionB2SID))
                                End If
                            End If
                            If innerNode.Attributes("MotionPathStopB2SID") IsNot Nothing Then
                                Dim motionStopB2SID As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathStopB2SID").InnerText, motionStopB2SID) Then
                                    bulb.SnippitInfo.MotionPathStopB2SID = Math.Max(0, Math.Min(250, motionStopB2SID))
                                End If
                            End If
                            If innerNode.Attributes("MotionPathResumeB2SID") IsNot Nothing Then
                                Dim motionResumeB2SID As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathResumeB2SID").InnerText, motionResumeB2SID) Then
                                    bulb.SnippitInfo.MotionPathResumeB2SID = Math.Max(0, Math.Min(250, motionResumeB2SID))
                                End If
                            End If
                            If innerNode.Attributes("MotionPathQueueTriggers") IsNot Nothing Then
                                bulb.SnippitInfo.MotionPathQueueTriggers = (innerNode.Attributes("MotionPathQueueTriggers").InnerText = "1")
                            End If
                            If innerNode.Attributes("MotionPathRollEnabled") IsNot Nothing Then
                                bulb.SnippitInfo.MotionPathRollEnabled = (innerNode.Attributes("MotionPathRollEnabled").InnerText = "1")
                            End If
                            If innerNode.Attributes("MotionPathSequenceGroup") IsNot Nothing Then
                                bulb.SnippitInfo.MotionPathSequenceGroup = innerNode.Attributes("MotionPathSequenceGroup").InnerText.Trim()
                            End If
                            If innerNode.Attributes("MotionPathSequenceOrder") IsNot Nothing Then
                                Dim motionSequenceOrder As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathSequenceOrder").InnerText, motionSequenceOrder) Then
                                    bulb.SnippitInfo.MotionPathSequenceOrder = Math.Max(0, Math.Min(999, motionSequenceOrder))
                                End If
                            End If
                            bulb.SnippitInfo.MotionPathDrainAll = (ReadPivotInteger(innerNode, "MotionPathDrainAll", 0, 0, 1) = 1)
                            bulb.SnippitInfo.MotionPathGravityDrop = (ReadPivotInteger(innerNode, "MotionPathGravityDrop", 0, 0, 1) = 1)
                            bulb.SnippitInfo.MotionPathRespawnEnabled = (ReadPivotInteger(innerNode, "MotionPathRespawnEnabled", 0, 0, 1) = 1)
                            bulb.SnippitInfo.MotionPathRespawnPoint = New PointF(
                                ReadPivotSingle(innerNode, "MotionPathRespawnX", 0.0F, -100000.0F, 100000.0F),
                                ReadPivotSingle(innerNode, "MotionPathRespawnY", 0.0F, -100000.0F, 100000.0F))
                            bulb.SnippitInfo.MotionPathRespawnDuration = ReadPivotInteger(innerNode, "MotionPathRespawnDuration", 350, 50, 5000)
                            If innerNode.Attributes("MotionPathExitDuration") IsNot Nothing Then
                                Dim motionExitDuration As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathExitDuration").InnerText, motionExitDuration) Then bulb.SnippitInfo.MotionPathExitDuration = Math.Max(250, Math.Min(30000, motionExitDuration))
                            End If
                            If innerNode.Attributes("MotionPathRemoveSolenoidID") IsNot Nothing Then
                                Dim motionRemoveSolenoidID As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathRemoveSolenoidID").InnerText, motionRemoveSolenoidID) Then bulb.SnippitInfo.MotionPathRemoveSolenoidID = Math.Max(0, Math.Min(255, motionRemoveSolenoidID))
                            End If
                            If innerNode.Attributes("MotionPathRemoveLampID") IsNot Nothing Then
                                Dim motionRemoveLampID As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathRemoveLampID").InnerText, motionRemoveLampID) Then bulb.SnippitInfo.MotionPathRemoveLampID = Math.Max(0, Math.Min(255, motionRemoveLampID))
                            End If
                            If innerNode.Attributes("MotionPathRemoveB2SID") IsNot Nothing Then
                                Dim motionRemoveB2SID As Integer
                                If Integer.TryParse(innerNode.Attributes("MotionPathRemoveB2SID").InnerText, motionRemoveB2SID) Then bulb.SnippitInfo.MotionPathRemoveB2SID = Math.Max(0, Math.Min(250, motionRemoveB2SID))
                            End If
                            If innerNode.Attributes("MotionPathExitPoints") IsNot Nothing Then
                                bulb.SnippitInfo.MotionPathExitPoints.AddRange(ParseMotionPathPoints(innerNode.Attributes("MotionPathExitPoints").InnerText))
                            End If
                            If innerNode.Attributes("MotionPathPoints") IsNot Nothing Then
                                bulb.SnippitInfo.MotionPathPoints.AddRange(ParseMotionPathPoints(innerNode.Attributes("MotionPathPoints").InnerText))
                            End If
                            Dim importedPathAnim As PathAnimSettings = PathAnimSettings.ReadFrom(innerNode)
                            If importedPathAnim IsNot Nothing Then bulb.SnippitInfo.PathAnim = importedPathAnim
                            If innerNode.Attributes("SnippitType") IsNot Nothing Then
                                bulb.SnippitInfo.SnippitType = CInt(innerNode.Attributes("SnippitType").InnerText)
                                If bulb.SnippitInfo.SnippitType <> eSnippitType.StandardImage Then
                                    If innerNode.Attributes("SnippitRotatingSteps") IsNot Nothing Then
                                        bulb.SnippitInfo.SnippitRotatingSteps = CInt(innerNode.Attributes("SnippitRotatingSteps").InnerText)
                                    ElseIf innerNode.Attributes("SnippitRotatingAngle") IsNot Nothing Then
                                        bulb.SnippitInfo.SnippitRotatingSteps = CInt(360 / CInt(innerNode.Attributes("SnippitRotatingAngle").InnerText))
                                    End If
                                    If innerNode.Attributes("SnippitRotatingDirection") IsNot Nothing Then
                                        bulb.SnippitInfo.SnippitRotatingDirection = CInt(innerNode.Attributes("SnippitRotatingDirection").InnerText)
                                    End If
                                    If innerNode.Attributes("SnippitRotatingStopBehaviour") IsNot Nothing Then
                                        bulb.SnippitInfo.SnippitRotatingStopBehaviour = CInt(innerNode.Attributes("SnippitRotatingStopBehaviour").InnerText)
                                    End If
                                    If innerNode.Attributes("SnippitRotatingInterval") IsNot Nothing Then
                                        bulb.SnippitInfo.SnippitRotatingInterval = CInt(innerNode.Attributes("SnippitRotatingInterval").InnerText)
                                    End If
                                End If
                            End If
                            If innerNode.Attributes("AutomaticRotationEnabled") IsNot Nothing Then bulb.SnippitInfo.AutomaticRotationEnabled = (innerNode.Attributes("AutomaticRotationEnabled").InnerText = "1")
                            If innerNode.Attributes("AutomaticRotationContinuous") IsNot Nothing Then bulb.SnippitInfo.AutomaticRotationContinuous = (innerNode.Attributes("AutomaticRotationContinuous").InnerText = "1")
                            If innerNode.Attributes("AutomaticRotationTriggerID") IsNot Nothing Then bulb.SnippitInfo.AutomaticRotationTriggerID = Math.Max(0, CInt(innerNode.Attributes("AutomaticRotationTriggerID").InnerText))
                            If innerNode.Attributes("AutomaticRotationTriggerType") IsNot Nothing Then
                                Dim triggerType As Integer = CInt(innerNode.Attributes("AutomaticRotationTriggerType").InnerText)
                                bulb.SnippitInfo.AutomaticRotationTriggerType = If(triggerType = CInt(eRomIDType.B2SCommand), eRomIDType.B2SCommand, If(triggerType = CInt(eRomIDType.Switch), eRomIDType.Switch, If(triggerType = CInt(eRomIDType.Solenoid), eRomIDType.Solenoid, eRomIDType.Lamp)))
                            End If
                            If innerNode.Attributes("AutomaticRotationSteps") IsNot Nothing Then bulb.SnippitInfo.AutomaticRotationSteps = Math.Max(2, Math.Min(360, CInt(innerNode.Attributes("AutomaticRotationSteps").InnerText)))
                            If innerNode.Attributes("AutomaticRotationInterval") IsNot Nothing Then bulb.SnippitInfo.AutomaticRotationInterval = Math.Max(10, Math.Min(500, CInt(innerNode.Attributes("AutomaticRotationInterval").InnerText)))
                            If innerNode.Attributes("AutomaticRotationDirection") IsNot Nothing Then bulb.SnippitInfo.AutomaticRotationDirection = CInt(innerNode.Attributes("AutomaticRotationDirection").InnerText)
                            If innerNode.Attributes("AutomaticRotationStopBehaviour") IsNot Nothing Then bulb.SnippitInfo.AutomaticRotationStopBehaviour = CInt(innerNode.Attributes("AutomaticRotationStopBehaviour").InnerText)
                            If bulb.SnippitInfo.SnippitType <> eSnippitType.StandardImage Then
                                ' Old hybrid experiments normalize back to their legacy
                                ' format. Native rotation is valid only for Standard Image.
                                bulb.SnippitInfo.AutomaticRotationEnabled = False
                            End If
                            If innerNode.Attributes("B2SID") IsNot Nothing Then bulb.B2SID = CInt(innerNode.Attributes("B2SID").InnerText)
                            If innerNode.Attributes("B2SIDType") IsNot Nothing Then bulb.B2SIDType = CInt(innerNode.Attributes("B2SIDType").InnerText)
                            If innerNode.Attributes("B2SValue") IsNot Nothing Then bulb.B2SValue = CInt(innerNode.Attributes("B2SValue").InnerText)
                            If bulb.IsImageSnippit AndAlso bulb.SnippitInfo.SnippitType = eSnippitType.MechRotatingImage Then
                                If innerNode.Attributes("RomID") IsNot Nothing Then bulb.SnippitInfo.SnippitMechID = CInt(innerNode.Attributes("RomID").InnerText)
                            Else
                                If innerNode.Attributes("RomID") IsNot Nothing Then bulb.RomID = CInt(innerNode.Attributes("RomID").InnerText)
                                If innerNode.Attributes("RomIDType") IsNot Nothing Then bulb.RomIDType = CInt(innerNode.Attributes("RomIDType").InnerText)
                            End If
                            If innerNode.Attributes("RomInverted") IsNot Nothing Then bulb.RomInverted = (innerNode.Attributes("RomInverted").InnerText = "1")
                            ' Preserve imported self-rotating snippets in their proven
                            ' legacy format. Conversion to native one-image rotation is
                            ' opt-in through the Enable image rotation control.
                            ' Legacy rotating snippets stay legacy on import.
                            ' Conversion is available explicitly in properties.
                            If innerNode.Attributes("Parent") IsNot Nothing AndAlso innerNode.Attributes("Parent").InnerText.Equals("DMD") Then
                                bulb.ParentForm = eParentForm.DMD
                                mydmdbulbs.Insert(mydmdbulbs.Count, bulb)
                            Else
                                bulb.ParentForm = eParentForm.Backglass
                                mybulbs.Insert(mybulbs.Count, bulb)
                            End If
                        Next
                        ' If embedded project data was unavailable, recover the
                        ' designer's equal-Z tie order from this B2S Pro file's
                        ' unique runtime ranks. Legacy files without that complete
                        ' metadata are deliberately left in their imported order.
                        RestoreBulbStackFromRuntimeData(_backglassData, topnode)
                        .EnsureUnifiedLayerDeck()
                        ' check fonts
                        If Not String.IsNullOrEmpty(usedfonts) Then
                            Dim notfound As String = String.Empty
                            Dim fonts As InstalledFontCollection = New InstalledFontCollection()
                            For Each usedfont As String In usedfonts.Split(",")
                                If Not String.IsNullOrEmpty(usedfont) Then
                                    If Not IsFontInstalled(usedfont) Then
                                        notfound &= ", '" & usedfont & "'"
                                    End If
                                    'Dim found As Boolean = False
                                    'For Each fontfamily As FontFamily In fonts.Families
                                    '    If usedfont.Equals(fontfamily.Name, StringComparison.CurrentCultureIgnoreCase) Then
                                    '        found = True
                                    '        Exit For
                                    '    End If
                                    'Next
                                    'If Not found Then
                                    '    If Not String.IsNullOrEmpty(notfound) Then notfound &= ","
                                    '    notfound &= usedfont
                                    'End If
                                End If
                            Next
                            fonts.Dispose()
                            ' msg box for all not found fonts
                            If Not String.IsNullOrEmpty(notfound) Then
                                B2SMessageBox.Show(String.Format(My.Resources.MSG_FontNotFound, notfound.Substring(2)), AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                            End If
                        End If
                    End If
                    .EnsureUnifiedLayerDeck()

                    ' get standard thumbnail image
                    If topnode.SelectSingleNode("Images/ThumbnailImage") IsNot Nothing Then
                        .ThumbnailImage = Base64ToImage(topnode.SelectSingleNode("Images/ThumbnailImage").Attributes("Value").InnerText)
                    End If

                    ' get main images
                    Dim offImage As Image = Nothing
                    Dim offImageRomID As Integer = 0
                    Dim offImageRomIDType As eRomIDType = eRomIDType.NotUsed
                    Dim onImageRomID As Integer = 0
                    Dim onImageRomIDType As eRomIDType = eRomIDType.NotUsed
                    If topnode.SelectSingleNode("Images/BackglassImage") IsNot Nothing Then
                        .Image = Base64ToImage(topnode.SelectSingleNode("Images/BackglassImage").Attributes("Value").InnerText)
                        .ImageFileName = topnode.SelectSingleNode("Images/BackglassImage").Attributes("FileName").InnerText
                    ElseIf topnode.SelectSingleNode("Images/BackglassOnImage") IsNot Nothing Then
                        offImage = Base64ToImage(topnode.SelectSingleNode("Images/BackglassOffImage").Attributes("Value").InnerText)
                        If topnode.SelectSingleNode("Images/BackglassOffImage").Attributes("RomID") IsNot Nothing Then
                            offImageRomID = CInt(topnode.SelectSingleNode("Images/BackglassOffImage").Attributes("RomID").InnerText)
                            offImageRomIDType = CInt(topnode.SelectSingleNode("Images/BackglassOffImage").Attributes("RomIDType").InnerText)
                        End If
                        .Image = Base64ToImage(topnode.SelectSingleNode("Images/BackglassOnImage").Attributes("Value").InnerText)
                        .ImageFileName = topnode.SelectSingleNode("Images/BackglassOnImage").Attributes("FileName").InnerText
                        If topnode.SelectSingleNode("Images/BackglassOnImage").Attributes("RomID") IsNot Nothing Then
                            onImageRomID = CInt(topnode.SelectSingleNode("Images/BackglassOnImage").Attributes("RomID").InnerText)
                            onImageRomIDType = CInt(topnode.SelectSingleNode("Images/BackglassOnImage").Attributes("RomIDType").InnerText)
                        End If
                    End If
                    If topnode.SelectSingleNode("Images/DMDImage") IsNot Nothing Then
                        .DMDImage = Base64ToImage(topnode.SelectSingleNode("Images/DMDImage").Attributes("Value").InnerText)
                        .DMDImageFileName = topnode.SelectSingleNode("Images/DMDImage").Attributes("FileName").InnerText
                    End If
                    ' maybe set off image ROM values to on values
                    If offImageRomIDType = eRomIDType.NotUsed Then
                        offImageRomID = onImageRomID
                        offImageRomIDType = onImageRomIDType
                    End If
                    ' images to image collection
                    myimages.Init()
                    If .Image IsNot Nothing Then
                        Dim mainimageinfo As Images.ImageInfo = New Images.ImageInfo(Images.eImageInfoType.BackgroundImage, .ImageFileName, .Image)
                        mainimageinfo.BackgroundImageType = Images.eBackgroundImageType.On
                        mainimageinfo.RomID = onImageRomID
                        mainimageinfo.RomIDType = onImageRomIDType
                        myimages.Insert(Images.eImageInfoType.Title4BackgroundImages, mainimageinfo)
                    End If
                    If offImage IsNot Nothing Then
                        Dim offimageinfo As Images.ImageInfo = New Images.ImageInfo(Images.eImageInfoType.BackgroundImage, "", offImage)
                        offimageinfo.BackgroundImageType = Images.eBackgroundImageType.Off
                        offimageinfo.RomID = offImageRomID
                        offimageinfo.RomIDType = offImageRomIDType
                        myimages.Insert(Images.eImageInfoType.Title4BackgroundImages, offimageinfo)
                    End If
                    If topnode.SelectSingleNode("Images/IlluminationImage") IsNot Nothing Then
                        myimages.Insert(Images.eImageInfoType.Title4IlluminationImages, New Images.ImageInfo(Images.eImageInfoType.IlluminationImage, "", Base64ToImage(topnode.SelectSingleNode("Images/IlluminationImage").Attributes("Value").InnerText)))
                    End If
                    If .DMDImage IsNot Nothing Then
                        myimages.Insert(Images.eImageInfoType.Title4DMDImages, New Images.ImageInfo(Images.eImageInfoType.DMDImage, .DMDImageFileName, .DMDImage))
                    End If
                    ' Snippet IDs are scoped to their parent screen. Rebuild the
                    ' resource list from both collections so DMD snippets survive
                    ' an import/project-save/export round trip exactly like
                    ' backglass snippets.
                    For Each snippetBulbs As Illumination.BulbCollection In New Illumination.BulbCollection() {mybulbs, mydmdbulbs}
                        For Each bulb As Illumination.BulbInfo In snippetBulbs
                            With bulb
                                If .IsImageSnippit AndAlso .Image IsNot Nothing Then
                                    Dim imageinfo As Images.ImageInfo = New Images.ImageInfo(Images.eImageInfoType.IlluminationSnippits)
                                    imageinfo.Text = .Name
                                    imageinfo.Image = .Image
                                    myimages.Insert(Images.eImageInfoType.Title4IlluminationSnippits, imageinfo)
                                End If
                            End With
                        Next
                    Next
                End With

            End If

        End If

        Return ret

    End Function


    ' private methods

    Private Function CheckData() As Boolean
        Dim ret As Boolean = True

        ' check B2S start digits of score displays
        If ret Then
            ret = Not IsOverlappingB2SStartDigit()
            If Not ret Then
                B2SMessageBox.Show(My.Resources.MSG_CheckB2SStartDigit, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End If
        End If

        ' check LED types
        If ret Then
            For Each score As ReelAndLED.ScoreInfo In Backglass.currentScores
                If String.IsNullOrEmpty(score.ReelType) Then
                    Backglass.currentTabPage.ShowScoreFrames = True
                    B2SMessageBox.Show(My.Resources.MSG_CheckB2SScoreTypes, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)
                    ret = False
                    Exit For
                End If
            Next
        End If

        ' check grill height
        If ret Then
            If Backglass.currentData.DMDType = eDMDType.B2SAlwaysOnSecondMonitor OrElse Backglass.currentData.DMDType = eDMDType.B2SOnSecondOrThirdMonitor Then
                If Backglass.currentData.GrillHeight <= 0 Then
                    If B2SMessageBox.Show(My.Resources.MSG_CheckNoGrillHeight, AppTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.No Then
                        ret = False
                    End If
                End If
            End If
        End If

        Return ret
    End Function

    Private Function CreateIntermediates(ByVal currentReelImage As Image,
                                         ByVal lastReelImage As Image,
                                         ByVal countOfIntermediates As Integer,
                                         ByVal rollingUp As Boolean) As Image()
        Dim ret As Image() = Nothing
        ReDim ret(countOfIntermediates - 1)
        Dim intermediatesize As Size = New Size(Math.Max(currentReelImage.Size.Width, lastReelImage.Size.Width), Math.Max(currentReelImage.Size.Height, lastReelImage.Size.Height))
        Dim currentcut As Single = currentReelImage.Size.Height / (countOfIntermediates + 1)
        Dim currentcutlocation As Single = currentcut
        Dim lastcut As Single = lastReelImage.Size.Height / (countOfIntermediates + 1)
        Dim lastcutlocation As Single = lastcut
        For i As Integer = 0 To countOfIntermediates - 1
            Dim lastimage As Image = Nothing
            Dim currentimage As Image = Nothing
            Dim intermediateimage As Image = New Bitmap(intermediatesize.Width, intermediatesize.Height)
            Dim currentcutlocationI As Integer = Math.Truncate(currentcutlocation)
            Dim lastcutlocationI As Integer = Math.Truncate(lastcutlocation)
            If rollingUp Then
                currentimage = currentReelImage.PartFromImage(New Rectangle(New Point(0, 0), New Size(currentReelImage.Size.Width, currentcutlocationI)))
                lastimage = lastReelImage.PartFromImage(New Rectangle(New Point(0, lastcutlocationI), New Size(lastReelImage.Size.Width, lastReelImage.Size.Height - lastcutlocationI)))
                Using gr As Graphics = Graphics.FromImage(intermediateimage)
                    gr.PageUnit = GraphicsUnit.Pixel
                    gr.SmoothingMode = Drawing2D.SmoothingMode.HighQuality
                    gr.DrawImage(lastimage, New Rectangle(0, 0, lastimage.Width, lastimage.Height))
                    gr.DrawImage(currentimage, New Rectangle(0, lastimage.Height, currentimage.Width, currentimage.Height))
                End Using
            Else
                currentimage = currentReelImage.PartFromImage(New Rectangle(New Point(0, currentReelImage.Size.Height - currentcutlocationI), New Size(currentReelImage.Size.Width, currentcutlocationI)))
                lastimage = lastReelImage.PartFromImage(New Rectangle(New Point(0, 0), New Size(lastReelImage.Size.Width, lastReelImage.Size.Height - lastcutlocationI)))
                Using gr As Graphics = Graphics.FromImage(intermediateimage)
                    gr.PageUnit = GraphicsUnit.Pixel
                    gr.SmoothingMode = Drawing2D.SmoothingMode.HighQuality
                    gr.DrawImage(currentimage, New Rectangle(0, 0, currentimage.Width, currentimage.Height))
                    gr.DrawImage(lastimage, New Rectangle(0, currentimage.Height, lastimage.Width, lastimage.Height))
                End Using
            End If
            ret(i) = intermediateimage
            lastimage.Dispose()
            currentimage.Dispose()
            lastimage = Nothing
            currentimage = Nothing
            currentcutlocation += currentcut
            lastcutlocation += lastcut
        Next
        Return ret
    End Function

#End Region


#Region "Visual Studio stuff"

    ' main method(s)

    Public Function CreateVisualStudioCode() As Boolean

        Dim ret As Boolean = True

        RaiseEvent ReportProgress(Me, New CodingProgressEventArgs(0))

        Dim currentDir As String = IO.Directory.GetCurrentDirectory()

        Dim projectname As String = Backglass.currentData.Name
        Dim rootnamespace As String = Backglass.currentData.SecuredName
        Dim assemblyname As String = Backglass.currentData.VSName
        Dim sortedScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo) = New Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo)
        Dim sortedBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo) = New Generic.SortedList(Of Integer, Illumination.BulbInfo)
        Dim sortedDMDScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo) = New Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo)
        Dim sortedDMDBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo) = New Generic.SortedList(Of Integer, Illumination.BulbInfo)

        ' add all score display and blub info to the sorted lists
        SortScoresAndBulbs(sortedScores, sortedBulbs, sortedDMDScores, sortedDMDBulbs)

        ' directories for backglass VS files
        Dim pathSolution As String = ProjectPath
        Dim pathVBProj As String = IO.Path.Combine(pathSolution, projectname)
        Dim pathMyProject As String = IO.Path.Combine(pathVBProj, "My Project")
        Dim pathClasses As String = IO.Path.Combine(pathVBProj, "Classes")
        Dim pathControls As String = IO.Path.Combine(pathVBProj, "Controls")
        Dim pathResources As String = IO.Path.Combine(pathVBProj, "Resources")
        Dim pathDream7 As String = IO.Path.Combine(pathVBProj, "Dream7")

        ' maybe reengineer the already existing visual studio code
        Dim codelines As Generic.SortedList(Of Integer, String) = Nothing
        If IO.Directory.Exists(pathVBProj) Then
            IO.Directory.SetCurrentDirectory(pathVBProj)
            If IO.File.Exists("formBackglass.vb") Then
                codelines = ReengineerCode()
            End If
        End If
        CheckDataCodeLines(codelines)

        Try

            ' create directories for backglass VS files
            IO.Directory.CreateDirectory(pathMyProject)
            IO.Directory.CreateDirectory(pathClasses)
            IO.Directory.CreateDirectory(pathControls)
            IO.Directory.CreateDirectory(pathResources)
            IO.Directory.CreateDirectory(pathDream7)

            ' create solution file
            IO.Directory.SetCurrentDirectory(pathSolution)
            ResCopy(My.Resources.B2SSolution_sln, projectname & ".sln")
            ResRename("<<projectguid1>>", Backglass.currentData.ProjectGUID, projectname & ".sln")
            ResRename("<<projectguid2>>", Backglass.currentData.ProjectGUID2, projectname & ".sln")
            ResRename("<<name>>", projectname, projectname & ".sln")

            ' create project file
            IO.Directory.SetCurrentDirectory(pathVBProj)
            ResCopy(My.Resources.B2SSolution_vbproj, projectname & ".vbproj")
            ResRename("<<projectguid1>>", Backglass.currentData.ProjectGUID, projectname & ".vbproj")
            ResRename("<<rootnamespace>>", rootnamespace, projectname & ".vbproj")
            ResRename("<<assemblyname>>", assemblyname, projectname & ".vbproj")
            ResRename("<<formDMD1>>", DMD2Code1(projectname), projectname & ".vbproj")
            ResRename("<<formDMD2>>", DMD2Code2(projectname), projectname & ".vbproj")
            ResRename("<<Main>>", MainImage2Code1(), projectname & ".vbproj")
            ResRename("<<Resources>>", ResourceImage2Code1(), projectname & ".vbproj")
            ' create main form files
            ResCopy(My.Resources.formBackglass_vb, "formBackglass.vb")
            ResRename("<<BSVD>>", EngineerCode(codelines, sortedScores, sortedBulbs, sortedDMDScores, sortedDMDBulbs, , True), "formBackglass.vb")
            ResRename("<<BSLC>>", EngineerCode(codelines, sortedScores, sortedBulbs, sortedDMDScores, sortedDMDBulbs, , True), "formBackglass.vb")
            ResRename("<<BSC>>", EngineerCode(codelines, sortedScores, sortedBulbs, sortedDMDScores, sortedDMDBulbs, , , True, Backglass.currentData.AddEMDefaults), "formBackglass.vb")
            ResRename("<<formDMD>>", If(Backglass.currentData.IsDMDImageAvailable, "Private formDMD As formDMD = New formDMD()" & vbCrLf & vbCrLf, ""), "formBackglass.vb")
            ResRename("<<B2SSystem>>", Backglass.currentData.B2SDataCount.ToString(), "formBackglass.vb")
            ResRename("<<B2SScreen>>", B2SScreenCode(), "formBackglass.vb")
            ResRename("<<B2SLED>>", "B2SLED.Start()", "formBackglass.vb")
            ResRename("<<B2SAnimation>>", B2SAnimationCode(), "formBackglass.vb")
            ResRename("<<B2SSystem_DataIsSent>>", GenerateDataCode(sortedScores, sortedBulbs, sortedDMDScores, sortedDMDBulbs), "formBackglass.vb")
            ResCopy(My.Resources.formBackglass_Designer_vb, "formBackglass.Designer.vb")
            ResRename("<<code1>>", PictureBox2DesignerCode1(rootnamespace, sortedScores, sortedDMDScores, sortedBulbs), "formBackglass.Designer.vb")
            ResRename("<<code2>>", PictureBox2DesignerCode2(rootnamespace, sortedScores, sortedDMDScores, sortedBulbs), "formBackglass.Designer.vb")
            ResRename("<<code3>>", PictureBox2DesignerCode3(rootnamespace, sortedScores, sortedDMDScores, sortedBulbs), "formBackglass.Designer.vb")
            ResRename("<<code4>>", PictureBox2DesignerCode4(rootnamespace, sortedScores, sortedDMDScores, sortedBulbs), "formBackglass.Designer.vb")
            ResRename("<<backgroundimage>>", PictureBox2DesignerCode5(rootnamespace, False), "formBackglass.Designer.vb")
            ResRename("<<SizeWidth>>", Backglass.currentData.Image.Size.Width.ToString(), "formBackglass.Designer.vb")
            ResRename("<<SizeHeight>>", Backglass.currentData.Image.Size.Height.ToString(), "formBackglass.Designer.vb")
            ResCopy(My.Resources.formBackglass_resx, "formBackglass.resx")
            ResRename("<<code>>", Image2Base64(sortedBulbs, False), "formBackglass.resx")
            ' maybe create DMD form files
            If Backglass.currentData.IsDMDImageAvailable Then
                ResCopy(My.Resources.formDMD_vb, "formDMD.vb")
                ResCopy(My.Resources.formDMD_Designer_vb, "formDMD.Designer.vb")
                ResRename("<<code1>>", PictureBox2DesignerCode1(rootnamespace, sortedDMDScores, sortedScores, sortedDMDBulbs), "formDMD.Designer.vb")
                ResRename("<<code2>>", PictureBox2DesignerCode2(rootnamespace, sortedDMDScores, sortedScores, sortedDMDBulbs), "formDMD.Designer.vb")
                ResRename("<<code3>>", PictureBox2DesignerCode3(rootnamespace, sortedDMDScores, sortedScores, sortedDMDBulbs), "formDMD.Designer.vb")
                ResRename("<<code4>>", PictureBox2DesignerCode4(rootnamespace, sortedDMDScores, sortedScores, sortedDMDBulbs), "formDMD.Designer.vb")
                ResRename("<<backgroundimage>>", PictureBox2DesignerCode5(rootnamespace, True), "formDMD.Designer.vb")
                ResRename("<<SizeWidth>>", Backglass.currentData.DMDImage.Size.Width.ToString(), "formDMD.Designer.vb")
                ResRename("<<SizeHeight>>", Backglass.currentData.DMDImage.Size.Height.ToString(), "formDMD.Designer.vb")
                ResCopy(My.Resources.formDMD_resx, "formDMD.resx")
                ResRename("<<code>>", Image2Base64(sortedDMDBulbs, True), "formDMD.resx")
            End If

            ' create 'My Project' files
            IO.Directory.SetCurrentDirectory(pathMyProject)
            ResCopy(My.Resources.Application_myapp, "Application.myapp")
            ResCopy(My.Resources.Resources_resx, "Resources.resx")
            ResRename("<<Main>>", MainImage2Code2(), "Resources.resx")
            ResRename("<<Resources>>", ResourceImage2Code2(), "Resources.resx")
            ResCopy(My.Resources.Application_Designer_vb, "Application.Designer.vb")
            ResRename("<<rootnamespace>>", rootnamespace, "Application.Designer.vb")
            ResCopy(My.Resources.AssemblyInfo_vb, "AssemblyInfo.vb")
            ResRename("<<assemblyguid>>", Backglass.currentData.AssemblyGUID, "AssemblyInfo.vb")
            ResRename("<<rootnamespace>>", rootnamespace, "AssemblyInfo.vb")
            ResCopy(My.Resources.Resources_Designer_vb, "Resources.Designer.vb")
            ResRename("<<rootnamespace>>", rootnamespace, "Resources.Designer.vb")
            ResRename("<<Main>>", MainImage2Code3, "Resources.Designer.vb")
            ResRename("<<Resources>>", ResourceImage2Code3, "Resources.Designer.vb")
            ResCopy(My.Resources.Settings_Designer_vb, "Settings.Designer.vb")
            ResRename("<<rootnamespace>>", rootnamespace, "Settings.Designer.vb")
            ResCopy(My.Resources.Settings_settings, "Settings.settings")

            ' create 'Classes' files
            IO.Directory.SetCurrentDirectory(pathClasses)
            ResCopy(My.Resources.B2SData_vb, "B2SData.vb")
            ResCopy(My.Resources.B2SSystem_vb, "B2SSystem.vb")
            ResCopy(My.Resources.B2SScreen_vb, "B2SScreen.vb")
            ResCopy(My.Resources.B2SLED_vb, "B2SLED.vb")
            ResCopy(My.Resources.B2SAnimation_vb, "B2SAnimation.vb")

            ' create 'Controls' files
            IO.Directory.SetCurrentDirectory(pathControls)
            ResCopy(My.Resources.B2SBaseBox_vb, "B2SBaseBox.vb")
            ResCopy(My.Resources.B2SPictureBox_vb, "B2SPictureBox.vb")
            ResCopy(My.Resources.B2SLEDBox_vb, "B2SLEDBox.vb")
            ResCopy(My.Resources.B2SReelBox_vb, "B2SReelBox.vb")

            ' maybe create resources' files
            If Backglass.currentData.IsResourceFileNeeded Then
                IO.Directory.SetCurrentDirectory(pathResources)
                ResResourceImagesCopy()
                ResResourceSoundsCopy()
            End If

            ' create dream 7 LED files
            IO.Directory.SetCurrentDirectory(pathDream7)
            ResCopy(My.Resources.Segment_vb, "Segment.vb")
            ResCopy(My.Resources.SegmentDisplay_vb, "SegmentDisplay.vb")
            ResCopy(My.Resources.SegmentNumber_vb, "SegmentNumber.vb")

            ' get to the starting working dir
            IO.Directory.SetCurrentDirectory(currentDir)

            RaiseEvent ReportProgress(Me, New CodingProgressEventArgs(100))

        Catch ex As Exception

            B2SMessageBox.Show(ex.Message, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error)

        End Try

        Return ret

    End Function


    ' private methods

    Private Sub SortScoresAndBulbs(ByRef sortedScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                   ByRef sortedBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo),
                                   ByRef sortedDMDScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                   ByRef sortedDMDBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo))
        sortedScores.Clear()
        sortedBulbs.Clear()
        sortedDMDScores.Clear()
        sortedDMDBulbs.Clear()
        For Each score As ReelAndLED.ScoreInfo In Backglass.currentData.Scores
            sortedScores.Add(score.ID, score)
        Next
        For Each bulb As Illumination.BulbInfo In Backglass.currentData.Bulbs
            sortedBulbs.Add(bulb.ID, bulb)
        Next
        For Each score As ReelAndLED.ScoreInfo In Backglass.currentData.DMDScores
            sortedDMDScores.Add(score.ID, score)
        Next
        For Each bulb As Illumination.BulbInfo In Backglass.currentData.DMDBulbs
            sortedDMDBulbs.Add(bulb.ID, bulb)
        Next
    End Sub

    Private Function ReengineerCode() As Generic.SortedList(Of Integer, String)
        Dim codelines As Generic.SortedList(Of Integer, String) = New Generic.SortedList(Of Integer, String)
        Dim inVariableBlock As Boolean = False
        Dim inLoadBlock As Boolean = False
        Dim inDataBlock As Boolean = False
        Dim i As Integer = 0
        Using sr As IO.StreamReader = IO.File.OpenText("formBackglass.vb")
            Do While Not sr.EndOfStream
                Dim line As String = sr.ReadLine()
                If line.Trim.StartsWith("' ***BSVDS*") Then
                    inVariableBlock = True
                    i = 1
                ElseIf line.Trim.StartsWith("' ***BSVDE*") Then
                    inVariableBlock = False
                ElseIf line.Trim.StartsWith("' ***BSLCS*") Then
                    inLoadBlock = True
                    i = 100001
                ElseIf line.Trim.StartsWith("' ***BSLCE*") Then
                    inLoadBlock = False
                ElseIf line.Trim.StartsWith("' ***BSCS*") Then
                    inDataBlock = True
                    i = 200001
                ElseIf line.Trim.StartsWith("' ***BSCE*") Then
                    inDataBlock = False
                ElseIf inVariableBlock OrElse inLoadBlock OrElse inDataBlock Then
                    codelines.Add(i, line)
                    i += 1
                End If
            Loop
        End Using
        Return codelines
    End Function
    Private Function EngineerCode(ByRef codelines As Generic.SortedList(Of Integer, String),
                                  ByVal sortedScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                  ByVal sortedBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo),
                                  ByVal sortedDMDScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                  ByVal sortedDMDBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo),
                                  Optional ByVal giveVariableBlock As Boolean = False,
                                  Optional ByVal giveLoadBlock As Boolean = False,
                                  Optional ByVal giveDataBlock As Boolean = False,
                                  Optional ByVal giveEMDefaultCode As Boolean = False) As String
        Dim sb As StringBuilder = New StringBuilder()
        If codelines IsNot Nothing Then
            For Each line As KeyValuePair(Of Integer, String) In codelines
                If line.Key >= 1 AndAlso line.Key <= 99999 AndAlso giveVariableBlock Then
                    sb.AppendLine(line.Value)
                ElseIf line.Key >= 100001 AndAlso line.Key <= 199999 AndAlso giveLoadBlock Then
                    sb.AppendLine(line.Value)
                ElseIf line.Key >= 200001 AndAlso line.Key <= 299999 AndAlso giveDataBlock Then
                    sb.AppendLine(line.Value)
                End If
            Next
        End If
        If giveDataBlock AndAlso Not sb.ToString.Contains("Private Sub B2SDataIsSent(e As B2SSystem.B2SSystemEventArgs)") Then
            If giveEMDefaultCode Then
                sb.AppendLine()
                sb.AppendLine("    Private Sub B2SDataIsSent(e As B2SSystem.B2SSystemEventArgs)")
                sb.AppendLine()
                sb.AppendLine("        ' 1-24: score reels")
                For i As Integer = 1 To 4
                    For j = 1 To 6
                        Dim index As Integer = (i - 1) * 6 + j
                        sb.AppendLine("        If e.IsValueChanged(" & index.ToString() & ") Then")
                        sb.Append("            ' code for score reel " & j.ToString() & " for player " & i.ToString() & If(IsScoreIndexExisting(index, sortedScores, sortedDMDScores), "; normally no need to do anything here since this score reel is already handled in the autogenerated code", ""))
                        sb.AppendLine()
                        sb.AppendLine("        End If")
                    Next
                Next
                sb.AppendLine()
                sb.AppendLine("        ' 25-28: rollover for each player")
                For i As Integer = 1 To 4
                    Dim index As Integer = 24 + i
                    sb.AppendLine("        If e.IsValueChanged(" & index.ToString() & ") Then")
                    sb.Append("            ' code for rollover for player " & i.ToString() & If(IsBulbIndexExisting(index, sortedBulbs, sortedDMDBulbs), "; normally no need to do anything here since this bulb is already handled in the autogenerated code", ""))
                    sb.AppendLine()
                    sb.AppendLine("        End If")
                    sb.AppendLine()
                Next
                For i As Integer = 29 To 36
                    Dim index As Integer = i
                    Dim text As String = String.Empty
                    Select Case index
                        Case 29
                            text = "credits reel"
                        Case 30
                            text = "player up"
                        Case 31
                            text = "can play"
                        Case 32
                            text = "ball in play"
                        Case 33
                            text = "tilt"
                        Case 34
                            text = "match"
                        Case 35
                            text = "game over"
                        Case 36
                            text = "shoot again"
                    End Select
                    sb.AppendLine("        ' " & index.ToString() & ": " & text)
                    sb.AppendLine("        If e.IsValueChanged(" & index.ToString() & ") Then")
                    sb.Append("            ' code for " & text)
                    If index = 29 Then
                        If IsScoreIndexExisting(index, sortedScores, sortedDMDScores) Then
                            sb.Append("; normally no need to do anything here since this credit reel is already handled in the autogenerated code")
                        End If
                    Else
                        If IsBulbIndexExisting(index, sortedBulbs, sortedDMDBulbs) Then
                            sb.Append("; normally no need to do anything here since this bulb is already handled in the autogenerated code")
                        End If
                    End If
                    sb.AppendLine()
                    sb.AppendLine("        End If")
                    sb.AppendLine()
                Next
                sb.AppendLine("    End Sub")
                sb.AppendLine()
            Else
                sb.AppendLine()
                sb.AppendLine("    Private Sub B2SDataIsSent(e As B2SSystem.B2SSystemEventArgs)")
                sb.AppendLine()
                sb.AppendLine("    End Sub")
                sb.AppendLine()
            End If
        End If
        If sb.Length = 0 Then
            sb.AppendLine()
        End If
        If sb.Length >= 2 Then
            sb.Length -= 2
        End If
        Return sb.ToString()
    End Function
    Private Sub CheckDataCodeLines(ByRef codelines As Generic.SortedList(Of Integer, String))
        Dim sb As StringBuilder = New StringBuilder()
        If codelines IsNot Nothing Then
            For Each line As KeyValuePair(Of Integer, String) In codelines
                If line.Key >= 200001 AndAlso line.Key <= 299999 Then
                    sb.Append(line.Value)
                End If
            Next
        End If
        sb.Replace(" ", "")
        If sb.ToString.ToLower.Equals("privatesubb2sdataissent(easb2ssystem.b2ssystemeventargs)endsub") Then
            ' remove all
            For i As Integer = codelines.Keys.Count - 1 To 0 Step -1
                Dim key As Integer = codelines.Keys(i)
                If key >= 200001 AndAlso key <= 299999 Then
                    codelines.Remove(key)
                End If
            Next
        End If
    End Sub

    Private Function GenerateDataCode(ByVal sortedScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                      ByVal sortedBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo),
                                      ByVal sortedDMDScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                      ByVal sortedDMDBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo)) As String

        Dim sb As StringBuilder = New StringBuilder()

        ' set main on or off code
        sb.AppendLine()
        sb.AppendLine("            ' main on or off image stuff")
        sb.AppendLine("            If e.IsValueChanged(0) Then")
        sb.AppendLine("                ' on or off")
        sb.AppendLine("                If e.Value(0) = 0 Then")
        sb.AppendLine("                    Me.BackgroundImage = B2SScreen.BackgroundImageOff")
        sb.AppendLine("                ElseIf e.Value(0) = 1 Then")
        sb.AppendLine("                    Me.BackgroundImage = B2SScreen.BackgroundImageOn")
        sb.AppendLine("                End If")
        sb.AppendLine()
        sb.AppendLine("                ' main on or off flashing animations")
        sb.AppendLine("            End If")

        ' add score stuff
        Dim scoreCommentAdded As Boolean = False
        For i As Integer = 0 To 1
            For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In If((i = 1), sortedDMDScores, sortedScores)
                With score.Value
                    Dim index As Integer = GetMatchingScoreIndex(.ID, sortedScores, sortedDMDScores)
                    For J As Integer = 1 To .Digits
                        If Not IsReelImageRendered(score.Value.ReelType) Then
                            If Not scoreCommentAdded Then
                                sb.AppendLine()
                                sb.AppendLine("            ' score reel stuff")
                                scoreCommentAdded = True
                            End If
                            sb.AppendLine("            If e.IsValueChanged(" & index.ToString() & ") Then")
                            sb.AppendLine("                " & If((i = 1), "formDMD", "Me") & ".ReelBox" & index.ToString("D3") & ".Text(" & If((.B2SScoreType = eB2SScoreType.Credits_29), "False", "True") & ") = e.Value(" & index.ToString() & ")")
                            sb.AppendLine("            End If")
                        End If
                        index += 1
                    Next
                End With
            Next
        Next

        ' get all illumination B2S ids sorted
        Dim b2sbulbs As SortedList(Of Integer, Integer) = New SortedList(Of Integer, Integer)
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedBulbs
            If bulb.Value.B2SID > 0 AndAlso Not b2sbulbs.ContainsKey(bulb.Value.B2SID) Then
                b2sbulbs.Add(bulb.Value.B2SID, 0)
            End If
        Next
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedDMDBulbs
            If bulb.Value.B2SID > 0 AndAlso Not b2sbulbs.ContainsKey(bulb.Value.B2SID) Then
                b2sbulbs.Add(bulb.Value.B2SID, 1)
            End If
        Next
        ' add illumination stuff
        Dim bulbCommentAdded As Boolean = False
        For Each b2sbulb As KeyValuePair(Of Integer, Integer) In b2sbulbs
            Dim firstentry As Boolean = True
            For i As Integer = 0 To 1
                For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In If((i = 1), sortedDMDBulbs, sortedBulbs)
                    With bulb.Value
                        If .B2SID > 0 AndAlso b2sbulb.Key = .B2SID Then
                            If Not bulbCommentAdded Then
                                sb.AppendLine()
                                sb.AppendLine("            ' illumination stuff")
                                bulbCommentAdded = True
                            End If
                            If firstentry Then
                                firstentry = False
                                If .B2SIDType <> eB2SIDType.NotUsed Then
                                    Dim idtype As String = GetB2SIDType(.B2SIDType)
                                    If Not String.IsNullOrEmpty(idtype) Then
                                        sb.AppendLine("            ' " & idtype)
                                    End If
                                End If
                                sb.AppendLine("            If e.IsValueChanged(" & .B2SID.ToString() & ") Then")
                            End If
                            If i = 1 Then
                                sb.Append("                formDMD.PictureBox")
                            Else
                                sb.Append("                Me.PictureBox")
                            End If
                            sb.Append(.ID.ToString("D3"))
                            sb.Append(".Visible = (e.Value(" & .B2SID.ToString() & ") " & If(.B2SValue > 0, "=", "<>") & " " & .B2SValue.ToString() & ")")
                            sb.AppendLine()
                        End If
                    End With
                Next
            Next
            If Not firstentry Then
                sb.AppendLine("            End If")
            End If
        Next

        ' add animation stuff
        Dim animationCommentAdded As Boolean = False
        For Each animationheader As Animation.AnimationHeader In Backglass.currentAnimations
            If Not String.IsNullOrEmpty(animationheader.IDJoin) Then
                If Not animationCommentAdded Then
                    sb.AppendLine()
                    sb.AppendLine("            ' animations")
                    animationCommentAdded = True
                End If
                For Each idJoin As String In animationheader.IDJoin.Split(",")
                    Dim inverted As Boolean = (idJoin.Substring(0, 1).ToUpper = "I")
                    If inverted Then idJoin = idJoin.Substring(1)
                    If IsNumeric(idJoin) Then
                        sb.AppendLine("            If e.IsValueChanged(" & idJoin & ") Then")
                        sb.AppendLine("                If e.Value(" & idJoin & ") " & If(inverted, "=", "<>") & " 0 Then B2SAnimation.StartAnimation(""" & animationheader.Name & """) Else B2SAnimation.StopAnimation(""" & animationheader.Name & """)")
                        sb.AppendLine("            End If")
                    End If
                Next
            End If
        Next

        Return sb.ToString()

    End Function
    Private Function GetB2SIDType(ByVal type As eB2SIDType) As String
        Dim ret As String = String.Empty
        Select Case type
            Case eB2SIDType.ScoreRolloverPlayer1_25 : ret = "score rollover for player 1"
            Case eB2SIDType.ScoreRolloverPlayer2_26 : ret = "score rollover for player 2"
            Case eB2SIDType.ScoreRolloverPlayer3_27 : ret = "score rollover for player 3"
            Case eB2SIDType.ScoreRolloverPlayer4_28 : ret = "score rollover for player 4"
            Case eB2SIDType.PlayerUp_30 : ret = "player up"
            Case eB2SIDType.CanPlay_31 : ret = "can play"
            Case eB2SIDType.BallInPlay_32 : ret = "ball in play"
            Case eB2SIDType.Tilt_33 : ret = "tilt"
            Case eB2SIDType.Match_34 : ret = "match"
            Case eB2SIDType.GameOver_35 : ret = "game over"
            Case eB2SIDType.ShootAgain_36 : ret = "shoot again"
        End Select
        Return ret
    End Function

    Private Function B2SScreenCode() As String
        Dim ret As String = String.Empty
        If Backglass.currentData.DMDImage IsNot Nothing Then
            Dim x As Integer = 0
            Dim y As Integer = 0
            Dim grillheight As Integer = Backglass.currentData.GrillHeight
            Dim defaultlocation As String = Backglass.currentData.DMDDefaultLocation.X.ToString() & ", " & Backglass.currentData.DMDDefaultLocation.Y.ToString()
            'With Backglass.currentData
            '    If grillheight <= 0 Then grillheight = .DMDImage.Height
            '    x = CInt((.Image.Width - .DMDImage.Width) / 2)
            '    y = .Image.Height - grillheight + CInt((grillheight - .DMDImage.Height) / 2)
            '    defaultlocation = x.ToString() & ", " & y.ToString()
            'End With
            Select Case Backglass.currentData.DMDType
                Case eDMDType.B2SAlwaysOnSecondMonitor
                    ret = ", formDMD, New Point(" & defaultlocation & "), B2SScreen.eDMDViewMode.ShowDMDOnlyAtDefaultLocation, " & Backglass.currentData.GrillHeight.ToString()
                Case eDMDType.B2SAlwaysOnThirdMonitor
                    ret = ", formDMD, New Point(" & defaultlocation & "), B2SScreen.eDMDViewMode.DoNotShowDMDAtDefaultLocation, " & Backglass.currentData.GrillHeight.ToString()
                Case eDMDType.B2SOnSecondOrThirdMonitor
                    ret = ", formDMD, New Point(" & defaultlocation & "), B2SScreen.eDMDViewMode.ShowDMD, " & Backglass.currentData.GrillHeight.ToString()
                Case Else
                    If Backglass.currentData.GrillHeight > 0 Then
                        ret = ", " & Backglass.currentData.GrillHeight.ToString()
                    End If
            End Select
        End If
        Return ret
    End Function

    Private Function B2SAnimationCode() As String
        Dim sb As StringBuilder = New StringBuilder()
        For Each animationheader As Animation.AnimationHeader In Backglass.currentAnimations
            sb.Append("        B2SAnimation.AddAnimation(""")
            sb.Append(animationheader.Name)
            sb.Append(""", Me, ")
            sb.Append(animationheader.Interval)
            sb.Append(", ")
            sb.Append(animationheader.Loops)
            sb.Append(", ")
            sb.Append(If(animationheader.StartAnimationAtBackglassStartup, "True", "False"))
            sb.Append(", ")
            sb.Append(If((animationheader.LightsStateAtAnimationStart = Animation.AnimationHeader.eLightsStateAtAnimationStart.LightsOff), "True", "False"))
            sb.Append(", ")
            sb.Append(CInt(animationheader.LightsStateAtAnimationEnd).ToString())
            sb.Append(", ")
            sb.Append(If(animationheader.AnimationStopBehaviour = Animation.AnimationHeader.eAnimationStopBehaviour.RunAnimationTillEnd, "True", "False"))
            sb.Append(", ")
            sb.Append(If(animationheader.LockInvolvedLamps, "True", "False"))
            sb.Append(", ")
            sb.Append(If(animationheader.HideScoreDisplays, "True", "False"))
            sb.Append(", ")
            sb.Append(If(animationheader.BringToFront, "True", "False"))
            sb.Append(", ")
            For Each animationstep As Animation.AnimationStep In animationheader.AnimationSteps
                sb.AppendLine()
                sb.Append("                                  New B2SAnimation.PictureBoxAnimationEntry(""")
                sb.Append(animationstep.On)
                sb.Append(""", ")
                sb.Append(animationstep.WaitLoopsAfterOn)
                sb.Append(", """)
                sb.Append(animationstep.Off)
                sb.Append(""", ")
                sb.Append(animationstep.WaitLoopsAfterOff)
                sb.Append("), ")
            Next
            sb.Length -= 2
            sb.AppendLine(")")
        Next
        Return sb.ToString()
    End Function

    Private Sub ResCopy(file As String, filename As String)
        If IO.File.Exists(filename) Then
            IO.File.Delete(filename)
        End If
        IO.File.WriteAllText(filename, file)
    End Sub
    Private Sub ResRename(ByVal replacefrom As String, ByVal replaceto As String, ByVal filename As String)
        Try
            ' read file
            Dim input As IO.StreamReader = IO.File.OpenText(filename)
            Dim sb As StringBuilder = New StringBuilder(input.ReadToEnd)
            sb.Replace(replacefrom, replaceto)
            input.Close()
            ' write file
            Dim output As IO.StreamWriter = New IO.StreamWriter(filename)
            output.Write(sb.ToString())
            output.Flush()
            output.Close()
        Catch ex As IO.IOException
            Throw New Exception(My.Resources.MSG_IOError)
        End Try
    End Sub

    Private Function DMD2Code1(ByVal name As String) As String
        Dim sb As StringBuilder = New StringBuilder()
        If Backglass.currentData.IsDMDImageAvailable Then
            sb.AppendLine("    <Compile Include=""formDMD.vb"">")
            sb.AppendLine("      <SubType>Form</SubType>")
            sb.AppendLine("    </Compile>")
            sb.AppendLine("    <Compile Include=""formDMD.Designer.vb"">")
            sb.AppendLine("      <DependentUpon>formDMD.vb</DependentUpon>")
            sb.AppendLine("      <SubType>Form</SubType>")
            sb.AppendLine("    </Compile>")
        End If
        Return sb.ToString()
    End Function
    Private Function DMD2Code2(ByVal name As String) As String
        Dim sb As StringBuilder = New StringBuilder()
        If Backglass.currentData.IsDMDImageAvailable Then
            sb.AppendLine("    <EmbeddedResource Include=""formDMD.resx"">")
            sb.AppendLine("      <DependentUpon>formDMD.vb</DependentUpon>")
            sb.AppendLine("    </EmbeddedResource>")
        End If
        Return sb.ToString()
    End Function

    Private Function MainImage2Code1() As String
        Dim sb As StringBuilder = New StringBuilder()
        Dim extension As String = ".png"
        If Not String.IsNullOrEmpty(Backglass.currentData.ImageFileName) Then extension = IO.Path.GetExtension(Backglass.currentData.ImageFileName)
        sb.AppendLine("  <ItemGroup>")
        sb.AppendLine("    <None Include=""Resources\BackgroundOff" & extension & """ />")
        sb.AppendLine("  </ItemGroup>")
        sb.AppendLine("  <ItemGroup>")
        sb.AppendLine("    <None Include=""Resources\BackgroundOn" & extension & """ />")
        sb.AppendLine("  </ItemGroup>")
        Return sb.ToString()
    End Function
    Private Function MainImage2Code2() As String
        Dim sb As StringBuilder = New StringBuilder()
        Dim extension As String = ".png"
        If Not String.IsNullOrEmpty(Backglass.currentData.ImageFileName) Then extension = IO.Path.GetExtension(Backglass.currentData.ImageFileName)
        sb.AppendLine("  <data name=""BackgroundOff"" type=""System.Resources.ResXFileRef, System.Windows.Forms"">")
        sb.AppendLine("    <value>..\Resources\BackgroundOff" & extension & ";System.Drawing.Bitmap, System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a</value>")
        sb.AppendLine("  </data>")
        sb.AppendLine("  <data name=""BackgroundOn"" type=""System.Resources.ResXFileRef, System.Windows.Forms"">")
        sb.AppendLine("    <value>..\Resources\BackgroundOn" & extension & ";System.Drawing.Bitmap, System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a</value>")
        sb.AppendLine("  </data>")
        Return sb.ToString()
    End Function
    Private Function MainImage2Code3() As String
        Dim sb As StringBuilder = New StringBuilder()
        sb.AppendLine("  Friend ReadOnly Property BackgroundOff() As System.Drawing.Bitmap")
        sb.AppendLine("    Get")
        sb.AppendLine("      Dim obj As Object = ResourceManager.GetObject(""BackgroundOff"", resourceCulture)")
        sb.AppendLine("      Return CType(obj, System.Drawing.Bitmap)")
        sb.AppendLine("    End Get")
        sb.AppendLine("  End Property")
        sb.AppendLine()
        sb.AppendLine("  Friend ReadOnly Property BackgroundOn() As System.Drawing.Bitmap")
        sb.AppendLine("    Get")
        sb.AppendLine("      Dim obj As Object = ResourceManager.GetObject(""BackgroundOn"", resourceCulture)")
        sb.AppendLine("      Return CType(obj, System.Drawing.Bitmap)")
        sb.AppendLine("    End Get")
        sb.AppendLine("  End Property")
        sb.AppendLine()
        Return sb.ToString()
    End Function

    Private Function ResourceImage2Code1() As String
        Dim sb As StringBuilder = New StringBuilder()
        If Backglass.currentData.IsResourceFileNeeded Then
            For Each resourceimage As KeyValuePair(Of String, Image) In Backglass.currentData.ResourceImages
                sb.AppendLine("  <ItemGroup>")
                sb.AppendLine("    <None Include=""Resources\" & resourceimage.Key & ".jpg"" />")
                sb.AppendLine("  </ItemGroup>")
            Next
            sb.AppendLine("  <ItemGroup>")
            sb.AppendLine("    <None Include=""Resources\EMReel.wav"" />")
            sb.AppendLine("  </ItemGroup>")
        End If
        Return sb.ToString()
    End Function
    Private Function ResourceImage2Code2() As String
        Dim sb As StringBuilder = New StringBuilder()
        If Backglass.currentData.IsResourceFileNeeded Then
            For Each resourceimage As KeyValuePair(Of String, Image) In Backglass.currentData.ResourceImages
                sb.AppendLine("  <data name=""" & resourceimage.Key & """ type=""System.Resources.ResXFileRef, System.Windows.Forms"">")
                sb.AppendLine("    <value>..\Resources\" & resourceimage.Key & ".jpg;System.Drawing.Bitmap, System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a</value>")
                sb.AppendLine("  </data>")
            Next
            sb.AppendLine("  <data name=""EMReel"" type=""System.Resources.ResXFileRef, System.Windows.Forms"">")
            sb.AppendLine("    <value>..\Resources\EMReel.wav;System.IO.MemoryStream, mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>")
            sb.AppendLine("  </data>")
        End If
        Return sb.ToString()
    End Function
    Private Function ResourceImage2Code3() As String
        Dim sb As StringBuilder = New StringBuilder()
        If Backglass.currentData.IsResourceFileNeeded Then
            For Each resourceimage As KeyValuePair(Of String, Image) In Backglass.currentData.ResourceImages
                sb.AppendLine("  Friend ReadOnly Property " & resourceimage.Key & "() As System.Drawing.Bitmap")
                sb.AppendLine("    Get")
                sb.AppendLine("      Dim obj As Object = ResourceManager.GetObject(""" & resourceimage.Key & """, resourceCulture)")
                sb.AppendLine("      Return CType(obj, System.Drawing.Bitmap)")
                sb.AppendLine("    End Get")
                sb.AppendLine("  End Property")
                sb.AppendLine()
            Next
            sb.AppendLine("  Friend ReadOnly Property EMReel() As System.IO.UnmanagedMemoryStream")
            sb.AppendLine("    Get")
            sb.AppendLine("      Return ResourceManager.GetStream(""EMReel"", resourceCulture)")
            sb.AppendLine("    End Get")
            sb.AppendLine("  End Property")
        End If
        Return sb.ToString()
    End Function
    Private Sub ResResourceImagesCopy()
        If Backglass.currentData.IsResourceFileNeeded Then
            For Each resourceimage As KeyValuePair(Of String, Image) In Backglass.currentData.ResourceImages
                resourceimage.Value.Save(resourceimage.Key & ".jpg")
            Next
        End If
    End Sub
    Private Sub ResResourceSoundsCopy()
        If Backglass.currentData.IsResourceFileNeeded Then
            Dim wavFile(My.Resources.EMReel.Length - 1) As Byte
            My.Resources.EMReel.Read(wavFile, 0, UBound(wavFile) + 1)
            IO.File.WriteAllBytes("EMReel.wav", wavFile)
        End If
    End Sub

    Private Function Image2Base64(ByVal sortedBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo), ByVal IsDMD As Boolean) As String
        ' some inits
        Dim sb As StringBuilder = New StringBuilder()
        Dim illumination As Illumination.Create = Nothing
        Dim imageBackground As Image = Nothing
        Dim imageOnBackground As Image = Nothing
        Dim bitmapBackground As Bitmap = Nothing
        Dim imageIlluminated As Image = Nothing
        If IsDMD Then
            illumination = New Illumination.Create()
            imageBackground = Backglass.currentTabPage.IlluminatedDMDImageOnlyWithAlwaysOnLights()
            bitmapBackground = CType(imageBackground, Bitmap)
        Else
            If Backglass.currentData.IsExternalIlluminationImageSelected Then
                imageBackground = Backglass.currentData.Image()
                imageIlluminated = Backglass.currentData.FirstSelectedExternalIlluminationImage()
            Else
                illumination = New Illumination.Create()
                imageBackground = Backglass.currentTabPage.IlluminatedImageOnlyWithAlwaysOnLights()
                bitmapBackground = CType(imageBackground, Bitmap)
                imageOnBackground = Backglass.currentTabPage.IlluminatedImageOnlyWithOnLights()
            End If
        End If
        ' add main background pic
        If IsDMD Then
            sb.AppendLine("  <data name=""$this.BackgroundImage"" type=""System.Drawing.Bitmap, System.Drawing"" mimetype=""application/x-microsoft.net.object.bytearray.base64"">")
            sb.AppendLine("    <value>")
            sb.AppendLine("    " & ImageToBase64(imageBackground))
            sb.AppendLine("    </value>")
            sb.AppendLine("  </data>")
        Else
            Dim extension As String = ".png"
            If Not String.IsNullOrEmpty(Backglass.currentData.ImageFileName) Then extension = IO.Path.GetExtension(Backglass.currentData.ImageFileName)
            imageBackground.Save("Resources\BackgroundOff" & extension)
            If imageOnBackground IsNot Nothing Then
                imageOnBackground.Save("Resources\BackgroundOn" & extension)
            End If
        End If
        ' add all picture box images
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedBulbs
            With bulb.Value
                Dim name As String = String.Empty
                name = "PictureBox" & .ID.ToString("D3")
                sb.AppendLine("  <data name=""" & name & ".BackgroundImage"" type=""System.Drawing.Bitmap, System.Drawing"" mimetype=""application/x-microsoft.net.object.bytearray.base64"">")
                sb.AppendLine("    <value>")
                If Not IsDMD AndAlso Backglass.currentData.IsExternalIlluminationImageSelected Then
                    sb.AppendLine("    " & ImageToBase64(imageIlluminated.PartFromImage(New Rectangle(.LocationX, .SizeX))))
                Else
                    If .IsImageSnippit Then
                        If .Image IsNot Nothing Then
                            sb.AppendLine("    " & ImageToBase64(.Image))
                        End If
                    Else
                        Dim font As Font = Nothing
                        If Not String.IsNullOrEmpty(.Text) AndAlso Not String.IsNullOrEmpty(.FontName) Then
                            font = New Font(.FontName, .FontSize, .FontStyle)
                        End If
                        ' Enhanced 2.7.4: runtime resources must be generated in the same
                        ' full backglass coordinate system used by the exported controls.
                        ' .Location/.Size are designer-preview coordinates and can be scaled;
                        ' .LocationX/.SizeX are the actual backglass coordinates. Using the
                        ' preview rectangle here caused shifted/cropped light fragments when
                        ' the generated backglass ran. Also preserve all glow and mask options
                        ' so runtime output matches the designer preview.
                        Dim runtimeRect As New Rectangle(.LocationX, .SizeX)
                        sb.AppendLine("    " & ImageToBase64(illumination.CreateOverlayImage(bitmapBackground, runtimeRect, runtimeRect, .Intensity, .LightColor, .DodgeColor, .DrawnText(), font, .TextAlignment, .IlluMode, .GlowSoftness, .GlowFalloff, .GlowIntensity, .SelectionMaskData, .SelectionFeather, .GlobalMaskLayerExplicit AndAlso Not .InFrontOfGlobalMask, .FlasherStyle, .FlasherSaturation, .FlasherHighlightProtection, .FlasherDarkAreaLift, .FlasherHotspotX, .FlasherHotspotY, .LightDiffusion, .LightTemperature, .UsesArtworkPixelRenderer, .ArtworkContrast, .MaskRadius, .MaskSmartRadius, .MaskSmooth, .MaskFeather, .MaskContrast, .MaskShiftEdge, .FlasherRadialSpikes, .LightRotationAngle, .SeparateLightLayer, .TextShape())))
                        If font IsNot Nothing Then font.Dispose()
                    End If
                End If
                sb.AppendLine("    </value>")
                sb.AppendLine("  </data>")
            End With
        Next
        ' finished
        Return sb.ToString()
    End Function
    Private Function PictureBox2DesignerCode1(ByVal securedname As String,
                                              ByVal sortedScores1 As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                              ByVal sortedScores2 As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                              ByVal sortedBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo)) As String
        Dim sb As StringBuilder = New StringBuilder()
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedBulbs
            With bulb.Value
                Dim name As String = "Me.PictureBox" & .ID.ToString("D3")
                sb.AppendLine(name & " = New " & securedname & ".B2SPictureBox()")
            End With
        Next
        For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In sortedScores1
            With score.Value
                Dim index As Integer = GetMatchingScoreIndex(.ID, sortedScores1, sortedScores2)
                For J As Integer = 1 To .Digits
                    If IsReelImageRendered(.ReelType) Then
                        If Backglass.currentData.UseDream7LEDs Then
                            Dim name As String = "Me.LEDDisplay" & .ID.ToString("D2")
                            sb.AppendLine(name & " = New " & securedname & ".Dream7Display()")
                            Exit For
                        Else
                            Dim name As String = "Me.LEDBox" & index.ToString("D3")
                            sb.AppendLine(name & " = New " & securedname & ".B2SLEDBox()")
                        End If
                    Else
                        Dim name As String = "Me.ReelBox" & index.ToString("D3")
                        sb.AppendLine(name & " = New " & securedname & ".B2SReelBox()")
                    End If
                    index += 1
                Next
            End With
        Next
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedBulbs
            With bulb.Value
                Dim name As String = "Me.PictureBox" & .ID.ToString("D3")
                sb.AppendLine("CType(" & name & ", System.ComponentModel.ISupportInitialize).BeginInit()")
            End With
        Next
        For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In sortedScores1
            With score.Value
                Dim index As Integer = GetMatchingScoreIndex(.ID, sortedScores1, sortedScores2)
                For J As Integer = 1 To .Digits
                    If IsReelImageRendered(.ReelType) Then
                        If Backglass.currentData.UseDream7LEDs Then
                            Exit For
                        Else
                            Dim name As String = "Me.LEDBox" & index.ToString("D3")
                            sb.AppendLine("CType(" & name & ", System.ComponentModel.ISupportInitialize).BeginInit()")
                        End If
                    Else
                        Dim name As String = "Me.ReelBox" & index.ToString("D3")
                        sb.AppendLine("CType(" & name & ", System.ComponentModel.ISupportInitialize).BeginInit()")
                    End If
                    index += 1
                Next
            End With
        Next
        Return sb.ToString()
    End Function
    Private Function PictureBox2DesignerCode2(ByVal securedname As String,
                                              ByVal sortedScores1 As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                              ByVal sortedScores2 As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                              ByVal sortedBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo)) As String
        Dim sb As StringBuilder = New StringBuilder()
        Dim tabindex As Integer = 0
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedBulbs
            With bulb.Value
                If Backglass.currentData.IsExternalIlluminationImageSelected Then
                    Dim name As String = "Me.PictureBox" & .ID.ToString("D3")
                    sb.AppendLine("'")
                    sb.Append("'")
                    sb.AppendLine(name.Substring(3))
                    sb.AppendLine("'")
                    sb.AppendLine(name & ".Name = """ & name.Substring(3) & """")
                    sb.AppendLine(name & ".GroupName = """ & .Name & """")
                    sb.AppendLine(name & ".Location = New System.Drawing.Point(" & .LocationX.X.ToString() & ", " & .LocationX.Y.ToString() & ")")
                    sb.AppendLine(name & ".Size = New System.Drawing.Size(" & .SizeX.Width.ToString() & ", " & .SizeX.Height.ToString() & ")")
                    sb.AppendLine(name & ".BackgroundImage = CType(Resources.GetObject(""" & name.Substring(3) & ".BackgroundImage""), System.Drawing.Image)")
                    'sb.AppendLine(name & ".BackgroundImageLayout = System.Windows.Forms.ImageLayout.Stretch")
                    sb.AppendLine(name & ".Margin = New System.Windows.Forms.Padding(0)")
                    'sb.AppendLine(name & ".SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage")
                    sb.AppendLine(name & ".RomID = " & .RomID.ToString())
                    sb.AppendLine(name & ".RomIDType = B2SPictureBox.eRomIDType." & Choose(.RomIDType + 1, "NotUsed", "Lamp", "Solenoid", "GIString"))
                    sb.AppendLine(name & ".RomInverted = " & If(.RomInverted, "True", "False"))
                    sb.AppendLine(name & ".TabIndex = " & tabindex.ToString())
                    sb.AppendLine(name & ".TabStop = False")
                    sb.AppendLine(name & ".Visible = False") ' & If(.InitialState = 1, "True", "False"))
                Else
                    Dim name As String = "Me.PictureBox" & .ID.ToString("D3")
                    sb.AppendLine("'")
                    sb.Append("'")
                    sb.AppendLine(name.Substring(3))
                    sb.AppendLine("'")
                    sb.AppendLine(name & ".Name = """ & name.Substring(3) & """")
                    sb.AppendLine(name & ".GroupName = """ & .Name & """")
                    sb.AppendLine(name & ".Location = New System.Drawing.Point(" & .LocationX.X.ToString() & ", " & .LocationX.Y.ToString() & ")")
                    sb.AppendLine(name & ".Size = New System.Drawing.Size(" & .SizeX.Width.ToString() & ", " & .SizeX.Height.ToString() & ")")
                    sb.AppendLine(name & ".BackgroundImage = CType(Resources.GetObject(""" & name.Substring(3) & ".BackgroundImage""), System.Drawing.Image)")
                    sb.AppendLine(name & ".BackColor = System.Drawing.Color.Transparent")
                    If Not String.IsNullOrEmpty(.FontName) AndAlso Not String.IsNullOrEmpty(.Text) Then
                        sb.AppendLine(name & ".Font = New System.Drawing.Font(""" & .FontName & """, " & Math.Round(.FontSize) & "!, " & FontStyle2String(.FontStyle) & ", System.Drawing.GraphicsUnit.Point, CType(0, Byte))") ' System.Drawing.FontStyle.Bold
                        sb.AppendLine(name & ".Text = """ & .Text.Replace(vbCrLf, """ & vbCrLf & """) & """")
                    End If
                    sb.AppendLine(name & ".Intensity = " & .Intensity.ToString())
                    sb.AppendLine(name & ".InitialState = " & .InitialState.ToString())
                    sb.AppendLine(name & ".RomID = " & .RomID.ToString())
                    sb.AppendLine(name & ".RomIDType = B2SPictureBox.eRomIDType." & Choose(.RomIDType + 1, "NotUsed", "Lamp", "Solenoid", "GIString"))
                    sb.AppendLine(name & ".RomInverted = " & If(.RomInverted, "True", "False"))
                    sb.AppendLine(name & ".TabIndex = " & tabindex.ToString())
                    sb.AppendLine(name & ".TabStop = False")
                    sb.AppendLine(name & ".Visible = False") '& If(.InitialState = 1, "True", "False"))
                End If
            End With
            tabindex += 1
        Next
        For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In sortedScores1
            With score.Value
                Dim color As Color = .ReelColor
                If color = Nothing Then color = Drawing.Color.OrangeRed
                Dim index As Integer = GetMatchingScoreIndex(.ID, sortedScores1, sortedScores2)
                Dim width As Integer = CInt((.SizeX.Width - (.Digits - 1) * .Spacing) / .Digits)
                For J As Integer = 1 To .Digits
                    Dim x As Integer = .LocationX.X + ((J - 1) * (width + .Spacing))
                    If IsReelImageRendered(score.Value.ReelType) Then
                        If Backglass.currentData.UseDream7LEDs Then
                            Dim name As String = "Me.LEDDisplay" & score.Value.ID.ToString("D2")
                            sb.AppendLine("'")
                            sb.Append("'")
                            sb.AppendLine(name.Substring(3))
                            sb.AppendLine("'")
                            sb.AppendLine(name & ".Name = """ & name.Substring(3) & """")
                            sb.AppendLine(name & ".Location = New System.Drawing.Point(" & .LocationX.X.ToString() & ", " & .LocationX.Y.ToString() & ")")
                            sb.AppendLine(name & ".Size = New System.Drawing.Size(" & .SizeX.Width.ToString() & ", " & .SizeX.Height.ToString() & ")")
                            sb.AppendLine(name & ".BackColor = System.Drawing.Color.FromArgb(CType(CType(15, Byte), Integer), CType(CType(15, Byte), Integer), CType(CType(15, Byte), Integer))")
                            sb.AppendLine(name & ".LightColor = System.Drawing.Color.FromArgb(CType(CType(" & color.R.ToString() & ", Byte), Integer), CType(CType(" & color.G.ToString() & ", Byte), Integer), CType(CType(" & color.B.ToString() & ", Byte), Integer))")
                            sb.AppendLine(name & ".OffColor = System.Drawing.Color.FromArgb(CType(CType(15, Byte), Integer), CType(CType(15, Byte), Integer), CType(CType(15, Byte), Integer))")
                            sb.AppendLine(name & ".Angle = 0.0!")
                            sb.AppendLine(name & ".Digits = " & .Digits.ToString())
                            sb.AppendLine(name & ".ScaleFactor = 0.5!")
                            sb.AppendLine(name & ".ScaleMode = ScaleMode.Stretch")
                            sb.AppendLine(name & ".Shear = 0." & CInt(Backglass.currentData.D7Shear * 10).ToString() & "!")
                            sb.AppendLine(name & ".Spacing = " & (.Spacing * 6).ToString() & ".0!")
                            sb.AppendLine(name & ".TabIndex = " & tabindex.ToString())
                            sb.AppendLine(name & ".Text = Nothing")
                            sb.AppendLine(name & ".Type = SegmentNumberType." & GetDream7LEDType(.ReelType.Substring(11)))
                            Exit For
                        Else
                            Dim name As String = "Me.LEDBox" & index.ToString("D3")
                            sb.AppendLine("'")
                            sb.Append("'")
                            sb.AppendLine(name.Substring(3))
                            sb.AppendLine("'")
                            sb.AppendLine(name & ".Name = """ & name.Substring(3) & """")
                            sb.AppendLine(name & ".Location = New System.Drawing.Point(" & x.ToString() & ", " & .LocationX.Y.ToString() & ")")
                            sb.AppendLine(name & ".Size = New System.Drawing.Size(" & width.ToString() & ", " & .SizeX.Height.ToString() & ")")
                            sb.AppendLine(name & ".BackColor = System.Drawing.Color.FromArgb(CType(CType(15, Byte), Integer), CType(CType(15, Byte), Integer), CType(CType(15, Byte), Integer))")
                            sb.AppendLine(name & ".BackgroundImage = CType(Resources.GetObject(""" & name.Substring(3) & ".BackgroundImage""), System.Drawing.Image)")
                            sb.AppendLine(name & ".LitLEDSegmentColor = System.Drawing.Color.FromArgb(CType(CType(" & color.R.ToString() & ", Byte), Integer), CType(CType(" & color.G.ToString() & ", Byte), Integer), CType(CType(" & color.B.ToString() & ", Byte), Integer))")
                            sb.AppendLine(name & ".DarkLEDSegmentColor = System.Drawing.Color.FromArgb(CType(CType(15, Byte), Integer), CType(CType(15, Byte), Integer), CType(CType(15, Byte), Integer))")
                            sb.AppendLine(name & ".Margin = New System.Windows.Forms.Padding(0)")
                            sb.AppendLine(name & ".ID = " & index.ToString())
                            sb.AppendLine(name & ".LEDType = B2SLED.eLEDType.LED" & .ReelType.Substring(11))
                            sb.AppendLine(name & ".TabIndex = " & tabindex.ToString())
                            sb.AppendLine(name & ".TabStop = False")
                            sb.AppendLine(name & ".Visible = True")
                        End If
                    Else
                        Dim name As String = "Me.ReelBox" & index.ToString("D3")
                        sb.AppendLine("'")
                        sb.Append("'")
                        sb.AppendLine(name.Substring(3))
                        sb.AppendLine("'")
                        sb.AppendLine(name & ".Name = """ & name.Substring(3) & """")
                        sb.AppendLine(name & ".Location = New System.Drawing.Point(" & x.ToString() & ", " & .LocationX.Y.ToString() & ")")
                        sb.AppendLine(name & ".Size = New System.Drawing.Size(" & width.ToString() & ", " & .SizeX.Height.ToString() & ")")
                        sb.AppendLine(name & ".BackColor = System.Drawing.Color.White")
                        sb.AppendLine(name & ".BackgroundImage = Global." & securedname & ".My.Resources.Resources." & .ReelType)
                        sb.AppendLine(name & ".BackgroundImageLayout = System.Windows.Forms.ImageLayout.Stretch")
                        sb.AppendLine(name & ".ImeMode = System.Windows.Forms.ImeMode.NoControl")
                        sb.AppendLine(name & ".Margin = New System.Windows.Forms.Padding(0)")
                        sb.AppendLine(name & ".ID = " & index.ToString())
                        sb.AppendLine(name & ".TabIndex = " & tabindex.ToString())
                        sb.AppendLine(name & ".TabStop = False")
                        sb.AppendLine(name & ".Visible = True")
                    End If
                    tabindex += 1
                    index += 1
                Next
            End With
        Next
        Return sb.ToString()
    End Function
    Private Function PictureBox2DesignerCode3(ByVal securedname As String,
                                              ByVal sortedScores1 As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                              ByVal sortedScores2 As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                              ByVal sortedBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo)) As String
        Dim sb As StringBuilder = New StringBuilder()
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedBulbs
            With bulb.Value
                Dim name As String = "Me.PictureBox" & .ID.ToString("D3")
                sb.AppendLine("Me.Controls.Add(" & name & ")")
            End With
        Next
        For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In sortedScores1
            With score.Value
                Dim index As Integer = GetMatchingScoreIndex(.ID, sortedScores1, sortedScores2)
                For J As Integer = 1 To .Digits
                    If IsReelImageRendered(.ReelType) Then
                        If Backglass.currentData.UseDream7LEDs Then
                            Dim name As String = "Me.LEDDisplay" & .ID.ToString("D2")
                            sb.AppendLine("Me.Controls.Add(" & name & ")")
                            Exit For
                        Else
                            Dim name As String = "Me.LEDBox" & index.ToString("D3")
                            sb.AppendLine("Me.Controls.Add(" & name & ")")
                        End If
                    Else
                        Dim name As String = "Me.ReelBox" & index.ToString("D3")
                        sb.AppendLine("Me.Controls.Add(" & name & ")")
                    End If
                    index += 1
                Next
            End With
        Next
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedBulbs
            With bulb.Value
                Dim name As String = "Me.PictureBox" & .ID.ToString("D3")
                sb.AppendLine("CType(" & name & ", System.ComponentModel.ISupportInitialize).EndInit()")
            End With
        Next
        For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In sortedScores1
            With score.Value
                Dim index As Integer = GetMatchingScoreIndex(.ID, sortedScores1, sortedScores2)
                For J As Integer = 1 To .Digits
                    If IsReelImageRendered(.ReelType) Then
                        If Backglass.currentData.UseDream7LEDs Then
                            Exit For
                        Else
                            Dim name As String = "Me.LEDBox" & index.ToString("D3")
                            sb.AppendLine("CType(" & name & ", System.ComponentModel.ISupportInitialize).EndInit()")
                        End If
                    Else
                        Dim name As String = "Me.ReelBox" & index.ToString("D3")
                        sb.AppendLine("CType(" & name & ", System.ComponentModel.ISupportInitialize).EndInit()")
                    End If
                    index += 1
                Next
            End With
        Next
        Return sb.ToString()
    End Function
    Private Function PictureBox2DesignerCode4(ByVal securedname As String,
                                              ByVal sortedScores1 As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                              ByVal sortedScores2 As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                              ByVal sortedBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo)) As String
        Dim sb As StringBuilder = New StringBuilder()
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedBulbs
            With bulb.Value
                Dim name As String = "PictureBox" & .ID.ToString("D3")
                sb.AppendLine("Friend WithEvents " & name & " As " & securedname & ".B2SPictureBox")
            End With
        Next
        For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In sortedScores1
            With score.Value
                Dim index As Integer = GetMatchingScoreIndex(.ID, sortedScores1, sortedScores2)
                For J As Integer = 1 To .Digits
                    If IsReelImageRendered(.ReelType) Then
                        If Backglass.currentData.UseDream7LEDs Then
                            Dim name As String = "LEDDisplay" & .ID.ToString("D2")
                            sb.AppendLine("Friend WithEvents " & name & " As " & securedname & ".Dream7Display")
                            Exit For
                        Else
                            Dim name As String = "LEDBox" & index.ToString("D3")
                            sb.AppendLine("Friend WithEvents " & name & " As " & securedname & ".B2SLEDBox")
                        End If
                    Else
                        Dim name As String = "ReelBox" & index.ToString("D3")
                        sb.AppendLine("Friend WithEvents " & name & " As " & securedname & ".B2SReelBox")
                    End If
                    index += 1
                Next
            End With
        Next
        Return sb.ToString()
    End Function
    Private Function PictureBox2DesignerCode5(ByVal securedname As String, ByVal IsDMD As Boolean) As String
        Return "Global." & securedname & ".My.Resources.Resources." & If(IsDMD, "DMD", "") & "BackgroundOff"
    End Function

    Private Function GetMatchingScoreIndex(ByVal id As Integer,
                                           ByVal sortedScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                           ByVal sortedDMDScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo)) As Integer
        Dim ret As Integer = 1
        For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In sortedScores
            If score.Value.ID < id Then ret += score.Value.Digits
            If score.Value.ID = id AndAlso score.Value.B2SStartDigit > 0 Then ret = score.Value.B2SStartDigit : Exit For
        Next
        For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In sortedDMDScores
            If score.Value.ID < id Then ret += score.Value.Digits
            If score.Value.ID = id AndAlso score.Value.B2SStartDigit > 0 Then ret = score.Value.B2SStartDigit : Exit For
        Next
        Return ret
    End Function

    Private Function IsScoreIndexExisting(ByVal digit As Integer,
                                          ByVal sortedScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo),
                                          ByVal sortedDMDScores As Generic.SortedList(Of Integer, ReelAndLED.ScoreInfo)) As Boolean
        Dim ret As Boolean = False
        For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In sortedScores
            If score.Value.B2SStartDigit <= digit AndAlso score.Value.B2SStartDigit + score.Value.Digits - 1 >= digit Then ret = True : Exit For
        Next
        For Each score As KeyValuePair(Of Integer, ReelAndLED.ScoreInfo) In sortedDMDScores
            If score.Value.B2SStartDigit <= digit AndAlso score.Value.B2SStartDigit + score.Value.Digits - 1 >= digit Then ret = True : Exit For
        Next
        Return ret
    End Function
    Private Function IsBulbIndexExisting(ByVal bulbid As Integer,
                                         ByVal sortedBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo),
                                         ByVal sortedDMDBulbs As Generic.SortedList(Of Integer, Illumination.BulbInfo))
        Dim ret As Boolean = False
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedBulbs
            If bulb.Value.B2SID = bulbid Then ret = True : Exit For
        Next
        For Each bulb As KeyValuePair(Of Integer, Illumination.BulbInfo) In sortedDMDBulbs
            If bulb.Value.B2SID = bulbid Then ret = True : Exit For
        Next
        Return ret
    End Function

    Private Function FontStyle2String(ByVal style As FontStyle) As String
        Dim ret As String = String.Empty
        If style = 0 Then
            ret = "System.Drawing.FontStyle.Regular"
        Else
            If (style And FontStyle.Bold) <> 0 Then
                ret = "System.Drawing.FontStyle.Bold"
            End If
            If (style And FontStyle.Italic) <> 0 Then
                ret = If(Not String.IsNullOrEmpty(ret), " Or ", "") & "System.Drawing.FontStyle.Italic"
            End If
            If (style And FontStyle.Underline) <> 0 Then
                ret = If(Not String.IsNullOrEmpty(ret), " Or ", "") & "System.Drawing.FontStyle.Underline"
            End If
            If (style And FontStyle.Strikeout) <> 0 Then
                ret = If(Not String.IsNullOrEmpty(ret), " Or ", "") & "System.Drawing.FontStyle.Strikeout"
            End If
        End If
        Return ret
    End Function

    Private Function BuildRuntimeVisualZOrders(ByVal bulbs As Generic.IEnumerable(Of Illumination.BulbInfo),
                                               ByVal scores As Generic.IEnumerable(Of ReelAndLED.ScoreInfo)) As Generic.Dictionary(Of Object, Integer)
        Dim result As New Generic.Dictionary(Of Object, Integer)()
        Dim ordered As New Generic.List(Of Object)()
        If bulbs IsNot Nothing Then
            For Each bulb As Illumination.BulbInfo In bulbs
                If bulb IsNot Nothing Then ordered.Add(bulb)
            Next
        End If
        If scores IsNot Nothing Then
            For Each score As ReelAndLED.ScoreInfo In scores
                If score IsNot Nothing Then ordered.Add(score)
            Next
        End If
        ordered.Sort(Function(left As Object, right As Object)
                         Dim leftOrder As Integer = If(TypeOf left Is Illumination.BulbInfo,
                                                       DirectCast(left, Illumination.BulbInfo).LayerOrder,
                                                       DirectCast(left, ReelAndLED.ScoreInfo).LayerOrder)
                         Dim rightOrder As Integer = If(TypeOf right Is Illumination.BulbInfo,
                                                        DirectCast(right, Illumination.BulbInfo).LayerOrder,
                                                        DirectCast(right, ReelAndLED.ScoreInfo).LayerOrder)
                         Return rightOrder.CompareTo(leftOrder)
                     End Function)
        For index As Integer = 0 To ordered.Count - 1
            result(ordered(index)) = index + 1
        Next
        Return result
    End Function

    Private Function HasCompleteDesignerBulbStackOrder(ByVal designerXML As Xml.XmlDocument) As Boolean
        If designerXML Is Nothing Then Return False
        Dim nodes As Xml.XmlNodeList = designerXML.SelectNodes("B2SBackglassData/Illumination/Bulb")
        If nodes Is Nothing OrElse nodes.Count = 0 Then Return True

        Dim backglassOrders As New Generic.HashSet(Of Integer)()
        Dim dmdOrders As New Generic.HashSet(Of Integer)()
        For Each node As Xml.XmlElement In nodes
            If node.Attributes("DesignerStackOrder") Is Nothing Then Return False
            Dim order As Integer
            If Not Integer.TryParse(node.Attributes("DesignerStackOrder").InnerText, order) OrElse order < 0 Then Return False
            Dim orders As Generic.HashSet(Of Integer) = If(node.Attributes("Parent") IsNot Nothing AndAlso
                                                            node.Attributes("Parent").InnerText.Equals("DMD", StringComparison.OrdinalIgnoreCase),
                                                            dmdOrders,
                                                            backglassOrders)
            If Not orders.Add(order) Then Return False
        Next
        Return True
    End Function

    Private Sub RestoreBulbStackFromRuntimeData(ByVal data As Backglass.Data,
                                                 ByVal runtimeRoot As Xml.XmlElement)
        If data Is Nothing OrElse runtimeRoot Is Nothing Then Return
        RestoreBulbStackFromRuntimeData(data.Bulbs, runtimeRoot, eParentForm.Backglass)
        RestoreBulbStackFromRuntimeData(data.DMDBulbs, runtimeRoot, eParentForm.DMD)
    End Sub

    Private Sub RestoreBulbStackFromRuntimeData(ByVal bulbs As Generic.List(Of Illumination.BulbInfo),
                                                 ByVal runtimeRoot As Xml.XmlElement,
                                                 ByVal parent As eParentForm)
        If bulbs Is Nothing OrElse bulbs.Count < 2 Then Return

        Dim runtimeRanks As New Generic.Dictionary(Of Integer, Integer)()
        For Each node As Xml.XmlElement In runtimeRoot.SelectNodes("Illumination/Bulb")
            If node.Attributes("B2SProAutomaticRotationFrame") IsNot Nothing Then Continue For
            Dim isDmd As Boolean = node.Attributes("Parent") IsNot Nothing AndAlso
                                   node.Attributes("Parent").InnerText.Equals("DMD", StringComparison.OrdinalIgnoreCase)
            If isDmd <> (parent = eParentForm.DMD) Then Continue For
            ' DesignerZOrder proves that ZOrder is the translated unique runtime
            ' rank, rather than an unmodified legacy layer value.
            If node.Attributes("DesignerZOrder") Is Nothing OrElse
               node.Attributes("ID") Is Nothing OrElse
               node.Attributes("ZOrder") Is Nothing Then Return

            Dim id As Integer
            Dim rank As Integer
            If Not Integer.TryParse(node.Attributes("ID").InnerText, id) OrElse
               Not Integer.TryParse(node.Attributes("ZOrder").InnerText, rank) OrElse
               rank <= 0 OrElse runtimeRanks.ContainsKey(id) Then Return
            runtimeRanks.Add(id, rank)
        Next

        If runtimeRanks.Count <> bulbs.Count Then Return
        Dim uniqueRanks As New Generic.HashSet(Of Integer)()
        For Each bulb As Illumination.BulbInfo In bulbs
            Dim rank As Integer
            If bulb Is Nothing OrElse Not runtimeRanks.TryGetValue(bulb.ID, rank) OrElse
               Not uniqueRanks.Add(rank) Then Return
        Next

        ' Collection index is the tie-break for equal editable Z values. Runtime
        ' ranks increase from back to front, so descending rank restores index 0
        ' as the frontmost tied object without changing any saved Z number.
        bulbs.Sort(Function(left As Illumination.BulbInfo, right As Illumination.BulbInfo)
                       Return runtimeRanks(right.ID).CompareTo(runtimeRanks(left.ID))
                   End Function)
    End Sub

    Private Sub AppendBlinkAnimation(ByVal xml As Xml.XmlDocument,
                                     ByVal animationsNode As Xml.XmlElement,
                                     ByVal bulb As Illumination.BulbInfo)
        If bulb Is Nothing OrElse bulb.IsImageSnippit OrElse bulb.IlluMode = Illumination.eIlluMode.Flasher OrElse Not bulb.BlinkEnabled Then Return

        Dim animationNode As Xml.XmlElement = xml.CreateElement("Animation")
        animationsNode.AppendChild(animationNode)
        animationNode.SetAttribute("Name", "__B2SPro_Blink_" & If(bulb.ParentForm = eParentForm.DMD, "DMD_", "BG_") & bulb.ID.ToString())
        animationNode.SetAttribute("Parent", If(bulb.ParentForm = eParentForm.DMD, "DMD", "Backglass"))
        animationNode.SetAttribute("DualMode", CInt(bulb.DualMode).ToString())
        animationNode.SetAttribute("Interval", Math.Max(1, Math.Min(60000, bulb.BlinkInterval)).ToString())
        animationNode.SetAttribute("Loops", "0")

        Dim idJoin As String = String.Empty
        If Backglass.currentData.CommType = eCommType.B2S AndAlso bulb.B2SID > 0 Then
            idJoin = bulb.B2SID.ToString()
        ElseIf Backglass.currentData.CommType = eCommType.Rom AndAlso bulb.RomID > 0 AndAlso bulb.RomIDType <> eRomIDType.NotUsed Then
            Dim prefix As String = If(bulb.RomIDType = eRomIDType.Switch, "w", If(bulb.RomIDType = eRomIDType.Solenoid, "s", If(bulb.RomIDType = eRomIDType.GIString, "g", "l")))
            idJoin = If(bulb.RomInverted, "i", String.Empty) & prefix & bulb.RomID.ToString()
        End If

        animationNode.SetAttribute("IDJoin", idJoin)
        animationNode.SetAttribute("StartAnimationAtBackglassStartup", If(String.IsNullOrEmpty(idJoin), "1", "0"))
        ' Preserve the light until the first blink step. Forcing the involved
        ' light off here can leave a one-step looping animation permanently dark
        ' in the DirectB2S runtime even though the designer preview is correct.
        animationNode.SetAttribute("LightsStateAtAnimationStart", CInt(Animation.AnimationHeader.eLightsStateAtAnimationStart.NoChange).ToString())
        animationNode.SetAttribute("LightsStateAtAnimationEnd", CInt(Animation.AnimationHeader.eLightsStateAtAnimationEnd.InvolvedLightsOff).ToString())
        animationNode.SetAttribute("AnimationStopBehaviour", CInt(Animation.AnimationHeader.eAnimationStopBehaviour.StopImmediatelly).ToString())
        animationNode.SetAttribute("LockInvolvedLamps", "0")
        animationNode.SetAttribute("HideScoreDisplays", "0")
        ' A standard B2S picture box cannot illuminate through an opaque sibling
        ' while physically behind it. Keep rotation frames at their saved Z rank,
        ' then bring the translucent light overlay forward for its complete ON
        ' phase. Its transmitted alpha is reduced by the renderer so the snippet
        ' texture remains visible and reads as back-lighting, not a white patch.
        animationNode.SetAttribute("BringToFront", "1")

        Dim stepNode As Xml.XmlElement = xml.CreateElement("AnimationStep")
        animationNode.AppendChild(stepNode)
        Dim runtimeName As String = BlinkRuntimeLightName(bulb.ParentForm, bulb.ID)
        stepNode.SetAttribute("Step", "1")
        stepNode.SetAttribute("On", runtimeName)
        stepNode.SetAttribute("WaitLoopsAfterOn", "1")
        stepNode.SetAttribute("Off", runtimeName)
        stepNode.SetAttribute("WaitLoopsAfterOff", "1")
    End Sub

    Private Function BlinkRuntimeLightName(ByVal parentForm As eParentForm, ByVal bulbID As Integer) As String
        Return "__B2SPro_BlinkLight_" & If(parentForm = eParentForm.DMD, "DMD_", "BG_") & bulbID.ToString()
    End Function

    Private Function CreateRuntimeSizedRotationSource(ByVal source As Image, ByVal width As Integer, ByVal height As Integer) As Image
        Dim resized As New Bitmap(Math.Max(1, width), Math.Max(1, height), Imaging.PixelFormat.Format32bppArgb)
        Using graphics As Graphics = Graphics.FromImage(resized)
            graphics.PageUnit = GraphicsUnit.Pixel
            graphics.CompositingMode = CompositingMode.SourceCopy
            graphics.CompositingQuality = CompositingQuality.HighQuality
            graphics.SmoothingMode = SmoothingMode.HighQuality
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality
            graphics.Clear(Color.Transparent)
            graphics.DrawImage(source, New Rectangle(0, 0, resized.Width, resized.Height))
        End Using
        Return resized
    End Function

    Private Shared Function ReadPivotSingle(ByVal node As Xml.XmlNode, ByVal name As String, ByVal defaultValue As Single, ByVal minimum As Single, ByVal maximum As Single) As Single
        If node.Attributes(name) Is Nothing Then Return defaultValue
        Dim value As Single
        If Not Single.TryParse(node.Attributes(name).InnerText, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, value) Then Return defaultValue
        Return Math.Max(minimum, Math.Min(maximum, value))
    End Function

    Private Shared Function ReadPivotInteger(ByVal node As Xml.XmlNode, ByVal name As String, ByVal defaultValue As Integer, ByVal minimum As Integer, ByVal maximum As Integer) As Integer
        If node.Attributes(name) Is Nothing Then Return defaultValue
        Dim value As Integer
        If Not Integer.TryParse(node.Attributes(name).InnerText, value) Then Return defaultValue
        Return Math.Max(minimum, Math.Min(maximum, value))
    End Function

    Private Shared Function SerializeMotionPathPoints(ByVal points As IEnumerable(Of PointF)) As String
        Dim values As New List(Of String)()
        For Each point As PointF In points
            values.Add(point.X.ToString("R", Globalization.CultureInfo.InvariantCulture) & "," &
                       point.Y.ToString("R", Globalization.CultureInfo.InvariantCulture))
        Next
        Return String.Join(";", values.ToArray())
    End Function

    Private Shared Function ParseMotionPathPoints(ByVal value As String) As List(Of PointF)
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

    Private Shared Function SerializePhysicsBoundaries(ByVal paths As IEnumerable(Of List(Of PointF))) As String
        Dim values As New List(Of String)()
        For Each path As List(Of PointF) In paths
            If path IsNot Nothing AndAlso path.Count >= 2 Then values.Add(SerializeMotionPathPoints(path))
        Next
        Return String.Join("|", values.ToArray())
    End Function

    Private Shared Function ParsePhysicsBoundaries(ByVal value As String) As List(Of List(Of PointF))
        Dim paths As New List(Of List(Of PointF))()
        If String.IsNullOrWhiteSpace(value) Then Return paths
        For Each encoded As String In value.Split("|"c)
            Dim path As List(Of PointF) = ParseMotionPathPoints(encoded)
            If path.Count >= 2 Then paths.Add(path)
        Next
        Return paths
    End Function

    Private Shared Function SerializePhysicsBoundarySegmentBounces(ByVal paths As IList(Of List(Of PointF)),
                                                                    ByVal segmentBounces As IList(Of List(Of Single))) As String
        Dim encodedPaths As New List(Of String)()
        For pathIndex As Integer = 0 To paths.Count - 1
            Dim path As List(Of PointF) = paths(pathIndex)
            If path Is Nothing OrElse path.Count < 2 Then Continue For
            Dim encodedSegments As New List(Of String)()
            Dim saved As List(Of Single) = If(pathIndex < segmentBounces.Count, segmentBounces(pathIndex), Nothing)
            For segmentIndex As Integer = 0 To path.Count - 2
                Dim value As Single = If(saved IsNot Nothing AndAlso segmentIndex < saved.Count, saved(segmentIndex), -1.0F)
                encodedSegments.Add(Math.Max(-1.0F, Math.Min(3.0F, value)).ToString("R", Globalization.CultureInfo.InvariantCulture))
            Next
            encodedPaths.Add(String.Join(",", encodedSegments.ToArray()))
        Next
        Return String.Join("|", encodedPaths.ToArray())
    End Function

    Private Shared Function ParsePhysicsBoundarySegmentBounces(ByVal value As String) As List(Of List(Of Single))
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

    Private Shared Function SerializePhysicsObstacles(ByVal obstacles As IEnumerable(Of RectangleF)) As String
        Return String.Join("|", obstacles.Where(Function(item) item.Width > 0 AndAlso item.Height > 0).
                           Select(Function(item) String.Join(",", {item.X.ToString("R", Globalization.CultureInfo.InvariantCulture),
                                                                  item.Y.ToString("R", Globalization.CultureInfo.InvariantCulture),
                                                                  item.Width.ToString("R", Globalization.CultureInfo.InvariantCulture),
                                                                  item.Height.ToString("R", Globalization.CultureInfo.InvariantCulture)})).ToArray())
    End Function

    Private Shared Function ParsePhysicsObstacles(ByVal value As String) As List(Of RectangleF)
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

    Private Shared Function SerializePhysicsSwitchZones(ByVal zones As IList(Of RectangleF), ByVal switchIDs As IList(Of Integer)) As String
        Dim encoded As New List(Of String)()
        For index As Integer = 0 To zones.Count - 1
            Dim item As RectangleF = zones(index)
            If item.Width <= 0 OrElse item.Height <= 0 Then Continue For
            Dim switchID As Integer = If(index < switchIDs.Count, switchIDs(index), 1)
            encoded.Add(String.Join(",", {item.X.ToString("R", Globalization.CultureInfo.InvariantCulture), item.Y.ToString("R", Globalization.CultureInfo.InvariantCulture), item.Width.ToString("R", Globalization.CultureInfo.InvariantCulture), item.Height.ToString("R", Globalization.CultureInfo.InvariantCulture), Math.Max(0, Math.Min(255, switchID)).ToString(Globalization.CultureInfo.InvariantCulture)}))
        Next
        Return String.Join("|", encoded.ToArray())
    End Function

    Private Shared Sub ParsePhysicsSwitchZones(ByVal value As String, ByVal zones As IList(Of RectangleF), ByVal switchIDs As IList(Of Integer))
        If String.IsNullOrWhiteSpace(value) Then Return
        For Each item As String In value.Split("|"c)
            Dim parts As String() = item.Split(","c)
            Dim x, y, width, height As Single
            Dim switchID As Integer
            If parts.Length = 5 AndAlso Single.TryParse(parts(0), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, x) AndAlso Single.TryParse(parts(1), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, y) AndAlso Single.TryParse(parts(2), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, width) AndAlso Single.TryParse(parts(3), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, height) AndAlso Integer.TryParse(parts(4), switchID) AndAlso width > 0 AndAlso height > 0 Then
                zones.Add(New RectangleF(x, y, width, height))
                switchIDs.Add(Math.Max(0, Math.Min(255, switchID)))
            End If
        Next
    End Sub

    Private Shared Function SerializePhysicsSwitchStrings(ByVal zoneCount As Integer, ByVal values As IList(Of String)) As String
        Dim encoded As New List(Of String)()
        For index As Integer = 0 To zoneCount - 1
            encoded.Add(If(index < values.Count, If(values(index), String.Empty).Replace("|", "_"), String.Empty))
        Next
        Return String.Join("|", encoded.ToArray())
    End Function

    Private Shared Function ParsePhysicsSwitchStrings(ByVal value As String) As List(Of String)
        Return New List(Of String)(If(value, String.Empty).Split(New Char() {"|"c}, StringSplitOptions.None))
    End Function

    Private Shared Function SerializePhysicsSwitchLightTimes(ByVal zoneCount As Integer, ByVal times As IList(Of Integer)) As String
        Dim encoded As New List(Of String)()
        For index As Integer = 0 To zoneCount - 1
            encoded.Add(Math.Max(50, Math.Min(600000, If(index < times.Count, times(index), 1000))).ToString(Globalization.CultureInfo.InvariantCulture))
        Next
        Return String.Join("|", encoded.ToArray())
    End Function

    Private Shared Function ParsePhysicsSwitchLightTimes(ByVal value As String) As List(Of Integer)
        Dim result As New List(Of Integer)()
        For Each item As String In If(value, String.Empty).Split(New Char() {"|"c}, StringSplitOptions.None)
            Dim time As Integer
            result.Add(If(Integer.TryParse(item, Globalization.NumberStyles.Integer, Globalization.CultureInfo.InvariantCulture, time),
                          Math.Max(50, Math.Min(600000, time)), 1000))
        Next
        Return result
    End Function

    Private Shared Function SerializePhysicsSwitchVolumes(ByVal zoneCount As Integer, ByVal volumes As IList(Of Integer)) As String
        Dim encoded As New List(Of String)()
        For index As Integer = 0 To zoneCount - 1
            encoded.Add(Math.Max(0, Math.Min(200, If(index < volumes.Count, volumes(index), 100))).ToString(Globalization.CultureInfo.InvariantCulture))
        Next
        Return String.Join("|", encoded.ToArray())
    End Function

    Private Shared Function ParsePhysicsSwitchVolumes(ByVal value As String) As List(Of Integer)
        Dim result As New List(Of Integer)()
        For Each item As String In If(value, String.Empty).Split(New Char() {"|"c}, StringSplitOptions.None)
            Dim volume As Integer
            result.Add(If(Integer.TryParse(item, Globalization.NumberStyles.Integer, Globalization.CultureInfo.InvariantCulture, volume),
                          Math.Max(0, Math.Min(200, volume)), 100))
        Next
        Return result
    End Function

    Private Shared Function SerializePhysicsSwitchAngles(ByVal zoneCount As Integer, ByVal angles As IList(Of Single)) As String
        Dim encoded As New List(Of String)()
        For index As Integer = 0 To zoneCount - 1
            Dim angle As Single = If(index < angles.Count, NormalizeSwitchAngle(angles(index)), 0.0F)
            encoded.Add(angle.ToString("R", Globalization.CultureInfo.InvariantCulture))
        Next
        Return String.Join("|", encoded.ToArray())
    End Function

    Private Shared Sub ParsePhysicsSwitchAngles(ByVal value As String, ByVal angles As IList(Of Single))
        If String.IsNullOrWhiteSpace(value) Then Return
        For Each item As String In value.Split("|"c)
            Dim angle As Single
            angles.Add(If(Single.TryParse(item, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, angle),
                          NormalizeSwitchAngle(angle), 0.0F))
        Next
    End Sub

    Private Shared Function NormalizeSwitchAngle(ByVal angle As Single) As Single
        Dim normalized As Single = angle Mod 360.0F
        If normalized > 180.0F Then normalized -= 360.0F
        If normalized <= -180.0F Then normalized += 360.0F
        Return normalized
    End Function

    Private Function CreateAutomaticRotationCanvas(ByVal source As Image) As Image
        Dim isSquare As Boolean = (Math.Abs(source.Width - source.Height) <= 1)
        Dim diagonal As Double = Math.Sqrt(CDbl(source.Width) * source.Width + CDbl(source.Height) * source.Height)
        ' Rotating wheel snippets are normally circular artwork on an already
        ' square transparent canvas. Preserve that canvas and its placement.
        ' Rectangular artwork still needs a diagonal-sized square so its corners
        ' remain visible throughout a revolution.
        Dim side As Integer = If(isSquare,
                                 Math.Max(source.Width, source.Height),
                                 Math.Max(1, CInt(Math.Ceiling(diagonal)) + 4))
        Dim canvas As New Bitmap(side, side, Imaging.PixelFormat.Format32bppArgb)
        Using graphics As Graphics = Graphics.FromImage(canvas)
            graphics.PageUnit = GraphicsUnit.Pixel
            graphics.CompositingMode = CompositingMode.SourceCopy
            graphics.CompositingQuality = CompositingQuality.HighQuality
            graphics.SmoothingMode = SmoothingMode.HighQuality
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality
            graphics.Clear(Color.Transparent)
            graphics.DrawImage(source,
                               CSng((side - source.Width) / 2.0R),
                               CSng((side - source.Height) / 2.0R),
                               source.Width,
                               source.Height)
        End Using
        Return canvas
    End Function

    Private Function CreateDynamicFrontLightField(ByVal bulb As Illumination.BulbInfo,
                                                   ByVal imageInfo As Illumination.Lights.ImageInfo,
                                                   ByVal canvasImage As Image) As Bitmap
        If bulb Is Nothing OrElse imageInfo Is Nothing OrElse imageInfo.Image Is Nothing OrElse canvasImage Is Nothing Then Return Nothing
        Dim rect As New Rectangle(bulb.Location, bulb.Size)
        Dim rectX As New Rectangle(bulb.LocationX, bulb.SizeX)
        If bulb.GlowSpread > 0 AndAlso rect.Width > 0 AndAlso rect.Height > 0 Then
            Dim scaleX As Double = If(rect.Width > 0, rectX.Width / CDbl(rect.Width), 1.0)
            Dim scaleY As Double = If(rect.Height > 0, rectX.Height / CDbl(rect.Height), 1.0)
            rect.Inflate(bulb.GlowSpread, bulb.GlowSpread)
            rectX.Inflate(CInt(Math.Round(bulb.GlowSpread * scaleX)),
                          CInt(Math.Round(bulb.GlowSpread * scaleY)))
        End If
        rectX = Illumination.Create.RotatedLightBounds(rectX, bulb.LightRotationAngle)
        rectX.Intersect(New Rectangle(Point.Empty, canvasImage.Size))
        If rectX.Width <= 0 OrElse rectX.Height <= 0 Then Return Nothing

        ' The collected runtime image is authoritative for the final clipped bounds.
        ' It was generated by the same light pass immediately before this export.
        rectX = imageInfo.Rectangle
        If rectX.Width <= 0 OrElse rectX.Height <= 0 Then Return Nothing

        Dim lightFieldRenderer As New Illumination.Create()
        Return lightFieldRenderer.CreateDynamicFrontLightField(
            rect, rectX,
            bulb.GlowSoftness, bulb.GlowFalloff, bulb.GlowIntensity,
            bulb.SelectionMaskData, bulb.SelectionFeather,
            bulb.GlobalMaskLayerExplicit AndAlso Not bulb.InFrontOfGlobalMask,
            bulb.LightDiffusion,
            bulb.MaskRadius, bulb.MaskSmooth, bulb.MaskFeather,
            bulb.MaskContrast, bulb.MaskShiftEdge, bulb.FlasherRadialSpikes,
            bulb.LightRotationAngle)
    End Function

#End Region


End Class
