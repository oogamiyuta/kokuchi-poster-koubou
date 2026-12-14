Imports System.IO

''' <summary>
''' PNG書き出しの共通処理(無料版は単一サイズ書き出しのみ)。
''' 同名ファイルがある場合の挙動をここで決める:
''' overwrite=True なら上書き、False なら "_1" のような連番を付けて別名保存。
''' UIは事前にユーザーへ確認し、selftestはこの挙動を直接検証する。
''' 全サイズ一括書き出しは有料版の機能で、本コードには含まれない。
''' </summary>
Public Module ExportService

    Public Function DefaultFileName(spec As ImageSizeSpec) As String
        Return $"announce_{spec.Width}x{spec.Height}.png"
    End Function

    Public Function ResolveOutputPath(directory As String, spec As ImageSizeSpec,
                                      overwrite As Boolean) As String
        Dim candidate = Path.Combine(directory, DefaultFileName(spec))
        If overwrite OrElse Not File.Exists(candidate) Then Return candidate
        Dim stem = Path.GetFileNameWithoutExtension(candidate)
        Dim ext = Path.GetExtension(candidate)
        Dim i As Integer = 1
        Do
            candidate = Path.Combine(directory, $"{stem}_{i}{ext}")
            i += 1
        Loop While File.Exists(candidate)
        Return candidate
    End Function

    Public Function ExistsIn(directory As String, spec As ImageSizeSpec) As Boolean
        Return File.Exists(Path.Combine(directory, DefaultFileName(spec)))
    End Function

    ''' <summary>選択した1サイズを書き出し、実際に保存したパスを返す。</summary>
    Public Function ExportSingle(model As AnnounceModel, directory As String,
                                 spec As ImageSizeSpec,
                                 overwrite As Boolean) As String
        System.IO.Directory.CreateDirectory(directory)
        Dim path = ResolveOutputPath(directory, spec, overwrite)
        TemplateRenderer.SavePng(model, spec, path)
        Return path
    End Function
End Module
