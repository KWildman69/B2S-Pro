Imports System.Drawing

Public NotInheritable Class ReelImageSizing
    Public Shared Function FittedContentSize(source As Image, target As Size) As Size
        If source Is Nothing OrElse target.Width <= 0 OrElse target.Height <= 0 Then Return Size.Empty
        Dim scale As Double = Math.Min(target.Width / CDbl(source.Width), target.Height / CDbl(source.Height))
        Return New Size(Math.Max(1, CInt(Math.Round(source.Width * scale))),
                        Math.Max(1, CInt(Math.Round(source.Height * scale))))
    End Function

    Public Shared Function Fit(source As Image, target As Size) As Bitmap
        If source Is Nothing OrElse target.Width <= 0 OrElse target.Height <= 0 Then Return Nothing
        Dim result As New Bitmap(target.Width, target.Height, Imaging.PixelFormat.Format32bppArgb)
        Dim contentSize As Size = FittedContentSize(source, target)
        Using g As Graphics = Graphics.FromImage(result)
            Dim background As Color = Color.Transparent
            If TypeOf source Is Bitmap Then background = DirectCast(source, Bitmap).GetPixel(0, 0)
            g.Clear(background)
            g.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic
            g.DrawImage(source, New RectangleF((target.Width - contentSize.Width) / 2.0F,
                                                (target.Height - contentSize.Height) / 2.0F,
                                                contentSize.Width,
                                                contentSize.Height),
                              New RectangleF(0, 0, source.Width, source.Height), GraphicsUnit.Pixel)
        End Using
        Return result
    End Function

    ' B2S Pro "Digits only" reels (ReelDigitsOnly): the white paper of a digit
    ' picture becomes see-through and the ink keeps its colour, so only the
    ' number shows over the artwork behind it. Drawn over white, the result
    ' looks exactly like the original picture.
    ' With a number colour (ReelDigitsColor), the ink takes that colour and
    ' keeps its see-through amount; Color.Empty keeps the picture's own ink.
    Public Shared Function SeeThroughDigit(source As Image, Optional numberColor As Color = Nothing) As Bitmap
        If source Is Nothing OrElse source.Width <= 0 OrElse source.Height <= 0 Then Return Nothing
        Dim result As New Bitmap(source.Width, source.Height, Imaging.PixelFormat.Format32bppArgb)
        Using g As Graphics = Graphics.FromImage(result)
            g.CompositingMode = Drawing2D.CompositingMode.SourceCopy
            g.DrawImage(source, New Rectangle(0, 0, source.Width, source.Height), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel)
        End Using
        Dim data As Imaging.BitmapData = result.LockBits(New Rectangle(0, 0, result.Width, result.Height), Imaging.ImageLockMode.ReadWrite, Imaging.PixelFormat.Format32bppArgb)
        Try
            Dim bytes(data.Stride * result.Height - 1) As Byte
            Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length)
            For y As Integer = 0 To result.Height - 1
                For x As Integer = 0 To result.Width - 1
                    Dim i As Integer = y * data.Stride + x * 4
                    ' Ink = how far the darkest channel is from white (BGRA bytes).
                    Dim ink As Integer = Math.Max(255 - bytes(i), Math.Max(255 - bytes(i + 1), 255 - bytes(i + 2)))
                    If ink = 0 Then
                        bytes(i) = 0 : bytes(i + 1) = 0 : bytes(i + 2) = 0 : bytes(i + 3) = 0
                    Else
                        If numberColor.IsEmpty Then
                            For c As Integer = 0 To 2
                                bytes(i + c) = CByte(Math.Max(0, Math.Min(255, CInt(Math.Round(255.0 - (255 - bytes(i + c)) * 255.0 / ink)))))
                            Next
                        Else
                            bytes(i) = numberColor.B : bytes(i + 1) = numberColor.G : bytes(i + 2) = numberColor.R
                        End If
                        bytes(i + 3) = CByte(CInt(Math.Round(bytes(i + 3) * ink / 255.0)))
                    End If
                Next
            Next
            Runtime.InteropServices.Marshal.Copy(bytes, 0, data.Scan0, bytes.Length)
        Finally
            result.UnlockBits(data)
        End Try
        Return result
    End Function

    ' The same, made once per reel picture and kept while the picture lives
    ' (the Server draws the same reel pictures on every paint).
    Private Shared ReadOnly seeThroughCache As New Runtime.CompilerServices.ConditionalWeakTable(Of Image, Generic.Dictionary(Of Integer, Bitmap))()
    Public Shared Function SeeThroughDigitCached(source As Image, Optional numberColor As Color = Nothing) As Image
        If source Is Nothing Then Return Nothing
        SyncLock seeThroughCache
            ' One picture per number colour (Color.Empty.ToArgb() = 0, never a real colour).
            Dim byColor As Generic.Dictionary(Of Integer, Bitmap) = seeThroughCache.GetOrCreateValue(source)
            Dim key As Integer = If(numberColor.IsEmpty, 0, numberColor.ToArgb())
            Dim made As Bitmap = Nothing
            If byColor.TryGetValue(key, made) Then Return made
            made = SeeThroughDigit(source, numberColor)
            If made Is Nothing Then Return source
            byColor.Add(key, made)
            Return made
        End SyncLock
    End Function

    Public Shared Function StretchToWidth(source As Image, target As Size, contentWidth As Integer) As Bitmap
        If source Is Nothing OrElse target.Width <= 0 OrElse target.Height <= 0 Then Return Nothing
        Dim result As New Bitmap(target.Width, target.Height, Imaging.PixelFormat.Format32bppArgb)
        Dim width As Integer = Math.Max(1, Math.Min(target.Width, contentWidth))
        Using g As Graphics = Graphics.FromImage(result)
            Dim background As Color = Color.Transparent
            If TypeOf source Is Bitmap Then background = DirectCast(source, Bitmap).GetPixel(0, 0)
            g.Clear(background)
            g.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic
            g.DrawImage(source, New RectangleF((target.Width - width) / 2.0F, 0.0F, width, target.Height),
                              New RectangleF(0, 0, source.Width, source.Height), GraphicsUnit.Pixel)
        End Using
        Return result
    End Function
End Class
