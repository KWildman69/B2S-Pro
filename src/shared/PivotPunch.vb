Imports System

' B2S Pro "Leads" for a chain of attached pivots (an arm, a leg, a tail: any number of joints).
' The end piece's leading point (its green reference point) travels in a straight line from its
' home position to a target and back; every joint in the chain turns to follow it.
' Shared by the Designer (Test Lead preview) and the Server (runtime) so the chain moves the same
' way in both. Nothing here is used unless an end piece has PivotPunch="1", so existing and
' legacy files are unaffected.
Public NotInheritable Class PivotPunchMath
    Private Sub New()
    End Sub

    ' links(i) = piece i as drawn (authored pixels): from its hinge to the next piece's hinge, and for
    ' the last piece from its hinge to the leading point. The first hinge is the fixed root (origin).
    ' restAngles(i) = each piece's own Rest/down angle (on top of the piece before it).
    ' Returns each piece's own angle in ownAngles (degrees), for the leading point moved from its home
    ' position toward the target by progress 0..1.
    Public Shared Function SolveChain(ByVal linkX As Double(), ByVal linkY As Double(), ByVal restAngles As Double(),
                                      ByVal targetX As Double, ByVal targetY As Double, ByVal progress As Double,
                                      ByVal ownAngles As Double()) As Boolean
        Dim n As Integer = linkX.Length
        If n < 1 OrElse linkY.Length <> n OrElse restAngles.Length <> n OrElse ownAngles.Length <> n Then Return False
        Dim lengths(n - 1) As Double, drawnDirection(n - 1) As Double, restAbsolute(n - 1) As Double
        Dim total As Double = 0.0R
        For i As Integer = 0 To n - 1
            lengths(i) = Math.Sqrt(linkX(i) * linkX(i) + linkY(i) * linkY(i))
            If lengths(i) < 0.5R Then Return False
            drawnDirection(i) = Math.Atan2(linkY(i), linkX(i))
            restAbsolute(i) = If(i = 0, 0.0R, restAbsolute(i - 1)) + restAngles(i) * Math.PI / 180.0R
            total += lengths(i)
        Next
        ' Home pose: every piece at its Rest/down angle.
        Dim px(n) As Double, py(n) As Double
        For i As Integer = 0 To n - 1
            Dim a As Double = drawnDirection(i) + restAbsolute(i)
            px(i + 1) = px(i) + lengths(i) * Math.Cos(a) : py(i + 1) = py(i) + lengths(i) * Math.Sin(a)
        Next
        If progress <= 0.0R Then
            For i As Integer = 0 To n - 1 : ownAngles(i) = restAngles(i) : Next
            Return True
        End If
        Dim homeX As Double = px(n), homeY As Double = py(n)
        ' Walked from the home pose toward the goal in small steps, each starting from the last pose,
        ' so the chain moves smoothly and the same progress always gives the same pose.
        Dim steps As Integer = Math.Max(1, CInt(Math.Ceiling(progress * 64.0R)))
        For stepIndex As Integer = 1 To steps
            Dim stepProgress As Double = progress * stepIndex / steps
            Dim goalX As Double = homeX + (targetX - homeX) * stepProgress, goalY As Double = homeY + (targetY - homeY) * stepProgress
            Dim goalDistance As Double = Math.Sqrt(goalX * goalX + goalY * goalY)
            If goalDistance >= total Then
                ' Out of reach: the whole chain points straight at the goal.
                Dim towardX As Double = goalX / Math.Max(0.0001R, goalDistance), towardY As Double = goalY / Math.Max(0.0001R, goalDistance)
                For i As Integer = 0 To n - 1
                    px(i + 1) = px(i) + lengths(i) * towardX : py(i + 1) = py(i) + lengths(i) * towardY
                Next
                Continue For
            End If
            ' FABRIK from the previous step's pose.
            For iteration As Integer = 1 To 64
                px(n) = goalX : py(n) = goalY
                For i As Integer = n - 1 To 0 Step -1
                    PlaceAlong(px, py, i, i + 1, lengths(i))
                Next
                px(0) = 0.0R : py(0) = 0.0R
                For i As Integer = 0 To n - 1
                    PlaceAlong(px, py, i + 1, i, lengths(i))
                Next
                Dim missX As Double = px(n) - goalX, missY As Double = py(n) - goalY
                If missX * missX + missY * missY < 0.000001R Then Exit For
            Next
        Next
        Dim previous As Double = 0.0R
        For i As Integer = 0 To n - 1
            Dim absolute As Double = Math.Atan2(py(i + 1) - py(i), px(i + 1) - px(i)) - drawnDirection(i)
            absolute = NearestTurn(absolute * 180.0R / Math.PI, restAbsolute(i) * 180.0R / Math.PI)
            ownAngles(i) = absolute - previous
            previous = absolute
        Next
        Return True
    End Function

    ' Moves point "moving" to lie lengthValue away from point "anchor", toward where it was.
    Private Shared Sub PlaceAlong(ByVal px As Double(), ByVal py As Double(), ByVal moving As Integer, ByVal anchor As Integer, ByVal lengthValue As Double)
        Dim dx As Double = px(moving) - px(anchor), dy As Double = py(moving) - py(anchor)
        Dim distance As Double = Math.Sqrt(dx * dx + dy * dy)
        If distance < 0.000001R Then dx = 1.0R : dy = 0.0R : distance = 1.0R
        px(moving) = px(anchor) + dx / distance * lengthValue
        py(moving) = py(anchor) + dy / distance * lengthValue
    End Sub

    ' The pivot swing's timing (B2SPictureBox pivot animation: smoothstep over the swing time).
    Public Shared Function SwingProgress(ByVal fraction As Double) As Double
        Dim t As Double = Math.Max(0.0R, Math.Min(1.0R, fraction))
        Return t * t * (3.0R - 2.0R * t)
    End Function

    ' Bounce after a knocked-down physics pivot returns to rest. Forward: one swing past the rest angle
    ' (away from the knock) lasting 'timeMs'. Back: the Path Animation landing bounce (quick hops toward
    ' the knock), first hop = 'back' degrees, lasting 3 x timeMs. Either can be 0. timeMs 80 = the original speed.
    Public Const DefaultBounceTime As Integer = 80
    Public Shared Function ReturnBounceTime(ByVal back As Single, ByVal forward As Single, ByVal timeMs As Integer) As Double
        Dim t As Double = Math.Max(20, Math.Min(2000, timeMs))
        Return If(forward > 0.0F, t, 0.0R) + If(back > 0.0F, 3.0R * t, 0.0R)
    End Function
    Public Shared Function ReturnBounceOffset(ByVal ms As Double, ByVal knockAngle As Single, ByVal restAngle As Single,
                                              ByVal back As Single, ByVal forward As Single, ByVal timeMs As Integer) As Single
        If ms < 0.0R Then Return 0.0F
        Dim t As Double = Math.Max(20, Math.Min(2000, timeMs))
        Dim direction As Double = If(knockAngle >= restAngle, 1.0R, -1.0R)
        If forward > 0.0F Then
            If ms < t Then Return CSng(-direction * forward * Math.Sin(Math.PI * ms / t))
            ms -= t
        End If
        If back <= 0.0F OrElse ms >= 3.0R * t Then Return 0.0F
        ' Same hops as Path Animation at 80 ms, stretched to this time. 0.5606 = the first hop's peak of exp(-u/60)*|sin(pi*u/80)|.
        Dim u As Double = ms * 80.0R / t
        Return CSng(direction * back / 0.5606R * Math.Exp(-u / 60.0R) * Math.Abs(Math.Sin(Math.PI * u / 80.0R)))
    End Function
    Private Shared Function NearestTurn(ByVal angle As Double, ByVal near As Double) As Double
        While angle - near > 180.0R : angle -= 360.0R : End While
        While angle - near < -180.0R : angle += 360.0R : End While
        Return angle
    End Function
End Class
