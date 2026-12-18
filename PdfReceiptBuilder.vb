Imports System.Collections.Generic
Imports System.Drawing
Imports System.Drawing.Imaging
Imports System.IO
Imports PdfSharp.Drawing
Imports PdfSharp.Pdf
Imports Panza.Extensions.Hardware

Namespace Hardware

    ''' <summary>
    ''' Accumule les éléments d'un reçu thermique et génère un PDF à l'appel de SauvegarderPdf.
    ''' Largeur standard 80mm, police Courier New monospace pour reproduire le rendu thermique.
    ''' </summary>
    Friend Class PdfReceiptBuilder

        Private ReadOnly _items As New List(Of ReceiptItem)()

        ' ── Dimensions (points typographiques, 1pt = 1/72 po) ──────────
        ' 80mm = 226.77pt  |  marges 3mm = 8.50pt  |  utile ≈ 209.77pt
        Private Const PageWidthPt As Double = 226.77
        Private Const MarginPt    As Double = 8.50
        Private Const UsablePt    As Double = PageWidthPt - 2 * MarginPt

        ' Police Courier New : largeur car = 0.6 × taille
        ' 0.6 × 8.5 × 42 ≈ 214pt ≃ UsablePt → 42 car. par ligne
        ' Taille unique pour Normal/Gras (seul le poids de police change, pas la taille) —
        ' DoubleWide est un vrai étirement horizontal ×2 (ScaleTransform), pas une police plus grosse,
        ' pour que le calcul en nombre de caractères (MakePrintString côté Caisse) reste valide dans tous les cas.
        Private Const FontSizeNormal As Double = 8.5
        Private Const LineHNormal    As Double = 11.5
        Private Const LineHDouble    As Double = 15.0
        Private Const ImgPadPt       As Double = 4.0

        ' PrintStyle flags (valeurs réelles de l'enum) :
        ' Bold=1, Italic=2, Underline=4, DoubleWide=8, Center=16, Right=32

        ' ── API publique ────────────────────────────────────────────────

        Public Sub AjouterLigne(text As String, style As PrintStyle)
            _items.Add(New ReceiptItem With {.Type = RType.Ligne, .Texte = If(text, ""), .Style = style})
        End Sub

        Public Sub AjouterImage(bitmap As Bitmap)
            _items.Add(New ReceiptItem With {.Type = RType.Image, .Bitmap = New Bitmap(bitmap)})
        End Sub

        Public Sub AjouterLigneFeed()
            _items.Add(New ReceiptItem With {.Type = RType.Feed})
        End Sub

        ''' <summary>
        ''' Génère le PDF sur disque et libère les bitmaps accumulés.
        ''' </summary>
        Public Sub SauvegarderPdf(cheminFichier As String)
            If _items.Count = 0 Then Return

            Dim totalH As Double = MarginPt
            For Each item In _items
                totalH += HauteurItem(item)
            Next
            totalH += MarginPt

            Dim doc As New PdfDocument()
            doc.Info.Title   = "Reçu " & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            doc.Info.Creator = "Panza Caisse — Imprimante PDF"

            Dim page = doc.AddPage()
            page.Width  = XUnit.FromPoint(PageWidthPt)
            page.Height = XUnit.FromPoint(Math.Max(totalH, XUnit.FromMillimeter(50).Point))

            Using gfx = XGraphics.FromPdfPage(page)
                Dim y As Double = MarginPt
                For Each item In _items
                    y += RendreItem(gfx, item, y)
                Next
            End Using

            doc.Save(cheminFichier)
            doc.Dispose()

            For Each item In _items
                If item.Bitmap IsNot Nothing Then item.Bitmap.Dispose()
            Next
        End Sub

        ' ── Helpers privés ──────────────────────────────────────────────

        Private Function HauteurItem(item As ReceiptItem) As Double
            Select Case item.Type
                Case RType.Feed  : Return LineHNormal / 2
                Case RType.Image
                    If item.Bitmap Is Nothing Then Return 0
                    Dim scale = Math.Min(1.0, UsablePt / item.Bitmap.Width)
                    Return item.Bitmap.Height * scale + ImgPadPt * 2
                Case RType.Ligne
                    If (item.Style And PrintStyle.DoubleWide) <> 0 Then Return LineHDouble
                    Return LineHNormal
                Case Else : Return 0
            End Select
        End Function

        Private Function RendreItem(gfx As XGraphics, item As ReceiptItem, y As Double) As Double
            Select Case item.Type

                Case RType.Feed
                    Return LineHNormal / 2

                Case RType.Image
                    If item.Bitmap Is Nothing Then Return 0
                    Dim ms As New MemoryStream()
                    item.Bitmap.Save(ms, ImageFormat.Png)
                    ms.Position = 0
                    Dim xImg = XImage.FromStream(ms)
                    Dim scale = Math.Min(1.0, UsablePt / xImg.PixelWidth)
                    Dim w = xImg.PixelWidth  * scale
                    Dim h = xImg.PixelHeight * scale
                    Dim xPos = MarginPt + (UsablePt - w) / 2
                    gfx.DrawImage(xImg, xPos, y + ImgPadPt, w, h)
                    xImg.Dispose()
                    ms.Dispose()
                    Return h + ImgPadPt * 2

                Case RType.Ligne
                    Dim isDouble = (item.Style And PrintStyle.DoubleWide) <> 0
                    Dim isBold   = (item.Style And PrintStyle.Bold)       <> 0
                    Dim isCenter = (item.Style And PrintStyle.Center)     <> 0
                    Dim isRight  = (item.Style And PrintStyle.Right)      <> 0
                    Dim isUnder  = (item.Style And PrintStyle.Underline)  <> 0

                    Dim lineH  = If(isDouble, LineHDouble, LineHNormal)
                    Dim scaleX = If(isDouble, 2.0, 1.0)

                    Dim xStyle = XFontStyle.Regular
                    If isBold  Then xStyle = xStyle Or XFontStyle.Bold
                    If isUnder Then xStyle = xStyle Or XFontStyle.Underline

                    ' Toujours mesurer/dessiner à la taille normale : la largeur double (DoubleWide)
                    ' vient de l'étirement horizontal ci-dessous, pas d'une police plus grosse.
                    Dim font       = New XFont("Courier New", FontSizeNormal, xStyle)
                    Dim baseWidth  = gfx.MeasureString(item.Texte, font).Width
                    Dim renderedWidth = baseWidth * scaleX

                    Dim xPos As Double
                    If isCenter Then
                        xPos = MarginPt + (UsablePt - renderedWidth) / 2
                    ElseIf isRight Then
                        xPos = MarginPt + UsablePt - renderedWidth
                    Else
                        xPos = MarginPt
                    End If

                    gfx.Save()
                    gfx.TranslateTransform(xPos, y + FontSizeNormal)
                    gfx.ScaleTransform(scaleX, 1.0)
                    gfx.DrawString(item.Texte, font, XBrushes.Black, New XPoint(0, 0))
                    gfx.Restore()
                    Return lineH

                Case Else : Return 0
            End Select
        End Function

        ' ── Types internes ──────────────────────────────────────────────

        Private Enum RType
            Ligne
            Image
            Feed
        End Enum

        Private Class ReceiptItem
            Public Property Type   As RType
            Public Property Texte  As String = ""
            Public Property Style  As PrintStyle
            Public Property Bitmap As Bitmap
        End Class

    End Class

End Namespace
