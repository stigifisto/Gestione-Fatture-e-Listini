Imports System.Data.SqlClient

''' <summary>
''' Permette di cercare, per fornitore e intervallo di data fattura, le fatture elettroniche
''' importate e di visualizzarle nel formato ministeriale a partire dal file XML archiviato.
''' </summary>
Public Class frmVisualizzaFatturaElettronica
    Private ReadOnly bindingFatture As New BindingSource()

    Private Sub frmVisualizzaFatturaElettronica_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        dtpDal.Value = DateTime.Now.AddMonths(-1)
        dtpAl.Value = DateTime.Now
        CaricaFornitori()
    End Sub

    ''' <summary>
    ''' Carica in cmbFornitori l'elenco dei cedenti/fornitori presenti nelle fatture elettroniche
    ''' importate, con possibilità di ricerca digitando la denominazione.
    ''' </summary>
    Private Sub CaricaFornitori()
        Dim sql As String = "SELECT DISTINCT CedenteIdCodice, CedenteDenominazione " &
                             "FROM Fatture_Testate " &
                             "ORDER BY CedenteDenominazione"

        Dim dtFornitori As New DataTable()

        Using conn As New SqlConnection(ModuloImportFattureXml.connectionString)
            Try
                Dim da As New SqlDataAdapter(sql, conn)
                da.Fill(dtFornitori)

                cmbFornitori.DisplayMember = "CedenteDenominazione"
                cmbFornitori.ValueMember = "CedenteIdCodice"
                cmbFornitori.DataSource = dtFornitori
                cmbFornitori.SelectedIndex = -1
            Catch ex As Exception
                MsgBox("Errore nel caricamento fornitori: " & ex.Message)
            End Try
        End Using
    End Sub

    ' La ricerca per numero parte poco dopo l'ultimo tasto premuto, non a ogni carattere
    Private WithEvents timerNumero As New Timer With {.Interval = 400}

    Private Sub txtNumeroFattura_TextChanged(sender As Object, e As EventArgs) Handles txtNumeroFattura.TextChanged
        timerNumero.Stop()
        timerNumero.Start()
    End Sub

    Private Sub timerNumero_Tick(sender As Object, e As EventArgs) Handles timerNumero.Tick
        timerNumero.Stop()
        AggiornaElenco(Nothing, EventArgs.Empty)
    End Sub

    Private Sub txtNumeroFattura_KeyDown(sender As Object, e As KeyEventArgs) Handles txtNumeroFattura.KeyDown
        If e.KeyCode = Keys.Enter Then
            e.SuppressKeyPress = True
            timerNumero.Stop()
            AggiornaElenco(Nothing, EventArgs.Empty)
        End If
    End Sub

    ''' <summary>
    ''' Aggiorna l'elenco delle fatture disponibili non appena viene impostato un fornitore
    ''' e/o cambia l'intervallo di data fattura. Se è indicato un numero fattura (anche parziale)
    ''' la ricerca è per numero, senza limiti di data e, se non è scelto un fornitore, in tutti i
    ''' fornitori.
    ''' </summary>
    Private Sub AggiornaElenco(sender As Object, e As EventArgs) Handles cmbFornitori.SelectedIndexChanged, dtpDal.ValueChanged, dtpAl.ValueChanged
        Dim numero As String = txtNumeroFattura.Text.Trim()
        Dim fornitoreScelto As Boolean = cmbFornitori.SelectedValue IsNot Nothing AndAlso Not IsDBNull(cmbFornitori.SelectedValue) AndAlso
                                         cmbFornitori.Text.Trim() <> ""

        If Not fornitoreScelto AndAlso numero = "" Then
            bindingFatture.DataSource = Nothing
            dgvFatture.DataSource = Nothing
            Return
        End If

        Dim condizioni As New List(Of String)()
        If fornitoreScelto Then condizioni.Add("CedenteIdCodice = @fornitore")
        If numero <> "" Then
            condizioni.Add("NumeroFattura LIKE @numero")
        Else
            condizioni.Add("DataFattura BETWEEN @dal AND @al")
        End If

        ' Senza fornitore la ricerca è su tutto l'archivio: si limitano i risultati
        Dim sql As String = "SELECT " & If(fornitoreScelto, "", "TOP 500 ") & "ID_Fattura, " &
                             If(fornitoreScelto, "", "CedenteDenominazione AS Fornitore, ") &
                             "NomeFile, NumeroFattura, DataFattura, ImportoTotaleDocumento " &
                             "FROM Fatture_Testate " &
                             "WHERE " & String.Join(" AND ", condizioni) & " " &
                             If(numero <> "", "ORDER BY DataFattura DESC, NumeroFattura", "ORDER BY DataFattura, NumeroFattura")

        Dim dt As New DataTable()

        Try
            Using conn As New SqlConnection(ModuloImportFattureXml.connectionString)
                Dim cmd As New SqlCommand(sql, conn)
                If fornitoreScelto Then cmd.Parameters.AddWithValue("@fornitore", cmbFornitori.SelectedValue.ToString())
                If numero <> "" Then
                    ' I caratteri speciali di LIKE vengono cercati letteralmente
                    cmd.Parameters.AddWithValue("@numero", "%" & numero.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") & "%")
                Else
                    cmd.Parameters.AddWithValue("@dal", dtpDal.Value.Date)
                    cmd.Parameters.AddWithValue("@al", dtpAl.Value.Date)
                End If

                Dim da As New SqlDataAdapter(cmd)
                da.Fill(dt)
            End Using
        Catch ex As Exception
            MessageBox.Show("Errore durante la ricerca delle fatture: " & ex.Message, "Errore", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        End Try

        bindingFatture.DataSource = dt
        dgvFatture.DataSource = bindingFatture
        If dt.Rows.Count = 1 Then dgvFatture.Rows(0).Selected = True

        If dgvFatture.Columns.Contains("DataFattura") Then
            dgvFatture.Columns("DataFattura").DefaultCellStyle.Format = "dd/MM/yyyy"
        End If
        If dgvFatture.Columns.Contains("ID_Fattura") Then dgvFatture.Columns("ID_Fattura").Visible = False
        If dgvFatture.Columns.Contains("ImportoTotaleDocumento") Then
            dgvFatture.Columns("ImportoTotaleDocumento").HeaderText = "Totale documento"
            dgvFatture.Columns("ImportoTotaleDocumento").DefaultCellStyle.Format = "N2"
        End If
    End Sub

    ' Con Ctrl/Maiusc+clic si possono selezionare più fatture da confrontare insieme con un file
    ' del fornitore che le contiene tutte
    Private Sub btnListaDdt_Click(sender As Object, e As EventArgs) Handles btnListaDdt.Click
        Dim ids = dgvFatture.SelectedRows.Cast(Of DataGridViewRow)().
            Select(Function(r) CInt(r.Cells("ID_Fattura").Value)).ToList()
        If ids.Count = 0 AndAlso dgvFatture.CurrentRow IsNot Nothing Then ids.Add(CInt(dgvFatture.CurrentRow.Cells("ID_Fattura").Value))
        If ids.Count = 0 Then
            MsgBox("Seleziona una o più fatture dalla griglia (Ctrl+clic o Maiusc+clic per selezionarne più di una).")
            Return
        End If

        If dgvFatture.Columns.Contains("Fornitore") Then
            Dim fornitori = dgvFatture.SelectedRows.Cast(Of DataGridViewRow)().
                Select(Function(r) r.Cells("Fornitore").Value.ToString()).Distinct().ToList()
            If fornitori.Count > 1 AndAlso MessageBox.Show(
                    "Le fatture selezionate sono di fornitori diversi:" & vbCrLf & String.Join(vbCrLf, fornitori) & vbCrLf & vbCrLf & "Procedere comunque?",
                    "Lista DDT", MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.No Then
                Return
            End If
        End If

        Using frm As New frmConfrontoDdtFattura(ids)
            frm.ShowDialog(Me)
        End Using
    End Sub

    Private Sub btnVisualizza_Click(sender As Object, e As EventArgs) Handles btnVisualizza.Click
        If dgvFatture.CurrentRow Is Nothing Then
            MsgBox("Seleziona una fattura dalla griglia.")
            Return
        End If

        Dim nomeFile As String = dgvFatture.CurrentRow.Cells("NomeFile").Value.ToString()
        Dim numeroFattura As String = dgvFatture.CurrentRow.Cells("NumeroFattura").Value.ToString()
        Dim percorsoFile As String = IO.Path.Combine(My.Settings.CartellaBackup, nomeFile)

        If Not IO.File.Exists(percorsoFile) Then
            MessageBox.Show("File XML non trovato nella cartella di backup:" & vbCrLf & percorsoFile, "Errore", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        End If

        Dim dataRicezione As Date? = OttieniDataRicezione(nomeFile)

        Using frm As New frmAnteprimaFattura(percorsoFile, $"Fattura {numeroFattura} — {nomeFile}", dataRicezione)
            frm.ShowDialog(Me)
        End Using
    End Sub

    ''' <summary>
    ''' Recupera, se disponibile, la data di ricezione della fattura (dal metadato SDI importato in
    ''' Fatture_Ricezione), mostrata nel formato compatto. Puramente informativa: se non disponibile
    ''' o in caso di errore, la fattura viene comunque visualizzata senza questo dato.
    ''' </summary>
    Private Function OttieniDataRicezione(nomeFile As String) As Date?
        Try
            Using conn As New SqlConnection(ModuloImportFattureXml.connectionString)
                conn.Open()
                Dim cmd As New SqlCommand("SELECT DataRicezione FROM Fatture_Ricezione WHERE NomeFile = @nome", conn)
                cmd.Parameters.AddWithValue("@nome", nomeFile)
                Dim risultato = cmd.ExecuteScalar()
                If risultato IsNot Nothing AndAlso Not IsDBNull(risultato) Then
                    Return Convert.ToDateTime(risultato)
                End If
            End Using
        Catch
        End Try
        Return Nothing
    End Function
End Class
