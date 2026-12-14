Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.Drawing.Text
Imports System.IO

''' <summary>
''' GDI+による告知画像の描画。無料版のテンプレートはポップのみ。
''' 外部素材・有料フォントは使わず、システムの日本語フォントへフォールバックする。
''' レイアウト計算(ComputeLayout)を描画と分離し、selftestが
''' 「文字領域がはみ出していないか」「立ち絵が指定位置・比率か」を
''' 描画と同じ計算値で機械判定できるようにしている。
'''
''' 見た目の方針(v0.1磨き込み):
''' - タイトルは開始サイズを大きくし、行数・幅・高さ(フッターまでの空き)の
'''   3条件で自動フィット。ブロックは空き領域の中央寄りに置いて中央の空白を埋める
''' - 日時バッジ/サブタイトルチップ/フッター(区切り線+ハッシュタグピル)で階層を作る
''' - ポップの装飾(ドットパターン/斜めストライプ/きらめき等)
''' - 立ち絵はシルエット影+縁取り(ステッカー風)で背景になじませる
''' </summary>
Public Module TemplateRenderer

    Private _fontFamily As FontFamily = Nothing

    Public ReadOnly Property JapaneseFontFamily As FontFamily
        Get
            If _fontFamily Is Nothing Then
                Dim candidates = {"Yu Gothic UI", "Yu Gothic", "Meiryo", "MS PGothic", "MS Gothic"}
                Using installed As New InstalledFontCollection()
                    Dim names = installed.Families.Select(Function(f) f.Name).ToList()
                    For Each c In candidates
                        If names.Contains(c) Then
                            _fontFamily = New FontFamily(c)
                            Exit For
                        End If
                    Next
                End Using
                If _fontFamily Is Nothing Then _fontFamily = FontFamily.GenericSansSerif
            End If
            Return _fontFamily
        End Get
    End Property

    Private Function MakeFont(size As Single, Optional bold As Boolean = True) As Font
        Return New Font(JapaneseFontFamily, Math.Max(8.0F, size),
                        If(bold, FontStyle.Bold, FontStyle.Regular), GraphicsUnit.Pixel)
    End Function


    ' ---------------- 絵文字フォールバック ----------------

    Private _emojiFontFamily As FontFamily = Nothing
    Private _emojiFontChecked As Boolean = False

    ''' <summary>
    ''' 絵文字用フォント(Segoe UI Emoji等)。日本語フォントに無い絵文字が
    ''' 豆腐(四角枠)にならないよう、絵文字の区間だけこのフォントで描く。
    ''' 見つからなければNothing(その場合は日本語フォントで描く)。
    ''' </summary>
    Public ReadOnly Property EmojiFontFamily As FontFamily
        Get
            If Not _emojiFontChecked Then
                _emojiFontChecked = True
                Dim candidates = {"Segoe UI Emoji", "Noto Color Emoji", "Segoe UI Symbol"}
                Using installed As New InstalledFontCollection()
                    Dim names = installed.Families.Select(Function(f) f.Name).ToList()
                    For Each c In candidates
                        If names.Contains(c) Then
                            _emojiFontFamily = New FontFamily(c)
                            Exit For
                        End If
                    Next
                End Using
            End If
            Return _emojiFontFamily
        End Get
    End Property

    Public Structure TextRun
        Public Text As String
        Public IsEmoji As Boolean
    End Structure

    Private Function IsEmojiCodePoint(cp As Integer) As Boolean
        Return cp >= &H1F000 OrElse
               (cp >= &H2600 AndAlso cp <= &H27BF) OrElse
               cp = &HFE0F OrElse cp = &H200D
    End Function

    ''' <summary>文字列を絵文字区間と通常区間に分割する(サロゲートペア対応)。</summary>
    Public Function SplitEmojiRuns(text As String) As List(Of TextRun)
        Dim runs As New List(Of TextRun)
        If String.IsNullOrEmpty(text) Then Return runs
        Dim current As New System.Text.StringBuilder()
        Dim currentEmoji As Boolean = False
        Dim started As Boolean = False
        For Each rune As System.Text.Rune In text.EnumerateRunes()
            Dim isEmoji = IsEmojiCodePoint(rune.Value)
            ' 異体字セレクタとZWJは直前の区間に付ける
            If rune.Value = &HFE0F OrElse rune.Value = &H200D Then isEmoji = currentEmoji
            If started AndAlso isEmoji <> currentEmoji Then
                runs.Add(New TextRun With {.Text = current.ToString(), .IsEmoji = currentEmoji})
                current.Clear()
            End If
            started = True
            currentEmoji = isEmoji
            current.Append(rune.ToString())
        Next
        If current.Length > 0 Then
            runs.Add(New TextRun With {.Text = current.ToString(), .IsEmoji = currentEmoji})
        End If
        Return runs
    End Function

    Private Function SegmentFontFamily(seg As TextRun) As FontFamily
        If seg.IsEmoji AndAlso EmojiFontFamily IsNot Nothing Then Return EmojiFontFamily
        Return JapaneseFontFamily
    End Function

    ''' <summary>絵文字区間を絵文字フォントで測る文字列幅(タイトル計測用)。</summary>
    Public Function MeasureTitleText(g As Graphics, text As String, size As Double) As Double
        Dim total As Double = 0.0
        For Each seg In SplitEmojiRuns(text)
            Using f As New Font(SegmentFontFamily(seg), CSng(Math.Max(8.0, size)),
                                FontStyle.Bold, GraphicsUnit.Pixel)
                total += g.MeasureString(seg.Text, f, Integer.MaxValue,
                                         StringFormat.GenericTypographic).Width
            End Using
        Next
        Return total
    End Function

    ''' <summary>ファイルをロックしない形で画像を読む。壊れている/無い場合はNothing。</summary>
    Public Function LoadImageUnlocked(path As String) As Bitmap
        If String.IsNullOrWhiteSpace(path) OrElse Not File.Exists(path) Then Return Nothing
        Try
            Using fs As New FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
                Using img = Image.FromStream(fs)
                    Return New Bitmap(img)
                End Using
            End Using
        Catch
            Return Nothing
        End Try
    End Function

    Public Sub SavePng(model As AnnounceModel, spec As ImageSizeSpec, path As String)
        Using bmp = Render(model, spec.Width, spec.Height)
            bmp.Save(path, ImageFormat.Png)
        End Using
    End Sub

    Public Function Render(model As AnnounceModel, width As Integer, height As Integer) As Bitmap
        Dim bmp As New Bitmap(width, height, PixelFormat.Format32bppArgb)
        Using g = Graphics.FromImage(bmp)
            g.SmoothingMode = SmoothingMode.AntiAlias
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit
            DrawScene(g, model, width, height)
        End Using
        Return bmp
    End Function

    ' ---------------- フォントサイズの基準(計算と描画で共有) ----------------

    Private Function BadgeFontSize(isLandscape As Boolean, w As Integer, h As Integer) As Single
        Return CSng(If(isLandscape, h * 0.064, w * 0.054))
    End Function

    Private Function SubtitleFontSize(isLandscape As Boolean, w As Integer, h As Integer) As Single
        Return CSng(If(isLandscape, h * 0.054, w * 0.046))
    End Function

    Private Function FooterInfoFontSize(isLandscape As Boolean, w As Integer, h As Integer) As Single
        Return CSng(If(isLandscape, h * 0.047, w * 0.04))
    End Function

    Private Function FooterTagFontSize(isLandscape As Boolean, w As Integer, h As Integer) As Single
        Return CSng(If(isLandscape, h * 0.04, w * 0.034))
    End Function

    ' ---------------- レイアウト計算(描画とテストで共有) ----------------

    Public Structure LayoutInfo
        Public IsLandscape As Boolean
        Public Margin As Single
        Public TextX As Single
        Public TextWidth As Single
        Public BadgeRect As RectangleF
        Public SubtitleY As Single
        Public TitleTop As Single
        Public FooterTop As Single
        Public TachieRect As RectangleF   ' 立ち絵なしの場合はEmpty
        Public StripRect As RectangleF    ' 縦書き帯。無効時はEmpty
    End Structure

    Public Structure TitleLayoutInfo
        Public FontSize As Double
        Public Lines As List(Of String)
        Public LineHeight As Single
        Public BlockRect As RectangleF
        Public MaxLineWidth As Single
    End Structure

    ''' <summary>
    ''' レイアウトを計算する。tachieSize は立ち絵の元画像サイズ(なしならSize.Empty)。
    ''' </summary>
    Public Function ComputeLayout(model As AnnounceModel, w As Integer, h As Integer,
                                  tachieSize As Size) As LayoutInfo
        Dim layout As New LayoutInfo()
        layout.IsLandscape = w > h
        layout.Margin = CSng(w * 0.05)
        Dim hasTachie As Boolean = tachieSize.Width > 0 AndAlso tachieSize.Height > 0
        Dim stripW As Single = If(model.VerticalHeadline, CSng(w * 0.075), 0.0F)
        layout.StripRect = If(model.VerticalHeadline,
                              New RectangleF(w - stripW, 0, stripW, h), RectangleF.Empty)

        layout.TextX = layout.Margin
        If layout.IsLandscape Then
            layout.TextWidth = If(hasTachie, CSng(w * 0.58), w - layout.Margin * 2 - stripW)
        Else
            layout.TextWidth = w - layout.Margin * 2 - stripW
        End If
        ' 立ち絵の配置矩形(右下・比率維持)
        If hasTachie Then
            Dim maxH As Single = If(layout.IsLandscape, CSng(h * 0.96), CSng(h * 0.52))
            Dim maxW As Single = If(layout.IsLandscape, CSng(w * 0.42), CSng(w * 0.62))
            Dim scale As Double = Math.Min(maxW / tachieSize.Width, maxH / tachieSize.Height)
            Dim dw As Single = CSng(tachieSize.Width * scale)
            Dim dh As Single = CSng(tachieSize.Height * scale)
            layout.TachieRect = New RectangleF(w - stripW - dw - CSng(w * 0.015), h - dh, dw, dh)
        Else
            layout.TachieRect = RectangleF.Empty
        End If

        Using dummy As New Bitmap(1, 1)
            Using g = Graphics.FromImage(dummy)
                ' 日時バッジ(左の丸ドット分だけ幅を足す)
                Dim dateText = JapaneseText.FormatDateTimeJa(model.StreamDate, model.StartTimeText)
                Dim badgeSize = BadgeFontSize(layout.IsLandscape, w, h)
                Using f = MakeFont(badgeSize)
                    Dim ts = g.MeasureString(dateText, f)
                    layout.BadgeRect = New RectangleF(
                        layout.TextX, CSng(h * 0.055),
                        ts.Width + badgeSize * 1.95F,
                        ts.Height + badgeSize * 0.52F)
                End Using
                Dim y As Single = layout.BadgeRect.Bottom + CSng(h * 0.03)
                layout.SubtitleY = y
                Dim subtitle = JapaneseText.NormalizeForDisplay(model.Subtitle)
                If subtitle.Length > 0 AndAlso Not model.VerticalHeadline Then
                    ' サブタイトルはチップ(ピル)として描くため、その高さ分を確保する
                    Dim subSize = SubtitleFontSize(layout.IsLandscape, w, h)
                    y += subSize * 1.52F + CSng(h * 0.024)
                End If
                layout.TitleTop = y

                ' フッター(下部情報)の上端。区切り線はこの少し上に引く
                Dim infoSize = FooterInfoFontSize(layout.IsLandscape, w, h)
                Dim tagSize = FooterTagFontSize(layout.IsLandscape, w, h)
                Dim hasInfo = Not String.IsNullOrWhiteSpace(model.StreamerName) OrElse
                              Not String.IsNullOrWhiteSpace(model.Place)
                Dim hasTags = JapaneseText.NormalizeHashtags(model.Hashtags).Length > 0
                Dim footerH As Single = 0.0F
                If hasInfo Then
                    Using f = MakeFont(infoSize)
                        footerH += f.GetHeight(g) * 1.22F
                    End Using
                End If
                If hasTags Then footerH += tagSize * 1.62F
                If footerH <= 0 Then footerH = infoSize * 1.4F
                layout.FooterTop = h - CSng(h * 0.072) - footerH
            End Using
        End Using
        Return layout
    End Function

    ''' <summary>
    ''' タイトルの自動フィット結果(フォントサイズ・行分割・占有矩形)を計算する。
    ''' 開始サイズは大きめに取り、行数上限・テキスト領域幅・フッターまでの高さの
    ''' 3条件を満たすまで縮小する。占有矩形は空き領域の中央寄りに配置する。
    ''' </summary>
    Public Function ComputeTitleLayout(model As AnnounceModel, w As Integer, h As Integer,
                                       layout As LayoutInfo) As TitleLayoutInfo
        Dim title = JapaneseText.NormalizeForDisplay(model.Title)
        If title.Length = 0 Then title = "(タイトル未入力)"
        Dim maxLines As Integer = If(layout.IsLandscape, 3, 4)
        Dim startSize As Double = If(layout.IsLandscape, h * 0.215, w * 0.165)
        Dim minSize As Double = If(layout.IsLandscape, Math.Max(40.0, h * 0.065), Math.Max(44.0, w * 0.055))
        ' フッター区切り線の分を残した、タイトルが使える高さ
        Dim availH As Single = Math.Max(CSng(h * 0.12),
                                        layout.FooterTop - layout.TitleTop - CSng(h * 0.04))

        Using dummy As New Bitmap(1, 1)
            Using g = Graphics.FromImage(dummy)
                Dim measureAt As Func(Of String, Double, Double) =
                    Function(s, size) MeasureTitleText(g, s, size)
                Dim lineHeightAt As Func(Of Double, Single) =
                    Function(size)
                        Using f = MakeFont(CSng(size))
                            Return f.GetHeight(g) * 1.1F
                        End Using
                    End Function
                ' 禁則のぶら下げ(行頭禁則文字が前の行に付く)で1字分はみ出し得るため、
                ' 改行幅はテキスト領域から1字分引いて計算する
                Dim fitSize As Double = startSize
                Dim lines As List(Of String) = Nothing
                While True
                    Dim currentSize = fitSize
                    lines = JapaneseText.WrapBalanced(
                        title, layout.TextWidth - currentSize,
                        Function(s) measureAt(s, currentSize))
                    Dim blockH = lineHeightAt(currentSize) * Math.Min(lines.Count, maxLines)
                    If (lines.Count <= maxLines AndAlso blockH <= availH) OrElse
                       fitSize <= minSize Then Exit While
                    fitSize = Math.Max(minSize, fitSize - Math.Max(2.0, startSize * 0.04))
                End While
                If lines.Count > maxLines Then
                    lines = lines.Take(maxLines).ToList()
                    Dim last = lines(maxLines - 1)
                    While last.Length > 1 AndAlso measureAt(last & "…", fitSize) > layout.TextWidth
                        last = last.Substring(0, last.Length - 1)
                    End While
                    lines(maxLines - 1) = last & "…"
                End If
                Dim info As New TitleLayoutInfo With {
                    .FontSize = fitSize,
                    .Lines = lines
                }
                Using f = MakeFont(CSng(fitSize))
                    info.LineHeight = f.GetHeight(g) * 1.1F
                    info.MaxLineWidth = CSng(lines.Select(
                        Function(s) MeasureTitleText(g, s, fitSize)).DefaultIfEmpty(0).Max())
                End Using
                Dim blockHeight As Single = info.LineHeight * lines.Count
                ' 中央の空白を埋めるため、空き領域のやや上寄り(45%)に置く
                Dim offsetY As Single = Math.Max(0.0F, (availH - blockHeight) * 0.45F)
                info.BlockRect = New RectangleF(layout.TextX, layout.TitleTop + offsetY,
                                                info.MaxLineWidth, blockHeight)
                Return info
            End Using
        End Using
    End Function

    ' ---------------- 色の補助 ----------------

    Private Function Mix(a As Color, b As Color, ratio As Double) As Color
        ' Byte同士の引き算は負値で溢れるため、Integerに広げてから計算する
        Dim r = CInt(CInt(a.R) + (CInt(b.R) - CInt(a.R)) * ratio)
        Dim gg = CInt(CInt(a.G) + (CInt(b.G) - CInt(a.G)) * ratio)
        Dim bb = CInt(CInt(a.B) + (CInt(b.B) - CInt(a.B)) * ratio)
        Return Color.FromArgb(255,
                              Math.Max(0, Math.Min(255, r)),
                              Math.Max(0, Math.Min(255, gg)),
                              Math.Max(0, Math.Min(255, bb)))
    End Function

    Private Function WithAlpha(c As Color, alpha As Integer) As Color
        Return Color.FromArgb(alpha, c.R, c.G, c.B)
    End Function

    Private Structure Palette
        Public BgTop As Color
        Public BgBottom As Color
        Public TitleFill As Color
        Public TitleOutline As Color
        Public TitleOuter As Color     ' 二重縁取りの外側
        Public MainText As Color
        Public SubText As Color
        Public BadgeFill As Color
        Public BadgeText As Color
        Public BadgeDot As Color
        Public Accent As Color
        Public Overlay As Color
        Public Backdrop As Color       ' タイトル背後の帯(透明なら描かない)
        Public ChipFill As Color       ' サブタイトル/ハッシュタグのチップ
        Public ChipText As Color
        Public TachieEdge As Color     ' 立ち絵の縁取り色
    End Structure

    Private Function GetPalette(model As AnnounceModel) As Palette
        Dim theme = model.ThemeColor
        Return New Palette With {
            .BgTop = Mix(theme, Color.White, 0.08),
            .BgBottom = Mix(theme, Color.White, 0.64),
            .TitleFill = Color.White,
            .TitleOutline = Mix(theme, Color.Black, 0.28),
            .TitleOuter = Mix(theme, Color.Black, 0.52),
            .MainText = Mix(theme, Color.Black, 0.48),
            .SubText = Mix(theme, Color.Black, 0.28),
            .BadgeFill = Color.White,
            .BadgeText = Mix(theme, Color.Black, 0.32),
            .BadgeDot = theme,
            .Accent = theme,
            .Overlay = Color.FromArgb(110, 30, 20, 40),
            .Backdrop = Color.FromArgb(66, 255, 255, 255),
            .ChipFill = Color.FromArgb(228, 255, 255, 255),
            .ChipText = Mix(theme, Color.Black, 0.34),
            .TachieEdge = Color.White}
    End Function

    ' ---------------- 描画本体 ----------------

    Private Sub DrawScene(g As Graphics, model As AnnounceModel, w As Integer, h As Integer)
        Dim pal = GetPalette(model)
        DrawBackground(g, model, pal, w, h)
        DrawDecorations(g, pal, w, h)

        Using tachie = LoadImageUnlocked(model.TachieImagePath)
            Dim tachieSize As Size = If(tachie Is Nothing, Size.Empty, tachie.Size)
            Dim layout = ComputeLayout(model, w, h, tachieSize)

            ' タイトル背後の帯は立ち絵より先に描き、立ち絵が手前に来るようにする
            Dim titleLayout = ComputeTitleLayout(model, w, h, layout)
            DrawTitleBackdrop(g, titleLayout, layout, pal, w, h)

            If tachie IsNot Nothing Then
                DrawTachie(g, tachie, layout.TachieRect, pal, w, h)
            End If

            ' 日時バッジ
            Dim dateText = JapaneseText.FormatDateTimeJa(model.StreamDate, model.StartTimeText)
            DrawBadge(g, dateText, layout.BadgeRect,
                      BadgeFontSize(layout.IsLandscape, w, h), pal)

            ' サブタイトル/カテゴリ(チップ)
            Dim subtitle = JapaneseText.NormalizeForDisplay(model.Subtitle)
            If subtitle.Length > 0 AndAlso Not model.VerticalHeadline Then
                DrawSubtitleChip(g, subtitle, layout, pal, w, h)
            End If

            ' タイトル(二重縁取り)
            Dim y As Single = titleLayout.BlockRect.Y
            For Each line In titleLayout.Lines
                DrawTitleLine(g, line, layout.TextX, y, CSng(titleLayout.FontSize), pal)
                y += titleLayout.LineHeight
            Next

            ' 下部情報
            DrawFooter(g, model, pal, layout, w, h)

            ' 縦書き見出し
            If model.VerticalHeadline Then
                Dim vText = If(subtitle.Length > 0, subtitle, "配信告知")
                DrawVerticalHeadline(g, vText, layout.StripRect, pal)
            End If
        End Using
    End Sub

    Private Sub DrawBackground(g As Graphics, model As AnnounceModel, pal As Palette,
                               w As Integer, h As Integer)
        Using bg = LoadImageUnlocked(model.BackgroundImagePath)
            If bg IsNot Nothing Then
                DrawCover(g, bg, w, h)
                Using overlay As New SolidBrush(pal.Overlay)
                    g.FillRectangle(overlay, 0, 0, w, h)
                End Using
                Return
            End If
        End Using
        Using brush As New LinearGradientBrush(
            New Rectangle(0, 0, w, h), pal.BgTop, pal.BgBottom, 35.0F)
            g.FillRectangle(brush, 0, 0, w, h)
        End Using
    End Sub

    Private Sub DrawCover(g As Graphics, img As Image, w As Integer, h As Integer)
        Dim scale As Double = Math.Max(w / img.Width, h / img.Height)
        Dim srcW As Single = CSng(w / scale)
        Dim srcH As Single = CSng(h / scale)
        Dim srcX As Single = CSng((img.Width - srcW) / 2)
        Dim srcY As Single = CSng((img.Height - srcH) / 2)
        g.DrawImage(img, New RectangleF(0, 0, w, h),
                    New RectangleF(srcX, srcY, srcW, srcH), GraphicsUnit.Pixel)
    End Sub

    ' ---------------- 装飾(ポップ) ----------------

    Private Sub DrawDotGrid(g As Graphics, x As Single, y As Single,
                            cols As Integer, rows As Integer,
                            spacing As Single, radius As Single, color As Color)
        Using brush As New SolidBrush(color)
            For r As Integer = 0 To rows - 1
                For c As Integer = 0 To cols - 1
                    Dim cx = x + c * spacing + If(r Mod 2 = 1, spacing / 2, 0.0F)
                    Dim cy = y + r * spacing
                    g.FillEllipse(brush, cx - radius, cy - radius, radius * 2, radius * 2)
                Next
            Next
        End Using
    End Sub

    ''' <summary>4方向に尖るきらめき(スパークル)。</summary>
    Private Sub DrawSparkle(g As Graphics, cx As Single, cy As Single,
                            r As Single, color As Color)
        Dim k As Single = r * 0.22F
        Dim pts = {
            New PointF(cx, cy - r), New PointF(cx + k, cy - k),
            New PointF(cx + r, cy), New PointF(cx + k, cy + k),
            New PointF(cx, cy + r), New PointF(cx - k, cy + k),
            New PointF(cx - r, cy), New PointF(cx - k, cy - k)}
        Using brush As New SolidBrush(color)
            g.FillPolygon(brush, pts)
        End Using
    End Sub

    ''' <summary>左下角の斜めストライプ帯。</summary>
    Private Sub DrawDiagonalStripes(g As Graphics, w As Integer, h As Integer,
                                    colorA As Color, colorB As Color)
        Dim bandH As Single = CSng(h * 0.12)
        Dim stripeW As Single = CSng(w * 0.035)
        For i As Integer = 0 To 5
            Dim x0 As Single = -bandH + i * stripeW * 1.7F
            Dim pts = {
                New PointF(x0, h), New PointF(x0 + bandH, h - bandH),
                New PointF(x0 + bandH + stripeW, h - bandH),
                New PointF(x0 + stripeW, h)}
            Using brush As New SolidBrush(If(i Mod 2 = 0, colorA, colorB))
                g.FillPolygon(brush, pts)
            End Using
        Next
    End Sub

    Private Sub DrawDecorations(g As Graphics, pal As Palette,
                                w As Integer, h As Integer)
            ' 大きな柔らかい円
            Using brush As New SolidBrush(WithAlpha(Color.White, 72))
                g.FillEllipse(brush, CSng(w * 0.7), CSng(-h * 0.2), CSng(w * 0.44), CSng(w * 0.44))
                g.FillEllipse(brush, CSng(-w * 0.1), CSng(h * 0.68), CSng(w * 0.32), CSng(w * 0.32))
                g.FillEllipse(brush, CSng(w * 0.52), CSng(h * 0.84), CSng(w * 0.12), CSng(w * 0.12))
            End Using
            Using brush As New SolidBrush(WithAlpha(pal.Accent, 95))
                g.FillEllipse(brush, CSng(w * 0.885), CSng(h * 0.6), CSng(w * 0.07), CSng(w * 0.07))
                g.FillEllipse(brush, CSng(w * 0.035), CSng(h * 0.07), CSng(w * 0.05), CSng(w * 0.05))
            End Using
            ' ハーフトーンのドット(中央下の空白を埋める)
            DrawDotGrid(g, CSng(w * 0.4), CSng(h * 0.7), 9, 5,
                        CSng(w * 0.03), CSng(Math.Max(2.5, w * 0.0055)),
                        WithAlpha(Color.White, 110))
            DrawDotGrid(g, CSng(w * 0.06), CSng(h * 0.42), 5, 4,
                        CSng(w * 0.03), CSng(Math.Max(2.5, w * 0.0055)),
                        WithAlpha(pal.Accent, 80))
            ' 斜めストライプ+きらめき
            DrawDiagonalStripes(g, w, h, WithAlpha(Color.White, 85),
                                WithAlpha(pal.Accent, 75))
            DrawSparkle(g, CSng(w * 0.62), CSng(h * 0.16), CSng(w * 0.02),
                        WithAlpha(Color.White, 210))
            DrawSparkle(g, CSng(w * 0.56), CSng(h * 0.55), CSng(w * 0.014),
                        WithAlpha(Color.White, 170))
            DrawSparkle(g, CSng(w * 0.08), CSng(h * 0.58), CSng(w * 0.013),
                        WithAlpha(Color.White, 160))
    End Sub

    Private Function RoundedRect(rect As RectangleF, radius As Single) As GraphicsPath
        Dim path As New GraphicsPath()
        Dim d As Single = radius * 2
        path.AddArc(rect.X, rect.Y, d, d, 180, 90)
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90)
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90)
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90)
        path.CloseFigure()
        Return path
    End Function

    ' ---------------- 立ち絵(影+縁取り) ----------------

    ''' <summary>立ち絵のシルエット(単色化)を作る。影と縁取りに使う。</summary>
    Private Function CreateSilhouette(source As Bitmap, destW As Integer, destH As Integer,
                                      color As Color, alphaScale As Single) As Bitmap
        Dim bmp As New Bitmap(Math.Max(1, destW), Math.Max(1, destH),
                              PixelFormat.Format32bppArgb)
        Using g = Graphics.FromImage(bmp)
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            Dim matrix As New ColorMatrix(New Single()() {
                New Single() {0, 0, 0, 0, 0},
                New Single() {0, 0, 0, 0, 0},
                New Single() {0, 0, 0, 0, 0},
                New Single() {color.R / 255.0F, color.G / 255.0F, color.B / 255.0F,
                              alphaScale, 0},
                New Single() {0, 0, 0, 0, 1}})
            Using attrs As New ImageAttributes()
                attrs.SetColorMatrix(matrix)
                g.DrawImage(source, New Rectangle(0, 0, bmp.Width, bmp.Height),
                            0, 0, source.Width, source.Height,
                            GraphicsUnit.Pixel, attrs)
            End Using
        End Using
        Return bmp
    End Function

    Private Sub DrawTachie(g As Graphics, tachie As Bitmap, rect As RectangleF,
                           pal As Palette, w As Integer, h As Integer)
        ' 足元の接地影
        Dim shadowW As Single = rect.Width * 0.88F
        Dim shadowH As Single = CSng(Math.Max(10.0, h * 0.038))
        Using brush As New SolidBrush(Color.FromArgb(64, 0, 0, 0))
            g.FillEllipse(brush, rect.X + (rect.Width - shadowW) / 2,
                          h - shadowH * 0.72F, shadowW, shadowH)
        End Using

        Dim dw As Integer = Math.Max(1, CInt(Math.Round(rect.Width)))
        Dim dh As Integer = Math.Max(1, CInt(Math.Round(rect.Height)))
        ' 落ち影(黒シルエットを右下へずらす)
        Using shadow = CreateSilhouette(tachie, dw, dh, Color.Black, 0.3F)
            g.DrawImage(shadow, rect.X + CSng(w * 0.013), rect.Y + CSng(h * 0.016),
                        rect.Width, rect.Height)
        End Using
        ' 縁取り(色シルエットを8方向へ少しずらして重ねるステッカー風)
        Dim d As Single = CSng(Math.Max(2.0, w * 0.0038))
        Using edge = CreateSilhouette(tachie, dw, dh, pal.TachieEdge, 0.92F)
            For Each offset In {New PointF(-d, 0), New PointF(d, 0),
                                New PointF(0, -d), New PointF(0, d),
                                New PointF(-d, -d), New PointF(d, -d),
                                New PointF(-d, d), New PointF(d, d)}
                g.DrawImage(edge, rect.X + offset.X, rect.Y + offset.Y,
                            rect.Width, rect.Height)
            Next
        End Using
        g.DrawImage(tachie, rect)
    End Sub

    ' ---------------- バッジ/チップ/タイトル/フッター ----------------

    Private Sub DrawBadge(g As Graphics, text As String, rect As RectangleF,
                          fontSize As Single, pal As Palette)
        ' 影
        Dim shadowRect As New RectangleF(rect.X + fontSize * 0.07F,
                                         rect.Y + fontSize * 0.12F,
                                         rect.Width, rect.Height)
        Using path = RoundedRect(shadowRect, shadowRect.Height / 2)
            Using brush As New SolidBrush(Color.FromArgb(70, 0, 0, 0))
                g.FillPath(brush, path)
            End Using
        End Using
        Using path = RoundedRect(rect, rect.Height / 2)
            Using brush As New SolidBrush(pal.BadgeFill)
                g.FillPath(brush, path)
            End Using
        End Using
        ' 左の丸ドット
        Dim dotD As Single = fontSize * 0.42F
        Using brush As New SolidBrush(pal.BadgeDot)
            g.FillEllipse(brush, rect.X + fontSize * 0.48F,
                          rect.Y + (rect.Height - dotD) / 2, dotD, dotD)
        End Using
        Using f = MakeFont(fontSize)
            Using brush As New SolidBrush(pal.BadgeText)
                g.DrawString(text, f, brush,
                             rect.X + fontSize * 1.18F, rect.Y + fontSize * 0.26F)
            End Using
        End Using
    End Sub

    Private Sub DrawSubtitleChip(g As Graphics, subtitle As String,
                                 layout As LayoutInfo, pal As Palette,
                                 w As Integer, h As Integer)
        Dim subSize = SubtitleFontSize(layout.IsLandscape, w, h)
        Dim chipH As Single = subSize * 1.52F
        Using f = MakeFont(subSize)
            Dim text = FitSingleLine(g, subtitle, f, layout.TextWidth - subSize * 1.9F)
            Dim textW As Single = g.MeasureString(text, f).Width
            Dim chipW As Single = textW + subSize * 1.9F
            Dim chip As New RectangleF(layout.TextX, layout.SubtitleY, chipW, chipH)
            Using path = RoundedRect(chip, chipH / 2)
                Using brush As New SolidBrush(pal.ChipFill)
                    g.FillPath(brush, path)
                End Using
                If pal.ChipFill.A < 200 Then
                    Using pen As New Pen(WithAlpha(pal.Accent, 190),
                                         Math.Max(2.0F, subSize * 0.05F))
                        g.DrawPath(pen, path)
                    End Using
                End If
            End Using
            ' 左の小さな四角マーカー
            Dim sq As Single = subSize * 0.34F
            Using brush As New SolidBrush(pal.Accent)
                g.FillRectangle(brush, chip.X + subSize * 0.55F,
                                chip.Y + (chipH - sq) / 2, sq, sq)
            End Using
            Using brush As New SolidBrush(pal.ChipText)
                g.DrawString(text, f, brush,
                             chip.X + subSize * 1.15F,
                             chip.Y + (chipH - f.GetHeight(g)) / 2 + subSize * 0.04F)
            End Using
        End Using
    End Sub

    Private Sub DrawTitleBackdrop(g As Graphics,
                                  titleLayout As TitleLayoutInfo,
                                  layout As LayoutInfo, pal As Palette,
                                  w As Integer, h As Integer)
        Dim size As Single = CSng(titleLayout.FontSize)
        Dim block = titleLayout.BlockRect
        If pal.Backdrop.A = 0 Then Return
        Dim padX As Single = size * 0.3F
        Dim padY As Single = size * 0.18F
        Dim rectTop As Single = Math.Max(layout.TitleTop - size * 0.06F, block.Y - padY)
        Dim rectBottom As Single = Math.Min(layout.FooterTop - CSng(h * 0.018),
                                            block.Bottom + padY * 0.7F)
        Dim rect As New RectangleF(Math.Max(CSng(w * 0.018), block.X - padX),
                                   rectTop,
                                   Math.Min(titleLayout.MaxLineWidth + padX * 2,
                                            layout.TextWidth + padX * 1.4F),
                                   Math.Max(size * 0.5F, rectBottom - rectTop))
        Using path = RoundedRect(rect, CSng(Math.Max(14.0, size * 0.16)))
            Using brush As New SolidBrush(pal.Backdrop)
                g.FillPath(brush, path)
            End Using
            Using pen As New Pen(Color.FromArgb(150, 255, 255, 255),
                                 Math.Max(2.5F, size * 0.03F))
                g.DrawPath(pen, path)
            End Using
        End Using
    End Sub

    Private Sub DrawTitleLine(g As Graphics, line As String, x As Single, y As Single,
                              fontSize As Single, pal As Palette)
        ' 絵文字区間は絵文字フォントで描き、豆腐にならないようにする
        Dim cursorX As Single = x
        For Each seg In SplitEmojiRuns(line)
            Dim family = SegmentFontFamily(seg)
            Dim segWidth As Single = CSng(MeasureTitleText(g, seg.Text, fontSize))
            Using path As New GraphicsPath()
                path.AddString(seg.Text, family, CInt(FontStyle.Bold), fontSize,
                               New PointF(cursorX, y), StringFormat.GenericTypographic)
                ' 二重縁取り: 外側の濃い色→内側のアクセント→白の塗り
                Using pen As New Pen(pal.TitleOuter, Math.Max(4.0F, fontSize / 5.0F)) With {
                        .LineJoin = LineJoin.Round}
                    g.DrawPath(pen, path)
                End Using
                Using pen As New Pen(pal.TitleOutline, Math.Max(3.0F, fontSize / 8.5F)) With {
                        .LineJoin = LineJoin.Round}
                    g.DrawPath(pen, path)
                End Using
                Using brush As New SolidBrush(pal.TitleFill)
                    g.FillPath(brush, path)
                End Using
            End Using
            cursorX += segWidth
        Next
    End Sub

    Private Sub DrawFooter(g As Graphics, model As AnnounceModel, pal As Palette,
                           layout As LayoutInfo, w As Integer, h As Integer)
        Dim parts As New List(Of String)
        If Not String.IsNullOrWhiteSpace(model.StreamerName) Then parts.Add(model.StreamerName.Trim())
        If Not String.IsNullOrWhiteSpace(model.Place) Then parts.Add(model.Place.Trim())
        Dim infoLine = String.Join(" / ", parts)
        Dim tags = JapaneseText.NormalizeHashtags(model.Hashtags)
        If infoLine.Length = 0 AndAlso tags.Length = 0 Then Return

        ' 区切り線(アクセント色+小さな四角)
        Dim ruleY As Single = layout.FooterTop - CSng(h * 0.026)
        Dim ruleW As Single = Math.Min(layout.TextWidth, CSng(w * 0.34))
        Using brush As New SolidBrush(WithAlpha(pal.Accent, 215))
            g.FillRectangle(brush, layout.TextX, ruleY, ruleW,
                            CSng(Math.Max(3.5, h * 0.007)))
            Dim sq As Single = CSng(Math.Max(7.0, h * 0.014))
            g.FillRectangle(brush, layout.TextX + ruleW + sq * 0.7F,
                            ruleY - sq * 0.28F, sq, sq)
        End Using

        Dim y As Single = layout.FooterTop
        If infoLine.Length > 0 Then
            Dim infoSize = FooterInfoFontSize(layout.IsLandscape, w, h)
            Using f = MakeFont(infoSize)
                Using brush As New SolidBrush(pal.MainText)
                    g.DrawString(FitSingleLine(g, infoLine, f, layout.TextWidth),
                                 f, brush, layout.TextX, y)
                End Using
                y += f.GetHeight(g) * 1.22F
            End Using
        End If
        If tags.Length > 0 Then
            DrawHashtagPills(g, tags, layout, pal, y, w, h)
        End If
    End Sub

    ''' <summary>ハッシュタグを1つずつピル(丸チップ)で並べる。収まらなければ1行に省略。</summary>
    Private Sub DrawHashtagPills(g As Graphics, tags As String,
                                 layout As LayoutInfo, pal As Palette,
                                 y As Single, w As Integer, h As Integer)
        Dim tagSize = FooterTagFontSize(layout.IsLandscape, w, h)
        Dim pillH As Single = tagSize * 1.55F
        Using f = MakeFont(tagSize)
            Dim items = tags.Split({" "c}, StringSplitOptions.RemoveEmptyEntries)
            Dim widths = items.Select(
                Function(t) g.MeasureString(t, f).Width + tagSize * 1.1F).ToList()
            Dim gap As Single = tagSize * 0.42F
            Dim totalW As Single = widths.Sum() + gap * Math.Max(0, items.Length - 1)
            If items.Length = 0 OrElse totalW > layout.TextWidth Then
                Using brush As New SolidBrush(pal.SubText)
                    g.DrawString(FitSingleLine(g, tags, f, layout.TextWidth),
                                 f, brush, layout.TextX, y + tagSize * 0.12F)
                End Using
                Return
            End If
            Dim x As Single = layout.TextX
            For i As Integer = 0 To items.Length - 1
                Dim pill As New RectangleF(x, y, widths(i), pillH)
                Using path = RoundedRect(pill, pillH / 2)
                    Using brush As New SolidBrush(pal.ChipFill)
                        g.FillPath(brush, path)
                    End Using
                    If pal.ChipFill.A < 200 Then
                        Using pen As New Pen(WithAlpha(pal.Accent, 170),
                                             Math.Max(1.8F, tagSize * 0.045F))
                            g.DrawPath(pen, path)
                        End Using
                    End If
                End Using
                Using brush As New SolidBrush(pal.ChipText)
                    g.DrawString(items(i), f, brush, x + tagSize * 0.55F,
                                 y + (pillH - f.GetHeight(g)) / 2 + tagSize * 0.04F)
                End Using
                x += widths(i) + gap
            Next
        End Using
    End Sub

    Private Function FitSingleLine(g As Graphics, text As String, font As Font,
                                   maxWidth As Single) As String
        If g.MeasureString(text, font).Width <= maxWidth Then Return text
        Dim s As String = text
        While s.Length > 1 AndAlso g.MeasureString(s & "…", font).Width > maxWidth
            s = s.Substring(0, s.Length - 1)
        End While
        Return s & "…"
    End Function

    ''' <summary>右端の帯に縦書き見出しを描く。長音符などは90度回転させる。</summary>
    Private Sub DrawVerticalHeadline(g As Graphics, text As String,
                                     strip As RectangleF, pal As Palette)
        Using brush As New LinearGradientBrush(
            strip, pal.Accent, Mix(pal.Accent, Color.Black, 0.38), 90.0F)
            g.FillRectangle(brush, strip)
        End Using
        ' 左端の白い細線+上部の菱形
        Using pen As New Pen(Color.FromArgb(170, 255, 255, 255),
                             Math.Max(2.0F, strip.Width * 0.035F))
            g.DrawLine(pen, strip.X + strip.Width * 0.07F, 0,
                       strip.X + strip.Width * 0.07F, strip.Height)
        End Using
        Dim diaR As Single = strip.Width * 0.16F
        Dim diaCx As Single = strip.X + strip.Width / 2
        Dim diaCy As Single = strip.Width * 0.42F
        Using brush As New SolidBrush(Color.White)
            g.FillPolygon(brush, {
                New PointF(diaCx, diaCy - diaR), New PointF(diaCx + diaR, diaCy),
                New PointF(diaCx, diaCy + diaR), New PointF(diaCx - diaR, diaCy)})
        End Using

        Dim fontSize As Single = strip.Width * 0.55F
        Dim charH As Single = fontSize * 1.14F
        Dim topY As Single = strip.Width * 0.95F
        Dim maxChars As Integer = CInt(Math.Floor((strip.Height - topY - strip.Width * 0.4F) / charH))
        Dim chars = text.Take(Math.Max(1, maxChars)).ToList()
        Using f = MakeFont(fontSize)
            Using shadowBrush As New SolidBrush(Color.FromArgb(110, 0, 0, 0))
                Using brush As New SolidBrush(Color.White)
                    Dim cy As Single = topY
                    For Each ch As Char In chars
                        Dim s As String = ch.ToString()
                        Dim size = g.MeasureString(s, f)
                        Dim cx As Single = strip.X + (strip.Width - size.Width) / 2
                        If "ー〜…".Contains(ch) Then
                            Dim state = g.Save()
                            g.TranslateTransform(strip.X + strip.Width / 2, cy + charH / 2)
                            g.RotateTransform(90)
                            g.DrawString(s, f, shadowBrush,
                                         -size.Width / 2 + 2, -size.Height / 2 + 2)
                            g.DrawString(s, f, brush, -size.Width / 2, -size.Height / 2)
                            g.Restore(state)
                        Else
                            g.DrawString(s, f, shadowBrush, cx + 2, cy + 2)
                            g.DrawString(s, f, brush, cx, cy)
                        End If
                        cy += charH
                    Next
                End Using
            End Using
        End Using
    End Sub
End Module
