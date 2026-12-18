Imports System.IO
Imports Panza.Extensions
Imports Panza.Extensions.Hardware

Namespace Hardware

    ''' <summary>
    ''' Extension imprimante PDF pour Panza Caisse.
    ''' Hérite de PosPrinter (classe abstraite qui hérite déjà de ExtensionBase).
    ''' Génère un fichier PDF par transaction dans {CheminProjet}\transactions\.
    ''' </summary>
    Public Class PdfPosPrinter
        Inherits PosPrinter

        Private _builder As New PdfReceiptBuilder()
        Private _transactionPrint As Boolean

        ' Découverte automatique par ExtensionBase via réflexion
        Private Property CheminProjet As New ConfigDataEntry(
            "CHEMIN_PROJET",
            "Chemin du dossier de sortie des PDFs (sous-dossier 'transactions' sera créé)",
            defaultValue:="")

        ' ── ExtensionBase : membres abstraits ────────────────────────

        Public Overrides ReadOnly Property DisplayName As String
            Get
                Return "Imprimante PDF"
            End Get
        End Property

        ' ── PosPrinter : membres abstraits ───────────────────────────

        Public Overrides ReadOnly Property CharsPerLine As Integer
            Get
                Return 42
            End Get
        End Property

        Public Overrides ReadOnly Property DeviceStatus As String
            Get
                Return "Online"
            End Get
        End Property

        Public Overrides WriteOnly Property TransactionPrint As Boolean
            Set(value As Boolean)
                _transactionPrint = value
            End Set
        End Property

        Public Overrides Sub Init()
            Try
                Directory.CreateDirectory(DossierTransactions)
            Catch ex As Exception
                Log("[PDF] Init — impossible de créer le dossier : " & ex.Message)
            End Try
        End Sub

        Public Overrides Sub Close()
        End Sub

        ''' <summary>Ajoute une ligne (appelé aussi par PrintLine de la classe de base).</summary>
        Public Overrides Sub Print(text As String, Optional style As PrintStyle = 0)
            _builder.AjouterLigne(If(text, ""), style)
        End Sub

        Public Overrides Sub PrintImage(image As System.Drawing.Image)
            If image IsNot Nothing Then
                _builder.AjouterImage(New System.Drawing.Bitmap(image))
            End If
        End Sub

        Public Overrides Sub LineFeed()
            _builder.AjouterLigneFeed()
        End Sub

        ''' <summary>
        ''' Fin de transaction : génère le PDF et réinitialise le builder.
        ''' Nom : yyyy-MM-dd HH-mm-ss.fff.pdf
        ''' </summary>
        Public Overrides Sub FeedAndPaperCut()
            Try
                Directory.CreateDirectory(DossierTransactions)
                Dim fichier = Path.Combine(DossierTransactions,
                    DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss.fff") & ".pdf")
                _builder.SauvegarderPdf(fichier)
                Log("[PDF] Reçu généré : " & fichier)
            Catch ex As Exception
                Log("[PDF] FeedAndPaperCut — erreur : " & ex.Message)
            Finally
                _builder = New PdfReceiptBuilder()
            End Try
        End Sub

        ' ── Chemin de sortie ──────────────────────────────────────────

        ''' <summary>
        ''' Dossier absolu de sortie = {CheminProjet}\transactions\.
        ''' Repli sur {AppDir}\transactions\ si CheminProjet vide.
        ''' </summary>
        Public ReadOnly Property DossierTransactions As String
            Get
                Dim base = CheminProjet.Get()
                If String.IsNullOrWhiteSpace(base) Then
                    base = AppDomain.CurrentDomain.BaseDirectory
                End If
                Return Path.Combine(base, "transactions")
            End Get
        End Property

    End Class

End Namespace
