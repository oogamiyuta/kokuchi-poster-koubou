Imports System.Drawing
Imports System.IO
Imports System.Text
Imports System.Text.Json

''' <summary>プリセットのJSON保存/読込。配信者名・色・ハッシュタグ・画像パス等。</summary>
Public Module PresetStore

    Public Class PresetData
        Public Property Title As String = ""
        Public Property Subtitle As String = ""
        Public Property StartTimeText As String = "21:00"
        Public Property Place As String = "YouTube"
        Public Property StreamerName As String = ""
        Public Property Hashtags As String = ""
        Public Property TachieImagePath As String = ""
        Public Property BackgroundImagePath As String = ""
        Public Property ThemeColorArgb As Integer = Color.FromArgb(255, 90, 160).ToArgb()
        Public Property Template As String = TemplateKind.Pop.ToString()
        Public Property VerticalHeadline As Boolean = False
    End Class

    Public Function ToPreset(model As AnnounceModel) As PresetData
        Return New PresetData With {
            .Title = model.Title,
            .Subtitle = model.Subtitle,
            .StartTimeText = model.StartTimeText,
            .Place = model.Place,
            .StreamerName = model.StreamerName,
            .Hashtags = model.Hashtags,
            .TachieImagePath = model.TachieImagePath,
            .BackgroundImagePath = model.BackgroundImagePath,
            .ThemeColorArgb = model.ThemeColor.ToArgb(),
            .Template = model.Template.ToString(),
            .VerticalHeadline = model.VerticalHeadline
        }
    End Function

    Public Sub ApplyPreset(model As AnnounceModel, preset As PresetData)
        model.Title = If(preset.Title, "")
        model.Subtitle = If(preset.Subtitle, "")
        model.StartTimeText = If(String.IsNullOrWhiteSpace(preset.StartTimeText), "21:00", preset.StartTimeText)
        model.Place = If(preset.Place, "")
        model.StreamerName = If(preset.StreamerName, "")
        model.Hashtags = If(preset.Hashtags, "")
        model.TachieImagePath = If(preset.TachieImagePath, "")
        model.BackgroundImagePath = If(preset.BackgroundImagePath, "")
        model.ThemeColor = Color.FromArgb(preset.ThemeColorArgb)
        Dim kind As TemplateKind
        If [Enum].TryParse(preset.Template, kind) AndAlso
           [Enum].IsDefined(GetType(TemplateKind), kind) Then model.Template = kind
        model.VerticalHeadline = preset.VerticalHeadline
    End Sub

    Private ReadOnly JsonOptions As New JsonSerializerOptions With {
        .WriteIndented = True,
        .Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    }

    Public Sub Save(model As AnnounceModel, path As String)
        Dim json = JsonSerializer.Serialize(ToPreset(model), JsonOptions)
        File.WriteAllText(path, json, New UTF8Encoding(False))
    End Sub

    Public Sub Load(model As AnnounceModel, path As String)
        Dim json = File.ReadAllText(path, Encoding.UTF8)
        Dim preset = JsonSerializer.Deserialize(Of PresetData)(json, JsonOptions)
        If preset Is Nothing Then Throw New InvalidDataException("プリセットを読み取れませんでした")
        ApplyPreset(model, preset)
    End Sub
End Module
