Imports System.IO
Imports System.Reflection
Imports System.Text

''' <summary>
''' クラッシュログ保存と診断情報の書き出し。
''' 診断情報には個人情報(配信者名・タイトル・ファイルパス等)を含めない。
''' </summary>
Public Module Diagnostics

    Public ReadOnly Property AppDataDir As String
        Get
            Dim dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "StreamAnnounceMaker")
            Directory.CreateDirectory(dir)
            Return dir
        End Get
    End Property

    Public ReadOnly Property AppVersion As String
        Get
            Dim v = Assembly.GetExecutingAssembly().GetName().Version
            Return If(v Is Nothing, "unknown", v.ToString())
        End Get
    End Property

    ''' <summary>例外を日時付きファイルへ記録し、そのパスを返す。失敗しても例外を投げない。</summary>
    Public Function SaveCrashLog(ex As Exception) As String
        Try
            Dim fileName = $"crash-{DateTime.Now:yyyyMMdd-HHmmss}.log"
            Dim filePath = Path.Combine(AppDataDir, fileName)
            Dim sb As New StringBuilder()
            sb.AppendLine($"日時: {DateTime.Now:yyyy-MM-dd HH:mm:ss}")
            sb.AppendLine($"バージョン: {AppVersion}")
            sb.AppendLine($"OS: {Environment.OSVersion}")
            sb.AppendLine($"例外: {ex.GetType().FullName}")
            sb.AppendLine($"メッセージ: {ex.Message}")
            sb.AppendLine("スタックトレース:")
            sb.AppendLine(ex.StackTrace)
            If ex.InnerException IsNot Nothing Then
                sb.AppendLine($"内部例外: {ex.InnerException.GetType().FullName}: {ex.InnerException.Message}")
                sb.AppendLine(ex.InnerException.StackTrace)
            End If
            File.WriteAllText(filePath, sb.ToString(), New UTF8Encoding(False))
            Return filePath
        Catch
            Return ""
        End Try
    End Function

    ''' <summary>
    ''' ユーザーがそのまま送れる診断情報。設定の概要のみで、
    ''' タイトル・配信者名・ハッシュタグ・ファイルパスは含めない。
    ''' </summary>
    Public Function BuildDiagnosticText(model As AnnounceModel) As String
        Dim sb As New StringBuilder()
        sb.AppendLine("告知ポスター工房 診断情報")
        sb.AppendLine($"生成日時: {DateTime.Now:yyyy-MM-dd HH:mm:ss}")
        sb.AppendLine($"アプリバージョン: {AppVersion}")
        sb.AppendLine("エディション: 無料版")
        sb.AppendLine($"OS: {Environment.OSVersion} ({If(Environment.Is64BitOperatingSystem, "64bit", "32bit")})")
        sb.AppendLine($".NET: {Environment.Version}")
        sb.AppendLine($"テンプレート: {model.Template}")
        sb.AppendLine($"縦書き見出し: {If(model.VerticalHeadline, "ON", "OFF")}")
        sb.AppendLine($"テーマカラー: #{model.ThemeColor.R:X2}{model.ThemeColor.G:X2}{model.ThemeColor.B:X2}")
        sb.AppendLine($"立ち絵画像: {If(String.IsNullOrEmpty(model.TachieImagePath), "なし", "あり")}")
        sb.AppendLine($"背景画像: {If(String.IsNullOrEmpty(model.BackgroundImagePath), "なし", "あり")}")
        sb.AppendLine($"タイトル文字数: {If(model.Title, "").Length}")
        sb.AppendLine($"開始時刻の形式: {If(JapaneseText.ParseStartTime(model.StreamDate, model.StartTimeText).IsValid, "正常", "不正")}")
        Return sb.ToString()
    End Function

    Public Sub ExportDiagnosticText(model As AnnounceModel, path As String)
        File.WriteAllText(path, BuildDiagnosticText(model), New UTF8Encoding(False))
    End Sub
End Module
