''' <summary>
''' Lista dei DDT di una o più fatture con il relativo importo, export in Excel e confronto con la
''' lista DDT fornita dal fornitore in un file Excel (vedi ModuloConfrontoDdtFattura). Nel
''' confronto si possono scegliere gli esiti da mostrare (ed esportare).
''' </summary>
Public Class frmConfrontoDdtFattura
    Inherits Form

    Private ReadOnly idFatture As List(Of Integer)
    Private testate As List(Of TestataFattura)
    Private ddt As List(Of DdtFattura)
    Private righeFile As List(Of RigaFileFornitore)
    Private righeScartate As New List(Of String)
    Private confronto As List(Of RigaConfronto)
    Private descrizioneConfronto As String = ""

    Private ReadOnly Esiti As String() = {EsitoOk, EsitoDifferenza, EsitoSoloFattura, EsitoSoloFile, EsitoNonDeterminabile}
    Private ReadOnly chkEsiti As New Dictionary(Of String, CheckBox)()

    Private ReadOnly lblFattura As New Label With {.AutoSize = True, .Font = New Font("Segoe UI", 10, FontStyle.Bold), .Location = New Point(12, 10)}
    Private ReadOnly rbImponibile As New RadioButton With {.Text = "Imponibile", .Checked = True, .AutoSize = True, .Location = New Point(105, 44)}
    Private ReadOnly rbIvato As New RadioButton With {.Text = "Totale IVA inclusa", .AutoSize = True, .Location = New Point(195, 44)}
    Private ReadOnly btnConfronta As New Button With {.Text = "CONFRONTA CON FILE FORNITORE...", .Size = New Size(230, 28), .Location = New Point(330, 39)}
    Private ReadOnly btnEsporta As New Button With {.Text = "ESPORTA EXCEL...", .Size = New Size(150, 28), .Location = New Point(570, 39)}
    Private ReadOnly pnlEsiti As New FlowLayoutPanel With {.Location = New Point(8, 72), .Size = New Size(980, 28), .Enabled = False,
                                                            .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right}
    Private ReadOnly tabs As New TabControl With {.Dock = DockStyle.Fill}
    Private ReadOnly tabDdt As New TabPage("DDT fattura")
    Private ReadOnly tabConfronto As New TabPage("Confronto")
    Private ReadOnly dgvDdt As DataGridView = NuovaGriglia()
    Private ReadOnly dgvConfronto As DataGridView = NuovaGriglia()
    Private ReadOnly lblRiepilogo As New Label With {.Dock = DockStyle.Bottom, .Height = 40, .Padding = New Padding(10, 4, 10, 0)}

    Public Sub New(idFattura As Integer)
        Me.New({idFattura})
    End Sub

    Public Sub New(idFatture As IEnumerable(Of Integer))
        Me.idFatture = idFatture.Distinct().ToList()
        Text = "DDT delle fatture e confronto con il fornitore"
        ClientSize = New Size(1060, 640)
        MinimumSize = New Size(900, 400)
        StartPosition = FormStartPosition.CenterParent

        pnlEsiti.Controls.Add(New Label With {.Text = "Mostra:", .AutoSize = True, .Margin = New Padding(4, 6, 4, 0)})
        For Each esito In Esiti
            Dim chk As New CheckBox With {.Text = esito, .Checked = True, .AutoSize = True, .Margin = New Padding(6, 4, 6, 0)}
            If esito <> EsitoOk Then chk.BackColor = ColoreEsito(esito)
            AddHandler chk.CheckedChanged, Sub() If Not impostandoEsiti Then MostraConfronto()
            chkEsiti(esito) = chk
            pnlEsiti.Controls.Add(chk)
        Next
        Dim lnkSoloAnomalie As New LinkLabel With {.Text = "solo anomalie", .AutoSize = True, .Margin = New Padding(14, 6, 4, 0)}
        AddHandler lnkSoloAnomalie.LinkClicked, Sub() ImpostaEsiti(Function(e) e <> EsitoOk)
        Dim lnkTutti As New LinkLabel With {.Text = "tutti", .AutoSize = True, .Margin = New Padding(6, 6, 4, 0)}
        AddHandler lnkTutti.LinkClicked, Sub() ImpostaEsiti(Function(e) True)
        pnlEsiti.Controls.Add(lnkSoloAnomalie)
        pnlEsiti.Controls.Add(lnkTutti)

        Dim pnlAlto As New Panel With {.Dock = DockStyle.Top, .Height = 104}
        pnlAlto.Controls.AddRange(New Control() {
            lblFattura, New Label With {.Text = "Confronto su:", .AutoSize = True, .Location = New Point(12, 46)},
            rbImponibile, rbIvato, btnConfronta, btnEsporta, pnlEsiti})
        tabDdt.Controls.Add(dgvDdt)
        tabConfronto.Controls.Add(dgvConfronto)
        tabs.TabPages.Add(tabDdt)
        tabs.TabPages.Add(tabConfronto)
        Controls.Add(tabs)
        Controls.Add(lblRiepilogo)
        Controls.Add(pnlAlto)

        AddHandler Shown, AddressOf CaricaFatture
        AddHandler btnConfronta.Click, AddressOf ConfrontaClick
        AddHandler btnEsporta.Click, AddressOf EsportaClick
        AddHandler rbImponibile.CheckedChanged, Sub() If confronto IsNot Nothing Then EseguiConfronto()
        AddHandler tabs.SelectedIndexChanged, Sub() AggiornaRiepilogo()
    End Sub

    Private ReadOnly Property PiuFatture As Boolean
        Get
            Return idFatture.Count > 1
        End Get
    End Property

    Private Shared Function NuovaGriglia() As DataGridView
        Return New DataGridView With {
            .Dock = DockStyle.Fill, .ReadOnly = True, .AllowUserToAddRows = False, .AllowUserToDeleteRows = False,
            .RowHeadersVisible = False, .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            .AutoGenerateColumns = True, .BackgroundColor = SystemColors.Window}
    End Function

    Private Async Sub CaricaFatture(sender As Object, e As EventArgs)
        Cursor = Cursors.WaitCursor
        Try
            Await Task.Run(Sub()
                               testate = idFatture.Select(Function(id) CaricaTestata(id)).ToList()
                               ddt = CaricaDdtFatture(testate)
                           End Sub)
            lblFattura.Text = DescriviFatture(testate)
            tabDdt.Text = If(PiuFatture, $"DDT delle {testate.Count} fatture", "DDT fattura")

            Dim dt As New DataTable()
            If PiuFatture Then dt.Columns.Add("Fattura", GetType(String))
            dt.Columns.Add("Numero DDT", GetType(String))
            dt.Columns.Add("Data DDT", GetType(Date))
            dt.Columns.Add("Righe", GetType(Integer))
            dt.Columns.Add("Imponibile", GetType(Decimal))
            dt.Columns.Add("Totale IVA inclusa", GetType(Decimal))
            dt.Columns.Add("Note", GetType(String))
            For Each d In ddt
                Dim valori As New List(Of Object)
                If PiuFatture Then valori.Add(d.Fattura)
                valori.AddRange({d.Numero, If(d.Data.HasValue, CObj(d.Data.Value), DBNull.Value), d.Righe,
                                 If(d.Imponibile.HasValue, CObj(d.Imponibile.Value), DBNull.Value),
                                 If(d.TotaleIvato.HasValue, CObj(d.TotaleIvato.Value), DBNull.Value), d.Nota})
                dt.Rows.Add(valori.ToArray())
            Next
            dgvDdt.DataSource = dt
            FormattaColonne(dgvDdt, {"Data DDT"}, {"Imponibile", "Totale IVA inclusa"})
            For Each r As DataGridViewRow In dgvDdt.Rows
                If r.Cells("Note").Value.ToString() <> "" Then r.DefaultCellStyle.BackColor = Color.LightYellow
            Next
            AggiornaRiepilogo()
        Catch ex As Exception
            MessageBox.Show("Errore nel caricamento dei DDT delle fatture:" & vbCrLf & ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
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
        For Each esito In Esiti
            Dim n As Integer = confronto.Where(Function(c) c.Esito = esito).Count()
            chkEsiti(esito).Text = $"{esito} ({n})"
        Next
        pnlEsiti.Enabled = True
        MostraConfronto()
    End Sub

    Private impostandoEsiti As Boolean

    Private Sub ImpostaEsiti(scelta As Func(Of String, Boolean))
        impostandoEsiti = True
        For Each esito In Esiti
            chkEsiti(esito).Checked = scelta(esito)
        Next
        impostandoEsiti = False
        MostraConfronto()
    End Sub

    ''' <summary>Righe del confronto con gli esiti scelti nelle caselle "Mostra".</summary>
    Private Function ConfrontoFiltrato() As List(Of RigaConfronto)
        Return confronto.Where(Function(c) chkEsiti(c.Esito).Checked).ToList()
    End Function

    Private ReadOnly Property FiltroAttivo As Boolean
        Get
            Return Esiti.Any(Function(e) Not chkEsiti(e).Checked)
        End Get
    End Property

    Private Sub MostraConfronto()
        If confronto Is Nothing Then Return
        Dim dt As New DataTable()
        If PiuFatture Then dt.Columns.Add("Fattura", GetType(String))
        dt.Columns.Add("DDT fattura", GetType(String))
        dt.Columns.Add("Data DDT", GetType(Date))
        dt.Columns.Add("Importo fattura", GetType(Decimal))
        dt.Columns.Add("DDT file fornitore", GetType(String))
        dt.Columns.Add("Righe file", GetType(String))
        dt.Columns.Add("Importo file", GetType(Decimal))
        dt.Columns.Add("Differenza", GetType(Decimal))
        dt.Columns.Add("Esito", GetType(String))
        For Each c In ConfrontoFiltrato()
            Dim valori As New List(Of Object)
            If PiuFatture Then valori.Add(c.Fattura)
            valori.AddRange({c.NumeroFattura, If(c.DataDdt.HasValue, CObj(c.DataDdt.Value), DBNull.Value),
                             If(c.ImportoFattura.HasValue, CObj(c.ImportoFattura.Value), DBNull.Value),
                             c.NumeroFile, c.RigheFile,
                             If(c.ImportoFile.HasValue, CObj(c.ImportoFile.Value), DBNull.Value),
                             If(c.Differenza.HasValue, CObj(c.Differenza.Value), DBNull.Value), c.Esito})
            dt.Rows.Add(valori.ToArray())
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
            Dim mostrate = ConfrontoFiltrato()
            Dim totFattura As Decimal = mostrate.Sum(Function(c) If(c.ImportoFattura, 0D))
            Dim totFile As Decimal = mostrate.Sum(Function(c) If(c.ImportoFile, 0D))
            lblRiepilogo.Text = $"Righe mostrate: {mostrate.Count} di {confronto.Count}" &
                                If(FiltroAttivo, "  (filtro esiti attivo)", "") & vbCrLf &
                                $"Totale fattura {totFattura:N2} — totale file {totFile:N2} — differenza {totFattura - totFile:N2}   ({If(rbIvato.Checked, "IVA inclusa", "imponibile")}, righe mostrate)"
        ElseIf tabs.SelectedTab Is tabConfronto Then
            lblRiepilogo.Text = "Premi ""Confronta con file fornitore..."" e scegli il file Excel del fornitore."
        Else
            Dim veri = ddt.Where(Function(d) d.Numero <> EtichettaSenzaDdt).ToList()
            lblRiepilogo.Text = $"DDT: {veri.Count}   Imponibile: {ddt.Sum(Function(d) If(d.Imponibile, 0D)):N2}   " &
                                $"Totale IVA inclusa: {ddt.Sum(Function(d) If(d.TotaleIvato, 0D)):N2}   " &
                                $"(totale documenti {testate.Sum(Function(t) t.TotaleDocumento):N2})"
        End If
    End Sub

    Private Sub EsportaClick(sender As Object, e As EventArgs)
        If ddt Is Nothing Then Return
        Dim nomeFile As String = If(PiuFatture,
            $"DDT {testate.Count} fatture {testate.Min(Function(t) t.DataFattura):yyyyMMdd}-{testate.Max(Function(t) t.DataFattura):yyyyMMdd}.xlsx",
            $"DDT fattura {PulisciNomeFile(testate(0).NumeroFattura)} {testate(0).DataFattura:yyyyMMdd}.xlsx")
        Using sfd As New SaveFileDialog With {.Filter = "File Excel (*.xlsx)|*.xlsx", .FileName = nomeFile}
            If sfd.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                Dim righeConfronto As List(Of RigaConfronto) = Nothing
                Dim descrizione As String = ""
                If confronto IsNot Nothing Then
                    righeConfronto = ConfrontoFiltrato()
                    descrizione = descrizioneConfronto & $" ({If(rbIvato.Checked, "IVA inclusa", "imponibile")})"
                    If FiltroAttivo Then
                        descrizione &= " - esiti: " & String.Join(", ", Esiti.Where(Function(x) chkEsiti(x).Checked))
                    End If
                End If
                EsportaExcel(sfd.FileName, testate, ddt, righeConfronto, descrizione)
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
