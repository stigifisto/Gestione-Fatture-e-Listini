Imports System.Text.RegularExpressions

''' <summary>
''' Tipo di listino per i fornitori con una sola voce in combo: Aia lo riconosce dal nome del file
''' (con la finestra di scelta se il nome non basta), Inalca lo fa sempre scegliere all'utente.
''' </summary>
Public Module ModuloSceltaListino

    ' --- Aia (fornitore AS400 00000004): i nomi dei tipi sono quelli registrati in LISDATINI.LIATIP ---
    Public Const TipoAia As String = "Aia"                       ' listino 01, promo P1
    Public Const TipoAiaMdNord As String = "Aia MD Nord"         ' listino 02, promo P2
    Public Const TipoAiaMdSud As String = "Aia MD Sud"           ' listino 03, promo P3
    Public Const TipoAiaCoopSicilia As String = "Aia Coop Sicilia" ' listino 04, promo P4

    ''' <summary>
    ''' Tipo di listino Aia dal nome del file, Nothing se non riconosciuto:
    ''' "MD_Nord" -> 02, "MD_Sud" -> 03, "COOP_SICILIA" -> 04, "N8" -> 01
    ''' (es. GUARDAMIGLIO_Listino_N8__del_19_09_2026.PDF, GUARDAMIGLIO___MD_SUD_Listino_nE__del_05_09_2026.PDF).
    ''' </summary>
    Public Function TipoListinoAia(percorso As String) As String
        Dim nome As String = IO.Path.GetFileNameWithoutExtension(percorso).ToUpperInvariant()
        If Regex.IsMatch(nome, "MD[\s_-]*NORD") Then Return TipoAiaMdNord
        If Regex.IsMatch(nome, "MD[\s_-]*SUD") Then Return TipoAiaMdSud
        If Regex.IsMatch(nome, "COOP[\s_-]*SICILIA") Then Return TipoAiaCoopSicilia
        If Regex.IsMatch(nome, "(?<![A-Z0-9])N8(?![0-9])") Then Return TipoAia
        Return Nothing
    End Function

    ''' <summary>Tipo di listino Aia dal nome del file o, se non riconosciuto, scelto da un elenco. Nothing se si annulla.</summary>
    Public Function TipoListinoAiaOScelta(owner As IWin32Window, percorso As String) As String
        Dim tipo As String = TipoListinoAia(percorso)
        If tipo IsNot Nothing Then Return tipo
        Return ScegliTipoListino(owner, "Listino Aia", percorso, New List(Of (Tipo As String, Testo As String)) From {
            (TipoAia, "Aia (N8) - listino 01, promozioni P1"),
            (TipoAiaMdNord, "Aia MD Nord - listino 02, promozioni P2"),
            (TipoAiaMdSud, "Aia MD Sud - listino 03, promozioni P3"),
            (TipoAiaCoopSicilia, "Aia Coop Sicilia - listino 04, promozioni P4")})
    End Function

    ''' <summary>Finestra con l'elenco dei listini possibili per il file. Nothing se si annulla.</summary>
    Public Function ScegliTipoListino(owner As IWin32Window, titolo As String, percorso As String,
                                      scelte As List(Of (Tipo As String, Testo As String)),
                                      Optional messaggio As String = "Dal nome del file non riconosco il tipo di listino. Scegli il listino da caricare:") As String
        Using frm As New Form With {
                .Text = titolo, .FormBorderStyle = FormBorderStyle.FixedDialog, .MaximizeBox = False, .MinimizeBox = False,
                .StartPosition = FormStartPosition.CenterParent, .ClientSize = New Drawing.Size(560, 120 + scelte.Count * 26), .ShowInTaskbar = False}
            Dim lbl As New Label With {.AutoSize = False, .Location = New Drawing.Point(12, 10), .Size = New Drawing.Size(536, 52),
                .Text = "File: " & IO.Path.GetFileName(percorso) & vbCrLf & vbCrLf & messaggio}
            frm.Controls.Add(lbl)
            Dim radio As New List(Of RadioButton)()
            For i As Integer = 0 To scelte.Count - 1
                Dim rb As New RadioButton With {.Text = scelte(i).Testo, .AutoSize = True, .Location = New Drawing.Point(20, 70 + i * 26), .Tag = scelte(i).Tipo}
                radio.Add(rb)
                frm.Controls.Add(rb)
            Next
            Dim btnOk As New Button With {.Text = "OK", .DialogResult = DialogResult.OK, .Size = New Drawing.Size(90, 28),
                .Location = New Drawing.Point(frm.ClientSize.Width - 200, frm.ClientSize.Height - 40), .Enabled = False}
            Dim btnAnnulla As New Button With {.Text = "Annulla", .DialogResult = DialogResult.Cancel, .Size = New Drawing.Size(90, 28),
                .Location = New Drawing.Point(frm.ClientSize.Width - 102, frm.ClientSize.Height - 40)}
            For Each rb In radio
                AddHandler rb.CheckedChanged, Sub() btnOk.Enabled = radio.Any(Function(r) r.Checked)
                AddHandler rb.DoubleClick, Sub() frm.DialogResult = DialogResult.OK
            Next
            frm.Controls.AddRange(New Control() {btnOk, btnAnnulla})
            frm.AcceptButton = btnOk
            frm.CancelButton = btnAnnulla
            If frm.ShowDialog(owner) <> DialogResult.OK Then Return Nothing
            Dim scelto = radio.FirstOrDefault(Function(r) r.Checked)
            Return If(scelto Is Nothing, Nothing, CStr(scelto.Tag))
        End Using
    End Function

End Module
