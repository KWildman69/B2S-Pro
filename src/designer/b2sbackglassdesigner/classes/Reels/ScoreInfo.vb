Namespace ReelAndLED

    Public Class ScoreInfo

        Inherits InfoBase

        Public ReelType As String = String.Empty
        Public KeepDigitAspect As Boolean = False
        ' Zero preserves the original proportional-fit behavior. A positive
        ' value is the rendered width of one digit; its height follows the
        ' score box so top/bottom resizing stretches only vertically.
        Public ReelDigitWidth As Integer = 0
        Public ReelColor As Color = Nothing
        Public Digits As Integer = 0
        Public Spacing As Integer = 0
        Public DisplayState As eScoreDisplayState = eScoreDisplayState.Visible

        ' Clockwise rotation in degrees around the center of the score window.
        Public RotationAngle As Single = 0.0F

        ' Horizontal depth turn. -1.0 turns left, 0 is straight on, +1.0 turns right.
        Public PerspectiveDepth As Single = 0.0F

        ' Independent vertical perspective at the left and right ends.
        ' 1.0 keeps the original height; smaller/larger values compress/stretch it.
        Public PerspectiveLeftScale As Single = 1.0F
        Public PerspectiveRightScale As Single = 1.0F

        ' Shared visual layer used by reels/LEDs, snippets and lights.
        ' Higher values are painted in front of lower values.
        Public ZOrder As Integer = 1000000
        ' Exact front-to-back position in the unified visual deck.  This is
        ' independent of the editable Z value so dragging a layer never has to
        ' rewrite the user's authored Z number.
        Public LayerOrder As Integer = -1
        Public B2SStartDigit As Integer = 0
        Public B2SScoreType As eB2SScoreType = eB2SScoreType.NotUsed
        Public B2SPlayerNo As eB2SPlayerNo = eB2SPlayerNo.NotUsed

        Public ReelIlluLocation As eReelIlluminationLocation = eReelIlluminationLocation.Off
        Public ReelIlluB2SID As Integer = 0
        Public ReelIlluB2SIDType As eB2SIDType = eB2SIDType.NotUsed
        Public ReelIlluB2SValue As Integer = 0
        Public ReelIlluIntensity As Integer = 1

        ' Optional B2S Pro mechanical-reel treatment. Disabled is the exact
        ' legacy path, so existing projects and directB2S files are unchanged.
        Public Reel3DEnabled As Boolean = False
        Public Reel3DBrightness As Integer = 100
        Public Reel3DTemperature As Integer = 4000
        Public Reel3DDepth As Integer = 100
        Public Reel3DGlass As Integer = 55
        ' Reel style: 0 Classic (the original 3D look), 1 Realistic (drum,
        ' neighbouring numbers, window shadow), 2 Behind glass (ReelGlass
        ' settings). Files without it are Classic.
        Public Reel3DStyle As Integer = 0
        Public Reel3DCurve As Integer = 100
        Public Reel3DShadow As Integer = 100
        ' Glass: 0 the original reflection lines, 1 soft wide, 2 soft streaks.
        Public Reel3DGlassStyle As Integer = 0
        ' Reel dividers: a black line between the digits (width in design pixels).
        ' Off is the previous look; files without it are unchanged.
        Public Reel3DDividers As Boolean = False
        Public Reel3DDividerWidth As Integer = ReelDivider.DefaultWidth
        ' Reel glass sliders (the Reel Glass Lab), used by every reel style.
        ' Neutral changes nothing; Behind glass files without them use the lab defaults.
        Public BehindGlass As ReelBehindGlass.Settings = ReelBehindGlass.Settings.Neutral()
        ' B2S Pro "Digits only": no reel paper or 3D drum, only the numbers over
        ' the artwork (ReelDigitsOnly). Off is the previous look; files without it are unchanged.
        Public DigitsOnly As Boolean = False
        ' Digits only number colour (ReelDigitsColor). Color.Empty = the picture's own ink.
        Public DigitsColor As Color = Color.Empty


        Public PerfectScaleWidthFix As Boolean = False

        Public Sub CopyCreationSettingsFrom(ByVal source As ScoreInfo)
            If source Is Nothing Then Return

            Size = source.Size
            ReelType = source.ReelType
            KeepDigitAspect = source.KeepDigitAspect
            ReelDigitWidth = source.ReelDigitWidth
            ReelColor = source.ReelColor
            Digits = source.Digits
            Spacing = source.Spacing
            DisplayState = source.DisplayState

            RotationAngle = source.RotationAngle
            PerspectiveDepth = source.PerspectiveDepth
            PerspectiveLeftScale = source.PerspectiveLeftScale
            PerspectiveRightScale = source.PerspectiveRightScale

            B2SScoreType = source.B2SScoreType

            ReelIlluLocation = source.ReelIlluLocation
            ReelIlluB2SID = source.ReelIlluB2SID
            ReelIlluB2SIDType = source.ReelIlluB2SIDType
            ReelIlluB2SValue = source.ReelIlluB2SValue
            ReelIlluIntensity = source.ReelIlluIntensity

            CopyReel3DSettingsFrom(source)
            PerfectScaleWidthFix = source.PerfectScaleWidthFix

            ' ID, player/start-digit routing, location, parent and Z layer are
            ' assigned by the normal Add Reel path. Render dimensions are
            ' derived for the new frame instead of sharing the source cache.
        End Sub

        Public Sub CopyReel3DSettingsFrom(ByVal source As ScoreInfo)
            If source Is Nothing Then Return

            Reel3DEnabled = source.Reel3DEnabled
            Reel3DBrightness = source.Reel3DBrightness
            Reel3DTemperature = source.Reel3DTemperature
            Reel3DDepth = source.Reel3DDepth
            Reel3DGlass = source.Reel3DGlass
            Reel3DStyle = source.Reel3DStyle
            Reel3DCurve = source.Reel3DCurve
            Reel3DShadow = source.Reel3DShadow
            Reel3DGlassStyle = source.Reel3DGlassStyle
            Reel3DDividers = source.Reel3DDividers
            Reel3DDividerWidth = source.Reel3DDividerWidth
            BehindGlass = If(source.BehindGlass Is Nothing, ReelBehindGlass.Settings.Neutral(), source.BehindGlass.Clone())
            DigitsOnly = source.DigitsOnly
            DigitsColor = source.DigitsColor
        End Sub

        ' The 3D look is not drawn on a Digits only reel (its settings are kept).
        Public ReadOnly Property Reel3DShown As Boolean
            Get
                Return Reel3DEnabled AndAlso Not DigitsOnly
            End Get
        End Property

        ' property for internal use

        Friend numbered As Boolean = False

    End Class

End Namespace
