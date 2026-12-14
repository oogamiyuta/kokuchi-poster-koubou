Imports System.Globalization
Imports System.Text
Imports System.Text.RegularExpressions

''' <summary>
''' 日本語環境ならではのテキスト処理。UI・描画から独立していて単体テスト可能。
''' 25時表記、曜日、全角半角、禁則改行、Xの文字数カウントを扱う。
''' </summary>
Public Module JapaneseText

    Private ReadOnly WeekdayKanji As String() = {"日", "月", "火", "水", "木", "金", "土"}

    ' 行頭に置いてはいけない文字(行頭禁則)。
    ' 曲線引用符はVBが文字列区切りと解釈するためChrWで足す。
    Private ReadOnly LineStartProhibited As String =
        "、。,.・:;!?！？)）]］}｝」』】〉》" & ChrW(&H201D) & ChrW(&H2019) &
        "ぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮヵヶ" &
        "ー～…‥"

    ' 行末に置いてはいけない文字(行末禁則)
    Private ReadOnly LineEndProhibited As String =
        "([｛{（［「『【〈《" & ChrW(&H201C) & ChrW(&H2018)

    ' ---------------- 全角/半角 ----------------

    ''' <summary>全角英数字・記号を半角へ統一する(タイトル内の英数字の見た目を揃える)。</summary>
    Public Function NormalizeAlphanumeric(text As String) As String
        If String.IsNullOrEmpty(text) Then Return ""
        Dim sb As New StringBuilder(text.Length)
        For Each ch As Char In text
            Dim code As Integer = AscW(ch)
            If code >= &HFF01 AndAlso code <= &HFF5E Then
                sb.Append(ChrW(code - &HFEE0))
            ElseIf code = &H3000 Then
                sb.Append(" "c)
            Else
                sb.Append(ch)
            End If
        Next
        Return sb.ToString()
    End Function

    Private ReadOnly HalfwidthKanaMap As New Dictionary(Of Char, String) From {
        {"ｱ"c, "ア"}, {"ｲ"c, "イ"}, {"ｳ"c, "ウ"}, {"ｴ"c, "エ"}, {"ｵ"c, "オ"},
        {"ｶ"c, "カ"}, {"ｷ"c, "キ"}, {"ｸ"c, "ク"}, {"ｹ"c, "ケ"}, {"ｺ"c, "コ"},
        {"ｻ"c, "サ"}, {"ｼ"c, "シ"}, {"ｽ"c, "ス"}, {"ｾ"c, "セ"}, {"ｿ"c, "ソ"},
        {"ﾀ"c, "タ"}, {"ﾁ"c, "チ"}, {"ﾂ"c, "ツ"}, {"ﾃ"c, "テ"}, {"ﾄ"c, "ト"},
        {"ﾅ"c, "ナ"}, {"ﾆ"c, "ニ"}, {"ﾇ"c, "ヌ"}, {"ﾈ"c, "ネ"}, {"ﾉ"c, "ノ"},
        {"ﾊ"c, "ハ"}, {"ﾋ"c, "ヒ"}, {"ﾌ"c, "フ"}, {"ﾍ"c, "ヘ"}, {"ﾎ"c, "ホ"},
        {"ﾏ"c, "マ"}, {"ﾐ"c, "ミ"}, {"ﾑ"c, "ム"}, {"ﾒ"c, "メ"}, {"ﾓ"c, "モ"},
        {"ﾔ"c, "ヤ"}, {"ﾕ"c, "ユ"}, {"ﾖ"c, "ヨ"},
        {"ﾗ"c, "ラ"}, {"ﾘ"c, "リ"}, {"ﾙ"c, "ル"}, {"ﾚ"c, "レ"}, {"ﾛ"c, "ロ"},
        {"ﾜ"c, "ワ"}, {"ｦ"c, "ヲ"}, {"ﾝ"c, "ン"},
        {"ｧ"c, "ァ"}, {"ｨ"c, "ィ"}, {"ｩ"c, "ゥ"}, {"ｪ"c, "ェ"}, {"ｫ"c, "ォ"},
        {"ｯ"c, "ッ"}, {"ｬ"c, "ャ"}, {"ｭ"c, "ュ"}, {"ｮ"c, "ョ"},
        {"｡"c, "。"c}, {"､"c, "、"c}, {"ｰ"c, "ー"c}, {"･"c, "・"c}
    }

    Private ReadOnly DakutenMap As New Dictionary(Of Char, String) From {
        {"カ"c, "ガ"}, {"キ"c, "ギ"}, {"ク"c, "グ"}, {"ケ"c, "ゲ"}, {"コ"c, "ゴ"},
        {"サ"c, "ザ"}, {"シ"c, "ジ"}, {"ス"c, "ズ"}, {"セ"c, "ゼ"}, {"ソ"c, "ゾ"},
        {"タ"c, "ダ"}, {"チ"c, "ヂ"}, {"ツ"c, "ヅ"}, {"テ"c, "デ"}, {"ト"c, "ド"},
        {"ハ"c, "バ"}, {"ヒ"c, "ビ"}, {"フ"c, "ブ"}, {"ヘ"c, "ベ"}, {"ホ"c, "ボ"},
        {"ウ"c, "ヴ"}
    }

    Private ReadOnly HandakutenMap As New Dictionary(Of Char, String) From {
        {"ハ"c, "パ"}, {"ヒ"c, "ピ"}, {"フ"c, "プ"}, {"ヘ"c, "ペ"}, {"ホ"c, "ポ"}
    }

    ''' <summary>半角カタカナを全角へ統一する(濁点・半濁点の結合込み)。</summary>
    Public Function NormalizeHalfwidthKana(text As String) As String
        If String.IsNullOrEmpty(text) Then Return ""
        Dim sb As New StringBuilder(text.Length)
        Dim i As Integer = 0
        While i < text.Length
            Dim ch As Char = text(i)
            If HalfwidthKanaMap.ContainsKey(ch) Then
                Dim full As String = HalfwidthKanaMap(ch)
                ' 次が半角の濁点/半濁点なら結合する
                If i + 1 < text.Length AndAlso (text(i + 1) = "ﾞ"c OrElse text(i + 1) = "ﾟ"c) Then
                    Dim baseCh As Char = full(0)
                    Dim table = If(text(i + 1) = "ﾞ"c, DakutenMap, HandakutenMap)
                    If table.ContainsKey(baseCh) Then
                        sb.Append(table(baseCh))
                        i += 2
                        Continue While
                    End If
                End If
                sb.Append(full)
            Else
                sb.Append(ch)
            End If
            i += 1
        End While
        Return sb.ToString()
    End Function

    ''' <summary>表示用テキストの自動調整: 半角カナ→全角、全角英数→半角。</summary>
    Public Function NormalizeForDisplay(text As String) As String
        Return NormalizeAlphanumeric(NormalizeHalfwidthKana(If(text, ""))).Trim()
    End Function

    ''' <summary>ハッシュタグ入力を "#タグ1 #タグ2" 形式に整える。</summary>
    Public Function NormalizeHashtags(text As String) As String
        If String.IsNullOrWhiteSpace(text) Then Return ""
        Dim normalized = NormalizeAlphanumeric(text).Replace("＃", "#")
        Dim parts = normalized.Split(New Char() {" "c, "　"c, ","c, "、"c, vbCr(0), vbLf(0)},
                                     StringSplitOptions.RemoveEmptyEntries)
        Dim tags As New List(Of String)
        For Each p In parts
            Dim tag = p.Trim().TrimStart("#"c)
            If tag.Length > 0 Then tags.Add("#" & tag)
        Next
        Return String.Join(" ", tags)
    End Function

    ' ---------------- 25時表記・曜日 ----------------

    Public Structure StartTimeInfo
        Public IsValid As Boolean
        Public Hour As Integer      ' 入力どおりの時(24〜29もあり)
        Public Minute As Integer
        Public DisplayText As String ' "25:30" 形式
        Public ActualDateTime As Date ' 実際の日時(25:30なら翌日1:30)
        Public ErrorMessage As String
    End Structure

    ''' <summary>
    ''' 開始時刻を解析する。"21:00" のほか深夜表記の "25:30"(24〜29時)に対応。
    ''' 全角数字・全角コロンも受け付ける。曜日は入力した日付の曜日を使う
    ''' (金曜25時は暦では土曜1時だが、告知では金曜深夜として扱うため)。
    ''' </summary>
    Public Function ParseStartTime(streamDate As Date, text As String) As StartTimeInfo
        Dim info As New StartTimeInfo With {.IsValid = False, .DisplayText = "", .ErrorMessage = ""}
        If String.IsNullOrWhiteSpace(text) Then
            info.ErrorMessage = "開始時刻が空です"
            Return info
        End If
        Dim normalized = NormalizeAlphanumeric(text).Trim().Replace("時", ":").Replace("分", "")
        Dim m = Regex.Match(normalized, "^(\d{1,2}):(\d{1,2})$")
        If Not m.Success Then
            info.ErrorMessage = "開始時刻は 21:00 や 25:30 の形式で入力してください"
            Return info
        End If
        Dim hour As Integer = Integer.Parse(m.Groups(1).Value, CultureInfo.InvariantCulture)
        Dim minute As Integer = Integer.Parse(m.Groups(2).Value, CultureInfo.InvariantCulture)
        If hour < 0 OrElse hour > 29 Then
            info.ErrorMessage = "時は0〜29で入力してください(深夜は25時表記が使えます)"
            Return info
        End If
        If minute < 0 OrElse minute > 59 Then
            info.ErrorMessage = "分は0〜59で入力してください"
            Return info
        End If
        info.IsValid = True
        info.Hour = hour
        info.Minute = minute
        info.DisplayText = $"{hour}:{minute:00}"
        info.ActualDateTime = streamDate.Date.AddHours(hour).AddMinutes(minute)
        Return info
    End Function

    Public Function WeekdayKanjiOf(d As Date) As String
        Return WeekdayKanji(CInt(d.DayOfWeek))
    End Function

    ''' <summary>"12月13日(日)" 形式。</summary>
    Public Function FormatDateJa(d As Date) As String
        Return $"{d.Month}月{d.Day}日({WeekdayKanjiOf(d)})"
    End Function

    ''' <summary>"12月13日(日) 25:30〜" 形式。時刻が不正なら日付だけ返す。</summary>
    Public Function FormatDateTimeJa(streamDate As Date, startTimeText As String) As String
        Dim info = ParseStartTime(streamDate, startTimeText)
        If info.IsValid Then
            Return $"{FormatDateJa(streamDate)} {info.DisplayText}〜"
        End If
        Return FormatDateJa(streamDate)
    End Function

    ' ---------------- Xの文字数 ----------------

    ''' <summary>
    ''' X(Twitter)の重み付き文字数。日本語などは1字=2、英数字は1字=1、
    ''' URLは23字として数える。上限は280。
    ''' </summary>
    Public Function CountXLength(text As String) As Integer
        If String.IsNullOrEmpty(text) Then Return 0
        Dim urlPattern As New Regex("https?://[^\s]+")
        Dim count As Integer = 0
        Dim rest As String = urlPattern.Replace(text, Function(m)
                                                          count += 23
                                                          Return ""
                                                      End Function)
        For Each rune As Rune In rest.EnumerateRunes()
            count += If(IsXWeightOne(rune.Value), 1, 2)
        Next
        Return count
    End Function

    Private Function IsXWeightOne(codePoint As Integer) As Boolean
        ' Xの重み1の範囲(twitter-text の既定設定)
        Return (codePoint >= 0 AndAlso codePoint <= 4351) OrElse
               (codePoint >= 8192 AndAlso codePoint <= 8205) OrElse
               (codePoint >= 8208 AndAlso codePoint <= 8223) OrElse
               (codePoint >= 8242 AndAlso codePoint <= 8247)
    End Function

    Public Const XMaxLength As Integer = 280

    ' ---------------- 禁則を意識した改行 ----------------

    ''' <summary>
    ''' 幅に合わせて改行する。measure は文字列の描画幅を返す関数
    ''' (テストでは文字数ベースの疑似計測を渡せる)。
    ''' 行頭禁則文字は前の行にぶら下げ、行末禁則文字は次の行へ送る。
    ''' 明示的な改行は保持する。
    ''' </summary>
    Public Function WrapByWidth(text As String, maxWidth As Double,
                                measure As Func(Of String, Double)) As List(Of String)
        Dim result As New List(Of String)
        If String.IsNullOrEmpty(text) Then Return result
        For Each paragraph In text.Replace(vbCrLf, vbLf).Split(vbLf(0))
            If paragraph.Length = 0 Then
                result.Add("")
                Continue For
            End If
            WrapParagraph(paragraph, maxWidth, measure, result)
        Next
        Return result
    End Function

    Private Sub WrapParagraph(text As String, maxWidth As Double,
                              measure As Func(Of String, Double),
                              result As List(Of String))
        Dim line As New StringBuilder()
        Dim i As Integer = 0
        While i < text.Length
            Dim ch As Char = text(i)
            Dim candidate As String = line.ToString() & ch
            If line.Length > 0 AndAlso measure(candidate) > maxWidth Then
                ' ここで改行すると次の行が禁則文字で始まる場合はぶら下げる
                If LineStartProhibited.Contains(ch) Then
                    line.Append(ch)
                    i += 1
                    ' ぶら下げが続く間は取り込む(例: 。」)
                    While i < text.Length AndAlso LineStartProhibited.Contains(text(i))
                        line.Append(text(i))
                        i += 1
                    End While
                    result.Add(line.ToString())
                    line.Clear()
                    Continue While
                End If
                ' 行末が開き括弧類なら次の行へ送る
                If line.Length >= 2 AndAlso LineEndProhibited.Contains(line(line.Length - 1)) Then
                    Dim lastCh As Char = line(line.Length - 1)
                    line.Length -= 1
                    result.Add(line.ToString())
                    line.Clear()
                    line.Append(lastCh)
                    Continue While
                End If
                result.Add(line.ToString())
                line.Clear()
                ' 行頭の空白は捨てる
                If ch = " "c OrElse ch = "　"c Then
                    i += 1
                End If
                Continue While
            End If
            line.Append(ch)
            i += 1
        End While
        If line.Length > 0 Then result.Add(line.ToString())
    End Sub

    ' ---------------- バランス改行(タイトル用) ----------------

    ''' <summary>
    ''' タイトル向けのバランス改行。行の長さのばらつきと、語の途中での
    ''' 切断(例: 「背景画像あ/りの告知」)への罰則を最小化する分割を選ぶ。
    ''' 禁則文字での改行は禁止する。明示的な改行は保持する。
    ''' </summary>
    Public Function WrapBalanced(text As String, maxWidth As Double,
                                 measure As Func(Of String, Double)) As List(Of String)
        Dim result As New List(Of String)
        If String.IsNullOrEmpty(text) Then Return result
        For Each paragraph In text.Replace(vbCrLf, vbLf).Split(vbLf(0))
            If paragraph.Length = 0 Then
                result.Add("")
                Continue For
            End If
            WrapBalancedParagraph(paragraph, maxWidth, measure, result)
        Next
        Return result
    End Function

    Private Function IsKana(ch As Char) As Boolean
        Dim code = AscW(ch)
        Return (code >= &H3040 AndAlso code <= &H30FF) OrElse
               (code >= &H31F0 AndAlso code <= &H31FF)
    End Function

    Private Function IsKanji(ch As Char) As Boolean
        Dim code = AscW(ch)
        Return code >= &H4E00 AndAlso code <= &H9FFF
    End Function

    ''' <summary>prev の直後で改行するときの罰則。大きいほど避ける。</summary>
    Private Function BreakPenalty(prev As Char, nxt As Char) As Double
        If LineStartProhibited.Contains(nxt) OrElse LineEndProhibited.Contains(prev) Then
            Return Double.PositiveInfinity
        End If
        If prev = " "c OrElse prev = "　"c Then Return 0.0
        If "、。・:;!?！？)）」』】".Contains(prev) Then Return 0.0
        Dim particles = "はがをにのへともでやかねよ"
        If particles.Contains(prev) AndAlso Not particles.Contains(nxt) Then Return 0.5
        If particles.Contains(nxt) Then Return 25.0
        If IsKana(prev) AndAlso IsKana(nxt) Then
            ' 「あり」「する」「した」等の語尾を割る改行は強く避ける
            If "りしくいうんたてだ".Contains(nxt) Then Return 25.0
            Return 6.0
        End If
        If IsKanji(prev) AndAlso IsKana(nxt) Then Return 8.0
        If IsKana(prev) AndAlso IsKanji(nxt) Then Return 6.0
        If IsKanji(prev) AndAlso IsKanji(nxt) Then Return 12.0
        If Char.IsLetterOrDigit(prev) AndAlso Char.IsLetterOrDigit(nxt) Then Return 10.0
        Return 3.0
    End Function

    Private Sub WrapBalancedParagraph(text As String, maxWidth As Double,
                                      measure As Func(Of String, Double),
                                      result As List(Of String))
        Dim n As Integer = text.Length
        Dim widthCache As New Dictionary(Of String, Double)
        Dim measureCached As Func(Of String, Double) =
            Function(s)
                Dim cached As Double
                If widthCache.TryGetValue(s, cached) Then Return cached
                Dim w = measure(s)
                widthCache(s) = w
                Return w
            End Function
        ' cost(i) = text の i 文字目以降を改行したときの最小コスト
        Dim cost(n) As Double
        Dim nextBreak(n) As Integer
        cost(n) = 0.0
        nextBreak(n) = n
        For i As Integer = n - 1 To 0 Step -1
            cost(i) = Double.PositiveInfinity
            nextBreak(i) = i + 1
            Dim j As Integer = i + 1
            While j <= n
                Dim segment = text.Substring(i, j - i)
                Dim w = measureCached(segment)
                If w > maxWidth AndAlso j > i + 1 Then Exit While
                Dim penalty As Double = 0.0
                If j < n Then
                    penalty = BreakPenalty(text(j - 1), text(j))
                    If Double.IsPositiveInfinity(penalty) Then
                        j += 1
                        Continue While
                    End If
                End If
                Dim slackRatio = Math.Max(0.0, (maxWidth - w) / Math.Max(1.0, maxWidth))
                ' 最終行の余白は軽く数え、行数を増やす分割には固定費を付ける
                Dim slackCost = slackRatio * slackRatio * 100.0 * If(j = n, 0.3, 1.0)
                Dim total = slackCost + penalty + If(j = n, 0.0, 20.0) + cost(j)
                If total < cost(i) Then
                    cost(i) = total
                    nextBreak(i) = j
                End If
                j += 1
            End While
        Next
        Dim pos As Integer = 0
        While pos < n
            Dim nxt = Math.Max(pos + 1, nextBreak(pos))
            result.Add(text.Substring(pos, nxt - pos).TrimEnd())
            pos = nxt
            While pos < n AndAlso (text(pos) = " "c OrElse text(pos) = "　"c)
                pos += 1
            End While
        End While
    End Sub
End Module

''' <summary>文字の自動フィット計算(描画から分離した純粋ロジック)。</summary>
Public Module TextFit
    ''' <summary>
    ''' maxLines 行以内・maxWidth 以内に収まる最大のフォントサイズを探す。
    ''' measureAtSize は (文字列, フォントサイズ) → 描画幅。
    ''' 収まらなければ minSize を返す(呼び出し側で省略表示などに使う)。
    ''' </summary>
    Public Function FitFontSize(text As String, maxWidth As Double, maxLines As Integer,
                                startSize As Double, minSize As Double,
                                measureAtSize As Func(Of String, Double, Double)) As Double
        If String.IsNullOrEmpty(text) Then Return startSize
        Dim size As Double = startSize
        While size > minSize
            Dim currentSize = size
            Dim lines = JapaneseText.WrapByWidth(text, maxWidth,
                                                 Function(s) measureAtSize(s, currentSize))
            If lines.Count <= maxLines Then Return size
            size -= Math.Max(2.0, startSize * 0.05)
        End While
        Return minSize
    End Function
End Module
