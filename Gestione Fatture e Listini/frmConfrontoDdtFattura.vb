''' <summary>
''' Lista dei DDT di una fattura con il relativo importo, export in Excel e confronto con la lista
''' DDT fornita dal fornitore in un file Excel (vedi ModuloConfrontoDdtFattura).
''' </summary>
Public Class frmConfrontoDdtFattura
    Inherits Form

    Private ReadOnly idFattura As Integer
    Private testata As TestataFattura
    Private ddt As List(Of DdtFattura)
    Private righeFile As List(Of RigaFileFornitore)
    Private righeScartate As New List(Of String)
    Private confronto As List(Of RigaConfronto)
    Private descrizioneConfronto As String = ""

    Private ReadOnly lblFattura As New Label With {.AutoSize = True, .Font = New Font("Segoe UI", 10, FontStyle.Bold), .Location = New Point(12, 10)}
    Private ReadOnly rbImponibile As New RadioButton With {.Text = "Imponibile", .Checked = True, .AutoSize = True, .Location = New Point(105, 44)}
    Private ReadOnly rbIvato As New RadioButton With {.Text = "Totale IVA inclusa", .AutoSize = True, .Location = New Point(195, 44)}
    Private ReadOnly btnConfronta As New Button With {.Text = "CONFRONTA CON FILE FORNITORE...", .Size = New Size(230, 28), .Location = New Point(330, 39)}
    Private ReadOnly btnEsporta As New Button With {.Text = "ESPORTA EXCEL...", .Size = New Size(150, 28), .Location = New Point(570, 39)}
    Private ReadOnly chkSoloDifferenze As New CheckBox With {.Text = "Solo differenze", .AutoSize = True, .Location = New Point(735, 45), .Enabled = False}
    Private ReadOnly tabs As New TabControl With {.Dock = DockStyle.Fill}
    Private ReadOnly tabDdt As New TabPage("DDT fattura")
    Private ReadOnly tabConfronto As New TabPage("Confronto")
    Private ReadOnly dgvDdt As DataGridView = NuovaGriglia()
    Private ReadOnly dgvConfronto As DataGridView = NuovaGriglia()
    Private ReadOnly lblRiepilogo As New Label With {.Dock = DockStyle.Bottom, .Height = 40, .Padding = New Padding(10, 4, 10, 0)}

    Public Sub New(idFattura As Integer)
        Me.idFattura = idFattura
        Text = "DDT della fattura e confronto con il fornitore"
        ClientSize = New Size(1000, 620)
        MinimumSize = New Size(860, 400)
        StartPosition = FormStartPosition.CenterParent

        Dim pnlAlto As New Panel With {.Dock = DockStyle.Top, .Height = 76}
        pnlAlto.Controls.AddRange(New Control() {
            lblFattura, New Label With {.Text = "Confronto su:", .AutoSize = True, .Location = New Point(12, 46)},
            rbImponibile, rbIvato, btnConfronta, btnEsporta, chkSoloDifferenze})
        tabDdt.Controls.Add(dgvDdt)
        tabConfronto.Controls.Add(dgvConfronto)
        tabs.TabPages.Add(tabDdt)
        tabs.TabPages.Add(tabConfronto)
        Controls.Add(tabs)
        Controls.Add(lblRiepilogo)
        Controls.Add(pnlAlto)

        AddHandler Shown, AddressOf CaricaFattura
        AddHandler btnConfronta.Click, AddressOf ConfrontaClick
        AddHandler btnEsporta.Click, AddressOf EsportaClick
        AddHandler rbImponibile.CheckedChanged, Sub() If confronto IsNot Nothing Then EseguiConfronto()
        AddHandler chkSoloDifferenze.CheckedChanged, Sub() MostraConfronto()
        AddHandler tabs.SelectedIndexChanged, Sub() AggiornaRiepilogo()
    End Sub

    Private Shared Function NuovaGriglia() As DataGridView
        Return New DataGridView With {
            .Dock = DockStyle.Fill, .ReadOnly = True, .AllowUserToAddRows = False, .AllowUserToDeleteRows = False,
            .RowHeadersVisible = False, .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            .AutoGenerateColumns = True, .BackgroundColor = SystemColors.Window}
    End Function

    Private Async Sub CaricaFattura(sender As Object, e As EventArgs)
        Cursor = Cursors.WaitCursor
        Try
            Await Task.Run(Sub()
                               testata = CaricaTestata(idFattura)
                               ddt = CaricaDdtFattura(idFattura)
                           End Sub)
            lblFattura.Text = $"{testata.Fornitore} — fattura {testata.NumeroFattura} del {testata.DataFattura:dd/MM/yyyy} — totale documento {testata.TotaleDocumento:N2}"

            Dim dt As New DataTable()
            dt.Columns.Add("Numero DDT", GetType(String))
            dt.Columns.Add("Data DDT", GetType(Date))
            dt.Columns.Add("Righe", GetType(Integer))
            dt.Columns.Add("Imponibile", GetType(Decimal))
            dt.Columns.Add("Totale IVA inclusa", GetType(Decimal))
            dt.Columns.Add("Note", GetType(String))
            For Each d In ddt
                dt.Rows.Add(d.Numero, If(d.Data.HasValue, CObj(d.Data.Value), DBNull.Value), d.Righe,
                            If(d.Imponibile.HasValue, CObj(d.Imponibile.Value), DBNull.Value),
                            If(d.TotaleIvato.HasValue, CObj(d.TotaleIvato.Value), DBNull.Value), d.Nota)
            Next
            dgvDdt.DataSource = dt
            FormattaColonne(dgvDdt, {"Data DDT"}, {"Imponibile", "Totale IVA inclusa"})
            For Each r As DataGridViewRow In dgvDdt.Rows
                If r.Cells("Note").Value.ToString() <> "" Then r.DefaultCellStyle.BackColor = Color.LightYellow
            Next
            AggiornaRiepilogo()
        Catch ex As Exception
            MessageBox.Show("Errore nel caricamento dei DDT della fattura:" & vbCrLf & ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            Close()
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

    Private Sub ConfrontaClick(sender As Object, e As EventArgs)
        If ddt Is Nothing Then Return
        Dim percorso As String
        Using ofd As New OpenFileDialog With {.Filter = "File Excel (*.xlsx;*.xls)|*.xlsx;*.xls|Tutti i file (*.*)|*.*", .Title = "File DDT del fornitore"}
            If ofd.ShowDialog(Me) <> DialogResult.OK Then Return
            percorso = ofd.FileName
        End Using

        Dim fileExcel As DataSet
        Try
            Cursor = Cursors.WaitCursor
            fileExcel = LeggiFileExcel(percorso)
        Catch ex As Exception
            MessageBox.Show("Impossibile leggere il file (se è aperto in Excel, chiudilo e riprova):" & vbCrLf & ex.Message,
                            Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return
        Finally
            Cursor = Cursors.Default
        End Try
        If fileExcel.Tables.Count = 0 Then
            MessageBox.Show("Il file non contiene fogli.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If

        Using frm As New frmImpostaConfrontoExcel(fileExcel, IO.Path.GetFileName(percorso))
            If frm.ShowDialog(Me) <> DialogResult.OK Then Return
            righeScartate = New List(Of String)()
            righeFile = EstraiRigheFile(frm.Foglio, frm.ColonnaDdt, frm.ColonnaImporto, frm.RigaIniziale, righeScartate)
            descrizioneConfronto = $"{IO.Path.GetFileName(percorso)}, {frm.Descrizione}"
        End Using

        If righeFile.Count = 0 Then
            MessageBox.Show("Nessun DDT con importo trovato nel file con le colonne e la riga scelte.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return
        End If
        EseguiConfronto()
        tabs.SelectedTab = tabConfronto
        If righeScartate.Count > 0 Then
            MessageBox.Show($"{righeScartate.Count} righe del file hanno un numero DDT ma un importo non numerico e sono state ignorate:" & vbCrLf &
                            String.Join(vbCrLf, righeScartate.Take(15)) & If(righeScartate.Count > 15, vbCrLf & "...", ""),
                            Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
        End If
    End Sub

    Private Sub EseguiConfronto()
        confronto = Confronta(ddt, righeFile, rbIvato.Checked)
        chkSoloDifferenze.Enabled = True
        MostraConfronto()
    End Sub

    Private Sub MostraConfronto()
        If confronto Is Nothing Then Return
        Dim dt As New DataTable()
        dt.Columns.Add("DDT fattura", GetType(String))
        dt.Columns.Add("Data DDT", GetType(Date))
        dt.Columns.Add("Importo fattura", GetType(Decimal))
        dt.Columns.Add("DDT file fornitore", GetType(String))
        dt.Columns.Add("Righe file", GetType(String))
        dt.Columns.Add("Importo file", GetType(Decimal))
        dt.Columns.Add("Differenza", GetType(Decimal))
        dt.Columns.Add("Esito", GetType(String))
        For Each c In confronto
            If chkSoloDifferenze.Checked AndAlso c.Esito = EsitoOk Then Continue For
            dt.Rows.Add(c.NumeroFattura, If(c.DataDdt.HasValue, CObj(c.DataDdt.Value), DBNull.Value),
                        If(c.ImportoFattura.HasValue, CObj(c.ImportoFattura.Value), DBNull.Value),
                        c.NumeroFile, c.RigheFile,
                        If(c.ImportoFile.HasValue, CObj(c.ImportoFile.Value), DBNull.Value),
                        If(c.Differenza.HasValue, CObj(c.Differenza.Value), DBNull.Value), c.Esito)
        Next
        dgvConfronto.DataSource = dt
        FormattaColonne(dgvConfronto, {"Data DDT"}, {"Importo fattura", "Importo file", "Differenza"})
        For Each r As DataGridViewRow In dgvConfronto.Rows
            Dim esito As String = r.Cells("Esito").Value.ToString()
            If esito <> EsitoOk Then r.DefaultCellStyle.BackColor = ColoreEsito(esito)
        Next
        AggiornaRiepilogo()
    End Sub

    Private Shared Sub FormattaColonne(dgv As DataGridView, colonneData As String(), colonneImporto As String())
        For Each nome In colonneData
            dgv.Columns(nome).DefaultCellStyle.Format = "dd/MM/yyyy"
        Next
        For Each nome In colonneImporto
            dgv.Columns(nome).DefaultCellStyle.Format = "N2"
            dgv.Columns(nome).DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        Next
        dgv.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.AllCells)
    End Sub

    Private Sub AggiornaRiepilogo()
        If ddt Is Nothing Then Return
        If tabs.SelectedTab Is tabConfronto AndAlso confronto IsNot Nothing Then
            Dim conta As Func(Of String, Integer) = Function(esito) confronto.Where(Function(c) c.Esito = esito).Count()
            Dim totFattura As Decimal = confronto.Sum(Function(c) If(c.ImportoFattura, 0D))
            Dim totFile As Decimal = confronto.Sum(Function(c) If(c.ImportoFile, 0D))
            lblRiepilogo.Text = $"OK: {conta(EsitoOk)}   Importo diverso: {conta(EsitoDifferenza)}   Solo in fattura: {conta(EsitoSoloFattura)}   " &
                                $"Solo nel file: {conta(EsitoSoloFile)}   Non determinabili: {conta(EsitoNonDeterminabile)}" & vbCrLf &
                                $"Totale fattura {totFattura:N2} — totale file {totFile:N2} — differenza {totFattura - totFile:N2}   ({If(rbIvato.Checked, "IVA inclusa", "imponibile")})"
        ElseIf tabs.SelectedTab Is tabConfronto Then
            lblRiepilogo.Text = "Premi ""Confronta con file fornitore..."" e scegli il file Excel del fornitore."
        Else
            Dim veri = ddt.Where(Function(d) d.Numero <> EtichettaSenzaDdt).ToList()
            lblRiepilogo.Text = $"DDT: {veri.Count}   Imponibile: {ddt.Sum(Function(d) If(d.Imponibile, 0D)):N2}   " &
                                $"Totale IVA inclusa: {ddt.Sum(Function(d) If(d.TotaleIvato, 0D)):N2}   " &
                                $"(totale documento {testata.TotaleDocumento:N2})"
        End If
    End Sub

    Private Sub EsportaClick(sender As Object, e As EventArgs)
        If ddt Is Nothing Then Return
        Using sfd As New SaveFileDialog With {
            .Filter = "File Excel (*.xlsx)|*.xlsx",
            .FileName = $"DDT fattura {PulisciNomeFile(testata.NumeroFattura)} {testata.DataFattura:yyyyMMdd}.xlsx"}
            If sfd.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                EsportaExcel(sfd.FileName, testata, ddt, confronto, descrizioneConfronto & If(confronto IsNot Nothing, $" ({If(rbIvato.Checked, "IVA inclusa", "imponibile")})", ""))
                If MessageBox.Show("File creato:" & vbCrLf & sfd.FileName & vbCrLf & vbCrLf & "Vuoi aprirlo?", Text,
                                   MessageBoxButtons.YesNo, MessageBoxIcon.Information) = DialogResult.Yes Then
                    Process.Start(sfd.FileName)
                End If
            Catch ex As Exception
                MessageBox.Show("Errore nella creazione del file (se è aperto in Excel, chiudilo e riprova):" & vbCrLf & ex.Message,
                                Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Shared Function PulisciNomeFile(testo As String) As String
        For Each c In IO.Path.GetInvalidFileNameChars()
            testo = testo.Replace(c, "-"c)
        Next
        Return testo
    End Function

End Class
