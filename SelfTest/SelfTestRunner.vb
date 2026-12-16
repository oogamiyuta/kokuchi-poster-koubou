Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Text

''' <summary>
''' 自動検証(--selftest)。受け入れ基準(ACCEPTANCE.md)をそのまま機械判定する。
''' 合否一覧をログに出し、全合格なら終了コード0、1件でも不合格なら1。
''' サンプル画像一式を samples/ に残し、目視確認にも使えるようにする。
''' </summary>
Public Module SelfTestRunner

    Private Class Result
        Public Name As String
        Public Passed As Boolean
        Public Detail As String
    End Class

    Private ReadOnly _results As New List(Of Result)
    Private _outputDir As String
    Private _samplesDir As String

    Public Function Run(outputDir As String) As Integer
        _outputDir = Path.GetFullPath(outputDir)
        _samplesDir = Path.Combine(_outputDir, "samples")
        Directory.CreateDirectory(_samplesDir)
        _results.Clear()

        Try
            TestDateTimeLogic()
            TestTextLogic()
            TestPostText()
            TestPresetRoundTrip()
            TestFreeScope()
            TestDiagnostics()
            TestImagesPopAllSizes()
            TestEdgeCases()
            TestExportOverwrite()
            TestPreviewGuide()
            GenerateShowcaseSamples()
        Catch ex As Exception
            Record("selftest全体の実行", False, $"予期しない例外: {ex.GetType().Name}: {ex.Message}")
        End Try

        Dim passed = _results.Where(Function(r) r.Passed).Count()
        Dim failed = _results.Count - passed
        Dim sb As New StringBuilder()
        sb.AppendLine($"告知ポスター工房 selftest {DateTime.Now:yyyy-MM-dd HH:mm:ss}")
        sb.AppendLine($"出力先: {_outputDir}")
        sb.AppendLine(New String("-"c, 60))
        For Each r In _results
            sb.AppendLine($"[{If(r.Passed, "PASS", "FAIL")}] {r.Name}" &
            If(String.IsNullOrEmpty(r.Detail), "", $" - {r.Detail}"))
        Next
        sb.AppendLine(New String("-"c, 60))
        sb.AppendLine($"合格 {passed} / 全{_results.Count} 件、不合格 {failed} 件")
        sb.AppendLine(If(failed = 0, "結果: 全項目合格", "結果: 不合格あり"))

        Dim logText = sb.ToString()
        File.WriteAllText(Path.Combine(_outputDir, "selftest.log"),
        logText, New UTF8Encoding(False))
        Try
            Console.WriteLine(logText)
        Catch
            ' GUIアプリのためコンソールが無い場合はログファイルのみ
        End Try
        Return If(failed = 0, 0, 1)
    End Function

    ' ---------------- 判定ヘルパー ----------------

    Private Sub Record(name As String, passed As Boolean, Optional detail As String = "")
        _results.Add(New Result With {.Name = name, .Passed = passed, .Detail = detail})
    End Sub

    Private Sub Check(name As String, condition As Boolean, Optional detail As String = "")
        Record(name, condition, detail)
    End Sub

    Private Sub CheckEqual(Of T)(name As String, expected As T, actual As T)
        Dim ok = EqualityComparer(Of T).Default.Equals(expected, actual)
        Record(name, ok, If(ok, "", $"期待=[{expected}] 実際=[{actual}]"))
    End Sub

    Private Sub RunCase(name As String, action As Action)
        Try
            action()
        Catch ex As Exception
            Dim trace = If(ex.StackTrace, "").Replace(vbCrLf, " / ").Replace(vbLf, " / ")
            If trace.Length > 400 Then trace = trace.Substring(0, 400)
            Record(name, False, $"例外: {ex.GetType().Name}: {ex.Message} @ {trace}")
        End Try
    End Sub

    Private Function SampleModel() As AnnounceModel
        Return New AnnounceModel With {
        .Title = "雑談配信",
        .Subtitle = "初見さん歓迎",
        .StreamDate = New Date(2026, 12, 13),
        .StartTimeText = "25:30",
        .Place = "YouTube",
        .StreamerName = "テスト配信者",
        .Hashtags = "#配信 #雑談",
        .ThemeColor = Color.FromArgb(255, 90, 160),
        .Template = TemplateKind.Pop,
        .VerticalHeadline = False
        }
    End Function

    ' ---------------- 1. 日時・25時表記 ----------------

    Private Sub TestDateTimeLogic()
        RunCase("25:30の解析", Sub()
                                Dim info = JapaneseText.ParseStartTime(New Date(2026, 12, 13), "25:30")
                                Check("25:30は有効", info.IsValid)
                                CheckEqual("25:30の表示表記", "25:30", info.DisplayText)
                                CheckEqual("25:30の実日時", New Date(2026, 12, 14, 1, 30, 0), info.ActualDateTime)
                                CheckEqual("25:30の日時表記(曜日は入力日)",
                                "12月13日(日) 25:30〜",
                                JapaneseText.FormatDateTimeJa(New Date(2026, 12, 13), "25:30"))
                            End Sub)
        RunCase("全角時刻の解析", Sub()
                               Dim info = JapaneseText.ParseStartTime(New Date(2026, 12, 13), "２５：３０")
                               Check("全角２５：３０は有効", info.IsValid)
                               CheckEqual("全角時刻の表示", "25:30", info.DisplayText)
                           End Sub)
        RunCase("通常時刻の解析", Sub()
                               Dim info = JapaneseText.ParseStartTime(New Date(2026, 12, 13), "21:00")
                               Check("21:00は有効", info.IsValid)
                               CheckEqual("21:00の実日時", New Date(2026, 12, 13, 21, 0, 0), info.ActualDateTime)
                           End Sub)
        RunCase("不正な時刻の検出", Sub()
                                For Each bad In {"30:00", "25:60", "", "abc", "25時半"}
                                    Dim info = JapaneseText.ParseStartTime(New Date(2026, 12, 13), bad)
                                    Check($"不正時刻[{bad}]を検出", Not info.IsValid)
                                Next
                            End Sub)
        RunCase("日付境界(月末・年末・うるう年)", Sub()
                                        CheckEqual("2026-01-31は土曜", "1月31日(土)",
                                        JapaneseText.FormatDateJa(New Date(2026, 1, 31)))
                                        CheckEqual("2024-02-29(うるう年)は木曜", "2月29日(木)",
                                        JapaneseText.FormatDateJa(New Date(2024, 2, 29)))
                                        Dim info = JapaneseText.ParseStartTime(New Date(2026, 12, 31), "25:30")
                                        CheckEqual("年末25:30の表記", "12月31日(木) 25:30〜",
                                        JapaneseText.FormatDateTimeJa(New Date(2026, 12, 31), "25:30"))
                                        CheckEqual("年末25:30の実日時は翌年1/1 1:30",
                                        New Date(2027, 1, 1, 1, 30, 0), info.ActualDateTime)
                                    End Sub)
    End Sub

    ' ---------------- 2. 文字処理 ----------------

    Private Function FakeMeasure(s As String) As Double
        ' 全角=2、半角=1 の疑似計測
        Return s.Sum(Function(ch) If(AscW(ch) > &HFF, 2.0, 1.0))
    End Function

    Private Sub TestTextLogic()
        RunCase("X文字数カウント", Sub()
                                CheckEqual("日本語3字=6", 6, JapaneseText.CountXLength("あいう"))
                                CheckEqual("英字3字=3", 3, JapaneseText.CountXLength("abc"))
                                CheckEqual("混在 あa=3", 3, JapaneseText.CountXLength("あa"))
                                CheckEqual("絵文字1個=2", 2, JapaneseText.CountXLength("🎮"))
                                CheckEqual("URLは23字", 28,
                                JapaneseText.CountXLength("見て https://example.com/abc"))
                                Dim at140 = New String("あ"c, 140)
                                CheckEqual("日本語140字=280(上限ちょうど)", 280,
                                JapaneseText.CountXLength(at140))
                                Check("日本語141字は上限超過",
                                JapaneseText.CountXLength(at140 & "あ") > JapaneseText.XMaxLength)
                            End Sub)
        RunCase("禁則改行", Sub()
                            Dim text = "今日はとても楽しい配信でした。明日もよろしくお願いします、みなさん!"
                            Dim lines = JapaneseText.WrapByWidth(text, 20, AddressOf FakeMeasure)
                            Check("複数行に分かれる", lines.Count >= 3, $"行数={lines.Count}")
                            Dim startBad = "、。,.・:;!?！？)）」』ー"
                            Dim endBad = "([（「『"
                            For Each line In lines
                                Check($"行頭禁則なし[{line}]",
                                line.Length = 0 OrElse Not startBad.Contains(line(0)))
                                Check($"行末禁則なし[{line}]",
                                line.Length = 0 OrElse Not endBad.Contains(line(line.Length - 1)))
                            Next
                            CheckEqual("改行しても文字が欠けない", text, String.Join("", lines))
                        End Sub)
        RunCase("全角半角の自動調整", Sub()
                                 CheckEqual("半角カナ→全角", "カタカナパーティー",
                                 JapaneseText.NormalizeHalfwidthKana("ｶﾀｶﾅﾊﾟｰﾃｨｰ"))
                                 CheckEqual("全角英数→半角", "ABC123",
                                 JapaneseText.NormalizeAlphanumeric("ＡＢＣ１２３"))
                                 CheckEqual("ハッシュタグ整形", "#配信 #テスト #ゲーム",
                                 JapaneseText.NormalizeHashtags("＃配信 テスト, #ゲーム"))
                             End Sub)
        RunCase("文字自動フィット計算", Sub()
                                  Dim measureAt As Func(Of String, Double, Double) =
                                  Function(s, size) FakeMeasure(s) * size / 10.0
                                  Dim shortSize = TextFit.FitFontSize(
                                  "短い", 200, 3, 100, 20, measureAt)
                                  CheckEqual("短文は開始サイズのまま", 100.0, shortSize)
                                  Dim longText = New String("あ"c, 60)
                                  Dim longSize = TextFit.FitFontSize(
                                  longText, 200, 3, 100, 20, measureAt)
                                  Check("長文は縮小される", longSize < 100 AndAlso longSize >= 20,
                                  $"size={longSize}")
                                  Dim lines = JapaneseText.WrapByWidth(
                                  longText, 200, Function(s) measureAt(s, longSize))
                                  Check("縮小後は3行以内", lines.Count <= 3, $"行数={lines.Count}")
                              End Sub)
        RunCase("バランス改行は語の途中で切らない", Sub()
                                       Dim lines = JapaneseText.WrapBalanced(
                                       "背景画像ありの告知", 10, AddressOf FakeMeasure)
                                       CheckEqual("背景画像/ありの告知に分かれる",
                                       "背景画像|ありの告知", String.Join("|", lines))
                                       Dim lines2 = JapaneseText.WrapBalanced(
                                       "今日はとても楽しい配信でした。明日もよろしくお願いします",
                                       20, AddressOf FakeMeasure)
                                       Check("バランス改行でも文字が欠けない",
                                       String.Join("", lines2) =
                                       "今日はとても楽しい配信でした。明日もよろしくお願いします")
                                       For Each line In lines2
                                           Check($"バランス改行の行頭禁則なし[{line}]",
                                           line.Length = 0 OrElse Not "、。ー".Contains(line(0)))
                                       Next
                                   End Sub)
        RunCase("絵文字区間の分割", Sub()
                                 Dim runs = TemplateRenderer.SplitEmojiRuns("🎮ゲーム✨配信")
                                 CheckEqual("区間数", 4, runs.Count)
                                 Check("先頭は絵文字区間", runs(0).IsEmoji AndAlso runs(0).Text = "🎮")
                                 Check("通常区間", Not runs(1).IsEmoji AndAlso runs(1).Text = "ゲーム")
                                 Check("きらきらも絵文字区間", runs(2).IsEmoji)
                                 Check("絵文字フォントが見つかる",
                                 TemplateRenderer.EmojiFontFamily IsNot Nothing,
                                 If(TemplateRenderer.EmojiFontFamily Is Nothing, "なし",
                                    TemplateRenderer.EmojiFontFamily.Name))
                             End Sub)
        RunCase("長文タイトルでも最小サイズを割らない", Sub()
                                       Dim model = SampleModel()
                                       model.Title = String.Concat(
                                       Enumerable.Repeat("とても長いタイトルです。", 20))
                                       Dim layout = TemplateRenderer.ComputeLayout(
                                       model, 1280, 720, Size.Empty)
                                       Dim tl = TemplateRenderer.ComputeTitleLayout(
                                       model, 1280, 720, layout)
                                       Check("1280x720で46px以上", tl.FontSize >= 46,
                                       $"size={tl.FontSize:F1}")
                                       Check("省略記号で終わる",
                                       tl.Lines(tl.Lines.Count - 1).EndsWith("…"))
                                   End Sub)
    End Sub

    ' ---------------- 3. 投稿文 ----------------

    Private Sub TestPostText()
        RunCase("X投稿文が期待文字列と一致", Sub()
                                     Dim expected = String.Join(vbLf, {
                                     ChrW(&H3010) & "配信告知" & ChrW(&H3011),
                                     "雑談配信",
                                     "初見さん歓迎",
                                     "12月13日(日) 25:30〜 YouTubeにて配信!",
                                     "#配信 #雑談"})
                                     CheckEqual("X投稿文", expected,
                                     PostTextBuilder.BuildXPost(SampleModel()))
                                 End Sub)
        RunCase("Discord告知文が期待文字列と一致", Sub()
                                           Dim expected = String.Join(vbLf, {
                                           "@everyone",
                                           "## " & ChrW(&H3010) & "配信告知" & ChrW(&H3011),
                                           "**雑談配信**",
                                           "初見さん歓迎",
                                           "- 日時: 12月13日(日) 25:30〜",
                                           "- 配信先: YouTube",
                                           "- 配信者: テスト配信者",
                                           "#配信 #雑談"})
                                           CheckEqual("Discord告知文", expected,
                                           PostTextBuilder.BuildDiscordPost(SampleModel()))
                                       End Sub)
    End Sub

    ' ---------------- 4. プリセット ----------------

    Private Sub TestPresetRoundTrip()
        RunCase("プリセット保存→読込ラウンドトリップ", Sub()
                                          Dim model = SampleModel()
                                          model.Title = "プリセット確認タイトル"
                                          model.TachieImagePath = "C:\images\tachie.png"
                                          model.BackgroundImagePath = "C:\images\bg.jpg"
                                          model.ThemeColor = Color.FromArgb(30, 160, 220)
                                          model.Template = TemplateKind.Pop
                                          model.VerticalHeadline = True
                                          Dim presetPath = Path.Combine(_outputDir, "preset-test.json")
                                          PresetStore.Save(model, presetPath)
                                          Check("プリセットファイルが存在", File.Exists(presetPath))
                                          Dim loaded As New AnnounceModel()
                                          PresetStore.Load(loaded, presetPath)
                                          CheckEqual("タイトル復元", model.Title, loaded.Title)
                                          CheckEqual("サブタイトル復元", model.Subtitle, loaded.Subtitle)
                                          CheckEqual("開始時刻復元", model.StartTimeText, loaded.StartTimeText)
                                          CheckEqual("配信先復元", model.Place, loaded.Place)
                                          CheckEqual("配信者名復元", model.StreamerName, loaded.StreamerName)
                                          CheckEqual("ハッシュタグ復元", model.Hashtags, loaded.Hashtags)
                                          CheckEqual("立ち絵パス復元", model.TachieImagePath, loaded.TachieImagePath)
                                          CheckEqual("背景パス復元", model.BackgroundImagePath, loaded.BackgroundImagePath)
                                          CheckEqual("テーマカラー復元", model.ThemeColor.ToArgb(), loaded.ThemeColor.ToArgb())
                                          CheckEqual("テンプレート復元", model.Template, loaded.Template)
                                          CheckEqual("縦書き復元", model.VerticalHeadline, loaded.VerticalHeadline)
                                      End Sub)
        RunCase("存在しないプリセットは例外", Sub()
                                     Dim threw As Boolean = False
                                     Try
                                         PresetStore.Load(New AnnounceModel(),
                                         Path.Combine(_outputDir, "no-such-preset.json"))
                                     Catch ex As Exception
                                         threw = True
                                     End Try
                                     Check("存在しないプリセットで例外", threw)
                                 End Sub)
        RunCase("壊れたJSONプリセットは例外", Sub()
                                       Dim broken = Path.Combine(_outputDir, "broken-preset.json")
                                       File.WriteAllText(broken, "{これはJSONではない")
                                       Dim threw As Boolean = False
                                       Try
                                           PresetStore.Load(New AnnounceModel(), broken)
                                       Catch ex As Exception
                                           threw = True
                                       End Try
                                       Check("壊れたJSONで例外", threw)
                                   End Sub)
    End Sub

    ' ---------------- 5. 無料版の範囲 / 診断 ----------------

    Private Sub TestFreeScope()
        RunCase("無料版の範囲", Sub()
                                    Check("テンプレートはポップのみ", [Enum].GetValues(GetType(TemplateKind)).Length = 1)
                                    Check("ポップが定義されている", [Enum].IsDefined(GetType(TemplateKind), TemplateKind.Pop))
                                    Check("書き出しサイズの選択肢は4種", ExportSizes.All.Length = 4)
                                    Dim model = SampleModel()
                                    PresetStore.ApplyPreset(model,
                                        New PresetStore.PresetData With {.Template = "UnknownTemplate"})
                                    Check("未知のテンプレート名はポップにフォールバック",
                                          model.Template = TemplateKind.Pop)
                                End Sub)
    End Sub

    Private Sub TestDiagnostics()
        RunCase("診断情報に個人情報が含まれない", Sub()
                                       Dim model = SampleModel()
                                       model.TachieImagePath = "C:\Users\someone\secret.png"
                                       Dim text = Diagnostics.BuildDiagnosticText(model)
                                       Check("バージョンを含む", text.Contains("アプリバージョン"))
                                       Check("OSを含む", text.Contains("OS:"))
                                       Check("配信者名を含まない", Not text.Contains("テスト配信者"))
                                       Check("タイトルを含まない", Not text.Contains("雑談配信"))
                                       Check("ファイルパスを含まない", Not text.Contains("secret.png"))
                                   End Sub)
        RunCase("クラッシュログ保存", Sub()
                                 Dim logPath = Diagnostics.SaveCrashLog(
                                 New InvalidOperationException("selftest用の例外"))
                                 Check("クラッシュログが作られる",
                                 logPath.Length > 0 AndAlso File.Exists(logPath), logPath)
                                 If File.Exists(logPath) Then
                                     Check("ログに例外メッセージを含む",
                                     File.ReadAllText(logPath).Contains("selftest用の例外"))
                                 End If
                             End Sub)
    End Sub

    ' ---------------- 6. 画像(ポップ×全サイズ) ----------------

    Private Function CreateSyntheticTachie() As String
        Dim tachiePath = Path.Combine(_outputDir, "synthetic-tachie.png")
        Using bmp As New Bitmap(600, 1000, PixelFormat.Format32bppArgb)
            Using g = Graphics.FromImage(bmp)
                g.SmoothingMode = SmoothingMode.AntiAlias
                g.Clear(Color.Transparent)
                ' 体(マゼンタ): ピクセル判定に使う
                Using brush As New SolidBrush(Color.FromArgb(255, 0, 255))
                    g.FillRectangle(brush, 120, 350, 360, 650)
                End Using
                ' 顔
                Using brush As New SolidBrush(Color.FromArgb(255, 220, 190))
                    g.FillEllipse(brush, 170, 60, 260, 300)
                End Using
                Using brush As New SolidBrush(Color.FromArgb(40, 40, 60))
                    g.FillEllipse(brush, 230, 190, 36, 52)
                    g.FillEllipse(brush, 335, 190, 36, 52)
                End Using
            End Using
            bmp.Save(tachiePath, ImageFormat.Png)
        End Using
        Return tachiePath
    End Function

    Private Function CreateSyntheticBackground() As String
        Dim bgPath = Path.Combine(_outputDir, "synthetic-bg.png")
        Using bmp As New Bitmap(1600, 900)
            Using g = Graphics.FromImage(bmp)
                Using brush As New LinearGradientBrush(
                New Rectangle(0, 0, 1600, 900),
                Color.FromArgb(40, 90, 180), Color.FromArgb(240, 170, 80), 30.0F)
                    g.FillRectangle(brush, 0, 0, 1600, 900)
                End Using
                Using brush As New SolidBrush(Color.FromArgb(90, 255, 255, 255))
                    g.FillEllipse(brush, 1100, 80, 340, 340)
                    g.FillEllipse(brush, 150, 520, 240, 240)
                End Using
            End Using
            bmp.Save(bgPath, ImageFormat.Png)
        End Using
        Return bgPath
    End Function

    Private Function IsNotBlank(bmp As Bitmap) As (Ok As Boolean, Detail As String)
        Dim colors As New HashSet(Of Integer)
        Dim whiteCount As Integer = 0
        Dim blackCount As Integer = 0
        Dim total As Integer = 0
        For y As Integer = 0 To bmp.Height - 1 Step 16
            For x As Integer = 0 To bmp.Width - 1 Step 16
                Dim c = bmp.GetPixel(x, y)
                colors.Add(c.ToArgb())
                If c.R > 245 AndAlso c.G > 245 AndAlso c.B > 245 Then whiteCount += 1
                If c.R < 12 AndAlso c.G < 12 AndAlso c.B < 12 Then blackCount += 1
                total += 1
            Next
        Next
        Dim ok = colors.Count > 20 AndAlso whiteCount < total * 0.98 AndAlso blackCount < total * 0.98
        Return (ok, $"色数={colors.Count} 白率={whiteCount / total:P0} 黒率={blackCount / total:P0}")
    End Function

    Private Sub TestImagesPopAllSizes()
        Dim tachiePath = CreateSyntheticTachie()
        Dim templateNames = {"pop"}
        For Each kind In {TemplateKind.Pop}
            For Each spec In ExportSizes.All
                Dim capturedKind = kind
                Dim capturedSpec = spec
                RunCase($"画像 {templateNames(CInt(kind))} {spec.Width}x{spec.Height}", Sub()
                                                                                          Dim model = SampleModel()
                                                                                          model.Template = capturedKind
                                                                                          model.TachieImagePath = tachiePath
                                                                                          Dim fileName = $"{templateNames(CInt(capturedKind))}_{capturedSpec.Width}x{capturedSpec.Height}.png"
                                                                                          Dim path = System.IO.Path.Combine(_samplesDir, fileName)
                                                                                          TemplateRenderer.SavePng(model, capturedSpec, path)
                                                                                          Check($"{fileName} が存在", File.Exists(path))
                                                                                          Using bmp = TemplateRenderer.LoadImageUnlocked(path)
                                                                                              Check($"{fileName} が開ける", bmp IsNot Nothing)
                                                                                              If bmp Is Nothing Then Return
                                                                                              CheckEqual($"{fileName} の幅", capturedSpec.Width, bmp.Width)
                                                                                              CheckEqual($"{fileName} の高さ", capturedSpec.Height, bmp.Height)
                                                                                              Dim blank = IsNotBlank(bmp)
                                                                                              Check($"{fileName} が真っ白/真っ黒でない", blank.Ok, blank.Detail)

                                                                                              ' レイアウト計算値での判定
                                                                                              Dim layout = TemplateRenderer.ComputeLayout(
                                                                                              model, capturedSpec.Width, capturedSpec.Height, New Size(600, 1000))
                                                                                              Dim titleLayout = TemplateRenderer.ComputeTitleLayout(
                                                                                              model, capturedSpec.Width, capturedSpec.Height, layout)
                                                                                              Check($"{fileName} バッジが画面内",
                                                                                              layout.BadgeRect.Left >= 0 AndAlso
                                                                                              layout.BadgeRect.Right <= capturedSpec.Width AndAlso
                                                                                              layout.BadgeRect.Top >= 0)
                                                                                              Check($"{fileName} タイトル幅がテキスト領域内",
                                                                                              titleLayout.MaxLineWidth <= layout.TextWidth + 2,
                                                                                              $"行幅={titleLayout.MaxLineWidth:F0} 領域幅={layout.TextWidth:F0}")
                                                                                              Check($"{fileName} タイトルがフッターに重ならない",
                                                                                              titleLayout.BlockRect.Bottom <= layout.FooterTop + 4,
                                                                                              $"タイトル下端={titleLayout.BlockRect.Bottom:F0} フッター上端={layout.FooterTop:F0}")
                                                                                              Check($"{fileName} テキスト領域が画面内",
                                                                                              layout.TextX >= 0 AndAlso
                                                                                              layout.TextX + layout.TextWidth <= capturedSpec.Width + 1)

                                                                                              ' 立ち絵の位置・比率・ピクセル
                                                                                              Dim rect = layout.TachieRect
                                                                                              Check($"{fileName} 立ち絵矩形が画面内",
                                                                                              rect.Left >= 0 AndAlso rect.Top >= 0 AndAlso
                                                                                              rect.Right <= capturedSpec.Width AndAlso
                                                                                              rect.Bottom <= capturedSpec.Height + 1)
                                                                                              Dim ratio = rect.Width / rect.Height
                                                                                              Check($"{fileName} 立ち絵の比率維持",
                                                                                              Math.Abs(ratio - 0.6) < 0.02, $"比率={ratio:F3}")
                                                                                              Dim px = CInt(rect.Left + rect.Width * 0.5)
                                                                                              Dim py = CInt(rect.Top + rect.Height * 0.7)
                                                                                              Dim c = bmp.GetPixel(px, py)
                                                                                              Check($"{fileName} 立ち絵が指定位置に描画",
                                                                                              c.R > 200 AndAlso c.G < 80 AndAlso c.B > 200,
                                                                                              $"ピクセル=({c.R},{c.G},{c.B})")
                                                                                          End Using
                                                                                      End Sub)
            Next
        Next
    End Sub

    ' ---------------- 7. 異常系・境界系 ----------------

    Private Sub TestEdgeCases()
        RunCase("空タイトルでも描画できる", Sub()
                                    Dim model = SampleModel()
                                    model.Title = ""
                                    model.Subtitle = ""
                                    Using bmp = TemplateRenderer.Render(model, 1280, 720)
                                        Dim blank = IsNotBlank(bmp)
                                        Check("空タイトル画像が真っ白でない", blank.Ok, blank.Detail)
                                    End Using
                                    Check("空タイトルでも投稿文が作れる",
                                    PostTextBuilder.BuildXPost(model).Contains("配信告知"))
                                End Sub)
        RunCase("極端に長いタイトル(200字)", Sub()
                                       Dim model = SampleModel()
                                       model.Title = String.Concat(Enumerable.Repeat("とても長いタイトルです。", 20))
                                       For Each spec In ExportSizes.All
                                           Using bmp = TemplateRenderer.Render(model, spec.Width, spec.Height)
                                               Check($"長文タイトル {spec.Width}x{spec.Height} 描画",
                                               bmp.Width = spec.Width)
                                           End Using
                                           Dim layout = TemplateRenderer.ComputeLayout(
                                           model, spec.Width, spec.Height, Size.Empty)
                                           Dim tl = TemplateRenderer.ComputeTitleLayout(
                                           model, spec.Width, spec.Height, layout)
                                           Dim maxLines = If(spec.Width > spec.Height, 3, 4)
                                           Check($"長文タイトル {spec.Width}x{spec.Height} 行数上限",
                                           tl.Lines.Count <= maxLines, $"行数={tl.Lines.Count}")
                                           Check($"長文タイトル {spec.Width}x{spec.Height} 幅が領域内",
                                           tl.MaxLineWidth <= layout.TextWidth + 2,
                                           $"行幅={tl.MaxLineWidth:F0} 領域幅={layout.TextWidth:F0}")
                                       Next
                                       Dim path = System.IO.Path.Combine(_samplesDir, "edge_long-title_1280x720.png")
                                       TemplateRenderer.SavePng(model, ExportSizes.All(0), path)
                                   End Sub)
        RunCase("全角半角・絵文字混在タイトル", Sub()
                                      Dim model = SampleModel()
                                      model.Title = "🎮ゲーム配信ＡＢＣｶﾀｶﾅ混在タイトル✨"
                                      Using bmp = TemplateRenderer.Render(model, 1280, 720)
                                          Check("混在タイトル描画", IsNotBlank(bmp).Ok)
                                      End Using
                                      Dim path = System.IO.Path.Combine(_samplesDir, "edge_mixed_1280x720.png")
                                      TemplateRenderer.SavePng(model, ExportSizes.All(0), path)
                                  End Sub)
        RunCase("立ち絵なし/背景なし", Sub()
                                  Dim model = SampleModel()
                                  Using bmp = TemplateRenderer.Render(model, 1280, 720)
                                      Check("画像なしでも描画", IsNotBlank(bmp).Ok)
                                  End Using
                              End Sub)
        RunCase("壊れた画像ファイル/存在しないパス", Sub()
                                         Dim broken = Path.Combine(_outputDir, "broken.png")
                                         File.WriteAllText(broken, "これは画像ではない")
                                         Check("壊れた画像はNothing",
                                         TemplateRenderer.LoadImageUnlocked(broken) Is Nothing)
                                         Check("存在しないパスはNothing",
                                         TemplateRenderer.LoadImageUnlocked(
                                         Path.Combine(_outputDir, "no-such.png")) Is Nothing)
                                         Dim model = SampleModel()
                                         model.TachieImagePath = broken
                                         model.BackgroundImagePath = broken
                                         Using bmp = TemplateRenderer.Render(model, 1280, 720)
                                             Check("壊れた画像指定でも代替描画", IsNotBlank(bmp).Ok)
                                         End Using
                                     End Sub)
        RunCase("不正な時刻でも描画・投稿文が落ちない", Sub()
                                          Dim model = SampleModel()
                                          model.StartTimeText = "99:99"
                                          Using bmp = TemplateRenderer.Render(model, 1280, 720)
                                              Check("不正時刻でも描画", IsNotBlank(bmp).Ok)
                                          End Using
                                          Check("不正時刻の投稿文は日付のみ",
                                          PostTextBuilder.BuildXPost(model).Contains("12月13日(日)"))
                                      End Sub)
    End Sub

    Private Sub TestExportOverwrite()
        RunCase("同名ファイルがある場合の書き出し", Sub()
                                        Dim dir = Path.Combine(_outputDir, "export-test")
                                        Directory.CreateDirectory(dir)
                                        ' 再実行でも同じ結果になるよう、前回の書き出しを掃除する
                                        For Each f In Directory.GetFiles(dir, "announce_*.png")
                                            File.Delete(f)
                                        Next
                                        Dim model = SampleModel()
                                        Dim spec = ExportSizes.All(0)
                                        Dim first = ExportService.ExportSingle(model, dir, spec, False)
                                        Check("1回目の書き出し", File.Exists(first))
                                        Dim second = ExportService.ExportSingle(model, dir, spec, False)
                                        Check("上書きなしでは連番別名になる",
                                        second <> first AndAlso File.Exists(second),
                                        Path.GetFileName(second))
                                        Dim third = ExportService.ExportSingle(model, dir, spec, True)
                                        CheckEqual("上書きありでは同名パス", first, third)
                                        Check("同名検出", ExportService.ExistsIn(dir, spec))
                                    End Sub)
    End Sub

    ' ---------------- 8. 目視確認用サンプル ----------------

    Private Sub GenerateShowcaseSamples()
        RunCase("目視確認用サンプル生成", Sub()
                                   Dim tachiePath = Path.Combine(_outputDir, "synthetic-tachie.png")
                                   Dim bgPath = CreateSyntheticBackground()

                                   Dim vertical = SampleModel()
                                   vertical.Title = "深夜の雑談配信"
                                   vertical.Subtitle = "縦書き見出しテスト"
                                   vertical.VerticalHeadline = True
                                   vertical.TachieImagePath = tachiePath
                                   TemplateRenderer.SavePng(vertical, ExportSizes.All(0),
                                   Path.Combine(_samplesDir, "showcase_vertical_1280x720.png"))

                                   Dim withBg = SampleModel()
                                   withBg.Title = "背景画像ありの告知"
                                   withBg.BackgroundImagePath = bgPath
                                   withBg.TachieImagePath = tachiePath
                                   TemplateRenderer.SavePng(withBg, ExportSizes.All(0),
                                   Path.Combine(_samplesDir, "showcase_background_1280x720.png"))

                                   Dim portrait = SampleModel()
                                   portrait.Title = "縦長サイズの告知画像テスト"
                                   portrait.TachieImagePath = tachiePath
                                   TemplateRenderer.SavePng(portrait, ExportSizes.All(3),
                                   Path.Combine(_samplesDir, "showcase_portrait_1080x1350.png"))

                                   Check("目視用サンプル3点が存在",
                                   Directory.GetFiles(_samplesDir, "showcase_*.png").Length >= 3)
                               End Sub)
    End Sub
    ' ---------------- スマホ縮小プレビュー・表示範囲ガイド(decision16) ----------------

    Private Sub TestPreviewGuide()
        RunCase("スマホ縮小プレビューと表示範囲ガイド", Sub()
                                     Dim spec = ExportSizes.All(0) ' 1280x720
                                     Dim size = PreviewGuide.PhoneDisplaySize(spec)
                                     CheckEqual("スマホ表示幅は360", 360, size.Width)
                                     CheckEqual("スマホ表示高さは比率維持", 202, size.Height)
                                     Dim portrait = PreviewGuide.PhoneDisplaySize(ExportSizes.All(3))
                                     CheckEqual("縦長も幅360", 360, portrait.Width)
                                     Check("縦長は高さ>幅", portrait.Height > portrait.Width)
                                     Dim fitW = PreviewGuide.FitPhoneWidth(
                                         ExportSizes.All(3), 800, 300)
                                     Check("縦長は枠の高さに収まる幅へ絞る",
                                           PreviewGuide.PhoneDisplaySize(
                                               ExportSizes.All(3), fitW).Height <= 300)
                                     CheckEqual("横長は360のまま", 360,
                                                PreviewGuide.FitPhoneWidth(spec, 800, 600))

                                     Dim guides = PreviewGuide.GuideRects(spec)
                                     Check("ガイドが2件以上", guides.Count >= 2)
                                     For Each guide In guides
                                         Check($"ガイド「{guide.Label}」が画像内",
                                               guide.Rect.X >= 0 AndAlso guide.Rect.Y >= 0 AndAlso
                                               guide.Rect.Right <= spec.Width + 0.5F AndAlso
                                               guide.Rect.Bottom <= spec.Height + 0.5F)
                                     Next
                                     Dim safe = guides(0).Rect
                                     Check("安全範囲は5%内側",
                                           Math.Abs(safe.X - spec.Width * 0.05F) < 1.0F)
                                     Dim portraitGuides = PreviewGuide.GuideRects(ExportSizes.All(3))
                                     Check("縦長には16:9中央ガイドがある",
                                           portraitGuides.Any(Function(g) g.Label.Contains("16:9")))

                                     Using phone = PreviewGuide.CreatePhonePreview(
                                         SampleModel(), spec, withGuides:=True)
                                         CheckEqual("スマホプレビュー幅", 360, phone.Width)
                                         CheckEqual("スマホプレビュー高さ", 202, phone.Height)
                                         phone.Save(Path.Combine(_samplesDir,
                                                                 "phone_preview_360.png"),
                                                    ImageFormat.Png)
                                     End Using
                                     Using full = TemplateRenderer.Render(SampleModel(),
                                                                          spec.Width, spec.Height)
                                         Using guided = PreviewGuide.DrawGuides(full, spec)
                                             Check("ガイド描画で寸法不変",
                                                   guided.Width = spec.Width AndAlso
                                                   guided.Height = spec.Height)
                                             ' 安全範囲の左辺(x=64)付近にガイド色がある
                                             Dim foundGuideColor As Boolean = False
                                             For y As Integer = 0 To guided.Height - 1 Step 4
                                                 Dim c = guided.GetPixel(64, y)
                                                 If c.G > 150 AndAlso c.R < 80 Then
                                                     foundGuideColor = True
                                                     Exit For
                                                 End If
                                             Next
                                             Check("ガイド線が描かれている", foundGuideColor)
                                         End Using
                                     End Using
                                 End Sub)
    End Sub

End Module
