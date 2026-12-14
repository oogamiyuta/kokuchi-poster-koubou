Imports System.Drawing

''' <summary>
''' 告知ポスター工房(無料版)。テンプレートはポップのみ。
''' ゲーミング・ダーク/ミニマル、全サイズ一括書き出し、複数プリセットは
''' 有料版(告知ポスター工房 Pro、980円)の機能で、本コードには含まれない。
''' </summary>
Public Enum TemplateKind
    Pop
End Enum

''' <summary>告知画像1件分の入力データ。UIから独立した純粋なデータ。</summary>
Public Class AnnounceModel
    Public Property Title As String = ""
    Public Property Subtitle As String = ""
    Public Property StreamDate As Date = Date.Today
    ''' <summary>開始時刻の入力文字列。"21:00" や深夜の "25:30" 形式。</summary>
    Public Property StartTimeText As String = "21:00"
    Public Property Place As String = "YouTube"
    Public Property StreamerName As String = ""
    Public Property Hashtags As String = ""
    Public Property TachieImagePath As String = ""
    Public Property BackgroundImagePath As String = ""
    Public Property ThemeColor As Color = Color.FromArgb(255, 90, 160)
    ''' <summary>無料版ではポップ固定。</summary>
    Public Property Template As TemplateKind = TemplateKind.Pop
    Public Property VerticalHeadline As Boolean = False

    Public Function Clone() As AnnounceModel
        Return DirectCast(MemberwiseClone(), AnnounceModel)
    End Function
End Class

''' <summary>書き出しサイズの定義。無料版は1回につき選択した1サイズを書き出す。</summary>
Public Structure ImageSizeSpec
    Public ReadOnly Width As Integer
    Public ReadOnly Height As Integer
    Public ReadOnly Label As String

    Public Sub New(width As Integer, height As Integer, label As String)
        Me.Width = width
        Me.Height = height
        Me.Label = label
    End Sub

    Public Overrides Function ToString() As String
        Return $"{Label} ({Width}x{Height})"
    End Function
End Structure

Public Module ExportSizes
    Public ReadOnly All As ImageSizeSpec() = {
        New ImageSizeSpec(1280, 720, "YouTubeサムネ"),
        New ImageSizeSpec(1200, 675, "X投稿"),
        New ImageSizeSpec(1080, 1080, "正方形"),
        New ImageSizeSpec(1080, 1350, "縦長")
    }
End Module
