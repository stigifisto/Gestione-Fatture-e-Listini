''' <summary>
''' Elenco delle importazioni di listino registrate su AS400 (GEST_GUA.LISDATINI) con
''' l'eliminazione di quella selezionata (vedi ModuloEliminaImportazioneListino).
''' </summary>
Public Class frmEliminaImportazioneListino

    Private Const Titolo As String = "Elimina importazione listino"
    Private dtImportazioni As DataTable

    Private Async Sub frmEliminaImportazioneListino_Shown(sender As Object, e As EventArgs) Handles MyBase.Shown
        Await CaricaElenco()
    End Sub

    Private Async Sub btnAggiorna_Click(sender As Object, e As EventArgs) Handles btnAggiorna.Click
        Await CaricaElenco()
    End Sub

    Private Async Function CaricaElenco() As Task
        Cursor = Cursors.WaitCursor
        btnAggiorna.Enabled = False
        btnElimina.Enabled = False
        lblRiepilogo.Text = "Lettura importazioni da AS400..."
        Try
            dtImportazioni = Await Task.Run(Function() GetImportazioniRegistrate())
            dgvImportazioni.DataSource = New DataView(dtImportazioni)
            dgvImportazioni.Columns("Decorrenza").DefaultCellStyle.Format = "dd/MM/yyyy"
            dgvImportazioni.Columns("TipoListino").HeaderText = "Tipo listino"
            dgvImportazioni.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.AllCells)
            ApplicaFiltro()
        Catch ex As Exception
            lblRiepilogo.Text = ""
            MessageBox.Show("Errore nella lettura delle importazioni da AS400:" & vbCrLf & ex.Message,
                            Titolo, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            btnAggiorna.Enabled = True
            Cursor = Cursors.Default
        End Try
    End Function

    Private Sub txtFiltro_TextChanged(sender As Object, e As EventArgs) Handles txtFiltro.TextChanged
        ApplicaFiltro()
    End Sub

    Private Sub ApplicaFiltro()
        Dim vista = TryCast(dgvImportazioni.DataSource, DataView)
        If vista Is Nothing Then Return
        Dim testo As String = txtFiltro.Text.Trim().Replace("'", "''").Replace("[", "[[]").Replace("%", "[%]").Replace("*", "[*]")
        vista.RowFilter = If(testo = "", "", $"Fornitore LIKE '%{testo}%' OR TipoListino LIKE '%{testo}%'")
        lblRiepilogo.Text = $"Importazioni: {vista.Count}"
        btnElimina.Enabled = vista.Count > 0
    End Sub

    Private Async Sub btnElimina_Click(sender As Object, e As EventArgs) Handles btnElimina.Click
        If dgvImportazioni.CurrentRow Is Nothing Then Return
        Dim riga As DataRowView = CType(dgvImportazioni.CurrentRow.DataBoundItem, DataRowView)
        Dim imp As New ImportazioneListino With {
            .Liasoc = riga("Societa").ToString(),
            .Lialis = riga("Listino").ToString(),
            .Liaval = riga("Valuta").ToString(),
            .Liafor = riga("Fornitore").ToString(),
            .Liadai = CDate(riga("Decorrenza")).Date
        }
        Dim tipoScelto As String = riga("TipoListino").ToString()

        Cursor = Cursors.WaitCursor
        btnElimina.Enabled = False
        btnAggiorna.Enabled = False
        Try
            lblRiepilogo.Text = "Verifica di cosa verrà eliminato..."
            Dim an As AnalisiEliminazione = Await Task.Run(Function() AnalizzaEliminazione(imp))
            Cursor = Cursors.Default

            Dim avviso As String = ""
            Dim altriTipi = an.TipiRegistrati.Where(Function(t) Not String.Equals(t, tipoScelto, StringComparison.OrdinalIgnoreCase)).ToList()
            If altriTipi.Count > 0 Then
                avviso = vbCrLf & vbCrLf & "ATTENZIONE: alla stessa decorrenza sono registrati anche " & String.Join(", ", altriTipi) &
                         ". Su AS400 le righe di prezzo non distinguono il tipo di listino: verranno eliminati tutti " &
                         "e andranno ricaricati."
            End If

            If MessageBox.Show("Verrà eliminata questa importazione:" & vbCrLf & vbCrLf & an.Descrizione() & avviso & vbCrLf & vbCrLf &
                               "L'operazione non si può annullare. Procedere?",
                               Titolo, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) = DialogResult.No Then
                Return
            End If

            Cursor = Cursors.WaitCursor
            lblRiepilogo.Text = "Eliminazione in corso..."
            Dim esito As String = Await Task.Run(Function() EseguiEliminazione(an))
            Cursor = Cursors.Default
            MessageBox.Show(esito, Titolo, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Await CaricaElenco()
        Catch ex As Exception
            Cursor = Cursors.Default
            MessageBox.Show("Errore durante l'eliminazione (le modifiche sono state annullate):" & vbCrLf & ex.Message,
                            Titolo, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            Cursor = Cursors.Default
            btnAggiorna.Enabled = True
            ApplicaFiltro()
        End Try
    End Sub

End Class
