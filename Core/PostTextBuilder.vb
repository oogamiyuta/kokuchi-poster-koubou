''' <summary>X投稿文とDiscord告知文の生成。UIから独立。</summary>
Public Module PostTextBuilder

    Public Function BuildXPost(model As AnnounceModel) As String
        Dim title = JapaneseText.NormalizeForDisplay(model.Title)
        Dim subtitle = JapaneseText.NormalizeForDisplay(model.Subtitle)
        Dim dateTime = JapaneseText.FormatDateTimeJa(model.StreamDate, model.StartTimeText)
        Dim tags = JapaneseText.NormalizeHashtags(model.Hashtags)
        Dim lines As New List(Of String) From {ChrW(&H3010) & "配信告知" & ChrW(&H3011)}
        If title.Length > 0 Then lines.Add(title)
        If subtitle.Length > 0 Then lines.Add(subtitle)
        Dim whenLine As String = dateTime
        If Not String.IsNullOrWhiteSpace(model.Place) Then
            whenLine &= $" {model.Place.Trim()}にて配信!"
        End If
        lines.Add(whenLine)
        If tags.Length > 0 Then lines.Add(tags)
        Return String.Join(vbLf, lines)
    End Function

    Public Function BuildDiscordPost(model As AnnounceModel) As String
        Dim title = JapaneseText.NormalizeForDisplay(model.Title)
        Dim subtitle = JapaneseText.NormalizeForDisplay(model.Subtitle)
        Dim dateTime = JapaneseText.FormatDateTimeJa(model.StreamDate, model.StartTimeText)
        Dim tags = JapaneseText.NormalizeHashtags(model.Hashtags)
        Dim lines As New List(Of String) From {"@everyone", "## " & ChrW(&H3010) & "配信告知" & ChrW(&H3011)}
        If title.Length > 0 Then lines.Add($"**{title}**")
        If subtitle.Length > 0 Then lines.Add(subtitle)
        lines.Add($"- 日時: {dateTime}")
        If Not String.IsNullOrWhiteSpace(model.Place) Then
            lines.Add($"- 配信先: {model.Place.Trim()}")
        End If
        If Not String.IsNullOrWhiteSpace(model.StreamerName) Then
            lines.Add($"- 配信者: {model.StreamerName.Trim()}")
        End If
        If tags.Length > 0 Then lines.Add(tags)
        Return String.Join(vbLf, lines)
    End Function
End Module
