Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging

''' <summary>
''' スマホ縮小プレビューと表示範囲ガイド(decision16)。
''' 告知画像をスマホ画面幅(既定360px相当)まで縮小したときの
''' 読みやすさと、SNSで切り取られやすい範囲・安全範囲を
''' プレビュー上で確認できるようにする。書き出し画像には影響しない。
''' </summary>
Public Module PreviewGuide

    ''' <summary>スマホ表示幅の既定値(px)。一般的なスマホのCSS幅相当。</summary>
    Public Const DefaultPhoneWidth As Integer = 360

    ''' <summary>ガイド1件分。矩形は元画像座標系。</summary>
    Public Structure GuideRect
        Public Label As String
        Public Rect As RectangleF
        Public Color As Color
    End Structure

    ''' <summary>スマホ幅へ縮小した表示サイズ(比率維持、最低1px)。</summary>
    Public Function PhoneDisplaySize(spec As ImageSizeSpec,
                                     Optional phoneWidth As Integer = DefaultPhoneWidth) As Size
        If spec.Width <= 0 OrElse spec.Height <= 0 Then
            Throw New ArgumentOutOfRangeException(NameOf(spec), "サイズが不正です")
        End If
        Dim w = Math.Max(1, phoneWidth)
        Dim h = Math.Max(1, CInt(Math.Round(spec.Height * w / CDbl(spec.Width))))
        Return New Size(w, h)
    End Function


    ''' <summary>
    ''' プレビュー枠(viewport)へ全体が収まるスマホ表示幅。
    ''' 既定360pxを上限に、縦長画像が枠の高さを超える場合は幅を絞る。
    ''' </summary>
    Public Function FitPhoneWidth(spec As ImageSizeSpec,
                                  viewportWidth As Integer,
                                  viewportHeight As Integer,
                                  Optional phoneWidth As Integer = DefaultPhoneWidth) As Integer
        Dim w = Math.Max(1, phoneWidth)
        If viewportWidth > 0 Then w = Math.Min(w, viewportWidth)
        If viewportHeight > 0 AndAlso spec.Width > 0 Then
            Dim maxByHeight = CInt(Math.Floor(viewportHeight * spec.Width / CDbl(spec.Height)))
            w = Math.Min(w, Math.Max(1, maxByHeight))
        End If
        Return Math.Max(1, w)
    End Function

    ''' <summary>
    ''' 表示範囲ガイドの一覧。
    ''' - 安全範囲: 四辺5%内側。文字・ロゴはこの内側に置く目安
    ''' - 中央正方形: 一覧・プロフィール等で中央正方形に切り取られる場合の範囲
    ''' - 16:9中央: 横長サムネイル表示で切り取られる場合の範囲(縦長/正方形のみ)
    ''' </summary>
    Public Function GuideRects(spec As ImageSizeSpec) As List(Of GuideRect)
        Dim guides As New List(Of GuideRect)
        Dim w = CSng(spec.Width)
        Dim h = CSng(spec.Height)
        guides.Add(New GuideRect With {
            .Label = "安全範囲(5%)",
            .Rect = New RectangleF(w * 0.05F, h * 0.05F, w * 0.9F, h * 0.9F),
            .Color = Color.FromArgb(255, 0, 200, 120)})
        Dim side = Math.Min(w, h)
        guides.Add(New GuideRect With {
            .Label = "中央正方形",
            .Rect = New RectangleF((w - side) / 2.0F, (h - side) / 2.0F, side, side),
            .Color = Color.FromArgb(255, 255, 170, 0)})
        Dim h169 = w * 9.0F / 16.0F
        If h169 < h - 1.0F Then
            guides.Add(New GuideRect With {
                .Label = "16:9中央",
                .Rect = New RectangleF(0, (h - h169) / 2.0F, w, h169),
                .Color = Color.FromArgb(255, 0, 160, 255)})
        End If
        Return guides
    End Function

    ''' <summary>描画済み画像へガイド線とラベルを重ねる(元画像は変更しない)。</summary>
    Public Function DrawGuides(source As Bitmap, spec As ImageSizeSpec) As Bitmap
        Dim bmp = DirectCast(source.Clone(), Bitmap)
        Using g = Graphics.FromImage(bmp)
            g.SmoothingMode = SmoothingMode.AntiAlias
            Dim lineW = Math.Max(2.0F, spec.Width / 400.0F)
            Dim fontSize = Math.Max(14.0F, spec.Width * 0.022F)
            Using font As New Font(TemplateRenderer.JapaneseFontFamily, fontSize,
                                   FontStyle.Bold, GraphicsUnit.Pixel)
                For Each guide In GuideRects(spec)
                    Using pen As New Pen(guide.Color, lineW) With {.DashStyle = DashStyle.Dash}
                        g.DrawRectangle(pen, guide.Rect.X, guide.Rect.Y,
                                        guide.Rect.Width, guide.Rect.Height)
                    End Using
                    Dim labelSize = g.MeasureString(guide.Label, font)
                    Dim lx = Math.Min(guide.Rect.X + 4.0F, spec.Width - labelSize.Width - 4.0F)
                    Dim ly = Math.Max(0.0F, guide.Rect.Y + 4.0F)
                    Using bg As New SolidBrush(Color.FromArgb(190, 0, 0, 0))
                        g.FillRectangle(bg, lx - 2.0F, ly - 2.0F,
                                        labelSize.Width + 4.0F, labelSize.Height + 4.0F)
                    End Using
                    Using brush As New SolidBrush(guide.Color)
                        g.DrawString(guide.Label, font, brush, lx, ly)
                    End Using
                Next
            End Using
        End Using
        Return bmp
    End Function

    ''' <summary>
    ''' スマホ縮小プレビュー画像を作る。withGuides=Trueならガイドを重ねてから縮小する。
    ''' </summary>
    Public Function CreatePhonePreview(model As AnnounceModel, spec As ImageSizeSpec,
                                       Optional withGuides As Boolean = True,
                                       Optional phoneWidth As Integer = DefaultPhoneWidth) As Bitmap
        Using full = TemplateRenderer.Render(model, spec.Width, spec.Height)
            Dim source As Bitmap = If(withGuides, DrawGuides(full, spec), full)
            Try
                Dim size = PhoneDisplaySize(spec, phoneWidth)
                Dim bmp As New Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb)
                Using g = Graphics.FromImage(bmp)
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic
                    g.DrawImage(source, 0, 0, size.Width, size.Height)
                End Using
                Return bmp
            Finally
                If withGuides Then source.Dispose()
            End Try
        End Using
    End Function
End Module
