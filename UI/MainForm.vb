Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

''' <summary>
''' メイン画面(コードのみで構築、デザイナ不使用)。
''' 1回の入力で告知画像(単一サイズ書き出し)+X/Discord投稿文を生成する(無料版)。
''' </summary>
Public Class MainForm
    Inherits Form

    Private ReadOnly _titleBox As New TextBox With {.Multiline = True, .Height = 52}
    Private ReadOnly _subtitleBox As New TextBox()
    Private ReadOnly _datePicker As New DateTimePicker With {
        .Format = DateTimePickerFormat.Custom, .CustomFormat = "yyyy/MM/dd"}
    Private ReadOnly _timeBox As New TextBox With {.Text = "21:00", .Width = 90}
    Private ReadOnly _weekdayLabel As New Label With {.AutoSize = True}
    Private ReadOnly _placeBox As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDown}
    Private ReadOnly _streamerBox As New TextBox()
    Private ReadOnly _hashtagBox As New TextBox()
    Private ReadOnly _tachieBox As New TextBox()
    Private ReadOnly _bgBox As New TextBox()
    Private ReadOnly _colorButton As New Button With {.Text = "テーマカラー", .Height = 30}
    Private ReadOnly _templateBox As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList}
    Private ReadOnly _verticalCheck As New CheckBox With {.Text = "縦書き見出し(右端の帯)"}
    Private ReadOnly _previewSizeBox As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList}
    Private ReadOnly _phonePreviewCheck As New CheckBox With {.Text = "スマホ縮小プレビュー(幅360px)"}
    Private ReadOnly _guideCheck As New CheckBox With {.Text = "表示範囲ガイドを表示"}
    Private ReadOnly _preview As New PictureBox With {
        .SizeMode = PictureBoxSizeMode.Zoom, .BackColor = Color.FromArgb(45, 45, 50)}
    Private ReadOnly _xPostBox As New TextBox With {
        .Multiline = True, .ReadOnly = True, .ScrollBars = ScrollBars.Vertical}
    Private ReadOnly _xCountLabel As New Label With {.AutoSize = True}
    Private ReadOnly _discordBox As New TextBox With {
        .Multiline = True, .ReadOnly = True, .ScrollBars = ScrollBars.Vertical}
    Private ReadOnly _statusLabel As New Label With {.AutoSize = True}
    Private ReadOnly _debounce As New Timer With {.Interval = 300}

    Private _themeColor As Color = Color.FromArgb(255, 90, 160)
    Private _updating As Boolean = False

    Public Sub New()
        Text = "告知ポスター工房 v0.1(無料版)"
        Width = 1240
        Height = 820
        MinimumSize = New Size(980, 640)
        Font = New Font("Yu Gothic UI", 9.5F)

        _placeBox.Items.AddRange(New Object() {"YouTube", "Twitch", "ツイキャス", "ニコニコ生放送", "VRChat"})
        _placeBox.Text = "YouTube"
        _templateBox.Items.AddRange(New Object() {"ポップ",
            "ゲーミング・ダーク(有料版で利用可)", "ミニマル(有料版で利用可)"})
        _templateBox.SelectedIndex = 0
        For Each spec In ExportSizes.All
            _previewSizeBox.Items.Add(spec.ToString())
        Next
        _previewSizeBox.SelectedIndex = 0
        _colorButton.BackColor = _themeColor

        Dim root As New TableLayoutPanel With {
            .Dock = DockStyle.Fill, .ColumnCount = 2, .RowCount = 1}
        root.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 440))
        root.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        root.Controls.Add(BuildInputPanel(), 0, 0)
        root.Controls.Add(BuildRightPanel(), 1, 0)
        Controls.Add(root)

        WireEvents()
        RefreshAll()
    End Sub

    ' ---------------- 画面構築 ----------------

    Private Function BuildInputPanel() As Control
        Dim panel As New Panel With {.Dock = DockStyle.Fill, .AutoScroll = True}
        Dim table As New TableLayoutPanel With {
            .Dock = DockStyle.Top, .ColumnCount = 2, .Padding = New Padding(10)}
        table.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 118))
        table.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))

        AddRow(table, "配信タイトル", _titleBox)
        AddRow(table, "サブタイトル", _subtitleBox)
        AddRow(table, "日付", _datePicker)

        Dim timeRow As New FlowLayoutPanel With {.AutoSize = True, .WrapContents = False}
        timeRow.Controls.Add(_timeBox)
        timeRow.Controls.Add(New Label With {.Text = "〜 (25:30のような深夜表記OK)", .AutoSize = True,
                                             .Padding = New Padding(0, 5, 0, 0)})
        AddRow(table, "開始時刻", timeRow)
        AddRow(table, "", _weekdayLabel)
        AddRow(table, "配信先", _placeBox)
        AddRow(table, "配信者名", _streamerBox)
        AddRow(table, "ハッシュタグ", _hashtagBox)
        AddRow(table, "立ち絵PNG", BuildPathRow(_tachieBox))
        AddRow(table, "背景画像", BuildPathRow(_bgBox))
        AddRow(table, "色", _colorButton)
        AddRow(table, "テンプレート", _templateBox)
        AddRow(table, "", _verticalCheck)
        AddRow(table, "プレビュー", _previewSizeBox)
        AddRow(table, "", _phonePreviewCheck)
        AddRow(table, "", _guideCheck)

        Dim exportOne As New Button With {.Text = "このサイズでPNG保存", .Height = 36}
        AddHandler exportOne.Click, AddressOf OnExportOne
        AddRow(table, "", exportOne)
        Dim proNote As New Label With {
            .Text = "全サイズ一括書き出し・追加テンプレート・複数プリセットは" &
                    "有料版「告知ポスター工房 Pro」(980円、BOOTH)で利用できます。" & vbLf &
                    "https://yuta-vtuber.booth.pm/items/9386656",
            .AutoSize = False, .Height = 60}
        AddRow(table, "", proNote)

        Dim presetRow As New FlowLayoutPanel With {.AutoSize = True}
        Dim savePreset As New Button With {.Text = "プリセット保存(1件)", .Width = 130, .Height = 32}
        AddHandler savePreset.Click, AddressOf OnSavePreset
        Dim loadPreset As New Button With {.Text = "プリセット読込", .Width = 130, .Height = 32}
        AddHandler loadPreset.Click, AddressOf OnLoadPreset
        presetRow.Controls.Add(savePreset)
        presetRow.Controls.Add(loadPreset)
        AddRow(table, "プリセット", presetRow)

        Dim diagButton As New Button With {.Text = "診断情報を書き出す", .Height = 32}
        AddHandler diagButton.Click, AddressOf OnExportDiagnostics
        AddRow(table, "", diagButton)
        AddRow(table, "", _statusLabel)

        panel.Controls.Add(table)
        Return panel
    End Function

    Private Sub AddRow(table As TableLayoutPanel, labelText As String, control As Control)
        Dim row As Integer = table.RowCount
        table.RowCount += 1
        table.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Dim label As New Label With {.Text = labelText, .AutoSize = True,
                                     .Padding = New Padding(0, 6, 0, 0)}
        control.Dock = DockStyle.Fill
        table.Controls.Add(label, 0, row)
        table.Controls.Add(control, 1, row)
    End Sub

    Private Function BuildPathRow(pathBox As TextBox) As Control
        Dim row As New TableLayoutPanel With {.ColumnCount = 3, .AutoSize = True}
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 64))
        row.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 56))
        pathBox.Dock = DockStyle.Fill
        Dim browse As New Button With {.Text = "参照"}
        AddHandler browse.Click,
            Sub()
                Using dlg As New OpenFileDialog With {
                        .Filter = "画像ファイル|*.png;*.jpg;*.jpeg;*.bmp|すべてのファイル|*.*"}
                    If dlg.ShowDialog(Me) = DialogResult.OK Then
                        pathBox.Text = dlg.FileName
                    End If
                End Using
            End Sub
        Dim clear As New Button With {.Text = "クリア"}
        AddHandler clear.Click, Sub() pathBox.Text = ""
        row.Controls.Add(pathBox, 0, 0)
        row.Controls.Add(browse, 1, 0)
        row.Controls.Add(clear, 2, 0)
        Return row
    End Function

    Private Function BuildRightPanel() As Control
        Dim table As New TableLayoutPanel With {
            .Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 3,
            .Padding = New Padding(8)}
        table.RowStyles.Add(New RowStyle(SizeType.Percent, 58))
        table.RowStyles.Add(New RowStyle(SizeType.Percent, 21))
        table.RowStyles.Add(New RowStyle(SizeType.Percent, 21))
        _preview.Dock = DockStyle.Fill
        table.Controls.Add(_preview, 0, 0)
        table.Controls.Add(BuildPostArea("X投稿文", _xPostBox, _xCountLabel), 0, 1)
        table.Controls.Add(BuildPostArea("Discord告知文", _discordBox, Nothing), 0, 2)
        Return table
    End Function

    Private Function BuildPostArea(title As String, box As TextBox,
                                   extraLabel As Label) As Control
        Dim table As New TableLayoutPanel With {
            .Dock = DockStyle.Fill, .ColumnCount = 1, .RowCount = 2}
        table.RowStyles.Add(New RowStyle(SizeType.Absolute, 30))
        table.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        Dim header As New FlowLayoutPanel With {.Dock = DockStyle.Fill}
        header.Controls.Add(New Label With {.Text = title, .AutoSize = True,
                                            .Padding = New Padding(0, 6, 8, 0)})
        Dim copyButton As New Button With {.Text = "コピー", .Width = 80}
        AddHandler copyButton.Click,
            Sub()
                If box.Text.Length > 0 Then
                    Clipboard.SetText(box.Text)
                    _statusLabel.Text = $"{title}をコピーしました"
                End If
            End Sub
        header.Controls.Add(copyButton)
        If extraLabel IsNot Nothing Then
            extraLabel.Padding = New Padding(8, 6, 0, 0)
            header.Controls.Add(extraLabel)
        End If
        box.Dock = DockStyle.Fill
        table.Controls.Add(header, 0, 0)
        table.Controls.Add(box, 0, 1)
        Return table
    End Function

    ' ---------------- 入力とモデル ----------------

    Private Sub WireEvents()
        Dim schedule As EventHandler = Sub() _debounce.Start()
        For Each box In {_titleBox, _subtitleBox, _timeBox, _streamerBox,
                         _hashtagBox, _tachieBox, _bgBox}
            AddHandler box.TextChanged, schedule
        Next
        AddHandler _placeBox.TextChanged, schedule
        AddHandler _datePicker.ValueChanged, schedule
        AddHandler _verticalCheck.CheckedChanged, schedule
        AddHandler _previewSizeBox.SelectedIndexChanged, schedule
        AddHandler _phonePreviewCheck.CheckedChanged, schedule
        AddHandler _guideCheck.CheckedChanged, schedule
        AddHandler _templateBox.SelectedIndexChanged,
            Sub()
                If _templateBox.SelectedIndex > 0 Then
                    MessageBox.Show(
                        "このテンプレートは有料版「告知ポスター工房 Pro」(980円、BOOTH)で利用できます。" & vbLf &
                        "https://yuta-vtuber.booth.pm/items/9386656" & vbLf &
                        "無料版ではポップテンプレートのみ使えます。",
                        "有料版の機能", MessageBoxButtons.OK, MessageBoxIcon.Information)
                    _updating = True
                    _templateBox.SelectedIndex = 0
                    _updating = False
                End If
                _debounce.Start()
            End Sub
        AddHandler _colorButton.Click,
            Sub()
                Using dlg As New ColorDialog With {.Color = _themeColor, .FullOpen = True}
                    If dlg.ShowDialog(Me) = DialogResult.OK Then
                        _themeColor = dlg.Color
                        _colorButton.BackColor = _themeColor
                        _debounce.Start()
                    End If
                End Using
            End Sub
        AddHandler _debounce.Tick,
            Sub()
                _debounce.Stop()
                RefreshAll()
            End Sub
    End Sub

    Private Function ModelFromInputs() As AnnounceModel
        Return New AnnounceModel With {
            .Title = _titleBox.Text,
            .Subtitle = _subtitleBox.Text,
            .StreamDate = _datePicker.Value.Date,
            .StartTimeText = _timeBox.Text,
            .Place = _placeBox.Text,
            .StreamerName = _streamerBox.Text,
            .Hashtags = _hashtagBox.Text,
            .TachieImagePath = _tachieBox.Text.Trim(),
            .BackgroundImagePath = _bgBox.Text.Trim(),
            .ThemeColor = _themeColor,
            .Template = TemplateKind.Pop,
            .VerticalHeadline = _verticalCheck.Checked
        }
    End Function

    Private Sub ApplyModelToInputs(model As AnnounceModel)
        _updating = True
        _titleBox.Text = model.Title
        _subtitleBox.Text = model.Subtitle
        _timeBox.Text = model.StartTimeText
        _placeBox.Text = model.Place
        _streamerBox.Text = model.StreamerName
        _hashtagBox.Text = model.Hashtags
        _tachieBox.Text = model.TachieImagePath
        _bgBox.Text = model.BackgroundImagePath
        _themeColor = model.ThemeColor
        _colorButton.BackColor = _themeColor
        _templateBox.SelectedIndex = 0
        _verticalCheck.Checked = model.VerticalHeadline
        _updating = False
        RefreshAll()
    End Sub

    Private Sub RefreshAll()
        If _updating Then Return
        Dim model = ModelFromInputs()

        Dim info = JapaneseText.ParseStartTime(model.StreamDate, model.StartTimeText)
        If info.IsValid Then
            _weekdayLabel.Text =
                $"{JapaneseText.FormatDateJa(model.StreamDate)} {info.DisplayText}〜" &
                If(info.Hour >= 24, $" (実際は{info.ActualDateTime:M/d H:mm})", "")
            _weekdayLabel.ForeColor = SystemColors.ControlText
        Else
            _weekdayLabel.Text = info.ErrorMessage
            _weekdayLabel.ForeColor = Color.Red
        End If

        Dim spec = ExportSizes.All(Math.Max(0, _previewSizeBox.SelectedIndex))
        Try
            Dim bmp As System.Drawing.Bitmap
            If _phonePreviewCheck.Checked Then
                ' 実寸に近い縮小表示で読みやすさを確認する(拡大表示しない)
                Dim fitWidth = PreviewGuide.FitPhoneWidth(
                    spec, _preview.ClientSize.Width, _preview.ClientSize.Height)
                bmp = PreviewGuide.CreatePhonePreview(model, spec, _guideCheck.Checked,
                                                      fitWidth)
                _preview.SizeMode = PictureBoxSizeMode.CenterImage
            ElseIf _guideCheck.Checked Then
                Using full = TemplateRenderer.Render(model, spec.Width, spec.Height)
                    bmp = PreviewGuide.DrawGuides(full, spec)
                End Using
                _preview.SizeMode = PictureBoxSizeMode.Zoom
            Else
                bmp = TemplateRenderer.Render(model, spec.Width, spec.Height)
                _preview.SizeMode = PictureBoxSizeMode.Zoom
            End If
            Dim old = _preview.Image
            _preview.Image = bmp
            If old IsNot Nothing Then old.Dispose()
        Catch ex As Exception
            _statusLabel.Text = $"プレビュー描画エラー: {ex.Message}"
        End Try

        _xPostBox.Text = PostTextBuilder.BuildXPost(model)
        Dim xCount = JapaneseText.CountXLength(_xPostBox.Text)
        _xCountLabel.Text = $"{xCount} / {JapaneseText.XMaxLength} 文字" &
                            If(xCount > JapaneseText.XMaxLength, " (上限超過!)", "")
        _xCountLabel.ForeColor = If(xCount > JapaneseText.XMaxLength, Color.Red,
                                    SystemColors.ControlText)
        _discordBox.Text = PostTextBuilder.BuildDiscordPost(model)
    End Sub

    ' ---------------- 操作 ----------------

    Private Function AskOverwriteIfNeeded(dir As String,
                                          spec As ImageSizeSpec) As Boolean?
        If Not ExportService.ExistsIn(dir, spec) Then Return True
        Dim result = MessageBox.Show(
            "同名のファイルが既にあります。上書きしますか?" & vbLf &
            "「いいえ」なら連番を付けて別名で保存します。",
            "確認", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
        Select Case result
            Case DialogResult.Yes
                Return True
            Case DialogResult.No
                Return False
            Case Else
                Return Nothing
        End Select
    End Function

    Private Sub OnExportOne(sender As Object, e As EventArgs)
        Dim spec = ExportSizes.All(Math.Max(0, _previewSizeBox.SelectedIndex))
        Using dlg As New FolderBrowserDialog With {.Description = "保存先フォルダを選んでください"}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Dim overwrite = AskOverwriteIfNeeded(dlg.SelectedPath, spec)
            If overwrite Is Nothing Then Return
            Try
                Dim saved = ExportService.ExportSingle(
                    ModelFromInputs(), dlg.SelectedPath, spec, overwrite.Value)
                _statusLabel.Text = $"保存しました: {Path.GetFileName(saved)}"
            Catch ex As Exception
                ShowError("書き出しに失敗しました", ex)
            End Try
        End Using
    End Sub

    ''' <summary>無料版のプリセットは1件のみ(AppDataの固定ファイル)。複数プリセットは有料版。</summary>
    Private Shared ReadOnly Property PresetPath As String
        Get
            Return Path.Combine(Diagnostics.AppDataDir, "preset.json")
        End Get
    End Property

    Private Sub OnSavePreset(sender As Object, e As EventArgs)
        Try
            PresetStore.Save(ModelFromInputs(), PresetPath)
            _statusLabel.Text = "プリセットを保存しました(無料版は1件のみ)"
        Catch ex As Exception
            ShowError("プリセット保存に失敗しました", ex)
        End Try
    End Sub

    Private Sub OnLoadPreset(sender As Object, e As EventArgs)
        If Not File.Exists(PresetPath) Then
            MessageBox.Show("保存されたプリセットがありません。先に「プリセット保存(1件)」で保存してください。",
                            "プリセット", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Try
            Dim model = ModelFromInputs()
            PresetStore.Load(model, PresetPath)
            ApplyModelToInputs(model)
            _statusLabel.Text = "プリセットを読み込みました"
        Catch ex As Exception
            ShowError("プリセット読込に失敗しました", ex)
        End Try
    End Sub

    Private Sub OnExportDiagnostics(sender As Object, e As EventArgs)
        Using dlg As New SaveFileDialog With {
                .Filter = "テキスト|*.txt",
                .FileName = $"diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}.txt"}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                Diagnostics.ExportDiagnosticText(ModelFromInputs(), dlg.FileName)
                _statusLabel.Text = "診断情報を書き出しました(個人情報は含まれません)"
            Catch ex As Exception
                ShowError("診断情報の書き出しに失敗しました", ex)
            End Try
        End Using
    End Sub

    Private Sub ShowError(message As String, ex As Exception)
        Dim logPath = Diagnostics.SaveCrashLog(ex)
        MessageBox.Show($"{message}{vbLf}{ex.Message}{vbLf}{vbLf}ログ: {logPath}",
                        "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error)
    End Sub
End Class
