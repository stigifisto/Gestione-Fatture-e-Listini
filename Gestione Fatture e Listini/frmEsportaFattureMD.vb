Public Class frmEsportaFattureMD

    Private dtRighe As DataTable
    Private filtroDal As Date
    Private filtroAl As Date
    Private filtroPerImportazione As Boolean

    Private ReadOnly ColonneVisibili As String() = {
        "NumeroFattura", "DataFattura", "TipoDocumento", "CodiceMD", "Magazzino", "NumeroLinea",
        "CodiceArticolo", "UM", "Quantita", "PrezzoUnitario", "NumeroBolla", "DataBolla",
        "ImportoTotaleDocumento", "Anomalia", "Record"}

    Private Sub frmEsportaFattureMD_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Dim oggi As Date = Date.Today
        dtpDal.Value = New Date(oggi.Year, oggi.Month, 1)
        dtpAl.Value = oggi
        dgvAnteprima.DefaultCellStyle.Font = New Font("Segoe UI", 9)
    End Sub

    Private Sub rbDataImportazione_CheckedChanged(sender As Object, e As EventArgs) Handles rbDataImportazione.CheckedChanged
        ' Per data importazione si sceglie un solo giorno, per data fattura un intervallo dal-al
        Dim puntuale As Boolean = rbDataImportazione.Checked
        lblDal.Text = If(puntuale, "Il", "Dal")
        lblAl.Visible = Not puntuale
        dtpAl.Visible = Not puntuale
    End Sub

    Private Sub btnCarica_Click(sender As Object, e As EventArgs) Handles btnCarica.Click
        If rbDataFattura.Checked AndAlso dtpAl.Value.Date < dtpDal.Value.Date Then
            MessageBox.Show("La data finale è precedente alla data iniziale.", "Export fatture MD",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Cursor = Cursors.WaitCursor
        btnCarica.Enabled = False
        btnEsporta.Enabled = False
        Try
            filtroDal = dtpDal.Value.Date
            filtroAl = If(rbDataImportazione.Checked, filtroDal, dtpAl.Value.Date)
            filtroPerImportazione = rbDataImportazione.Checked
            dtRighe = CaricaRigheFattureMD(filtroDal, filtroAl, rbDataImportazione.Checked)
            MostraAnteprima()
        Catch ex As Exception
            MessageBox.Show("Errore durante il caricamento delle fatture MD:" & vbCrLf & ex.Message,
                            "Export fatture MD", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            btnCarica.Enabled = True
            Cursor = Cursors.Default
        End Try
    End Sub

    Private Sub chkSoloAnomalie_CheckedChanged(sender As Object, e As EventArgs) Handles chkSoloAnomalie.CheckedChanged
        If dtRighe IsNot Nothing Then MostraAnteprima()
    End Sub

    Private Sub MostraAnteprima()
        Dim vista As New DataView(dtRighe)
        If chkSoloAnomalie.Checked Then vista.RowFilter = "Anomalia <> ''"

        dgvAnteprima.DataSource = vista
        For Each col As DataGridViewColumn In dgvAnteprima.Columns
            col.Visible = ColonneVisibili.Contains(col.Name)
        Next
        For i As Integer = 0 To ColonneVisibili.Length - 1
            dgvAnteprima.Columns(ColonneVisibili(i)).DisplayIndex = i
        Next
        dgvAnteprima.Columns("DataFattura").DefaultCellStyle.Format = "dd/MM/yyyy"
        dgvAnteprima.Columns("Quantita").DefaultCellStyle.Format = "N2"
        dgvAnteprima.Columns("PrezzoUnitario").DefaultCellStyle.Format = "N4"
        dgvAnteprima.Columns("ImportoTotaleDocumento").DefaultCellStyle.Format = "N2"
        dgvAnteprima.Columns("ImportoTotaleDocumento").HeaderText = "Importo fattura"
        dgvAnteprima.Columns("Record").DefaultCellStyle.Font = New Font("Consolas", 9)
        dgvAnteprima.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.DisplayedCells)

        For Each r As DataGridViewRow In dgvAnteprima.Rows
            If r.Cells("Anomalia").Value IsNot Nothing AndAlso r.Cells("Anomalia").Value.ToString() <> "" Then
                r.DefaultCellStyle.BackColor = Color.MistyRose
            End If
        Next

        Dim fatture As Integer = dtRighe.AsEnumerable().Select(Function(r) r.Field(Of Integer)("ID_Fattura")).Distinct().Count()
        Dim anomalie As Integer = dtRighe.AsEnumerable().Count(Function(r) r.Field(Of String)("Anomalia") <> "")
        lblRiepilogo.Text = $"Fatture: {fatture}   Righe: {dtRighe.Rows.Count}   Righe con anomalie: {anomalie}"
        lblRiepilogo.ForeColor = If(anomalie > 0, Color.DarkRed, SystemColors.ControlText)
        btnEsporta.Enabled = dtRighe.Rows.Count > 0
    End Sub

    Private Sub btnEsporta_Click(sender As Object, e As EventArgs) Handles btnEsporta.Click
        If dtRighe Is Nothing OrElse dtRighe.Rows.Count = 0 Then Return

        Dim anomalie As Integer = dtRighe.AsEnumerable().Count(Function(r) r.Field(Of String)("Anomalia") <> "")
        Dim includiAnomalie As Boolean = True
        If anomalie > 0 Then
            Dim risposta As DialogResult = MessageBox.Show(
                $"Ci sono {anomalie} righe con anomalie (evidenziate in rosso)." & vbCrLf & vbCrLf &
                "Sì = esporta comunque anche queste righe" & vbCrLf &
                "No = esporta solo le righe senza anomalie" & vbCrLf &
                "Annulla = non esportare",
                "Export fatture MD", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning)
            If risposta = DialogResult.Cancel Then Return
            includiAnomalie = (risposta = DialogResult.Yes)
        End If

        Using sfd As New SaveFileDialog()
            sfd.Filter = "File di testo (*.txt)|*.txt|Tutti i file (*.*)|*.*"
            sfd.FileName = If(filtroPerImportazione,
                              $"FattureMD_importate_{filtroDal:yyyyMMdd}.txt",
                              $"FattureMD_{filtroDal:yyyyMMdd}_{filtroAl:yyyyMMdd}.txt")
            sfd.Title = "Salva il file per la contabilità"
            If sfd.ShowDialog(Me) <> DialogResult.OK Then Return

            Try
                Dim scritte As Integer = ScriviFileMD(dtRighe, sfd.FileName, includiAnomalie)
                MessageBox.Show($"File creato: {sfd.FileName}" & vbCrLf & $"Righe scritte: {scritte}",
                                "Export fatture MD", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                MessageBox.Show("Errore durante la scrittura del file:" & vbCrLf & ex.Message,
                                "Export fatture MD", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

End Class
